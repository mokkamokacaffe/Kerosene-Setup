// Runs only at build time from a private fixture containing the extracted MSI UI.
// No msiexec session, window, real folder discovery or plugin execution.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Expression = System.Linq.Expressions.Expression;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Deployment.WindowsInstaller;

public sealed class CheckPackagedUI : MarshalByRefObject
{
    [STAThread]
    static int Main()
    {
        try
        {
            string path = AppDomain.CurrentDomain.BaseDirectory;
            var domain = AppDomain.CreateDomain("WizardProbe", null, new AppDomainSetup {
                ApplicationBase = path, ConfigurationFile = Path.Combine(path, "EmbeddedUI.config")
            });
            var probe = (CheckPackagedUI)domain.CreateInstanceAndUnwrap(
                typeof(CheckPackagedUI).Assembly.FullName, typeof(CheckPackagedUI).FullName);
            probe.Verify();
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    public void Verify()
    {
        var host = AppDomain.CurrentDomain.Load("Kerosene.MsiUI");
        var ui = (IEmbeddedUI)host.CreateInstance("KeroseneSetup.EmbeddedUI");
        foreach (var initial in new[] {InstallUIOptions.Silent, InstallUIOptions.Basic, InstallUIOptions.Reduced})
        {
            var level = initial;
            if (ui.Initialize(null, null, ref level))
                throw new Exception("Unexpected interactive UI in unattended mode.");
        }
        var dependency = host.GetReferencedAssemblies().Single(a => a.Name == "Kerosene-Setup");
        var desktop = AppDomain.CurrentDomain.Load(dependency);
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        if (!String.Equals(desktop.Location, Path.Combine(dir, "Kerosene-Setup.exe"), StringComparison.OrdinalIgnoreCase))
            throw new Exception("The UI did not bind to its bundled desktop assembly.");

        var verifier = AppDomain.CurrentDomain.Load(desktop.GetReferencedAssemblies()
            .Single(a => a.Name == "BouncyCastle.Cryptography"));
        if (!String.Equals(verifier.Location, Path.Combine(dir, "BouncyCastle.Cryptography.dll"), StringComparison.OrdinalIgnoreCase))
            throw new Exception("The UI did not bind to the embedded verifier.");
        var check = desktop.GetType("KeroseneSetup.WorkshopSignature", true).GetMethod("Verify");
        if ((bool)check.Invoke(null, new object[] { new byte[1], new byte[64] }))
            throw new Exception("Unexpected signature verification result.");
        var pins = host.GetType("KeroseneSetup.PackageIdentity", true);
        CheckPin(pins, "Wizard", desktop.Location);
        CheckPin(pins, "Library", verifier.Location);
        Console.WriteLine("Verified embedded verification hashes match the packaged wizard and Workshop library");
        CheckMessages(host, 1, "Verified");
        CheckMessages(host, 0, "Verified");
        CheckMessages(host, 2, "Cancelled");
        CheckMessages(host, 3, "InstallerError");
        CheckMessages(host, 1603, "InstallerError");
        CheckMessages(host, 3010, "RestartNeeded");
        CheckMessages(host, null, "Unknown");
        Console.WriteLine("Verified seven MSI InstallEnd records through the packaged DTF callback, including upgrade traffic");
        var instance = Activator.CreateInstance(desktop.GetType("KeroseneSetup.Discovery", true), dir);
        var type = desktop.GetType("KeroseneSetup.Wizard", true);
        var appType = desktop.GetType("KeroseneSetup.WindowsSession", true);
        var app = new System.Windows.Application();
        foreach (var isInstalled in new[] { false, true })
        {
            var session = Activator.CreateInstance(appType, isInstalled, false, null, null);
            var wizard = (Window)Activator.CreateInstance(type, instance, true, session);
            var page = (StackPanel)type.GetField("page", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(wizard);
            CheckButtons(page, "Install Kerosene", "Workshop", "Manage installations");
            type.GetMethod("Manage", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(wizard, null);
            CheckButtons(page, "Update Kerosene", "Repair installation", "Workshop",
                         "Add another emulator", "Uninstall Kerosene");
            wizard.Close();
        }
        GC.KeepAlive(app);
        Console.WriteLine("Verified packaged WPF assembly, three welcome choices and all five maintenance choices for new and existing users");
    }

    static void CheckPin(Type pins, string field, string file)
    {
        var expected = (string)pins.GetField(field).GetRawConstantValue();
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(file))
            if (!String.Equals(expected, BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""),
                               StringComparison.OrdinalIgnoreCase))
                throw new Exception("Embedded file digest differs for " + field);
    }

    // Drive the actual adapter using in-memory MSI records. No product is registered.
    static void CheckMessages(Assembly host, int? result, string expected)
    {
        var ui = (IEmbeddedUI)host.CreateInstance("KeroseneSetup.EmbeddedUI");
        var product = Guid.NewGuid();
        const BindingFlags scope = BindingFlags.Instance | BindingFlags.NonPublic;
        ui.GetType().GetField("product", scope).SetValue(ui, product);
        using (var record = new Record(3))
        {
            record[1] = "Kerosene Setup";
            record[2] = Guid.NewGuid().ToString("B");
            record[3] = 3;
            ui.ProcessMessage(InstallMessage.InstallEnd, record, 0, 0, 0);
            record[2] = product.ToString("B");
            record[3] = result.HasValue ? (object)result.Value : "invalid";
            ui.ProcessMessage(InstallMessage.InstallEnd, record, 0, 0, 0);
        }
        var state = ui.GetType().GetField("outcome", scope).GetValue(ui);
        var finish = state.GetType().GetMethod("Finish");
        var ready = Enum.Parse(finish.ReturnType, "Verified");
        var inspect = Expression.Lambda(Expression.Constant(ready)).Compile();
        var actual = finish.Invoke(state, new object[] { inspect });
        if (actual.ToString() != expected)
            throw new Exception("InstallEnd " + result + " gave " + actual + " instead of " + expected);
        foreach (string field in new[] { "requested", "closed" })
            ((IDisposable)ui.GetType().GetField(field, scope).GetValue(ui)).Dispose();
    }

    static void CheckButtons(StackPanel panel, params string[] expected)
    {
        var buttons = panel.Children.OfType<Button>().Select(AutomationProperties.GetName);
        if (!buttons.SequenceEqual(expected)) throw new Exception("Wizard menu mismatch.");
    }
}
