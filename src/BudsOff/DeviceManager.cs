using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;

namespace BudsOff
{
    public sealed class BtDevice
    {
        public ulong Address { get; set; }
        public string Name { get; set; }
        public uint ClassOfDevice { get; set; }
        public bool Connected { get; set; }
        public List<Guid> EnabledServices { get; set; } = new List<Guid>();

        public string AddressText => BluetoothServices.FormatAddress(Address);
        public bool AudioEnabled => BluetoothServices.HasAudioEnabled(EnabledServices);
        public bool IsAudioDevice => BluetoothServices.IsHeadphone(ClassOfDevice, EnabledServices);
        public string DisplayName => string.IsNullOrWhiteSpace(Name) ? AddressText : Name;
    }

    public sealed class ToggleResult
    {
        public bool Success { get; set; }
        public bool AccessDenied { get; set; }
        public bool NothingToDo { get; set; }

        /// <summary>Services the device doesn't offer at all (ERROR_SERVICE_DOES_NOT_EXIST); skipped, not failures.</summary>
        public List<string> Unsupported { get; } = new List<string>();
        public List<string> Changed { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();

        public string Summary(bool enable)
        {
            if (NothingToDo) return enable ? Strings.AlreadyOn : Strings.AlreadyOff;
            if (Changed.Count == 0 && Errors.Count == 0 && Unsupported.Count > 0) return Strings.NoHeadphoneServices;
            var parts = new List<string>();
            if (Changed.Count > 0)
            {
                string list = string.Join(Strings.ListSeparator, Changed);
                parts.Add(enable ? Strings.TurnedOnList(list) : Strings.TurnedOffList(list));
            }
            if (Errors.Count > 0) parts.Add(Strings.FailedList(string.Join(Strings.ErrorSeparator, Errors)));
            return string.Join("\n", parts);
        }
    }

