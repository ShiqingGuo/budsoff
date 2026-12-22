using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BudsOff.UI
{
    /// <summary>Material 3 color roles for one brightness: neutral surfaces, Google blue (#0B57D0) accents.</summary>
    internal sealed class Palette
    {
        public bool Dark;
        public Color Primary, OnPrimary, PrimaryContainer, OnPrimaryContainer;
        public Color SecondaryContainer, OnSecondaryContainer;
        public Color Surface, SurfaceContainerLow, SurfaceContainer, SurfaceContainerHigh, SurfaceContainerHighest;
        public Color OnSurface, OnSurfaceVariant, Outline, OutlineVariant;
        public Color Success, Error, InverseSurface, InverseOnSurface;

        public static readonly Palette Light = new Palette
        {
            Dark = false,
            Primary = Hex(0x0B57D0), OnPrimary = Hex(0xFFFFFF),
            PrimaryContainer = Hex(0xD3E3FD), OnPrimaryContainer = Hex(0x041E49),
            SecondaryContainer = Hex(0xC2E7FF), OnSecondaryContainer = Hex(0x001D35),
            // Neutral greys (like Chrome and Windows 11 menus); blue is kept for accents only.
            Surface = Hex(0xF7F7F7), SurfaceContainerLow = Hex(0xFFFFFF), SurfaceContainer = Hex(0xFFFFFF),
            SurfaceContainerHigh = Hex(0xF0F0F0), SurfaceContainerHighest = Hex(0xE4E4E4),
            OnSurface = Hex(0x1F1F1F), OnSurfaceVariant = Hex(0x5F6368),
            Outline = Hex(0x80868B), OutlineVariant = Hex(0xE0E0E0),
            Success = Hex(0x146C2E), Error = Hex(0xB3261E),
            InverseSurface = Hex(0x303030), InverseOnSurface = Hex(0xF2F2F2),
        };

        public static readonly Palette DarkPalette = new Palette
        {
            Dark = true,
            Primary = Hex(0xA8C7FA), OnPrimary = Hex(0x062E6F),
            PrimaryContainer = Hex(0x0842A0), OnPrimaryContainer = Hex(0xD3E3FD),
            SecondaryContainer = Hex(0x004A77), OnSecondaryContainer = Hex(0xC2E7FF),
            Surface = Hex(0x1F1F1F), SurfaceContainerLow = Hex(0x2B2B2B), SurfaceContainer = Hex(0x2B2B2B),
            SurfaceContainerHigh = Hex(0x333333), SurfaceContainerHighest = Hex(0x3E3E3E),
            OnSurface = Hex(0xE8EAED), OnSurfaceVariant = Hex(0xBDC1C6),
            Outline = Hex(0x8E918F), OutlineVariant = Hex(0x3F3F3F),
            Success = Hex(0x6DD58C), Error = Hex(0xF2B8B5),
            InverseSurface = Hex(0xE3E3E3), InverseOnSurface = Hex(0x303030),
        };

        private static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    }

    /// <summary>Theme state, fonts, icon glyphs and small drawing helpers shared by the menu and the main window.</summary>
    internal static class Theme
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <summary>Forced brightness for screenshots; null follows Windows.</summary>
        public static bool? ForceDark { get; set; }

        public static Palette Colors => AppsDark ? Palette.DarkPalette : Palette.Light;

        /// <summary>Apps use dark mode (Settings → Personalization → Colors → app mode).</summary>
        public static bool AppsDark => ForceDark ?? ReadDark("AppsUseLightTheme");

        /// <summary>The taskbar is dark (Windows mode). Picks the tray icon variant.</summary>
        public static bool TaskbarDark => ForceDark ?? ReadDark("SystemUsesLightTheme");

        private static bool ReadDark(string value)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
                    return key?.GetValue(value) is int v && v == 0;
            }
            catch { return false; }
        }

        // ---------- fonts ----------

        private static readonly Lazy<HashSet<string>> Installed = new Lazy<HashSet<string>>(() =>
        {
            using (var fonts = new InstalledFontCollection())
                return new HashSet<string>(fonts.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        });

        private static string Pick(params string[] names) =>
            names.FirstOrDefault(n => Installed.Value.Contains(n)) ?? names.Last();

        // Embedded fonts (tools/make_fonts.py): Google Sans Flex for Latin, Noto Sans SC subset for Chinese UI text.
        private static readonly PrivateFontCollection Embedded = new PrivateFontCollection();
        private static readonly Dictionary<string, HashSet<int>> Coverage = new Dictionary<string, HashSet<int>>();
        private static readonly Lazy<bool> EmbeddedLoaded = new Lazy<bool>(LoadEmbeddedFonts);

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr data, uint length, IntPtr reserved, ref uint fonts);

        /// <summary>
        /// Registers each font twice: with GDI+ (so a Font object can name the family) and with GDI
        /// (TextRenderer draws through GDI). The memory stays allocated for the life of the process.
        /// </summary>
        private static bool LoadEmbeddedFonts()
        {
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                foreach (var (file, family) in new[] { ("BtATSans", "BtAT Sans"), ("BtATSansMedium", "BtAT Sans Medium"),
                             ("BtATDisplay", "BtAT Display"), ("BtATSC", "BtAT SC"), ("BtATSCMedium", "BtAT SC Medium") })
                {
                    byte[] data;
                    using (var st = asm.GetManifestResourceStream($"BudsOff.Fonts.{file}.ttf"))
                    {
                        if (st == null) return false;
                        data = new byte[st.Length];
                        st.Read(data, 0, data.Length);
                    }
                    IntPtr mem = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, mem, data.Length);
                    Embedded.AddMemoryFont(mem, data.Length);
                    uint count = 0;
                    AddFontMemResourceEx(mem, (uint)data.Length, IntPtr.Zero, ref count);

                    using (var st = asm.GetManifestResourceStream($"BudsOff.Fonts.{file}.chars"))
                    using (var reader = new System.IO.StreamReader(st))
                        Coverage[family] = new HashSet<int>(reader.ReadToEnd().Split(',')
                            .Select(h => Convert.ToInt32(h.Trim(), 16)));
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Family for a role in the current language: weights are separate families (see make_fonts.py).</summary>
        private static string EmbeddedFamily(TypeRole role)
        {
            bool medium = role == TypeRole.TitleMedium || role == TypeRole.TitleSmall
                          || role == TypeRole.LabelLarge || role == TypeRole.LabelMedium;
            if (Strings.Current == Lang.Zh) return medium ? "BtAT SC Medium" : "BtAT SC";
            if (role == TypeRole.TitleLarge) return "BtAT Display";
            return medium ? "BtAT Sans Medium" : "BtAT Sans";
        }

        /// <summary>System face used when the embedded fonts can't show a text (or failed to load).</summary>
        private static string SystemFamily => Strings.Current == Lang.Zh
            ? Pick("Microsoft YaHei UI", "Segoe UI")
            : Pick("Segoe UI Variable Text", "Segoe UI");

        /// <summary>System icon font: Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on Windows 10.</summary>
        public static string IconFamily => Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

        /// <summary>Type scale in pixels at 96 DPI (body = 15 px, a step above Material's 14 for legibility).</summary>
        private static float Px(TypeRole role)
        {
            switch (role)
            {
                case TypeRole.TitleLarge: return 24;
                case TypeRole.TitleMedium: return 17;
                case TypeRole.TitleSmall: return 15;
                case TypeRole.LabelLarge: return 15;
                case TypeRole.LabelMedium: return 13;
                case TypeRole.BodySmall: return 13;
                default: return 15;
            }
        }

        private static bool IsMedium(TypeRole role) => role == TypeRole.TitleMedium || role == TypeRole.TitleSmall
                                                        || role == TypeRole.LabelLarge || role == TypeRole.LabelMedium;

        /// <summary>Font for fixed UI text (everything in Strings is covered by the embedded fonts).</summary>
        public static Font Font(TypeRole role, int dpi = 96) => Font(role, dpi, null);

        /// <summary>
        /// Font for a text that may hold characters outside the embedded subset (device names, Windows error
        /// messages): falls back to the system face in that case.
        /// </summary>
        public static Font Font(TypeRole role, int dpi, string text)
        {
            float px = Px(role) * dpi / 96f;
            if (EmbeddedLoaded.Value)
            {
                string family = EmbeddedFamily(role);
                if (text == null || Covers(family, text))
                {
                    var ff = Embedded.Families.FirstOrDefault(f => f.Name == family);
                    if (ff != null) return Cached(ff.Name, px, FontStyle.Regular, ff);
                }
            }
            return Cached(SystemFamily, px, IsMedium(role) ? FontStyle.Bold : FontStyle.Regular, null);
        }

        private static bool Covers(string family, string text)
        {
            if (!Coverage.TryGetValue(family, out var set)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text[i]) && i + 1 < text.Length ? char.ConvertToUtf32(text[i], text[++i]) : text[i];
                if (cp >= 0x20 && !set.Contains(cp)) return false;
            }
            return true;
        }

        public static Font IconFont(float px96, int dpi = 96) => Cached(IconFamily, px96 * dpi / 96f, FontStyle.Regular, null);

        private static Font Cached(string family, float px, FontStyle style, FontFamily embedded)
        {
            string key = $"{family}|{px:0.0}|{style}";
            lock (FontCache)
            {
                if (!FontCache.TryGetValue(key, out var f))
                    FontCache[key] = f = embedded != null
                        ? new Font(embedded, px, style, GraphicsUnit.Pixel)
                        : new Font(family, px, style, GraphicsUnit.Pixel);
                return f;
            }
        }

        // ---------- drawing helpers ----------

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            using (var b = new SolidBrush(c))
            using (var p = RoundRect(r, radius))
                g.FillPath(b, p);
        }

        public static Color WithAlpha(Color c, double opacity) => Color.FromArgb((int)Math.Round(255 * opacity), c);

        /// <summary>Blends an overlay onto a base color (Material state layers: 8% hover, 10% press).</summary>
        public static Color Blend(Color baseColor, Color overlay, double opacity) => Color.FromArgb(255,
            (int)(baseColor.R + (overlay.R - baseColor.R) * opacity),
            (int)(baseColor.G + (overlay.G - baseColor.G) * opacity),
            (int)(baseColor.B + (overlay.B - baseColor.B) * opacity));

        // ---------- Windows 11 window chrome ----------

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Rounded corners (Windows 11) and, for top-level windows, a dark title bar. Harmless on Windows 10.</summary>
        public static void ApplyWindowChrome(IntPtr hwnd, bool small = false)
        {
            try
            {
                int corner = small ? 3 : 2; // DWMWCP_ROUNDSMALL : DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref corner, sizeof(int));
                int dark = AppsDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }

    internal enum TypeRole { TitleLarge, TitleMedium, TitleSmall, LabelLarge, LabelMedium, BodyMedium, BodySmall }

    /// <summary>Glyph code points present in both Segoe Fluent Icons and Segoe MDL2 Assets.</summary>
    internal static class Glyph
    {
        public const string Headphone = "";
        public const string Settings = "";
        public const string Bluetooth = "";
        public const string Checkmark = "";
        public const string Back = "";
        public const string Power = "";
        public const string Info = "";
        public const string OpenWindow = "";
        public const string Language = "";
        public const string Refresh = "";
        public const string Restore = "";
    }
}
