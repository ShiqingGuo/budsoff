using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BudsOff.UI;
using Microsoft.Win32;

namespace BudsOff
{
    /// <summary>Tray icon plus its menu; all switching goes through <see cref="DeviceController"/>.</summary>
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _icon;
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly TrayMenu _trayMenu;
        private readonly DeviceController _controller = new DeviceController();
        private readonly SynchronizationContext _ui;
        private readonly RegisteredWaitHandle _showWait;
        private MainForm _window;
        private Icon _iconOn, _iconOff;
        private bool _appsDark = Theme.AppsDark, _taskbarDark = Theme.TaskbarDark;

        public TrayApp(bool openWindow, EventWaitHandle showSignal)
        {
            _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            LoadIcons();
            _trayMenu = new TrayMenu(_menu) { WindowAvailable = true };
            _trayMenu.OpenWindowClicked += ShowWindow;
            _menu.Opening += (s, e) => PopulateMenu();
            _trayMenu.DeviceClicked += d => _ = _controller.SetAudioAsync(d.Address, d.DisplayName, !d.AudioEnabled);
            _trayMenu.LanguageChanged += () =>
            {
                UpdateIcon();
                if (_window != null && !_window.IsDisposed) _window.ReloadUi();
            };
            _trayMenu.QuitClicked += ExitThread;
            _trayMenu.RestoreAllClicked += ConfirmRestoreAll;

            _icon = new NotifyIcon
            {
                Icon = _iconOff,
                Text = Strings.AppName,
                ContextMenuStrip = _menu,
                Visible = true,
            };
            _icon.MouseClick += OnIconClick;
            _icon.MouseDoubleClick += OnIconDoubleClick;

            _controller.ConfirmElevate = () =>
                MessageBox.Show(Strings.AskElevate, Strings.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            _controller.Notice += OnNotice;
            _controller.StateChanged += UpdateIcon;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            UpdateIcon();

            // A second launch of the exe signals this instance to show its window.
            _showWait = ThreadPool.RegisterWaitForSingleObject(showSignal,
                (state, timedOut) => _ui.Post(_ => ShowWindow(), null), null, Timeout.Infinite, false);
            if (openWindow) _ui.Post(_ => ShowWindowFirstRun(), null);
        }

        private void ShowWindow()
        {
            if (_window == null || _window.IsDisposed)
            {
                _window = new MainForm(_controller);
                _window.HiddenToTray += () => Notify(Strings.StillRunningTitle, Strings.StillRunningText, NoticeKind.Info);
                _window.LanguageChanged += UpdateIcon;
                _window.RestoreAllRequested += ConfirmRestoreAll;
            }
            _window.BringUp();
        }

        private void ShowWindowFirstRun()
        {
            ShowWindow();
            bool done = true;
            try { done = AppSettings.FirstRunDone; } catch { }
            if (!done) _window.ShowWelcome(0);
        }

        private void PopulateMenu()
        {
            try
            {
                _trayMenu.Populate(DeviceManager.GetPairedDevices(), null, _controller.BusyAddress, AppSettings.LastDevice);
            }
            catch (Exception ex)
            {
                _trayMenu.Populate(new BtDevice[0], ex.Message, _controller.BusyAddress, AppSettings.LastDevice);
            }
        }

        private void OnIconClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            // Show the same menu on left click.
            typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(_icon, null);
        }

        /// <summary>Double click toggles the headphone used last (one-click switch).</summary>
        private void OnIconDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) _ = _controller.ToggleLastAsync();
        }

        // ---------- icon / notifications ----------

        private void LoadIcons()
        {
            _iconOn?.Dispose();
            _iconOff?.Dispose();
            _iconOn = TrayIcons.ForState(true);
            _iconOff = TrayIcons.ForState(false);
        }

        /// <summary>Taskbar switched between light and dark: swap the icon variant.</summary>
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General) return;
            bool appsDark = Theme.AppsDark, taskbarDark = Theme.TaskbarDark;
            if (appsDark == _appsDark && taskbarDark == _taskbarDark) return;
            _appsDark = appsDark;
            _taskbarDark = taskbarDark;
            LoadIcons();
            UpdateIcon();
            if (_window != null && !_window.IsDisposed) _window.ReloadUi();
        }

        private void UpdateIcon()
        {
            if (_controller.Busy)
            {
                var name = _controller.BusyName;
                _icon.Text = Truncate(_controller.BusyEnable ? Strings.TurningOn(name) : Strings.TurningOff(name));
                return;
            }

            var d = _controller.TryGetLastDevice();
            bool on = d != null && d.AudioEnabled;
            _icon.Icon = on ? _iconOn : _iconOff;
            _icon.Text = Truncate(d == null ? Strings.AppName : Strings.TipState(d.DisplayName, on));
        }

        private void ConfirmRestoreAll()
        {
            IWin32Window owner = _window != null && !_window.IsDisposed && _window.Visible ? _window : null;
            if (MessageBox.Show(owner, Strings.RestoreAllConfirm, Strings.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                _ = _controller.RestoreAllAsync();
        }

        private void OnNotice(string title, string text, NoticeKind kind)
        {
            // The window shows its own snackbar while it is on screen.
            if (_window != null && !_window.IsDisposed && _window.IsOnScreen) return;
            Notify(title, text, kind);
        }

        private void Notify(string title, string text, NoticeKind kind)
        {
            var icon = kind == NoticeKind.Error ? ToolTipIcon.Error : kind == NoticeKind.Warning ? ToolTipIcon.Warning : ToolTipIcon.Info;
            _icon.ShowBalloonTip(4000, title, string.IsNullOrEmpty(text) ? " " : text, icon);
        }

        // NotifyIcon.Text is limited to 63 characters.
        private static string Truncate(string s) => s.Length <= 63 ? s : s.Substring(0, 62) + "…";

        protected override void ExitThreadCore()
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _showWait.Unregister(null);
            _window?.Dispose();
            _controller.Dispose();
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            base.ExitThreadCore();
        }
    }
}
