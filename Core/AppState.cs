// Shared state: the loaded set, the log, and the apply path every view uses.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;

namespace BRStrap.Core
{
    public sealed class FlagEntry : INotifyPropertyChanged
    {
        private bool _include = true;
        private string _value = string.Empty;
        private FlagType _type;
        private bool _valueLocked;

        public FlagEntry(FlagInfo info, string value)
            : this(info, value, info.Type, "catalogo")
        {
        }

        public FlagEntry(FlagInfo info, string value, FlagType type, string origin)
        {
            Info = info;
            _value = value ?? string.Empty;
            _type = type;
            Origin = origin ?? "custom";
        }

        public FlagInfo Info;

        public string Name { get { return Info.Name; } }

        public string OffsetHex { get { return Info.OffsetHex; } }

        public string Origin { get; set; }

        public FlagType Type
        {
            get { return _type; }
            set
            {
                if (_type == value) return;
                _type = value;
                Raise("Type");
                Raise("TypeLabel");
                Raise("EffectiveText");
            }
        }

        public string TypeLabel { get { return Catalog.TypeName(_type); } }

        public string Value
        {
            get { return _value; }
            set
            {
                string next = value ?? string.Empty;
                if (_value == next) return;

                // Preset-only mode is enforced here, not just in the editor:
                // every binding and internal write goes through this setter.
                if (_valueLocked)
                {
                    // Re-announce the old value so the editor snaps back.
                    Raise("Value");
                    Raise("EffectiveText");
                    return;
                }

                _value = next;
                Raise("Value");
                Raise("EffectiveText");
            }
        }

        // True while preset-only mode forbids changing this value. The editor
        // binds its text box to it so the lock is visible as well as enforced.
        public bool ValueLocked
        {
            get { return _valueLocked; }
            internal set
            {
                if (_valueLocked == value) return;
                _valueLocked = value;
                Raise("ValueLocked");
            }
        }

        public string EffectiveText
        {
            get { return _value.Length == 0 ? Catalog.DefaultTextFor(_type) : _value; }
        }

