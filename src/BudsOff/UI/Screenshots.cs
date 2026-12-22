using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BudsOff.UI
{
    /// <summary>
    /// <c>BudsOff.exe --render-ui DIR</c>: draws the UI with sample headphones (light/dark × English/Chinese)
    /// into PNG files, so the look can be reviewed from CI without touching a real Bluetooth setup.
    /// </summary>
    internal static class Screenshots
    {
        public static int Run(string dir)
        {
            Directory.CreateDirectory(dir);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var savedLang = Strings.Current;
            try
            {
                foreach (var dark in new[] { false, true })
                foreach (var lang in new[] { Lang.En, Lang.Zh })
                {
                    Theme.ForceDark = dark;
                    Strings.Current = lang;
                    string suffix = $"{(dark ? "dark" : "light")}-{(lang == Lang.En ? "en" : "zh")}";
                    RenderMenu(Path.Combine(dir, $"menu-{suffix}.png"), false);
                    RenderMenu(Path.Combine(dir, $"menu-settings-{suffix}.png"), true);
                    RenderWindow(Path.Combine(dir, $"window-{suffix}.png"), SampleDevices(), page: 0);
                    RenderWindow(Path.Combine(dir, $"window-settings-{suffix}.png"), SampleDevices(), page: 1);
                    RenderWindow(Path.Combine(dir, $"window-empty-{suffix}.png"), new List<BtDevice>(), page: 0);
                    RenderWindow(Path.Combine(dir, $"window-snackbar-{suffix}.png"), SampleDevices(), page: 2);
                    RenderWindow(Path.Combine(dir, $"window-many-{suffix}.png"), ManyDevices(), page: 0);
                    RenderWindow(Path.Combine(dir, $"narrow-{suffix}.png"), SampleDevices(), page: 0, narrow: true);
                    RenderWindow(Path.Combine(dir, $"narrow-settings-{suffix}.png"), SampleDevices(), page: 1, narrow: true);
                    RenderWindow(Path.Combine(dir, $"narrow-welcome-2-{suffix}.png"), SampleDevices(), page: 11, narrow: true);
                    RenderWindow(Path.Combine(dir, $"welcome-2-many-{suffix}.png"), ManyDevices(), page: 11);
                    for (int step = 0; step < WelcomePage.StepCount; step++)
                        RenderWindow(Path.Combine(dir, $"welcome-{step + 1}-{suffix}.png"), SampleDevices(), page: 10 + step);
                }
                RenderTrayIcons(Path.Combine(dir, "tray-icons.png"));
                Console.WriteLine("Rendered to " + Path.GetFullPath(dir));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                Theme.ForceDark = null;
                Strings.Current = savedLang;
            }
        }

        public static List<BtDevice> SampleDevices() => new List<BtDevice>
        {
            Sample(0xAC800A123456, "WH-CH720N", on: true, connected: true),
            Sample(0x70F94A112233, "AirPods Pro", on: false, connected: false),
            Sample(0x5C3A45998877, "Galaxy Buds2", on: true, connected: false),
        };

        /// <summary>Enough headphones to overflow the window (checks scrolling and the pinned tour buttons).</summary>
        public static List<BtDevice> ManyDevices()
        {
            var list = SampleDevices();
            for (int i = 0; i < 5; i++)
                list.Add(Sample(0x001122330000UL + (ulong)i, $"Headphones {i + 1}", on: i % 2 == 0, connected: false));
            return list;
        }

        private static BtDevice Sample(ulong address, string name, bool on, bool connected) => new BtDevice
        {
            Address = address,
            Name = name,
            ClassOfDevice = 0x240404, // Audio/Video, wearable headset
            Connected = connected,
            EnabledServices = on ? BluetoothServices.AudioServices.ToList() : new List<Guid>(),
        };

        private static void RenderMenu(string path, bool openSettings)
        {
            using (var menu = new ContextMenuStrip())
            {
                var tray = new TrayMenu(menu) { WindowAvailable = true };
                var devices = SampleDevices();
                tray.Populate(devices, null, null, devices[0].Address);
                menu.Show(new Point(-10000, -10000));
                Application.DoEvents();

                ToolStripDropDown target = menu;
                if (openSettings)
                {
                    var settings = menu.Items.OfType<ToolStripMenuItem>().First(i => i.Text == Strings.Settings);
                    settings.Select();
                    settings.ShowDropDown();
                    Application.DoEvents();
                    target = settings.DropDown;
                }
                else
                {
                    // Show the hover state on the first headphone.
                    menu.Items.OfType<DeviceMenuItem>().First().Select();
                    Application.DoEvents();
                }

                Save(target, path);
                menu.Close();
            }
        }

        /// <summary>
        /// page 0 = devices, 1 = settings, 2 = devices with a snackbar, 10+n = welcome step n.
        /// Default window size (wide, with the navigation pane) or <paramref name="narrow"/> (single column).
        /// </summary>
        private static void RenderWindow(string path, List<BtDevice> devices, int page, bool narrow = false)
        {
            using (var form = new MainForm(null) { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual })
            {
                form.Location = new Point(-10000, -10000);
                if (narrow) form.ClientSize = new Size((int)(420 * form.DeviceDpi / 96.0), (int)(640 * form.DeviceDpi / 96.0));
                form.LastDeviceOverride = devices.Count > 0 ? devices[0].Address : (ulong?)null;
                form.Show();
                form.SetDevices(devices, null);
                if (page == 1) form.ShowSettings(true);
                if (page == 2) form.ShowSnackbar(devices[1].DisplayName, Strings.AudioOffDone);
                if (page >= 10) form.ShowWelcome(page - 10);
                form.PerformLayout();
                form.Refresh();
                Application.DoEvents();
                System.Threading.Thread.Sleep(200);
                Application.DoEvents();
                SaveWindow(form, path);
                form.Close();
            }
        }

        /// <summary>
        /// DrawToBitmap paints overlapping children in reverse z-order, so the snackbar (an overlay) is drawn
        /// again on top afterwards. (PrintWindow was tried: it returns unpainted black areas for offscreen windows.)
        /// </summary>
        private static void SaveWindow(Form form, string path)
        {
            using (var bmp = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb))
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                foreach (var overlay in form.Controls.OfType<Snackbar>().Where(c => c.Visible))
                    using (var o = new Bitmap(overlay.Width, overlay.Height))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        overlay.DrawToBitmap(o, new Rectangle(0, 0, o.Width, o.Height));
                        g.DrawImage(o, overlay.Left, overlay.Top);
                    }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static void Save(Control c, string path)
        {
            using (var bmp = new Bitmap(c.Width, c.Height, PixelFormat.Format32bppArgb))
            {
                c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static void RenderTrayIcons(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 48 };
            using (var bmp = new Bitmap(520, 200))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(243, 243, 243));
                using (var b = new SolidBrush(Color.FromArgb(32, 32, 32))) g.FillRectangle(b, 0, 100, 520, 100);
                foreach (var dark in new[] { false, true })
                {
                    int x = 12, y = dark ? 126 : 26;
                    foreach (var name in new[] { "on", "off" })
                    foreach (var s in sizes)
                    {
                        using (var icon = TrayIcons.Load($"tray-{name}-{(dark ? "dark" : "light")}.ico", new Size(s, s)))
                            g.DrawIcon(icon, new Rectangle(x, y, s, s));
                        x += s + 8;
                    }
                }
                using (var app = TrayIcons.App(new Size(48, 48))) g.DrawIcon(app, new Rectangle(460, 26, 48, 48));
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }
}
