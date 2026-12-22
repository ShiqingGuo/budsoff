using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BudsOff.UI
{
    /// <summary>
    /// First-run tour inside the main window: 1) what it does, 2) try it on your headphones, 3) where the tray icon is.
    /// </summary>
    internal sealed class WelcomePage : MSurface
    {
        private int _step;
        private readonly Func<List<BtDevice>> _devices;
        private readonly Action<BtDevice> _toggle;
        private readonly ToolTip _tips;
        private readonly Stack _content;
        private readonly Footer _footer;
        private bool _autostart = true;

        public const int StepCount = 3;
        /// <summary>Content and buttons stay this narrow (96-dpi px) in a wide window.</summary>
        public const int ContentMax = 560;

        /// <summary>The user finished or skipped the tour; the bool is the "start with Windows" choice (null if skipped).</summary>
        public event Action<bool?> Finished;

        public WelcomePage(Func<List<BtDevice>> devices, Action<BtDevice> toggle, ToolTip tips)
        {
            _devices = devices;
            _toggle = toggle;
            _tips = tips;
            SurfaceColor = Theme.Colors.Surface;
            // Content scrolls; the dots and buttons stay pinned to the bottom so they are never cut off.
            _content = new Stack { Dock = DockStyle.Fill, PadTop = 16, Gap = 12, PadBottom = 8, SurfaceColor = SurfaceColor, MaxContentWidth = ContentMax };
            _footer = new Footer { Dock = DockStyle.Bottom, SurfaceColor = SurfaceColor };
            Controls.Add(_content);
            Controls.Add(_footer);
        }

        public int Step
        {
            get => _step;
            set { _step = Math.Max(0, Math.Min(StepCount - 1, value)); Rebuild(); }
        }

        /// <summary>Re-reads the device list (step 2 shows live cards).</summary>
        public void Rebuild()
        {
            _content.SuspendLayout();
            foreach (Control c in _content.Controls.Cast<Control>().ToList()) c.Dispose();
            _content.Controls.Clear();

            // Step 2's cards are the picture, so it skips the illustration to leave room for them.
            if (_step != 1) _content.Controls.Add(new Illustration(_step));
            string title, body;
            switch (_step)
            {
                case 0: title = Strings.WelcomeTitle1; body = Strings.WelcomeBody1; break;
                case 1: title = Strings.WelcomeTitle2; body = Strings.WelcomeBody2; break;
                default: title = Strings.WelcomeTitle3; body = Strings.WelcomeBody3; break;
            }
            _content.Controls.Add(new TextBlock(title, TypeRole.TitleLarge) { ForeColorOverride = Theme.Colors.OnSurface, Align = TextFormatFlags.HorizontalCenter });
            _content.Controls.Add(new TextBlock(body, TypeRole.BodyMedium) { Align = TextFormatFlags.HorizontalCenter });

            if (_step == 1)
            {
                var list = _devices().Where(d => d.IsAudioDevice).ToList();
                if (list.Count == 0)
                    _content.Controls.Add(new TextBlock(Strings.EmptyBody, TypeRole.BodyMedium)
                        { ForeColorOverride = Theme.Colors.Primary, Align = TextFormatFlags.HorizontalCenter });
                foreach (var d in list)
                {
                    var card = new DeviceCard(d, _tips);
                    card.ToggleRequested += _toggle;
                    _content.Controls.Add(card);
                }
            }
            if (_step == 2)
            {
                var row = new SettingRow(Strings.StartWithWindows, Strings.StartWithWindowsSub, _autostart);
                row.Changed += v => _autostart = v;
                _content.Controls.Add(row);
            }
            _content.ResumeLayout(true);

            _footer.Set(_step, StepCount, _step > 0 ? Strings.Back : Strings.Skip, _step == StepCount - 1 ? Strings.GetStarted : Strings.Next);
            _footer.Nav.Secondary.Click += (s, e) => { if (_step == 0) Finished?.Invoke(null); else Step = _step - 1; };
            _footer.Nav.Primary.Click += (s, e) => { if (_step == StepCount - 1) Finished?.Invoke(_autostart); else Step = _step + 1; };
        }

        /// <summary>Live device cards on step 2 follow the controller's state.</summary>
        public void UpdateDevices(ulong? busy)
        {
            if (_step != 1) return;
            var byAddress = _devices().ToDictionary(d => d.Address);
            var cards = _content.Controls.OfType<DeviceCard>().ToList();
            if (cards.Count != byAddress.Values.Count(d => d.IsAudioDevice)) { Rebuild(); return; }
            foreach (var c in cards)
                if (byAddress.TryGetValue(c.Device.Address, out var d)) c.Update(d, busy == d.Address, false, busy == null);
        }

        /// <summary>Pinned bottom bar: thin divider, step dots and the Back/Skip + Next buttons.</summary>
        private sealed class Footer : MSurface
        {
            private StepDots _dots;
            public NavRow Nav { get; private set; }
            private int S(int px) => (int)Math.Round(px * DeviceDpi / 96.0);

            public void Set(int step, int count, string secondary, string primary)
            {
                SuspendLayout();
                foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
                Controls.Clear();
                _dots = new StepDots(step, count);
                Nav = new NavRow(secondary, primary);
                Controls.Add(_dots);
                Controls.Add(Nav);
                Height = S(8 + 20 + 4 + 56 + 12);
                ResumeLayout(true);
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                base.OnLayout(levent);
                if (_dots == null) return;
                int w = Math.Min(ClientSize.Width - S(32), S(ContentMax));
                int x = (ClientSize.Width - w) / 2;
                _dots.SetBounds(x, S(8), w, S(20));
                Nav.SetBounds(x, S(8 + 20 + 4), w, S(56));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (var pen = new Pen(Theme.Colors.OutlineVariant)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
            }
        }
    }

    /// <summary>Per-step picture: app icon, a headphone switching off, or the taskbar corner.</summary>
    internal sealed class Illustration : MControl
    {
        private readonly int _step;
        public Illustration(int step) { _step = step; }

        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(148));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            int cx = Width / 2;
            var box = new RectangleF(cx - S(140), S(4), S(280), S(140));
            Theme.FillRound(g, p.SurfaceContainerHigh, box, S(28));

            if (_step == 0)
            {
                using (var icon = TrayIcons.App(new Size(256, 256)))
                using (var bmp = icon.ToBitmap())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(bmp, new Rectangle(cx - S(40), (int)box.Y + S(30), S(80), S(80)));
                }
            }
            else if (_step == 1)
            {
                // Avatar + big switch, as on a device card.
                var avatar = new RectangleF(cx - S(76), box.Y + S(42), S(56), S(56));
                using (var b = new SolidBrush(p.PrimaryContainer)) g.FillEllipse(b, avatar);
                MenuRenderer.DrawGlyph(g, Glyph.Headphone, Theme.IconFont(26, DeviceDpi), p.OnPrimaryContainer, avatar);
                Switch.Paint(g, new RectangleF(cx + S(4), box.Y + S(52), S(64), S(36)), true, true, DeviceDpi, p.SurfaceContainerHigh);
            }
            else
            {
                // Taskbar corner: ^ chevron, our icon highlighted, clock.
                var bar = new RectangleF(box.X + S(20), box.Y + S(48), box.Width - S(40), S(44));
                Theme.FillRound(g, p.Dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(238, 238, 238), bar, S(10));
                Color fg = p.Dark ? Color.FromArgb(230, 230, 230) : Color.FromArgb(40, 40, 40);
                float y = bar.Y, h = bar.Height;
                MenuRenderer.DrawGlyph(g, "", Theme.IconFont(12, DeviceDpi), fg, new RectangleF(bar.X + S(14), y, S(20), h));
                var spot = new RectangleF(bar.X + S(46), y + S(6), S(32), S(32));
                using (var pen = new Pen(p.Primary, S(2))) g.DrawEllipse(pen, RectangleF.Inflate(spot, S(3), S(3)));
                using (var icon = TrayIcons.Load($"tray-on-{(p.Dark ? "dark" : "light")}.ico", new Size(32, 32)))
                    g.DrawIcon(icon, Rectangle.Round(RectangleF.Inflate(spot, -S(6), -S(6))));
                MenuRenderer.DrawGlyph(g, "", Theme.IconFont(16, DeviceDpi), fg, new RectangleF(bar.X + S(92), y, S(24), h));
                MenuRenderer.DrawGlyph(g, "", Theme.IconFont(16, DeviceDpi), fg, new RectangleF(bar.X + S(122), y, S(24), h));
                TextRenderer.DrawText(g, "9:41", Theme.Font(TypeRole.BodySmall, DeviceDpi),
                    new Rectangle((int)(bar.Right - S(64)), (int)y, S(52), (int)h), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            }
        }
    }

    internal sealed class StepDots : MControl
    {
        private readonly int _step, _count;
        public StepDots(int step, int count) { _step = step; _count = count; }
        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(20));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            float dot = S(8), active = S(24), gap = S(8);
            float total = active + (_count - 1) * dot + (_count - 1) * gap, x = (Width - total) / 2f;
            for (int i = 0; i < _count; i++)
            {
                float w = i == _step ? active : dot;
                Theme.FillRound(g, i == _step ? p.Primary : p.OutlineVariant, new RectangleF(x, (Height - dot) / 2f, w, dot), dot / 2);
                x += w + gap;
            }
        }
    }

    /// <summary>Bottom navigation: text button on the left, filled button on the right.</summary>
    internal sealed class NavRow : MControl
    {
        public readonly MButton Secondary, Primary;

        public NavRow(string secondary, string primary)
        {
            Secondary = new MButton(secondary, ButtonStyle.Text);
            Primary = new MButton(primary, ButtonStyle.Filled);
            Controls.Add(Secondary);
            Controls.Add(Primary);
        }

        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(56));

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var a = Secondary.GetPreferredSize(Size.Empty);
            var b = Primary.GetPreferredSize(Size.Empty);
            Secondary.SetBounds(0, (Height - a.Height) / 2, a.Width, a.Height);
            Primary.SetBounds(Width - b.Width, (Height - b.Height) / 2, b.Width, b.Height);
        }
    }
}
