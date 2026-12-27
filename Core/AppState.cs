// Shared state: the loaded set, the log, and the apply path every view uses.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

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
                    case "catalogo": return Locale.L("catálogo", "catalog", "catálogo");
                    case "otimizacao": return Locale.L("otimização", "optimization", "optimización");
                    case "import": return Locale.L("importado", "imported", "importado");
                    case "custom": return Locale.L("personalizada", "custom", "personalizada");
                    case "framerate": return Locale.L("framecap", "framecap", "framecap");
                    case "painel": return Locale.L("painel", "panel", "panel");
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
        private DateTime _lastPriorityProbe = DateTime.MinValue;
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
        private bool _warnedPerMachine;
        private readonly ExecutorWatch _executorWatch;
        private bool _executorConfigured;
        private string _autoUpdateGuardSignature = string.Empty;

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
            _executorWatch = new ExecutorWatch(Log);
            RobloxClient.SetPreferred(settings.PreferredVersion);
            string preset = string.IsNullOrEmpty(settings.ActivePreset) ? null : settings.ActivePreset;
            if (preset != null && !File.Exists(Library.PresetPath(preset)))
            {
                // The preset was deleted outside the app: do not keep a stale name.
                preset = null;
                settings.ActivePreset = string.Empty;
            }
            ActivePreset = preset;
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
                    Log("WARN", Locale.L(
                        "modo presets: alteração de flags está bloqueada; carregue um preset na página Presets",
                        "preset mode: changing flags is locked; load a preset on the Presets page",
                        "modo presets: cambiar flags está bloqueado; carga un preset en la página Presets"));
                    return Loaded[i];
                }

                Log("WARN", Locale.L(
                    "modo presets: adicionar flags está bloqueado; carregue um preset na página Presets",
                    "preset mode: adding flags is locked; load a preset on the Presets page",
                    "modo presets: agregar flags está bloqueado; carga un preset en la página Presets"));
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
            Settings.ActivePreset = string.Empty;
            Settings.Save();
            Notify();
        }

        // Called when the active preset file is deleted.
        public void ForgetActivePreset()
        {
            ActivePreset = null;
            Settings.ActivePreset = string.Empty;
            Settings.Save();
        }

        public JObj Payload()
        {
            HashSet<string> allowed = Settings.PresetOnly ? PresetFlagNames() : null;

            // BR adicionais (preset mode only): overlays on top of the active
            // preset. They are resolved first so a loaded preset flag with the
            // same bare name (whatever its prefix) never leaks a second key
            // into the payload next to the extra's value.
            IList<FlagEntry> brExtraOverlay = Settings.PresetOnly
                ? BrExtras.OverlayEntries(Settings)
                : new List<FlagEntry>();
            HashSet<string> brExtraBare = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < brExtraOverlay.Count; i++)
            {
                string name = brExtraOverlay[i].Name;
                if (!string.IsNullOrEmpty(name))
                    brExtraBare.Add(MemoryEngine.StripPrefix(name));
            }

            JObj payload = new JObj();
            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (!entry.Include) continue;
                if (!PresetAllows(allowed, entry.Name)) continue;
                if (brExtraBare.Contains(MemoryEngine.StripPrefix(entry.Name))) continue;
                payload[entry.Name] = entry.Info.Value(entry.Value, entry.Type);
            }

            for (int i = 0; i < brExtraOverlay.Count; i++)
            {
                FlagEntry entry = brExtraOverlay[i];
                if (string.IsNullOrEmpty(entry.Name)) continue;
                payload[entry.Name] = entry.Info.Value(entry.Value, entry.Type);
            }

            // Always write a prefixed key, because Roblox ignores a bare
            // TaskSchedulerTargetFps in ClientAppSettings.
            if (payload.Has("TaskSchedulerTargetFps") &&
                !payload.Has("DFIntTaskSchedulerTargetFps") &&
                !payload.Has("FIntTaskSchedulerTargetFps"))
                payload["DFIntTaskSchedulerTargetFps"] = payload["TaskSchedulerTargetFps"];

            // Frame cap above 0: caps up to 240 keep DFIntTaskSchedulerTargetFps
            // at 0 and come from GlobalBasicSettings (FramerateCap); above that
            // the overlay writes the cap itself into the scheduler flag.
            if (CapOverlayActive())
                GlobalSettings.ApplyFlags(payload, Settings.FrameCap);

            return payload;
        }

        // The frame cap is independent from preset mode: it is a user
        // setting on Home, not a FastFlag, so its overlay always enters the
        // payload and memory while FrameCap > 0.
        private bool CapOverlayActive()
        {
            return Settings.FrameCap > 0;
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

        // Caps up to 240 keep the scheduler flag at the client default (0) and
        // use the XML/in-game cap; above 240 the scheduler flag carries the cap
        // itself. The old policy/clamp flags are not part of this client and
        // are no longer written.
        private IList<FlagEntry> FpsOverlayEntries()
        {
            List<FlagEntry> list = new List<FlagEntry>();
            list.Add(FpsFlag(GlobalSettings.TargetFpsFlag,
                GlobalSettings.SchedulerCapValue(Settings.FrameCap).ToString(CultureInfo.InvariantCulture),
                FlagType.Number));
            return list;
        }

        // The frame cap is also a memory target even when the user never added
        // the flag to the visible set. The forced entry goes first because
        // MemoryEngine.Prepare keeps the first entry of each bare flag name; any
        // marked TaskSchedulerTargetFps entry is dropped so the Home framecap
        // (including 0 = client default) stays in charge of the FPS limit.
        private IList<FlagEntry> MemoryEntries()
        {
            HashSet<string> allowed = Settings.PresetOnly ? PresetFlagNames() : null;

            List<FlagEntry> list = new List<FlagEntry>();
            HashSet<string> forced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (CapOverlayActive())
            {
                IList<FlagEntry> overlay = FpsOverlayEntries();
                for (int i = 0; i < overlay.Count; i++)
                {
                    list.Add(overlay[i]);
                    forced.Add(MemoryEngine.StripPrefix(overlay[i].Name));
                }
            }

            // BR adicionais ride ahead of the loaded preset entries so an
            // option that shares a flag name (e.g. max cloud asset dimension)
            // wins in memory as well.
            if (Settings.PresetOnly)
            {
                IList<FlagEntry> brExtraOverlay = BrExtras.OverlayEntries(Settings);
                for (int i = 0; i < brExtraOverlay.Count; i++)
                {
                    FlagEntry extra = brExtraOverlay[i];
                    string bare = MemoryEngine.StripPrefix(extra.Name);
                    if (forced.Contains(bare)) continue;
                    list.Add(extra);
                    forced.Add(bare);
                }
            }

            for (int i = 0; i < Loaded.Count; i++)
            {
                FlagEntry entry = Loaded[i];
                if (!PresetAllows(allowed, entry.Name)) continue;
                if (forced.Contains(MemoryEngine.StripPrefix(entry.Name))) continue;
                // Same FPS keys the payload overlay drops: they are retired
                // names that collide with real scheduler/display flags.
                if (GlobalSettings.IsObsoleteExistingKey(entry.Name)) continue;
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
                    if (string.IsNullOrEmpty(name) || !seeds[j].Enabled) continue;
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
        // GlobalBasicSettings in one pass. The framecap stays available even
        // in preset mode. The old synthetic TaskSchedulerTargetFps entry is
        // obsolete: the engine clamps it to 240, so the cap now lives in
        // GlobalBasicSettings and the flag is forced to 0 by the overlay.
        public ApplyResult SetFrameCap(int cap)
        {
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

            return Apply();
        }

        // Turns the non-flag "Modo Desempenho" on/off. The mode itself adds no
        // FastFlags: applying on/off only rewrites the user's own flags (plus
        // the framecap overlay) and the Roblox settings file / OS tweaks.
        // Turning it off must still rewrite the files even when nothing is
        // left in the payload so keys written this session are released.
        public ApplyResult SetOptimize(bool on)
        {
            Settings.Optimize = on;
            Settings.Save();

            if (on)
            {
                Log("OK", Locale.L(
                    "Modo Desempenho LIGADO: qualidade gráfica no mínimo e janela do Roblox em tela cheia sem bordas ou em baixa resolução ampliada para cobrir a tela inteira (o Windows não muda de resolução) + prioridade alta sem EcoQoS, timer do Windows em 1 ms, plano de energia, GPU dedicada, Game Mode ligado; DVR/Game Bar desligados e BRStrap aliviado em segundo plano — sem FastFlags",
                    "Performance Mode ON: graphics quality at minimum and the Roblox window in borderless fullscreen or low resolution scaled up to cover the whole screen (Windows resolution unchanged) + high priority without EcoQoS, 1 ms Windows timer, power plan, dedicated GPU, Game Mode on; DVR/Game Bar off and BRStrap trimmed in the background — no FastFlags",
                    "Modo Rendimiento ACTIVADO: calidad gráfica al mínimo y ventana de Roblox en pantalla completa sin bordes o en baja resolución ampliada para cubrir toda la pantalla (Windows no cambia la resolución) + prioridad alta sin EcoQoS, temporizador de Windows en 1 ms, plan de energía, GPU dedicada, Game Mode activado; DVR/Game Bar desactivados y BRStrap aligerado en segundo plano — sin FastFlags"));
                ApplyResult result = Apply();
                // Roblox-only: borderless fullscreen or low-res window in
                // PerformanceDisplay; the desktop resolution stays as it is.
                RecoverPerformanceDisplay();
                PerformanceDisplay.SetEnabled(true, true, Settings.RobloxLowRes,
                    Settings.RobloxLowResResolution);
                PerformanceDisplay.DrainLogs(Log);
                // Cleanup legacy Roblox-window-only mode if it was active.
                try { string _m; RobloxClient.ApplyPerformanceWindowMode(false, 800, 600, out _m); } catch (Exception) { }
                ApplyRobloxPriorityBoost(true, true);
                ApplySystemTweaks(true, true);
                return result;
            }

            // Disable path: always restore system/client side effects even if a
            // file rewrite fails, otherwise the user gets stuck in perf mode.
            ApplyResult resultOff = null;
            try { resultOff = ClientSettings.Apply(Payload()); }
            catch (Exception ex) { Log("WARN", Locale.L("desempenho: falha ao reaplicar flags: ", "performance: failed to reapply flags: ", "rendimiento: error al reaplicar flags: ") + ex.Message); }

            try { SyncGlobalCap(true, true); }
            catch (Exception ex) { Log("WARN", Locale.L("desempenho: cap global: ", "performance: global cap: ", "rendimiento: límite global: ") + ex.Message); }

            // Stop the Roblox-only window watcher and force the window restore
            // on explicit OFF, even if backup metadata is missing.
            PerformanceDisplay.SetEnabled(false, true, false);
            PerformanceDisplay.DrainLogs(Log);
            try { string _m; RobloxClient.ApplyPerformanceWindowMode(false, 800, 600, out _m); } catch (Exception) { }
            ApplyRobloxPriorityBoost(false, true);
            ApplySystemTweaks(false, true);
            Log("INFO", Locale.L(
                "Modo Desempenho desligado: configurações do Roblox e ajustes do Windows restaurados (o Modo Desempenho não mexe em flags)",
                "Performance Mode off: Roblox settings and Windows tweaks restored (Performance Mode does not touch flags)",
                "Modo Rendimiento desactivado: configuración de Roblox y ajustes de Windows restaurados (el Modo Rendimiento no toca flags)"));
            Notify();
            return resultOff;
        }

        // Toggles the Roblox-only low-resolution window while Modo Desempenho
        // is on. The Windows desktop resolution is never changed.
        public void SetRobloxLowRes(bool on)
        {
            Settings.RobloxLowRes = on;
            Settings.Save();
            if (Settings.Optimize)
            {
                PerformanceDisplay.SetEnabled(true, true, Settings.RobloxLowRes,
                    Settings.RobloxLowResResolution);
                PerformanceDisplay.DrainLogs(Log);
            }
            Notify();
        }

        // Resolution used only inside the low-res Roblox window while
        // RobloxLowRes is on ("auto" or "WIDTHxHEIGHT"); switching applies
        // on the next tick without changing the Windows display mode.
        public void SetRobloxLowResResolution(string resolution)
        {
            string normalized = PerformanceDisplay.NormalizeResolution(resolution);
            if (Settings.RobloxLowResResolution == normalized) return;
            Settings.RobloxLowResResolution = normalized;
            Settings.Save();
            if (Settings.Optimize)
            {
                PerformanceDisplay.SetEnabled(true, true, Settings.RobloxLowRes,
                    Settings.RobloxLowResResolution);
                PerformanceDisplay.DrainLogs(Log);
            }
            Notify();
        }

        // Power plan, GPU preference and Game DVR (see SystemTweaks). Applied
        // while Modo Desempenho is on and the app is open; restored on OFF and
        // on every exit path.
        public void ApplySystemTweaks(bool enable, bool announce)
        {
            try
            {
                List<string> notes = enable ? SystemTweaks.Apply() : SystemTweaks.Restore();
                if (!announce) return;
                for (int i = 0; i < notes.Count; i++)
                {
                    string note = notes[i];
                    bool problem = note.StartsWith("não foi", StringComparison.OrdinalIgnoreCase) ||
                        note.StartsWith("could not", StringComparison.OrdinalIgnoreCase) ||
                        note.StartsWith("no se pudo", StringComparison.OrdinalIgnoreCase) ||
                        note.IndexOf("não foi possível", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        note.IndexOf("could not", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        note.IndexOf("no se pudo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        note.IndexOf("falha", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        note.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        note.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0;
                    Log(problem ? "WARN" : "INFO", note);
                }
            }
            catch (Exception ex)
            {
                if (announce) Log("WARN", Locale.L("sistema: ", "system: ", "sistema: ") + ex.Message);
            }
        }

        // Crash/forced-close recovery for the display mode: if a low-resolution
        // backup was left behind (Roblox crash, BRStrap killed), put the desktop
        // back to the original mode without forcing a reset when nothing is left.
        public void RecoverPerformanceDisplay()
        {
            try
            {
                if (!DisplayMode.HasBackup()) return;
                string message;
                DisplayMode.Restore(false, out message);
                if (!string.IsNullOrEmpty(message)) Log("INFO", Locale.L("resolução: ", "resolution: ", "resolución: ") + message);
            }
            catch (Exception ex)
            {
                Log("WARN", Locale.L("resolução: ", "resolution: ", "resolución: ") + ex.Message);
            }
        }

        // Legacy Roblox-only window mode (kept for recovery/compat). Not used by perf mode.
        public void ApplyRobloxWindowPerformanceMode(bool enable, bool announce)
        {
            try
            {
                string message;
                int changed = RobloxClient.ApplyPerformanceWindowMode(enable, 800, 600, out message);
                if (announce && !string.IsNullOrEmpty(message))
                {
                    string level = message.StartsWith("falha", StringComparison.OrdinalIgnoreCase) ? "WARN" : "INFO";
                    Log(level, Locale.L("roblox janela: ", "roblox window: ", "ventana Roblox: ") + message);
                }
                else if (announce && changed > 0)
                {
                    if (enable)
                        Log("INFO", string.Format(Locale.L(
                            "roblox janela: 800x600 aplicada em {0} janela(s)",
                            "roblox window: 800x600 applied to {0} window(s)",
                            "ventana Roblox: 800x600 aplicada en {0} ventana(s)"), changed));
                    else
                        Log("INFO", string.Format(Locale.L(
                            "roblox janela: restaurada em {0} janela(s)",
                            "roblox window: restored on {0} window(s)",
                            "ventana Roblox: restaurada en {0} ventana(s)"), changed));
                }
            }
            catch (Exception ex)
            {
                if (announce) Log("WARN", Locale.L("roblox janela: ", "roblox window: ", "ventana Roblox: ") + ex.Message);
            }
        }

        // Non-flag FPS help: bump the priority of the Roblox game process
        // while performance mode is on (the tray-only helper process is left
        // at Idle). Reversible: Normal is restored on disable/close. Returns
        // the number of processes changed.
        public int ApplyRobloxPriorityBoost(bool enable, bool announce)
        {
            int changed = 0;
            try
            {
                string error;
                changed = RobloxClient.SetPriorityBoost(enable, out error);
                if (!string.IsNullOrEmpty(error) && announce)
                    Log("WARN", Locale.L("prioridade Roblox: ", "Roblox priority: ", "prioridad Roblox: ") + error);

                // 1 ms Windows timer while the boosted game is running: reduces
                // sleep/timeout quantization (frame pacing, input polling) without
                // touching any game flag. Released on disable/game close/exit.
                if (enable)
                {
                    if (!RobloxClient.HighResolutionTimerActive &&
                        (changed > 0 || RobloxClient.GameRunning() > 0))
                    {
                        bool held = RobloxClient.SetHighResolutionTimer(true);
                        if (held && announce)
                            Log("INFO", Locale.L(
                                "energia: timer do Windows em 1 ms (menos atraso de quadro/entrada)",
                                "power: Windows timer at 1 ms (lower frame/input latency)",
                                "energía: temporizador de Windows en 1 ms (menor latencia de cuadro/entrada)"));
                    }
                }
                else if (RobloxClient.HighResolutionTimerActive)
                {
                    RobloxClient.SetHighResolutionTimer(false);
                    if (announce)
                        Log("INFO", Locale.L(
                            "energia: timer do Windows restaurado (padrão do sistema)",
                            "power: Windows timer restored (system default)",
                            "energía: temporizador de Windows restaurado (predeterminado del sistema)"));
                }

                if (announce && changed > 0)
                {
                    string message = enable
                        ? string.Format(Locale.L(
                            "prioridade Roblox: alta e EcoQoS desligado em {0} processo(s)",
                            "Roblox priority: High and EcoQoS off on {0} process(es)",
                            "prioridad Roblox: Alta y EcoQoS desactivado en {0} proceso(s)"), changed)
                        : string.Format(Locale.L(
                            "prioridade Roblox: Normal e EcoQoS padrão em {0} processo(s)",
                            "Roblox priority: Normal and EcoQoS default on {0} process(es)",
                            "prioridad Roblox: Normal y EcoQoS predeterminado en {0} proceso(s)"), changed);
                    Log("INFO", message);
                }
            }
            catch (Exception ex)
            {
                if (announce) Log("WARN", Locale.L("prioridade Roblox: ", "Roblox priority: ", "prioridad Roblox: ") + ex.Message);
            }
            return changed;
        }

        // Keeps GlobalBasicSettings_13.xml in sync with the stored cap. force is
        // used by explicit applies (even with Roblox open, so a restart picks it
        // up); the watchdog calls it with force=false and only writes while the
        // client is closed, fixing what Roblox wrote back on exit.
        private bool SyncGlobalCap(bool force, bool announce)
        {
            List<string> errors = new List<string>();
            int running = force ? RobloxClient.GameRunning() : 0;
            bool changed = GlobalSettings.Sync(Settings.FrameCap, Settings.Optimize, force, errors);

            if (announce)
            {
                if (changed)
                {
                    if (Settings.FrameCap > 0 || Settings.Optimize)
                        Log("INFO", "GlobalBasicSettings: FramerateCap=" + Settings.FrameCap +
                            (Settings.Optimize ? Locale.L(" · qualidade gráfica no mínimo", " · graphics quality at minimum", " · calidad gráfica al mínimo") : string.Empty) +
                            (running > 0 ? Locale.L(" · reinicie o Roblox para aplicar", " · restart Roblox to apply", " · reinicia Roblox para aplicar") : string.Empty));
                    else
                        Log("INFO", Locale.L("GlobalBasicSettings restaurado (FramerateCap e qualidade originais)", "GlobalBasicSettings restored (original FramerateCap and quality)", "GlobalBasicSettings restaurado (FramerateCap y calidad originales)") +
                            (running > 0 ? Locale.L(" · reinicie o Roblox para voltar ao limite original", " · restart Roblox to return to the original cap", " · reinicia Roblox para volver al límite original") : string.Empty));
                }

                for (int i = 0; i < errors.Count; i++)
                    Log("WARN", Locale.L("framerate cap: ", "framerate cap: ", "límite de FPS: ") + errors[i]);
            }

            return changed;
        }

        public ApplyResult Apply()
        {
            SyncGlobalCap(true, true);

            JObj payload = Payload();
            if (payload.Count == 0)
            {
                // Nothing selected: rewrite the files anyway so flags from a
                // previous apply do not stay in ClientAppSettings forever.
                if (Settings.PresetOnly)
                    Log("WARN", Locale.L(
                        "modo presets: nenhuma flag marcada existe nos presets salvos",
                        "preset mode: no marked flag exists in the saved presets",
                        "modo presets: ninguna flag marcada existe en los presets guardados"));
                else
                    Log("WARN", Locale.L(
                        "nada selecionado e framerate cap em 0: removendo as flags dos arquivos",
                        "nothing selected and framerate cap is 0: removing flags from the files",
                        "nada seleccionado y límite de FPS en 0: eliminando las flags de los archivos"));

                ApplyResult cleared = ClientSettings.Apply(payload);
                for (int i = 0; i < cleared.Errors.Count; i++) Log("WARN", cleared.Errors[i]);

                MemoryRunning = RobloxClient.GameRunning() > 0;
                MemoryApplied = 0;
                MemoryTotal = 0;
                AppliedCount = 0;
                LastApplyText = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                _lastRunning = RobloxClient.GameRunning();
                _lastMemorySweep = DateTime.UtcNow;
                _lastMemorySignature = string.Empty;
                Save();
                MarkAppliedBaseline();
                Notify();
                return cleared;
            }

            if (Settings.PresetOnly)
            {
                int marked = 0;
                for (int i = 0; i < Loaded.Count; i++)
                    if (Loaded[i].Include) marked++;

                // The framecap overlay and the BR adicionais are not marked
                // flags, so count the marked ones directly against the preset
                // allow-list instead of subtracting overlay keys from payload.
                HashSet<string> presetAllowed = PresetFlagNames();
                int allowedMarked = 0;
                for (int i = 0; i < Loaded.Count; i++)
                {
                    FlagEntry entry = Loaded[i];
                    if (entry.Include && PresetAllows(presetAllowed, entry.Name))
                        allowedMarked++;
                }
                if (allowedMarked < marked)
                    Log("INFO", Locale.L("modo presets: ", "preset mode: ", "modo presets: ") +
                        allowedMarked + Locale.L(" de ", " of ", " de ") + marked +
                        Locale.L(" flags marcadas permitidas", " marked flags allowed", " flags marcadas permitidas"));
            }

            Log("INFO", Locale.L("aplicação: ", "applying: ", "aplicación: ") + payload.Count +
                Locale.L(" flags marcadas · memória primeiro, arquivos depois",
                    " marked flags · memory first, files after",
                    " flags marcadas · memoria primero, archivos después"));

            // Memory first: the running client sees the values now; the file
            // covers the next launch.
            MemoryReport memory = MemoryEngine.Apply(MemoryEntries(), true);
            ApplyMemoryCounters(memory);
            RecordMemoryFlags(memory, true);

            List<FlagChange> changes = new List<FlagChange>();
            HashSet<string> changedNames = new HashSet<string>(StringComparer.Ordinal);
            AddChanges(changes, changedNames, memory.Changes);

            _lastRunning = RobloxClient.GameRunning();
            _lastMemorySweep = DateTime.UtcNow;
            _lastMemorySignature = string.Empty;

            for (int i = 0; i < memory.Messages.Count; i++)
                Log("WARN", Locale.L("memória: ", "memory: ", "memoria: ") + memory.Messages[i]);

            if (memory.ClientRunning)
            {
                if (memory.Applied > 0)
                    Log("OK", Locale.L("memória: ", "memory: ", "memoria: ") + memory.Applied + "/" + memory.Total +
                        Locale.L(" flags aplicadas · ", " flags applied · ", " flags aplicadas · ") +
                        memory.Clients + Locale.L(" cliente(s)", " client(s)", " cliente(s)") +
                        PidText(memory));

                if (memory.Failed > 0 || memory.Missing > 0)
                    Log("WARN", Locale.L("memória: ", "memory: ", "memoria: ") + memory.Failed +
                        Locale.L(" falharam, ", " failed, ", " fallaron, ") +
                        memory.Missing + Locale.L(" ausentes, ", " missing, ", " ausentes, ") +
                        memory.Skipped + Locale.L(" ignoradas", " skipped", " ignoradas") +
                        MissingText(memory));
            }
            else
            {
                Log("INFO", Locale.L(
                    "Roblox fechado: a aplicação em memória entra quando o cliente abrir",
                    "Roblox closed: the memory apply will kick in when the client opens",
                    "Roblox cerrado: la aplicación en memoria entrará cuando el cliente se abra"));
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

            if (!_warnedPerMachine && !ClientSettings.IsElevated() &&
                ClientSettings.ActiveBuildIsPerMachine())
            {
                _warnedPerMachine = true;
                Log("WARN", Locale.L(
                    "Roblox ativo está instalado para todos os usuários (Program Files): " +
                        "as flags em arquivo só entram executando o BRstrap como administrador; " +
                        "em memória continuam sendo aplicadas.",
                    "Active Roblox is installed for all users (Program Files): file flags " +
                        "only land when BRstrap runs as administrator; memory flags still apply.",
                    "El Roblox activo está instalado para todos los usuarios (Program Files): " +
                        "las flags en archivo solo entran ejecutando BRstrap como administrador; " +
                        "en memoria se siguen aplicando."));
            }

            for (int i = 0; i < changes.Count; i++)
                Log("INFO", Locale.L("valor alterado: ", "changed value: ", "valor cambiado: ") + changes[i].Text);

            if (result.BackupFolder.Length > 0)
                Log("INFO", Locale.L("backup: ", "backup: ", "copia: ") + result.BackupFolder);
            for (int i = 0; i < result.Written.Count; i++)
                Log("INFO", Locale.L("arquivo: ", "file: ", "archivo: ") + result.Written[i]);

            if (result.Ok)
                Log("OK", Locale.L("Aplicadas ", "Applied ", "Aplicadas ") + payload.Count +
                    Locale.L(" flags em ", " flags to ", " flags en ") + result.Files +
                    Locale.L(" arquivo(s)", " file(s)", " archivo(s)"));
            else
                Log("WARN", Locale.L("Aplicadas com ", "Applied with ", "Aplicadas con ") +
                    result.Errors.Count + Locale.L(" erro(s)", " error(s)", " error(s)"));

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
                Log("WARN", Locale.L("memória: histórico não salvo: ", "memory: history not saved: ", "memoria: historial no guardado: ") + ex.Message);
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

            StringBuilder text = new StringBuilder(Locale.L(" · ausentes: ", " · missing: ", " · faltantes: "));
            for (int i = 0; i < report.MissingNames.Count && i < 4; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(report.MissingNames[i]);
            }
            if (report.MissingNames.Count > 4) text.Append("...");
            return text.ToString();
        }

        // Roblox checks for RobloxPlayerInstaller.exe in its own version folder
        // at launch and auto-updates when it finds one. BRstrap parks that file
        // (RobloxClient.BlockAutoUpdates) so the installed build keeps running
        // and the update only happens when the user clicks the dashboard
        // banner. Runs at startup, when a new build folder appears and before
        // every launch. The signature keeps the periodic tick from touching
        // the filesystem after the first pass.
        public void EnsureRobloxAutoUpdateBlocked()
        {
            string signature = AutoUpdateGuardSignature();
            if (signature.Length == 0 ||
                string.Equals(signature, _autoUpdateGuardSignature, StringComparison.Ordinal))
                return;
            _autoUpdateGuardSignature = signature;

            List<string> errors = new List<string>();
            int blocked = RobloxClient.BlockAutoUpdates(errors);
            if (blocked > 0)
                Log("OK", Locale.L(
                    "atualização automática do Roblox desativada em ",
                    "Roblox auto-update disabled in ",
                    "actualización automática de Roblox desactivada en ") + blocked +
                    Locale.L(" instalação(ões); o banner do BRstrap cuida da atualização",
                        " installation(s); the BRstrap banner handles updates",
                        " instalación(es); el banner de BRstrap gestiona las actualizaciones"));
            for (int i = 0; i < errors.Count; i++)
                Log("WARN", Locale.L(
                    "atualização automática do Roblox: ",
                    "Roblox auto-update: ",
                    "actualización automática de Roblox: ") + errors[i]);
            _autoUpdateGuardSignature = AutoUpdateGuardSignature();
        }

        private static string AutoUpdateGuardSignature()
        {
            try
            {
                List<ClientInstall> installs = RobloxClient.Installs();
                if (installs.Count == 0) return string.Empty;
                StringBuilder signature = new StringBuilder();
                for (int i = 0; i < installs.Count; i++)
                {
                    signature.Append(installs[i].Folder);
                    signature.Append(File.Exists(Path.Combine(installs[i].Folder,
                        RobloxClient.UpdaterFileName)) ? '1' : '0');
                    signature.Append('|');
                }
                return signature.ToString();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        public void AutoTick()
        {
            _autoTickCount++;
            if ((_autoTickCount % 8) == 5) EnsureRobloxAutoUpdateBlocked();
            if ((_autoTickCount % 4) == 1) AutoTickFiles();
            AutoTickMemory();
            if ((_autoTickCount % 2) == 1) AutoTickExecutorWatch();
            if ((_autoTickCount % 20) == 3) AutoTickBuildOffsets();
        }

        // The executor monitor runs on its own cadence (every ~1 s) and is
        // always on; alerts only fire while a Roblox player process is open.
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
                Log("OK", string.Format(Locale.L(
                    "Reaplicado ({0}) em {1} arquivo(s)",
                    "Reapplied ({0}) to {1} file(s)",
                    "Reaplicado ({0}) en {1} archivo(s)"), reason, result.Files));
                for (int i = 0; i < result.Changes.Count; i++)
                    Log("INFO", Locale.L("valor alterado: ", "changed value: ", "valor cambiado: ") + result.Changes[i].Text);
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

            // Only the game window counts: the launch-to-tray helper process
            // stays alive after the player closes and must not keep this loop
            // busy (reapply every second, mode tweaks, timer held).
            int running = RobloxClient.GameRunning();
            DateTime now = DateTime.UtcNow;
            bool appeared = running > 0 && _lastRunning == 0;
            bool closed = running <= 0 && _lastRunning > 0;
            _lastRunning = running;

            // Modo Desempenho tweaks only stay on while a Roblox client is
            // open; they come back when it closes or BRStrap exits.
            if (Settings.Optimize)
            {
                if (running > 0)
                {
                    PerformanceDisplay.SetEnabled(true, false, Settings.RobloxLowRes,
                        Settings.RobloxLowResResolution);
                    // The game window shows up a bit after the process
                    // (loading screen, launch to tray). Probe every second
                    // (the timer ticks at 500 ms) while Roblox is open; the
                    // tray-only helper process stays at Idle. SetPriorityBoost
                    // skips processes already at High, so this is cheap when
                    // idle.
                    if ((now - _lastPriorityProbe).TotalSeconds >= 1)
                    {
                        _lastPriorityProbe = now;
                        int boosted = ApplyRobloxPriorityBoost(true, false);
                        if (boosted > 0)
                            Log("INFO", string.Format(Locale.L(
                                "prioridade Roblox: alta e EcoQoS desligado em {0} processo(s)",
                                "Roblox priority: High and EcoQoS off on {0} process(es)",
                                "prioridad Roblox: Alta y EcoQoS desactivado en {0} proceso(s)"), boosted));
                    }
                    if (appeared) ApplySystemTweaks(true, true);
                }
                else if (closed)
                {
                    PerformanceDisplay.SetEnabled(false, false, false);
                    ApplyRobloxPriorityBoost(false, false);
                    ApplySystemTweaks(false, false);
                }
                else if (DisplayMode.HasBackup() && !PerformanceDisplay.IsEnabled)
                {
                    // Crash/forced-close recovery with the client still closed.
                    RecoverPerformanceDisplay();
                }
            }
            PerformanceDisplay.DrainLogs(Log);

            if (closed)
            {
                bool wasActive = MemoryRunning || MemoryApplied > 0;
                _burstPass = 0;
                _announceNextApply = false;
                MemoryRunning = false;
                MemoryApplied = 0;
                _lastMemorySignature = string.Empty;
                _memoryRecordedFlags.Clear();
                _memoryRecordedPids = string.Empty;
                if (wasActive)
                    Log("INFO", Locale.L(
                        "memória: Roblox fechou; aplicação em memória pausada",
                        "memory: Roblox closed; memory apply paused",
                        "memoria: Roblox se cerró; aplicación en memoria pausada"));
                Notify();
            }

            if (entries.Count == 0 || running <= 0) return;

            if (appeared)
            {
                _clientSeen = now;
                _burstPass = 0;
                _announceNextApply = true;
                _lastMemorySweep = DateTime.MinValue;
                Log("INFO", Locale.L(
                    "memória: Roblox detectado; aplicação sincronizada iniciada",
                    "memory: Roblox detected; synced apply started",
                    "memoria: Roblox detectado; aplicación sincronizada iniciada"));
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

            LogMemoryReport(report);
        }

        private void LogMemoryReport(MemoryReport report)
        {
            if (report == null) return;
            if (!report.ClientRunning)
            {
                Log("WARN", Locale.L("memória: ", "memory: ", "memoria: ") +
                    (report.Error ?? Locale.L("cliente não acessível", "client not accessible", "cliente no accesible")));
                return;
            }

            for (int i = 0; i < report.Changes.Count; i++)
                Log("INFO", Locale.L("valor alterado: ", "changed value: ", "valor cambiado: ") + report.Changes[i].Text);

            if (report.Applied > 0)
                Log("OK", Locale.L("memória: ", "memory: ", "memoria: ") + report.Applied + "/" + report.Total +
                    Locale.L(" reaplicadas em ", " reapplied to ", " reaplicadas en ") +
                    report.Clients + Locale.L(" cliente(s)", " client(s)", " cliente(s)") + PidText(report));

            if (report.Failed > 0 || report.Missing > 0)
                Log("WARN", Locale.L("memória: ", "memory: ", "memoria: ") + report.Failed +
                    Locale.L(" falharam, ", " failed, ", " fallaron, ") +
                    report.Missing + Locale.L(" ausentes", " missing", " ausentes") + MissingText(report));
        }

        public void Save()
        {
            if (_setLoadFailed && Loaded.Count == 0)
            {
                Log("WARN", Locale.L(
                    "conjunto salvo ilegível: não sobrescrevi ",
                    "saved set unreadable: did not overwrite ",
                    "conjunto guardado ilegible: no sobrescribí ") + ClientSettings.SetPath);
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
                Log("WARN", Locale.L("não salvou o conjunto: ", "could not save the set: ", "no se pudo guardar el conjunto: ") + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("WARN", Locale.L("não salvou o conjunto: ", "could not save the set: ", "no se pudo guardar el conjunto: ") + ex.Message);
            }
            catch (System.Security.SecurityException ex)
            {
                Log("WARN", Locale.L("não salvou o conjunto: ", "could not save the set: ", "no se pudo guardar el conjunto: ") + ex.Message);
            }
        }

        public int LoadSaved()
        {
            bool failed;
            List<FlagSeed> saved = Library.LoadSetDetailed(ClientSettings.SetPath, out failed);
            _setLoadFailed = failed;
            if (failed)
                Log("WARN", Locale.L(
                    "conjunto: não consegui ler ",
                    "set: could not read ",
                    "conjunto: no pude leer ") + ClientSettings.SetPath +
                    Locale.L(" (o arquivo não será sobrescrito)",
                        " (the file will not be overwritten)",
                        " (el archivo no se sobrescribirá)"));

            for (int i = 0; i < saved.Count; i++)
            {
                FlagSeed seed = saved[i];
                if (seed == null) continue;
                AddCore(seed.Name, seed.Value, seed.Type, seed.Origin, seed.Enabled, true);
            }
            return saved.Count;
        }

        // Installs one of the bundled BR presets as a normal saved preset
        // (presets\<name>.json) and loads it. Its flags then flow through
        // Payload, memory and the Flags page like any preset the user saved.
        public bool LoadBuiltInPreset(BuiltInPreset preset)
        {
            if (preset == null) return false;

            string error;
            if (!PresetMode.Install(preset, out error))
            {
                Log("WARN", Locale.L(
                    "preset da BR: não instalou ", "BR preset: could not install ",
                    "preset de BR: no se instaló ") + preset.Name +
                    Locale.L(": ", ": ", ": ") + error);
                return false;
            }

            ForgetPresets();
            LoadPreset(preset.Name);
            return string.Equals(ActivePreset, preset.Name, StringComparison.OrdinalIgnoreCase);
        }

        public void LoadPreset(string name)
        {
            List<FlagSeed> saved =
                Library.LoadSetDetailed(Library.PresetPath(name));
            if (saved.Count == 0)
            {
                Log("WARN", Locale.L("preset vazio ou ilegível: ", "empty or unreadable preset: ", "preset vacío o ilegible: ") + name);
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
            ActivePreset = name;
            Settings.ActivePreset = name;
            Settings.Save();
            Save();

            if (!string.IsNullOrEmpty(previous) &&
                !string.Equals(previous, name, StringComparison.OrdinalIgnoreCase))
            {
                Log("OK", Locale.L("Preset alterado: ", "Preset changed: ", "Preset cambiado: ") + previous + " -> " + name +
                    " (" + saved.Count + " flags)");
            }
            else
            {
                Log("OK", Locale.L("Preset carregado: ", "Preset loaded: ", "Preset cargado: ") + name + " (" + saved.Count + " flags)");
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
                Log("WARN", Locale.L("nada marcado para salvar", "nothing marked to save", "nada marcado para guardar"));
                return false;
            }

            try
            {
                Library.SaveSetDetailed(Library.PresetPath(name), entries);
                ForgetPresets();
                Log("OK", Locale.L("Preset salvo: ", "Preset saved: ", "Preset guardado: ") + name + " (" + entries.Count + " flags)");
                return true;
            }
            catch (IOException ex)
            {
                Log("WARN", Locale.L("não salvou o preset: ", "could not save the preset: ", "no se pudo guardar el preset: ") + ex.Message);
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("WARN", Locale.L("não salvou o preset: ", "could not save the preset: ", "no se pudo guardar el preset: ") + ex.Message);
                return false;
            }
            catch (System.Security.SecurityException ex)
            {
                Log("WARN", Locale.L("não salvou o preset: ", "could not save the preset: ", "no se pudo guardar el preset: ") + ex.Message);
                return false;
            }
        }

        // Saves the current included flags as a BR preset. The file is a normal
        // preset (presets\<name>.json), listed on the "Presets da BR" page next
        // to the embedded ones and already made the active preset, so the next
        // apply sends exactly what was saved.
        public bool SaveBrPreset(string name)
        {
            string clean = Library.BrPresetFileName(name);
            if (clean.Length == 0) return false;
            if (Library.IsBuiltInBrPreset(clean))
            {
                Log("WARN", Locale.L(
                    "preset da BR: esse nome é de um preset pronto; escolha outro",
                    "BR preset: that name belongs to a ready-made preset; pick another one",
                    "preset de BR: ese nombre es de un preset listo; elige otro"));
                return false;
            }
            if (File.Exists(Library.PresetPath(clean)))
            {
                Log("WARN", Locale.L(
                    "preset da BR: já existe um preset salvo com esse nome; escolha outro",
                    "BR preset: a saved preset with that name already exists; pick another one",
                    "preset de BR: ya existe un preset guardado con ese nombre; elige otro"));
                return false;
            }

            if (!SavePreset(clean)) return false;
            if (!Library.RegisterBrPreset(clean))
            {
                Log("WARN", Locale.L(
                    "preset da BR: o arquivo foi salvo, mas não entrou na lista da BR",
                    "BR preset: the file was saved, but it could not be added to the BR list",
                    "preset de BR: el archivo se guardó, pero no entró en la lista de BR"));
                return false;
            }

            // Loads the file just written: active preset, settings, flags.json
            // and the in-memory list all end up matching the saved snapshot.
            LoadPreset(clean);
            Log("OK", Locale.L("Preset da BR salvo e ativo: ", "BR preset saved and active: ",
                "Preset de BR guardado y activo: ") + clean + " (" + Included + " flags)");
            return string.Equals(ActivePreset, clean, StringComparison.OrdinalIgnoreCase);
        }

        // Loads one of the user's own BR presets. The file must still exist;
        // the built-in ones go through LoadBuiltInPreset so the embedded JSON
        // is installed first.
        public bool LoadBrPreset(string name)
        {
            string clean = Library.BrPresetFileName(name);
            if (clean.Length == 0 || Library.IsBuiltInBrPreset(clean)) return false;
            if (!File.Exists(Library.PresetPath(clean))) return false;
            LoadPreset(clean);
            return string.Equals(ActivePreset, clean, StringComparison.OrdinalIgnoreCase);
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
                RvaCache cache = RvaCache.LoadAny();
                if (cache == null || cache.Version.Length == 0 || cache.Rvas.Count == 0) return 0;

                ClientInstall active = RobloxClient.Newest();
                string activeVersion = active == null ? string.Empty : active.Name;
                if (!AcceptBuildCache(cache.Version, activeVersion)) return 0;

                return MergeBuildOffsets(cache, cache.Version);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // Roblox can auto-update to a newer installed build while the preferred
        // version stays pinned in Settings. The running client resolves its own
        // build and rewrites the cache with it, so a cache of any installed
        // build is accepted here too: otherwise those new flag names never
        // reached the catalog.
        internal static bool AcceptBuildCache(string cacheVersion, string activeVersion)
        {
            if (string.IsNullOrEmpty(cacheVersion)) return false;
            return RobloxClient.SameVersion(activeVersion, cacheVersion) ||
                   RobloxClient.IsInstalled(cacheVersion);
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
                    Log("INFO", Locale.L("catálogo: +", "catalog: +", "catálogo: +") + added +
                        Locale.L(" flags do build ", " flags from build ", " flags del build ") + cache.Version);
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

            string restoredPreset = _sessionPreset;
            if (!string.IsNullOrEmpty(restoredPreset) &&
                !File.Exists(Library.PresetPath(restoredPreset)))
                restoredPreset = null;
            ActivePreset = string.IsNullOrEmpty(restoredPreset) ? null : restoredPreset;
            Settings.ActivePreset = ActivePreset ?? string.Empty;
            Settings.Save();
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
            settings["robloxLowRes"] = Settings.RobloxLowRes;
            settings["robloxLowResResolution"] = PerformanceDisplay.NormalizeResolution(Settings.RobloxLowResResolution);
            settings["autoUpdateCheck"] = Settings.AutoUpdateCheck;
            settings["lightLogs"] = Settings.LightLogs;
            settings["glass"] = Settings.Glass;
            settings["glassIntensity"] = (long)Settings.GlassIntensity;
            settings["aurora"] = Settings.Aurora;
            settings["particles"] = Settings.Particles;
            settings["cursorGlow"] = Settings.CursorGlow;
            settings["effectsColor"] = Settings.EffectsColor ?? string.Empty;
            settings["discordPresence"] = Settings.DiscordPresence;
            settings["robloxProfile"] = Settings.RobloxProfileQuery ?? string.Empty;
            settings["preferredVersion"] = Settings.PreferredVersion ?? string.Empty;
            settings["accentColor"] = Settings.AccentColor ?? string.Empty;
            settings["secondaryColor"] = Settings.SecondaryColor ?? string.Empty;
            settings["surfaceColor"] = Settings.SurfaceColor ?? string.Empty;
            settings["backgroundImage"] = Settings.BackgroundImage ?? string.Empty;
            settings["backgroundDim"] = (long)Settings.BackgroundDim;
            settings["windowLayout"] = Settings.WindowLayout ?? "horizontal";
            settings["language"] = Locale.Normalize(Settings.Language).Length > 0 ? Locale.Normalize(Settings.Language) : Locale.Portuguese;
            settings["languageSelected"] = Settings.LanguageSelected;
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
                error = Locale.L("JSON inválido: ", "invalid JSON: ", "JSON inválido: ") + ex.Message;
                return 0;
            }

            object settingsObj = root["settings"];
            JObj settings = settingsObj as JObj;
            object flagsObj = root["flags"];
            List<object> flagsList = flagsObj as List<object>;

            if (settings == null && flagsList == null)
            {
                error = Locale.L(
                    "arquivo não parece um perfil do BRstrap",
                    "file does not look like a BRstrap profile",
                    "el archivo no parece un perfil de BRstrap");
                return 0;
            }

            bool wasOptimize = Settings.Optimize;
            bool wasLowRes = Settings.RobloxLowRes;
            string wasLowResResolution = Settings.RobloxLowResResolution;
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
                if (settings["optimize"] is bool) Settings.Optimize = (bool)settings["optimize"];
                if (settings["robloxLowRes"] is bool) Settings.RobloxLowRes = (bool)settings["robloxLowRes"];
                string lowResSize = settings["robloxLowResResolution"] as string;
                if (!string.IsNullOrEmpty(lowResSize))
                    Settings.RobloxLowResResolution = PerformanceDisplay.NormalizeResolution(lowResSize);
                if (settings["autoUpdateCheck"] is bool)
                    Settings.AutoUpdateCheck = (bool)settings["autoUpdateCheck"] && AppUpdater.AutoSyncEnabled;
                if (settings["lightLogs"] is bool) Settings.LightLogs = (bool)settings["lightLogs"];
                if (settings["glass"] is bool) Settings.Glass = (bool)settings["glass"];
                object glassIntensity = settings["glassIntensity"];
                if (glassIntensity is long)
                {
                    long level = (long)glassIntensity;
                    if (level < 0) level = 0;
                    if (level > 2) level = 2;
                    Settings.GlassIntensity = (int)level;
                }
                if (settings["aurora"] is bool) Settings.Aurora = (bool)settings["aurora"];
                if (settings["particles"] is bool) Settings.Particles = (bool)settings["particles"];
                if (settings["cursorGlow"] is bool) Settings.CursorGlow = (bool)settings["cursorGlow"];
                string effectsColor = settings["effectsColor"] as string;
                if (effectsColor != null) Settings.EffectsColor = Settings.ReadColor(effectsColor);
                if (settings["discordPresence"] is bool) Settings.DiscordPresence = (bool)settings["discordPresence"];

                string profileQuery = settings["robloxProfile"] as string;
                if (profileQuery != null)
                {
                    string normalizedProfile = RobloxProfile.NormalizeInput(profileQuery);
                    Settings.RobloxProfileQuery = RobloxProfile.IsValidQuery(normalizedProfile)
                        ? normalizedProfile
                        : string.Empty;
                }

                string preferred = settings["preferredVersion"] as string;
                if (preferred != null)
                {
                    string normalizedVersion = RobloxClient.NormalizeVersion(preferred);
                    Settings.PreferredVersion = RobloxClient.IsValidVersion(normalizedVersion)
                        ? normalizedVersion
                        : string.Empty;
                }
                string accent = settings["accentColor"] as string;
                if (accent != null) Settings.AccentColor = Settings.ReadColor(accent);
                string secondary = settings["secondaryColor"] as string;
                if (secondary != null) Settings.SecondaryColor = Settings.ReadColor(secondary);
                string surface = settings["surfaceColor"] as string;
                if (surface != null) Settings.SurfaceColor = Settings.ReadColor(surface);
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
                string language = settings["language"] as string;
                if (!string.IsNullOrEmpty(language))
                {
                    string normalized = Locale.Normalize(language);
                    if (normalized.Length > 0) Settings.Language = normalized;
                }
                if (settings["languageSelected"] is bool) Settings.LanguageSelected = (bool)settings["languageSelected"];
                else if (!string.IsNullOrEmpty(language)) Settings.LanguageSelected = Locale.Normalize(language).Length > 0;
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
            if (!string.IsNullOrEmpty(ActivePreset) &&
                !File.Exists(Library.PresetPath(ActivePreset)))
                ActivePreset = null;
            Settings.ActivePreset = ActivePreset ?? string.Empty;
            Settings.Save();

            ApplyValueLock();
            ForgetPresets();
            Save();
            Notify();

            // Turning Modo Desempenho on/off through a profile must also apply
            // or revert its side effects (flags, GlobalBasicSettings, window
            // watcher, system tweaks), not just flip the saved boolean.
            if (Settings.Optimize != wasOptimize)
                SetOptimize(Settings.Optimize);
            else if (Settings.Optimize &&
                (Settings.RobloxLowRes != wasLowRes ||
                 !string.Equals(Settings.RobloxLowResResolution, wasLowResResolution,
                     StringComparison.Ordinal)))
            {
                PerformanceDisplay.SetEnabled(true, true, Settings.RobloxLowRes,
                    Settings.RobloxLowResResolution);
                PerformanceDisplay.DrainLogs(Log);
            }

            return imported;
        }

        public string BuildDiagnosticsText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Locale.L("BRstrap Diagnóstico", "BRstrap Diagnostics", "BRstrap Diagnóstico"));
            sb.AppendLine(Locale.L("Versão: ", "Version: ", "Versión: ") + BRStrap.AppIcon.Version);
            sb.AppendLine(Locale.L("Data/Hora: ", "Date/Time: ", "Fecha/Hora: ") + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Windows: " + Environment.OSVersion);

            ClientInstall install = RobloxClient.Newest();
            int running = RobloxClient.Running();
            sb.AppendLine(Locale.L("Roblox ativo: ", "Roblox active: ", "Roblox activo: ") + (install == null ? Locale.L("não encontrado", "not found", "no encontrado") : ("version-" + install.Version)));
            sb.AppendLine(Locale.L("Roblox rodando: ", "Roblox running: ", "Roblox en ejecución: ") +
                (running > 0 ? (running + Locale.L(" processo(s)", " process(es)", " proceso(s)")) : (running == 0 ? Locale.L("não", "no", "no") : Locale.L("desconhecido", "unknown", "desconocido"))));
            sb.AppendLine(Locale.L("Alvos ClientSettings: ", "ClientSettings targets: ", "Destinos de ClientSettings: ") + ClientSettings.Describe());

            sb.AppendLine(Locale.L("Catálogo: ", "Catalog: ", "Catálogo: ") + Catalog.Flags.Count.ToString("N0", CultureInfo.InvariantCulture) +
                " flags (" + (Catalog.External ? Locale.L("externo", "external", "externo") : Locale.L("embutido", "embedded", "integrado")) + ")");
            if (!string.IsNullOrEmpty(Catalog.BuildScanVersion))
                sb.AppendLine(Locale.L("Scan build: ", "Build scan: ", "Escaneo de build: ") + Catalog.BuildScanVersion + " (" + Catalog.BuildScanCount +
                    Locale.L(" entradas, ", " entries, ", " entradas, ") + Catalog.BuildScanUpdated + Locale.L(" atualizadas)", " updated)", " actualizadas)"));

            sb.AppendLine(Locale.L("Flags carregadas: ", "Loaded flags: ", "Flags cargadas: ") + Loaded.Count);
            sb.AppendLine(Locale.L("Flags marcadas: ", "Marked flags: ", "Flags marcadas: ") + Included);
            sb.AppendLine(Locale.L("Preset ativo: ", "Active preset: ", "Preset activo: ") + (string.IsNullOrEmpty(ActivePreset) ? Locale.L("(nenhum)", "(none)", "(ninguno)") : ActivePreset));
            string lastApply = LastApplyText;
            if (string.IsNullOrEmpty(lastApply) || string.Equals(lastApply, "nunca", StringComparison.OrdinalIgnoreCase))
                lastApply = Locale.L("nunca", "never", "nunca");
            sb.AppendLine(Locale.L("Última aplicação: ", "Last apply: ", "Última aplicación: ") + lastApply);
            sb.AppendLine(Locale.L("Mudanças pendentes: ", "Pending changes: ", "Cambios pendientes: ") + PendingChangesTotal());
            sb.AppendLine("FrameCap: " + Settings.FrameCap);
            sb.AppendLine(Locale.L("Modo Desempenho: ", "Performance Mode: ", "Modo Rendimiento: ") +
                (Settings.Optimize ? Locale.L("ligado", "on", "activado") : Locale.L("desligado", "off", "desactivado")));
            sb.AppendLine("AutoReapply: " + (Settings.AutoReapply ? "on" : "off") + " (" + Settings.IntervalSeconds + "s)");
            sb.AppendLine("AutoApplyOnLaunch: " + (Settings.AutoApplyOnLaunch ? "on" : "off"));
            sb.AppendLine("PresetOnly: " + (Settings.PresetOnly ? "on" : "off"));
            sb.AppendLine("Glass: " + (Settings.Glass ? "on" : "off") + " (" + Settings.GlassIntensity + ")");
            sb.AppendLine("Effects: aurora=" + (Settings.Aurora ? "on" : "off") +
                " particles=" + (Settings.Particles ? "on" : "off") +
                " cursorGlow=" + (Settings.CursorGlow ? "on" : "off") +
                " color=" + (string.IsNullOrEmpty(Settings.EffectsColor) ? "auto" : Settings.EffectsColor));
            sb.AppendLine("DiscordPresence: " + (Settings.DiscordPresence ? "on" : "off"));

            sb.AppendLine();
            sb.AppendLine(Locale.L("Erros/avisos recentes:", "Recent errors/warnings:", "Errores/avisos recientes:"));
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
            if (added == 0) sb.AppendLine(Locale.L("(nenhum)", "(none)", "(ninguno)"));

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
