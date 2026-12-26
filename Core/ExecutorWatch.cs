// Watches for known executor process names opening while Roblox is running.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace BRStrap.Core
{
    internal sealed class ExecutorWatch
    {
        // Distinctive process names. Generic names (Electron, Wave, Delta,
        // Swift) are left out on purpose: they belong to unrelated apps too.
        private static readonly string[] KnownNames = new string[]
        {
            "Xeno", "Krnl", "Fluxus", "Synapse", "SynapseX", "ScriptWare",
            "SirHurt", "JJSploit", "OxygenU", "Kavo", "VegaX", "Evon",
            "Celery", "Hydrogen", "Nihon", "AWP", "Solara", "Valyse",
            "Opiumware", "Bunni", "MacSploit", "ArceusX", "Arceus", "Trigonevo"
        };

        private sealed class Entry
        {
            public string Name;
            public string Path;
            public bool Known;
        }

        private readonly Action<string, string> _log;
        private readonly Dictionary<int, Entry> _running = new Dictionary<int, Entry>();
        private readonly HashSet<int> _reported = new HashSet<int>();
        private HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private bool _enabled;
        private bool _configured;
        private bool _hasConfigured;
        private bool _announced;
        private bool _robloxSeen;
        private string _lastError = string.Empty;

        public ExecutorWatch(Action<string, string> log)
        {
            _log = log;
            _names = BuildNameSet(string.Empty);
        }

        public void Configure(bool enabled, string extras)
        {
            HashSet<string> names = BuildNameSet(extras);
            bool wasEnabled = _enabled;
            bool changed = !SameNames(_names, names);
            _enabled = enabled;
            _names = names;

            if (!enabled)
            {
                _running.Clear();
                _reported.Clear();
                _configured = false;
                _hasConfigured = true;
                _announced = false;
                return;
            }

            if (!wasEnabled || changed || !_hasConfigured)
            {
                _running.Clear();
                _reported.Clear();
                _configured = false;
            }
            _hasConfigured = true;

            if (!_announced)
            {
                _announced = true;
                Log("INFO", string.Format(Locale.L(
                    "monitor: ativo ({0} nomes conhecidos + padrões external/executor/injector/exploit/cheat/aimbot/esp); avisos entram como WARN enquanto o Roblox estiver aberto",
                    "monitor: active ({0} known names + external/executor/injector/exploit/cheat/aimbot/esp patterns); alerts are logged as WARN while Roblox is open",
                    "monitor: activo ({0} nombres conocidos + patrones external/executor/injector/exploit/cheat/aimbot/esp); los avisos entran como WARN mientras Roblox esté abierto"),
                    _names.Count));
            }
        }

        public void Tick()
        {
            if (!_enabled) return;

            bool robloxRunning;
            Dictionary<int, Entry> current = Snapshot(out robloxRunning);
            if (current == null)
            {
                // A failed read must not turn into a false start/stop pair on
                // the next success; take a fresh baseline instead.
                _configured = false;
                _reported.Clear();
                return;
            }

            if (!_configured)
            {
                _running.Clear();
                Copy(current);
                _configured = true;
                _robloxSeen = robloxRunning;
                if (robloxRunning)
                {
                    LogRobloxState(true, current.Count);
                    ReportExisting(current);
                }
                return;
            }

            if (robloxRunning && !_robloxSeen)
            {
                // Roblox just opened: anything already running becomes a
                // warning, even if it was open before the client.
                LogRobloxState(true, current.Count);
                ReportExisting(current);
                _running.Clear();
                Copy(current);
            }
            else if (!robloxRunning && _robloxSeen)
            {
                LogRobloxState(false, 0);
            }

            foreach (KeyValuePair<int, Entry> pair in current)
            {
                if (_running.ContainsKey(pair.Key)) continue;
                if (robloxRunning)
                {
                    LogStart(pair.Key, pair.Value);
                    _reported.Add(pair.Key);
                }
                else
                {
                    _reported.Remove(pair.Key);
                }
            }

            foreach (KeyValuePair<int, Entry> pair in _running)
            {
                if (current.ContainsKey(pair.Key)) continue;
                _reported.Remove(pair.Key);
            }

            if (_robloxSeen && !robloxRunning) _reported.Clear();
            _robloxSeen = robloxRunning;

            _running.Clear();
            Copy(current);
        }

        public static string NormalizeName(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;

            string name = value.Trim().Trim('"');
            int slash = name.LastIndexOfAny(new char[] { '\\', '/' });
            if (slash >= 0) name = name.Substring(slash + 1);
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            return name.Trim();
        }

        // Splits "Xeno, C:\Tools\krnl.exe; solara" into normalized names.
        public static string[] SplitNames(string value)
        {
            if (string.IsNullOrEmpty(value)) return new string[0];

            string[] pieces = value.Split(new char[] { ',', ';', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            List<string> names = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < pieces.Length; i++)
            {
                string name = NormalizeName(pieces[i]);
                if (name.Length == 0) continue;
                if (seen.Add(name)) names.Add(name);
            }
            return names.ToArray();
        }

        public static HashSet<string> BuildNameSet(string extras)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < KnownNames.Length; i++) names.Add(KnownNames[i]);

            string[] custom = SplitNames(extras);
            for (int i = 0; i < custom.Length; i++) names.Add(custom[i]);
            return names;
        }

        // Name patterns that catch external menus without keeping a list of
        // every release. Matches are labelled "possível external" in the log.
        public static bool LooksLikeExternal(string processName)
        {
            string name = NormalizeName(processName);
            if (name.Length == 0) return false;

            string lower = name.ToLowerInvariant();
            if (lower.StartsWith("cheatengine", StringComparison.Ordinal)) return true;
            if (lower == "esp" || lower.EndsWith("esp", StringComparison.Ordinal)) return true;
            return lower.Contains("external") || lower.Contains("executor") ||
                   lower.Contains("exploit") || lower.Contains("injector") ||
                   lower.Contains("aimbot") || lower.Contains("cheat");
        }

        private bool IsWatched(string processName)
        {
            return _names.Contains(processName) || LooksLikeExternal(processName);
        }

        private Dictionary<int, Entry> Snapshot(out bool robloxRunning)
        {
            robloxRunning = false;

            Process[] processes;
            try
            {
                processes = Process.GetProcesses();
            }
            catch (Exception ex)
            {
                Error(Locale.L("não foi possível listar processos: ", "could not list processes: ",
                    "no se pudo listar los procesos: ") + ex.Message);
                return null;
            }

            try
            {
                Dictionary<int, Entry> snapshot = new Dictionary<int, Entry>();
                for (int i = 0; i < processes.Length; i++)
                {
                    string name;
                    int pid;
                    try
                    {
                        name = processes[i].ProcessName;
                        pid = processes[i].Id;
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    bool roblox = string.Equals(name, "RobloxPlayerBeta",
                        StringComparison.OrdinalIgnoreCase);
                    if (roblox)
                    {
                        robloxRunning = true;
                        continue;
                    }

                    if (!IsWatched(name)) continue;
                    snapshot[pid] = new Entry
                    {
                        Name = name,
                        Path = SafePath(processes[i]),
                        Known = _names.Contains(name)
                    };
                }

                _lastError = string.Empty;
                return snapshot;
            }
            catch (Exception ex)
            {
                Error(Locale.L("não foi possível listar processos: ", "could not list processes: ",
                    "no se pudo listar los procesos: ") + ex.Message);
                return null;
            }
            finally
            {
                for (int i = 0; i < processes.Length; i++)
                {
                    try
                    {
                        processes[i].Dispose();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private void LogRobloxState(bool open, int alreadyOpen)
        {
            if (open)
            {
                if (alreadyOpen > 0)
                    Log("INFO", string.Format(Locale.L(
                        "monitor: Roblox aberto; {0} processo(s) vigiado(s) já em execução",
                        "monitor: Roblox opened; {0} watched process(es) already running",
                        "monitor: Roblox abierto; {0} proceso(s) vigilado(s) ya en ejecución"), alreadyOpen));
                else
                    Log("INFO", Locale.L(
                        "monitor: Roblox aberto; vigiando executores (avisos como WARN)",
                        "monitor: Roblox opened; watching for executors (alerts as WARN)",
                        "monitor: Roblox abierto; vigilando ejecutores (avisos como WARN)"));
            }
            else
            {
                Log("INFO", Locale.L(
                    "monitor: Roblox fechou; avisos de executores pausados até o próximo Roblox",
                    "monitor: Roblox closed; executor alerts paused until next Roblox session",
                    "monitor: Roblox cerrado; avisos de ejecutores en pausa hasta el próximo Roblox"));
            }
        }

        private void ReportExisting(Dictionary<int, Entry> current)
        {
            foreach (KeyValuePair<int, Entry> pair in current)
            {
                string line = "monitor: " + Describe(pair.Value) +
                    Locale.L(" já aberto (PID ", " already open (PID ", " ya abierto (PID ") +
                    pair.Key + ")";
                if (!string.IsNullOrEmpty(pair.Value.Path)) line += " | " + pair.Value.Path;
                Log("WARN", line);
                _reported.Add(pair.Key);
            }
        }

        private void LogStart(int pid, Entry entry)
        {
            string line = "monitor: " + Describe(entry) +
                Locale.L(" iniciou (PID ", " started (PID ", " inició (PID ") + pid + ")";
            if (!string.IsNullOrEmpty(entry.Path)) line += " | " + entry.Path;
            Log("WARN", line);
        }

        private static string Describe(Entry entry)
        {
            return entry.Known ? entry.Name
                : Locale.L("possível external \"", "possible external \"", "posible external \"") +
                  entry.Name + "\"";
        }

        private static string Summarize(HashSet<string> names)
        {
            List<string> list = new List<string>(names);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            int count = Math.Min(list.Count, 30);
            string text = string.Join(", ", list.GetRange(0, count).ToArray());
            if (list.Count > count) text += ", ...";
            return text;
        }

        private static bool SameNames(HashSet<string> left, HashSet<string> right)
        {
            if (left.Count != right.Count) return false;
            foreach (string name in right)
                if (!left.Contains(name)) return false;
            return true;
        }

        private void Copy(Dictionary<int, Entry> source)
        {
            foreach (KeyValuePair<int, Entry> pair in source)
                _running[pair.Key] = pair.Value;
        }

        private static string SafePath(Process process)
        {
            try
            {
                return process.MainModule.FileName;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private void Error(string message)
        {
            if (message == _lastError) return;
            _lastError = message;
            Log("WARN", "monitor: " + message);
        }

        private void Log(string level, string text)
        {
            if (_log != null) _log(level, text);
        }
    }
}
