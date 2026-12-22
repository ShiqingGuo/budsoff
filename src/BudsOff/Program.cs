using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BudsOff
{
    internal static class Program
    {
        /// <summary>
        /// No arguments: tray app (single instance) with the main window open.
        /// --startup              tray only (used by "Start with Windows")
        /// --list                 list paired devices and their audio state
        /// --off ADDRESS|NAME     turn audio services off (keeps pairing)
        /// --on  ADDRESS|NAME     turn audio services back on
        /// --restore-all          turn audio back on for every headphone this tool turned off (for uninstall)
        /// --disconnect ADDRESS   drop the current Bluetooth link once (diagnostics)
        /// --render-ui DIR        draw the UI with sample devices into PNG files
        /// Exit code 0 = device is now in the requested state.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 0 || args[0] != "--render-ui")
                try { AppSettings.MigrateFromOldName(); } catch { /* registry unwritable: start with defaults */ }
            try { AppSettings.ApplyLanguage(); } catch { /* registry unreadable: keep English */ }
            bool startup = args.Length > 0 && string.Equals(args[0], AppSettings.StartupArg, StringComparison.OrdinalIgnoreCase);
            if (args.Length > 0 && !startup) return RunCommand(args);

            using (var mutex = new Mutex(true, @"Local\BudsOff.Tray", out bool first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\BudsOff.Show"))
            {
                if (!first)
                {
                    // Already running: opening the exe again brings up its window.
                    if (!startup) show.Set();
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { AppSettings.RefreshAutostart(); } catch { /* not fatal */ }
                Application.Run(new TrayApp(openWindow: !startup, showSignal: show));
            }
            return 0;
        }

        private static int RunCommand(string[] args)
        {
            AttachConsole(-1);
            try
            {
                string cmd = args[0].ToLowerInvariant();
                if (cmd == "--restore-all")
                {
                    var results = DeviceManager.RestoreAll(new ServiceStore());
                    if (results.Count == 0) Console.WriteLine(Strings.RestoreNothing);
                    foreach (var (name, r) in results) Console.WriteLine($"{name}: {r.Summary(true)}");
                    if (results.All(x => x.result.Success)) return 0;
                    return results.Any(x => x.result.AccessDenied) ? 5 : 1;
                }
                if (cmd == "--render-ui") return UI.Screenshots.Run(args.Length >= 2 ? args[1] : "screenshots");
                if (cmd == "--list")
                {
                    foreach (var d in DeviceManager.GetPairedDevices())
                    {
                        var audio = BluetoothServices.EnabledAudioServices(d.EnabledServices).Select(BluetoothServices.Name);
                        Console.WriteLine($"{d.AddressText}  {d.DisplayName}  audio={(d.AudioEnabled ? "on" : "off")}  " +
                                          $"connected={d.Connected}  services=[{string.Join(", ", audio)}]");
                    }
                    return 0;
                }
                if (cmd == "--disconnect" && args.Length >= 2 && BluetoothServices.TryParseAddress(args[1], out var cut))
                {
                    int rc = DeviceManager.Disconnect(cut);
                    Console.WriteLine(rc == 0 ? Strings.CliDisconnected
                                              : Strings.CliDisconnectFailed(new System.ComponentModel.Win32Exception(rc).Message, rc));
                    return rc == 0 ? 0 : 1;
                }
                if ((cmd == "--on" || cmd == "--off") && args.Length >= 2)
                {
                    bool enable = cmd == "--on";
                    string target = string.Join(" ", args.Skip(1));
                    ulong address;
                    if (!BluetoothServices.TryParseAddress(target, out address))
                    {
                        var match = DeviceManager.GetPairedDevices()
                            .Where(d => string.Equals(d.Name, target, StringComparison.CurrentCultureIgnoreCase)).ToList();
                        if (match.Count != 1)
                        {
                            Console.Error.WriteLine(match.Count == 0 ? Strings.CliNotFound(target) : Strings.CliAmbiguous(target));
                            return 2;
                        }
                        address = match[0].Address;
                    }
                    var result = DeviceManager.SetAudio(address, enable, new ServiceStore());
                    Console.WriteLine(result.Summary(enable));
                    return result.Success ? 0 : (result.AccessDenied ? 5 : 1);
                }
                Console.Error.WriteLine(Strings.CliUsage);
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int processId);
    }
}
