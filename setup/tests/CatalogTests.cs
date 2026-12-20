using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace KeroseneSetup
{
    // Use the public 2026-12-20 metadata capture. No file payloads, network calls or live game directories.
    static class CatalogTests
    {
        static void Check(bool pass, string label)
        {
            if (!pass) throw new Exception("Workshop catalogue test failed: " + label);
        }

        static void Rejected(Action attempt, string label)
        {
            try { attempt(); }
            catch (InvalidDataException) { return; }
            throw new Exception("Workshop catalogue should have rejected " + label);
        }

        internal static void Run(string snapshotDirectory)
        {
            var bytes = File.ReadAllBytes(Path.Combine(snapshotDirectory, "index.json"));
            var signature = File.ReadAllBytes(Path.Combine(snapshotDirectory, "index.json.sig"));
            var site = File.ReadAllText(Path.Combine(snapshotDirectory, "site.html"), Files.Utf8);
            var status = File.ReadAllText(Path.Combine(snapshotDirectory, "status.json"), Files.Utf8);
            var approved = WorkshopCatalog.VerifyIndex(bytes, signature);
            Check(approved.Count == 8 && approved.All(i => i.Available && i.Checked && i.Sequence == 1797730269 &&
                  i.CatalogBytes == bytes && i.SignatureText == signature), "exact signed index and sequence");
            var all = WorkshopCatalog.JoinListings(approved, site, status);
            Check(all.Count == 29 && all.Count(i => i.Kind == "addon") == 13 && all.Count(i => i.Kind == "theme") == 16,
                  "all listings, including the site's additional pages");
            Check(all.Count(i => i.Staff) == 5 && all.Count(i => i.Checked) == 7 &&
                  all.Count(i => i.Checked && i.Staff) == 3, "staff and checked filters use website release badges");
            Check(all.Count(i => i.Available) == 8 && all.Count(i => !i.Available && !i.SourceOnly) == 19 &&
                  all.Count(i => i.SourceOnly) == 2 && !all.Any(i => i.SourceOnly && i.Available),
                  "website visibility never grants package access");
            var example = all.Single(i => i.Id == "chaos-addon");
            Check(example.Checked && example.Staff && example.SourceOnly && example.Files.Count == 0,
                  "checked source-only addon remains unselectable");
            Check(all.Count(i => i.Available && i.Version != i.Latest) == 3, "three previous signed releases");
            var wave = all.Single(i => i.Id == "spotify-radio");
            Check(!wave.Checked && wave.Staff && wave.Latest == "1.5" && wave.Version == "1.0" &&
                  wave.Files.Single().Path == "SpotifyRadio.asi" && wave.Bytes == 392704,
                  "online install uses the signed version");
            var pack = all.Single(i => i.Id == "leonida-nights");
            Check(pack.Files.Count == 21 && pack.Files.Count(f => f.Path.EndsWith(".ini")) == 3 &&
                  pack.Swatches.Length == 4 && pack.Bytes == 3697991, "theme pack metadata");
            var edited = (byte[])bytes.Clone();
            edited[edited.Length - 1] ^= 1;
            Rejected(() => WorkshopCatalog.VerifyIndex(edited, signature), "an edited catalogue");
            var modifiedSig = (byte[])signature.Clone();
            modifiedSig[0] = (byte)(modifiedSig[0] == '0' ? '1' : '0');
            Rejected(() => WorkshopCatalog.VerifyIndex(bytes, modifiedSig), "an edited signature");
            Rejected(() => WorkshopCatalog.VerifyIndex(bytes, new byte[0]), "a missing signature");
            Rejected(() => WorkshopCatalog.Download(example, new CancellationToken(true)), "a source-only selection");
            var current = WorkshopCatalog.VerifyIndex(bytes, signature);
            WorkshopCatalog.MatchSelection(new[] { wave, pack }, current);
            wave.Version = wave.Latest;
            Rejected(() => WorkshopCatalog.MatchSelection(new[] { wave }, current), "a newer, unapproved release");
            wave.Version = "1.0";
            wave.Files.Single().Hash = new string('0', 64);
            Rejected(() => WorkshopCatalog.MatchSelection(new[] { wave }, current), "a different package hash");
            current.RemoveAll(i => i.Id == pack.Id);
            Rejected(() => WorkshopCatalog.MatchSelection(new[] { pack }, current), "a withdrawn release");
            Console.WriteLine("Workshop catalogue passed with 29 listings, signed versions, filters and stale checks.");
        }
    }
}
