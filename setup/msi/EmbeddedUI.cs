using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Deployment.WindowsInstaller;

namespace KeroseneSetup
{
    // Windows Installer owns ONLY the per-user app. Both entry points use the same
    // desktop assembly, including discovery, licences, review, consent and rollback.
    public sealed class EmbeddedUI : IEmbeddedUI
    {
        readonly ManualResetEvent requested = new ManualResetEvent(false);
        readonly ManualResetEvent closed = new ManualResetEvent(false);
        readonly TaskCompletionSource<WindowsResult> finished = new TaskCompletionSource<WindowsResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly WindowsOutcome outcome = new WindowsOutcome();
        WindowsAction operation;
        Thread thread;
        Guid product;
        string version;

        public bool Initialize(Session session, string resources, ref InstallUIOptions level)
        {
            // Do not display the wizard during unattended deployment, self-heal or nested upgrades.
            if (((int)level & 7) != (int)InstallUIOptions.Full ||
                session["UPGRADINGPRODUCTCODE"] != "" || session["REINSTALL"] != "" ||
                (session["ACTION"] != "" && !String.Equals(session["ACTION"], "INSTALL", StringComparison.OrdinalIgnoreCase)))
                return false;

            bool installed = session["Installed"] != "";
            bool removing = String.Equals(session["REMOVE"], "ALL", StringComparison.OrdinalIgnoreCase);
            if ((!installed && removing) || (session["REMOVE"] != "" && !removing))
                return false;

            version = session["ProductVersion"];
            product = Guid.Parse(session["ProductCode"]);
            var app = new WindowsSession(installed, removing, session["OriginalDatabase"], Request);
            thread = new Thread(() =>
            {
                try { Program.Run(app); }
                finally { closed.Set(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            // No Session handle crosses the thread boundary or survives Initialize.
            if (WaitHandle.WaitAny(new WaitHandle[] { requested, closed }) == 1)
            {
                thread.Join();
                requested.Dispose();
                closed.Dispose();
                throw new InstallCanceledException();
            }
            if (operation == WindowsAction.Remove)
                session["REMOVE"] = "ALL";
            else if (operation == WindowsAction.Repair)
            {
                session["REINSTALLMODE"] = "omus";
                session["REINSTALL"] = "ALL";
            }
            level = InstallUIOptions.NoChange | InstallUIOptions.SourceResolutionOnly;
            return true;
        }

        Task<WindowsResult> Request(WindowsAction action)
        {
            operation = action;
            requested.Set();
            return finished.Task;
        }

        public MessageResult ProcessMessage(InstallMessage type, Record record, MessageButtons buttons,
                                            MessageIcon icon, MessageDefaultButton defaultButton)
        {
            try
            {
                if (type == InstallMessage.Error || type == InstallMessage.FatalExit ||
                    type == InstallMessage.OutOfDiskSpace)
                {
                    int code;
                    string detail = record != null && record.FieldCount > 0 &&
                        Int32.TryParse(record.GetString(1), out code) ? code.ToString(CultureInfo.InvariantCulture) : "none";
                    SetupLog.Write("msi.message type=" + type + " code=" + detail);
                    outcome.Error(type == InstallMessage.FatalExit);
                }
                if (type == InstallMessage.InstallEnd)
                {
                    Guid id;
                    int result;
                    // Upgrades can also report the departing product. Its result
                    // cannot confirm registration of the new version.
                    if (record != null && record.FieldCount >= 3 &&
                        Guid.TryParse(record.GetString(2), out id) && product != id)
                        SetupLog.Write("msi.end otherProduct=ignored");
                    else if (record != null && record.FieldCount >= 3 &&
                             Int32.TryParse(record.GetString(3), NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                        outcome.End(result);
                    else outcome.End(null);
                }
            }
            catch (Exception ex)
            {
                SetupLog.Failure("msi.message", ex);
                outcome.End(null);
            }
            return MessageResult.None;
        }

        public void Shutdown()
        {
            // The STA awaits a result. Perform read-only retries on the MSI thread.
            // Expected hashes are built into this host, independent of temporary paths.
            WindowsResult result = WindowsResult.CheckUnavailable;
            try
            {
                result = outcome.Finish(() => new WindowsVerification(WindowsSession.AppFolder, version,
                    PackageIdentity.Wizard, PackageIdentity.Library, WindowsVerification.InstalledVersion)
                    .Run(operation, Thread.Sleep));
            }
            catch (Exception ex) { SetupLog.Failure("msi.shutdown", ex); }
            SetupLog.Write("msi.verdict operation=" + operation + " status=" + result);
            finished.TrySetResult(result);
            thread.Join();
            requested.Dispose();
            closed.Dispose();
        }
    }
}
