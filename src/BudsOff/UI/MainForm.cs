using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BudsOff.UI
{
    /// <summary>Vertical stack: lays visible children top to bottom at full width, scrolls when needed.</summary>
    internal class Stack : MSurface
    {
        public int PadX = 16, PadTop = 8, PadBottom = 24, Gap = 8;
        /// <summary>Widest the rows get (96-dpi px, 0 = no limit); wider windows center them.</summary>
        public int MaxContentWidth;
        private int S(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

        public Stack() { AutoScroll = true; }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int full = ClientSize.Width - S(PadX) * 2;
            int total = Arrange(full);
            // About to overflow but the vertical scroll bar isn't there yet: leave room for it now,
            // otherwise the rows end up wider than the view and a horizontal scroll bar appears.
            if (total > ClientSize.Height && !VerticalScroll.Visible)
                total = Arrange(full - SystemInformation.VerticalScrollBarWidth);
            var min = new Size(0, total);
            if (AutoScrollMinSize != min) AutoScrollMinSize = min; // re-triggers layout, so only on change
        }

        /// <summary>Places visible children top to bottom at the given width; returns the content height.</summary>
        private int Arrange(int width)
        {
            int y = S(PadTop) + AutoScrollPosition.Y;
            int left = S(PadX);
            if (MaxContentWidth > 0 && width > S(MaxContentWidth))
            {
                left += (width - S(MaxContentWidth)) / 2;
                width = S(MaxContentWidth);
            }
            foreach (Control c in Controls)
            {
                if (!c.Visible) continue;
                var size = c.GetPreferredSize(new Size(width, 0));
                int w = c is MButton ? size.Width : width;
                int x = c is MButton ? left + (width - w) / 2 : left;
                c.SetBounds(x, y, w, size.Height);
                y += size.Height + S(Gap);
            }
            return y - AutoScrollPosition.Y + S(PadBottom);
        }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        /// <summary>Dark scroll bars in dark mode (Windows 10 1809+); light ones otherwise.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowTheme(Handle, Theme.AppsDark ? "DarkMode_Explorer" : "Explorer", null); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }

    /// <summary>Top app bar: icon or back button, title, and a trailing settings button.</summary>
    internal sealed class TopBar : MControl
    {
        public readonly IconButton Back, SettingsButton;
        public bool ShowBack { get; set; }
        public bool HideSettings { get; set; }
        public bool ShowIcon { get; set; } = true;
        /// <summary>Matches the page's <see cref="Stack.MaxContentWidth"/> so the title lines up with the cards.</summary>
        public int MaxContentWidth { get; set; }
        private readonly Icon _appIcon;

        public TopBar(ToolTip tips)
        {
            Back = new IconButton(Glyph.Back, Strings.Back, tips);
            SettingsButton = new IconButton(Glyph.Settings, Strings.Settings, tips);
            Controls.Add(Back);
            Controls.Add(SettingsButton);
            _appIcon = TrayIcons.App(new Size(64, 64));
        }

        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(64));

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Back.Visible = ShowBack;
            SettingsButton.Visible = !ShowBack && !HideSettings;
            Back.SetBounds(S(8), (Height - S(40)) / 2, S(40), S(40));
            SettingsButton.SetBounds(Width - S(8) - S(40), (Height - S(40)) / 2, S(40), S(40));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            int x = S(16);
            int area = Width - S(32);
            if (MaxContentWidth > 0 && area > S(MaxContentWidth)) x += (area - S(MaxContentWidth)) / 2;
            if (ShowBack) x = S(8 + 40 + 8);
            else if (ShowIcon)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                using (var bmp = _appIcon.ToBitmap())
                    g.DrawImage(bmp, new Rectangle(x, (Height - S(32)) / 2, S(32), S(32)));
                x += S(32 + 12);
            }
            TextRenderer.DrawText(g, Text, Theme.Font(TypeRole.TitleLarge, DeviceDpi), new Rectangle(x, 0, Width - x - S(56), Height),
                Theme.Colors.OnSurface, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// The main window: headphone cards with switches, and a settings page. Closing hides it to the tray.
    /// Works without a controller (null) for <c>--render-ui</c>.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private readonly DeviceController _controller;
        private readonly ToolTip _tips = new ToolTip();
        private TopBar _top;
        private NavPane _nav;
        private SectionLabel _homeLabel;
        private bool _wide;
        private Stack _home, _settings;
        private WelcomePage _welcome;
        private int _welcomeStep = -1; // -1 = tour not showing
        private Snackbar _snackbar;
        private readonly Dictionary<ulong, DeviceCard> _cards = new Dictionary<ulong, DeviceCard>();
        private List<BtDevice> _devices = new List<BtDevice>();
        private string _error;
        private bool _showAll, _onSettings, _hideNoticeShown;

        /// <summary>Raised when the user closes the window the first time (it keeps running in the tray).</summary>
        public event Action HiddenToTray;
        public event Action LanguageChanged;
        public event Action RestoreAllRequested;

        /// <summary>Screenshots only: which card shows the "double-click the tray icon" hint.</summary>
        public ulong? LastDeviceOverride { get; set; }

        public MainForm(DeviceController controller)
        {
            _controller = controller;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            Icon = TrayIcons.App(new Size(32, 32));
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BuildUi();
            ClientSize = new Size(S(820), S(560));
            MinimumSize = new Size(S(360), S(420));

            if (_controller != null)
            {
                _controller.StateChanged += OnControllerStateChanged;
                _controller.Notice += OnNotice;
            }
        }

        private int S(float px) => (int)Math.Round(px * DeviceDpi / 96.0);

        public bool IsOnScreen => Visible && WindowState != FormWindowState.Minimized;

        // ---------- building ----------

        /// <summary>Creates every control from scratch: used at start and after a theme or language change.</summary>
        private void BuildUi()
        {
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
            Controls.Clear();
            _cards.Clear();

            var p = Theme.Colors;
            Text = Strings.AppName;
            BackColor = p.Surface;

            _top = new TopBar(_tips) { Text = Strings.AppName, Dock = DockStyle.Top, Height = S(64) };
            _top.SettingsButton.Click += (s, e) => ShowSettings(true);
            _top.Back.Click += (s, e) => ShowSettings(false);
            _nav = new NavPane(new[] { (Glyph.Headphone, Strings.Headphones), (Glyph.Settings, Strings.Settings) },
                (Glyph.Bluetooth, Strings.BluetoothSettingsButton)) { Dock = DockStyle.Left, Width = S(256), Visible = false };
            _nav.ItemClicked += i =>
            {
                if (i == 0) ShowSettings(false);
                else if (i == 1) ShowSettings(true);
                else OpenBluetoothSettings();
            };

            _home = new Stack { Dock = DockStyle.Fill, SurfaceColor = p.Surface, MaxContentWidth = ContentMax };
            _settings = new Stack { Dock = DockStyle.Fill, SurfaceColor = p.Surface, Visible = false, Gap = 0, MaxContentWidth = ContentMax };
            BuildSettings();
            _welcome = new WelcomePage(() => _devices, OnToggleRequested, _tips) { Dock = DockStyle.Fill, Visible = false };
            _welcome.Finished += OnWelcomeFinished;

            _snackbar = new Snackbar();
            Controls.Add(_snackbar);
            Controls.Add(_home);
            Controls.Add(_settings);
            Controls.Add(_welcome);
            Controls.Add(_top);
            Controls.Add(_nav); // docked first: full height on the left, the top bar sits over the page only
            ShowSettings(_onSettings);
            if (_welcomeStep >= 0) ShowWelcome(_welcomeStep);
            RebuildHome();
            ResumeLayout(true);
        }

        private void RebuildHome()
        {
            _home.SuspendLayout();
            foreach (Control c in _home.Controls.Cast<Control>().ToList()) c.Dispose();
            _home.Controls.Clear();
            _cards.Clear();
            _homeLabel = null;

            _home.Controls.Add(new TextBlock(Strings.MainSubtitle, TypeRole.BodyMedium));
            var shown = _showAll ? _devices : _devices.Where(d => d.IsAudioDevice).ToList();

            if (_error != null || shown.Count == 0)
            {
                _home.Controls.Add(new EmptyState(_error != null ? Strings.ErrorTitle : Strings.EmptyTitle,
                    _error ?? (_devices.Count == 0 ? Strings.EmptyBody : Strings.NoHeadphones)));
                var bt = new MButton(Strings.BluetoothSettingsButton, ButtonStyle.Tonal) { GlyphText = Glyph.Bluetooth };
                bt.Click += (s, e) => OpenBluetoothSettings();
                _home.Controls.Add(bt);
            }
            else
            {
                _homeLabel = new SectionLabel(_showAll ? Strings.AllDevices : Strings.Headphones);
                _home.Controls.Add(_homeLabel);
                foreach (var d in shown)
                {
                    var card = new DeviceCard(d, _tips);
                    card.ToggleRequested += OnToggleRequested;
                    _cards[d.Address] = card;
                    _home.Controls.Add(card);
                }
                UpdateCards();
            }

            if (_error == null && _devices.Count > 0)
            {
                var toggleAll = new MButton(_showAll ? Strings.ShowHeadphonesOnlyButton : Strings.ShowAllButton, ButtonStyle.Text);
                toggleAll.Click += (s, e) => { _showAll = !_showAll; RebuildHome(); };
                _home.Controls.Add(toggleAll);
            }
            ApplyLayoutMode();
            _home.ResumeLayout(true);
        }

        private void BuildSettings()
        {
            _settings.Controls.Add(new SectionLabel(Strings.General));
            var guard = new SettingRow(Strings.AutoDisconnectTitle, Strings.AutoDisconnectSub, SafeGet(() => AppSettings.AutoDisconnect, true));
            guard.Changed += v => AppSettings.AutoDisconnect = v;
            _settings.Controls.Add(guard);
            var autostart = new SettingRow(Strings.StartWithWindows, Strings.StartWithWindowsSub, SafeGet(() => AppSettings.Autostart, false));
            autostart.Changed += v => AppSettings.Autostart = v;
            _settings.Controls.Add(autostart);

            var restore = new ActionRow(Strings.RestoreAll, Strings.RestoreAllSub, Strings.RestoreButton);
            restore.Button.Click += (s, e) => RestoreAllRequested?.Invoke();
            _settings.Controls.Add(restore);

            _settings.Controls.Add(new SectionLabel(Strings.Language));
            var lang = new Segmented(new[] { ("auto", Strings.LanguageAuto), ("en", Strings.LanguageEnglish), ("zh", Strings.LanguageChinese) },
                SafeGet(() => AppSettings.Language, "auto"));
            lang.Changed += v =>
            {
                AppSettings.Language = v;
                AppSettings.ApplyLanguage();
                ReloadUi();
                LanguageChanged?.Invoke();
            };
            _settings.Controls.Add(lang);

            _settings.Controls.Add(new SectionLabel(Strings.About));
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            _settings.Controls.Add(new TextBlock(Strings.AppName + "\n" + Strings.VersionText($"{version.Major}.{version.Minor}.{version.Build}"),
                TypeRole.BodyMedium));
            var tour = new MButton(Strings.ShowTour, ButtonStyle.Text);
            tour.Click += (s, e) => ShowWelcome(0);
            _settings.Controls.Add(tour);
        }

        private static T SafeGet<T>(Func<T> read, T fallback)
        {
            try { return read(); } catch { return fallback; }
        }

        /// <summary>Theme or language changed: rebuild everything with the new colors and texts.</summary>
        public void ReloadUi()
        {
            BuildUi();
            if (IsHandleCreated) Theme.ApplyWindowChrome(Handle);
            Invalidate(true);
        }

        internal void ShowSettings(bool on)
        {
            _onSettings = on;
            _welcomeStep = -1;
            _home.Visible = !on;
            _settings.Visible = on;
            _welcome.Visible = false;
            ApplyLayoutMode();
        }

        /// <summary>Rows stop growing past this width (96-dpi px); wider windows center them.</summary>
        private const int ContentMax = 640;
        /// <summary>From this client width on, the window shows the navigation pane on the left.</summary>
        private const int WideFrom = 640;

        /// <summary>
        /// Wide window: navigation pane on the left, the top bar shows the page title.
        /// Narrow window: no pane, app icon + settings button (or a back button on the settings page).
        /// The tour always hides the pane.
        /// </summary>
        private void ApplyLayoutMode()
        {
            if (_top == null || _nav == null || _home == null) return;
            _wide = ClientSize.Width >= S(WideFrom);
            bool tour = _welcomeStep >= 0;
            _nav.Visible = _wide && !tour;
            _nav.Selected = _onSettings ? 1 : 0;
            _nav.Invalidate();

            if (tour)
            {
                _top.ShowBack = false; _top.HideSettings = true; _top.ShowIcon = true;
                _top.Text = Strings.AppName;
                _top.MaxContentWidth = WelcomePage.ContentMax;
            }
            else if (_wide)
            {
                _top.ShowBack = false; _top.HideSettings = true; _top.ShowIcon = false;
                _top.Text = _onSettings ? Strings.Settings : _showAll ? Strings.AllDevices : Strings.Headphones;
                _top.MaxContentWidth = ContentMax;
            }
            else
            {
                _top.ShowBack = _onSettings; _top.HideSettings = false; _top.ShowIcon = true;
                _top.Text = _onSettings ? Strings.Settings : Strings.AppName;
                _top.MaxContentWidth = 0;
            }
            // In the wide layout the page title already says "Headphones".
            if (_homeLabel != null && _homeLabel.Visible == _wide)
            {
                _homeLabel.Visible = !_wide;
                _home.PerformLayout();
            }
            _top.PerformLayout();
            _top.Invalidate();
            PlaceSnackbar(_snackbar.Height);
        }

        /// <summary>Shows the first-run tour (also reachable from Settings → About).</summary>
        public void ShowWelcome(int step = 0)
        {
            _welcomeStep = step;
            _home.Visible = false;
            _settings.Visible = false;
            _welcome.Step = step;
            _welcome.Visible = true;
            ApplyLayoutMode();
        }

        private void OnWelcomeFinished(bool? autostart)
        {
            try
            {
                AppSettings.FirstRunDone = true;
                if (autostart != null) AppSettings.Autostart = autostart.Value;
            }
            catch { /* registry write failed: the tour shows again next time */ }
            _onSettings = false;
            ShowSettings(false);
            ReloadUi(); // the settings page shows the new autostart value
        }

        // ---------- data ----------

        /// <summary>Replaces the device list. <paramref name="error"/> shows the error state instead.</summary>
        public void SetDevices(List<BtDevice> devices, string error)
        {
            bool sameSet = error == _error && devices.Select(d => d.Address).SequenceEqual(_devices.Select(d => d.Address))
                           && _cards.Count > 0;
            _devices = devices;
            _error = error;
            if (sameSet) UpdateCards(); else RebuildHome();
        }

        private void UpdateCards()
        {
            ulong? busy = _controller?.BusyAddress;
            ulong? last = LastDeviceOverride ?? SafeGet(() => AppSettings.LastDevice, null);
            foreach (var d in _devices)
            {
                if (_cards.TryGetValue(d.Address, out var card))
                    card.Update(d, busy == d.Address, last == d.Address, busy == null);
            }
            if (_welcome != null && _welcome.Visible) _welcome.UpdateDevices(busy);
            _home.PerformLayout(); // the "last used" card is taller
        }

        public async Task RefreshDevicesAsync()
        {
            if (_controller == null) return;
            try { SetDevices(await _controller.GetDevicesAsync(), null); }
            catch (Exception ex) { SetDevices(new List<BtDevice>(), ex.Message); }
        }

        private void OnControllerStateChanged()
        {
            if (IsOnScreen) _ = RefreshDevicesAsync();
        }

        private void OnToggleRequested(BtDevice d)
        {
            if (_controller == null || _controller.Busy) return;
            _ = _controller.SetAudioAsync(d.Address, d.DisplayName, !d.AudioEnabled);
        }

        private void OnNotice(string title, string text, NoticeKind kind)
        {
            if (IsOnScreen) ShowSnackbar(title, text);
        }

        public void ShowSnackbar(string title, string text)
        {
            _snackbar.Text = text;
            PlaceSnackbar(_snackbar.MeasureHeight(SnackbarBounds(0).Width));
            _snackbar.ShowMessage(title, text);
        }

        /// <summary>Bottom of the page area (right of the navigation pane), at most 560 px wide.</summary>
        private Rectangle SnackbarBounds(int height)
        {
            int left = _nav != null && _nav.Visible ? _nav.Width : 0;
            int area = ClientSize.Width - left;
            int w = Math.Min(area - S(32), S(560));
            return new Rectangle(left + (area - w) / 2, ClientSize.Height - height - S(16), w, height);
        }

        private void PlaceSnackbar(int height)
        {
            if (_snackbar == null) return;
            var r = SnackbarBounds(height);
            if (_snackbar.Visible && r.Width != _snackbar.Width) r = SnackbarBounds(_snackbar.MeasureHeight(r.Width));
            _snackbar.Bounds = r;
        }

        private static void OpenBluetoothSettings() =>
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });

        // ---------- window behavior ----------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyWindowChrome(Handle);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) _ = RefreshDevicesAsync();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_top == null) return;
            if ((ClientSize.Width >= S(WideFrom)) != _wide) ApplyLayoutMode();
            else PlaceSnackbar(_snackbar.Height);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ReloadUi();
        }

        /// <summary>Closing the window keeps the app in the tray; only "Quit" exits.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && _controller != null)
            {
                e.Cancel = true;
                Hide();
                if (!_hideNoticeShown)
                {
                    _hideNoticeShown = true;
                    HiddenToTray?.Invoke();
                }
            }
            base.OnFormClosing(e);
        }

        public void BringUp()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_controller != null)
                {
                    _controller.StateChanged -= OnControllerStateChanged;
                    _controller.Notice -= OnNotice;
                }
                _tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Material 3 navigation drawer for the wide window: app name, page items with a pill indicator,
    /// and one link item pinned to the bottom. Item index <c>Items.Length</c> is the bottom link.
    /// </summary>
    internal sealed class NavPane : MControl
    {
        private readonly (string Glyph, string Text)[] _items;
        private readonly (string Glyph, string Text) _link;
        private readonly Icon _appIcon;
        private int _hover = -1;

        public int Selected { get; set; }
        public event Action<int> ItemClicked;

        public NavPane((string, string)[] items, (string, string) link)
        {
            _items = items;
            _link = link;
            _appIcon = TrayIcons.App(new Size(64, 64));
        }

        private Rectangle ItemRect(int i) => i < _items.Length
            ? new Rectangle(S(12), S(72) + i * S(52), Width - S(24), S(48))
            : new Rectangle(S(12), Height - S(16) - S(48), Width - S(24), S(48));

        private int HitTest(Point pt)
        {
            for (int i = 0; i <= _items.Length; i++)
                if (ItemRect(i).Contains(pt)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h == _hover) return;
            _hover = h;
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int h = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && h >= 0) ItemClicked?.Invoke(h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            using (var bmp = _appIcon.ToBitmap())
                g.DrawImage(bmp, new Rectangle(S(24), S(16), S(32), S(32)));
            TextRenderer.DrawText(g, Strings.AppName, Theme.Font(TypeRole.TitleSmall, DeviceDpi), new Rectangle(S(24 + 32 + 12), S(16), Width - S(24 + 32 + 12 + 4), S(32)),
                p.OnSurface, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            for (int i = 0; i <= _items.Length; i++)
            {
                var (glyph, text) = i < _items.Length ? _items[i] : _link;
                var r = ItemRect(i);
                bool selected = i == Selected;
                Color fg = selected ? p.OnSecondaryContainer : p.OnSurfaceVariant;
                if (selected) Theme.FillRound(g, p.SecondaryContainer, r, r.Height / 2f);
                if (i == _hover && Pressed) Theme.FillRound(g, Theme.WithAlpha(p.OnSurface, 0.10), r, r.Height / 2f);
                else if (i == _hover) Theme.FillRound(g, Theme.WithAlpha(p.OnSurface, 0.08), r, r.Height / 2f);
                MenuRenderer.DrawGlyph(g, glyph, Theme.IconFont(18, DeviceDpi), fg, new RectangleF(r.X + S(12), r.Y, S(28), r.Height));
                var font = Theme.Font(selected ? TypeRole.LabelLarge : TypeRole.BodyMedium, DeviceDpi, text);
                TextRenderer.DrawText(g, text, font, new Rectangle(r.X + S(52), r.Y, r.Width - S(60), r.Height),
                    selected ? p.OnSecondaryContainer : p.OnSurface, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _appIcon.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Big glyph, title and explanation when there is nothing to list.</summary>
    internal sealed class EmptyState : MControl
    {
        private readonly string _body;
        public EmptyState(string title, string body) { Text = title; _body = body; }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var body = TextRenderer.MeasureText(_body, Theme.Font(TypeRole.BodyMedium, DeviceDpi, _body), new Size(Math.Max(50, proposedSize.Width - S(48)), int.MaxValue),
                TextFormatFlags.WordBreak);
            return new Size(proposedSize.Width, S(48 + 72 + 16 + 28 + 8) + body.Height + S(8));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            var circle = new RectangleF((Width - S(72)) / 2f, S(48), S(72), S(72));
            using (var b = new SolidBrush(p.SurfaceContainerHigh)) g.FillEllipse(b, circle);
            MenuRenderer.DrawGlyph(g, Glyph.Headphone, Theme.IconFont(32, DeviceDpi), p.OnSurfaceVariant, circle);
            int y = S(48 + 72 + 16);
            TextRenderer.DrawText(g, Text, Theme.Font(TypeRole.TitleMedium, DeviceDpi), new Rectangle(0, y, Width, S(28)), p.OnSurface,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _body, Theme.Font(TypeRole.BodyMedium, DeviceDpi, _body), new Rectangle(S(24), y + S(36), Width - S(48), Height - y - S(36)),
                p.OnSurfaceVariant, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }
}
