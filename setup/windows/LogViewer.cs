using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        static string ReadSessionLog()
        {
            string path = SetupLog.LogPath;
            if (String.IsNullOrEmpty(path))
                return null;
            try
            {
                // Setup keeps its writer open and flushes each event. Read a snapshot only.
                using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(file))
                    return reader.ReadToEnd();
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.Security.SecurityException) { return null; }
        }

        void ViewInstallationLog()
        {
            var dialog = CreateLogViewer();
            dialog.Owner = this;
            dialog.ShowDialog();
        }

        internal Window CreateLogViewer()
        {
            string snapshot = ReadSessionLog();
            bool available = !String.IsNullOrWhiteSpace(snapshot);
            var dialog = new Window {
                Title = "Installation log · Kerosene Setup", Icon = Icon,
                FontFamily = FontFamily, FontSize = FontSize, Background = Background,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = Math.Min(780, SystemParameters.WorkArea.Width),
                Height = Math.Min(530, SystemParameters.WorkArea.Height), UseLayoutRounding = true
            };
            var panel = new Grid();
            dialog.Content = new Border {
                Child = panel, BorderBrush = Paint("#51465F"), BorderThickness = new Thickness(1)
            };
            Row(panel, 49);
            Row(panel, 69);
            Row(panel);
            Row(panel, 74);

            var header = new Grid { Background = Paint("#100F19") };
            var brand = Bar();
            brand.Margin = new Thickness(21, 0, 0, 0);
            brand.Children.Add(new Image { Source = Icon, Width = 24, Height = 24 });
            brand.Children.Add(Text("  Kerosene Setup", 14, true));
            Put(header, brand);
            var session = Text("CURRENT SESSION  ·  UTC", 11, true, Coral);
            session.HorizontalAlignment = HorizontalAlignment.Right;
            session.Margin = new Thickness(0, 0, 22, 0);
            Put(header, session);
            Put(header, new Border { Height = 2, Background = Sunset(), VerticalAlignment = VerticalAlignment.Bottom });
            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
                    dialog.DragMove();
            };
            Put(panel, header);
            var heading = Text("Installation log", 25, true);
            heading.Margin = new Thickness(22, 0, 22, 0);
            Put(panel, heading, 0, 1);

            var log = new TextBox {
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"), FontSize = 14,
                Background = Paint("#100F19"), Foreground = Paint(available ? Ink : Muted),
                BorderThickness = new Thickness(0), Padding = new Thickness(12),
                Text = available ? snapshot : "The installation log is unavailable for this session."
            };
            AutomationProperties.SetName(log, "Installation log");
            Put(panel, new Border {
                Margin = new Thickness(22, 0, 22, 0), Child = log, Background = log.Background,
                CornerRadius = new CornerRadius(8), Padding = new Thickness(2),
                BorderThickness = new Thickness(1), BorderBrush = Paint("#40394E")
            }, 0, 2);

            var footer = new DockPanel { Margin = new Thickness(22, 0, 22, 0) };
            var status = Text(available ? "Only this snapshot is copied. Nothing is uploaded." :
                                          "You can continue without a log.", 13, false, Muted);
            status.Margin = new Thickness(0, 0, 12, 0);
            var actions = Bar();
            DockPanel.SetDock(actions, Dock.Right);
            var copy = ButtonFor("Copy log", () =>
            {
                try
                {
                    Clipboard.SetText(snapshot);
                    status.Text = "Log copied to the clipboard.";
                    status.Foreground = Paint(Mint);
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    status.Text = "Clipboard unavailable. Try copying again.";
                    status.Foreground = Paint(Gold);
                }
            });
            copy.IsEnabled = available;
            actions.Children.Add(copy);
            var close = ButtonFor("Close", dialog.Close, true);
            close.IsCancel = true;
            close.Margin = new Thickness(0, 2, 0, 2);
            actions.Children.Add(close);
            footer.Children.Add(actions);
            footer.Children.Add(status);
            Put(panel, footer, 0, 3);
            return dialog;
        }
    }
}