    /// <summary>Reads paired devices and switches their audio services with BluetoothSetServiceState.</summary>
    public static class DeviceManager
    {
        public static List<BtDevice> GetPairedDevices()
        {
            var result = new List<BtDevice>();
            var search = new Native.BLUETOOTH_DEVICE_SEARCH_PARAMS
            {
                fReturnAuthenticated = true,
                fReturnRemembered = true,
                fReturnConnected = true,
                fReturnUnknown = false,
                fIssueInquiry = false,
                cTimeoutMultiplier = 0,
                hRadio = IntPtr.Zero,
            };
            search.dwSize = (uint)Marshal.SizeOf(typeof(Native.BLUETOOTH_DEVICE_SEARCH_PARAMS));

            var info = Native.BLUETOOTH_DEVICE_INFO.Create();
            IntPtr hFind = Native.BluetoothFindFirstDevice(ref search, ref info);
            if (hFind == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                if (err == Native.ERROR_NO_MORE_ITEMS || err == Native.ERROR_SUCCESS) return result;
                throw new Win32Exception(err, Strings.EnumFailed);
            }

            try
            {
                var seen = new HashSet<ulong>();
                do
                {
                    if (seen.Add(info.Address))
                        result.Add(ToDevice(info));
                    info = Native.BLUETOOTH_DEVICE_INFO.Create();
                } while (Native.BluetoothFindNextDevice(hFind, ref info));
            }
            finally
            {
                Native.BluetoothFindDeviceClose(hFind);
            }

            return result.OrderBy(d => d.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static BtDevice Refresh(ulong address)
        {
            var info = Native.BLUETOOTH_DEVICE_INFO.Create(address);
            int rc = Native.BluetoothGetDeviceInfo(IntPtr.Zero, ref info);
            if (rc != Native.ERROR_SUCCESS) throw new Win32Exception(rc, Strings.DeviceGone);
            return ToDevice(info);
        }

        /// <summary>Cheap check used by the guard: is there a live link to this device right now?</summary>
        public static bool IsConnected(ulong address)
        {
            var info = Native.BLUETOOTH_DEVICE_INFO.Create(address);
            return Native.BluetoothGetDeviceInfo(IntPtr.Zero, ref info) == Native.ERROR_SUCCESS && info.fConnected;
        }

        /// <summary>
        /// Drops the Bluetooth link to a device (IOCTL_BTH_DISCONNECT_DEVICE on each local radio).
        /// Returns 0 on success, otherwise the last Win32 error.
        /// </summary>
        public static int Disconnect(ulong address)
        {
            var p = new Native.BLUETOOTH_FIND_RADIO_PARAMS { dwSize = (uint)Marshal.SizeOf(typeof(Native.BLUETOOTH_FIND_RADIO_PARAMS)) };
            IntPtr hFind = Native.BluetoothFindFirstRadio(ref p, out IntPtr hRadio);
            if (hFind == IntPtr.Zero) return Marshal.GetLastWin32Error();
            int lastError = Native.ERROR_NOT_FOUND;
            try
            {
                do
                {
                    try
                    {
                        ulong addr = address;
                        if (Native.DeviceIoControl(hRadio, Native.IOCTL_BTH_DISCONNECT_DEVICE, ref addr, sizeof(ulong),
                                IntPtr.Zero, 0, out _, IntPtr.Zero))
                            return Native.ERROR_SUCCESS;
                        lastError = Marshal.GetLastWin32Error();
                    }
                    finally
                    {
                        Native.CloseHandle(hRadio);
                    }
                } while (Native.BluetoothFindNextRadio(hFind, out hRadio));
            }
            finally
            {
                Native.BluetoothFindRadioClose(hFind);
            }
            return lastError;
        }

        private static BtDevice ToDevice(Native.BLUETOOTH_DEVICE_INFO info) => new BtDevice
        {
            Address = info.Address,
            Name = info.szName,
            ClassOfDevice = info.ulClassofDevice,
            Connected = info.fConnected,
            EnabledServices = GetEnabledServices(info),
        };

        private static List<Guid> GetEnabledServices(Native.BLUETOOTH_DEVICE_INFO info)
        {
            uint count = 64;
            var buffer = new Guid[count];
            int rc = Native.BluetoothEnumerateInstalledServices(IntPtr.Zero, ref info, ref count, buffer);
            if (rc != Native.ERROR_SUCCESS && rc != Native.ERROR_MORE_DATA) return new List<Guid>();
            return buffer.Take((int)Math.Min(count, (uint)buffer.Length)).ToList();
        }

        /// <summary>Turns audio back on for every headphone this tool turned off. Returns (name, result) per device.</summary>
        public static List<(string name, ToggleResult result)> RestoreAll(ServiceStore store)
        {
            var paired = GetPairedDevices();
            var targets = BluetoothServices.DevicesToRestore(paired.Select(d => (d.Address, d.AudioEnabled)), store.Addresses);
            var results = new List<(string, ToggleResult)>();
            foreach (var address in targets)
            {
                var name = paired.First(d => d.Address == address).DisplayName;
                try { results.Add((name, SetAudio(address, true, store))); }
                catch (Exception ex)
                {
                    var r = new ToggleResult();
                    r.Errors.Add(ex.Message);
                    results.Add((name, r));
                }
            }
            return results;
        }

        /// <summary>Turns the device's audio services off (keeps pairing) or back on.</summary>
        public static ToggleResult SetAudio(ulong address, bool enable, ServiceStore store)
        {
            var result = new ToggleResult();
            var device = Refresh(address);
            var info = Native.BLUETOOTH_DEVICE_INFO.Create(address);
            int rcInfo = Native.BluetoothGetDeviceInfo(IntPtr.Zero, ref info);
            if (rcInfo != Native.ERROR_SUCCESS) throw new Win32Exception(rcInfo);

            List<Guid> targets;
            if (enable)
            {
                var enabled = new HashSet<Guid>(device.EnabledServices);
                targets = BluetoothServices.ServicesToEnable(store.Get(address)).Where(g => !enabled.Contains(g)).ToList();
            }
            else
            {
                targets = BluetoothServices.EnabledAudioServices(device.EnabledServices);
                // Remember exactly what was on, so turning it back on restores the same set.
                if (targets.Count > 0) store.Set(address, targets);
            }

            if (targets.Count == 0)
            {
                result.NothingToDo = true;
                result.Success = true;
                return result;
            }

            uint flag = enable ? Native.BLUETOOTH_SERVICE_ENABLE : Native.BLUETOOTH_SERVICE_DISABLE;
            var codes = BluetoothServices.SwitchAll(targets, g =>
            {
                var copy = info; // each call runs on its own thread, so it gets its own struct
                return Native.BluetoothSetServiceState(IntPtr.Zero, ref copy, ref g, flag);
            });
            for (int i = 0; i < targets.Count; i++)
            {
                var guid = targets[i];
                int rc = codes[i];
                if (rc == Native.ERROR_SUCCESS)
                {
                    result.Changed.Add(BluetoothServices.Name(guid));
                }
                else if (rc == Native.ERROR_SERVICE_DOES_NOT_EXIST)
                {
                    // e.g. a phone has no A2DP sink or HFP: nothing to turn on, not an error.
                    result.Unsupported.Add(BluetoothServices.Name(guid));
                }
                else
                {
                    if (rc == Native.ERROR_ACCESS_DENIED) result.AccessDenied = true;
                    result.Errors.Add(Strings.ServiceError(BluetoothServices.Name(guid), new Win32Exception(rc).Message, rc));
                }
            }

            // Success means the device ended up in the state the user asked for.
            var after = Refresh(address);
            result.Success = enable ? after.AudioEnabled : !after.AudioEnabled;
            return result;
        }
    }
}
