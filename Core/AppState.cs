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

        // Friendly label for the table; the stored value stays machine-friendly
        // ("catalogo", "otimizacao") so existing flags.json files keep loading.
        public string OriginLabel
        {
            get
            {
                if (string.IsNullOrEmpty(Origin)) return string.Empty;
                switch (Origin.ToLowerInvariant())
                {
                    case "catalogo": return "catálogo";
                    case "otimizacao": return "otimização";
                    case "import": return "importado";
                    case "custom": return "personalizada";
                    default: return Origin;
                }
            }
        }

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

        public int AppliedCount;
        public string LastApplyText = "nunca";

        // Name of the preset currently loaded in the list, if any. Used to
        // write a clear old -> new entry when the user switches presets.
        public string ActivePreset { get; private set; }

        // Direct apply counters, refreshed by the manual apply and the
        // auto-reapply timer. MemoryRunning is false while the client is closed.
        public int MemoryApplied;
        public int MemoryTotal;
        public bool MemoryRunning;

        private int _lastRunning;
        private int _autoTickCount;
        private int _burstPass;
        private bool _announceNextApply;
        private DateTime _clientSeen = DateTime.MinValue;
        private DateTime _lastMemorySweep = DateTime.MinValue;
        private DateTime _buildCacheStamp = DateTime.MinValue;
        private string _lastMemorySignature = string.Empty;
        private readonly HashSet<string> _memoryRecordedFlags =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _memoryRecordedPids = string.Empty;
        private HashSet<string> _presetFlags;
        private DateTime _presetFlagsAt = DateTime.MinValue;
        private readonly bool _persistLogs;
        private bool _setLoadFailed;

        private sealed class FlagSnapshot
        {
            public string Name = string.Empty;
            public string Value = string.Empty;
            public FlagType Type;
            public bool Include = true;
            public string Origin = "custom";
        }

        private readonly Dictionary<string, FlagSnapshot> _sessionBase =
            new Dictionary<string, FlagSnapshot>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FlagSnapshot> _appliedBase =
            new Dictionary<string, FlagSnapshot>(StringComparer.OrdinalIgnoreCase);
        private string _sessionPreset = string.Empty;
        private string _appliedPreset = string.Empty;

        // Burst schedule used after the client appears: 500/1000/2000/4000 ms,
        // then the configured reapply interval.
        private static readonly int[] BurstMs = new int[] { 500, 1000, 2000, 4000 };

        public event Action Changed;
        public event Action LogAdded;
        internal event Action<MemoryReport> MemoryAppliedEvent;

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
                    Log("WARN", "modo presets: alteracao de flags esta bloqueada; " +
                        "carregue um preset na pagina Presets");
                    return Loaded[i];
                }

                Log("WARN", "modo presets: adicionar flags esta bloqueado; " +
                    "carregue um preset na pagina Presets");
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

            // Always write a prefixed key, because Roblox ignores a bare
            // TaskSchedulerTargetFps in ClientAppSettings.
            if (payload.Has("TaskSchedulerTargetFps") &&
                !payload.Has("DFIntTaskSchedulerTargetFps") &&
                !payload.Has("FIntTaskSchedulerTargetFps"))
                payload["DFIntTaskSchedulerTargetFps"] = payload["TaskSchedulerTargetFps"];

            // Frame cap above 0: the engine clamps TaskSchedulerTargetFps to
            // 240, so the flag is forced to 0 and the real limit comes from
            // GlobalBasicSettings (FramerateCap) read through the policy path.
            if (CapOverlayActive(allowed))
                GlobalSettings.ApplyFlags(payload, Settings.FrameCap);

            // "Otimizacao completa": a fixed set of render flags. It has
            // priority over a manual flag with the same name while enabled
            // (the manual value returns when the mode is turned off);
            // preset-only mode still filters each one like any other flag.
            if (Settings.Optimize)
            {
                JObj optimization = new JObj();
                Optimizer.ApplyFlags(optimization);
                foreach (KeyValuePair<string, object> pair in optimization)
                {
                    if (!PresetAllows(allowed, pair.Key)) continue;
                    Optimizer.SetValue(payload, pair.Key, pair.Value);
                }
            }

            return payload;
        }

        private bool CapOverlayActive(HashSet<string> allowed)
        {
            if (Settings.FrameCap <= 0) return false;
            if (Settings.PresetOnly && !PresetAllows(allowed, GlobalSettings.TargetFpsFlag))
                return false;
            return true;
        }

        private static FlagEntry FpsFlag(string name, string value, FlagType type)
        {
            FlagInfo info = new FlagInfo
            {
                Name = name,
                Offset = 0,
                Type = type
            };
            return new FlagEntry(info, value, type, "framerate");
        }

        private static IList<FlagEntry> FpsOverlayEntries()
        {
            List<FlagEntry> list = new List<FlagEntry>();
            list.Add(FpsFlag(GlobalSettings.TargetFpsFlag, "0", FlagType.Number));
            list.Add(FpsFlag(GlobalSettings.PolicyFlag, "true", FlagType.Toggle));
            list.Add(FpsFlag(GlobalSettings.ClampFlag, "false", FlagType.Toggle));
            return list;
        }

        // The frame cap is also a memory target even when the user never added
        // the flags to the visible set. The forced entries go first because
        // MemoryEngine.Prepare keeps the first entry of each bare flag name; any
        // loaded TaskSchedulerTargetFps entry (old 240/99999) is dropped so it
        // cannot win over the policy path.
        private IList<FlagEntry> MemoryEntries()
        {
            HashSet<string> allowed = Settings.PresetOnly ? PresetFlagNames() : null;

            List<FlagEntry> list = new List<FlagEntry>();
            HashSet<string> forced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (CapOverlayActive(allowed))
            {
                IList<FlagEntry> overlay = FpsOverlayEntries();
                for (int i = 0; i < overlay.Count; i++)
                {
                    list.Add(overlay[i]);
                    forced.Add(MemoryEngine.StripPrefix(overlay[i].Name));
                }
            }

            // Optimization flags come before the loaded set so the mode keeps
            // priority over a manual flag with the same name; Prepare keeps the
            // first entry of each bare flag name.
            if (Settings.Optimize)
            {
                IList<FlagEntry> extra = Optimizer.Entries();
                for (int i = 0; i < extra.Count; i++)
                {
                    string bare = MemoryEngine.StripPrefix(extra[i].Name);
                    if (forced.Contains(bare)) continue;
                    if (!PresetAllows(allowed, extra[i].Name)) continue;
                    list.Add(extra[i]);
                    forced.Add(bare);
                }
            }

            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (!PresetAllows(allowed, entry.Name)) continue;
                if (forced.Contains(MemoryEngine.StripPrefix(entry.Name))) continue;
                list.Add(entry);
            }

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

        // Loaded entries allowed by preset-only mode plus the FPS overlay, for
        // CLI apply.
        public IList<FlagEntry> MemoryApplyEntries()
        {
            return MemoryEntries();
        }

        // Stores the cap, then applies memory, ClientAppSettings and
        // GlobalBasicSettings in one pass. The old synthetic TaskSchedulerTargetFps
        // entry is obsolete: the engine clamps it to 240, so the cap now lives in
        // GlobalBasicSettings and the flag is forced to 0 by the overlay.
        public ApplyResult SetFrameCap(int cap)
        {
            if (Settings.PresetOnly)
            {
                Log("WARN", "modo presets: framerate cap esta bloqueado; " +
                    "carregue um preset na pagina Presets");
                return null;
            }

            if (cap < 0) cap = 0;
            if (cap > 0 && cap < 15) cap = 15;

            Settings.FrameCap = cap;
            Settings.Save();

            for (int i = Loaded.Count - 1; i >= 0; i--)
            {
                FlagEntry entry = Loaded[i];
                if (string.Equals(entry.Origin, "framerate", StringComparison.OrdinalIgnoreCase) &&
                    MemoryEngine.StripPrefix(entry.Name) == "TaskSchedulerTargetFps")
                    Loaded.RemoveAt(i);
            }

            return Apply(true);
        }

        // Keeps GlobalBasicSettings_13.xml in sync with the stored cap. force is
        // used by explicit applies (even with Roblox open, so a restart picks it
        // up); the watchdog calls it with force=false and only writes while the
        // client is closed, fixing what Roblox wrote back on exit.
        private bool SyncGlobalCap(bool force, bool announce)
        {
            List<string> errors = new List<string>();
            int running = force ? RobloxClient.Running() : 0;
            bool changed = GlobalSettings.Sync(Settings.FrameCap, Settings.Optimize, force, errors);

            if (announce)
            {
                if (changed)
                {
                    if (Settings.FrameCap > 0 || Settings.Optimize)
                        Log("INFO", "GlobalBasicSettings: FramerateCap=" + Settings.FrameCap +
                            (Settings.Optimize ? " · qualidade gráfica no mínimo" : string.Empty) +
                            (running > 0 ? " · reinicie o Roblox para aplicar" : string.Empty));
                    else
                        Log("INFO", "GlobalBasicSettings restaurado (FramerateCap e qualidade originais)" +
                            (running > 0 ? " · reinicie o Roblox para voltar ao limite original" : string.Empty));
                }

                for (int i = 0; i < errors.Count; i++)
                    Log("WARN", "framerate cap: " + errors[i]);
            }

            return changed;
        }

        public ApplyResult Apply(bool quiet)
        {
            SyncGlobalCap(true, true);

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
                Log("INFO", "aplicacao: " + payload.Count +
                    " flags marcadas · memoria primeiro, arquivos depois");

            // Memory first: the running client sees the values now; the file
            // covers the next launch.
            MemoryReport memory = MemoryEngine.Apply(MemoryEntries(), true);
            ApplyMemoryCounters(memory);
            RecordMemoryFlags(memory, true);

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
                            " flags aplicadas · " + memory.Clients + " cliente(s)" +
                            PidText(memory));

                    if (memory.Failed > 0 || memory.Missing > 0)
                        Log("WARN", "memoria: " + memory.Failed + " falharam, " +
                            memory.Missing + " ausentes, " + memory.Skipped + " ignoradas" +
                            MissingText(memory));
                }
                else
                {
                    Log("INFO", "Roblox fechado: a aplicacao em memoria entra quando o cliente abrir");
                }
            }

            if (memory.ClientRunning && memory.Applied > 0)
            {
                _announceNextApply = false;
                Action<MemoryReport> appliedEvt = MemoryAppliedEvent;
                if (appliedEvt != null) appliedEvt(memory);
            }

            ApplyResult result = ClientSettings.Apply(payload);
            AddChanges(changes, changedNames, result.Changes);
            result.Changes.Clear();
            result.Changes.AddRange(changes);

            AppliedCount = payload.Count;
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
            MarkAppliedBaseline();
            Notify();
            return result;
        }

        private void ApplyMemoryCounters(MemoryReport report)
        {
            MemoryRunning = report.ClientRunning;
            MemoryApplied = report.Applied;
            MemoryTotal = report.Total;
        }

        private static string PidsKey(MemoryReport report)
        {
            if (report == null || report.Pids.Count == 0) return string.Empty;
            List<int> pids = new List<int>(report.Pids);
            pids.Sort();

            StringBuilder text = new StringBuilder();
            for (int i = 0; i < pids.Count; i++)
            {
                if (i > 0) text.Append(',');
                text.Append(pids[i].ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }

        // Records each successfully applied flag in the persistent memory
        // ledger. On the first pass for a Roblox client (or a manual apply),
        // every applied flag gets the current date/time; later auto-reapply
        // ticks only refresh flags whose value actually changed or that were
        // newly applied, so the table shows meaningful dates and does not
        // rewrite the file every second.
        private void RecordMemoryFlags(MemoryReport report, bool forceAll)
        {
            if (report == null || !report.ClientRunning ||
                report.AppliedFlags.Count == 0)
                return;

            string pids = PidsKey(report);
            if (forceAll || pids != _memoryRecordedPids)
            {
                _memoryRecordedFlags.Clear();
                _memoryRecordedPids = pids;
                forceAll = true;
            }

            List<MemoryAppliedFlag> pending = new List<MemoryAppliedFlag>();
            for (int i = 0; i < report.AppliedFlags.Count; i++)
            {
                MemoryAppliedFlag applied = report.AppliedFlags[i];
                if (applied == null || string.IsNullOrEmpty(applied.Name)) continue;
                bool known = _memoryRecordedFlags.Contains(applied.Name);
                if (forceAll || !known || applied.Changed) pending.Add(applied);
            }

            for (int i = 0; i < report.AppliedFlags.Count; i++)
            {
                MemoryAppliedFlag applied = report.AppliedFlags[i];
                if (applied != null && !string.IsNullOrEmpty(applied.Name))
                    _memoryRecordedFlags.Add(applied.Name);
            }

            if (pending.Count == 0 || !_persistLogs) return;

            try
            {
                MemoryFlagStore.Record(pending, DateTime.Now, pids,
                    MemoryFlagStore.FilePath);
            }
            catch (Exception ex)
            {
                Log("WARN", "memoria: historico nao salvo: " + ex.Message);
            }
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
            if ((_autoTickCount % 20) == 3) AutoTickBuildOffsets();
        }

        private void AutoTickFiles()
        {
            // GlobalBasicSettings is repaired as soon as Roblox closes: the
            // client writes its own old cap back on exit.
            AutoTickGlobalCap();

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

        // Silent watchdog for the real cap file: only writes while Roblox is
        // closed (GlobalSettings.Sync checks that), so the client's own write on
        // exit is repaired before the next launch.
        private void AutoTickGlobalCap()
        {
            List<string> errors = new List<string>();
            if (GlobalSettings.Sync(Settings.FrameCap, Settings.Optimize, false, errors))
                Notify();
        }

        // After the client appears, apply at 500/1000/2000/4000 ms, then keep
        // reapplying at the configured interval without touching the file. The
        // count only hits the console when it changes, so the log does not
        // scroll forever.
        private void AutoTickMemory()
        {
            // MemoryEntries carries the forced FPS flags even when the visible
            // list is empty (or only the dashboard cap is set).
            IList<FlagEntry> entries = MemoryEntries();
            if (entries.Count == 0) return;

            int running = RobloxClient.Running();
            if (running <= 0)
            {
                if (_lastRunning != 0)
                {
                    _lastRunning = 0;
                    _burstPass = 0;
                    _announceNextApply = false;
                    MemoryRunning = false;
                    MemoryApplied = 0;
                    _lastMemorySignature = string.Empty;
                    _memoryRecordedFlags.Clear();
                    _memoryRecordedPids = string.Empty;
                    Log("INFO", "memoria: Roblox fechou; aplicacao em memoria pausada");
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
                _announceNextApply = true;
                _lastMemorySweep = DateTime.MinValue;
                Log("INFO", "memoria: Roblox detectado; aplicacao sincronizada iniciada");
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

            MemoryReport report = MemoryEngine.Apply(entries, false);
            ApplyMemoryCounters(report);
            RecordMemoryFlags(report, false);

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

            if (_announceNextApply && report.ClientRunning && report.Applied > 0)
            {
                _announceNextApply = false;
                Action<MemoryReport> appliedEvt = MemoryAppliedEvent;
                if (appliedEvt != null) appliedEvt(report);
            }

            if (!report.ClientRunning)
            {
                Log("WARN", "memoria: " + (report.Error ?? "cliente nao acessível"));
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
            if (_setLoadFailed && Loaded.Count == 0)
            {
                Log("WARN", "conjunto salvo ilegivel: nao sobrescrevi " + ClientSettings.SetPath);
                return;
            }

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
            bool failed;
            List<FlagSeed> saved = Library.LoadSetDetailed(ClientSettings.SetPath, out failed);
            _setLoadFailed = failed;
            if (failed)
                Log("WARN", "conjunto: nao consegui ler " + ClientSettings.SetPath +
                    " (o arquivo nao sera sobrescrito)");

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

        // Pulls the per-build offset scan into the live catalog so the flag
        // pages offer every flag the installed client exposes and the shown
        // RVA is the one from the current build.
        public int MergeBuildOffsets()
        {
            try
            {
                ClientInstall active = RobloxClient.Newest();
                string activeVersion = active == null ? string.Empty : active.Name;
                return MergeBuildOffsets(RvaCache.LoadAny(), activeVersion);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // Applies a scanned cache only when it belongs to the active build. An
        // offsets.json left behind by a failed scan after a Roblox update must
        // not overwrite the catalog RVAs with another build's addresses.
        internal int MergeBuildOffsets(RvaCache cache, string activeVersion)
        {
            try
            {
                if (cache == null || cache.Version.Length == 0 || cache.Rvas.Count == 0) return 0;
                if (!RobloxClient.SameVersion(activeVersion, cache.Version)) return 0;

                int updatedBefore = Catalog.BuildScanUpdated;
                int added = Catalog.MergeBuildScan(cache.Rvas, cache.Version);
                if (added > 0)
                    Log("INFO", "catálogo: +" + added + " flags do build " + cache.Version);
                if (added > 0 || Catalog.BuildScanUpdated != updatedBefore) RefreshViews();
                return added;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // The memory pass rewrites offsets.json whenever it scans a build.
        // Watching the file stamp keeps the catalog in sync without parsing
        // the cache every tick.
        private void AutoTickBuildOffsets()
        {
            try
            {
                string path = RvaCache.CachePath;
                if (!File.Exists(path)) return;

                DateTime stamp = File.GetLastWriteTimeUtc(path);
                if (stamp == _buildCacheStamp) return;
                _buildCacheStamp = stamp;
                MergeBuildOffsets();
            }
            catch (Exception)
            {
            }
        }

        private static FlagSnapshot Snap(FlagEntry entry)
        {
            return new FlagSnapshot
            {
                Name = entry == null ? string.Empty : (entry.Name ?? string.Empty),
                Value = entry == null ? string.Empty : (entry.Value ?? string.Empty),
                Type = entry == null ? FlagType.Text : entry.Type,
                Include = entry != null && entry.Include,
                Origin = entry == null ? "custom" : (entry.Origin ?? "custom")
            };
        }

        private static FlagSnapshot Snap(FlagSeed seed)
        {
            return new FlagSnapshot
            {
                Name = seed == null ? string.Empty : (seed.Name ?? string.Empty),
                Value = seed == null ? string.Empty : (seed.Value ?? string.Empty),
                Type = seed == null ? FlagType.Text : seed.Type,
                Include = seed != null && seed.Enabled,
                Origin = seed == null ? "custom" : (seed.Origin ?? "custom")
            };
        }

        private void CaptureSnapshot(Dictionary<string, FlagSnapshot> target)
        {
            target.Clear();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (entry == null || string.IsNullOrEmpty(entry.Name)) continue;
                target[entry.Name] = Snap(entry);
            }
        }

        private static void CaptureSnapshot(Dictionary<string, FlagSnapshot> target, IList<FlagSeed> seeds)
        {
            target.Clear();
            if (seeds == null) return;
            for (int i = 0; i < seeds.Count; i++)
            {
                FlagSeed seed = seeds[i];
                if (seed == null || string.IsNullOrEmpty(seed.Name)) continue;
                target[seed.Name] = Snap(seed);
            }
        }

        private static bool SameSnapshot(FlagSnapshot a, FlagSnapshot b)
        {
            if (a == null || b == null) return a == b;
            return string.Equals(a.Name ?? string.Empty, b.Name ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.Value ?? string.Empty, b.Value ?? string.Empty, StringComparison.Ordinal) &&
                   a.Type == b.Type &&
                   a.Include == b.Include;
        }

        public int PendingChangesCount()
        {
            Dictionary<string, FlagSnapshot> baseline = _appliedBase.Count > 0 ? _appliedBase : _sessionBase;
            int changes = 0;

            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (entry == null || string.IsNullOrEmpty(entry.Name)) continue;
                FlagSnapshot before;
                if (!baseline.TryGetValue(entry.Name, out before) || !SameSnapshot(before, Snap(entry)))
                    changes++;
            }

            foreach (KeyValuePair<string, FlagSnapshot> pair in baseline)
            {
                if (Find(pair.Key) == null) changes++;
            }

            string baselinePreset = _appliedBase.Count > 0 ? _appliedPreset : _sessionPreset;
            if (!string.Equals(ActivePreset ?? string.Empty, baselinePreset ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                changes++;

            return changes;
        }

        public void CaptureSessionBaseline()
        {
            CaptureSnapshot(_sessionBase);
            _sessionPreset = ActivePreset ?? string.Empty;
            if (_appliedBase.Count == 0)
            {
                CaptureSnapshot(_appliedBase);
                _appliedPreset = _sessionPreset;
            }
        }

        public void CaptureAppliedBaseline()
        {
            CaptureSnapshot(_appliedBase);
            _appliedPreset = ActivePreset ?? string.Empty;
        }

        public int RevertToSessionBaseline()
        {
            Loaded.Clear();
            foreach (KeyValuePair<string, FlagSnapshot> pair in _sessionBase)
            {
                FlagSnapshot snap = pair.Value;
                if (snap == null || string.IsNullOrEmpty(snap.Name)) continue;
                AddCore(snap.Name, snap.Value, snap.Type, snap.Origin, snap.Include, true);
            }

            ActivePreset = string.IsNullOrEmpty(_sessionPreset) ? null : _sessionPreset;
            ApplyValueLock();
            ForgetPresets();
            CaptureSnapshot(_appliedBase);
            _appliedPreset = ActivePreset ?? string.Empty;
            Save();
            Notify();
            return Loaded.Count;
        }

        public void MarkAppliedBaseline()
        {
            CaptureAppliedBaseline();
        }

        public bool IsPending(FlagEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Name)) return false;
            Dictionary<string, FlagSnapshot> baseline = _appliedBase.Count > 0 ? _appliedBase : _sessionBase;
            FlagSnapshot before;
            if (!baseline.TryGetValue(entry.Name, out before)) return true;
            return !SameSnapshot(before, Snap(entry));
        }

        public bool IsInSavedPresets(string name)
        {
            return PresetAllows(PresetFlagNames(), name);
        }

        public int PendingChangesTotal()
        {
            return PendingChangesCount();
        }

        public JObj ExportProfile()
        {
            JObj root = new JObj();
            root["kind"] = "brstrap-profile";
            root["version"] = (long)1;
            root["exportedAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            root["appVersion"] = BRStrap.AppIcon.Version;
            root["activePreset"] = ActivePreset ?? string.Empty;

            JObj settings = new JObj();
            settings["frameCap"] = (long)Settings.FrameCap;
            settings["autoReapply"] = Settings.AutoReapply;
            settings["intervalSeconds"] = (long)Settings.IntervalSeconds;
            settings["autoApplyOnLaunch"] = Settings.AutoApplyOnLaunch;
            settings["presetOnly"] = Settings.PresetOnly;
            settings["optimize"] = Settings.Optimize;
            settings["autoUpdateCheck"] = Settings.AutoUpdateCheck;
            settings["lightLogs"] = Settings.LightLogs;
            settings["glass"] = Settings.Glass;
            settings["discordPresence"] = Settings.DiscordPresence;
            settings["preferredVersion"] = Settings.PreferredVersion ?? string.Empty;
            settings["accentColor"] = Settings.AccentColor ?? string.Empty;
            settings["secondaryColor"] = Settings.SecondaryColor ?? string.Empty;
            settings["backgroundImage"] = Settings.BackgroundImage ?? string.Empty;
            settings["backgroundDim"] = (long)Settings.BackgroundDim;
            settings["windowLayout"] = Settings.WindowLayout ?? "horizontal";
            root["settings"] = settings;

            List<object> flags = new List<object>();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                JObj item = new JObj();
                item["name"] = entry.Name;
                item["value"] = entry.Value ?? string.Empty;
                item["type"] = Catalog.TypeName(entry.Type);
                item["enabled"] = entry.Include;
                item["origin"] = entry.Origin ?? "custom";
                flags.Add(item);
            }
            root["flags"] = flags;
            return root;
        }

        public int ImportProfile(string text, out string error)
        {
            error = null;
            JObj root;
            try
            {
                root = Json.ParseObject(text);
            }
            catch (FormatException ex)
            {
                error = "JSON invalido: " + ex.Message;
                return 0;
            }

            object settingsObj = root["settings"];
            JObj settings = settingsObj as JObj;
            object flagsObj = root["flags"];
            List<object> flagsList = flagsObj as List<object>;

            if (settings == null && flagsList == null)
            {
                error = "arquivo nao parece um perfil do BRStrap";
                return 0;
            }

            if (settings != null)
            {
                object cap = settings["frameCap"];
                if (cap is long)
                {
                    long value = (long)cap;
                    if (value >= 0 && value <= int.MaxValue) Settings.FrameCap = (int)value;
                }
                if (settings["autoReapply"] is bool) Settings.AutoReapply = (bool)settings["autoReapply"];
                if (settings["autoApplyOnLaunch"] is bool) Settings.AutoApplyOnLaunch = (bool)settings["autoApplyOnLaunch"];
                if (settings["presetOnly"] is bool) Settings.PresetOnly = (bool)settings["presetOnly"];
                if (settings["autoUpdateCheck"] is bool)
                    Settings.AutoUpdateCheck = (bool)settings["autoUpdateCheck"] && AppUpdater.AutoSyncEnabled;
                if (settings["lightLogs"] is bool) Settings.LightLogs = (bool)settings["lightLogs"];
                if (settings["glass"] is bool) Settings.Glass = (bool)settings["glass"];
                if (settings["discordPresence"] is bool) Settings.DiscordPresence = (bool)settings["discordPresence"];

                string preferred = settings["preferredVersion"] as string;
                if (preferred != null) Settings.PreferredVersion = preferred.Trim();
                string accent = settings["accentColor"] as string;
                if (accent != null) Settings.AccentColor = accent.Trim();
                string secondary = settings["secondaryColor"] as string;
                if (secondary != null) Settings.SecondaryColor = secondary.Trim();
                string bg = settings["backgroundImage"] as string;
                if (bg != null) Settings.BackgroundImage = bg.Trim();
                object dim = settings["backgroundDim"];
                if (dim is long)
                {
                    long value = (long)dim;
                    if (value >= 0 && value <= 90) Settings.BackgroundDim = (int)value;
                }
                string layout = settings["windowLayout"] as string;
                if (!string.IsNullOrEmpty(layout))
                {
                    layout = layout.Trim().ToLowerInvariant();
                    if (layout == "vertical" || layout == "horizontal") Settings.WindowLayout = layout;
                }
                object interval = settings["intervalSeconds"];
                if (interval is long)
                {
                    long value = (long)interval;
                    if (value >= 1 && value <= 60) Settings.IntervalSeconds = (int)value;
                }

                Settings.Save();
                RobloxClient.SetPreferred(Settings.PreferredVersion);
            }

            int imported = 0;
            if (flagsList != null)
            {
                Loaded.Clear();
                for (int i = 0; i < flagsList.Count; i++)
                {
                    JObj item = flagsList[i] as JObj;
                    if (item == null) continue;
                    string name = item["name"] as string;
                    if (string.IsNullOrEmpty(name)) continue;
                    string value = Library.ValueText(item["value"]);
                    FlagType type = Catalog.ParseType(item["type"] as string, name, value);
                    bool enabled = true;
                    if (item["enabled"] is bool) enabled = (bool)item["enabled"];
                    string origin = item["origin"] as string;
                    if (string.IsNullOrEmpty(origin)) origin = "import";
                    AddCore(name, value, type, origin, enabled, true);
                    imported++;
                }
            }

            string activePreset = root["activePreset"] as string;
            ActivePreset = string.IsNullOrEmpty(activePreset) ? null : activePreset.Trim();

            ApplyValueLock();
            ForgetPresets();
            Save();
            Notify();
            return imported;
        }

        public string BuildDiagnosticsText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("BRstrap Diagnostico");
            sb.AppendLine("Versao: " + BRStrap.AppIcon.Version);
            sb.AppendLine("Data/Hora: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Windows: " + Environment.OSVersion);

            ClientInstall install = RobloxClient.Newest();
            int running = RobloxClient.Running();
            sb.AppendLine("Roblox ativo: " + (install == null ? "nao encontrado" : ("version-" + install.Version)));
            sb.AppendLine("Roblox rodando: " + (running > 0 ? (running + " processo(s)") : (running == 0 ? "nao" : "desconhecido")));
            sb.AppendLine("Alvos ClientSettings: " + ClientSettings.Describe());

            sb.AppendLine("Catalogo: " + Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) +
                " flags (" + (Catalog.External ? "externo" : "embutido") + ")");
            if (!string.IsNullOrEmpty(Catalog.BuildScanVersion))
                sb.AppendLine("Scan build: " + Catalog.BuildScanVersion + " (" + Catalog.BuildScanCount + " entradas, " + Catalog.BuildScanUpdated + " atualizadas)");

            sb.AppendLine("Flags carregadas: " + Loaded.Count);
            sb.AppendLine("Flags marcadas: " + Included);
            sb.AppendLine("Preset ativo: " + (string.IsNullOrEmpty(ActivePreset) ? "(nenhum)" : ActivePreset));
            sb.AppendLine("Ultima aplicacao: " + (LastApplyText ?? "nunca"));
            sb.AppendLine("Mudancas pendentes: " + PendingChangesTotal());
            sb.AppendLine("FrameCap: " + Settings.FrameCap);
            sb.AppendLine("AutoReapply: " + (Settings.AutoReapply ? "on" : "off") + " (" + Settings.IntervalSeconds + "s)");
            sb.AppendLine("AutoApplyOnLaunch: " + (Settings.AutoApplyOnLaunch ? "on" : "off"));
            sb.AppendLine("PresetOnly: " + (Settings.PresetOnly ? "on" : "off"));
            sb.AppendLine("Glass: " + (Settings.Glass ? "on" : "off"));
            sb.AppendLine("DiscordPresence: " + (Settings.DiscordPresence ? "on" : "off"));

            sb.AppendLine();
            sb.AppendLine("Erros/avisos recentes:");
            int added = 0;
            for (int i = Logs.Count - 1; i >= 0 && added < 12; i--)
            {
                LogRow row = Logs[i];
                if (row == null) continue;
                if (row.Level != "WARN" && row.Level != "ERR" && row.Level != "ERROR") continue;
                string line = "[" + row.Time + "] " + row.Level + " " + (row.Text ?? string.Empty);
                sb.Insert(sb.Length, SanitizeDiagnostic(line));
                sb.AppendLine();
                added++;
            }
            if (added == 0) sb.AppendLine("(nenhum)");

            return sb.ToString();
        }

        private static string SanitizeDiagnostic(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string result = text;
            try
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(profile))
                    result = result.Replace(profile, "%USERPROFILE%");
                string local = ClientSettings.LocalAppData;
                if (!string.IsNullOrEmpty(local))
                    result = result.Replace(local, "%LOCALAPPDATA%");
            }
            catch (Exception)
            {
            }
            return result;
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
