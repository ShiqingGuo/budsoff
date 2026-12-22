using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BudsOff.UI
{
    /// <summary>
    /// Builds the Material-styled tray menu from a device list. Has no Bluetooth calls of its own, so
    /// <c>--render-ui</c> can fill it with sample devices for screenshots.
    /// </summary>
    internal sealed class TrayMenu
    {
        private readonly ContextMenuStrip _menu;

        public bool ShowAll { get; private set; }

        /// <summary>Shows "Open window" (the main window arrives in phase P3).</summary>
        public bool WindowAvailable { get; set; }

        public event Action<BtDevice> DeviceClicked;
        public event Action LanguageChanged;
        public event Action OpenWindowClicked;
        public event Action QuitClicked;
        public event Action RestoreAllClicked;

        public TrayMenu(ContextMenuStrip menu)
        {
            _menu = menu;
            _menu.Renderer = new MenuRenderer();
            _menu.ShowImageMargin = false;
            _menu.ShowCheckMargin = false;
            _menu.HandleCreated += (s, e) => Theme.ApplyWindowChrome(_menu.Handle);
        }

        /// <summary>Fills the menu. <paramref name="error"/> replaces the device list when Bluetooth couldn't be read.</summary>
        public void Populate(IReadOnlyList<BtDevice> devices, string error, ulong? busyAddress, ulong? lastDevice)
        {
            var palette = Theme.Colors;
            _menu.BackColor = palette.SurfaceContainer;
            _menu.Font = Theme.Font(TypeRole.BodyMedium, _menu.DeviceDpi);
            _menu.Items.Clear();
            _menu.Padding = new Padding(0, Scale(6), 0, Scale(6));

            var header = new HeaderMenuItem(Strings.AppName);
            header.Click += (s, e) => OpenWindowClicked?.Invoke();
            _menu.Items.Add(header);
            _menu.Items.Add(new ToolStripSeparator());

            if (error != null)
            {
                _menu.Items.Add(new NoteMenuItem(Strings.ReadDevicesFailed(error)));
            }
            else
            {
                var shown = ShowAll ? devices.ToList() : devices.Where(d => d.IsAudioDevice).ToList();
                if (shown.Count == 0)
                    _menu.Items.Add(new NoteMenuItem(devices.Count == 0 ? Strings.NoPairedDevices : Strings.NoHeadphones));
                foreach (var d in shown)
                {
                    var item = new DeviceMenuItem(d)
                    {
                        Busy = busyAddress == d.Address,
                        IsLast = lastDevice == d.Address,
                        Enabled = busyAddress == null,
                        ToolTipText = d.AddressText,
                    };
                    item.Click += (s, e) => DeviceClicked?.Invoke(d);
                    _menu.Items.Add(item);
                }
            }

            _menu.Items.Add(new ToolStripSeparator());
            if (WindowAvailable)
                _menu.Items.Add(Action(Glyph.OpenWindow, Strings.OpenWindow, () => OpenWindowClicked?.Invoke()));
            _menu.Items.Add(BuildSettingsMenu());
            _menu.Items.Add(Action(Glyph.Bluetooth, Strings.OpenBluetoothSettings, () =>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true })));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(Action(Glyph.Power, Strings.Quit, () => QuitClicked?.Invoke()));
            FitWidth(_menu);
        }

        /// <summary>Makes the menu as wide as its widest row (rows are drawn against the menu width).</summary>
        private static void FitWidth(ToolStrip strip)
        {
            int widest = strip.Items.Cast<ToolStripItem>().Where(i => !(i is ToolStripSeparator))
                .Select(i => i.GetPreferredSize(Size.Empty).Width).DefaultIfEmpty(0).Max();
            // The drop-down sizes itself from its own text metrics, which ignore the custom rows: force the width.
            strip.MinimumSize = new Size(widest + strip.Padding.Horizontal + 2, 0);
            // Fixed, equal row widths: the default layout gives each custom row its own width.
            foreach (ToolStripItem i in strip.Items)
            {
                int h = i is ToolStripSeparator ? (int)Math.Round(9 * strip.DeviceDpi / 96.0) : i.GetPreferredSize(Size.Empty).Height;
                i.AutoSize = false;
                i.Size = new Size(widest, h);
            }
        }

        private int Scale(int px) => (int)Math.Round(px * _menu.DeviceDpi / 96.0);

        private static GlyphMenuItem Action(string glyph, string text, Action onClick)
        {
            var item = new GlyphMenuItem(glyph, text);
            item.Click += (s, e) => onClick();
            return item;
        }

        private ToolStripMenuItem BuildSettingsMenu()
        {
            var settings = new GlyphMenuItem(Glyph.Settings, Strings.Settings);
            PrepareDropDown(settings);

            var guard = new GlyphMenuItem(null, Strings.AutoDisconnect) { Checked = AppSettings.AutoDisconnect };
            guard.Click += (s, e) => AppSettings.AutoDisconnect = !guard.Checked;
            settings.DropDownItems.Add(guard);

            var autostart = new GlyphMenuItem(null, Strings.StartWithWindows) { Checked = AppSettings.Autostart };
            autostart.Click += (s, e) => AppSettings.Autostart = !autostart.Checked;
            settings.DropDownItems.Add(autostart);

            var showAll = new GlyphMenuItem(null, Strings.ShowAllDevices) { Checked = ShowAll };
            showAll.Click += (s, e) => ShowAll = !ShowAll;
            settings.DropDownItems.Add(showAll);

            settings.DropDownItems.Add(new ToolStripSeparator());
            var restore = new GlyphMenuItem(Glyph.Restore, Strings.RestoreAll);
            restore.Click += (s, e) => RestoreAllClicked?.Invoke();
            settings.DropDownItems.Add(restore);
            var language = new GlyphMenuItem(Glyph.Language, Strings.Language);
            PrepareDropDown(language);
            string current = AppSettings.Language;
            foreach (var (value, label) in new[] { ("auto", Strings.LanguageAuto), ("en", Strings.LanguageEnglish), ("zh", Strings.LanguageChinese) })
            {
                var item = new GlyphMenuItem(null, label) { Checked = current == value };
                item.Click += (s, e) =>
                {
                    AppSettings.Language = value;
                    AppSettings.ApplyLanguage();
                    LanguageChanged?.Invoke();
                };
                language.DropDownItems.Add(item);
            }
            FitWidth(language.DropDown);
            settings.DropDownItems.Add(language);
            FitWidth(settings.DropDown);
            return settings;
        }

        private void PrepareDropDown(ToolStripMenuItem parent)
        {
            var dd = (ToolStripDropDownMenu)parent.DropDown;
            dd.Renderer = _menu.Renderer;
            dd.ShowImageMargin = false;
            dd.ShowCheckMargin = false;
            dd.BackColor = Theme.Colors.SurfaceContainer;
            dd.Font = _menu.Font;
            dd.Padding = new Padding(0, Scale(6), 0, Scale(6));
            dd.HandleCreated += (s, e) => Theme.ApplyWindowChrome(dd.Handle);
        }
    }

    // ---------- items ----------

    /// <summary>Plain menu row with an optional leading icon glyph and a trailing check mark.</summary>
    internal class GlyphMenuItem : ToolStripMenuItem
    {
        public string GlyphText { get; }

        public GlyphMenuItem(string glyph, string text) : base(text)
        {
            GlyphText = glyph;
        }

        protected int Dpi => Owner?.DeviceDpi ?? 96;
        protected int S(int px) => (int)Math.Round(px * Dpi / 96.0);

        public override Size GetPreferredSize(Size constrainingSize)
        {
            var text = TextRenderer.MeasureText(Text, Theme.Font(TypeRole.BodyMedium, Dpi, Text));
            int arrow = HasDropDownItems ? S(28) : 0;
            // 12 pad | 20 icon | 12 gap | text | 12 gap | 20 check | arrow | 12 pad, 36 px tall.
            return new Size(S(12 + 20 + 12) + text.Width + S(12 + 20 + 12) + arrow, S(36));
        }
    }

    /// <summary>The app name at the top; clicking it opens the main window.</summary>
    internal sealed class HeaderMenuItem : GlyphMenuItem
    {
        public HeaderMenuItem(string text) : base(Glyph.Headphone, text) { }

        public override Size GetPreferredSize(Size constrainingSize)
        {
            var text = TextRenderer.MeasureText(Text, Theme.Font(TypeRole.TitleSmall, Dpi));
            return new Size(S(12 + 28 + 12) + text.Width + S(24), S(44));
        }
    }

    /// <summary>A grey, non-clickable explanation line (empty list, read error, "switching…").</summary>
    internal sealed class NoteMenuItem : GlyphMenuItem
    {
        public NoteMenuItem(string text) : base(null, text) { Enabled = false; }
    }

    /// <summary>Two-line headphone row: name, "Audio on · Connected", and a switch on the right.</summary>
    internal sealed class DeviceMenuItem : GlyphMenuItem
    {
        public BtDevice Device { get; }
        public bool Busy { get; set; }
        public bool IsLast { get; set; }

        public DeviceMenuItem(BtDevice device) : base(Glyph.Headphone, device.DisplayName)
        {
            Device = device;
        }

        public string StatusLine
        {
            get
            {
                if (Busy) return Strings.SwitchingWait;
                var parts = new List<string> { Device.AudioEnabled ? Strings.AudioOn : Strings.AudioOff };
                if (Device.Connected) parts.Add(Strings.ConnectedCap);
                return string.Join(" · ", parts);
            }
        }

        public override Size GetPreferredSize(Size constrainingSize)
        {
            int w = Math.Max(TextRenderer.MeasureText(Text, Theme.Font(TypeRole.BodyMedium, Dpi, Text)).Width,
                             TextRenderer.MeasureText(StatusLine, Theme.Font(TypeRole.BodySmall, Dpi)).Width);
            // 12 | 36 avatar | 12 | text | 16 | 40 switch | 16
            return new Size(S(12 + 36 + 12) + w + S(16 + 40 + 16), S(56));
        }
    }

    // ---------- renderer ----------

    internal sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        /// <summary>
        /// Usable row width. Menu rows don't all get the same width, so draw against the menu's own width
        /// (TrayMenu sets its minimum width to fit the widest row).
        /// </summary>
        private static int W(ToolStripItem item)
        {
            var owner = item.Owner;
            return owner == null ? item.Width : Math.Min(item.Width, owner.DisplayRectangle.Right - item.Bounds.X);
        }

        private static int S(ToolStripItem item, float px) => (int)Math.Round(px * (item.Owner?.DeviceDpi ?? 96) / 96.0);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Colors.SurfaceContainer))
                e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (var pen = new Pen(Theme.Colors.OutlineVariant))
                e.Graphics.DrawRectangle(pen, r);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var pen = new Pen(Theme.Colors.OutlineVariant))
                e.Graphics.DrawLine(pen, 0, y, e.Item.Width, y);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var p = Theme.Colors;
            if (!e.Item.Selected || !e.Item.Enabled || e.Item is NoteMenuItem) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int inset = S(e.Item, 4);
            var r = new RectangleF(inset, 1, W(e.Item) - inset * 2, e.Item.Height - 2);
            Theme.FillRound(g, Theme.WithAlpha(p.OnSurface, 0.08), r, S(e.Item, 8));
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Colors.OnSurfaceVariant;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var p = Theme.Colors;
            var item = e.Item;
            int dpi = item.Owner?.DeviceDpi ?? 96;
            Color fg = item.Enabled ? p.OnSurface : p.OnSurfaceVariant;

            switch (item)
            {
                case DeviceMenuItem d:
                    DrawDevice(g, d, dpi);
                    return;
                case HeaderMenuItem h:
                {
                    int x = S(h, 12), size = S(h, 28);
                    var badge = new RectangleF(x, (h.Height - size) / 2f, size, size);
                    Theme.FillRound(g, p.Primary, badge, S(h, 8));
                    DrawGlyph(g, h.GlyphText, Theme.IconFont(16, dpi), p.OnPrimary, badge);
                    var tr = new Rectangle(x + size + S(h, 12), 0, W(h) - x - size - S(h, 24), h.Height);
                    TextRenderer.DrawText(g, h.Text, Theme.Font(TypeRole.TitleSmall, dpi), tr, p.OnSurface,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                    return;
                }
                case GlyphMenuItem gi:
                {
                    int x = S(gi, 12), icon = S(gi, 20);
                    var iconRect = new RectangleF(x, (gi.Height - icon) / 2f, icon, icon);
                    if (gi.GlyphText != null)
                        DrawGlyph(g, gi.GlyphText, Theme.IconFont(16, dpi), p.OnSurfaceVariant, iconRect);
                    var tr = new Rectangle(x + icon + S(gi, 12), 0, W(gi), gi.Height);
                    TextRenderer.DrawText(g, gi.Text, Theme.Font(TypeRole.BodyMedium, dpi, gi.Text), tr, fg,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                    if (gi.Checked)
                    {
                        int right = W(gi) - S(gi, 12) - icon - (gi.HasDropDownItems ? S(gi, 28) : 0);
                        DrawGlyph(g, Glyph.Checkmark, Theme.IconFont(16, dpi), p.Primary,
                            new RectangleF(right, iconRect.Y, icon, icon));
                    }
                    return;
                }
                default:
                    e.TextColor = fg;
                    base.OnRenderItemText(e);
                    return;
            }
        }

        private static void DrawDevice(Graphics g, DeviceMenuItem item, int dpi)
        {
            var p = Theme.Colors;
            var d = item.Device;
            bool on = d.AudioEnabled;

            // Leading avatar: tonal circle with the headphone glyph, plus a green dot when connected.
            int x = S(item, 12), av = S(item, 36);
            var avatar = new RectangleF(x, (item.Height - av) / 2f, av, av);
            using (var b = new SolidBrush(on ? p.PrimaryContainer : p.SurfaceContainerHighest))
                g.FillEllipse(b, avatar);
            DrawGlyph(g, Glyph.Headphone, Theme.IconFont(18, dpi), on ? p.OnPrimaryContainer : p.OnSurfaceVariant, avatar);
            if (d.Connected)
            {
                float dot = S(item, 10), ring = S(item, 2);
                var dr = new RectangleF(avatar.Right - dot, avatar.Bottom - dot, dot, dot);
                using (var b = new SolidBrush(p.SurfaceContainer)) g.FillEllipse(b, RectangleF.Inflate(dr, ring, ring));
                using (var b = new SolidBrush(p.Success)) g.FillEllipse(b, dr);
            }

            // Name and status line.
            int tx = x + av + S(item, 12);
            int switchW = S(item, 40);
            int tw = W(item) - tx - S(item, 16) - switchW - S(item, 16);
            int mid = item.Height / 2;
            var nameFont = Theme.Font(TypeRole.BodyMedium, dpi, d.DisplayName);
            var subFont = Theme.Font(TypeRole.BodySmall, dpi);
            int star = item.IsLast ? S(item, 20) : 0;
            var nameFlags = TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, d.DisplayName, nameFont, new Rectangle(tx, mid - nameFont.Height, tw - star, nameFont.Height), p.OnSurface, nameFlags);
            if (item.IsLast)
            {
                // Star (icon font) after the name marks the headphone that double-click switches.
                int nameW = Math.Min(TextRenderer.MeasureText(g, d.DisplayName, nameFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width, tw - star);
                DrawGlyph(g, "\uE735", Theme.IconFont(11, dpi), p.Primary, new RectangleF(tx + nameW + S(item, 2), mid - nameFont.Height, S(item, 16), nameFont.Height));
            }
            TextRenderer.DrawText(g, item.StatusLine, subFont, new Rectangle(tx, mid + S(item, 1), tw, subFont.Height + S(item, 2)),
                p.OnSurfaceVariant, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Trailing Material 3 switch (40×24 here, a compact version of the 52×32 spec).
            var track = new RectangleF(W(item) - S(item, 16) - switchW, (item.Height - S(item, 24)) / 2f, switchW, S(item, 24));
            Switch.Paint(g, track, on, item.Enabled && !item.Busy, dpi, p.SurfaceContainer);
        }

        internal static void DrawGlyph(Graphics g, string glyph, Font font, Color color, RectangleF r)
        {
            TextRenderer.DrawText(g, glyph, font, Rectangle.Round(r), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Material 3 switch painting, shared by the menu and the main window.</summary>
    internal static class Switch
    {
        public static void Paint(Graphics g, RectangleF track, bool on, bool enabled, int dpi, Color background)
        {
            var p = Theme.Colors;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float h = track.Height, radius = h / 2f;
            float outline = Math.Max(1f, 2f * dpi / 96f);
            Color trackColor = on ? p.Primary : p.SurfaceContainerHighest;
            Color handleColor = on ? p.OnPrimary : p.Outline;
            if (!enabled)
            {
                trackColor = Theme.Blend(background, on ? p.OnSurface : p.SurfaceContainerHighest, on ? 0.12 : 1);
                handleColor = Theme.Blend(background, p.OnSurface, on ? 1 : 0.38);
                if (on) handleColor = background;
            }

            Theme.FillRound(g, trackColor, track, radius);
            if (!on)
            {
                using (var pen = new Pen(enabled ? p.Outline : Theme.Blend(background, p.OnSurface, 0.12), outline))
                using (var path = Theme.RoundRect(RectangleF.Inflate(track, -outline / 2, -outline / 2), radius - outline / 2))
                    g.DrawPath(pen, path);
            }

            // Handle: 16/24 of the track height when off, 24/32 when on (Material spec proportions).
            float d = on ? h * 0.75f : h * 0.5f;
            float cx = on ? track.Right - radius : track.Left + radius;
            var handle = new RectangleF(cx - d / 2, track.Top + (h - d) / 2, d, d);
            using (var b = new SolidBrush(handleColor)) g.FillEllipse(b, handle);
        }
    }
}
