using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace KeroseneSetup
{
    // Prepare all files, including Kerosene's own Workshop inventory, in the same rollback batch.
    // Only a selected package supplies destination paths. Never delete or replace by a receipt path.
    static class WorkshopPlan
    {
        const int MiB = 1024 * 1024;
        const string FolderPrefix = "local-folder-";
        const string Receipt = @"Kerosene\workshop\installed.json";
        const string Cache = @"Kerosene\workshop\cache\index.json";

        static string Value(string ini, string key)
        {
            var matches = Regex.Matches(ini, @"(?im)^[ \t]*" + key + @"[ \t]*=[ \t]*([^\r\n]*)");
            return matches.Count == 0 ? "" : matches[matches.Count - 1].Groups[1].Value.Trim();
        }

        static int ThemeLimit(string path, bool local)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".ini": return 64 * 1024;
                case ".ttf": case ".otf": return 4 * MiB;
                case ".wav": case ".mp3": return MiB;
                case ".png": case ".jpg": case ".jpeg": case ".gif": return 8 * MiB;
                case ".bmp": if (local) return 8 * MiB; break;
            }
            throw new InvalidDataException("Unsupported theme file: " + path);
        }

        static void ReadLocal(WorkshopItem item, string path, string key)
        {
            Files.Require(item.Files.Count < 64 && !item.Data.ContainsKey(key),
                          "Choose a theme with at most 64 unique files.");
            int left = 8 * MiB - (int)item.Data.Values.Sum(b => b.LongLength);
            byte[] bytes = Files.Read(path, Math.Min(left, ThemeLimit(key, true)));
            item.Data.Add(key, bytes);
            item.Files.Add(new WorkshopFile { Path = key, Size = bytes.Length, Hash = Files.Hash(bytes) });
        }

        static void ReadDirectory(WorkshopItem item, string folder, int depth, ref int visited)
        {
            Files.Require(depth < 6 && ++visited <= 128, "Theme directory is too deep or too large.");
            Files.NoLinks(folder);
            foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
            {
                Files.NoLinks(entry);
                if (Directory.Exists(entry))
                    ReadDirectory(item, entry, depth + 1, ref visited);
                else if (!Regex.IsMatch(Path.GetFileName(entry), @"^(readme|licen[cs]e|credits)(\.(txt|md))?$",
                                        RegexOptions.IgnoreCase))
                    ReadLocal(item, entry, entry.Substring(item.Source.Length + 1).Replace('\\', '/'));
            }
        }

        public static WorkshopItem OpenTheme(string source)
        {
            source = Files.Full(source);
            Files.NoLinks(source);
            bool folder = Directory.Exists(source);
            var item = new WorkshopItem {
                Source = source, Kind = "theme",
                Id = (folder ? FolderPrefix : "local-") + Files.Hash(Files.Utf8.GetBytes(source.ToUpperInvariant()))
            };
            string leaf = Path.GetFileName(source);
            Files.Require(leaf.Length > 0 && !leaf.StartsWith(".") && !leaf.Contains(".."),
                          "Choose a named theme folder or .ini file.");
            string key = folder ? "theme.ini" : leaf;
            if (folder)
            {
                Files.Require(File.Exists(Path.Combine(source, key)),
                              "Choose a folder containing theme.ini, or select a standalone .ini file.");
                int visited = 0;
                ReadDirectory(item, source, 0, ref visited);
                Files.Require(item.Data.Keys.Count(IsLook) == 1, "Choose one theme.ini folder at a time.");
                key = item.Data.Keys.Single(IsLook);
            }
            else
            {
                Files.Require(IsLook(leaf), "Choose a theme .ini file.");
                ReadLocal(item, source, key);
            }
            string ini = Files.Utf8.GetString(item.Data[key]).TrimStart('\uFEFF');
            Files.Require(!ini.Contains('\0') && Regex.IsMatch(ini, @"(?m)^[ \t]*[A-Za-z0-9_]+[ \t]*="),
                          "Choose a text .ini file with theme settings.");
            item.Name = Value(ini, "name");
            if (String.IsNullOrEmpty(item.Name))
                item.Name = folder ? leaf : Path.GetFileNameWithoutExtension(leaf);
            item.Minimum = Value(ini, "requires_kerosene");
            item.Swatches = new[] { "accent", "accent2", "banner_top", "panel" }.Select(k => Value(ini, k))
                .Where(c => Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$")).ToArray();
            return item;
        }

        static bool IsLook(string key)
        {
            return key != null && key.IndexOfAny(new[] { '/', '\\' }) < 0 &&
                   Files.CI.Equals(Path.GetExtension(key), ".ini");
        }

        // Workshop versions include two-part tags such as ViceWave's "1.0".
        internal static string VersionTag(string tag)
        {
            string normalized = (tag ?? "").Trim().TrimStart('v', 'V').Split('+')[0];
            normalized = Regex.Replace(normalized, @"^(\d+\.\d+)(?=-|$)", "$1.0");
            Files.Require(Release.Valid(normalized), "Unknown Workshop version. Review in game first: " + tag);
            return normalized;
        }

        // Keep the layout selected at import even if the source folder moves before Review.
        static bool FolderTheme(WorkshopItem item)
        {
            return item.Local && item.Id.StartsWith(FolderPrefix, StringComparison.Ordinal);
        }

        static string Relative(WorkshopItem item, string key)
        {
            string file = key.Replace('/', '\\');
            if (!item.Local)
                return item.Kind == "theme" ? @"Kerosene\workshop\themes\" + item.Id + "\\" + file : file;
            return @"Kerosene\themes\" + (FolderTheme(item) ? Path.GetFileName(item.Source) + "\\" : "") + file;
        }

        static void ValidateItem(WorkshopItem i)
        {
            Files.Require(i.Available && !i.SourceOnly && (i.Kind == "theme" || (!i.Local && i.Kind == "addon")),
                          "No installable package for " + i.Name);
            if (!i.Local)
            {
                Files.Require(Regex.IsMatch(i.Id, @"^[A-Za-z0-9_][A-Za-z0-9._-]{0,63}$") &&
                              !i.Id.Contains("..") && !Files.CI.Equals(i.Id, "kerosene") &&
                              !Files.CI.Equals(i.Id, "vicehook"), "Invalid Workshop ID.");
                VersionTag(i.Version);
                Files.Require(i.Sequence > 0 && i.CatalogBytes != null && i.SignatureText != null,
                              "Refresh Workshop before reviewing this item.");
            }
            bool theme = i.Kind == "theme";
            Files.Require(i.Api <= 3, i.Name + " requires a newer addon API.");
            Files.Require(i.Files.Count > 0 && i.Files.Count <= 64 && i.Files.Count == i.Data.Count &&
                          i.Data.Values.Sum(b => b.LongLength) <= (theme ? 8L : 64L) * MiB,
                          "Workshop package is incomplete or too large: " + i.Name);
            var paths = new HashSet<string>(Files.CI);
            var plugin = i.Data.Keys.FirstOrDefault(p => Files.CI.Equals(Path.GetExtension(p), ".asi"));
            Files.Require(theme ? i.Data.Keys.Any(IsLook) : plugin != null, "Missing entry file for " + i.Name);
            foreach (var f in i.Files)
            {
                string key = f.Path;
                Files.Require(key.Length <= 160 && !key.Contains("\\") && !key.Contains("..") &&
                              key.Split('/').Length <= 6 && paths.Add(key) && i.Data.ContainsKey(key),
                              "Invalid or duplicate Workshop file: " + key);
                byte[] bytes = i.Data[key];
                Files.Require(bytes.LongLength == f.Size && Files.Hash(bytes) == f.Hash,
                              "The package changed. Refresh Workshop and review again: " + key);
                if (theme)
                    Files.Require(f.Size <= ThemeLimit(key, i.Local), "Theme file too large: " + key);
                else
                {
                    var file = key.Replace('/', '\\');
                    Addon.ValidatePath(file, Path.GetFileNameWithoutExtension(plugin));
                    Addon.ValidateBytes(file, bytes);
                }
            }
        }

        public static void Validate(WorkshopOptions options, List<Addon> addons)
        {
            Files.Require(options.Items.Count + addons.Count <= 32 &&
                          options.Items.Sum(i => i.Data.Values.Sum(b => b.LongLength)) +
                          addons.Sum(a => a.Data.Values.Sum(b => b.LongLength)) <= 256L * MiB,
                          "Choose up to 32 items and 256 MB at once.");
            var ids = new HashSet<string>(Files.CI);
            foreach (var item in options.Items)
            {
                ValidateItem(item);
                Files.Require(ids.Add(item.Id), "Duplicate Workshop selection: " + item.Name);
            }
            if (options.Active != null)
                Files.Require(options.Items.Contains(options.Active) && options.Active.Kind == "theme" &&
                              IsLook(options.ActiveFile) && options.Active.Data.ContainsKey(options.ActiveFile),
                              "Choose a theme file in the selected package.");
        }

        static Map GetObject(Map map, string key)
        {
            object result;
            Files.Require(map != null && map.ContainsKey(key), "Missing Workshop record: " + key);
            result = map[key];
            Files.Require(result is Map, "Unsupported Workshop record: " + key);
            return (Map)result;
        }

        static string Field(Map map, string key)
        {
            object result;
            return map.TryGetValue(key, out result) ? result as string : null;
        }

        static Map Inventory(string path, JavaScriptSerializer json, Dictionary<string, string> owners,
                             Dictionary<string, string> hashes)
        {
            if (!File.Exists(path))
                return new Map { { "kerosene_workshop_installed", 1 }, { "items", new Map() } };

            string input = Files.Utf8.GetString(Files.Read(path, 4 * MiB)).TrimStart('\uFEFF');
            var root = json.DeserializeObject(input) as Map;
            Files.Require(root != null && root.ContainsKey("kerosene_workshop_installed") &&
                          Equals(root["kerosene_workshop_installed"], 1),
                          "Unsupported installed.json. Check your Workshop inventory in game.");
            var items = GetObject(root, "items");
            foreach (string id in items.Keys)
            {
                Map record = GetObject(items, id);
                Files.Require(record.ContainsKey("files") && record["files"] is object[],
                              "Missing Workshop file list for " + id);
                foreach (var file in (object[])record["files"])
                {
                    var f = file as Map;
                    string rel = f == null ? null : Field(f, "path");
                    Files.Require(!String.IsNullOrEmpty(rel), "Invalid path in installed.json.");
                    rel = rel.Replace('/', '\\');
                    Files.Require(!owners.ContainsKey(rel), "Overlapping files in installed.json: " + rel);
                    owners.Add(rel, id);
                    hashes.Add(rel, Field(f, "sha256"));
                }
            }
            return root;
        }

        static void CheckRequirements(List<WorkshopItem> selected, Map items, string target)
        {
            var versions = new Dictionary<string, string>(Files.CI) { { "kerosene", target.Split('-')[0] } };
            foreach (string id in items.Keys)
            {
                var record = GetObject(items, id);
                if (Field(record, "type") == "addon")
                    versions[id] = Field(record, "version");
            }
            foreach (var item in selected.Where(i => i.Kind == "addon"))
                versions[String.IsNullOrEmpty(item.AddonId) ? item.Id : item.AddonId] = item.Version;

            foreach (var item in selected)
                foreach (string line in item.Requires)
                {
                    if (line != null && line.TrimStart().StartsWith("?")) continue;
                    // Never silently add packages. Leave more complex constraints to the game's resolver.
                    var match = Regex.Match(line ?? "",
                        @"^\s*(!?)\s*([\w.-]+)(?:\s*(>=|>|<=|<|=)?\s*([vV]?\d+(?:\.\d+){1,2}))?\s*$");
                    Files.Require(match.Success, "Use the in-game Workshop for this dependency: " + line);
                    string found;
                    bool satisfied = versions.TryGetValue(match.Groups[2].Value, out found);
                    if (satisfied && match.Groups[4].Success)
                    {
                        int diff = Release.Compare(VersionTag(found), VersionTag(match.Groups[4].Value));
                        switch (match.Groups[3].Value)
                        {
                            case "<": satisfied = diff < 0; break;
                            case "<=": satisfied = diff <= 0; break;
                            case ">": satisfied = diff > 0; break;
                            case "=": satisfied = diff == 0; break;
                            default: satisfied = diff >= 0; break;
                        }
                    }
                    Files.Require(satisfied == (match.Groups[1].Value.Length == 0),
                                  "Check the dependency for " + item.Name + ": " + line);
                }
        }

        static void Managed(Batch batch, Target t, WorkshopItem item, Map items,
                            Dictionary<string, string> owners, Dictionary<string, string> hashes)
        {
            string id = item.Id;
            var previous = items.ContainsKey(id) ? GetObject(items, id) : null;
            if (previous != null)
            {
                Files.Require(Field(previous, "type") == item.Kind &&
                              Release.Compare(VersionTag(Field(previous, "version")), VersionTag(item.Version)) <= 0,
                              "A different or newer Workshop item already uses this ID: " + id);
                var next = new HashSet<string>(item.Files.Select(f => Relative(item, f.Path)), Files.CI);
                Files.Require(!owners.Any(p => p.Value == id && !next.Contains(p.Key)),
                              item.Name + " changes its file layout. Use the in-game Workshop to update it.");
            }
            var files = new List<Map>();
            foreach (var file in item.Files)
            {
                string rel = Relative(item, file.Path);
                string dest = Files.Under(t.Mods, rel);
                Files.NoLinks(dest);
                string owner;
                bool managed = owners.TryGetValue(rel, out owner);
                Files.Require(!managed || owner == id, "Another Workshop item owns " + rel);
                var before = Files.Digest(dest);
                if (before != null)
                {
                    Files.Require(managed, "An unmanaged file already exists. Use the in-game Workshop " +
                                           "to manage it before installing:\n" + dest);
                    if (before != hashes[rel] && before != file.Hash)
                    {
                        Files.Require(Regex.IsMatch(rel, @"\.(ini|json|cfg|toml|txt|xml)$", RegexOptions.IgnoreCase),
                                      "A Workshop file was edited. Back it up and check it first:\n" + dest);
                        batch.Notes.Add("Kept your edited settings: " + rel);
                        // As in the game, the receipt keeps the package hash for future edit detection.
                        files.Add(FileEntry(rel, file));
                        continue;
                    }
                }
                batch.Put(dest, item.Data[file.Path]);
                files.Add(FileEntry(rel, file));
            }
            var record = previous ?? new Map { { "auto_update", true }, { "source", "workshop" } };
            record["type"] = item.Kind;
            record["name"] = item.Name;
            if (Field(record, "version") != item.Version)
                record["installed"] = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            record["version"] = item.Version;
            record["files"] = files;
            items[id] = record;
        }

        static Map FileEntry(string path, WorkshopFile f)
        {
            return new Map { { "path", path }, { "sha256", f.Hash }, { "size", f.Size } };
        }

        static string StageCache(Batch batch, Target t, List<WorkshopItem> online, string settings)
        {
            var first = online.First();
            long previous = 0;
            string sequence = Value(settings, "workshop_sequence");
            if (sequence.Length > 0)
                Files.Require(Int64.TryParse(sequence, NumberStyles.None, CultureInfo.InvariantCulture, out previous),
                              "Check the Workshop sequence in settings.ini.");
            Files.Require(first.Sequence >= previous, "This copy has seen a newer catalogue. Refresh Workshop.");
            string index = Files.Under(t.Mods, Cache);
            string digest = Files.Hash(first.CatalogBytes);
            Files.Require(online.All(i => i.Sequence == first.Sequence &&
                                  (i.CatalogBytes == first.CatalogBytes || Files.Hash(i.CatalogBytes) == digest)),
                          "The Workshop list changed. Refresh and review your selection.");
            if (previous == first.Sequence && File.Exists(index))
                Files.Require(Files.Digest(index) == digest,
                              "The saved Workshop catalogue differs at the same sequence. Refresh in game.");
            batch.Put(index, first.CatalogBytes);
            batch.Put(index + ".sig", first.SignatureText);
            if (previous != first.Sequence)
                return Plan.SetOption(settings, "workshop_sequence", first.Sequence.ToString(CultureInfo.InvariantCulture));
            return settings;
        }

        static void LocalTheme(Batch batch, Target t, WorkshopItem item, Package bundled)
        {
            foreach (var pair in item.Data)
            {
                string rel = Relative(item, pair.Key);
                string dest = Files.Under(t.Mods, rel);
                Files.NoLinks(dest);
                var before = Files.Digest(dest);
                Files.Require(before == null || before == Files.Hash(pair.Value),
                              "Keep your existing theme. Rename the copy you want to add:\n" + dest);
                if (bundled != null && bundled.Data.ContainsKey(rel))
                {
                    Files.Require(before != null || Files.Hash(bundled.Data[rel]) == Files.Hash(pair.Value),
                                  "Rename this local theme. A bundled theme uses that name: " + rel);
                    continue;
                }
                batch.Put(dest, pair.Value);
            }
        }

        public static string Stage(Batch batch, Target t, Package bundled, string target,
                                   List<Addon> addons, WorkshopOptions options, string settings)
        {
            if (bundled != null)
            {
                if (options.Consent.HasValue)
                {
                    settings = Plan.SetOption(settings, "workshop_consent", options.Consent.Value ? "1" : "0");
                    // The wizard sends null when unchanged, including a previously disabled Workshop.
                    if (options.Consent.Value)
                        settings = Plan.SetOption(settings, "workshop_enabled", "1");
                }
                if (options.CheckStart.HasValue)
                    settings = Plan.SetOption(settings, "workshop_check_start", options.CheckStart.Value ? "1" : "0");
                if (options.AutoThemes.HasValue)
                    settings = Plan.SetOption(settings, "workshop_auto_themes", options.AutoThemes.Value ? "1" : "0");
            }
            foreach (var item in options.Items)
            {
                string minimum = item.Minimum;
                if (!item.Local || FolderTheme(item))
                    Files.Require(Release.Valid(target) && Release.Compare(target, "0.13.5-alpha") >= 0,
                                  "Update Kerosene to use Workshop packages and theme folders.");
                if (!String.IsNullOrEmpty(minimum))
                    Files.Require(Release.Compare(VersionTag(target), VersionTag(minimum)) >= 0,
                                  item.Name + " needs Kerosene " + minimum + " or newer.");
                if (item.Targets.Length > 0 && !item.Targets.Contains(t.Family))
                    batch.Warnings.Add(item.Name + " does not list support for " + t.Family + ".");
                if (item.Local) LocalTheme(batch, t, item, bundled);
            }
            var online = options.Items.Where(i => !i.Local).ToList();
            var receipt = Files.Under(t.Mods, Receipt);
            if (online.Count > 0 || (addons.Count > 0 && File.Exists(receipt)))
            {
                Files.NoLinks(receipt);
                var json = new JavaScriptSerializer { MaxJsonLength = 4 * MiB, RecursionLimit = 24 };
                var owners = new Dictionary<string, string>(Files.CI);
                var hashes = new Dictionary<string, string>(Files.CI);
                var root = Inventory(receipt, json, owners, hashes);
                var items = GetObject(root, "items");
                foreach (var plugin in addons)
                    foreach (var path in plugin.Data.Keys)
                        Files.Require(!owners.ContainsKey(path),
                                      "The Workshop manages this file. Update from the Workshop: " + path);
                if (online.Count > 0)
                {
                    settings = StageCache(batch, t, online, settings);
                    CheckRequirements(online, items, target);
                    foreach (var item in online) Managed(batch, t, item, items, owners, hashes);
                    byte[] bytes = Files.Utf8.GetBytes(json.Serialize(root));
                    Files.Require(bytes.Length <= 4 * MiB, "The Workshop inventory is too large.");
                    batch.Put(receipt, bytes);
                }
            }
            if (options.Active != null)
            {
                var active = options.Active;
                string value = !active.Local ? "ws:" + active.Id + "/" + options.ActiveFile
                              : FolderTheme(active) ? "dir:" + Path.GetFileName(active.Source) + "/theme.ini"
                              : options.ActiveFile;
                settings = Plan.SetOption(settings, "theme_file", value);
                // settings.cpp overrides theme_file with Christmas once unless this flag is set.
                settings = Plan.SetOption(settings, "holiday_2026", "1");
                batch.Notes.Add("Theme on launch   ·   " + active.Name + (active.Local ? "" : "   ·   " +
                    System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                        Path.GetFileNameWithoutExtension(options.ActiveFile).Replace('_', ' ').Replace('-', ' '))));
            }
            return settings;
        }
    }
}
