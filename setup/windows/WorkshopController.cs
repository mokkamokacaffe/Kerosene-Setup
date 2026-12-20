using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        List<WorkshopItem> catalogue;
        readonly List<WorkshopItem> localItems = new List<WorkshopItem>();
        readonly Dictionary<WorkshopItem, Addon> localPlugins = new Dictionary<WorkshopItem, Addon>();
        WorkshopOptions workshop = new WorkshopOptions();
        bool fetching;
        bool? savedConsent;

        void ResetWorkshop()
        {
            workshop = new WorkshopOptions();
            localItems.Clear();
            localPlugins.Clear();
            savedConsent = null;
            if (catalogue != null)
                foreach (var i in catalogue) i.Data.Clear();
            ResetWorkshopView();
        }

        void Options()
        {
            plan = null;
            WorkshopView();
        }

        void StartDownload()
        {
            fetching = true;
            cancellation = new CancellationTokenSource();
            buttons.Children.Add(ButtonFor("Cancel download", Stop));
        }

        void EndDownload()
        {
            fetching = false;
            if (cancellation != null) cancellation.Dispose();
            cancellation = null;
        }

        // Refreshing must never silently swap in a new package or change the active theme.
        void ReplaceCatalogue(List<WorkshopItem> result)
        {
            var changed = new List<string>();
            foreach (var old in workshop.Items.Where(i => !i.Local).ToArray())
            {
                var index = workshop.Items.IndexOf(old);
                try
                {
                    WorkshopCatalog.MatchSelection(new[] {old}, result);
                    var replacement = result.Single(i => i.Id == old.Id);
                    workshop.Items[index] = replacement;
                    if (workshop.Active == old) workshop.Active = replacement;
                }
                catch (InvalidDataException)
                {
                    workshop.Items.Remove(old);
                    if (workshop.Active == old) KeepTheme();
                    changed.Add(old.Name);
                }
            }
            catalogue = result;
            Options();
            if (changed.Count > 0)
                Note("These packages changed or were withdrawn. Review them again before adding them.\n" +
                     String.Join(", ", changed), Gold);
        }

        async void LoadCatalogue()
        {
            if (busy) return;
            Working("Connecting to Workshop", "Reading listings and checking the signed catalogue from kerosene.gg.", 3);
            StartDownload();
            var token = cancellation.Token;
            try
            {
                var found = await Task.Run(() => WorkshopCatalog.Load(token));
                token.ThrowIfCancellationRequested();
                ReplaceCatalogue(found);
            }
            catch (OperationCanceledException)
            {
                Options();
            }
            catch (Exception e)
            {
                Options();
                Error(new IOException("Couldn't refresh Workshop. You can still use Offline.\n\n" + e.Message, e));
            }
            finally
            {
                EndDownload();
                busy = false;
                if (closeWhenIdle) Close();
            }
        }

        string WorkshopBlock(WorkshopItem i)
        {
            if (!i.Available || i.SourceOnly)
                return i.SourceOnly ? "Source only" : "Awaiting verification";
            if (i.Api > 3) return "Requires a newer addon API.";
            foreach (var t in selected)
            {
                string target = mode == Mode.Addons ? t.Version : source.Tag;
                if ((!i.Local || (i.Kind == "theme" && Directory.Exists(i.Source))) &&
                    (!Release.Valid(target) || Release.Compare(target, "0.13.5-alpha") < 0))
                    return t.Name + " needs Kerosene 0.13.5 or later for Workshop.";
                if (!String.IsNullOrEmpty(i.Minimum))
                {
                    try
                    {
                        if (!Release.Valid(target) || Release.Compare(target, WorkshopPlan.VersionTag(i.Minimum)) < 0)
                            return t.Name + " needs Kerosene " + i.Minimum + " or later.";
                    }
                    catch (InvalidDataException) { return "Could not verify the required Kerosene version."; }
                }
            }
            return null;
        }

        string WorkshopWarning(WorkshopItem i)
        {
            if (i.Targets.Length > 0 && selected.Any(t => !i.Targets.Contains(t.Family)))
                return "The author hasn't listed support for all selected emulators.";
            if (i.Requires.Length > 0) return "Related packages · " + String.Join(", ", i.Requires);
            return null;
        }

        void WorkshopReview()
        {
            if (busy || selected.Count == 0) return;
            Files.Require(mode != Mode.Addons || workshop.Items.Count > 0, "Choose a Workshop item first.");
            foreach (var i in workshop.Items)
            {
                var reason = WorkshopBlock(i);
                Files.Require(reason == null, i.Name + " · " + reason);
            }
            Files.Require(workshop.Items.Count <= 32 && workshop.Items.Sum(i => i.Bytes) <= 256L * 1024 * 1024,
                "Choose up to 32 items and 256 MB at a time.");
            Review();
        }

        bool? EnabledAddonUpdates()
        {
            return workshop.Consent == true && workshop.CheckStart == true ? autoAddons : null;
        }

        WorkshopOptions InstallationOptions()
        {
            plugins.Clear();
            plugins.AddRange(workshop.Items.Where(i => i.Local && i.Kind == "addon").Select(i => localPlugins[i]));
            return new WorkshopOptions {
                Items = workshop.Items.Where(i => !i.Local || i.Kind == "theme").ToList(),
                Active = workshop.Active, ActiveFile = workshop.ActiveFile,
                Consent = workshop.Consent == savedConsent ? null : workshop.Consent,
                CheckStart = workshop.Consent == true ? workshop.CheckStart : null,
                AutoThemes = workshop.Consent == true && workshop.CheckStart == true ? workshop.AutoThemes : null
            };
        }

        void SummariseWorkshop(List<string> details)
        {
            foreach (var item in workshop.Items.Where(i => !i.Local || i.Kind == "theme"))
            {
                string caption = item.Local ? item.Name + "   ·   Local theme" :
                    item.Name + "   ·   v" + item.Version + "   ·   " + item.Author;
                Add(Text("＋  " + caption, 14, true, Mint));
                if (!item.Local && !String.IsNullOrEmpty(item.Latest) && item.Latest != item.Version)
                    Add(Text("The website lists v" + item.Latest + ". This installation uses the checked version above.",
                             13, false, Gold));
                details.Add(caption + (item.Local ? "\n" + item.Source : "\nSigned catalogue " + item.Sequence));
                foreach (var f in item.Files) details.Add(f.Path + "\nSHA-256  " + f.Hash);
            }
            if (mode == Mode.Addons)
                Add(Text("Your installed core, ViceHook and update preferences stay in place.", 13, false, Muted));
        }

        bool? ReadCommon(string key, bool fallback)
        {
            var values = selected.Select(t => Plan.ReadOption(t, key, fallback)).Distinct().ToArray();
            return values.Length == 1 ? (bool?)values[0] : null;
        }

        void ReadWorkshopSettings()
        {
            // Keep an existing disabled Workshop disabled unless the player opts in again.
            var states = selected.Select(t => Plan.ReadOption(t, "workshop_consent", false) &&
                                              Plan.ReadOption(t, "workshop_enabled", true)).Distinct().ToArray();
            savedConsent = workshop.Consent = states.Length == 1 ? (bool?)states[0] : null;
            workshop.CheckStart = ReadCommon("workshop_check_start", true);
            workshop.AutoThemes = ReadCommon("workshop_auto_themes", true);
        }

        string UpdateDescription()
        {
            string text = "Kerosene update notices " + Flag(updates) + "   ·   ";
            if (workshop.Consent != true)
                return text + (workshop.Consent == false ? "Workshop offline in game" : "Workshop permission unchanged");
            if (workshop.CheckStart != true)
                return text + "Workshop checks at startup " + Flag(workshop.CheckStart);
            return text + "Automatic updates for themes " + Flag(workshop.AutoThemes) +
                   " and addons " + Flag(autoAddons);
        }

        void WorkshopSettings()
        {
            Begin(3, "Update preferences", "These settings apply in game to the selected installations. A dash keeps each current preference.");
            Choice("Check for Kerosene updates", updates, v => updates = v, !updates.HasValue);
            Add(Text("Show a notice. You decide when to install.", 13, false, Muted));
            var consent = Choice("Allow Workshop to connect in game", workshop.Consent, v => workshop.Consent = v,
                                 !workshop.Consent.HasValue);
            Add(Text("Allow requests to kerosene.gg. Leave off to ask on first use.", 13, false, Muted));
            var start = Choice("Check Workshop at startup", workshop.CheckStart, v => workshop.CheckStart = v,
                               !workshop.CheckStart.HasValue);
            var themes = Choice("Update themes automatically", workshop.AutoThemes, v => workshop.AutoThemes = v,
                                !workshop.AutoThemes.HasValue);
            var addons = Choice("Update addons automatically", autoAddons, v => autoAddons = v, !autoAddons.HasValue);
            Add(Text("Only Workshop-managed files are eligible. Addon updates can include new native code.", 13, false, Muted));
            Action refresh = () => {
                start.IsEnabled = workshop.Consent == true;
                themes.IsEnabled = addons.IsEnabled = start.IsEnabled && workshop.CheckStart == true;
            };
            consent.Click += (s, e) => refresh();
            start.Click += (s, e) => refresh();
            refresh();
            Next("Done", Options, Options);
        }

        string SideFolder(bool themes)
        {
            return Path.Combine(app == null ? AppDomain.CurrentDomain.BaseDirectory : app.SourceFolder,
                                themes ? "Themes" : "Addons");
        }

        IEnumerable<string> Nearby(bool themes = false)
        {
            string dir = SideFolder(themes);
            if (!Directory.Exists(dir)) return new string[0];
            Files.NoLinks(dir);
            return Directory.EnumerateFileSystemEntries(dir)
                .Where(s => Directory.Exists(s) || Files.CI.Equals(Path.GetExtension(s), themes ? ".ini" : ".asi"))
                .Take(33).ToArray();
        }

        void ReadLocalFiles(IEnumerable<string> paths, bool themes, bool select)
        {
            var added = new List<WorkshopItem>();
            var replace = new List<WorkshopItem>();
            long total = localItems.Sum(x => x.Bytes);
            var staged = new Dictionary<WorkshopItem, Addon>();
            foreach (var path in paths.Where(p => p != null))
            {
                string full = Files.Full(path);
                if (added.Any(i => Files.CI.Equals(i.Source, full))) continue;
                var previous = localItems.FirstOrDefault(i => Files.CI.Equals(i.Source, full));
                if (previous != null)
                {
                    total -= previous.Bytes;
                    replace.Add(previous);
                }
                WorkshopItem item;
                if (themes)
                    item = WorkshopPlan.OpenTheme(full);
                else
                {
                    var plugin = Addon.Open(full);
                    item = new WorkshopItem {
                        Id = "local-" + Files.Hash(Files.Utf8.GetBytes(full.ToUpperInvariant())),
                        Kind = "addon", Source = plugin.Source, Name = plugin.Name, Data = plugin.Data
                    };
                    staged.Add(item, plugin);
                }
                total += item.Bytes;
                Files.Require(localItems.Count - replace.Count + added.Count < 32 && total <= 256L * 1024 * 1024,
                    "Choose fewer than 33 local items totalling at most 256 MB.");
                added.Add(item);
            }
            // Only replace previous entries once the entire drop has been read successfully.
            foreach (var old in replace)
            {
                var fresh = added.Single(i => Files.CI.Equals(i.Source, old.Source));
                var index = workshop.Items.IndexOf(old);
                if (index >= 0) workshop.Items[index] = fresh;
                if (workshop.Active == old)
                {
                    if (ThemeFiles(fresh).Contains(workshop.ActiveFile)) workshop.Active = fresh;
                    else KeepTheme();
                }
                localPlugins.Remove(old);
                localItems.Remove(old);
            }
            foreach (var kv in staged) localPlugins.Add(kv.Key, kv.Value);
            localItems.AddRange(added);
            if (select) workshop.Items.AddRange(added.Where(i => !workshop.Items.Contains(i) && WorkshopBlock(i) == null));
        }

        void Import(IEnumerable<string> paths, bool themes = false)
        {
            ReadLocalFiles(paths, themes, true);
            offline = true;
            workshopKind = themes ? "theme" : "addon";
            Options();
        }

        void FindNearby()
        {
            var addons = Nearby().ToArray();
            var themes = Nearby(true).ToArray();
            Files.Require(addons.Length + themes.Length > 0,
                          "Place your extracted items beside Setup in either folder.\n" +
                          SideFolder(false) + "\n" + SideFolder(true));
            ReadLocalFiles(addons, false, false);
            ReadLocalFiles(themes, true, false);
            if (addons.Length == 0) workshopKind = "theme";
            if (themes.Length == 0) workshopKind = "addon";
            Options();
        }

        FrameworkElement LocalPicker(bool themes)
        {
            var zone = new Border { Background = Paint("#211C2E"), BorderBrush = Paint("#534461"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 7, 11, 6), AllowDrop = true };
            var group = new StackPanel();
            group.Children.Add(Text(themes ? "Drop .ini files or folders containing theme.ini" :
                                             "Drop .asi files or extracted addon folders", 14, true));
            var row = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            row.Children.Add(ButtonFor("Add files…", () => {
                var picker = new Microsoft.Win32.OpenFileDialog { Multiselect = true,
                    Filter = themes ? "Kerosene themes|*.ini" : "Windows plugins|*.asi" };
                if (picker.ShowDialog(this) == true) Import(picker.FileNames, themes);
            }));
            row.Children.Add(ButtonFor("Add folder…", () =>
                Import(new[] { Browse(themes ? "Choose one theme folder" : "Choose one extracted addon") }, themes)));
            row.Children.Add(ButtonFor("Find nearby", FindNearby));
            group.Children.Add(row);
            zone.Child = group;
            zone.Drop += (s, e) => {
                try
                {
                    if (e.Data.GetDataPresent(DataFormats.FileDrop))
                        Import((string[])e.Data.GetData(DataFormats.FileDrop), themes);
                }
                catch (Exception ex) { Error(ex); }
            };
            return zone;
        }
    }
}
