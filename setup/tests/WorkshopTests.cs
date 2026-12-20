using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        static IEnumerable<DependencyObject> Walk(DependencyObject root)
        {
            yield return root;
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach (var descendant in Walk(child)) yield return descendant;
        }
        void ClickWorkshop(string label)
        {
            var control = Walk(page).OfType<Button>().SingleOrDefault(b => AutomationProperties.GetName(b) == label);
            if (control == null || !control.IsEnabled) throw new Exception("Missing or disabled: " + label);
            control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        int VisibleRows()
        {
            return Walk(page).OfType<Button>().Count(b => AutomationProperties.GetName(b).StartsWith("Details for "));
        }
        internal void CheckWorkshop(Target t, string ini, string metadata)
        {
            targets.Add(t);
            Start(Mode.Install);
            Accept();
            Proceed();
            Proceed();
            Tests.Is(!offline && catalogue == null && Walk(page).OfType<Button>()
                .Any(b => AutomationProperties.GetName(b) == "Connect to Workshop"), "online defaults to a connection choice");
            workshop.Consent = true;
            autoAddons = true;
            workshop.CheckStart = false;
            Tests.Is(EnabledAddonUpdates() == null && InstallationOptions().AutoThemes == null,
                     "disabled controls do not save dormant preferences");
            workshop.Consent = false;
            autoAddons = false;
            workshop.CheckStart = true;
            Tests.Is(InstallationOptions().CheckStart == null, "no hidden preference when Workshop consent is off");
            bool live = metadata == null;
            if (live)
            {
                ClickWorkshop("Connect to Workshop");
                WaitForWizard();
                Tests.Is(catalogue != null && !fetching, "live connect finishes in the wizard");
            }
            else
            {
                var signed = WorkshopCatalog.VerifyIndex(File.ReadAllBytes(Path.Combine(metadata, "index.json")),
                                                          File.ReadAllBytes(Path.Combine(metadata, "index.json.sig")));
                ReplaceCatalogue(WorkshopCatalog.JoinListings(signed, File.ReadAllText(Path.Combine(metadata, "site.html")),
                                                                     File.ReadAllText(Path.Combine(metadata, "status.json"))));
            }
            Snapshot(live ? "live" : "workshop");
            Tests.Is(VisibleRows() == catalogue.Count && catalogue.Count > 0, "every listing visible");
            ClickWorkshop("Staff pick");
            Tests.Is(VisibleRows() == catalogue.Count(i => i.Staff), "staff filter");
            ClickWorkshop("Verified by the team");
            Tests.Is(VisibleRows() == catalogue.Count(i => i.Staff && i.Checked), "both badges");
            Snapshot("filters");
            ClickWorkshop("Staff pick");
            Tests.Is(VisibleRows() == catalogue.Count(i => i.Checked), "checked filter");
            ClickWorkshop("Verified by the team");
            ClickWorkshop("Addons");
            Tests.Is(VisibleRows() == catalogue.Count(i => i.Kind == "addon"), "addons only");
            ClickWorkshop("Themes");
            Tests.Is(VisibleRows() == catalogue.Count(i => i.Kind == "theme"), "themes only");
            var search = Walk(page).OfType<TextBox>().Single(b => AutomationProperties.GetName(b) == "Search Workshop");
            search.Text = "leonida nights";
            var theme = catalogue.Single(i => i.Id == "leonida-nights");
            Tests.Is(VisibleRows() > 0 && VisibleRows() < catalogue.Count, "search for pack");
            ClickWorkshop("Details for " + theme.Name);
            ClickWorkshop("Pastel Dusk");
            Snapshot("look");
            Proceed();
            Tests.Is(workshop.Active == theme && workshop.ActiveFile == "pastel_dusk.ini", "use a specific look on launch");
            ClickWorkshop("Offline");
            Import(new[] {ini}, true);
            var local = workshop.Items.Single(i => i.Local);
            SelectItem(local, false);
            File.AppendAllText(ini, "\nname=Updated");
            Import(new[] {ini, ini}, true);
            Tests.Is(workshop.Items.Count == 2 && localItems.Count == 1 && workshop.Items.Single(i => i.Local).Bytes > local.Bytes,
                     "reimport uses fresh bytes and ignores duplicate paths");
            Snapshot("offline");
            ClickWorkshop("Online");
            Tests.Is(workshop.Items.Count == 2 && workshop.Active == theme && !offline, "switching sources preserves selection");
            if (!live)
            {
                var listing = catalogue.First(i => !i.Available);
                try { SelectItem(listing, true); }
                catch (InvalidDataException) {}
                Tests.Is(!workshop.Items.Contains(listing), "listing metadata alone cannot authorize installs");
                SelectItem(theme, false);
                Tests.Is(workshop.Active == null && workshop.Items.Count == 1, "removing a pack clears its launch choice");
                SelectItem(workshop.Items.Single(), true, "Azure.ini");
            }
            else
            {
                var addon = catalogue.Single(i => i.Id == "stash-bag");
                SelectItem(addon, true);
                Console.WriteLine("Live selections: " + addon.Name + " " + addon.Version + " and " + theme.Name + " " + theme.Version);
            }
            Options();
            Proceed();
            Tests.Is(plan != null && !File.Exists(t.Asi), "review completes before any game files are written");
            if (live)
            {
                Tests.Is(!primary.IsEnabled, "online native addon requires trust");
                foreach (var box in page.Children.OfType<CheckBox>())
                {
                    box.IsChecked = true;
                    box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                }
                Snapshot("workshop-review");
            }
            Proceed();
            t.Refresh();
            Tests.Is(t.Installed && Files.Text(t.Settings).Contains(live ? "theme_file=ws:leonida-nights/pastel_dusk.ini" :
                                                                          "theme_file=Azure.ini"), "launch choice saved");
            if (live)
                Tests.Is(File.Exists(Path.Combine(t.Mods, "StashBag.asi")) &&
                         File.Exists(Path.Combine(t.Mods, @"Kerosene\workshop\themes\leonida-nights\pastel_dusk.ini")) &&
                         File.Exists(Path.Combine(t.Mods, @"Kerosene\themes\Azure.ini")) &&
                         File.Exists(Path.Combine(t.Mods, @"Kerosene\workshop\installed.json")) &&
                         File.Exists(Path.Combine(t.Mods, @"Kerosene\workshop\cache\index.json")),
                         "live addon, theme, inventory and cache in temporary target");
        }
    }
}
