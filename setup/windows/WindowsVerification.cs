using System;
using System.IO;
using Microsoft.Win32;

namespace KeroseneSetup
{
    enum WindowsResult
    {
        Unknown, Verified, Cancelled, InstallerError, RestartNeeded, MissingVersion,
        WrongVersion, MissingWizard, MissingVerifier, WizardMismatch, VerifierMismatch,
        RemovalPending, CheckUnavailable
    }

    // The MSI message stream and the installed bytes are separate evidence. A successful
    // callback permits inspection, but never authorizes a game install or skips a digest.
    sealed class WindowsOutcome
    {
        bool failed, cancelled, reportedError, restart, ended, unknown;

        public void Error(bool fatal)
        {
            reportedError = true;
            failed |= fatal;
        }

        public void End(int? result)
        {
            SetupLog.Write("msi.end result=" + (result.HasValue ? result.Value.ToString() : "unreadable"));
            // MSI action results: 1 = success, 2 = exit, 3 = failure. Some providers
            // expose the corresponding Win32 result instead. Unknown results fail closed.
            switch (result)
            {
                case 0:
                case 1:
                    ended = true;
                    break;
                case 2:
                case 1602:
                    cancelled = true;
                    break;
                case 3:
                case 1603:
                    failed = true;
                    break;
                case 3010:
                case 1641:
                    restart = true;
                    break;
                default:
                    unknown = true;
                    break;
            }
        }

        public WindowsResult Finish(Func<WindowsResult> inspect)
        {
            SetupLog.Write("msi.shutdown endSeen=" + ended + " error=" + reportedError);
            if (cancelled) return WindowsResult.Cancelled;
            if (failed || (reportedError && !ended)) return WindowsResult.InstallerError;
            if (unknown) return WindowsResult.Unknown;
            if (restart) return WindowsResult.RestartNeeded;
            // With no InstallEnd message, a clean shutdown still requires the full
            // independent registration and file checks. Never infer success from silence.
            return inspect();
        }
    }

    sealed class WindowsVerification
    {
        readonly string folder, version, exeHash, libraryHash;
        readonly Func<string> readVersion;
        // Initial read plus five retries, four seconds of waiting at most.
        static readonly int[] Waits = { 0, 100, 250, 500, 1000, 2150 };

        internal WindowsVerification(string folder, string version, string exeHash, string libraryHash,
                                     Func<string> readVersion)
        {
            this.folder = folder;
            this.version = version;
            this.exeHash = exeHash;
            this.libraryHash = libraryHash;
            this.readVersion = readVersion;
        }

        internal static string InstalledVersion()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\mokkamokacaffe\KeroseneSetup", false))
            {
                object value = key == null ? null : key.GetValue("Version", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (value != null && !(value is string)) throw new InvalidDataException("Invalid registration value.");
                return (string)value;
            }
        }

        string FileState(string name, string expected, bool removing)
        {
            string path = Files.Under(folder, name);
            Files.NoLinks(path);
            // File.Exists alone would also return false for inaccessible files.
            try { File.GetAttributes(path); }
            catch (FileNotFoundException) { return "missing"; }
            catch (DirectoryNotFoundException) { return "missing"; }
            if (removing) return "present";
            string digest = Files.Digest(path);
            if (digest == null) return "missing";
            return Files.CI.Equals(digest, expected) ? "ok" : "mismatch";
        }

        WindowsResult Inspect(bool removing)
        {
            string stage = "registration";
            try
            {
                string actual = readVersion();
                string marker = actual == null ? "missing" : actual == version ? "ok" : "different";
                SetupLog.Write("verify.version status=" + marker);
                if (!removing && actual == null) return WindowsResult.MissingVersion;
                if (!removing && actual != version) return WindowsResult.WrongVersion;
                stage = "wizard";
                string exe = FileState("Kerosene-Setup.exe", exeHash, removing);
                SetupLog.Write("verify.wizard status=" + exe);
                stage = "verifier";
                string library = FileState("BouncyCastle.Cryptography.dll", libraryHash, removing);
                SetupLog.Write("verify.verifier status=" + library);
                if (removing)
                    return actual == null && exe == "missing" && library == "missing"
                        ? WindowsResult.Verified : WindowsResult.RemovalPending;
                if (exe == "missing") return WindowsResult.MissingWizard;
                if (exe != "ok") return WindowsResult.WizardMismatch;
                if (library == "missing") return WindowsResult.MissingVerifier;
                if (library != "ok") return WindowsResult.VerifierMismatch;
                return WindowsResult.Verified;
            }
            catch (Exception ex)
            {
                SetupLog.Failure("verify." + stage, ex);
                return WindowsResult.CheckUnavailable;
            }
        }

        internal WindowsResult Run(WindowsAction action, Action<int> wait)
        {
            WindowsResult result = WindowsResult.Unknown;
            int attempt = 0;
            foreach (int delay in Waits)
            {
                if (delay > 0) wait(delay);
                SetupLog.Write("verify.attempt number=" + (++attempt) + " delayMs=" + delay);
                result = Inspect(action == WindowsAction.Remove);
                SetupLog.Write("verify.result status=" + result);
                if (result == WindowsResult.Verified) break;
            }
            return result;
        }
    }
}
