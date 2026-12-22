using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BudsOff
{
    /// <summary>
    /// Remembers, per device address, which audio services were on before we turned them off.
    /// Stored as plain text in %APPDATA%\BudsOff\services.txt: "AA:BB:CC:DD:EE:FF=guid,guid".
    /// </summary>
    public sealed class ServiceStore
    {
        private readonly string _path;
        private readonly Dictionary<ulong, List<Guid>> _map = new Dictionary<ulong, List<Guid>>();

        public ServiceStore(string path = null)
        {
            _path = path ?? DefaultPath("BudsOff");
            if (path == null) CopyIfMissing(DefaultPath("BtAudioToggle"), _path); // the app's name before v0.3.0
            Load();
        }

        private static string DefaultPath(string appName) => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), appName, "services.txt");

        /// <summary>Takes over the record saved under the old app name, unless this app already has its own.</summary>
        internal static void CopyIfMissing(string oldPath, string newPath)
        {
            if (File.Exists(newPath) || !File.Exists(oldPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(newPath));
            File.Copy(oldPath, newPath);
        }

        public string FilePath => _path;

        private DateTime _loadedStamp;

        /// <summary>
        /// Re-reads the file if another process changed it (e.g. the elevated "--off" run or the command line),
        /// so the tray's copy never goes stale. Returns true if it reloaded.
        /// </summary>
        public bool ReloadIfChanged()
        {
            lock (_map)
            {
                if (Stamp() == _loadedStamp) return false;
                _map.Clear();
                Load();
                return true;
            }
        }

        private DateTime Stamp() => File.Exists(_path) ? File.GetLastWriteTimeUtc(_path) : DateTime.MinValue;

        /// <summary>Devices this tool has turned off at least once.</summary>
        public IReadOnlyList<ulong> Addresses { get { lock (_map) return _map.Keys.ToList(); } }

        public IReadOnlyList<Guid> Get(ulong address)
        {
            lock (_map) return _map.TryGetValue(address, out var list) ? list.ToList() : new List<Guid>();
        }

        public void Set(ulong address, IEnumerable<Guid> services)
        {
            lock (_map)
            {
                _map[address] = services.Distinct().ToList();
                Save();
            }
        }

        private void Load()
        {
            _loadedStamp = Stamp();
            if (!File.Exists(_path)) return;
            foreach (var raw in File.ReadAllLines(_path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!BluetoothServices.TryParseAddress(line.Substring(0, eq), out var addr)) continue;
                var guids = new List<Guid>();
                foreach (var part in line.Substring(eq + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    if (Guid.TryParse(part.Trim(), out var g)) guids.Add(g);
                _map[addr] = guids;
            }
        }

        private void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            var lines = new List<string> { "# BudsOff: audio services that were on before they were turned off" };
            lines.AddRange(_map.OrderBy(kv => kv.Key).Select(kv =>
                BluetoothServices.FormatAddress(kv.Key) + "=" + string.Join(",", kv.Value)));
            File.WriteAllLines(_path, lines);
            _loadedStamp = Stamp();
        }
    }
}
