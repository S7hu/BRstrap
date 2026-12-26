// Per-user performance tweaks (power plan, GPU preference, Game DVR, game
// mode, process priority). Originals are saved in system-tweaks.json before
// any change and restored when the mode is turned off or the app exits.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BRStrap.Core
{
    internal static class SystemTweaks
    {
        private const string GameConfigStore = @"System\GameConfigStore";
        private const string GameDvrKey = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
        private const string GameBarKey = @"Software\Microsoft\GameBar";
        private const string GpuPrefKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

        // High performance and Ultimate Performance plans shipped with Windows.
        private const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        private const string UltimatePerformance = "e9a42b02-d5df-448d-aa00-03f14749eb61";

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey,
            out IntPtr activePolicyGuid);

        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
        private static extern uint PowerReadFriendlyName(IntPtr rootPowerKey,
            ref Guid schemeGuid, IntPtr subGroupOfPowerSettingsGuid,
            IntPtr powerSettingGuid, IntPtr buffer, ref uint bufferSize);

        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey,
            ref Guid schemeGuid);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr handle);

        private static string BackupPath
        {
            get { return Path.Combine(ClientSettings.AppDir, "system-tweaks.json"); }
        }

        // Applies every tweak that is not already in place and records what was
        // changed, so Restore can put exactly those values back. Returns short
        // human-readable notes for the log/console.
        public static List<string> Apply()
        {
            List<string> notes = new List<string>();
            JObj backup = LoadBackup();

            ApplyPowerPlan(backup, notes);
            ApplyGpuPreference(backup, notes);
            ApplyGameDvr(backup, notes);
            ApplyProcessPriority(notes);

            SaveBackup(backup);
            return notes;
        }

        // Puts back everything Apply changed. Safe to call when nothing was
        // changed (no backup file). Never throws.
        public static List<string> Restore()
        {
            List<string> notes = new List<string>();
            try
            {
                JObj backup = LoadBackup();
                if (backup.Count == 0)
                {
                    RestoreProcessPriority();
                    return notes;
                }

                RestorePowerPlan(backup, notes);
                RestoreGpuPreference(backup, notes);
                RestoreGameDvr(backup, notes);
                RestoreProcessPriority();

                try { if (File.Exists(BackupPath)) File.Delete(BackupPath); }
                catch (Exception) { }
            }
            catch (Exception ex)
            {
                notes.Add("sistema: falha ao restaurar (" + ex.Message + ")");
            }
            return notes;
        }

        // ---------- power plan ----------

        private static void ApplyPowerPlan(JObj backup, List<string> notes)
        {
            try
            {
                string current = ActiveScheme();
                if (string.IsNullOrEmpty(current)) return;

                if (IsHighPerformancePlan(current))
                {
                    notes.Add(Locale.L("energia: plano de alto desempenho já ativo (",
                            "power: high performance plan already active (",
                            "energía: plan de alto rendimiento ya activo (") +
                        FriendlyOr(current, Locale.L("plano atual", "current plan", "plan actual")) + ")");
                    return;
                }

                // Keep the user's original plan only once (re-applies must not
                // overwrite it with the plan we just selected).
                if (!(backup["power"] is JObj))
                {
                    JObj power = new JObj();
                    power["original"] = current;
                    backup["power"] = power;
                }

                string applied = null;
                // Ultimate Performance first: it is the stronger variant of the
                // High Performance plan (minimum processor state 100%, no core
                // parking). High Performance remains the fallback when the
                // Ultimate plan is not installed.
                if (TrySetScheme(UltimatePerformance)) applied = UltimatePerformance;
                else if (TrySetScheme(HighPerformance)) applied = HighPerformance;

                if (applied == null)
                {
                    notes.Add(Locale.L("energia: não foi possível ativar o plano de alto desempenho",
                        "power: could not enable the high performance plan",
                        "energía: no se pudo activar el plan de alto rendimiento"));
                    return;
                }

                JObj record = backup["power"] as JObj;
                record["applied"] = applied;
                notes.Add(Locale.L("energia: plano de alto desempenho ativado",
                    "power: high performance plan enabled",
                    "energía: plan de alto rendimiento activado"));
            }
            catch (Exception ex)
            {
                notes.Add("energia: " + ex.Message);
            }
        }

        private static void RestorePowerPlan(JObj backup, List<string> notes)
        {
            try
            {
                JObj power = backup["power"] as JObj;
                if (power == null) return;

                string original = power["original"] as string;
                string applied = power["applied"] as string;
                string current = ActiveScheme();

                // If the user picked another plan in the meantime, respect it.
                if (!string.IsNullOrEmpty(applied) && !string.IsNullOrEmpty(current) &&
                    !string.Equals(current, applied, StringComparison.OrdinalIgnoreCase))
                    return;

                if (!string.IsNullOrEmpty(original) && TrySetScheme(original))
                    notes.Add(Locale.L("energia: plano original restaurado",
                        "power: original plan restored", "energía: plan original restaurado"));
            }
            catch (Exception ex)
            {
                notes.Add("energia: " + ex.Message);
            }
        }

        private static string ActiveScheme()
        {
            IntPtr ptr;
            uint result = PowerGetActiveScheme(IntPtr.Zero, out ptr);
            if (result != 0 || ptr == IntPtr.Zero) return null;

            try
            {
                Guid guid = (Guid)Marshal.PtrToStructure(ptr, typeof(Guid));
                return guid.ToString("D", CultureInfo.InvariantCulture);
            }
            finally
            {
                LocalFree(ptr);
            }
        }

        private static bool TrySetScheme(string text)
        {
            Guid parsed;
            if (!Guid.TryParse(text, out parsed)) return false;
            return PowerSetActiveScheme(IntPtr.Zero, ref parsed) == 0;
        }

        // True for Windows' own High performance / Ultimate Performance plans
        // and for OEM/custom plans whose name says so (e.g. "Ultimate
        // Performance" with an OEM GUID). Such plans must never be replaced.
        internal static bool IsHighPerformancePlan(string text)
        {
            return IsHighPerformancePlanName(text, FriendlyOr(text, string.Empty));
        }

        internal static bool IsHighPerformancePlanName(string guid, string name)
        {
            if (string.Equals(guid, HighPerformance, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(guid, UltimatePerformance, StringComparison.OrdinalIgnoreCase))
                return true;

            string lower = (name ?? string.Empty).ToLowerInvariant();
            if (lower.Length == 0) return false;
            if (lower.IndexOf("high performance", StringComparison.Ordinal) >= 0) return true;
            if (lower.IndexOf("ultimate", StringComparison.Ordinal) >= 0) return true;
            if (lower.IndexOf("desempenho", StringComparison.Ordinal) >= 0 &&
                (lower.IndexOf("alto", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("m\u00E1ximo", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("maximo", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("m\u00E1xima", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("maxima", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("ultra", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("m\u00E1x", StringComparison.Ordinal) >= 0 ||
                 lower.IndexOf("max", StringComparison.Ordinal) >= 0))
                return true;
            return false;
        }

        private static string FriendlyOr(string scheme, string fallback)
        {
            string name = SchemeName(scheme);
            return string.IsNullOrEmpty(name) ? fallback : name;
        }

        private static string SchemeName(string text)
        {
            Guid guid;
            if (!Guid.TryParse(text, out guid)) return string.Empty;

            uint size = 0;
            PowerReadFriendlyName(IntPtr.Zero, ref guid, IntPtr.Zero, IntPtr.Zero,
                IntPtr.Zero, ref size);
            if (size == 0) return string.Empty;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                uint rc = PowerReadFriendlyName(IntPtr.Zero, ref guid, IntPtr.Zero,
                    IntPtr.Zero, buffer, ref size);
                if (rc != 0) return string.Empty;
                return Marshal.PtrToStringUni(buffer) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        // ---------- GPU preference ----------

        private static void ApplyGpuPreference(JObj backup, List<string> notes)
        {
            try
            {
                ClientInstall install = RobloxClient.NewestInstalled();
                string exe = install == null ? null : install.Exe;
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                {
                    notes.Add(Locale.L("gpu: Roblox não encontrado para registrar a preferência",
                        "gpu: Roblox not found to register the preference",
                        "gpu: Roblox no encontrado para registrar la preferencia"));
                    return;
                }

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(GpuPrefKey))
                {
                    if (key == null) return;

                    object existing = key.GetValue(exe);
                    string text = existing as string;
                    string updated = SetGpuHigh(text);

                    if (string.Equals(text, updated, StringComparison.Ordinal))
                    {
                        notes.Add(Locale.L("gpu: Roblox já prefere a GPU de alto desempenho",
                            "gpu: Roblox already prefers the high performance GPU",
                            "gpu: Roblox ya prefiere la GPU de alto rendimiento"));
                        return;
                    }

                    // One entry per executable path: a Roblox update installs a
                    // new version folder, and the old entry must stay in the
                    // backup so Restore cleans every path we ever touched.
                    JObj gpuBackup = backup["gpu"] as JObj;
                    if (gpuBackup == null)
                    {
                        gpuBackup = new JObj();
                        backup["gpu"] = gpuBackup;
                    }
                    else if (gpuBackup["key"] is string)
                    {
                        // Migrate the single-entry format written by older builds.
                        string oldKey = (string)gpuBackup["key"];
                        JObj oldEntry = new JObj();
                        oldEntry["original"] = gpuBackup["original"];
                        oldEntry["hadValue"] = gpuBackup["hadValue"];
                        gpuBackup = new JObj();
                        if (!string.IsNullOrEmpty(oldKey)) gpuBackup[oldKey] = oldEntry;
                        backup["gpu"] = gpuBackup;
                    }

                    if (!(gpuBackup[exe] is JObj))
                    {
                        JObj entry = new JObj();
                        entry["original"] = text;
                        entry["hadValue"] = text != null;
                        gpuBackup[exe] = entry;
                    }

                    key.SetValue(exe, updated, RegistryValueKind.String);
                    notes.Add(Locale.L("gpu: Roblox marcado para usar a GPU de alto desempenho",
                        "gpu: Roblox set to use the high performance GPU",
                        "gpu: Roblox marcado para usar la GPU de alto rendimiento"));
                }
            }
            catch (Exception ex)
            {
                notes.Add("gpu: " + ex.Message);
            }
        }

        private static void RestoreGpuPreference(JObj backup, List<string> notes)
        {
            try
            {
                JObj gpu = backup["gpu"] as JObj;
                if (gpu == null) return;

                // Collect (exe, entry) pairs from the current map format and
                // from the single-entry format written by older builds.
                List<KeyValuePair<string, JObj>> entries = new List<KeyValuePair<string, JObj>>();
                if (gpu["key"] is string)
                {
                    string single = gpu["key"] as string;
                    JObj singleEntry = new JObj();
                    singleEntry["original"] = gpu["original"];
                    singleEntry["hadValue"] = gpu["hadValue"];
                    if (!string.IsNullOrEmpty(single))
                        entries.Add(new KeyValuePair<string, JObj>(single, singleEntry));
                }
                else
                {
                    foreach (KeyValuePair<string, object> pair in gpu)
                    {
                        JObj entry = pair.Value as JObj;
                        if (entry != null && !string.IsNullOrEmpty(pair.Key))
                            entries.Add(new KeyValuePair<string, JObj>(pair.Key, entry));
                    }
                }
                if (entries.Count == 0) return;

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(GpuPrefKey))
                {
                    if (key == null) return;

                    for (int i = 0; i < entries.Count; i++)
                    {
                        string exe = entries[i].Key;
                        JObj entry = entries[i].Value;
                        if (entry["hadValue"] is bool && (bool)entry["hadValue"])
                            key.SetValue(exe, entry["original"] as string ?? string.Empty,
                                RegistryValueKind.String);
                        else
                            key.DeleteValue(exe, false);
                    }
                }
                notes.Add(Locale.L("gpu: preferência original restaurada",
                    "gpu: original preference restored", "gpu: preferencia original restaurada"));
            }
            catch (Exception ex)
            {
                notes.Add("gpu: " + ex.Message);
            }
        }

        // "GpuPreference=2;" means High performance. Other pairs (e.g. swap
        // chain settings) are preserved.
        internal static string SetGpuHigh(string text)
        {
            if (string.IsNullOrEmpty(text)) return "GpuPreference=2;";

            string[] parts = text.Split(';');
            bool found = false;
            List<string> kept = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;
                if (part.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase))
                {
                    kept.Add("GpuPreference=2");
                    found = true;
                }
                else
                {
                    kept.Add(part);
                }
            }
            if (!found) kept.Add("GpuPreference=2");
            return string.Join(";", kept.ToArray()) + ";";
        }

        // ---------- Game DVR ----------

        private static void ApplyGameDvr(JObj backup, List<string> notes)
        {
            try
            {
                JObj dvr = new JObj();
                int changed = 0;

                int dvrChanged = 0;
                dvrChanged += SetDword(Registry.CurrentUser, GameConfigStore, "GameDVR_Enabled",
                    0, dvr);
                dvrChanged += SetDword(Registry.CurrentUser, GameDvrKey, "AppCaptureEnabled",
                    0, dvr);
                // Background recording keeps encoding the last moments even
                // when the user is not capturing; turn it off as well.
                dvrChanged += SetDword(Registry.CurrentUser, GameDvrKey, "HistoricalCaptureEnabled",
                    0, dvr);
                changed += dvrChanged;
                if (dvrChanged > 0) notes.Add(Locale.L("dvr: gravação em segundo plano desligada",
                    "dvr: background recording disabled", "dvr: grabación en segundo plano desactivada"));
                else notes.Add(Locale.L("dvr: gravação em segundo plano já estava desligada",
                    "dvr: background recording was already off",
                    "dvr: la grabación en segundo plano ya estaba desactivada"));

                // Xbox Game Bar: no startup panel, no Nexus overlay window and
                // no Game Bar launch with games, so it does not pop up or hook
                // focus/hotkeys while playing.
                int gameBarChanged = 0;
                gameBarChanged += SetDword(Registry.CurrentUser, GameBarKey, "ShowStartupPanel",
                    0, dvr);
                gameBarChanged += SetDword(Registry.CurrentUser, GameBarKey,
                    "UseNexusForGameBarEnabled", 0, dvr);
                gameBarChanged += SetDword(Registry.CurrentUser, GameConfigStore,
                    "GameBarEnabled", 0, dvr);
                changed += gameBarChanged;
                if (gameBarChanged > 0) notes.Add(Locale.L("game bar: overlay e painel inicial desligados",
                    "game bar: overlay and startup panel disabled",
                    "game bar: superposición y panel inicial desactivados"));
                else notes.Add(Locale.L("game bar: overlay e painel inicial já estavam desligados",
                    "game bar: overlay and startup panel already off",
                    "game bar: superposición y panel inicial ya desactivados"));

                // Windows hides Game Mode while the user preference
                // AllowAutoGameMode is off (Settings > Gaming > Game Mode).
                // Turn both switches on; the backup restores each original.
                int allowGameMode = SetDword(Registry.CurrentUser, GameBarKey, "AllowAutoGameMode",
                    1, dvr);
                changed += allowGameMode;

                // Windows Game Mode: gives the foreground game CPU/GPU priority.
                int gameMode = SetDword(Registry.CurrentUser, GameBarKey, "AutoGameModeEnabled",
                    1, dvr);
                changed += gameMode;
                if (gameMode > 0 || allowGameMode > 0) notes.Add(Locale.L("game mode: ativado para dar prioridade ao jogo",
                    "game mode: enabled to prioritize the game",
                    "game mode: activado para dar prioridad al juego"));
                else notes.Add(Locale.L("game mode: já estava ligado",
                    "game mode: already on", "game mode: ya estaba activado"));

                if (changed == 0) return;

                // Merge into an existing backup without overwriting the first
                // recorded originals (a second Apply must never save our own
                // values as if they were the user's).
                JObj saved = backup["dvr"] as JObj;
                if (saved == null)
                {
                    backup["dvr"] = dvr;
                }
                else
                {
                    foreach (KeyValuePair<string, object> pair in dvr)
                        if (!saved.Has(pair.Key)) saved[pair.Key] = pair.Value;
                }
            }
            catch (Exception ex)
            {
                notes.Add("dvr: " + ex.Message);
            }
        }

        private static void RestoreGameDvr(JObj backup, List<string> notes)
        {
            try
            {
                JObj dvr = backup["dvr"] as JObj;
                if (dvr == null) return;

                RestoreDword(Registry.CurrentUser, GameConfigStore, "GameDVR_Enabled", dvr);
                RestoreDword(Registry.CurrentUser, GameDvrKey, "AppCaptureEnabled", dvr);
                RestoreDword(Registry.CurrentUser, GameDvrKey, "HistoricalCaptureEnabled", dvr);
                RestoreDword(Registry.CurrentUser, GameBarKey, "ShowStartupPanel", dvr);
                RestoreDword(Registry.CurrentUser, GameBarKey, "UseNexusForGameBarEnabled", dvr);
                RestoreDword(Registry.CurrentUser, GameConfigStore, "GameBarEnabled", dvr);
                RestoreDword(Registry.CurrentUser, GameBarKey, "AllowAutoGameMode", dvr);
                RestoreDword(Registry.CurrentUser, GameBarKey, "AutoGameModeEnabled", dvr);
                notes.Add(Locale.L("dvr/game mode: configuração original restaurada",
                    "dvr/game mode: original configuration restored",
                    "dvr/game mode: configuración original restaurada"));
            }
            catch (Exception ex)
            {
                notes.Add("dvr: " + ex.Message);
            }
        }

        private static int SetDword(RegistryKey root, string path, string name, int value,
            JObj backup)
        {
            try
            {
                using (RegistryKey key = root.CreateSubKey(path))
                {
                    if (key == null) return 0;

                    object existing = key.GetValue(name);
                    int current = existing is int ? (int)existing : -1;
                    if (current == value) return 0;

                    JObj entry = new JObj();
                    entry["hadValue"] = current != -1;
                    entry["value"] = (long)Math.Max(0, current);
                    backup[path + "\\" + name] = entry;

                    key.SetValue(name, value, RegistryValueKind.DWord);
                    return 1;
                }
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void RestoreDword(RegistryKey root, string path, string name, JObj backup)
        {
            JObj entry = backup[path + "\\" + name] as JObj;
            if (entry == null) return;

            using (RegistryKey key = root.CreateSubKey(path))
            {
                if (key == null) return;

                if (entry["hadValue"] is bool && (bool)entry["hadValue"])
                    key.SetValue(name, (int)(long)entry["value"], RegistryValueKind.DWord);
                else
                    key.DeleteValue(name, false);
            }
        }

        // ---------- BRStrap process priority ----------

        private static void ApplyProcessPriority(List<string> notes)
        {
            try
            {
                using (Process self = Process.GetCurrentProcess())
                {
                    if (self.PriorityClass == ProcessPriorityClass.BelowNormal) return;
                    self.PriorityClass = ProcessPriorityClass.BelowNormal;
                    notes.Add(Locale.L("prioridade: BRstrap em prioridade baixa (libera CPU para o Roblox)",
                        "priority: BRstrap set to below normal (frees CPU for Roblox)",
                        "prioridad: BRstrap en prioridad baja (libera CPU para Roblox)"));
                }
            }
            catch (Exception) { }
        }

        private static void RestoreProcessPriority()
        {
            try
            {
                using (Process self = Process.GetCurrentProcess())
                {
                    if (self.PriorityClass == ProcessPriorityClass.Normal) return;
                    self.PriorityClass = ProcessPriorityClass.Normal;
                }
            }
            catch (Exception) { }
        }

        // ---------- BRStrap background footprint ----------

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryPriorityInfo
        {
            public uint MemoryPriority;
        }

        private const int ProcessMemoryPriorityClass = 0;
        private const uint MemoryPriorityVeryLow = 1;
        private const uint MemoryPriorityNormal = 5;

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr process, int infoClass,
            ref MemoryPriorityInfo info, uint size);

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr process);

        private static bool _backgroundFootprint;

        internal static bool BackgroundFootprintTrimmed { get { return _backgroundFootprint; } }

        // While BRStrap sits hidden behind the game during Performance Mode,
        // lower its memory priority and trim its working set so Windows keeps
        // Roblox's pages resident first on 8 GB machines. Fully reverted as
        // soon as the window comes back, the game closes or the mode turns off.
        internal static bool SetBackgroundFootprint(bool background)
        {
            try
            {
                IntPtr self = GetCurrentProcess();
                if (!background && !_backgroundFootprint) return true;

                if (background)
                    EmptyWorkingSet(self);

                MemoryPriorityInfo info = new MemoryPriorityInfo();
                info.MemoryPriority = background ? MemoryPriorityVeryLow : MemoryPriorityNormal;
                bool ok = SetProcessInformation(self, ProcessMemoryPriorityClass, ref info,
                    (uint)Marshal.SizeOf(typeof(MemoryPriorityInfo)));
                if (ok) _backgroundFootprint = background;
                return ok;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ---------- backup file ----------

        private static JObj LoadBackup()
        {
            try
            {
                if (!File.Exists(BackupPath)) return new JObj();
                return Json.ParseObject(File.ReadAllText(BackupPath));
            }
            catch (Exception)
            {
                return new JObj();
            }
        }

        private static void SaveBackup(JObj backup)
        {
            try
            {
                if (backup == null || backup.Count == 0) return;
                Directory.CreateDirectory(ClientSettings.AppDir);
                Library.WriteAtomic(BackupPath, Json.Write(backup, true));
            }
            catch (Exception) { }
        }
    }
}
