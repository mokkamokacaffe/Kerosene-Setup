using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // Only the signed index grants permission to fetch a particular set of files.
    // Website fields describe the listing, which may already show a newer release.
    static class WorkshopCatalog
    {
        const string Site = "https://kerosene.gg/workshop/";
        const string Api = Site + "v1/";
        const int CatalogLimit = 4 << 20;
        static readonly object Sync = new object();
        static long latestSequence;
        static string latestDigest;
        public static string Notice { get; private set; }

        sealed class Index
        {
            public int kerosene_workshop { get; set; }
            public string @base { get; set; }
            public long sequence { get; set; }
            public Entry[] items { get; set; }
            public Revocation[] revoked { get; set; }
        }
        sealed class Entry
        {
            public string id { get; set; }
            public string type { get; set; }
            public string version { get; set; }
            public string name { get; set; }
            public string author { get; set; }
            public string summary { get; set; }
            public string min_kerosene { get; set; }
            public string updated { get; set; }
            public string addon_id { get; set; }
            public string[] requires { get; set; }
            public string[] targets { get; set; }
            public string[] tags { get; set; }
            public int api { get; set; }
            public long downloads { get; set; }
            public bool featured { get; set; }
            public bool reviewed { get; set; }
            public string scanned { get; set; }
            public Part[] files { get; set; }
        }
        sealed class Part
        {
            public string path { get; set; }
            public string sha256 { get; set; }
            public long? size { get; set; }
        }
        sealed class Revocation
        {
            public string id { get; set; }
            public string version { get; set; }
        }
        sealed class Website
        {
            public Listing[] all { get; set; }
        }
        sealed class Listing
        {
            public string id { get; set; }
            public string kind { get; set; }
            public string title { get; set; }
            public string[] authors { get; set; }
            public string summary { get; set; }
            public string version { get; set; }
            public string kerosene { get; set; }
            public string[] tags { get; set; }
            public string[] swatches { get; set; }
            public string[] targets { get; set; }
            public bool featured { get; set; }
            // This is the website's "Checked by the Kerosene team and virus-scanned clean" badge.
            public bool safe { get; set; }
            public string updated { get; set; }
            public long downloads { get; set; }
        }
        sealed class Status
        {
            public Reason[] listings { get; set; }
        }
        sealed class Reason
        {
            public string id { get; set; }
            public string why { get; set; }
        }

        static byte[] Get(string address, int limit, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var req = (HttpWebRequest)WebRequest.Create(address);
            req.AllowAutoRedirect = false;
            req.UserAgent = "Kerosene-Setup/Workshop";
            req.Timeout = req.ReadWriteTimeout = 15000;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            try
            {
                using (token.Register(req.Abort))
                using (var response = (HttpWebResponse)req.GetResponse())
                {
                    Files.Require(response.StatusCode == HttpStatusCode.OK && response.ContentLength <= limit,
                                  "Unexpected Workshop response. Try refreshing the catalogue.");
                    using (var stream = response.GetResponseStream()) return Files.Read(stream, limit);
                }
            }
            catch (WebException e)
            {
                if (e.Response != null) e.Response.Dispose();
                token.ThrowIfCancellationRequested();
                throw new IOException("Could not reach the Kerosene Workshop. Try again or choose Offline.", e);
            }
        }

        static T Json<T>(string json)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = CatalogLimit, RecursionLimit = 24 };
            return serializer.Deserialize<T>(json);
        }
        static string Text(string value, int length)
        {
            var clean = Regex.Replace(value ?? "", @"[\p{Cc}\p{Cf}]+", " ").Trim();
            return clean.Length <= length ? clean : clean.Substring(0, length);
        }
        static bool ValidId(string id)
        {
            return Regex.IsMatch(id ?? "", @"\A[A-Za-z0-9_][A-Za-z0-9_.-]{0,63}\z") &&
                   !id.EndsWith(".") && !Files.CI.Equals(id, "kerosene") && !Files.CI.Equals(id, "vicehook") &&
                   ValidPart(id);
        }
        static bool ValidPart(string part)
        {
            return Regex.IsMatch(part, @"\A[A-Za-z0-9_. ()-]{1,64}\z") && part.Trim() == part &&
                   !part.EndsWith(".") && !Regex.IsMatch(part, @"^(?:con|prn|aux|nul|com[0-9]|lpt[0-9])(?:\.|$)",
                                                         RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        static bool ValidFile(Part f)
        {
            if (f == null || f.path == null || f.path.Length > 160 || !f.size.HasValue || f.size.Value < 0 ||
                f.size.Value > (64 << 20) || !Regex.IsMatch(f.sha256 ?? "", @"\A[a-f0-9]{64}\z"))
                return false;
            var parts = f.path.Split('/');
            return parts.Length <= 6 && parts.All(ValidPart);
        }
        static bool Allowed(Entry e)
        {
            DateTime date;
            if (e == null || !ValidId(e.id) || (e.type != "theme" && e.type != "addon") ||
                String.IsNullOrWhiteSpace(e.name) || !e.reviewed ||
                !DateTime.TryParseExact(e.scanned, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                        DateTimeStyles.None, out date) ||
                !Regex.IsMatch(e.version ?? "", @"\A[vV]?[0-9][0-9A-Za-z.+-]{0,63}\z") ||
                e.files == null || e.files.Length < 1 || e.files.Length > 64 ||
                e.files.Any(f => !ValidFile(f)) ||
                e.files.Select(f => f.path).Distinct(Files.CI).Count() != e.files.Length ||
                e.files.Sum(f => f.size.Value) > (e.type == "theme" ? 8L << 20 : 64L << 20))
                return false;

            // The destination planner also validates these paths and file contents before use.
            if (e.type == "theme")
                return e.files.Any(f => !f.path.Contains("/") && Files.CI.Equals(Path.GetExtension(f.path), ".ini")) &&
                       e.files.All(f => Regex.IsMatch(f.path, @"\.(ini|png|jpe?g|gif|ttf|otf|wav|mp3)\z",
                                                      RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            return e.files.Any(f => !f.path.Contains("/") && Files.CI.Equals(Path.GetExtension(f.path), ".asi")) &&
                   e.files.All(f => Regex.IsMatch(f.path, @"\.(asi|dll|ini|txt|json|png|bin|cfg|toml|lua|dat|xml|csv)\z",
                                                  RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        }

        internal static List<WorkshopItem> VerifyIndex(byte[] bytes, byte[] signature)
        {
            Files.Require(bytes.Length <= CatalogLimit && signature.Length <= 1024, "Workshop index is too large.");
            string hex = Files.Utf8.GetString(signature).Trim();
            Files.Require(Regex.IsMatch(hex, @"\A[0-9a-fA-F]{128}\z"), "Invalid Workshop signature format.");
            var sig = new byte[64];
            for (int n = 0; n < sig.Length; ++n)
                sig[n] = Convert.ToByte(hex.Substring(n * 2, 2), 16);
            Files.Require(WorkshopSignature.Verify(bytes, sig), "Workshop signature did not match. Refresh before continuing.");
            var index = Json<Index>(Files.Utf8.GetString(bytes));
            Files.Require(index != null && index.kerosene_workshop == 1 && index.@base == Api &&
                          index.sequence > 0 && index.items != null && index.revoked != null &&
                          index.revoked.All(r => r != null && ValidId(r.id)), "Unsupported Workshop index.");
            var items = new List<WorkshopItem>();
            var ids = new HashSet<string>(Files.CI);
            foreach (var e in index.items)
            {
                if (!Allowed(e) || index.revoked.Any(r => Files.CI.Equals(r.id, e.id) &&
                    (String.IsNullOrEmpty(r.version) || r.version == "*" || r.version == e.version)))
                    continue;
                Files.Require(ids.Add(e.id), "Ambiguous Workshop package ID.");
                var item = new WorkshopItem {
                    Id = e.id, Kind = e.type, Version = e.version, Latest = e.version,
                    Name = Text(e.name, 100), Author = Text(e.author, 100), Summary = Text(e.summary, 320),
                    Minimum = e.min_kerosene ?? "", Updated = e.updated ?? "", Api = e.api,
                    Tags = Text(String.Join(" ", e.tags ?? new string[0]), 400),
                    Staff = e.featured, Checked = true, Downloads = e.downloads, Sequence = index.sequence,
                    CatalogBytes = bytes, SignatureText = signature,
                    AddonId = e.addon_id ?? "", Requires = e.requires ?? new string[0],
                    Targets = e.targets ?? new string[0]
                };
                foreach (var file in e.files)
                    item.Files.Add(new WorkshopFile { Path = file.path, Size = file.size.Value, Hash = file.sha256 });
                items.Add(item);
            }
            lock (Sync)
            {
                var digest = Files.Hash(bytes);
                Files.Require(index.sequence > latestSequence ||
                              (index.sequence == latestSequence && digest == latestDigest),
                              "The Workshop returned an older or inconsistent index. Please refresh.");
                latestSequence = index.sequence;
                latestDigest = digest;
            }
            return items;
        }

        // The site publishes all cards in #ws-data, including cards on subsequent pages.
        // Never pass downloaded HTML to a WebView. No script or link from the site is executed.
        internal static List<WorkshopItem> JoinListings(List<WorkshopItem> approved, string html, string statusText)
        {
            var data = Regex.Match(html, @"<script\b[^>]*\bid\s*=\s*[""']ws-data[""'][^>]*>(?<json>.*?)</script>",
                                   RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
            Files.Require(data.Success, "Workshop listings unavailable.");
            var website = Json<Website>(data.Groups["json"].Value);
            Files.Require(website != null && website.all != null && website.all.Length > 0,
                          "Workshop listings unavailable.");
            var sourceOnly = new HashSet<string>(Files.CI);
            if (!String.IsNullOrEmpty(statusText))
            {
                var status = Json<Status>(statusText);
                if (status != null && status.listings != null)
                    foreach (var reason in status.listings)
                        if (reason != null && ValidId(reason.id) && reason.why != null &&
                            reason.why.IndexOf("source code only", StringComparison.OrdinalIgnoreCase) >= 0)
                            sourceOnly.Add(reason.id);
            }
            var byId = approved.ToDictionary(i => i.Id, Files.CI);
            var seen = new HashSet<string>(Files.CI);
            foreach (var l in website.all)
            {
                if (l == null || !ValidId(l.id) || (l.kind != "theme" && l.kind != "addon") ||
                    String.IsNullOrWhiteSpace(l.title) || !seen.Add(l.id)) continue;
                WorkshopItem item;
                if (byId.TryGetValue(l.id, out item))
                {
                    // Metadata is for browsing only. The name, author, requirements and all install
                    // fields on a signed item come from the verified release, never a newer website card.
                    if (item.Kind != l.kind || item.Id != l.id) continue;
                }
                else
                {
                    item = new WorkshopItem {
                        Id = l.id, Kind = l.kind, Name = Text(l.title, 100),
                        Author = Text(String.Join(", ", l.authors ?? new string[0]), 100),
                        Summary = Text(l.summary, 320), Minimum = Text(l.kerosene, 64),
                        SourceOnly = sourceOnly.Contains(l.id), Targets = l.targets ?? new string[0]
                    };
                    byId.Add(l.id, item);
                }
                item.Staff = l.featured;
                item.Checked = l.safe;
                item.Latest = Text(l.version, 64);
                item.Tags = Text(String.Join(" ", l.tags ?? new string[0]), 400);
                item.Updated = Text(l.updated, 40);
                item.Downloads = Math.Max(0, l.downloads);
                item.Swatches = (l.swatches ?? new string[0]).Where(s => Regex.IsMatch(s ?? "", @"\A#[0-9a-fA-F]{6}\z"))
                    .Take(8).ToArray();
            }
            return byId.Values.ToList();
        }

        static List<WorkshopItem> Signed(CancellationToken token)
        {
            return VerifyIndex(Get(Api + "index.json", CatalogLimit, token), Get(Api + "index.json.sig", 1024, token));
        }

        public static List<WorkshopItem> Load(CancellationToken token)
        {
            Notice = "";
            var approved = Signed(token);
            try
            {
                string html = Files.Utf8.GetString(Get(Site, CatalogLimit, token));
                string reasons = null;
                try
                {
                    reasons = Files.Utf8.GetString(Get(Api + "status.json", CatalogLimit, token));
                }
                catch (IOException)
                {
                    token.ThrowIfCancellationRequested();
                    Notice = "The site did not report why some packages are unavailable.";
                }
                token.ThrowIfCancellationRequested();
                return JoinListings(approved, html, reasons);
            }
            catch (Exception e)
            {
                token.ThrowIfCancellationRequested();
                if (!(e is IOException || e is InvalidDataException || e is InvalidOperationException ||
                      e is ArgumentException || e is RegexMatchTimeoutException || e is FormatException ||
                      e is OverflowException)) throw;
                Notice = "The website list is unavailable. Showing signed package versions only.";
                return approved;
            }
        }

        internal static void MatchSelection(WorkshopItem[] selected, List<WorkshopItem> current)
        {
            foreach (var old in selected)
            {
                var next = current.SingleOrDefault(i => i.Id == old.Id);
                Files.Require(next != null && next.Sequence >= old.Sequence && next.Kind == old.Kind &&
                              next.Version == old.Version && next.Minimum == old.Minimum &&
                              next.Name == old.Name && next.Author == old.Author && next.Api == old.Api &&
                              next.AddonId == old.AddonId && next.Requires.SequenceEqual(old.Requires) &&
                              next.Targets.SequenceEqual(old.Targets) && next.Files.Count == old.Files.Count &&
                              next.Files.All(a => old.Files.Any(b => a.Path == b.Path && a.Hash == b.Hash &&
                                                                     a.Size == b.Size)),
                              "Workshop package changed or is no longer available. Refresh and select " +
                              old.Name + " again.");
            }
            foreach (var old in selected)
            {
                var next = current.Single(i => i.Id == old.Id);
                old.Sequence = next.Sequence;
                old.CatalogBytes = next.CatalogBytes;
                old.SignatureText = next.SignatureText;
            }
        }

        public static void RefreshSelection(IEnumerable<WorkshopItem> selected, CancellationToken token)
        {
            var online = selected.Where(i => !i.Local).ToArray();
            if (online.Length > 0) MatchSelection(online, Signed(token));
        }

        // Caller runs this on a worker after selection. No network content is run, loaded or written here.
        public static void Download(WorkshopItem item, CancellationToken token)
        {
            Files.Require(!item.Local && item.Available && item.CatalogBytes != null && item.SignatureText != null,
                          "Select an available signed Workshop version.");
            MatchSelection(new[] { item }, VerifyIndex(item.CatalogBytes, item.SignatureText));
            var staged = new Dictionary<string, byte[]>(Files.CI);
            foreach (var file in item.Files)
            {
                token.ThrowIfCancellationRequested();
                var bytes = Get(Api + "files/" + file.Hash, checked((int)file.Size), token);
                Files.Require(bytes.LongLength == file.Size && Files.Hash(bytes) == file.Hash,
                              "Workshop file size or hash mismatch for " + item.Name + ". Nothing was installed.");
                staged.Add(file.Path, bytes);
            }
            token.ThrowIfCancellationRequested();
            item.Data.Clear();
            foreach (var pair in staged) item.Data.Add(pair.Key, pair.Value);
        }
    }
}
