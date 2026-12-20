using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace KeroseneSetup
{
    enum WindowsAction { Install, Repair, Remove }

    // Only the interactive MSI host provides this connection. Plan owns all game-file operations.
    sealed class WindowsSession
    {
        public readonly string SourceFolder;
        public readonly bool RemovalRequested;
        public bool Installed { get; private set; }
        public bool Completed { get; private set; }
        public WindowsResult Result { get; private set; }
        readonly Func<WindowsAction, Task<WindowsResult>> request;

        public static string AppFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                      "Kerosene Setup"); }
        }

        public WindowsSession(bool installed, bool removing, string package,
                              Func<WindowsAction, Task<WindowsResult>> request)
        {
            Installed = installed;
            RemovalRequested = removing;
            this.request = request;
            SourceFolder = AppFolder;
            // Explorer may reopen the original .msi. Apps & features may supply a cached package.
            try
            {
                if (String.IsNullOrEmpty(package) || !Files.CI.Equals(Path.GetExtension(package), ".msi"))
                    return;
                string path = Files.Full(package);
                string system = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (path.StartsWith(system + "\\", StringComparison.OrdinalIgnoreCase))
                    return;
                Files.NoLinks(path);
                if (File.Exists(path))
                    SourceFolder = Path.GetDirectoryName(path);
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is InvalidDataException || e is ArgumentException ||
                      e is UnauthorizedAccessException || e is NotSupportedException))
                    throw;
            }
        }

        public async Task<WindowsResult> Apply(WindowsAction action)
        {
            Files.Require(!Completed && (action == WindowsAction.Install) != Installed,
                          "Reopen the MSI to start another Windows operation.");
            Completed = true;
            SetupLog.Write("windows.request operation=" + action);
            Result = await request(action);
            SetupLog.Write("windows.complete operation=" + action + " status=" + Result);
            if (Result == WindowsResult.Verified) Installed = action != WindowsAction.Remove;
            return Result;
        }
    }

    sealed partial class Wizard
    {
        readonly WindowsSession app;
        bool registering;

        static string WindowsExplanation(WindowsResult result)
        {
            switch (result)
            {
                case WindowsResult.MissingVersion: return "Windows has not registered this version of Setup for your account.";
                case WindowsResult.WrongVersion: return "Windows still lists a different version of Setup for your account.";
                case WindowsResult.MissingWizard: return "The installed Setup application could not be found.";
                case WindowsResult.MissingVerifier: return "The Workshop verification library could not be found.";
                case WindowsResult.WizardMismatch: return "The installed Setup application differs from the copy in this MSI.";
                case WindowsResult.VerifierMismatch: return "The installed Workshop verification library differs from the copy in this MSI.";
                case WindowsResult.RemovalPending: return "Windows still lists Setup or one of its files is present.";
                case WindowsResult.CheckUnavailable: return "Setup could not read a required file or registration entry.";
                case WindowsResult.Cancelled: return "Windows Installer reported that the operation was cancelled.";
                case WindowsResult.InstallerError: return "Windows Installer reported an error. Check the installation log before retrying.";
                case WindowsResult.RestartNeeded: return "Windows requested a restart. Save your work and restart before reopening Setup.";
                default: return "Windows Installer returned an unexpected result. Check the installation log before retrying.";
            }
        }

        void WindowsOptions()
        {
            Begin(0, "Kerosene Setup for Windows",
                  "The Windows app is the wizard you use to manage Kerosene. Your game folders are separate.");
            if (app.Installed)
            {
                Card("−", "Uninstall Kerosene", "Choose game copies to remove. You can remove Setup afterwards.",
                     () => Start(Mode.Remove, true));
                Card("−", "Remove Setup only", "Keep all game copies, addons, settings and backups.",
                     () => WindowsConfirmation(WindowsAction.Remove, null, WindowsOptions));
                if (!app.RemovalRequested)
                    Card("✧", "Repair Setup only", "Repair the Windows app and its Start menu shortcut.",
                         () => WindowsConfirmation(WindowsAction.Repair, null, WindowsOptions));
            }
            else
                Card("＋", "Install Setup only", "Add the wizard to Start without changing any games.",
                     () => WindowsConfirmation(WindowsAction.Install, null, WindowsOptions));
            buttons.Children.Add(ButtonFor("Back", Welcome));
            buttons.Children.Add(ButtonFor("Cancel", Close, false, true));
        }

        void WindowsConfirmation(WindowsAction action, Action resume, Action back)
        {
            string verb = action.ToString();
            Begin(0, verb + " the Windows app",
                  action == WindowsAction.Remove
                      ? "Remove Kerosene Setup and its Start menu shortcut for this Windows account."
                      : verb + " Kerosene Setup and its Start menu shortcut for this Windows account.");
            Add(Text(WindowsSession.AppFolder, 14, true));
            Note("This step leaves your games, mods, addons, settings and backups untouched.");
            if (resume != null)
                Note("Your selections will be kept. Review and confirm game changes on the next page.");
            Next(verb + " Setup" + (resume == null ? "" : " & continue"), async () =>
            {
                if (busy) return;
                registering = true;
                Working("Windows Installer", "Waiting for Windows to finish. No game files are being changed.");
                WindowsResult result;
                try { result = await app.Apply(action); }
                catch (Exception e)
                {
                    SetupLog.Failure("windows.apply", e);
                    result = WindowsResult.CheckUnavailable;
                }
                finally { registering = busy = false; }
                if (result != WindowsResult.Verified)
                {
                    SetupLog.Write("game.pending applied=false reason=" + result);
                    Begin(0, result == WindowsResult.Cancelled ? "Windows operation cancelled" :
                          result == WindowsResult.InstallerError ? "Windows operation failed" :
                          result == WindowsResult.RestartNeeded ? "Windows needs a restart" :
                          "Setup could not verify the app", WindowsExplanation(result));
                    Note(resume == null ? "This step only manages the Windows app. It left your game files alone."
                                        : "Your game changes are still pending. No game files were changed.", Gold);
                    if (SetupLog.LogPath != null)
                        Add(Text("Choose View installation log above for the checks and Windows result.", 14, false, Muted));
                    else
                        Add(Text("The diagnostic log could not be saved for this session.", 14, false, Gold));
                    buttons.Children.Add(ButtonFor("Finish", Close, true));
                    return;
                }
                if (resume != null)
                {
                    SetupLog.Write("game.pending applied=false next=review");
                    resume();
                    return;
                }
                Begin(0, action == WindowsAction.Remove ? "Setup removed" :
                      action == WindowsAction.Repair ? "Setup repaired" : "Setup is ready",
                      action == WindowsAction.Remove ? "The Windows wizard was removed." :
                      "The Windows app is verified. Open Kerosene Setup from Start to manage your mods.");
                Note("This Windows step left all game files unchanged.", Mint);
                if (app.Installed)
                    buttons.Children.Add(ButtonFor("Continue to Kerosene", Welcome));
                buttons.Children.Add(ButtonFor("Finish", Close, true));
            }, back);
        }
    }
}
