using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BudsOff.UI
{
    /// <summary>Base for the owner-drawn Material controls: double-buffered, DPI helper, hover/press state.</summary>
    internal abstract class MControl : Control
    {
        protected bool Hover, Pressed;

        protected MControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected int S(float px) => (int)Math.Round(px * DeviceDpi / 96.0);

        /// <summary>The color behind this control (the parent's surface), used for anti-aliased edges.</summary>
        protected Color Behind => Parent is MSurface s ? s.SurfaceColor : Theme.Colors.Surface;

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var b = new SolidBrush(Behind)) e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        /// <summary>Material state layer opacity for the current hover/press state.</summary>
        protected double StateOpacity => !Enabled ? 0 : Pressed ? 0.10 : Hover ? 0.08 : 0;
    }

    /// <summary>A plain panel that paints one surface color; children read it for their edges.</summary>
    internal class MSurface : Panel
    {
        public MSurface()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        public Color SurfaceColor { get; set; } = Theme.Colors.Surface;

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var b = new SolidBrush(SurfaceColor)) e.Graphics.FillRectangle(b, ClientRectangle);
        }
    }

    internal enum ButtonStyle { Filled, Tonal, Text }

    /// <summary>Material 3 common button (40 px tall, full pill shape).</summary>
    internal sealed class MButton : MControl
    {
        public ButtonStyle Style { get; set; } = ButtonStyle.Tonal;
        public string GlyphText { get; set; }

        public MButton(string text, ButtonStyle style)
        {
            Text = text;
            Style = style;
            Cursor = Cursors.Hand;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var t = TextRenderer.MeasureText(Text, Theme.Font(TypeRole.LabelLarge, DeviceDpi));
            int icon = GlyphText != null ? S(18 + 8) : 0;
            return new Size(t.Width + icon + S(Style == ButtonStyle.Text ? 24 : 48), S(40));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            Color bg, fg;
            switch (Style)
            {
                case ButtonStyle.Filled: bg = p.Primary; fg = p.OnPrimary; break;
                case ButtonStyle.Tonal: bg = p.SecondaryContainer; fg = p.OnSecondaryContainer; break;
                default: bg = Behind; fg = p.Primary; break;
            }
            if (!Enabled) { bg = Style == ButtonStyle.Text ? Behind : Theme.Blend(Behind, p.OnSurface, 0.12); fg = Theme.Blend(Behind, p.OnSurface, 0.38); }
            bg = Theme.Blend(bg, fg, StateOpacity);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Theme.FillRound(g, bg, r, Height / 2f);

            var font = Theme.Font(TypeRole.LabelLarge, DeviceDpi);
            var text = TextRenderer.MeasureText(Text, font);
            int icon = GlyphText != null ? S(18 + 8) : 0;
            int x = (Width - text.Width - icon) / 2;
            if (GlyphText != null)
                MenuRenderer.DrawGlyph(g, GlyphText, Theme.IconFont(16, DeviceDpi), fg, new RectangleF(x, (Height - S(18)) / 2f, S(18), S(18)));
            TextRenderer.DrawText(g, Text, font, new Rectangle(x + icon, 0, text.Width + S(2), Height), fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Round 40 px icon button (top bar: settings, back).</summary>
    internal sealed class IconButton : MControl
    {
        public string GlyphText { get; set; }

        public IconButton(string glyph, string tooltip, ToolTip tips)
        {
            GlyphText = glyph;
            Cursor = Cursors.Hand;
            AccessibleName = tooltip;
            tips?.SetToolTip(this, tooltip);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            if (StateOpacity > 0)
                using (var b = new SolidBrush(Theme.Blend(Behind, p.OnSurfaceVariant, StateOpacity)))
                    g.FillEllipse(b, 0, 0, Width - 1, Height - 1);
            MenuRenderer.DrawGlyph(g, GlyphText, Theme.IconFont(18, DeviceDpi), p.OnSurfaceVariant, ClientRectangle);
        }
    }

    /// <summary>Material 3 switch (52×32) with a short slide animation.</summary>
    internal sealed class MSwitch : MControl
    {
        private bool _checked;
        private float _pos; // 0 = off, 1 = on
        private readonly Timer _anim = new Timer { Interval = 15 };

        public event EventHandler Toggled;

        public MSwitch()
        {
            Cursor = Cursors.Hand;
            _anim.Tick += (s, e) =>
            {
                float target = _checked ? 1 : 0;
                _pos += Math.Sign(target - _pos) * 0.2f;
                if (Math.Abs(target - _pos) < 0.2f) { _pos = target; _anim.Stop(); }
                Invalidate();
            };
        }

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                if (IsHandleCreated && Visible) _anim.Start(); else _pos = value ? 1 : 0;
                Invalidate();
            }
        }

        public override Size GetPreferredSize(Size proposedSize) => new Size(S(52), S(32));

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Enabled) Toggled?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var track = new RectangleF(S(1), (Height - S(32)) / 2f, S(52) - S(2), S(32));
            bool on = _pos >= 0.5f;
            Switch.Paint(g, track, on, Enabled, DeviceDpi, Behind);
            if (StateOpacity > 0)
            {
                // Hover halo around the handle.
                float h = track.Height, cx = track.Left + h / 2 + (track.Width - h) * _pos;
                float r = S(20);
                using (var b = new SolidBrush(Theme.WithAlpha(on ? Theme.Colors.Primary : Theme.Colors.OnSurface, StateOpacity)))
                    g.FillEllipse(b, cx - r, track.Top + h / 2 - r, r * 2, r * 2);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Indeterminate circular progress indicator.</summary>
    internal sealed class Spinner : MControl
    {
        private readonly Timer _timer = new Timer { Interval = 16 };
        private float _angle;

        public Spinner()
        {
            _timer.Tick += (s, e) => { _angle = (_angle + 8) % 360; Invalidate(); };
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) _timer.Start(); else _timer.Stop();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            float w = S(4), size = Math.Min(Width, Height) - w - 2;
            var r = new RectangleF((Width - size) / 2f, (Height - size) / 2f, size, size);
            float sweep = 60 + 200 * (float)(0.5 + 0.5 * Math.Sin(_angle * Math.PI / 180));
            using (var pen = new Pen(Theme.Colors.Primary, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pen, r, _angle * 2, sweep);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Bottom message bar (inverse surface) that hides itself after a few seconds.</summary>
    internal sealed class Snackbar : MControl
    {
        private readonly Timer _hide = new Timer { Interval = 4000 };
        public string Title { get; private set; }

        public Snackbar()
        {
            Visible = false;
            _hide.Tick += (s, e) => { _hide.Stop(); Visible = false; };
            Click += (s, e) => Visible = false;
        }

        public void ShowMessage(string title, string text)
        {
            Title = title;
            Text = text;
            Visible = true;
            BringToFront();
            _hide.Stop();
            _hide.Interval = string.IsNullOrEmpty(text) || text.Length < 60 ? 4000 : 7000;
            _hide.Start();
            Invalidate();
        }

        /// <summary>Height needed for the message at the given width.</summary>
        public int MeasureHeight(int width)
        {
            var body = TextRenderer.MeasureText(Text ?? "", Theme.Font(TypeRole.BodyMedium, DeviceDpi, Text),
                new Size(width - S(32), int.MaxValue), TextFormatFlags.WordBreak);
            return S(14 + 20 + 4 + 14) + body.Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Prepare(g);
            var p = Theme.Colors;
            Theme.FillRound(g, p.InverseSurface, new RectangleF(0, 0, Width - 1, Height - 1), S(8));
            int y = S(14);
            TextRenderer.DrawText(g, Title, Theme.Font(TypeRole.LabelLarge, DeviceDpi, Title), new Rectangle(S(16), y, Width - S(32), S(20)),
                p.InverseOnSurface, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Text, Theme.Font(TypeRole.BodyMedium, DeviceDpi, Text), new Rectangle(S(16), y + S(24), Width - S(32), Height - y - S(24)),
                Theme.Blend(p.InverseSurface, p.InverseOnSurface, 0.85), TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _hide.Dispose();
            base.Dispose(disposing);
        }
    }
}
