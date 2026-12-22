using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BudsOff.UI
{
    /// <summary>One headphone: avatar, name, status line and an audio switch (spinner while switching).</summary>
    internal sealed class DeviceCard : MControl
    {
        private readonly MSwitch _switch = new MSwitch();
        private readonly Spinner _spinner = new Spinner { Visible = false };
        private BtDevice _device;
        private bool _busy, _isLast;

        public event Action<BtDevice> ToggleRequested;

        public DeviceCard(BtDevice device, ToolTip tips)
        {
            Controls.Add(_switch);
            Controls.Add(_spinner);
            _switch.Toggled += (s, e) => ToggleRequested?.Invoke(_device);
            Update(device, false, false, true);
            tips?.SetToolTip(this, device.AddressText);
        }

        public BtDevice Device => _device;

        public void Update(BtDevice device, bool busy, bool isLast, bool enabled)
        {
            _device = device;
            _busy = busy;
            _isLast = isLast;
            _switch.Checked = device.AudioEnabled;
            _switch.Enabled = enabled && !busy;
            _switch.Visible = !busy;
            _spinner.Visible = busy;
            AccessibleName = device.DisplayName;
            Invalidate();
        }

        public string StatusLine
        {
            get
            {
                if (_busy) return Strings.SwitchingWait;
                if (!_device.AudioEnabled) return Strings.AudioOff + " · " + Strings.WontAutoConnect;
                return Strings.AudioOn + " · " + (_device.Connected ? Strings.ConnectedCap : Strings.NotConnected);
            }
        }

        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(_isLast ? 96 : 76));

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var sz = _switch.GetPreferredSize(Size.Empty);
            int top = S(38) - sz.Height / 2;
            _switch.SetBounds(Width - S(20) - sz.Width, top, sz.Width, sz.Height);
            _spinner.SetBounds(Width - S(20) - S(28) - S(12), S(38) - S(14), S(28), S(28));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            var card = new RectangleF(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, p.SurfaceContainerLow, card, S(16));
            if (!p.Dark)
                using (var pen = new Pen(p.OutlineVariant))
                using (var path = Theme.RoundRect(card, S(16)))
                    g.DrawPath(pen, path);

            bool on = _device.AudioEnabled;
            int av = S(44), x = S(16), cy = S(38);
            var avatar = new RectangleF(x, cy - av / 2f, av, av);
            using (var b = new SolidBrush(on ? p.PrimaryContainer : p.SurfaceContainerHighest)) g.FillEllipse(b, avatar);
            MenuRenderer.DrawGlyph(g, Glyph.Headphone, Theme.IconFont(20, DeviceDpi), on ? p.OnPrimaryContainer : p.OnSurfaceVariant, avatar);
            if (_device.Connected)
            {
                float dot = S(12), ring = S(2.5f);
                var dr = new RectangleF(avatar.Right - dot, avatar.Bottom - dot, dot, dot);
                using (var b = new SolidBrush(p.SurfaceContainerLow)) g.FillEllipse(b, RectangleF.Inflate(dr, ring, ring));
                using (var b = new SolidBrush(p.Success)) g.FillEllipse(b, dr);
            }

            int tx = x + av + S(16), tw = Width - tx - S(20) - S(52) - S(12);
            var nameFont = Theme.Font(TypeRole.TitleMedium, DeviceDpi, _device.DisplayName);
            var subFont = Theme.Font(TypeRole.BodyMedium, DeviceDpi);
            TextRenderer.DrawText(g, _device.DisplayName, nameFont, new Rectangle(tx, cy - nameFont.Height - S(1), tw, nameFont.Height + S(2)),
                p.OnSurface, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, StatusLine, subFont, new Rectangle(tx, cy + S(2), tw, subFont.Height + S(2)),
                p.OnSurfaceVariant, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_isLast)
            {
                // Hint chip: double-clicking the tray icon switches this one.
                var font = Theme.Font(TypeRole.LabelMedium, DeviceDpi);
                string text = Strings.TrayShortcutHint;
                var size = TextRenderer.MeasureText(text, font);
                var chip = new RectangleF(tx, S(66), size.Width + S(28), S(22));
                Theme.FillRound(g, p.SecondaryContainer, chip, S(6));
                MenuRenderer.DrawGlyph(g, "", Theme.IconFont(11, DeviceDpi), p.OnSecondaryContainer,
                    new RectangleF(chip.X + S(4), chip.Y, S(16), chip.Height));
                TextRenderer.DrawText(g, text, font, new Rectangle((int)chip.X + S(20), (int)chip.Y, size.Width + S(4), (int)chip.Height),
                    p.OnSecondaryContainer, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (_switch.Enabled) ToggleRequested?.Invoke(_device);
        }
    }

    /// <summary>Settings row: title, supporting text and a trailing switch; the whole row toggles.</summary>
    internal sealed class SettingRow : MControl
    {
        private readonly MSwitch _switch = new MSwitch();
        private readonly string _subtitle;

        public event Action<bool> Changed;

        public SettingRow(string title, string subtitle, bool value)
        {
            Text = title;
            _subtitle = subtitle;
            Cursor = Cursors.Hand;
            _switch.Checked = value;
            _switch.Toggled += (s, e) => Flip();
            Controls.Add(_switch);
        }

        public bool Value => _switch.Checked;

        private void Flip()
        {
            _switch.Checked = !_switch.Checked;
            Changed?.Invoke(_switch.Checked);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Flip(); }

        private int TextWidth => Width - S(16) - S(52) - S(16) - S(16);

        public override Size GetPreferredSize(Size proposedSize)
        {
            int w = proposedSize.Width - S(16 + 52 + 16 + 16);
            var sub = string.IsNullOrEmpty(_subtitle) ? Size.Empty : TextRenderer.MeasureText(_subtitle, Theme.Font(TypeRole.BodyMedium, DeviceDpi),
                new Size(Math.Max(w, 50), int.MaxValue), TextFormatFlags.WordBreak);
            return new Size(proposedSize.Width, Math.Max(S(56), S(12 + 22 + 12) + sub.Height));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var sz = _switch.GetPreferredSize(Size.Empty);
            _switch.SetBounds(Width - S(16) - sz.Width, (Height - sz.Height) / 2, sz.Width, sz.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            if (StateOpacity > 0)
                Theme.FillRound(g, Theme.Blend(Behind, p.OnSurface, StateOpacity), new RectangleF(0, 0, Width - 1, Height - 1), S(12));
            TextRenderer.DrawText(g, Text, Theme.Font(TypeRole.BodyMedium, DeviceDpi) /* list item headline */,
                new Rectangle(S(16), S(12), TextWidth, S(22)), p.OnSurface,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(_subtitle))
                TextRenderer.DrawText(g, _subtitle, Theme.Font(TypeRole.BodySmall, DeviceDpi),
                    new Rectangle(S(16), S(12 + 22), TextWidth, Height - S(12 + 22)), p.OnSurfaceVariant,
                    TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Material segmented button: one choice out of a few (language).</summary>
    internal sealed class Segmented : MControl
    {
        private readonly List<(string value, string label)> _items;
        private int _hoverIndex = -1;

        public string Value { get; private set; }
        public event Action<string> Changed;

        public Segmented(IEnumerable<(string value, string label)> items, string value)
        {
            _items = new List<(string, string)>(items);
            Value = value;
            Cursor = Cursors.Hand;
        }

        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(40));

        private RectangleF Segment(int i)
        {
            float w = (Width - 1f) / _items.Count;
            return new RectangleF(i * w, 0, w, Height - 1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = Math.Min(_items.Count - 1, Math.Max(0, (int)(e.X / ((Width - 1f) / _items.Count))));
            if (i != _hoverIndex) { _hoverIndex = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = Math.Min(_items.Count - 1, Math.Max(0, (int)(e.X / ((Width - 1f) / _items.Count))));
            if (_items[i].value == Value) return;
            Value = _items[i].value;
            Invalidate();
            Changed?.Invoke(Value);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            var all = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            using (var clip = Theme.RoundRect(all, all.Height / 2))
            {
                g.SetClip(clip);
                for (int i = 0; i < _items.Count; i++)
                {
                    var r = Segment(i);
                    bool sel = _items[i].value == Value;
                    Color bg = sel ? p.SecondaryContainer : Behind;
                    if (i == _hoverIndex) bg = Theme.Blend(bg, p.OnSurface, 0.08);
                    using (var b = new SolidBrush(bg)) g.FillRectangle(b, r);
                    Color fg = sel ? p.OnSecondaryContainer : p.OnSurface;
                    var font = Theme.Font(TypeRole.LabelLarge, DeviceDpi);
                    var tsize = TextRenderer.MeasureText(_items[i].label, font);
                    int icon = sel && tsize.Width + S(18 + 6) < r.Width - S(16) ? S(18 + 6) : 0;
                    int x = (int)(r.X + (r.Width - tsize.Width - icon) / 2);
                    if (icon > 0)
                        MenuRenderer.DrawGlyph(g, Glyph.Checkmark, Theme.IconFont(14, DeviceDpi), fg, new RectangleF(x, 0, S(18), Height));
                    TextRenderer.DrawText(g, _items[i].label, font, new Rectangle(x + icon, 0, tsize.Width + S(2), Height), fg,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                    if (i > 0)
                        using (var pen = new Pen(p.Outline)) g.DrawLine(pen, r.X, 0, r.X, Height);
                }
                g.ResetClip();
            }
            using (var pen = new Pen(p.Outline))
            using (var path = Theme.RoundRect(all, all.Height / 2))
                g.DrawPath(pen, path);
        }
    }

    /// <summary>Section label, Material "title small" in primary color.</summary>
    internal sealed class SectionLabel : MControl
    {
        public SectionLabel(string text) { Text = text; }
        public override Size GetPreferredSize(Size proposedSize) => new Size(proposedSize.Width, S(40));

        protected override void OnPaint(PaintEventArgs e)
        {
            Prepare(e.Graphics);
            TextRenderer.DrawText(e.Graphics, Text, Theme.Font(TypeRole.TitleSmall, DeviceDpi), new Rectangle(S(16), S(12), Width - S(32), Height - S(12)),
                Theme.Colors.Primary, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Wrapped paragraph text.</summary>
    internal sealed class TextBlock : MControl
    {
        private readonly TypeRole _role;
        public Color? ForeColorOverride { get; set; }
        public TextFormatFlags Align { get; set; } = TextFormatFlags.Left;

        public TextBlock(string text, TypeRole role) { Text = text; _role = role; }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var s = TextRenderer.MeasureText(Text, Theme.Font(_role, DeviceDpi, Text), new Size(Math.Max(proposedSize.Width, 50), int.MaxValue),
                TextFormatFlags.WordBreak);
            return new Size(proposedSize.Width, s.Height + S(2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Prepare(e.Graphics);
            TextRenderer.DrawText(e.Graphics, Text, Theme.Font(_role, DeviceDpi, Text), ClientRectangle,
                ForeColorOverride ?? Theme.Colors.OnSurfaceVariant, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | Align);
        }
    }

    /// <summary>Settings row with title, supporting text and a trailing button.</summary>
    internal sealed class ActionRow : MControl
    {
        private readonly string _subtitle;
        public readonly MButton Button;

        public ActionRow(string title, string subtitle, string buttonText)
        {
            Text = title;
            _subtitle = subtitle;
            Button = new MButton(buttonText, ButtonStyle.Tonal);
            Controls.Add(Button);
        }

        private int ButtonWidth => Button.GetPreferredSize(Size.Empty).Width;

        public override Size GetPreferredSize(Size proposedSize)
        {
            int w = proposedSize.Width - S(16 + 16 + 16) - ButtonWidth;
            var sub = TextRenderer.MeasureText(_subtitle, Theme.Font(TypeRole.BodySmall, DeviceDpi), new Size(Math.Max(w, 50), int.MaxValue),
                TextFormatFlags.WordBreak);
            return new Size(proposedSize.Width, Math.Max(S(64), S(12 + 22 + 12) + sub.Height));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int bw = ButtonWidth;
            Button.SetBounds(Width - S(16) - bw, (Height - S(40)) / 2, bw, S(40));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            int tw = Width - S(16 + 16 + 16) - ButtonWidth;
            TextRenderer.DrawText(g, Text, Theme.Font(TypeRole.BodyMedium, DeviceDpi), new Rectangle(S(16), S(12), tw, S(22)), p.OnSurface,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _subtitle, Theme.Font(TypeRole.BodySmall, DeviceDpi), new Rectangle(S(16), S(34), tw, Height - S(34)),
                p.OnSurfaceVariant, TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }
}
