using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        internal void CheckViewer(bool enabled)
        {
            Tests.Is(Walk((DependencyObject)Content).OfType<Button>()
                .Any(b => AutomationProperties.GetName(b) == "View installation log"), "log viewer available from header");
            var viewer = CreateLogViewer();
            try
            {
                var content = (DependencyObject)viewer.Content;
                var copy = Walk(content).OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Copy log");
                var text = Walk(content).OfType<TextBox>().Single();
                Tests.Is(text.IsReadOnly && copy.IsEnabled == enabled, "log viewer copy and read-only state");
                if (enabled)
                    Tests.Is(text.Text.Contains("verify.version status=missing") &&
                             text.Text.Contains("verify.wizard status=mismatch") &&
                             text.Text.Contains("verify.verifier status=mismatch") &&
                             text.Text.Contains("verify.result status=Verified") &&
                             text.Text.Contains("failure stage=verify.registration") &&
                             !text.Text.Contains("SECRET"), "viewer reads exact reasons and omits exception details");
            }
            finally { viewer.Close(); }
        }
    }

    static class VerificationTests
    {
        static void CheckEnd(int? code, WindowsResult expected)
        {
            var outcome = new WindowsOutcome();
            outcome.End(code);
            bool inspected = false;
            var result = outcome.Finish(() => { inspected = true; return WindowsResult.Verified; });
            Tests.Is(result == expected && inspected == (expected == WindowsResult.Verified),
                     "MSI result " + (code.HasValue ? code.Value.ToString() : "unreadable") + " yields " + expected);
        }

        internal static void Run(string root)
        {
            var folder = Path.Combine(root, "registration");
            Directory.CreateDirectory(folder);
            var d = new Discovery(Path.Combine(root, "Local"));
            var ui = new Wizard(d, true);
            ui.CheckViewer(false);
            SetupLog.Start(Path.Combine(folder, "logs"));
            try
            {
                CheckEnd(0, WindowsResult.Verified);
                CheckEnd(1, WindowsResult.Verified);
                CheckEnd(2, WindowsResult.Cancelled);
                CheckEnd(3, WindowsResult.InstallerError);
                CheckEnd(1602, WindowsResult.Cancelled);
                CheckEnd(1603, WindowsResult.InstallerError);
                CheckEnd(3010, WindowsResult.RestartNeeded);
                CheckEnd(1641, WindowsResult.RestartNeeded);
                CheckEnd(1234, WindowsResult.Unknown);
                CheckEnd(null, WindowsResult.Unknown);
                var fatal = new WindowsOutcome();
                fatal.Error(true);
                fatal.End(1);
                Tests.Is(fatal.Finish(() => WindowsResult.Verified) == WindowsResult.InstallerError,
                         "a late success cannot clear a fatal failure");
                var error = new WindowsOutcome();
                error.Error(false);
                Tests.Is(error.Finish(() => WindowsResult.Verified) == WindowsResult.InstallerError,
                         "unresolved MSI error stops before game review");
                error.End(1);
                Tests.Is(error.Finish(() => WindowsResult.MissingVersion) == WindowsResult.MissingVersion,
                         "recovered MSI warning still requires a registration check");
                var clean = new WindowsOutcome();
                Tests.Is(clean.Finish(() => WindowsResult.MissingWizard) == WindowsResult.MissingWizard,
                         "missing end message still checks installed files");

                var exe = Path.Combine(folder, "Kerosene-Setup.exe");
                var dll = Path.Combine(folder, "BouncyCastle.Cryptography.dll");
                var version = typeof(WindowsVerification).Assembly.GetName().Version.ToString(3);
                string marker = null;
                var app = Files.Utf8.GetBytes("wizard");
                var verifier = Files.Utf8.GetBytes("verifier");
                var host = new WindowsVerification(folder, version, Files.Hash(app), Files.Hash(verifier), () => marker);
                int retries = 0, elapsed = 0;
                Action<int> delay = n => { retries++; elapsed += n; };
                var install = WindowsAction.Install;
                Tests.Is(host.Run(install, delay) == WindowsResult.MissingVersion && retries == 5 && elapsed == 4000,
                         "pending registration stops after four seconds");
                marker = "0.1.2";
                Tests.Is(host.Run(install, delay) == WindowsResult.WrongVersion, "old version does not pass");
                marker = version;
                Tests.Is(host.Run(install, delay) == WindowsResult.MissingWizard, "missing executable");
                File.WriteAllBytes(exe, app);
                Tests.Is(host.Run(install, delay) == WindowsResult.MissingVerifier, "missing verifier");
                File.WriteAllBytes(dll, app);
                Tests.Is(host.Run(install, delay) == WindowsResult.VerifierMismatch, "wrong verifier");
                File.WriteAllBytes(dll, verifier);
                File.WriteAllBytes(exe, verifier);
                var goodEnd = new WindowsOutcome();
                goodEnd.End(1);
                Tests.Is(goodEnd.Finish(() => host.Run(install, delay)) == WindowsResult.WizardMismatch,
                         "a successful callback cannot override a different executable");
                marker = null;
                retries = 0;
                Tests.Is(goodEnd.Finish(() => host.Run(install, n => {
                    if (++retries == 1) marker = version;
                    else File.WriteAllBytes(exe, app);
                })) == WindowsResult.Verified && retries == 2, "delayed marker and file replacement recover");
                Tests.Is(host.Run(WindowsAction.Repair, n => { throw new Exception("unexpected retry"); }) ==
                         WindowsResult.Verified, "matching repair verifies immediately");
                var held = File.Open(dll, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                try
                {
                    retries = 0;
                    Tests.Is(host.Run(install, n => { retries++; held.Dispose(); }) == WindowsResult.Verified &&
                             retries == 1, "transient sharing violation recovers");
                }
                finally { held.Dispose(); }
                var denied = new WindowsVerification(folder, version, Files.Hash(app), Files.Hash(verifier),
                    () => { throw new UnauthorizedAccessException("SECRET"); });
                Tests.Is(denied.Run(install, delay) == WindowsResult.CheckUnavailable,
                         "unreadable registration never verifies");
                marker = null;
                Tests.Is(host.Run(WindowsAction.Remove, delay) == WindowsResult.RemovalPending, "partial removal is detected");
                File.Delete(exe);
                File.Delete(dll);
                Tests.Is(host.Run(WindowsAction.Remove, delay) == WindowsResult.Verified, "complete app removal verifies");
                ui.CheckViewer(true);
            }
            finally { SetupLog.Start(null); ui.Close(); }
        }
    }
}
