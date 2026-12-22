using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BudsOff
{
    public enum NoticeKind { Info, Warning, Error }

    /// <summary>
    /// The one place that switches headphones and watches them. The tray icon, the menu and (later) the main window
    /// only subscribe to its events, so they always agree. Create and use it on the UI thread: events fire there too.
    /// </summary>
    internal sealed class DeviceController : IDisposable
    {
        private readonly ServiceStore _store = new ServiceStore();
        private readonly Timer _timer = new Timer { Interval = 2000 };
        private readonly Dictionary<ulong, DateTime> _lastCut = new Dictionary<ulong, DateTime>();
        private bool _tickRunning;
        private bool _guardErrorShown;
        private bool _guardNoticeShown;
        private bool? _lastAudioOn; // audio state of LastDevice seen on the last tick

        /// <summary>Something the user should see: (title, text, kind).</summary>
        public event Action<string, string, NoticeKind> Notice;

        /// <summary>Device state may have changed (toggle finished, busy changed, or changed outside the app).</summary>
        public event Action StateChanged;

        /// <summary>Asked when Windows refuses a change; return true to retry as administrator.</summary>
        public Func<bool> ConfirmElevate { get; set; } = () => false;

        public bool Busy { get; private set; }

        /// <summary>Address being switched right now, if any.</summary>
        public ulong? BusyAddress { get; private set; }

        /// <summary>While busy: name of the headphone being switched and whether it is being turned on.</summary>
        public string BusyName { get; private set; }
        public bool BusyEnable { get; private set; }

        public DeviceController()
        {
            _timer.Tick += (s, e) => _ = TickAsync();
            _timer.Start();
        }

        public Task<List<BtDevice>> GetDevicesAsync() => Task.Run(() => DeviceManager.GetPairedDevices());

        /// <summary>State of the headphone that double-click toggles, or null if none was chosen or it is gone.</summary>
        public BtDevice TryGetLastDevice()
        {
            var last = AppSettings.LastDevice;
            if (last == null) return null;
            try { return DeviceManager.Refresh(last.Value); }
            catch { return null; }
        }

        /// <summary>Double-click on the tray icon: flip the headphone used last.</summary>
        public async Task ToggleLastAsync()
        {
            if (Busy) return;
            var last = AppSettings.LastDevice;
            if (last == null)
            {
                Raise(Strings.NoDeviceYetTitle, Strings.NoDeviceYetText, NoticeKind.Info);
                return;
            }
            BtDevice d;
            try { d = await Task.Run(() => DeviceManager.Refresh(last.Value)); }
            catch (Exception ex)
            {
                Raise(Strings.SwitchFailed, ex.Message, NoticeKind.Error);
                return;
            }
            await SetAudioAsync(d.Address, d.DisplayName, !d.AudioEnabled);
        }

        /// <summary>Turns one headphone's audio on or off, retrying elevated if Windows refuses and the user agrees.</summary>
        public async Task SetAudioAsync(ulong address, string name, bool enable)
        {
            if (Busy) return;
            Busy = true;
            BusyAddress = address;
            BusyName = name;
            BusyEnable = enable;
            AppSettings.LastDevice = address;
            StateChanged?.Invoke();
            try
            {
                var result = await Task.Run(() => DeviceManager.SetAudio(address, enable, _store));
                if (!result.Success && result.AccessDenied && ConfirmElevate())
                {
                    int code = await Task.Run(() => RunElevated(address, enable));
                    // The elevated process saved its own copy of the service list; pick it up.
                    _store.ReloadIfChanged();
                    var after = await Task.Run(() => DeviceManager.Refresh(address));
                    bool ok = enable ? after.AudioEnabled : !after.AudioEnabled;
                    Raise(name, ok ? (enable ? Strings.AudioOnAdmin : Strings.AudioOffAdmin) : Strings.AdminFailed(code),
                        ok ? NoticeKind.Info : NoticeKind.Error);
                }
                else if (result.Success)
                {
                    Raise(name, result.NothingToDo ? result.Summary(enable) : (enable ? Strings.AudioOnDone : Strings.AudioOffDone),
                        NoticeKind.Info);
                }
                else
                {
                    Raise(Strings.SwitchIncomplete(name), result.Summary(enable), NoticeKind.Warning);
                }
            }
            catch (Exception ex)
            {
                Raise(Strings.SwitchFailedFor(name), ex.Message, NoticeKind.Error);
            }
            finally
            {
                Busy = false;
                BusyAddress = null;
                StateChanged?.Invoke();
            }
        }

        /// <summary>Turns audio back on for every headphone this tool turned off (settings page, menu).</summary>
        public async Task RestoreAllAsync()
        {
            if (Busy) return;
            Busy = true;
            BusyName = Strings.RestoreAll;
            BusyEnable = true;
            StateChanged?.Invoke();
            try
            {
                var results = await Task.Run(() => DeviceManager.RestoreAll(_store));
                int attempted = results.Count;
                if (results.Any(r => !r.result.Success && r.result.AccessDenied) && ConfirmElevate())
                {
                    await Task.Run(() => RunElevated("--restore-all"));
                    _store.ReloadIfChanged();
                    results = await Task.Run(() => DeviceManager.RestoreAll(_store)); // what is still off
                    if (results.Count == 0) { Raise(Strings.RestoreAll, Strings.RestoreDone(attempted), NoticeKind.Info); return; }
                }
                var failed = results.Where(r => !r.result.Success).Select(r => r.name).ToList();
                if (results.Count == 0) Raise(Strings.RestoreAll, Strings.RestoreNothing, NoticeKind.Info);
                else if (failed.Count == 0) Raise(Strings.RestoreAll, Strings.RestoreDone(results.Count), NoticeKind.Info);
                else Raise(Strings.RestoreAll, Strings.RestorePartial(string.Join(Strings.ListSeparator, failed)), NoticeKind.Warning);
            }
            catch (Exception ex)
            {
                Raise(Strings.RestoreAll, ex.Message, NoticeKind.Error);
            }
            finally
            {
                Busy = false;
                BusyName = null;
                StateChanged?.Invoke();
            }
        }

        private static int RunElevated(ulong address, bool enable) =>
            RunElevated($"{(enable ? "--on" : "--off")} {BluetoothServices.FormatAddress(address)}");

        private static int RunElevated(string arguments)
        {
            var psi = new ProcessStartInfo(Application.ExecutablePath, arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            try
            {
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit();
                    return p.ExitCode;
                }
            }
            catch (Win32Exception) // user cancelled the UAC prompt
            {
                return -1;
            }
        }

        // ---------- every 2 s: auto-disconnect guard + notice outside changes ----------

        private async Task TickAsync()
        {
            if (_tickRunning || Busy) return;
            _tickRunning = true;
            try
            {
                bool guard = AppSettings.AutoDisconnect;
                var last = AppSettings.LastDevice;
                var (events, lastOn) = await Task.Run(() =>
                {
                    // Picks up changes made by the command line or an elevated run.
                    _store.ReloadIfChanged();
                    var list = new List<(string name, int rc)>();
                    if (guard)
                    {
                        foreach (var addr in _store.Addresses)
                        {
                            if (!DeviceManager.IsConnected(addr)) continue;
                            if (_lastCut.TryGetValue(addr, out var t) && DateTime.UtcNow - t < TimeSpan.FromSeconds(5)) continue;
                            var d = DeviceManager.Refresh(addr);
                            if (d.AudioEnabled) continue;
                            _lastCut[addr] = DateTime.UtcNow;
                            list.Add((d.DisplayName, DeviceManager.Disconnect(addr)));
                        }
                    }
                    bool? on = null;
                    if (last != null)
                    {
                        try { on = DeviceManager.Refresh(last.Value).AudioEnabled; }
                        catch { /* unpaired or Bluetooth off */ }
                    }
                    return (list, on);
                });

                foreach (var (name, rc) in events)
                {
                    if (rc == Native.ERROR_SUCCESS)
                    {
                        if (!_guardNoticeShown)
                        {
                            _guardNoticeShown = true;
                            Raise(name, Strings.GuardDisconnected, NoticeKind.Info);
                        }
                    }
                    else if (rc != Native.ERROR_DEVICE_NOT_CONNECTED && !_guardErrorShown)
                    {
                        _guardErrorShown = true;
                        Raise(Strings.GuardFailTitle(name), Strings.GuardFailText(new Win32Exception(rc).Message, rc), NoticeKind.Warning);
                    }
                }

                // Audio switched in Control Panel or by the command line: let the icon catch up.
                if (lastOn != _lastAudioOn)
                {
                    _lastAudioOn = lastOn;
                    StateChanged?.Invoke();
                }
            }
            catch
            {
                // Bluetooth off or device removed: try again next tick.
            }
            finally
            {
                _tickRunning = false;
            }
        }

        private void Raise(string title, string text, NoticeKind kind) => Notice?.Invoke(title, text, kind);

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }
    }
}
