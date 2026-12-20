using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using Path = System.IO.Path;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        readonly Discovery discovery;
        Release source = new Release();
        List<Target> targets = new List<Target>();
        readonly List<Target> selected = new List<Target>();
        readonly List<Addon> plugins = new List<Addon>();
        Mode mode;
        bool? updates, autoAddons;
        bool accepted, fromManage;
        Plan plan;
        string[] notices;
        readonly HashSet<string> manualFolders = new HashSet<string>(Files.CI);
        readonly HashSet<string> optionTargets = new HashSet<string>(Files.CI);
        readonly Dictionary<string, string> optionSettings = new Dictionary<string, string>(Files.CI);
        string pendingPath = "";

        void Welcome()
        {
            if (source.Tag != Release.Bundled) source = new Release();
            Begin(0, null, null);
            Add(Text("Welcome to", 40, true), 0, 0);
            var title = Text("Kerosene Setup", 40, true);
            title.Foreground = Sunset();
            Add(title, 0, 12);
            Add(Text(
                    "For offline story mode. Choose what to set up, then review the changes before anything is installed.",
                    16, false, Muted),
                0, 22);
            primary = Card("＋", "Install Kerosene", "Install the menu, ViceHook and optional Workshop items.",
                           () => Start(Mode.Install));
            primary.Background = Paint("#39212F");
            primary.BorderBrush = Paint("#BC5565");
            Card("◇", "Workshop", "Install addons and themes for an existing copy.",
                 () => Start(Mode.Addons));
            Card("↻", "Manage installations", "Check for updates, repair or uninstall an existing copy.",
                 Manage);
            Add(Text(Count() + "  ·  Replaced files are backed up.", 13, false, Muted), 8);
            if (app != null && !app.Completed)
                buttons.Children.Add(ButtonFor("Windows app…", WindowsOptions));
            buttons.Children.Add(ButtonFor("Close", Close, false, true));
        }

        string Count()
        {
            return targets.Count + (targets.Count == 1 ? " location found" : " locations found") + "  ·  " +
                   targets.Count(t => t.Installed) + " installed";
        }

        void Manage()
        {
            Begin(0, "Manage Kerosene", Count() + ". Setup has v" + source.Tag + " available.");
            if (source.Tag != Release.Bundled)
                Add(ButtonFor("Use bundled v" + Release.Bundled + " offline", () => { source = new Release(); Manage(); }));
            Card("↓", "Update Kerosene", "Install the selected release over older copies.",
                 () => Start(Mode.Update, true));
            Card("✧", "Repair installation", "Restore missing files for the matching release.",
                 () => Start(Mode.Repair, true));
            Card("◇", "Workshop", "Add themes and addons without replacing Kerosene.",
                 () => Start(Mode.Addons, true));
            Card("＋", "Add another emulator", "Set up a location without Kerosene.",
                 () => Start(Mode.Install, true));
            Card("−", "Uninstall Kerosene", "Keep personal data, addons and shared loaders.",
                 () => Start(Mode.Remove, true));
            foreach (var t in targets.Where(t => t.Installed))
                Add(Text(t.Name + "  ·  " + t.Version + "\n" + t.Mods, 13, false, Muted));
            Next("Check for updates", async () => await CheckUpdate(), Welcome);
        }

        async Task CheckUpdate()
        {
            Working("Checking for updates",
                    "Checking ACDevkit/Kerosene releases on GitHub. No files will be changed.");
            try
            {
                var latest = await Task.Run(() => Release.Latest());
                source = latest;
                Manage();
                bool can = targets.Any(t => t.Installed && Release.Valid(t.Version) &&
                                            Release.Compare(t.Version, source.Tag) < 0);
                MessageBox.Show(this,
                                "Latest available package   v" + source.Tag + "\n\n" +
                                    (can ? "Choose Update Kerosene to review the older copies."
                                         : "No older, recognised versions were detected."),
                                Title);
            }
            catch (Exception e)
            {
                Manage();
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        void Start(Mode choice, bool manage = false)
        {
            mode = choice;
            SetupLog.Write("game.task mode=" + mode);
            fromManage = manage;
            selected.Clear();
            plugins.Clear();
            ResetWorkshop();
            plan = null;
            accepted = false;
            optionTargets.Clear();
            optionSettings.Clear();
            updates = autoAddons = null;
            pendingPath = "";
            var choices = targets.Where(t => Unavailable(t) == null).ToList();
            if (choices.Count == 1 && mode != Mode.Remove &&
                (mode != Mode.Install || !choices[0].Installed))
                selected.Add(choices[0]);
            if (mode == Mode.Remove || mode == Mode.Addons)
                Locations();
            else
                Terms();
        }

        void Return()
        {
            if (fromManage)
                Manage();
            else
                Welcome();
        }
        void Terms()
        {
            Begin(1, "Licence & notices",
                  "For offline story mode. Read the included licences before continuing.");
            if (notices == null)
            {
                using (var zip = new ZipArchive(new MemoryStream(Release.Resource("larp.zip")),
                                                ZipArchiveMode.Read)) notices =
                    new[] { "Kerosene-LICENSE.txt", "ViceHook-LICENSE.txt", "THIRD-PARTY.txt",
                            "SDL3-LICENSE.txt", "ViceHook-NOTICE.md" }
                        .Select(name =>
                                {
                                    using (var r = new StreamReader(
                                               zip.GetEntry("licenses/" + name).Open())) return r.ReadToEnd();
                                })
                        .ToArray();
                notices[2] += "\r\n\r\n" + Files.Utf8.GetString(Release.Resource("BouncyCastle-LICENSE.md"));
            }
            var doc = new TextBox { IsReadOnly = true,
                                    TextWrapping = TextWrapping.Wrap,
                                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                    Background = Paint("#100D18"),
                                    Foreground = Paint("#DFDBED"),
                                    BorderBrush = Paint("#383244"),
                                    Padding = new Thickness(12),
                                    Text = notices[0],
                                    FontSize = 13,
                                    Height = Math.Min(244, Height * 0.35) };
            AutomationProperties.SetName(doc, "Licence and notices");
            var tabs = new WrapPanel();
            int i = 0;
            foreach (var s in new[] { "Kerosene", "ViceHook", "Third parties", "SDL3", "Notice" })
            {
                int n = i++;
                var b = ButtonFor(s, () =>
                                     {
                                         doc.Text = notices[n];
                                         doc.ScrollToHome();
                                     });
                b.FontSize = 12;
                b.Padding = new Thickness(9, 6, 9, 6);
                tabs.Children.Add(b);
            }
            Add(tabs);
            Add(doc);
            Choice("I accept the licences and understand this is for story mode only.", accepted,
                   v =>
                   {
                       accepted = v == true;
                       primary.IsEnabled = accepted;
                   });
            Next("Choose folders   →", Locations, Return);
            primary.IsEnabled = accepted;
        }

        string Browse(string title)
        {
            using (var f =
                       new Forms.FolderBrowserDialog { Description = title,
                                                       ShowNewFolderButton = false }) return f.ShowDialog() ==
                    Forms.DialogResult.OK
                ? f.SelectedPath
                : null;
        }
        // Match the version checks in Plan before asking for optional components.
        string Unavailable(Target t)
        {
            if (!t.Installed)
                return mode == Mode.Install ? null : "Install Kerosene here first.";
            if (mode == Mode.Addons || mode == Mode.Remove)
                return null;
            if (mode == Mode.Install && fromManage)
                return "Already installed. Choose Update or Repair instead.";
            if (!Release.Valid(t.Version))
                return mode == Mode.Install ? null : "Unknown version. Verify this copy before updating or repairing.";
            int comparison = Release.Compare(t.Version, source.Tag);
            if (comparison > 0)
                return "Newer than this package. Check for updates in Manage installations.";
            if (mode == Mode.Repair && comparison < 0)
                return "Older version. Choose Update to move to v" + source.Tag + ".";
            if (mode == Mode.Update && comparison == 0)
                return "Already up to date with v" + source.Tag + ".";
            return null;
        }

        void AddTarget(string folder)
        {
            if (folder == null)
                return;
            folder = folder.Trim().Trim('"');
            Files.Require(folder.Length != 0, "Paste a folder path or use Browse.");
            var t = discovery.Identify(folder);
            Files.Require(
                t != null,
                "No supported emulator here. Choose the folder containing your emulator or its launcher.");
            var reason = Unavailable(t);
            Files.Require(reason == null, reason);
            manualFolders.Add(Files.Full(folder));
            pendingPath = "";
            var match = targets.FirstOrDefault(x => Files.CI.Equals(x.Mods, t.Mods));
            if (match != null)
            {
                selected.Remove(match);
                targets.Remove(match);
            }
            targets.Insert(0, t);
            selected.Add(t);
            Locations();
        }
        List<Target> IncludeManualFolders(List<Target> found)
        {
            foreach (var folder in manualFolders)
            {
                try
                {
                    var item = discovery.Identify(folder);
                    if (item != null && !found.Any(t => Files.CI.Equals(t.Mods, item.Mods)))
                        found.Add(item);
                }
                catch (InvalidDataException) { /* Never reuse an invalid path. */ }
                catch (IOException) { /* A disconnected drive can be searched again later. */ }
                catch (UnauthorizedAccessException) { /* Do not reuse an inaccessible selection. */ }
            }
            return found;
        }

        void RefreshTargets(List<Target> found, bool repeat)
        {
            var keep = new HashSet<string>(selected.Select(t => t.Mods), Files.CI);
            targets = found;
            selected.Clear();
            if (repeat)
            {
                selected.AddRange(found.Where(t => keep.Contains(t.Mods) && Unavailable(t) == null));
                Locations();
                if (selected.Count < keep.Count)
                    Note("A selected location changed or is no longer available. Check your choices.", Gold);
            }
            else
                Welcome();
        }

        async Task Scan(bool repeat)
        {
            Working("Looking for emulators",
                    "Checking saved launcher locations and common folders on this PC.");
            try
            {
                RefreshTargets(await Task.Run(() => IncludeManualFolders(discovery.Find())), repeat);
                if (!repeat && app != null && app.RemovalRequested && !app.Completed)
                    WindowsOptions();
            }
            catch (Exception e)
            {
                if (repeat)
                    Locations();
                else
                    Welcome();
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }
        void Locations()
        {
            string t = mode == Mode.Addons   ? "Workshop"
                       : mode == Mode.Remove ? "Choose copies to remove"
                       : mode == Mode.Update ? "Choose copies to update"
                       : mode == Mode.Repair ? "Choose copies to repair"
                                             : "Choose emulators";
            Begin(
                2, t,
                mode == Mode.Addons
                    ? "Select one or more existing installations. Your Kerosene version, ViceHook and update preferences stay in place."
                    : "Close the game and choose your emulator folders. Setup will show the changes before it writes files.");
            if (mode != Mode.Addons && source.Tag != Release.Bundled)
                Note("Kerosene v" + source.Tag + " needs a GitHub download, including with local Workshop items. For offline use, go back and choose the bundled version.", Gold);
            var available = targets.Where(x => Unavailable(x) == null).ToList();
            foreach (var item in available)
            {
                string label = item.Name + "   ·   " + (item.Installed ? "Kerosene " + item.Version : "New install");
                var choice = Choice(label, selected.Contains(item), value =>
                {
                    if (value == true && !selected.Contains(item))
                        selected.Add(item);
                    else if (value != true)
                        selected.Remove(item);
                    primary.IsEnabled = selected.Count > 0;
                });
                AutomationProperties.SetName(choice, label + ", " + item.Mods);
                Add(Text(item.Mods, 13, false, Muted), 0, 10);
            }
            var skipped = targets.Where(x => x.Installed && Unavailable(x) != null).ToList();
            foreach (var item in skipped)
                Add(Text(item.Name + "  ·  " + item.Version + "  ·  " + Unavailable(item) + "\n" + item.Mods,
                         13, false, Muted));
            if (available.Count == 0)
            {
                Note(skipped.Count > 0
                         ? "No matching copies. Choose another folder or go back to change the task."
                         : mode == Mode.Install
                             ? "Browse to the folder containing your emulator or launcher."
                             : "No installed copy found. Browse to an emulator or install Kerosene first.",
                     Gold);
                if (mode != Mode.Install && skipped.Count == 0)
                    Add(ButtonFor("Install Kerosene instead", () => Start(Mode.Install)));
                else
                    Add(ButtonFor("Choose another task", Return));
            }
            var line = Bar();
            line.Children.Add(ButtonFor("Browse…", () => AddTarget(Browse("Choose an emulator folder"))));
            line.Children.Add(ButtonFor("Search again", async () => await Scan(true), false, true));
            Add(line, 5);
            var manual = new TextBox { Text = pendingPath,
                                       Background = Paint("#100D18"),
                                       Foreground = Paint(Ink),
                                       BorderBrush = Paint("#40394E"),
                                       Padding = new Thickness(7),
                                       VerticalContentAlignment = VerticalAlignment.Center,
                                       ToolTip = "Paste a local emulator path" };
            AutomationProperties.SetName(manual, "Emulator folder or executable path");
            manual.TextChanged += (s, e) => pendingPath = manual.Text;
            var g = Columns(115);
            var usePath = ButtonFor("Use path", () => AddTarget(manual.Text));
            manual.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    usePath.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
            Put(g, usePath);
            Put(g, manual, 1);
            Add(g);
            Add(Text("You can also paste a folder or executable path above.", 13, false, Muted));
            Next(mode == Mode.Remove ? "Review   →" : "Workshop   →",
                 () =>
                 {
                     if (mode == Mode.Remove)
                     {
                         Review();
                         return;
                     }
                     var paths = selected.Select(x => x.Mods).ToList();
                     bool changed = mode != Mode.Addons && !optionTargets.SetEquals(paths);
                     bool settingsChanged = !changed && mode != Mode.Addons &&
                                            selected.Any(x => !optionSettings.ContainsKey(x.Mods) ||
                                                !Files.CI.Equals(optionSettings[x.Mods], Files.Digest(x.Settings)));
                     bool recheck = changed && optionTargets.Count > 0 || settingsChanged;
                     if (changed || settingsChanged)
                     {
                         updates = Common(false);
                         autoAddons = Common(true);
                         ReadWorkshopSettings();
                         optionTargets.Clear();
                         optionTargets.UnionWith(paths);
                         optionSettings.Clear();
                         foreach (var item in selected)
                             optionSettings[item.Mods] = Files.Digest(item.Settings);
                     }
                     Options();
                     if (recheck)
                         Note(settingsChanged ? "An installation's settings changed. Check the update options again."
                                              : "Your folder selection changed. Check the update options for these folders.",
                              Gold);
                 },
                 () =>
                 {
                     if (mode == Mode.Remove || mode == Mode.Addons)
                         Return();
                     else
                         Terms();
                 });
            primary.IsEnabled = selected.Count > 0;
        }

        bool? Common(bool addon)
        {
            var flags = selected.Select(t => Plan.CheckEnabled(t, addon)).Distinct().ToList();
            return flags.Count == 1 ? (bool ?) flags[0]: null;
        }

        void Working(string headline, string message, int step = 0)
        {
            busy = true;
            Begin(step, headline, message, true);
            Add(new ProgressBar { IsIndeterminate = true, Height = 7, Foreground = Paint(Coral),
                                  Background = Paint("#342A46") },
                16);
        }
        void Stop()
        {
            var pending = cancellation;
            if (pending != null && fetching)
            {
                pending.Cancel();
                return;
            }
            if (pending == null)
            {
                closeWhenIdle = true;
                buttons.Children.Clear();
                buttons.Children.Add(Text("Closing when this check finishes…", 14, false, Gold));
                return;
            }
            if (pending != null && !pending.IsCancellationRequested &&
                (testing || MessageBox.Show(this, "Stop Setup and roll back these changes?", Title,
                                            MessageBoxButton.YesNo, MessageBoxImage.Question,
                                            MessageBoxResult.No) == MessageBoxResult.Yes) &&
                cancellation == pending)
                pending.Cancel();
        }
        void Revise()
        {
            if (mode == Mode.Remove)
                Locations();
            else
                Options();
        }

        async void Review()
        {
            if (app != null && !app.Installed && mode != Mode.Remove)
            {
                WindowsConfirmation(WindowsAction.Install, Review, Revise);
                return;
            }
            var online = workshop.Items.Where(i => !i.Local).ToList();
            SetupLog.Write("game.review mode=" + mode + " targets=" + selected.Count + " online=" + online.Count +
                           " local=" + (workshop.Items.Count - online.Count));
            Working("Preparing your review", online.Count == 0 ?
                    "Checking the selected files. No game changes yet." :
                    "Rechecking the signed catalogue and downloading your selection for verification. No game changes yet.", 4);
            var status = Text("", 13, false, Muted);
            if (online.Count > 0)
            {
                Add(status);
                StartDownload();
            }
            try
            {
                var options = InstallationOptions();
                var token = cancellation == null ? CancellationToken.None : cancellation.Token;
                plan = await Task.Run(() =>
                {
                    if (online.Count > 0)
                    {
                        WorkshopCatalog.RefreshSelection(online, token);
                        foreach (var i in online)
                        {
                            token.ThrowIfCancellationRequested();
                            Dispatcher.Invoke(new Action(() => status.Text = "Checking " + i.Name + "   ·   v" + i.Version));
                            WorkshopCatalog.Download(i, token);
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    if (mode != Mode.Addons && mode != Mode.Remove)
                        foreach (var t in selected.Where(x => optionSettings.ContainsKey(x.Mods)))
                            Files.Require(Files.CI.Equals(optionSettings[t.Mods], Files.Digest(t.Settings)),
                                "Settings changed. Go back to the folder list and review the update preferences again.");
                    return new Plan(discovery.Home, source, mode, selected, plugins, updates, EnabledAddonUpdates(), options);
                });
                token.ThrowIfCancellationRequested();
                SetupLog.Write("game.review ready=true changes=" + plan.Batch.Changes.Count + " applied=false");
                Summary();
            }
            catch (OperationCanceledException)
            {
                SetupLog.Write("game.review cancelled=true");
                Revise();
                Note("Cancelled. No game files were changed.");
            }
            catch (Exception e)
            {
                SetupLog.Failure("game.review", e);
                Revise();
                Error(e);
            }
            finally
            {
                EndDownload();
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        static string Flag(bool? f)
        {
            return f == null ? "unchanged" : f.Value ? "on" : "off";
        }
        void Summary()
        {
            var batch = plan.Batch;
            string verb = mode == Mode.Remove   ? "Uninstall"
                          : mode == Mode.Addons ? "Install selection"
                                                : mode.ToString();
            Begin(4, mode == Mode.Addons ? "Review your selection" : "Ready to " + verb.ToLowerInvariant(),
                  batch.Changes.Count + (batch.Changes.Count == 1 ? " file change." : " file changes.") +
                      " Setup backs up every file it replaces or removes.");
            if (app != null && app.Installed && app.Result == WindowsResult.Verified)
                Note("✓  Windows app verified. Your game changes are waiting for confirmation.", Mint);
            foreach (var t in plan.Targets)
            {
                Add(Text(t.Name + "   ·   " +
                             (mode == Mode.Addons   ? "Keep " + t.Version
                              : mode == Mode.Remove ? "Remove " + t.Version
                                                    : (t.Installed ? t.Version + " → " : "") + "v" +
                                                          source.Tag + " with ViceHook"),
                         15, true));
                Add(Text(t.Mods + (t.Loader == null || mode == Mode.Addons ? "" : "\n" + t.Loader), 13, false,
                         Muted));
            }
            if (mode != Mode.Remove && mode != Mode.Addons)
                Add(Text(UpdateDescription(), 13, false, Muted));
            var details = new List<string>();
            foreach (var plugin in plugins)
            {
                Add(Text("＋  " + plugin.Name + "   ·   " + plugin.Data.Count + " file(s)", 14, true, Mint));
                details.Add(plugin.Source + "\nSHA-256  " + plugin.Digest + "\n");
            }
            SummariseWorkshop(details);
            foreach (string s in batch.Notes.Distinct())
                Note(s);
            foreach (string s in batch.Warnings.Distinct())
                Note(s, Gold);
            details.AddRange(batch.Changes.Select(c => (c.After == null    ? "Remove   "
                                                        : c.Before == null ? "Add   "
                                                                           : "Replace   ") +
                                                       c.Path));
            var list = new TextBox { Text = String.Join("\r\n", details),
                                     TextWrapping = TextWrapping.Wrap,
                                     Height = 162,
                                     IsReadOnly = true,
                                     VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                     Background = Paint("#100D18"),
                                     Foreground = Paint(Muted),
                                     BorderBrush = Paint("#413A50"),
                                     Padding = new Thickness(7),
                                     FontSize = 12 };
            AutomationProperties.SetName(list, "Planned file changes and addon fingerprints");
            Add(new Expander { Header = Text("File list and addon fingerprints", 14, true), Content = list,
                               Foreground = Paint(Ink) },
                4);
            bool trust = !workshop.Items.Any(i => i.Kind == "addon") && plugins.Count == 0, agree = batch.Warnings.Count == 0, remove = mode != Mode.Remove;
            Action allow = () => primary.IsEnabled = trust && agree && remove;
            if (!trust)
                Choice("I trust these addons. Native plugins can run code as my Windows account.", false,
                       v =>
                       {
                           trust = v == true;
                           allow();
                       });
            if (!agree)
                Choice("I approve the replacements listed in the warnings.", false,
                       v =>
                       {
                           agree = v == true;
                           allow();
                       });
            if (!remove)
                Choice("Remove Kerosene from the selected locations and keep my personal files.", false,
                       v =>
                       {
                           remove = v == true;
                           allow();
                       });
            Next(batch.Changes.Count == 0 ? "Finish" : verb, Commit, Revise);
            allow();
        }

        async void Commit()
        {
            if (busy)
                return;
            busy = true;
            SetupLog.Write("game.commit mode=" + mode + " changes=" + plan.Batch.Changes.Count);
            Begin(4, "Applying changes",
                  "Keep the game closed. If you cancel, Setup will attempt to restore the previous files.");
            var progress =
                new ProgressBar { Height = 8, Foreground = Paint(Coral), Background = Paint("#342A46") };
            Add(progress, 20);
            var status = Text("Preparing backups", 14, false, Muted);
            Add(status);
            cancellation = new CancellationTokenSource();
            buttons.Children.Add(ButtonFor("Cancel & roll back", Stop));
            try
            {
                await Task.Run(() =>
                               {
                                   foreach (var t in plan.Targets)
                                       t.CheckClosed();
                                   plan.Batch.Commit((p, m) => Dispatcher.Invoke(
                                                         new Action(() =>
                                                                    {
                                                                        progress.Value = p;
                                                                        status.Text = p + "%   ·   " + m;
                                                                    })),
                                                     cancellation.Token);
                               });
            }
            catch (Exception e)
            {
                SetupLog.Failure("game.commit", e);
                Revise();
                if (!testing && e is OperationCanceledException)
                    MessageBox.Show(this, "Setup cancelled before writing any files.", Title);
                else if (!testing && e is IOException && e.InnerException is OperationCanceledException)
                    MessageBox.Show(this, e.Message, "Setup cancelled · Recovery details",
                                    MessageBoxButton.OK, MessageBoxImage.Warning);
                else
                    Error(e);
                return;
            }
            finally
            {
                busy = false;
                cancellation.Dispose();
                cancellation = null;
            }
            SetupLog.Write("game.complete verified=true changes=" + plan.Batch.Changes.Count);
            Begin(5,
                  mode == Mode.Remove   ? "Kerosene removed"
                  : mode == Mode.Addons ? "Workshop complete"
                                        : "You’re good to go!",
                  plan.Batch.Changes.Count == 0 ? "Your files already matched."
                                                : plan.Batch.Changes.Count + " file changes verified.");
            foreach (var t in plan.Targets)
            {
                Add(Text("✓   " + t.Name + (mode == Mode.Remove ? "" : "    ·    " + t.Key), 17, true, Mint));
                Add(Text(t.Mods, 13, false, Muted));
            }
            if (mode != Mode.Remove)
                Note(
                    "Launch the game as usual. In story mode use the default key above or RB + D-pad Left on Xbox and R1 + Left on PlayStation.");
            else
                Note("Your personal settings and addons were kept.");
            if (workshop.Items.Count > 0)
                Note("Installed   ·   " + String.Join(", ", workshop.Items.Select(i =>
                    i.Name + (i.Local ? "" : " v" + i.Version))) +
                    (workshop.Active == null ? "" : "\nOn launch   ·   " + workshop.ActiveFile), Mint);
            foreach (string note in plan.Batch.Notes.Distinct())
                Note(note);
            if (plan.Batch.Changes.Count != 0)
                Add(Text("Backup index and report\n" + plan.Batch.Backup + @"\files.txt", 13, false, Muted));
            if (mode == Mode.Remove && app != null && app.Installed && !app.Completed)
                buttons.Children.Add(ButtonFor("Remove Setup too…",
                    () => WindowsConfirmation(WindowsAction.Remove, null, WindowsOptions)));
            buttons.Children.Add(ButtonFor("Manage installations", async () =>
                                                                   {
                                                                       await Scan(false);
                                                                       Manage();
                                                                   }));
            buttons.Children.Add(ButtonFor("Finish   ✓", Close, true));
        }
    }
}
