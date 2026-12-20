using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace KeroseneSetup
{
    // Synthetic package contents exercise planning after the catalogue verifier. Never load a plugin.
    static class WorkshopPlanTests
    {
        static void Reject(Action action, string label)
        {
            try { action(); }
            catch (InvalidDataException) { Tests.Is(true, label); return; }
            throw new Exception("Expected refusal: " + label);
        }

        static void FilePart(WorkshopItem item, string key, byte[] data)
        {
            item.Data.Add(key, data);
            item.Files.Add(new WorkshopFile { Path = key, Hash = Files.Hash(data), Size = data.Length });
        }

        static WorkshopItem Fixture(string id, string kind)
        {
            return new WorkshopItem {
                Id = id, Kind = kind, Name = id, Version = "1.0", Latest = "1.1",
                Minimum = "0.13.5", Sequence = 42,
                CatalogBytes = Files.Utf8.GetBytes("fixture"), SignatureText = Files.Utf8.GetBytes("fixture sig")
            };
        }

        static void Apply(Plan p)
        {
            p.Batch.Commit((n, message) => {}, CancellationToken.None);
        }

        public static void Run(string root)
        {
            string folder = Files.Under(root, "WorkshopPlan"), home = Files.Under(folder, @"Local\Setup");
            string exe = Files.Under(folder, "workshop-fixture.exe");
            string local = Files.Under(folder, "Seaside");
            Directory.CreateDirectory(local);
            File.WriteAllText(exe, "placeholder");
            var t = new Target("LARP", folder, exe, null, "F4");
            var release = new Release();
            var none = new List<Addon>();
            var options = new WorkshopOptions { Consent = true, AutoThemes = false, CheckStart = true };
            var blue = Files.Under(folder, "blue.ini");
            File.WriteAllText(blue, "name = Blue Sky\naccent = #123456");
            var ini = WorkshopPlan.OpenTheme(blue);
            File.WriteAllText(Path.Combine(local, "theme.ini"), "name=Bay\nrequires_kerosene=0.13.5");
            File.WriteAllBytes(Path.Combine(local, "banner.png"), new byte[] { 1, 2, 3 });
            string bad = Path.Combine(local, "other.exe");
            File.WriteAllText(bad, "");
            Reject(() => WorkshopPlan.OpenTheme(local), "local theme directory rejects unrelated executables");
            File.Delete(bad);
            var seaside = WorkshopPlan.OpenTheme(local);
            options.Items.Add(ini);
            options.Items.Add(seaside);
            options.Active = seaside;
            options.ActiveFile = "theme.ini";
            var full = new Plan(home, release, Mode.Install, new[] { t }, none, false, false, options);
            Tests.Is(!File.Exists(t.Asi) && !File.Exists(t.Settings), "Workshop review is read-only");
            Apply(full);
            Tests.Is(ini.Name == "Blue Sky" && File.Exists(Files.Under(t.Mods, @"Kerosene\themes\blue.ini")) &&
                     File.Exists(Files.Under(t.Mods, @"Kerosene\themes\Seaside\banner.png")) &&
                     Files.Text(t.Settings).Contains("theme_file=dir:Seaside/theme.ini") &&
                     Files.Text(t.Settings).Contains("holiday_2026=1"), "bundled install with offline themes and launch choice");
            Tests.Is(!Plan.CheckEnabled(t) && !Plan.ReadOption(t, "workshop_auto_themes", true) &&
                     Plan.ReadOption(t, "workshop_consent", false) && !Plan.CheckEnabled(t, true),
                     "separate consent, theme and addon preferences");
            File.AppendAllText(t.Settings, "workshop_enabled=0\n");
            Apply(new Plan(home, release, Mode.Repair, new[] { t }, none, null, null,
                           new WorkshopOptions { Consent = null }));
            Tests.Is(!Plan.ReadOption(t, "workshop_enabled", true), "preserve existing disabled Workshop");
            Apply(new Plan(home, release, Mode.Repair, new[] { t }, none, null, null,
                           new WorkshopOptions { Consent = true }));
            Tests.Is(Plan.ReadOption(t, "workshop_enabled", false), "explicit Workshop opt-in takes effect");
            Func<Plan> review = () => new Plan(home, release, Mode.Addons, new[] { t }, none, true, true, options);
            options.Consent = false;
            options.ActiveFile = "blue.ini";
            options.Active = ini;
            var pending = review();
            var before = Files.Digest(t.Settings);
            foreach (var path in new[] { t.Asi, t.Hook, Files.Under(t.Mods, @"Kerosene\version.txt") })
            {
                var originalBytes = File.ReadAllBytes(path);
                try
                {
                    if (path == t.Hook) File.Delete(path);
                    else File.WriteAllText(path, "changed since review");
                    Reject(() => Apply(pending), "reject stale Workshop target " + Path.GetFileName(path));
                }
                finally { File.WriteAllBytes(path, originalBytes); }
            }
            Tests.Is(Files.Digest(t.Settings) == before && !Directory.Exists(pending.Batch.Backup),
                     "stale Workshop preconditions stop before any writes");
            Apply(pending);
            Tests.Is(Files.Text(t.Settings).Contains("theme_file=blue.ini") && !Plan.CheckEnabled(t) &&
                     Plan.ReadOption(t, "workshop_consent", false) && !Plan.CheckEnabled(t, true),
                     "theme-only operation keeps update settings");

            var theme = Fixture("dusk", "theme");
            FilePart(theme, "rose.ini", Files.Utf8.GetBytes("name=Rose"));
            FilePart(theme, "sunset.ini", Files.Utf8.GetBytes("name=Sunset"));
            var addon = Fixture("radio", "addon");
            FilePart(addon, "Radio.asi", File.ReadAllBytes(Tests.Plugin(@"PlanInputs\Radio.asi")));
            FilePart(addon, "Radio/settings.ini", Files.Utf8.GetBytes("music=1"));
            options.Items.Add(theme);
            options.Items.Add(addon);
            options.Active = theme;
            options.ActiveFile = "missing.ini";
            Reject(() => review(), "block an unselected look");
            options.ActiveFile = "sunset.ini";
            addon.Requires = new[] { "unknown >= 1.0" };
            Reject(() => review(), "block a missing required dependency");
            addon.Requires = new[] { "? optional.plugin", "kerosene >= 0.13.5" };
            theme.Minimum = "0.15.0";
            Reject(() => review(), "enforce minimum Kerosene version per target");
            theme.Minimum = "0.13.5";
            theme.Data["rose.ini"][0] ^= 1;
            Reject(() => review(), "verify bytes again before planning");
            theme.Data["rose.ini"][0] ^= 1;
            string plugin = Files.Under(t.Mods, "Radio.asi");
            File.WriteAllText(plugin, "my custom copy");
            Reject(() => review(), "do not adopt a manual plugin silently");
            File.Delete(plugin);
            string receipt = Files.Under(t.Mods, @"Kerosene\workshop\installed.json");
            string cache = Files.Under(t.Mods, @"Kerosene\workshop\cache\index.json");
            var original = Files.Digest(t.Settings);
            var rollback = review();
            var cancel = new CancellationTokenSource();
            bool failed = false;
            try { rollback.Batch.Commit((n, message) => { if (n >= 100) cancel.Cancel(); }, cancel.Token); }
            catch (IOException) { failed = true; }
            Tests.Is(failed && !File.Exists(plugin) && !File.Exists(receipt) && !File.Exists(cache) &&
                     Files.Digest(t.Settings) == original, "rollback covers packages, inventory, cache and active look");
            Apply(review());
            var json = new JavaScriptSerializer();
            var records = (Map)((Map)json.DeserializeObject(Files.Text(receipt)))["items"];
            var record = (Map)records["radio"];
            Tests.Is(records.Count == 2 && (string)record["version"] == "1.0" &&
                     (string)((Map)((object[])record["files"])[0])["path"] == "Radio.asi" &&
                     (bool)record["auto_update"] && Files.Digest(plugin) == addon.Files[0].Hash &&
                     File.Exists(Files.Under(t.Mods, @"Kerosene\workshop\themes\dusk\rose.ini")) &&
                     Files.Text(t.Settings).Contains("theme_file=ws:dusk/sunset.ini") &&
                     Files.Text(t.Settings).Contains("workshop_sequence=42") &&
                     Files.Text(cache) == "fixture", "in-game Workshop inventory, exact package version and active look");
            File.WriteAllText(Files.Under(t.Mods, @"Radio\settings.ini"), "music=0");
            Tests.Is(review().Batch.Changes.Count == 0, "repeat is idempotent and preserves customized plugin settings");
            File.WriteAllText(cache, "different index");
            Reject(() => review(), "reject different index with same sequence");
            File.WriteAllText(cache, "fixture");
            File.AppendAllText(t.Settings, "workshop_sequence=43\n");
            Reject(() => review(), "reject older catalogue than the target has seen");
        }
    }
}
