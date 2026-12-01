// MIT License. End users configure the optional component inside the application.
using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MacintoshWallpaper
{
    internal sealed class LockScreenSetupForm : Form
    {
        private readonly ILockScreenSetupService _service;
        private readonly Label _status;
        private readonly ProgressBar _progress;
        private readonly Button _install, _remove, _close;
        private CancellationTokenSource _cancellation;
        private bool _busy, _canCancel, _closeAfterCancel;

        internal LockScreenSetupForm() : this(new LockScreenComponent()) { }
        internal LockScreenSetupForm(ILockScreenSetupService service)
        {
            _service = service;
            Text = "锁屏动画设置";
            Name = "LockScreenSetup";
            Font = new Font("Microsoft YaHei UI", 9);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(550, 265);
            Controls.Add(new Label { Location = new Point(20, 18), Size = new Size(510, 58),
                Text = "软件会自动配置动态锁屏所需的 Windhawk 和专用组件，并请求 Windows 管理员授权。\n需要安装或修复 Windhawk 时，将下载约 142 MB 的官方安装包。" });
            _status = new Label { Name = "SetupStatus", Location = new Point(20, 84), Size = new Size(510, 66) };
            _progress = new ProgressBar { Location = new Point(20, 157), Size = new Size(510, 18) };
            _install = new Button { Name = "InstallLockScreenComponent", Text = "安装并启用", Location = new Point(20, 199), Size = new Size(150, 34) };
            _remove = new Button { Name = "RemoveLockScreenComponent", Text = "移除组件", Location = new Point(184, 199), Size = new Size(130, 34) };
            _close = new Button { Name = "CloseLockScreenSetup", Text = "取消", Location = new Point(426, 199), Size = new Size(104, 34) };
            Controls.AddRange(new Control[] { _status, _progress, _install, _remove, _close });
            _install.Click += async (sender, args) => await InstallAsync();
            _remove.Click += async (sender, args) => await RemoveAsync();
            _close.Click += (sender, args) =>
            {
                if (_busy) { if (_canCancel) { _closeAfterCancel = true; _cancellation.Cancel(); } }
                else { DialogResult = DialogResult.Cancel; Close(); }
            };
            CancelButton = _close;
            RefreshState();
        }

        private void RefreshState()
        {
            LockScreenSetupState state = _service.Inspect();
            _status.Text = state.Description;
            _install.Enabled = state.CanInstall;
            _install.Text = state.Ready ? "完成" : "安装并启用";
            _remove.Enabled = state.CanRemove;
        }
        private void SetBusy(bool busy, bool canCancel)
        {
            _busy = busy;
            _canCancel = canCancel;
            _install.Enabled = _remove.Enabled = !busy;
            _close.Enabled = !busy || canCancel;
            _close.Text = busy ? "取消下载" : "关闭";
        }

        private async Task InstallAsync()
        {
            if (_service.Inspect().Ready) { DialogResult = DialogResult.OK; Close(); return; }
            _cancellation = new CancellationTokenSource();
            SetBusy(true, true);
            try
            {
                _status.Text = "正在准备安装组件……";
                _progress.Style = ProgressBarStyle.Continuous;
                var progress = new Progress<int>(value =>
                {
                    if (IsDisposed) return;
                    _progress.Value = Math.Max(0, Math.Min(100, value));
                    _status.Text = "正在下载官方 Windhawk 安装包：" + value + "%";
                });
                string installer = await _service.PrepareHostAsync(progress, _cancellation.Token);
                _cancellation.Token.ThrowIfCancellationRequested();
                SetBusy(true, false);
                _progress.Style = ProgressBarStyle.Marquee;
                _status.Text = "正在配置锁屏组件，请在 Windows 提示中允许管理员授权……";
                await _service.ConfigureAsync(false, installer);
                if (!_service.Inspect().Ready) throw new InvalidOperationException("配置后检查未通过，锁屏功能保持关闭。可以重试安装或继续使用桌面壁纸。");
                SetBusy(false, false);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception error)
            {
                bool canceled = error is OperationCanceledException || _cancellation.IsCancellationRequested ||
                    (error is Win32Exception && ((Win32Exception)error).NativeErrorCode == 1223);
                _status.Text = canceled ? "已取消配置，锁屏动画保持关闭。" : error.Message;
            }
            finally
            {
                if (!IsDisposed)
                {
                    SetBusy(false, false);
                    _progress.Style = ProgressBarStyle.Continuous;
                    _progress.Value = 0;
                    LockScreenSetupState state = _service.Inspect();
                    _install.Enabled = state.CanInstall;
                    _remove.Enabled = state.CanRemove;
                    if (_closeAfterCancel) { DialogResult = DialogResult.Cancel; Close(); }
                }
                _cancellation.Dispose();
            }
        }

        private async Task RemoveAsync()
        {
            SetBusy(true, false);
            _progress.Style = ProgressBarStyle.Marquee;
            try
            {
                _status.Text = "正在移除本程序的锁屏组件，请允许管理员授权……";
                await _service.ConfigureAsync(true, null);
                if (_service.Inspect().CanRemove) throw new InvalidOperationException("组件尚未移除，可以重试。");
                SetBusy(false, false);
                DialogResult = DialogResult.No;
                Close();
            }
            catch (Exception error)
            {
                _status.Text = error is Win32Exception && ((Win32Exception)error).NativeErrorCode == 1223
                    ? "已取消管理员授权，组件未移除。" : error.Message;
            }
            finally
            {
                if (!IsDisposed)
                {
                    SetBusy(false, false);
                    _progress.Style = ProgressBarStyle.Continuous;
                    LockScreenSetupState state = _service.Inspect();
                    _install.Enabled = state.CanInstall;
                    _remove.Enabled = state.CanRemove;
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs args)
        {
            if (_busy)
            {
                args.Cancel = true;
                if (_canCancel) { _closeAfterCancel = true; _cancellation.Cancel(); }
            }
            base.OnFormClosing(args);
        }
    }
}