        public bool Include
        {
            get { return _include; }
            set
            {
                if (_include == value) return;
                _include = value;
                Raise("Include");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void Raise(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class LogRow : INotifyPropertyChanged
    {
        private int _repeat = 1;

        public LogRow(string level, string text)
            : this(level, text, DateTime.Now)
        {
        }

        public LogRow(string level, string text, DateTime when)
        {
            When = when;
            Time = when.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            Stamp = when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Level = level;
            Text = text;
        }

        public DateTime When { get; private set; }
        public string Time { get; private set; }
        public string Stamp { get; private set; }
        public string Level { get; private set; }
        public string Text { get; private set; }

        public int Repeat
        {
            get { return _repeat; }
            set
            {
                if (_repeat == value) return;
                _repeat = value;
                Raise("Repeat");
                Raise("RepeatLabel");
            }
        }

        public string RepeatLabel
        {
            get { return _repeat > 1 ? "+" + _repeat : string.Empty; }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void Raise(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class AppState
    {
        public readonly Catalog Catalog;
        public readonly Settings Settings;
        public readonly DateTime SessionStarted;
        public readonly ObservableCollection<FlagEntry> Loaded = new ObservableCollection<FlagEntry>();
        public readonly ObservableCollection<LogRow> Logs = new ObservableCollection<LogRow>();

        public int Injected;
        public string LastApplyText = "nunca";

        // Name of the preset currently loaded in the list, if any. Used to
        // write a clear old -> new entry when the user switches presets.
        public string ActivePreset { get; private set; }

        // Direct injection counters, refreshed by the manual apply and the
        // auto-reapply timer. MemoryRunning is false while the client is closed.
        public int MemoryApplied;
        public int MemoryTotal;
        public bool MemoryRunning;

        private int _lastRunning;
        private int _autoTickCount;
        private int _burstPass;
        private bool _announceNextInjection;
        private DateTime _clientSeen = DateTime.MinValue;
        private DateTime _lastMemorySweep = DateTime.MinValue;
        private string _lastMemorySignature = string.Empty;
        private HashSet<string> _presetFlags;
        private DateTime _presetFlagsAt = DateTime.MinValue;
        private readonly bool _persistLogs;

        // Same burst schedule the original Watcher used after a client appears.
        private static readonly int[] BurstMs = new int[] { 500, 1000, 2000, 4000 };

        public event Action Changed;
        public event Action LogAdded;
        internal event Action<MemoryReport> MemoryInjected;

        public AppState(Catalog catalog, Settings settings)
            : this(catalog, settings, true)
        {
        }

        public AppState(Catalog catalog, Settings settings, bool persistLogs)
        {
            Catalog = catalog;
            Settings = settings;
            SessionStarted = DateTime.Now;
            _persistLogs = persistLogs;
            RobloxClient.SetPreferred(settings.PreferredVersion);
        }

        // One file per day, next to the saved set. The full log is always
        // available from the Logs page, even after the in-memory list is cleared.
        public static string LogsDir
        {
            get { return Path.Combine(ClientSettings.AppDir, "logs"); }
        }

        public static string CurrentLogPath
        {
            get
            {
                return Path.Combine(LogsDir, "app-" +
                    DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log");
            }
        }

        public int Included
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Loaded.Count; i++) if (Loaded[i].Include) count++;
                return count;
            }
        }

        public void Log(string level, string text)
        {
            if (Logs.Count > 0)
            {
                LogRow last = Logs[Logs.Count - 1];
                if (last.Level == level && last.Text == text)
                {
                    last.Repeat++;
                    return;
                }
            }

            DateTime now = DateTime.Now;
            Logs.Add(new LogRow(level, text, now));
            while (Logs.Count > 5000) Logs.RemoveAt(0);
            if (_persistLogs) AppendLog(now, level, text);
            if (LogAdded != null) LogAdded();
        }

        private static void AppendLog(DateTime when, string level, string text)
        {
            try
            {
                if (!Directory.Exists(LogsDir)) Directory.CreateDirectory(LogsDir);
                File.AppendAllText(CurrentLogPath,
                    when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                    "|" + level + "|" + text + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public FlagEntry Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < Loaded.Count; i++)
            {
                if (string.Equals(Loaded[i].Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                    return Loaded[i];
            }
            return null;
        }

        public FlagEntry Add(string name, string value)
        {
            return Add(name, value, null, null);
        }

        public FlagEntry Add(string name, string value, FlagType? type)
        {
            return Add(name, value, type, null);
        }

        public FlagEntry Add(FlagSeed seed)
        {
            if (seed == null) return null;
            return Add(seed.Name, seed.Value, seed.Type, seed.Origin, seed.Enabled);
        }

        public FlagEntry Add(string name, string value, FlagType? type, string origin)
        {
            return Add(name, value, type, origin, true);
        }

        public FlagEntry Add(string name, string value, FlagType? type, string origin, bool enabled)
        {
            return AddCore(name, value, type, origin, enabled, false);
        }

        private FlagEntry AddCore(string name, string value, FlagType? type, string origin,
            bool enabled, bool internalWrite)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) return null;

            bool locked = Settings.PresetOnly && !internalWrite;
            if (locked)
            {
                for (int i = 0; i < Loaded.Count; i++)
                {
                    if (!string.Equals(Loaded[i].Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                    Log("WARN", "modo presets: alteração de flags está bloqueada; " +
                        "carregue um preset na página Presets");
                    return Loaded[i];
                }

                Log("WARN", "modo presets: adicionar flags está bloqueado; " +
                    "carregue um preset na página Presets");
                return null;
            }

            for (int i = 0; i < Loaded.Count; i++)
            {
                if (!string.Equals(Loaded[i].Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                if (internalWrite) Loaded[i].ValueLocked = false;
                if (value != null) Loaded[i].Value = value;
                if (type.HasValue) Loaded[i].Type = type.Value;
                if (!string.IsNullOrEmpty(origin)) Loaded[i].Origin = origin;
                Loaded[i].Include = enabled;
                Loaded[i].ValueLocked = Settings.PresetOnly;
                Notify();
                return Loaded[i];
            }

            FlagInfo info = Catalog.Find(name);
            if (info == null)
            {
                info = new FlagInfo
                {
                    Name = name,
                    Offset = 0,
                    Type = type.HasValue ? type.Value : Catalog.GuessType(name)
                };
            }

            FlagType finalType = type.HasValue ? type.Value : info.Type;
            string finalOrigin = origin;
            if (string.IsNullOrEmpty(finalOrigin))
                finalOrigin = info.Offset > 0 ? "catalogo" : "custom";

            FlagEntry entry = new FlagEntry(info, value, finalType, finalOrigin);
            entry.Include = enabled;
            entry.ValueLocked = Settings.PresetOnly;
            Loaded.Add(entry);
            Notify();
            return entry;
        }

        public void Remove(FlagEntry entry)
        {
            if (entry == null) return;
            Loaded.Remove(entry);
            Notify();
        }

        public void Clear()
        {
            Loaded.Clear();
            ActivePreset = null;
            Notify();
        }

        // Called when the active preset file is deleted.
        public void ForgetActivePreset()
        {
            ActivePreset = null;
        }

        public JObj Payload()
        {
            HashSet<string> allowed = Settings.PresetOnly ? PresetFlagNames() : null;

            JObj payload = new JObj();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (!entry.Include) continue;
                if (!PresetAllows(allowed, entry.Name)) continue;
                payload[entry.Name] = entry.Info.Value(entry.Value, entry.Type);
            }

            // The dashboard cap is a shortcut, not an override: a flag typed into
            // the set by hand wins. Always write a prefixed key, because Roblox
            // ignores a bare TaskSchedulerTargetFps in ClientAppSettings.
            if (payload.Has("TaskSchedulerTargetFps") &&
                !payload.Has("DFIntTaskSchedulerTargetFps") &&
                !payload.Has("FIntTaskSchedulerTargetFps"))
                payload["DFIntTaskSchedulerTargetFps"] = payload["TaskSchedulerTargetFps"];

            bool hasCap = payload.Has("DFIntTaskSchedulerTargetFps") ||
                          payload.Has("FIntTaskSchedulerTargetFps");
            if (Settings.FrameCap > 0 && !hasCap &&
                PresetAllows(allowed, "DFIntTaskSchedulerTargetFps"))
                payload["DFIntTaskSchedulerTargetFps"] = (long)Settings.FrameCap;

            return payload;
        }

        // The frame cap is also a memory target even when the user never added
        // the flag to the visible set. A synthetic entry fills that hole.
        private IList<FlagEntry> MemoryEntries()
        {
            HashSet<string> allowed = Settings.PresetOnly ? PresetFlagNames() : null;

            List<FlagEntry> list = new List<FlagEntry>();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (!PresetAllows(allowed, entry.Name)) continue;
                list.Add(entry);
            }

            if (Settings.FrameCap <= 0) return list;

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Include &&
                    MemoryEngine.StripPrefix(list[i].Name) == "TaskSchedulerTargetFps")
                    return list;
            }

            if (!PresetAllows(allowed, "DFIntTaskSchedulerTargetFps")) return list;

            FlagInfo info = Catalog.Find("TaskSchedulerTargetFps");
            if (info == null)
            {
                info = new FlagInfo
                {
                    Name = "DFIntTaskSchedulerTargetFps",
                    Offset = 0,
                    Type = FlagType.Number
                };
            }

            list.Add(new FlagEntry(info, Settings.FrameCap.ToString(CultureInfo.InvariantCulture),
                FlagType.Number, "framerate"));
            return list;
        }

        // Names allowed by the preset-only mode. The cache keeps the auto-reapply
        // timer from reading every preset file on each tick.
        private HashSet<string> PresetFlagNames()
        {
            DateTime now = DateTime.UtcNow;
            if (_presetFlags != null && (now - _presetFlagsAt).TotalSeconds < 10)
                return _presetFlags;

            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] presets = Library.Presets();
            for (int i = 0; i < presets.Length; i++)
            {
                List<FlagSeed> seeds =
                    Library.LoadSetDetailed(Library.PresetPath(presets[i]));
                for (int j = 0; j < seeds.Count; j++)
                {
                    string name = seeds[j].Name;
                    if (string.IsNullOrEmpty(name)) continue;
                    names.Add(name);
                    names.Add(MemoryEngine.StripPrefix(name));
                }
            }

            _presetFlags = names;
            _presetFlagsAt = now;
            return names;
        }

        internal static bool PresetAllows(HashSet<string> allowed, string name)
        {
            if (allowed == null) return true;
            if (string.IsNullOrEmpty(name)) return false;
            return allowed.Contains(name) || allowed.Contains(MemoryEngine.StripPrefix(name));
        }

        // Called after a preset file changes so the next apply sees it.
        public void ForgetPresets()
        {
            _presetFlags = null;
            _presetFlagsAt = DateTime.MinValue;
        }

        // Loaded entries allowed by preset-only mode, for CLI injection.
        public IList<FlagEntry> InjectionEntries()
        {
            if (!Settings.PresetOnly) return Loaded;

            HashSet<string> allowed = PresetFlagNames();
            List<FlagEntry> list = new List<FlagEntry>();
            for (int i = 0; i < Loaded.Count; i++)
            {
                if (PresetAllows(allowed, Loaded[i].Name)) list.Add(Loaded[i]);
            }
            return list;
        }

        // Mirrors the original ApplyFps: update the stored flag, then apply it
        // to memory and to ClientAppSettings in one pass.
        public ApplyResult SetFrameCap(int cap)
        {
            if (Settings.PresetOnly)
            {
                Log("WARN", "modo presets: framerate cap está bloqueado; " +
                    "carregue um preset na página Presets");
                return null;
            }

            if (cap < 0) cap = 0;
            if (cap > 0 && cap < 15) cap = 15;

            Settings.FrameCap = cap;
            Settings.Save();

            FlagEntry fps = null;
            for (int i = 0; i < Loaded.Count; i++)
            {
                if (MemoryEngine.StripPrefix(Loaded[i].Name) == "TaskSchedulerTargetFps")
                {
                    fps = Loaded[i];
                    break;
                }
            }

            if (cap > 0)
            {
                string text = cap.ToString(CultureInfo.InvariantCulture);
                if (fps == null)
                    Add("DFIntTaskSchedulerTargetFps", text, FlagType.Number, "framerate");
                else
                {
                    fps.Value = text;
                    fps.Type = FlagType.Number;
                    fps.Include = true;
                }
            }
            else if (fps != null &&
                     string.Equals(fps.Origin, "framerate", StringComparison.OrdinalIgnoreCase))
            {
                fps.Include = false;
            }

            return Apply(true);
        }

        public ApplyResult Apply(bool quiet)
        {
            JObj payload = Payload();
            if (payload.Count == 0)
            {
                if (Settings.PresetOnly)
                    Log("WARN", "modo presets: nenhuma flag marcada existe nos presets salvos");
                else
                    Log("WARN", "nada para aplicar: nenhuma flag marcada e framerate cap em 0");
                return null;
            }

            if (Settings.PresetOnly)
            {
                int marked = 0;
                for (int i = 0; i < Loaded.Count; i++)
                    if (Loaded[i].Include) marked++;

                if (payload.Count < marked)
                    Log("INFO", "modo presets: " + payload.Count + " de " + marked +
                        " flags marcadas permitidas");
            }

            if (!quiet)
                Log("INFO", "injecao: " + payload.Count +
                    " flags marcadas · memoria primeiro, arquivos depois");

            // Memory first, like the original injector: the running client sees
            // the values now; the file covers the next launch.
            MemoryReport memory = MemoryEngine.Apply(MemoryEntries(), true);
            ApplyMemoryCounters(memory);

            List<FlagChange> changes = new List<FlagChange>();
            HashSet<string> changedNames = new HashSet<string>(StringComparer.Ordinal);
            AddChanges(changes, changedNames, memory.Changes);

            _lastRunning = RobloxClient.Running();
            _lastMemorySweep = DateTime.UtcNow;
            _lastMemorySignature = string.Empty;

            if (!quiet)
            {
                for (int i = 0; i < memory.Messages.Count; i++)
                    Log("WARN", "memoria: " + memory.Messages[i]);

                if (memory.ClientRunning)
                {
                    if (memory.Applied > 0)
                        Log("OK", "memoria: " + memory.Applied + "/" + memory.Total +
                            " flags injetadas · " + memory.Clients + " cliente(s)" +
                            PidText(memory));

                    if (memory.Failed > 0 || memory.Missing > 0)
                        Log("WARN", "memoria: " + memory.Failed + " falharam, " +
                            memory.Missing + " ausentes, " + memory.Skipped + " ignoradas" +
                            MissingText(memory));
                }
                else
                {
                    Log("INFO", "Roblox fechado: a injecao em memoria entra quando o cliente abrir");
                }
            }

            if (memory.ClientRunning && memory.Applied > 0)
            {
                _announceNextInjection = false;
                Action<MemoryReport> injected = MemoryInjected;
                if (injected != null) injected(memory);
            }

            ApplyResult result = ClientSettings.Apply(payload);
            AddChanges(changes, changedNames, result.Changes);
            result.Changes.Clear();
            result.Changes.AddRange(changes);

            Injected = payload.Count;
            LastApplyText = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

            for (int i = 0; i < result.Errors.Count; i++) Log("WARN", result.Errors[i]);

            if (!quiet)
            {
                for (int i = 0; i < changes.Count; i++)
                    Log("INFO", "valor alterado: " + changes[i].Text);

                if (result.BackupFolder.Length > 0)
                    Log("INFO", "backup: " + result.BackupFolder);
                for (int i = 0; i < result.Written.Count; i++)
                    Log("INFO", "arquivo: " + result.Written[i]);
            }

            if (result.Ok)
                Log("OK", "Aplicado " + payload.Count + " flags em " + result.Files + " arquivo(s)");
            else
                Log("WARN", "Aplicado com " + result.Errors.Count + " erro(s)");

            Save();
            Notify();
            return result;
        }

        private void ApplyMemoryCounters(MemoryReport report)
        {
            MemoryRunning = report.ClientRunning;
            MemoryApplied = report.Applied;
            MemoryTotal = report.Total;
        }

        // Memory and file can report the same flag; the first value seen wins.
        private static void AddChanges(List<FlagChange> target, HashSet<string> seen,
            IList<FlagChange> source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                FlagChange change = source[i];
                if (change == null || string.IsNullOrEmpty(change.Name)) continue;
                if (!seen.Add(change.Name)) continue;
                target.Add(change);
            }
        }

        private static string PidText(MemoryReport report)
        {
            if (report == null || report.Pids.Count == 0) return string.Empty;

            StringBuilder text = new StringBuilder(" · pid ");
            for (int i = 0; i < report.Pids.Count && i < 4; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(report.Pids[i].ToString(CultureInfo.InvariantCulture));
            }
            if (report.Pids.Count > 4) text.Append("+");
            return text.ToString();
        }

        private static string MissingText(MemoryReport report)
        {
            if (report == null || report.MissingNames.Count == 0) return string.Empty;

            StringBuilder text = new StringBuilder(" · ausentes: ");
            for (int i = 0; i < report.MissingNames.Count && i < 4; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(report.MissingNames[i]);
            }
            if (report.MissingNames.Count > 4) text.Append("...");
            return text.ToString();
        }

        public void AutoTick()
        {
            _autoTickCount++;
            if ((_autoTickCount % 4) == 1) AutoTickFiles();
            AutoTickMemory();
        }

        private void AutoTickFiles()
        {
            if (!Settings.AutoReapply) return;

            string reason;
            if (!ClientSettings.NeedsReapply(out reason)) return;

            ApplyResult result = ClientSettings.Reapply();
            if (result.Files > 0)
            {
                LastApplyText = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                Log("OK", "Reaplicado (" + reason + ") em " + result.Files + " arquivo(s)");
                for (int i = 0; i < result.Changes.Count; i++)
                    Log("INFO", "valor alterado: " + result.Changes[i].Text);
                for (int i = 0; i < result.Errors.Count; i++) Log("WARN", result.Errors[i]);
                Notify();
            }
        }

        // The old Watcher did this: after the client appears, apply at
        // 500/1000/2000/4000 ms, then keep reapplying at the configured
        // interval without touching the file. The count only hits the console
        // when it changes, so the log does not scroll forever.
        private void AutoTickMemory()
        {
            if (Loaded.Count == 0) return;

            int running = RobloxClient.Running();
            if (running <= 0)
            {
                if (_lastRunning != 0)
                {
                    _lastRunning = 0;
                    _burstPass = 0;
                    _announceNextInjection = false;
                    MemoryRunning = false;
                    MemoryApplied = 0;
                    _lastMemorySignature = string.Empty;
                    Log("INFO", "memoria: Roblox fechou; injecao em memoria pausada");
                    Notify();
                }
                return;
            }

            DateTime now = DateTime.UtcNow;
            bool appeared = _lastRunning == 0;
            _lastRunning = running;

            if (appeared)
            {
                _clientSeen = now;
                _burstPass = 0;
                _announceNextInjection = true;
                _lastMemorySweep = DateTime.MinValue;
                Log("INFO", "memoria: Roblox detectado; injecao sincronizada iniciada");
                Notify();
            }

            bool due = false;
            if (Settings.AutoApplyOnLaunch && _burstPass < BurstMs.Length &&
                (now - _clientSeen).TotalMilliseconds >= BurstMs[_burstPass])
            {
                _burstPass++;
                due = true;
            }

            if (Settings.AutoReapply &&
                (now - _lastMemorySweep).TotalSeconds >= Settings.IntervalSeconds)
                due = true;

            if (!due) return;
            _lastMemorySweep = now;

            MemoryReport report = MemoryEngine.Apply(MemoryEntries(), false);
            ApplyMemoryCounters(report);

            // The changed values are part of the stamp so a real change is
            // always logged, even when the counters stay the same.
            StringBuilder stamp = new StringBuilder();
            stamp.Append(report.Applied).Append('/').Append(report.Total).Append('/')
                .Append(report.Failed).Append('/').Append(report.Missing).Append('/')
                .Append(report.Clients).Append('/').Append(report.Error ?? string.Empty);
            for (int i = 0; i < report.Changes.Count; i++)
                stamp.Append('|').Append(report.Changes[i].Text);

            string signature = stamp.ToString();
            if (signature == _lastMemorySignature) return;
            _lastMemorySignature = signature;
            Notify();

            if (_announceNextInjection && report.ClientRunning && report.Applied > 0)
            {
                _announceNextInjection = false;
                Action<MemoryReport> injected = MemoryInjected;
                if (injected != null) injected(report);
            }

            if (!report.ClientRunning)
            {
                Log("WARN", "memoria: " + (report.Error ?? "cliente nao acessivel"));
                return;
            }

            for (int i = 0; i < report.Changes.Count; i++)
                Log("INFO", "valor alterado: " + report.Changes[i].Text);

            if (report.Applied > 0)
                Log("OK", "memoria: " + report.Applied + "/" + report.Total +
                    " reaplicadas em " + report.Clients + " cliente(s)" + PidText(report));

            if (report.Failed > 0 || report.Missing > 0)
                Log("WARN", "memoria: " + report.Failed + " falharam, " +
                    report.Missing + " ausentes" + MissingText(report));
        }

        public void Save()
        {
            List<FlagSeed> entries = new List<FlagSeed>();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                entries.Add(new FlagSeed(entry.Name, entry.Value, entry.Type,
                    entry.Include, entry.Origin));
            }

            try
            {
                Library.SaveSetDetailed(ClientSettings.SetPath, entries);
            }
            catch (IOException ex)
            {
                Log("WARN", "nao salvou o conjunto: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("WARN", "nao salvou o conjunto: " + ex.Message);
            }
            catch (System.Security.SecurityException ex)
            {
                Log("WARN", "nao salvou o conjunto: " + ex.Message);
            }
        }

        public int LoadSaved()
        {
            List<FlagSeed> saved = Library.LoadSetDetailed(ClientSettings.SetPath);
            for (int i = 0; i < saved.Count; i++)
            {
                FlagSeed seed = saved[i];
                if (seed == null) continue;
                AddCore(seed.Name, seed.Value, seed.Type, seed.Origin, seed.Enabled, true);
            }
            return saved.Count;
        }

        public void LoadPreset(string name)
        {
            List<FlagSeed> saved =
                Library.LoadSetDetailed(Library.PresetPath(name));
            if (saved.Count == 0)
            {
                Log("WARN", "preset vazio ou ilegivel: " + name);
                return;
            }

            string previous = ActivePreset;
            Clear();
            for (int i = 0; i < saved.Count; i++)
            {
                FlagSeed seed = saved[i];
                if (seed == null) continue;
                AddCore(seed.Name, seed.Value, seed.Type, seed.Origin, seed.Enabled, true);
            }
            Save();
            ActivePreset = name;

            if (!string.IsNullOrEmpty(previous) &&
                !string.Equals(previous, name, StringComparison.OrdinalIgnoreCase))
            {
                Log("OK", "Preset alterado: " + previous + " -> " + name +
                    " (" + saved.Count + " flags)");
            }
            else
            {
                Log("OK", "Preset carregado: " + name + " (" + saved.Count + " flags)");
            }
        }

        public bool SavePreset(string name)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) return false;

            List<FlagSeed> entries = new List<FlagSeed>();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (!entry.Include) continue;
                entries.Add(new FlagSeed(entry.Name, entry.Value, entry.Type, true, entry.Origin));
            }

            if (entries.Count == 0)
            {
                Log("WARN", "nada marcado para salvar");
                return false;
            }

            try
            {
                Library.SaveSetDetailed(Library.PresetPath(name), entries);
                ForgetPresets();
                Log("OK", "Preset salvo: " + name + " (" + entries.Count + " flags)");
                return true;
            }
            catch (IOException ex)
            {
                Log("WARN", "nao salvou o preset: " + ex.Message);
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("WARN", "nao salvou o preset: " + ex.Message);
                return false;
            }
            catch (System.Security.SecurityException ex)
            {
                Log("WARN", "nao salvou o preset: " + ex.Message);
                return false;
            }
        }

        // Lets the settings page refresh views that depend on a setting.
        public void RefreshViews()
        {
            ApplyValueLock();
            Notify();
        }

        // Keeps every loaded entry in sync with the preset-only switch, even
        // the ones that were already in the list when the mode was turned on.
        private void ApplyValueLock()
        {
            bool locked = Settings.PresetOnly;
            for (int i = 0; i < Loaded.Count; i++) Loaded[i].ValueLocked = locked;
        }

        private void Notify()
        {
            if (Changed != null) Changed();
        }
    }
}
