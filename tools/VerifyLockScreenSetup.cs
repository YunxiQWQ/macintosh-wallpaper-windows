using System;
using System.ComponentModel;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MacintoshWallpaper;

internal static class VerifyLockScreenSetup
{
    private sealed class FakeService : ILockScreenSetupService
    {
        internal bool Ready, Registered, Fail, CancelUac, Download, HoldDownload, VerifyFailure, MissingPayload;
        internal int ConfigureCalls;
        internal string ReceivedInstaller;
        public LockScreenSetupState Inspect()
        {
            return new LockScreenSetupState { Ready = Ready, CanInstall = !MissingPayload, CanRemove = Registered,
                Description = MissingPayload ? "安装包不完整" : Ready ? "已就绪" : "需要配置组件" };
        }
        public async Task<string> PrepareHostAsync(IProgress<int> progress, CancellationToken cancellation)
        {
            if (HoldDownload) await Task.Delay(30000, cancellation);
            return Download ? "verified-installer.exe" : null;
        }
        public Task ConfigureAsync(bool remove, string installer)
        {
            ConfigureCalls++;
            ReceivedInstaller = installer;
            if (CancelUac) throw new Win32Exception(1223);
            if (Fail) throw new InvalidOperationException("模拟安装失败");
            if (remove) { Ready = Registered = false; }
            else { Ready = !VerifyFailure; Registered = true; }
            return Task.FromResult(0);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS: " + message);
    }
    private static Task Invoke(LockScreenSetupForm form, string method)
    {
        return (Task)typeof(LockScreenSetupForm).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null);
    }
    private static void Wait(Task task)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(5);
        while (!task.IsCompleted && DateTime.UtcNow < deadline) { Application.DoEvents(); Thread.Sleep(10); }
        Check(task.IsCompleted && !task.IsFaulted, "dialog operation completes without an unhandled exception");
    }

    [STAThread]
    private static int Main()
    {
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        var available = new FakeService();
        using (var dialog = new LockScreenSetupForm(available))
        {
            Wait(Invoke(dialog, "InstallAsync"));
            Check(dialog.DialogResult == DialogResult.OK && available.Ready && available.ConfigureCalls == 1,
                "existing Windhawk is configured inside the dialog and verified before success");
        }
        var fresh = new FakeService { Download = true };
        using (var dialog = new LockScreenSetupForm(fresh))
        {
            Wait(Invoke(dialog, "InstallAsync"));
            Check(dialog.DialogResult == DialogResult.OK && fresh.ReceivedInstaller == "verified-installer.exe",
                "the fresh-install flow passes the prepared official installer to the privileged stage");
        }
        var canceled = new FakeService { CancelUac = true };
        using (var dialog = new LockScreenSetupForm(canceled))
        {
            Wait(Invoke(dialog, "InstallAsync"));
            Check(dialog.DialogResult != DialogResult.OK && !canceled.Ready,
                "canceling UAC does not report the component as enabled");
        }
        var failed = new FakeService { Fail = true };
        using (var dialog = new LockScreenSetupForm(failed))
        {
            Wait(Invoke(dialog, "InstallAsync"));
            Check(dialog.DialogResult != DialogResult.OK && !failed.Ready,
                "installation failure does not produce a success result");
        }
        var badVerification = new FakeService { VerifyFailure = true };
        using (var dialog = new LockScreenSetupForm(badVerification))
        {
            Wait(Invoke(dialog, "InstallAsync"));
            Check(dialog.DialogResult != DialogResult.OK, "post-install verification is required for enabling");
        }
        var download = new FakeService { HoldDownload = true };
        using (var dialog = new LockScreenSetupForm(download))
        {
            Task task = Invoke(dialog, "InstallAsync");
            var cancellation = (CancellationTokenSource)typeof(LockScreenSetupForm)
                .GetField("_cancellation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialog);
            cancellation.Cancel();
            Wait(task);
            Check(dialog.DialogResult != DialogResult.OK && download.ConfigureCalls == 0,
                "canceling a download never launches the privileged installer");
        }
        var removal = new FakeService { Ready = true, Registered = true };
        using (var dialog = new LockScreenSetupForm(removal))
        {
            Wait(Invoke(dialog, "RemoveAsync"));
            Check(dialog.DialogResult == DialogResult.No && !removal.Registered, "successful removal has a distinct result for clearing the setting");
        }
        using (var dialog = new LockScreenSetupForm(new FakeService { MissingPayload = true }))
            Check(!dialog.Controls["InstallLockScreenComponent"].Enabled, "an incomplete distribution cannot start installation");
        return 0;
    }
}
