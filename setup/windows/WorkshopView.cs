using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        // These controls browse metadata only. Network requests need an explicit user action.
        bool offline, staffOnly, checkedOnly;
        string workshopKind = "all", onlineKind = "all", workshopQuery = "", workshopOrder = "Popular";
        double workshopOffset;
        BitmapImage previewBay, previewLogo;

        void ResetWorkshopView()
        {
            offline = staffOnly = checkedOnly = false;
            workshopKind = onlineKind = "all";
            workshopQuery = "";
            workshopOrder = "Popular";
            workshopOffset = 0;
        }

        Button WorkshopButton(string label, Action click, bool quiet = false)
        {
            var b = ButtonFor(label, click, false, quiet);
            b.FontSize = 13;
            b.Padding = new Thickness(10, 4, 10, 5);
            b.MinHeight = 29;
            b.Margin = new Thickness(0);
            return b;
        }

        // Workshop uses the left side of the footer for a selection or theme action.
        void WorkshopFooter(Button extra, string title, Action next, Action back)
        {
            buttons.Children.Add(extra);
            goBack = ButtonFor("Back", back);
            buttons.Children.Add(goBack);
            primary = ButtonFor(title, next, true);
            buttons.Children.Add(primary);
        }

        // Geometry comes exclusively from this local icon set, never from a listing.
        static FrameworkElement WorkshopIcon(string id, string color, double size = 16)
        {
            string path;
            switch (id)
            {
                case "staff": path = "M12 2L15 8.5 22 9.5 17 14.5 18.2 21.5 12 18.1 5.8 21.5 7 14.5 2 9.5 9 8.5Z"; break;
                case "checked": path = "M12 2L3.5 5.5V11Q3.5 18 12 22Q20.5 18 20.5 11V5.5ZM8.5 11.5L11 14 16 9"; break;
                case "online": path = "M22 12A10 10 0 1 1 2 12A10 10 0 0 1 22 12M2 12H22M12 2Q4 12 12 22Q20 12 12 2"; break;
                case "offline": path = "M2 18V5Q2 4 4 4H9L12 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18ZM3 10H21"; break;
                case "search": path = "M18 10A8 8 0 1 1 2 10A8 8 0 0 1 18 10M16 16L22 22"; break;
                case "basket": path = "M2 9H22L19 20H5ZM6 9L10 3M18 9L14 3M10 13V16M14 13V16"; break;
                case "heavy-weight": path = "M2 9V15M22 9V15M8 12H16M4 6H8V18H4ZM16 6H20V18H16Z"; break;
                case "spotify-radio": path = "M2 11V14M6 7V17M10 3V20M14 7V15M18 5V19M22 10V15"; break;
                case "kerosene-multiplayer": path = "M13 8A4 4 0 1 1 5 8A4 4 0 0 1 13 8M2 20A7 6 0 0 1 16 20M16 4A4 4 0 0 1 16 12M18 15Q22 16 22 20"; break;
                case "vehicle-additionals":
                case "car-copy": path = "M2 17V12L5 5H19L22 12V17ZM5 11H19M5 14H7M17 14H19M5 17V20M19 17V20"; break;
                case "stash-bag": path = "M3 9H21V20H3ZM8 9V5H16V9M3 13H21M8 13V16M16 13V16"; break;
                case "wardrobe-unlock": path = "M8 3Q12 9 16 3L22 7 19 12 17 11V21H7V11L5 12 2 7Z"; break;
                case "theme": path = "M2 16H22M5 19H19M8 22H16M5 15A7 7 0 0 1 19 15M12 2V4M3 5L5 7M21 5L19 7M8 12H16"; break;
                default: path = "M4 4H9A3 3 0 0 1 15 4H20V10A3 3 0 1 0 20 16V20H14A3 3 0 1 0 8 20H4Z"; break;
            }
            var brush = Paint(color);
            return new System.Windows.Shapes.Path {
                Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse(path), Stroke = brush, StrokeThickness = size > 20 ? 2 : 1.5,
                Fill = id == "staff" ? brush : null, StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
        }

        static StackPanel WorkshopLabel(string icon, string color, string label, string ink)
        {
            var line = Bar();
            line.Children.Add(WorkshopIcon(icon, color, 14));
            var t = Text(label, 13, true, ink);
            t.Margin = new Thickness(6, 0, 0, 0);
            line.Children.Add(t);
            return line;
        }

        static TextBlock ShortLabel(string text, double size, bool bold, string color)
        {
            var t = Text(text, size, bold, color);
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.TextWrapping = TextWrapping.NoWrap;
            return t;
        }

        static string SizeLabel(long n)
        {
            return n < 1000000 ? Math.Ceiling(n / 1000.0) + " KB" : (n / 1000000.0).ToString("0.0") + " MB";
        }

        static bool EarlierBuild(WorkshopItem item)
        {
            return !item.Local && item.Available && !String.IsNullOrEmpty(item.Latest) &&
                   item.Version != item.Latest;
        }

        static string ItemMeta(WorkshopItem item)
        {
            if (item.Local)
                return "Local  ·  " + Path.GetFileName(item.Source);
            var v = String.IsNullOrEmpty(item.Latest) ? item.Version : item.Latest;
            return item.Author + (String.IsNullOrEmpty(v) ? "" : "  ·  v" + v) +
                   (item.Available && !EarlierBuild(item) ? "  ·  " + SizeLabel(item.Bytes) : "");
        }

        static string[] ThemeFiles(WorkshopItem item)
        {
            if (item.Kind != "theme")
                return new string[0];
            IEnumerable<string> paths = item.Local ? (IEnumerable<string>)item.Data.Keys : item.Files.Select(f => f.Path);
            return paths.Where(p => p.IndexOfAny(new[] { '/', '\\' }) < 0 && p.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p == "vice_sunset.ini" ? 0 : 1).ThenBy(p => p, Files.CI).ToArray();
        }

        static string LookName(WorkshopItem item, string file)
        {
            if (String.IsNullOrEmpty(file) || item.Local || Files.CI.Equals(file, "theme.ini"))
                return item.Name;
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                Path.GetFileNameWithoutExtension(file).Replace('_', ' ').Replace('-', ' '));
        }

        Button SourceSwitch(bool local)
        {
            string label = local ? "Offline" : "Online";
            var b = WorkshopButton(label, () =>
            {
                if (offline == local) return;
                if (!offline) onlineKind = workshopKind;
                offline = local;
                workshopKind = local ? (onlineKind == "all" ? "addon" : onlineKind) : onlineKind;
                workshopOffset = 0;
                WorkshopView();
            }, true);
            bool active = local == offline;
            b.Content = WorkshopLabel(local ? "offline" : "online", active ? Coral : Muted, label, active ? Ink : Muted);
            if (active)
            {
                b.Background = Paint("#36293F");
                b.BorderBrush = Paint("#5B4057");
                AutomationProperties.SetItemStatus(b, "Selected");
            }
            return b;
        }

        void WorkshopView()
        {
            Begin(3, null, null);
            var head = new Grid();
            Put(head, Text("Workshop", 31, true));
            var switches = Bar();
            switches.Children.Add(SourceSwitch(false));
            switches.Children.Add(SourceSwitch(true));
            Put(head, new Border { HorizontalAlignment = HorizontalAlignment.Right, Background = Paint("#100D18"),
                                   BorderBrush = Paint("#372F46"), BorderThickness = new Thickness(1),
                                   Padding = new Thickness(3), CornerRadius = new CornerRadius(10), Child = switches });
            Add(head, 0, 1);
            var sub = new DockPanel();
            var actions = Bar();
            if (!offline && catalogue != null)
                actions.Children.Add(WorkshopButton("Refresh", LoadCatalogue, true));
            if (mode != Mode.Addons)
            {
                var prefs = WorkshopButton("Updates", WorkshopSettings, true);
                prefs.Foreground = Paint("#FF8DA6");
                actions.Children.Add(prefs);
            }
            DockPanel.SetDock(actions, Dock.Right);
            sub.Children.Add(actions);
            var hint = offline ? (workshop.Items.Any(i => !i.Local) ? "Online picks kept. Check your selection below."
                                                                    : "Select local files or find folders beside Setup.")
                               : (catalogue == null ? "Optional downloads from kerosene.gg"
                                                    : "kerosene.gg  ·  " + String.Join(", ", selected.Select(t => t.Name)));
            sub.Children.Add(ShortLabel(hint, 13, false, Muted));
            Add(sub, 0, 3);

            var tray = WorkshopButton("Your selection", SelectionTray, true);
            WorkshopFooter(tray, "Review   →", WorkshopReview, Locations);
            var countText = workshop.Items.Count + " selected   ›";
            tray.Content = WorkshopLabel("basket", Coral, countText, workshop.Items.Count > 0 ? "#FF90A7" : Muted);
            tray.Margin = new Thickness(0, 0, Math.Max(0, Math.Min(Width, 610) - 351), 0);
            AutomationProperties.SetItemStatus(tray, countText);
            primary.IsEnabled = (mode != Mode.Addons || workshop.Items.Any()) &&
                                workshop.Items.All(i => i.Available && WorkshopBlock(i) == null);

            if (!offline && catalogue == null)
            {
                var panel = new StackPanel();
                panel.Children.Add(WorkshopLabel("online", Coral, "Online Workshop", Ink));
                var message = Text("Load addon and theme listings from kerosene.gg. Setup checks the signed catalogue before offering downloads. You choose what to add.", 14, false, Muted);
                message.Margin = new Thickness(0, 9, 0, 12);
                panel.Children.Add(message);
                var connect = ButtonFor("Connect to Workshop", LoadCatalogue, true);
                connect.HorizontalAlignment = HorizontalAlignment.Left;
                panel.Children.Add(connect);
                Add(new Border { Child = panel, CornerRadius = new CornerRadius(12), Background = Paint("#221D30"),
                                 Padding = new Thickness(20), BorderBrush = Paint("#4E3C57"),
                                 BorderThickness = new Thickness(1) }, 18, 16);
                Add(Text(mode == Mode.Addons ? "Use Offline for local addons and themes." :
                         "Use Offline for local files or continue to Review to skip Workshop.", 13, false, Muted));
                return;
            }
            if (!offline && !String.IsNullOrEmpty(WorkshopCatalog.Notice))
                Note(WorkshopCatalog.Notice, Gold);

            WorkshopBrowser();
        }

        // Scope the dark scrollbar to the catalogue, leaving other Windows controls alone.
        static readonly Style WorkshopScrollStyle = (Style)XamlReader.Parse(
            @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                     xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
                <Setter Property='Width' Value='11'/>
                <Setter Property='Template'>
                  <Setter.Value>
                    <ControlTemplate TargetType='ScrollBar'>
                      <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
                        <Track.DecreaseRepeatButton>
                          <RepeatButton Opacity='0' Command='ScrollBar.PageUpCommand'/>
                        </Track.DecreaseRepeatButton>
                        <Track.Thumb>
                          <Thumb>
                            <Thumb.Template>
                              <ControlTemplate TargetType='Thumb'>
                                <Border x:Name='thumb' Margin='2,1' CornerRadius='4' Background='#514661'/>
                                <ControlTemplate.Triggers>
                                  <Trigger Property='IsMouseOver' Value='True'>
                                    <Setter TargetName='thumb' Property='Background' Value='#A78EBF'/>
                                  </Trigger>
                                </ControlTemplate.Triggers>
                              </ControlTemplate>
                            </Thumb.Template>
                          </Thumb>
                        </Track.Thumb>
                        <Track.IncreaseRepeatButton>
                          <RepeatButton Opacity='0' Command='ScrollBar.PageDownCommand'/>
                        </Track.IncreaseRepeatButton>
                      </Track>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>");

        void WorkshopBrowser()
        {
            var tabs = Bar();
            var counts = new Dictionary<string, TextBlock>();
            foreach (var kind in offline ? new[] { "addon", "theme" } : new[] { "all", "addon", "theme" })
            {
                string label = kind == "all" ? "All" : kind == "theme" ? "Themes" : "Addons";
                var tab = WorkshopButton(label, () =>
                {
                    workshopKind = kind;
                    workshopOffset = 0;
                    WorkshopView();
                }, true);
                bool active = workshopKind == kind;
                var group = Bar();
                if (kind != "all") group.Children.Add(WorkshopIcon(kind, active ? Coral : Muted, 14));
                var caption = Text(label, 14, true, active ? Ink : Muted);
                caption.Margin = new Thickness(kind == "all" ? 0 : 6, 0, 7, 0);
                group.Children.Add(caption);
                counts[kind] = Text("", 12, true, active ? "#FF90A6" : Muted);
                group.Children.Add(new Border { CornerRadius = new CornerRadius(5), Child = counts[kind],
                    Background = Paint(active ? "#482235" : "#302B3F"), Padding = new Thickness(5, 1, 5, 1) });
                tab.Content = group;
                if (active) AutomationProperties.SetItemStatus(tab, "Selected");
                tabs.Children.Add(new Border { BorderThickness = new Thickness(0, 0, 0, 3),
                    BorderBrush = active ? Sunset() : Brushes.Transparent, Child = tab, Margin = new Thickness(0, 0, 8, 0) });
            }
            Add(new Border { Child = tabs, BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Paint("#342E41") }, 0, 9);

            var listing = new StackPanel();
            var list = new ScrollViewer { Content = listing, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                                          VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                          Height = Math.Max(135, Height - (offline ? 413 : 398)) };
            list.Resources.Add(typeof(ScrollBar), WorkshopScrollStyle);
            AutomationProperties.SetName(list, "Workshop listings");
            var total = Text("", 12, false, Muted);
            total.HorizontalAlignment = HorizontalAlignment.Right;
            Action update = () =>
            {
                var terms = workshopQuery.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                var hits = offline ? localItems : catalogue.Where(i => (!staffOnly || i.Staff) && (!checkedOnly || i.Checked) &&
                    MatchesSearch(i, terms)).ToList();
                foreach (var entry in counts)
                    entry.Value.Text = hits.Count(i => entry.Key == "all" || i.Kind == entry.Key).ToString();
                var filtered = hits.Where(i => workshopKind == "all" || i.Kind == workshopKind);
                if (!offline)
                    filtered = workshopOrder == "Popular" ? filtered.OrderByDescending(i => i.Downloads) :
                               workshopOrder == "Updated" ? filtered.OrderByDescending(i => i.Updated, StringComparer.Ordinal) :
                                                            filtered.OrderBy(i => i.Name, Files.CI);
                listing.Children.Clear();
                int count = 0;
                foreach (var i in filtered)
                {
                    count++;
                    listing.Children.Add(ListingRow(i));
                    if (workshopKind != "theme") continue;
                    var options = ThemeFiles(i);
                    if (options.Length > 1) listing.Children.Add(ThemeSamples(i, options));
                }
                total.Text = count + (count == 1 ? " result" : " results");
                if (count == 0)
                {
                    var empty = Bar();
                    empty.HorizontalAlignment = HorizontalAlignment.Center;
                    empty.Margin = new Thickness(0, 15, 0, 0);
                    empty.Children.Add(Text(offline ? "No local " + workshopKind + "s yet. Try Find nearby." : "No matches.   ",
                                            13, false, Muted));
                    if (!offline)
                        empty.Children.Add(WorkshopButton("Reset filters", () =>
                        {
                            workshopQuery = "";
                            staffOnly = checkedOnly = false;
                            workshopOffset = 0;
                            WorkshopView();
                        }));
                    listing.Children.Add(empty);
                }
                list.ScrollToTop();
            };

            if (offline) Add(LocalPicker(workshopKind == "theme"));
            else
            {
                Add(SearchControls(update), 0, 6);
                var line = new Grid();
                var filters = Bar();
                filters.Children.Add(WorkshopFilter("Staff pick", "staff", Gold, staffOnly, value => staffOnly = value, update));
                filters.Children.Add(WorkshopFilter("Verified by the team", "checked", Mint, checkedOnly, value => checkedOnly = value, update));
                Put(line, filters);
                Put(line, total);
                Add(line, 0, 7);
            }
            Add(list, 0, 0);
            update();
            if (workshopOffset > 0) list.ScrollToVerticalOffset(workshopOffset);
            list.ScrollChanged += (s, e) => { if (e.OriginalSource == list) workshopOffset = list.VerticalOffset; };
        }

        static bool MatchesSearch(WorkshopItem i, string[] words)
        {
            if (words.Length == 0) return true;
            string terms = i.Name + " " + i.Author + " " + i.Summary + " " + i.Tags + " " +
                           String.Join(" ", ThemeFiles(i).Select(p => LookName(i, p)));
            return words.All(w => terms.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        Grid SearchControls(Action update)
        {
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(119) });
            var search = Columns(29);
            Put(search, WorkshopIcon("search", Muted, 14));
            var input = new TextBox {
                Text = workshopQuery, Foreground = Paint(Ink), CaretBrush = Paint(Ink),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center, FontSize = 13, MaxLength = 128
            };
            AutomationProperties.SetName(input, "Search Workshop");
            var hint = Text("Search " + (workshopKind == "all" ? "Workshop" : workshopKind + "s"), 13, false, Muted);
            hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(3, 0, 0, 0);
            hint.Visibility = workshopQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            var frame = new Border { Child = search, Background = Paint("#100E19"), Padding = new Thickness(2, 2, 6, 2),
                                     CornerRadius = new CornerRadius(8), Height = 35,
                                     BorderThickness = new Thickness(1), BorderBrush = Paint("#40394E") };
            input.IsKeyboardFocusedChanged += (s, e) => frame.BorderBrush = Paint(input.IsKeyboardFocused ? Coral : "#40394E");
            input.TextChanged += (s, e) =>
            {
                workshopQuery = input.Text;
                hint.Visibility = workshopQuery.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                update();
            };
            Put(search, input, 1);
            Put(search, hint, 1);
            Put(line, frame);
            var menu = new ContextMenu { Placement = PlacementMode.Bottom, MinWidth = 112 };
            var sort = WorkshopButton("Sort listings", () => menu.IsOpen = true);
            menu.PlacementTarget = sort;
            sort.Margin = new Thickness(8, 0, 0, 0);
            Action setLabel = () =>
            {
                sort.Content = workshopOrder + "    ▾";
                AutomationProperties.SetItemStatus(sort, workshopOrder);
            };
            setLabel();
            foreach (var key in new[] { "Popular", "Updated", "Name" })
            {
                var item = new MenuItem { Header = key, IsChecked = workshopOrder == key };
                item.Click += (s, e) =>
                {
                    workshopOrder = key;
                    foreach (MenuItem option in menu.Items) option.IsChecked = option == item;
                    setLabel();
                    update();
                };
                menu.Items.Add(item);
            }
            Put(line, sort, 1);
            return line;
        }

        Button WorkshopFilter(string label, string icon, string color, bool active, Action<bool> set, Action update)
        {
            Action draw = null;
            var b = WorkshopButton(label, () =>
            {
                active = !active;
                set(active);
                draw();
                update();
            });
            b.Margin = new Thickness(0, 0, 8, 0);
            b.ToolTip = icon == "staff" ? "Featured by the Workshop staff" :
                                          "Checked by the team and scanned for the displayed website version";
            draw = () =>
            {
                b.BorderBrush = Paint(active ? color : "#40394E");
                b.Background = Paint(active ? (icon == "staff" ? "#3F3024" : "#183735") : "#191624");
                b.Content = WorkshopLabel(icon, color, label, active ? color : Ink);
                AutomationProperties.SetItemStatus(b, active ? "On" : "Off");
            };
            draw();
            return b;
        }

        static Color WorkshopColor(string rgb)
        {
            // Only permit literal swatches. A WPF brush converter also accepts resource references.
            return (Color)ColorConverter.ConvertFromString(
                Regex.IsMatch(rgb ?? "", @"\A#[a-fA-F0-9]{6}\z") ? rgb : "#FF527D");
        }

        static Brush Blend(string first, string second, double angle = 0)
        {
            return new LinearGradientBrush(WorkshopColor(first), WorkshopColor(second), angle);
        }

        static Border Cover(WorkshopItem item)
        {
            bool theme = item.Kind == "theme";
            string tint = item.Id == "heavy-weight" ? "#FFA466" : item.Id == "spotify-radio" ? Mint :
                          item.Id == "kerosene-multiplayer" ? "#B893FF" :
                          item.Id == "vehicle-additionals" || item.Id == "car-copy" ? "#84BFFF" : "#FF8DB3";
            var swatch = item.Swatches;
            Brush gradient = theme ? Blend("#592249", "#ED728A", 65) : Blend("#382942", "#171123", 65);
            if (theme && swatch.Length > 1)
            {
                var colors = (LinearGradientBrush)Blend(swatch.Last(), swatch[0], 70);
                colors.GradientStops.Add(new GradientStop(WorkshopColor(swatch[1]), .65));
                gradient = colors;
            }
            return new Border { Background = gradient, Child = WorkshopIcon(theme ? "theme" : item.Id, theme ? Ink : tint, 26),
                                Height = 53, Width = 53, CornerRadius = new CornerRadius(9),
                                HorizontalAlignment = HorizontalAlignment.Left };
        }

        static void Badge(Panel box, string icon, string label, string color)
        {
            var glyph = WorkshopIcon(icon, color, 14);
            glyph.ToolTip = label;
            glyph.Margin = new Thickness(6, 0, 0, 0);
            AutomationProperties.SetName(glyph, label);
            DockPanel.SetDock(glyph, Dock.Right);
            box.Children.Add(glyph);
        }

        Border ListingRow(WorkshopItem item)
        {
            bool picked = workshop.Items.Contains(item), theme = item.Kind == "theme";
            string blocked = item.Available ? WorkshopBlock(item) : item.SourceOnly ? "Source only" : "Awaiting verification";
            string warning = WorkshopWarning(item);
            string description = blocked ?? (EarlierBuild(item) ? "Checked build available  ·  v" + item.Version : warning);
            if (description == null)
                description = item == workshop.Active ? "On launch  ·  " + LookName(item, workshop.ActiveFile) :
                              theme ? (ThemeFiles(item).Length > 1 ? "Preview " + ThemeFiles(item).Length + " looks   ›" :
                                                                    "Preview theme   ›") :
                              item.Local ? item.Source : item.Summary;
            var bar = new DockPanel();
            bool more = !item.Available || (EarlierBuild(item) && !picked);
            Action details = () => ListingDetails(item, item == workshop.Active ? workshop.ActiveFile : null);
            var action = WorkshopButton(more ? "More about " + item.Name : (picked ? "Remove " : "Add ") + item.Name,
                () =>
                {
                    if (more) details();
                    else
                    {
                        SelectItem(item, !picked);
                        WorkshopView();
                    }
                });
            action.Width = action.Height = 34;
            action.VerticalAlignment = VerticalAlignment.Center;
            action.Margin = new Thickness(6, 0, 11, 0);
            action.Padding = new Thickness(0);
            action.Content = Text(picked ? "✓" : more ? "›" : blocked != null ? "—" : "＋",
                                  more ? 23 : 17, false, picked ? "#181022" : more ? Muted : "#FF829C");
            action.Background = Paint(picked ? "#FF7794" : more ? "#211C2D" : "#352035");
            action.BorderBrush = Paint(picked ? "#FF7794" : more ? "#211C2D" : "#773858");
            action.IsEnabled = more || picked || blocked == null;
            if (blocked != null) action.ToolTip = blocked;
            DockPanel.SetDock(action, Dock.Right);
            bar.Children.Add(action);

            var content = Columns(65);
            Put(content, Cover(item));
            var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
            if (item.Checked) Badge(title, "checked", "Verified by the team · Checked & scanned", Mint);
            if (item.Staff) Badge(title, "staff", "Staff pick", "#FFCA72");
            title.Children.Add(ShortLabel(item.Name, 15, true, Ink));
            copy.Children.Add(title);
            copy.Children.Add(ShortLabel(ItemMeta(item), 12, false, Muted));
            copy.Children.Add(ShortLabel(description, 12.5, false,
                blocked != null || warning != null ? Gold : theme || EarlierBuild(item) ? "#FF92A9" : "#D3CDE0"));
            Put(content, copy, 1);
            var about = WorkshopButton("Details for " + item.Name, details, true);
            about.Content = content;
            about.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            about.Padding = new Thickness(9, 6, 2, 6);
            AutomationProperties.SetHelpText(about, ItemMeta(item) + ". " + description +
                (item.Staff ? ". Staff pick" : "") + (item.Checked ? ". Verified by the team" : ""));
            bar.Children.Add(about);
            return new Border { Child = bar, Margin = new Thickness(0, 1, 4, 5), CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1), BorderBrush = Paint(picked ? "#BA4D70" : "#3A3147"),
                Background = Paint(picked ? "#302035" : "#211C2D") };
        }

        void SelectItem(WorkshopItem item, bool add, string look = null)
        {
            if (add)
            {
                Files.Require(item.Available, "This listing has no installable package.");
                var reason = WorkshopBlock(item);
                Files.Require(reason == null, reason);
                if (look != null)
                    Files.Require(ThemeFiles(item).Contains(look), "Choose an available look.");
                if (!workshop.Items.Contains(item)) workshop.Items.Add(item);
                if (look != null)
                {
                    workshop.Active = item;
                    workshop.ActiveFile = look;
                }
            }
            else
            {
                workshop.Items.Remove(item);
                if (workshop.Active == item) KeepTheme();
            }
        }

        void KeepTheme()
        {
            workshop.Active = null;
            workshop.ActiveFile = null;
        }

        void SelectionTray()
        {
            Begin(3, "Your selection", "Applies to " + String.Join(", ", selected.Select(t => t.Name)) + ".");
            if (workshop.Items.Count == 0)
                Note("Choose addons or themes from either source. Switching between Online and Offline keeps your picks.");
            foreach (var item in workshop.Items)
            {
                var entry = new DockPanel();
                var remove = WorkshopButton("Remove " + item.Name, () =>
                {
                    SelectItem(item, false);
                    SelectionTray();
                });
                remove.Content = "Remove";
                remove.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(remove, Dock.Right);
                entry.Children.Add(remove);
                var caption = new StackPanel();
                caption.Children.Add(Text(item.Name, 15, true));
                caption.Children.Add(Text((item.Local ? "Local" : "Online  ·  v" + item.Version) + "  ·  " + item.Kind +
                                          "  ·  " + SizeLabel(item.Bytes), 13, false, Muted));
                if (item == workshop.Active)
                    caption.Children.Add(Text("On launch  ·  " + LookName(item, workshop.ActiveFile), 13, true, Mint));
                var message = WorkshopBlock(item) ?? WorkshopWarning(item);
                if (!String.IsNullOrEmpty(message)) caption.Children.Add(Text(message, 13, false, Gold));
                entry.Children.Add(caption);
                Add(entry, 2, 11);
            }
            if (workshop.Active != null)
                Add(WorkshopButton("Keep current theme", () => { KeepTheme(); SelectionTray(); }));
            if (workshop.Items.Any(i => !i.Local))
                Note("Online picks remain selected in Offline. Remove them here for a local-only installation.");
            Next("Done", WorkshopView, WorkshopView);
        }

        static string[] ThemeColors(WorkshopItem item, string file)
        {
            // Use representative colours from the pack descriptions until files are downloaded.
            if (item.Id == "leonida-nights")
            {
                if (file == "pastel_dusk.ini") return new[] { "#C89EFF", "#FFB397", "#87FFD0" };
                if (file == "soft_sunset.ini") return new[] { "#FF8874", "#C894F9", "#8EECD2" };
                if (file == "vice_sunset.ini") return new[] { "#FF277B", "#FF8B3F", "#4DF3FF" };
            }
            var c = item.Swatches;
            return new[] { c.Length > 0 ? c[0] : "#FF277B", c.Length > 1 ? c[1] : "#FF8B3F",
                           c.Length > 0 ? c[0] : "#4DF3FF" };
        }

        ImageBrush PreviewArt()
        {
            if (previewBay == null) previewBay = Picture("bay.png");
            return new ImageBrush(previewBay) { Stretch = Stretch.UniformToFill };
        }

        FrameworkElement ThemeSamples(WorkshopItem item, string[] files)
        {
            var grid = new UniformGrid { Columns = Math.Min(3, files.Length), Margin = new Thickness(0, 0, 0, 6) };
            foreach (var file in files)
            {
                var palette = ThemeColors(item, file);
                var label = LookName(item, file);
                var b = WorkshopButton("Preview " + label, () => ListingDetails(item, file), true);
                b.Padding = new Thickness(4);
                b.Margin = new Thickness(0, 0, 4, 3);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.BorderBrush = Paint("#382F48");
                var sample = new StackPanel();
                var mood = new Grid { Background = PreviewArt(), Height = 61 };
                Put(mood, new Border { Background = Blend(palette[0], palette[1]), Opacity = .29 });
                Put(mood, new Border { Height = 7, Margin = new Thickness(9, 0, 9, 7), CornerRadius = new CornerRadius(4),
                                       VerticalAlignment = VerticalAlignment.Bottom, Background = Blend(palette[0], palette[1]) });
                sample.Children.Add(mood);
                sample.Children.Add(ShortLabel(label + "   ›", 12, true, Ink));
                b.Content = sample;
                grid.Children.Add(b);
            }
            return grid;
        }

        FrameworkElement PreviewMenu(WorkshopItem item, string file)
        {
            if (previewLogo == null) previewLogo = Picture("logo.png");
            var palette = ThemeColors(item, file);
            var art = new Grid { Background = PreviewArt(), Height = 195 };
            Put(art, new Border { Background = Blend(palette[0], palette[1]), Opacity = .32 });
            var inner = new StackPanel();
            inner.Children.Add(new Image { Source = previewLogo, Width = 157, Height = 43, Stretch = Stretch.Uniform });
            var section = new Grid();
            Put(section, Text("MAIN MENU", 13, true));
            var pos = Text("1 / 16", 12, true);
            pos.HorizontalAlignment = HorizontalAlignment.Right;
            Put(section, pos);
            inner.Children.Add(section);
            foreach (var name in new[] { "Player", "Vehicle", "Workshop" })
            {
                bool first = name == "Player";
                var key = new Grid();
                Put(key, Text(name, 12, true));
                var arrow = Text("›", 14, true);
                arrow.HorizontalAlignment = HorizontalAlignment.Right;
                Put(key, arrow);
                var row = new Grid();
                if (first)
                    Put(row, new Border { Background = Blend(palette[0], palette[1]), CornerRadius = new CornerRadius(10), Opacity = .64 });
                key.Margin = new Thickness(9, 2, 9, 3);
                Put(row, key);
                inner.Children.Add(row);
            }
            Put(art, new Border { Width = 220, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(10),
                                  BorderThickness = new Thickness(0, 0, 0, 2), BorderBrush = new SolidColorBrush(WorkshopColor(palette[2])),
                                  Child = inner, CornerRadius = new CornerRadius(9), Background = Paint("#E51C1026") });
            return art;
        }

        void ListingDetails(WorkshopItem item, string look)
        {
            bool theme = item.Kind == "theme", selectedItem = workshop.Items.Contains(item);
            Begin(3, item.Name, ItemMeta(item));
            var badges = new WrapPanel();
            if (item.Staff)
            {
                var staff = WorkshopLabel("staff", Gold, "Staff pick", Gold);
                staff.Margin = new Thickness(0, 0, 16, 0);
                badges.Children.Add(staff);
            }
            if (item.Checked)
                badges.Children.Add(WorkshopLabel("checked", Mint, "Verified by the team · Checked & scanned", Mint));
            if (badges.Children.Count > 0) Add(badges);
            if (EarlierBuild(item))
                Note("The website lists v" + item.Latest + ". Setup offers the checked and scanned build v" +
                     item.Version + " (" + SizeLabel(item.Bytes) + ") from the signed catalogue.", Gold);
            if (item.Local) Add(Text(item.Source, 13, false, Muted));
            if (theme)
            {
                var files = ThemeFiles(item);
                if (look == null || !files.Contains(look)) look = files.FirstOrDefault();
                Add(PreviewMenu(item, look));
                if (files.Length > 1)
                {
                    var variants = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
                    foreach (var file in files)
                    {
                        var v = WorkshopButton(LookName(item, file), () => ListingDetails(item, file));
                        v.Margin = new Thickness(4, 0, 4, 3);
                        if (file == look)
                        {
                            v.Foreground = Paint("#FF98AE");
                            v.BorderBrush = Paint(Coral);
                        }
                        variants.Children.Add(v);
                    }
                    Add(variants);
                }
                string palette = item.Swatches.Length > 0 ? "Illustrative palette preview." : "Illustration with sample colours.";
                Add(Text(palette + (files.Length > 1 ? " One pack installs all " + files.Length + " looks." : "") +
                         (look == null ? "" : " Choose one look for the next launch."), 13, false, Muted));
            }
            else
            {
                if (!String.IsNullOrWhiteSpace(item.Summary)) Add(Text(item.Summary, 14));
                if (!item.Local)
                {
                    string family = item.Targets.Length == 0 ? "No restriction listed" : String.Join(", ", item.Targets);
                    string minimum = String.IsNullOrEmpty(item.Minimum) ? "Unspecified" : item.Minimum;
                    Add(Text("Package family  ·  " + family + "\nKerosene minimum  ·  " + minimum +
                             "\nCatalogue downloads  ·  " + item.Downloads.ToString("N0"), 14, false, Muted));
                }
                if (item.Available)
                    Note("Addons run native code in your game. Only add plugins you trust. They load when you next launch the game.");
            }
            if (!item.Available)
            {
                Note(item.SourceOnly ? "Source only. There is no installable package." :
                                       "Awaiting verification. No package in the signed catalogue.", Gold);
                if (Regex.IsMatch(item.Id ?? "", @"\A[a-zA-Z0-9_-]+\z"))
                {
                    string url = "https://kerosene.gg/workshop/" + item.Kind + "s/" + item.Id + "/";
                    var copy = WorkshopButton("Copy Workshop link", () => Clipboard.SetText(url));
                    copy.ToolTip = url;
                    Add(copy);
                }
                Next("Done", WorkshopView, WorkshopView);
                return;
            }
            var reason = WorkshopBlock(item);
            var warning = WorkshopWarning(item);
            if (reason != null || warning != null) Note(reason ?? warning, Gold);
            if (item.Requires.Length > 0) Add(Text("Requirements  ·  " + String.Join(", ", item.Requires), 13, false, Muted));

            string label = selectedItem ? "Remove selection" : EarlierBuild(item) ? "Add v" + item.Version :
                           !theme ? "Add to selection" : ThemeFiles(item).Length > 1 ? "Add pack" : "Add theme";
            Action toggle = () =>
            {
                SelectItem(item, !selectedItem);
                WorkshopView();
            };
            if (!theme || look == null)
            {
                Next(label, toggle, WorkshopView);
                primary.IsEnabled = selectedItem || reason == null;
                return;
            }
            var pick = ButtonFor(label, toggle);
            pick.IsEnabled = selectedItem || reason == null;
            bool active = item == workshop.Active && workshop.ActiveFile == look;
            WorkshopFooter(pick, active ? "Keep current theme" : "Use on launch", () =>
            {
                if (active) KeepTheme();
                else SelectItem(item, true, look);
                WorkshopView();
            }, WorkshopView);
            primary.IsEnabled = active || reason == null;
        }
    }
}
