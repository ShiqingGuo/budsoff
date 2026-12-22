using System.Windows.Forms;
using Microsoft.Win32;

namespace BudsOff
{
    /// <summary>All per-user settings, kept under HKCU\Software\BudsOff (autostart in the Run key).</summary>
    internal static class AppSettings
    {
        private const string AppKey = @"Software\BudsOff";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "BudsOff";

        /// <summary>The app's name before v0.3.0; its settings are taken over once.</summary>
        private const string OldName = "BtAudioToggle";

        /// <summary>
        /// Copies the settings saved under the old name, and moves the autostart entry so that the old exe
        /// does not start next to this one. Does nothing once this app has its own settings.
        /// </summary>
        public static void MigrateFromOldName()
        {
            using (var old = Registry.CurrentUser.OpenSubKey(@"Software\" + OldName))
            using (var current = Registry.CurrentUser.OpenSubKey(AppKey))
            {
                if (old == null || current != null) return;
                using (var key = Registry.CurrentUser.CreateSubKey(AppKey))
                    foreach (var name in old.GetValueNames())
                        key.SetValue(name, old.GetValue(name), old.GetValueKind(name));
            }
            using (var run = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (run?.GetValue(OldName) == null) return;
                run.SetValue(RunValueName, AutostartCommand);
                run.DeleteValue(OldName, false);
            }
        }

        /// <summary>The headphone toggled last; double-clicking the tray icon switches it.</summary>
        public static ulong? LastDevice
        {
            get => BluetoothServices.TryParseAddress(GetString("LastDevice"), out var a) ? a : (ulong?)null;
            set
            {
                if (value == null) Delete("LastDevice");
                else SetString("LastDevice", BluetoothServices.FormatAddress(value.Value));
            }
        }

        /// <summary>Drop the link when a headphone with audio off connects anyway. Default on.</summary>
        public static bool AutoDisconnect
        {
            get => GetInt("AutoDisconnect", 1) != 0;
            set => SetInt("AutoDisconnect", value ? 1 : 0);
        }

        /// <summary>"auto", "en" or "zh".</summary>
        public static string Language
        {
            get => GetString("Language") ?? "auto";
            set => SetString("Language", value);
        }

        public static bool FirstRunDone
        {
            get => GetInt("FirstRunDone", 0) != 0;
            set => SetInt("FirstRunDone", value ? 1 : 0);
        }

        public static bool Autostart
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key?.GetValue(RunValueName) != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(RunValueName, AutostartCommand);
                    else key.DeleteValue(RunValueName, false);
                }
            }
        }

        /// <summary>Started from the Run key: stay in the tray without opening the window.</summary>
        public const string StartupArg = "--startup";

        private static string AutostartCommand => $"\"{Application.ExecutablePath}\" {StartupArg}";

        /// <summary>Rewrites an older Run entry (without --startup, or pointing to a moved exe).</summary>
        public static void RefreshAutostart()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key?.GetValue(RunValueName) is string v && v != AutostartCommand)
                    key.SetValue(RunValueName, AutostartCommand);
            }
        }

        /// <summary>Applies the saved language choice to <see cref="Strings.Current"/>.</summary>
        public static void ApplyLanguage() =>
            Strings.Current = Strings.Resolve(Language, System.Globalization.CultureInfo.CurrentUICulture);

        private static string GetString(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(AppKey))
                return key?.GetValue(name) as string;
        }

        private static void SetString(string name, string value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(AppKey))
                key.SetValue(name, value);
        }

        private static int GetInt(string name, int fallback)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(AppKey))
                return key?.GetValue(name) is int v ? v : fallback;
        }

        private static void SetInt(string name, int value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(AppKey))
                key.SetValue(name, value, RegistryValueKind.DWord);
        }

        private static void Delete(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(AppKey, true))
                key?.DeleteValue(name, false);
        }
    }
}
