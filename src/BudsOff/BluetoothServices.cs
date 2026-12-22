using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace BudsOff
{
    /// <summary>Pure helpers: service GUIDs, names and address formatting. No Win32 calls, so it is unit-tested.</summary>
    public static class BluetoothServices
    {
        /// <summary>Builds a Bluetooth SIG 16-bit UUID on the base UUID 0000xxxx-0000-1000-8000-00805F9B34FB.</summary>
        public static Guid FromShort(ushort uuid16) =>
            new Guid(uuid16, 0x0000, 0x1000, 0x80, 0x00, 0x00, 0x80, 0x5F, 0x9B, 0x34, 0xFB);

        public static readonly Guid Headset = FromShort(0x1108);
        public static readonly Guid AudioSink = FromShort(0x110B);
        public static readonly Guid AvRemoteControlTarget = FromShort(0x110C);
        public static readonly Guid AvRemoteControl = FromShort(0x110E);
        public static readonly Guid Handsfree = FromShort(0x111E);

        /// <summary>Services that carry headphone audio or its controls. Order matters: audio first.</summary>
        public static readonly IReadOnlyList<Guid> AudioServices = new[]
        {
            AudioSink, Handsfree, Headset, AvRemoteControl, AvRemoteControlTarget,
        };

        /// <summary>Services whose presence means "audio is on" for the device.</summary>
        public static readonly IReadOnlyList<Guid> CoreAudioServices = new[] { AudioSink, Handsfree, Headset };

        public static bool IsAudioService(Guid g) => AudioServices.Contains(g);

        public static bool HasAudioEnabled(IEnumerable<Guid> enabledServices) =>
            enabledServices.Any(g => CoreAudioServices.Contains(g));

        /// <summary>Audio services currently enabled, in canonical order.</summary>
        public static List<Guid> EnabledAudioServices(IEnumerable<Guid> enabledServices)
        {
            var set = new HashSet<Guid>(enabledServices);
            return AudioServices.Where(set.Contains).ToList();
        }

        /// <summary>
        /// Which services to enable when turning audio back on: the list saved when it was turned off,
        /// or every audio service if nothing was saved (e.g. the user turned them off in Control Panel).
        /// </summary>
        public static List<Guid> ServicesToEnable(IEnumerable<Guid> saved)
        {
            var list = saved?.Where(IsAudioService).Distinct().ToList() ?? new List<Guid>();
            return list.Count > 0 ? AudioServices.Where(list.Contains).ToList() : AudioServices.ToList();
        }

        /// <summary>
        /// Runs <paramref name="setState"/> for every service at the same time and returns the Win32 codes in the same order.
        /// Windows takes about 3 seconds per service, whether they run together or one after another.
        /// A call that fails for an unexpected reason is retried once on its own, in case the driver can't do them together.
        /// </summary>
        public static int[] SwitchAll(IReadOnlyList<Guid> services, Func<Guid, int> setState)
        {
            var tasks = services
                .Select(g => Task.Factory.StartNew(() => setState(g), TaskCreationOptions.LongRunning))
                .ToArray();
            var codes = Task.WhenAll(tasks).GetAwaiter().GetResult();
            for (int i = 0; i < codes.Length; i++)
            {
                if (codes[i] != Native.ERROR_SUCCESS && codes[i] != Native.ERROR_SERVICE_DOES_NOT_EXIST &&
                    codes[i] != Native.ERROR_ACCESS_DENIED)
                    codes[i] = setState(services[i]);
            }
            return codes;
        }

        public static string Name(Guid g)
        {
            if (g == AudioSink) return Strings.SvcA2dp;
            if (g == Handsfree) return Strings.SvcHfp;
            if (g == Headset) return Strings.SvcHsp;
            if (g == AvRemoteControl) return Strings.SvcAvrcp;
            if (g == AvRemoteControlTarget) return Strings.SvcAvrcpTarget;
            return g.ToString();
        }

        /// <summary>Formats a 48-bit address as AA:BB:CC:DD:EE:FF.</summary>
        public static string FormatAddress(ulong address)
        {
            var parts = new string[6];
            for (int i = 0; i < 6; i++)
                parts[i] = ((address >> (8 * (5 - i))) & 0xFF).ToString("X2", CultureInfo.InvariantCulture);
            return string.Join(":", parts);
        }

        /// <summary>Parses AA:BB:CC:DD:EE:FF, AA-BB-..., or 12 hex digits. Returns false on bad input.</summary>
        public static bool TryParseAddress(string text, out ulong address)
        {
            address = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var hex = new string(text.Where(c => c != ':' && c != '-' && !char.IsWhiteSpace(c)).ToArray());
            if (hex.Length != 12) return false;
            return ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address);
        }

        /// <summary>
        /// "Restore all": headphones this tool turned off (they are in the store) whose audio is still off.
        /// Devices the user turned off elsewhere are left alone. Unpaired ones are skipped.
        /// </summary>
        public static List<ulong> DevicesToRestore(IEnumerable<(ulong address, bool audioOn)> paired, IEnumerable<ulong> stored)
        {
            var mine = new HashSet<ulong>(stored);
            return paired.Where(d => mine.Contains(d.address) && !d.audioOn).Select(d => d.address).OrderBy(a => a).ToList();
        }

        /// <summary>
        /// Headphone-like: Audio/Video device class, or an audio service (A2DP sink, HFP, HSP) is on.
        /// AVRCP alone doesn't count: phones and computers offer it too.
        /// </summary>
        public static bool IsHeadphone(uint classOfDevice, IEnumerable<Guid> enabledServices) =>
            IsAudioDeviceClass(classOfDevice) || HasAudioEnabled(enabledServices);

        /// <summary>True if the Class of Device says "Audio/Video" (major class 0x04).</summary>
        public static bool IsAudioDeviceClass(uint classOfDevice) => ((classOfDevice >> 8) & 0x1F) == 0x04;
    }
}
