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
                    case "texturas": return "texturas";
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
        private readonly HashSet<string> _memoryRecordedFlags =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _memoryRecordedPids = string.Empty;
        private HashSet<string> _presetFlags;
        private DateTime _presetFlagsAt = DateTime.MinValue;
        private readonly bool _persistLogs;
        private bool _setLoadFailed;
        private readonly ExecutorWatch _executorWatch;
        private bool _executorConfigured;

        // Burst schedule used after the client appears: 500/1000/2000/4000 ms,
        // then the configured reapply interval.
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
            _executorWatch = new ExecutorWatch(Log);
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

            // Texturas page: allowlisted texture, grass and sky options override
            // a manual flag with the same bare name while the option is active.
            // The performance mode below still wins when both touch the same
            // key, so Modo Desempenho always keeps its minimum-quality set.
            if (TextureFlags.HasOptions(Settings.TextureQuality, Settings.TextureNoGrass,
                    Settings.TextureGraySky))
            {
                JObj textures = new JObj();
                TextureFlags.ApplyFlags(textures, Settings.TextureQuality,
                    Settings.TextureNoGrass, Settings.TextureGraySky);
                foreach (KeyValuePair<string, object> pair in textures)
                {
                    if (!PresetAllows(allowed, pair.Key)) continue;
                    TextureFlags.SetValue(payload, pair.Key, pair.Value);
                }
            }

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

            // Texturas options sit between the performance set and the loaded
            // set: Modo Desempenho wins over them, and they win over a manual
            // flag with the same bare name while the option is active.
            if (TextureFlags.HasOptions(Settings.TextureQuality, Settings.TextureNoGrass,
                    Settings.TextureGraySky))
            {
                IList<FlagEntry> extra = TextureFlags.Entries(Settings.TextureQuality,
                    Settings.TextureNoGrass, Settings.TextureGraySky);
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
        // CLI injection.
        public IList<FlagEntry> InjectionEntries()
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
                Log("WARN", "modo presets: framerate cap está bloqueado; " +
                    "carregue um preset na página Presets");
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

        // Applies or removes the "modo desempenho" set. Turning it off must
        // rewrite the files even when nothing is left in the payload,
        // otherwise the old keys would stay in ClientAppSettings forever.
        public ApplyResult SetOptimize(bool on)
        {
            Settings.Optimize = on;
            Settings.Save();

            if (on) return Apply(true);

            // Rewrite the full active set, not an empty payload: an empty
            // payload becomes _lastPayload, and the watchdog would later run
            // ReleaseUnused against it and drop every other flag.
            ApplyResult result = ClientSettings.Apply(Payload(), true);
            SyncGlobalCap(true, true);
            Log("INFO", "Modo Desempenho desligado: flags removidas do ClientAppSettings" +
                " (na memória valem até o Roblox reiniciar)");
            return result;
        }

        // Saves and applies the Texturas page choices. Turning the last option
        // off must still rewrite ClientAppSettings, so it takes the direct file
        // path instead of Apply(), which would stop at an empty payload.
        public ApplyResult SetTextures(int quality, bool noGrass, bool graySky)
        {
            if (quality < TextureFlags.QualityOff || quality > TextureFlags.QualityMax)
                quality = TextureFlags.QualityOff;

            bool changed = Settings.TextureQuality != quality ||
                Settings.TextureNoGrass != noGrass ||
                Settings.TextureGraySky != graySky;
            if (!changed) return null;

            Settings.TextureQuality = quality;
            Settings.TextureNoGrass = noGrass;
            Settings.TextureGraySky = graySky;
            Settings.Save();

            if (!TextureFlags.HasOptions(quality, noGrass, graySky))
            {
                ApplyResult result = ClientSettings.Apply(Payload());
                Log("INFO", "Texturas: padrão do Roblox restaurado; flags removidas do " +
                    "ClientAppSettings (na memória valem até o Roblox reiniciar)");
                Notify();
                return result;
            }

            Log("INFO", "Texturas: " + TextureFlags.Describe(quality, noGrass, graySky));
            return Apply(false);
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
                Log("INFO", "injeção: " + payload.Count +
                    " flags marcadas · memória primeiro, arquivos depois");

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
                    Log("WARN", "memória: " + memory.Messages[i]);

                if (memory.ClientRunning)
                {
                    if (memory.Applied > 0)
                        Log("OK", "memória: " + memory.Applied + "/" + memory.Total +
                            " flags injetadas · " + memory.Clients + " cliente(s)" +
                            PidText(memory));

                    if (memory.Failed > 0 || memory.Missing > 0)
                        Log("WARN", "memória: " + memory.Failed + " falharam, " +
                            memory.Missing + " ausentes, " + memory.Skipped + " ignoradas" +
                            MissingText(memory));
                }
                else
                {
                    Log("INFO", "Roblox fechado: a injeção em memória entra quando o cliente abrir");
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
        // every injected flag gets the current date/time; later auto-reapply
        // ticks only refresh flags whose value actually changed or that were
        // newly injected, so the table shows meaningful dates and does not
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
                Log("WARN", "memória: histórico não salvo: " + ex.Message);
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
            AutoTickExecutorWatch();
        }

        // The watcher is configured on the first tick, not in the constructor:
        // the selftest creates AppState objects and must not read processes.
        // It is always on while the app is open: local, visible in the log, and
        // limited to this machine.
        private void AutoTickExecutorWatch()
        {
            if (!_executorConfigured)
            {
                _executorConfigured = true;
                _executorWatch.Configure(true, string.Empty);
            }
            _executorWatch.Tick();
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
                    _announceNextInjection = false;
                    MemoryRunning = false;
                    MemoryApplied = 0;
                    _lastMemorySignature = string.Empty;
                    _memoryRecordedFlags.Clear();
                    _memoryRecordedPids = string.Empty;
                    Log("INFO", "memória: Roblox fechou; injeção em memória pausada");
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
                Log("INFO", "memória: Roblox detectado; injeção sincronizada iniciada");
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

            if (_announceNextInjection && report.ClientRunning && report.Applied > 0)
            {
                _announceNextInjection = false;
                Action<MemoryReport> injected = MemoryInjected;
                if (injected != null) injected(report);
            }

            if (!report.ClientRunning)
            {
                Log("WARN", "memória: " + (report.Error ?? "cliente não acessível"));
                return;
            }

            for (int i = 0; i < report.Changes.Count; i++)
                Log("INFO", "valor alterado: " + report.Changes[i].Text);

            if (report.Applied > 0)
                Log("OK", "memória: " + report.Applied + "/" + report.Total +
                    " reaplicadas em " + report.Clients + " cliente(s)" + PidText(report));

            if (report.Failed > 0 || report.Missing > 0)
                Log("WARN", "memória: " + report.Failed + " falharam, " +
                    report.Missing + " ausentes" + MissingText(report));
        }

        public void Save()
        {
            if (_setLoadFailed && Loaded.Count == 0)
            {
                Log("WARN", "conjunto salvo ilegível: não sobrescrevi " + ClientSettings.SetPath);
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
                Log("WARN", "não salvou o conjunto: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("WARN", "não salvou o conjunto: " + ex.Message);
            }
            catch (System.Security.SecurityException ex)
            {
                Log("WARN", "não salvou o conjunto: " + ex.Message);
            }
        }

        public int LoadSaved()
        {
            bool failed;
            List<FlagSeed> saved = Library.LoadSetDetailed(ClientSettings.SetPath, out failed);
            _setLoadFailed = failed;
            if (failed)
                Log("WARN", "conjunto: não consegui ler " + ClientSettings.SetPath +
                    " (o arquivo não será sobrescrito)");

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
                Log("WARN", "preset vazio ou ilegível: " + name);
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
                Log("WARN", "não salvou o preset: " + ex.Message);
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("WARN", "não salvou o preset: " + ex.Message);
                return false;
            }
            catch (System.Security.SecurityException ex)
            {
                Log("WARN", "não salvou o preset: " + ex.Message);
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
