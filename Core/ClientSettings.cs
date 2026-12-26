// Where flags land and how they get there: merge, backup, watchdog.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;

namespace BRStrap.Core
{
    public sealed class ClientTarget
    {
        public string Path;
        public string Label;
        public string Owner;
    }

    public sealed class FlagChange
    {
        public string Name;
        public string Before;
        public string After;

        public string Text
        {
            get { return Name + ": " + Before + " -> " + After; }
        }
    }

    public sealed class ApplyResult
    {
        public int Files;
        public int Entries;
        public string BackupFolder = string.Empty;
        public readonly List<string> Written = new List<string>();
        public readonly List<string> Errors = new List<string>();
        public readonly List<FlagChange> Changes = new List<FlagChange>();

        public bool Ok { get { return Errors.Count == 0; } }
    }

    public static class ClientSettings
    {
        // Original value of one flag before BRStrap touched it. Present=false
        // means the key did not exist and must be removed on exit.
        private sealed class OriginalValue
        {
            public bool Present;
            public object Value;
        }

        private sealed class OwnedTarget
        {
            public readonly Dictionary<string, OriginalValue> Keys =
                new Dictionary<string, OriginalValue>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Stamps =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, OwnedTarget> Owned =
            new Dictionary<string, OwnedTarget>(StringComparer.OrdinalIgnoreCase);
        private static bool _ownedLoaded;
        private static bool _ownedDirty;
        private static bool _journalExisted;
        private static JObj _lastPayload;

        public static string LocalAppData
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
        }

        public static string RobloxRoot { get { return EnvOverride("BRSTRAP_ROBLOX_ROOT", Path.Combine(LocalAppData, "Roblox")); } }
        public static string BloxstrapRoot { get { return Path.Combine(LocalAppData, "Bloxstrap"); } }

        // BRSTRAP_DATA_DIR/BRSTRAP_ROBLOX_ROOT let automated tests (and a
        // portable setup) point the app at throwaway folders without touching
        // the user's real settings, presets, logs or Roblox install.
        public static string AppDir { get { return EnvOverride("BRSTRAP_DATA_DIR", Path.Combine(LocalAppData, "BRStrap")); } }

        private static string EnvOverride(string name, string fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        public static string BackupDir { get { return Path.Combine(AppDir, "backups"); } }
        public static string PresetDir { get { return Path.Combine(AppDir, "presets"); } }
        // Names of the presets the user saved from the "Presets da BR" page.
        // The JSON itself lives in PresetDir like any other saved preset.
        public static string BrPresetRegistryPath { get { return Path.Combine(AppDir, "br-presets.json"); } }
        public static string SetPath { get { return Path.Combine(AppDir, "flags.json"); } }
        public static string SettingsPath { get { return Path.Combine(AppDir, "settings.json"); } }
        public static string JournalPath { get { return Path.Combine(AppDir, "applied.json"); } }

        public static void EnsureFolders()
        {
            if (!Directory.Exists(AppDir)) Directory.CreateDirectory(AppDir);
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);
            if (!Directory.Exists(PresetDir)) Directory.CreateDirectory(PresetDir);
        }

        public static List<ClientTarget> Discover()
        {
            List<ClientTarget> list = new List<ClientTarget>();
            HashSet<string> roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            AddRoot(list, roots, RobloxRoot, false);
            // Program Files is only writable from an elevated process; listing
            // its folders in a normal session would add one access-denied
            // error per per-machine build on every apply.
            if (IsElevated())
                AddRoot(list, roots, RobloxClient.MachineRobloxRoot, true);
            AddPair(list, Path.Combine(BloxstrapRoot, "ClientSettings"), "Bloxstrap", "bloxstrap");

            return list;
        }

        // True when the active build lives under the per-machine Roblox root
        // (Program Files). A normal non-elevated BRstrap can only change its
        // memory values, not its ClientAppSettings file.
        public static bool ActiveBuildIsPerMachine()
        {
            string machine = RobloxClient.MachineRobloxRoot;
            if (string.IsNullOrEmpty(machine)) return false;

            ClientInstall active = RobloxClient.Newest();
            if (active == null || string.IsNullOrEmpty(active.Folder)) return false;

            string root;
            string folder;
            try
            {
                root = Path.GetFullPath(Path.Combine(machine, "Versions"))
                    .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                folder = Path.GetFullPath(active.Folder);
            }
            catch (Exception)
            {
                return false;
            }
            return folder.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsElevated()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Per-user installs live in %LOCALAPPDATA%\Roblox; when BRstrap runs
        // elevated the Roblox installer deploys per-machine under Program
        // Files, and those builds only get the flags if they are discovered
        // too. Owner tags stay in Portuguese because they name backup files.
        private static void AddRoot(List<ClientTarget> list, HashSet<string> roots,
            string root, bool machine)
        {
            if (string.IsNullOrEmpty(root)) return;

            string fullRoot;
            try { fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar); }
            catch (Exception) { return; }
            if (!roots.Add(fullRoot)) return;

            string suffix = machine ? "-maquina" : string.Empty;
            string label = machine ? "Roblox (todos os usuários)" : "Roblox (shared)";
            string sharedOwner = machine ? "roblox-maquina-shared" : "roblox-shared";
            AddPair(list, Path.Combine(fullRoot, "ClientSettings"), label, sharedOwner);

            string versions = Path.Combine(fullRoot, "Versions");
            if (!Directory.Exists(versions)) return;

            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(versions, "version-*");
            }
            catch (IOException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < dirs.Length; i++)
            {
                string name = Path.GetFileName(dirs[i]);
                if (!name.StartsWith("version-", StringComparison.OrdinalIgnoreCase)) continue;

                string settings = Path.Combine(dirs[i], "ClientSettings");
                // A per-user build can be brand new (just installed by the
                // Roblox installer) without ClientSettings yet; Apply creates
                // the folder. A per-machine build is only touched when it
                // already exposes ClientSettings, since Program Files is not
                // writable for a normal (non-elevated) BRstrap.
                if (!Directory.Exists(settings))
                {
                    if (machine) continue;
                    if (!File.Exists(Path.Combine(dirs[i], "RobloxPlayerBeta.exe")) &&
                        !Directory.Exists(Path.Combine(dirs[i], "content")))
                        continue;
                }
                AddPair(list, settings, "Roblox " + name, "roblox-" + name + suffix, !machine);
            }
        }

        private static void AddPair(List<ClientTarget> list, string folder, string label, string owner,
            bool allowMissing = false)
        {
            if (!allowMissing && !Directory.Exists(folder)) return;

            list.Add(new ClientTarget
            {
                Path = Path.Combine(folder, "ClientAppSettings.json"),
                Label = label,
                Owner = owner
            });

            // Some launchers keep a .txt twin and re-apply it on launch.
            string twin = Path.Combine(folder, "ClientAppSettings.txt");
            if (File.Exists(twin))
                list.Add(new ClientTarget
                {
                    Path = twin,
                    Label = label + " (.txt)",
                    Owner = owner + ".txt"
                });
        }

        public static string Describe()
        {
            List<ClientTarget> list = Discover();
            if (list.Count == 0) return Locale.L("nenhum ClientSettings encontrado", "no ClientSettings found", "ningún ClientSettings encontrado");
            return list.Count + " " + Locale.L("arquivo(s) alvo", "target file(s)", "archivo(s) objetivo");
        }

        public static ApplyResult Apply(JObj payload)
        {
            return Apply(payload, true, true);
        }

        // One-shot write used by --apply. The flags are meant to outlive the
        // process, so they are not registered for the exit cleanup.
        public static ApplyResult ApplyOnce(JObj payload)
        {
            return Apply(payload, false, true);
        }

        private static ApplyResult Apply(JObj payload, bool track, bool saveBackup)
        {
            lock (Gate)
            {
                EnsureFolders();
                if (track) EnsureOwnedLoaded();

                ApplyResult result = new ApplyResult();
                result.Entries = payload == null ? 0 : payload.Count;

                List<ClientTarget> targets = Discover();
                if (targets.Count == 0)
                {
                    result.Errors.Add(Locale.L("nenhum ClientSettings encontrado", "no ClientSettings found", "ningún ClientSettings encontrado"));
                    return result;
                }

                // An empty target has nothing worth preserving. Skipping the
                // folder keeps automatic backups pointing at a state that
                // actually contains flags instead of the clean file written
                // when the app closed.
                bool makeBackup = saveBackup && HasBackupContent(targets);
                if (makeBackup)
                {
                    try
                    {
                        result.BackupFolder = NewBackupFolder();
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add("backup: " + ex.Message);
                        return result;
                    }
                }

                List<object> manifest = new List<object>();
                HashSet<string> changed = new HashSet<string>(StringComparer.Ordinal);

                for (int i = 0; i < targets.Count; i++)
                {
                    ClientTarget target = targets[i];
                    try
                    {
                        if (makeBackup)
                        {
                            string backup = Backup(target, result.BackupFolder);

                            JObj item = new JObj();
                            item["target"] = target.Path;
                            if (backup != null)
                            {
                                item["backup"] = backup;
                                item["existed"] = true;
                            }
                            else
                            {
                                item["existed"] = false;
                            }
                            manifest.Add(item);
                        }

                        Write(target, payload, result, changed, track);
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add(target.Label + ": " + ex.Message);
                    }
                }

                if (makeBackup)
                {
                    try
                    {
                        JObj root = new JObj();
                        root["created"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                        root["entries"] = (long)result.Entries;
                        root["files"] = manifest;
                        File.WriteAllText(Path.Combine(result.BackupFolder, "manifest.json"),
                            Json.Write(root, true), new UTF8Encoding(false));
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add("manifest: " + ex.Message);
                    }
                }

                _lastPayload = payload;
                Remember(targets, result.Written);
                if (track) SaveOwned();
                return result;
            }
        }

        // Two applies inside the same second must not share a folder, or the
        // second one would overwrite the original files of the first.
        private static string NewBackupFolder()
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string folder = Path.Combine(BackupDir, stamp);

            int suffix = 1;
            while (Directory.Exists(folder))
                folder = Path.Combine(BackupDir, stamp + "-" + suffix++);

            Directory.CreateDirectory(folder);
            return folder;
        }

        private static string Backup(ClientTarget target, string folder)
        {
            if (!File.Exists(target.Path)) return null;

            string name = target.Owner.Replace('\\', '_').Replace('/', '_') + ".json";
            File.Copy(target.Path, Path.Combine(folder, name), true);
            return name;
        }

        // True when at least one target has an actual key. "{}" and whitespace
        // count as empty: backing those up only creates noise (empty copies
        // are useless and would hide the latest real snapshot).
        private static bool HasBackupContent(List<ClientTarget> targets)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                try
                {
                    if (!File.Exists(targets[i].Path)) continue;

                    string text = File.ReadAllText(targets[i].Path).Trim();
                    if (text.Length > 2 && text.IndexOf('"') >= 0) return true;
                }
                catch (Exception)
                {
                }
            }
            return false;
        }

        public static JObj Merge(JObj existing, JObj payload)
        {
            JObj merged = new JObj();
            if (existing != null)
                foreach (KeyValuePair<string, object> pair in existing)
                    SetFlag(merged, pair.Key, pair.Value);
            if (payload != null)
                foreach (KeyValuePair<string, object> pair in payload)
                    SetFlag(merged, pair.Key, pair.Value);
            return merged;
        }

        // When the payload carries the uncap overlay, stale TaskSchedulerTargetFps
        // variants and old FPS flags are dropped from the file instead of being
        // left beside the new values (Roblox reads both prefixes as one flag).
        // Tested by the selftest.
        public static JObj MergeForWrite(JObj existing, JObj payload)
        {
            bool uncap = existing != null && GlobalSettings.HasUncapFlags(payload);

            JObj baseMap = existing;
            if (uncap)
            {
                baseMap = new JObj();
                foreach (KeyValuePair<string, object> pair in existing)
                {
                    if (GlobalSettings.IsObsoleteExistingKey(pair.Key)) continue;
                    SetFlag(baseMap, pair.Key, pair.Value);
                }
            }
            return Merge(baseMap, payload);
        }

        // Roblox matches flag names case-insensitively, so "DFIntRaknet..." and
        // "DFIntRakNet..." fight over the same flag. Keep a single key, with the
        // spelling of the newest write.
        private static void SetFlag(JObj map, string key, object value)
        {
            string previous = null;
            foreach (string existing in map.Keys)
            {
                if (string.Equals(existing, key, StringComparison.OrdinalIgnoreCase))
                {
                    previous = existing;
                    break;
                }
            }

            if (previous != null && !string.Equals(previous, key, StringComparison.Ordinal))
                map.Remove(previous);
            map[key] = value;
        }

        private static void Write(ClientTarget target, JObj payload, ApplyResult result,
            HashSet<string> changed, bool track)
        {
            JObj existing = new JObj();

            if (File.Exists(target.Path))
            {
                string text = File.ReadAllText(target.Path);
                if (text.Trim().Length > 0)
                {
                    try
                    {
                        existing = Json.ParseObject(text);
                    }
                    catch (FormatException)
                    {
                        // Broken file: keep a copy, then rebuild clean.
                        string salvage = target.Path + ".broken-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                        File.Copy(target.Path, salvage, true);
                        result.Errors.Add(target.Label + ": " + Locale.L(
                            "JSON inválido, cópia em ", "invalid JSON, copy at ", "JSON inválido, copia en ") +
                            Path.GetFileName(salvage));
                        existing = new JObj();
                    }
                }
            }

            CollectChanges(existing, payload, result.Changes, changed);

            if (track && payload != null)
            {
                bool migrate = !_journalExisted && LooksApplied(existing, payload);
                foreach (KeyValuePair<string, object> pair in payload)
                    RecordOriginal(target.Path, existing, pair.Key, pair.Value, migrate);

                // Restore/remove keys this session wrote that are no longer in
                // the payload: otherwise a flag unchecked before applying would
                // linger in the file.
                ReleaseUnused(target.Path, existing, payload);
            }

            JObj merged = MergeForWrite(existing, payload);

            string directory = Path.GetDirectoryName(target.Path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            // Atomic: a crash or a second writer must not leave Roblox with a
            // truncated settings file.
            Library.WriteAtomic(target.Path, Json.Write(merged, true));
            result.Files++;
            result.Written.Add(target.Path);
        }

        // ---------- exit cleanup journal ----------

        // The journal remembers which flags this session touched and their
        // original values. It lets a flag removed from the set disappear from
        // the file immediately; the exit itself clears every managed target.
        private static void EnsureOwnedLoaded()
        {
            if (_ownedLoaded) return;
            _ownedLoaded = true;

            try
            {
                if (!File.Exists(JournalPath)) return;
                _journalExisted = true;

                string text = File.ReadAllText(JournalPath);
                if (text.Trim().Length == 0) return;

                JObj root = Json.ParseObject(text);
                JObj targets = root["targets"] as JObj;
                if (targets == null) return;

                foreach (KeyValuePair<string, object> pair in targets)
                {
                    JObj item = pair.Value as JObj;
                    if (item == null) continue;

                    OwnedTarget record = new OwnedTarget();

                    JObj keys = item["keys"] as JObj;
                    if (keys != null)
                    {
                        foreach (KeyValuePair<string, object> entry in keys)
                        {
                            JObj value = entry.Value as JObj;
                            if (value == null) continue;

                            OriginalValue original = new OriginalValue();
                            original.Present = value["present"] is bool && (bool)value["present"];
                            original.Value = value["value"];
                            record.Keys[entry.Key] = original;
                        }
                    }

                    if (record.Keys.Count > 0) Owned[pair.Key] = record;
                }
            }
            catch (Exception)
            {
                // A broken journal must not stop the app: write a fresh one on
                // the next apply.
                Owned.Clear();
                _journalExisted = false;
            }
        }

        private static void SaveOwned()
        {
            if (!_ownedDirty) return;
            _ownedDirty = false;

            try
            {
                JObj root = new JObj();
                root["version"] = 1L;

                JObj targets = new JObj();
                int count = 0;
                foreach (KeyValuePair<string, OwnedTarget> pair in Owned)
                {
                    if (pair.Value.Keys.Count == 0) continue;

                    JObj item = new JObj();

                    JObj keys = new JObj();
                    foreach (KeyValuePair<string, OriginalValue> entry in pair.Value.Keys)
                    {
                        JObj value = new JObj();
                        value["present"] = entry.Value.Present;
                        if (entry.Value.Present) value["value"] = entry.Value.Value;
                        keys[entry.Key] = value;
                    }
                    item["keys"] = keys;
                    targets[pair.Key] = item;
                    count++;
                }

                if (count == 0)
                {
                    DeleteJournal();
                    return;
                }

                root["targets"] = targets;
                EnsureFolders();
                Library.WriteAtomic(JournalPath, Json.Write(root, true));
                _journalExisted = true;
            }
            catch (Exception)
            {
                // Keeping the flags alive is better than failing the apply.
                _ownedDirty = true;
            }
        }

        private static void RecordOriginal(string path, JObj existing, string key,
            object incoming, bool migrate)
        {
            OwnedTarget record;
            if (!Owned.TryGetValue(path, out record))
            {
                record = new OwnedTarget();
                Owned[path] = record;
            }

            if (record.Keys.ContainsKey(key)) return;

            string actual = FindKey(existing, key);
            OriginalValue original = new OriginalValue();

            if (migrate)
            {
                // Older builds wrote the current set and never removed it.
                // Treat the whole set as ours so closing this build cleans it.
                original.Present = false;
            }
            else if (actual != null)
            {
                original.Present = true;
                original.Value = existing[actual];
            }

            record.Keys[key] = original;
            _ownedDirty = true;
        }

        // True when the file already looks like a previous BRStrap apply: most
        // of the payload is present with the same value. Used once, on the
        // first run after this cleanup was added.
        private static bool LooksApplied(JObj existing, JObj payload)
        {
            if (existing == null || payload == null || payload.Count == 0) return false;

            int matched = 0;
            foreach (KeyValuePair<string, object> pair in payload)
            {
                string actual = FindKey(existing, pair.Key);
                if (actual == null) continue;
                if (SameValue(existing[actual], pair.Value)) matched++;
            }

            return matched >= 3 && matched * 2 >= payload.Count;
        }

        private static void ReleaseUnused(string path, JObj existing, JObj payload)
        {
            OwnedTarget record;
            if (!Owned.TryGetValue(path, out record)) return;

            List<string> drop = null;
            foreach (KeyValuePair<string, OriginalValue> pair in record.Keys)
            {
                if (payload != null && FindKey(payload, pair.Key) != null) continue;

                RestoreValue(existing, pair.Key, pair.Value);
                if (drop == null) drop = new List<string>();
                drop.Add(pair.Key);
            }

            if (drop == null) return;

            for (int i = 0; i < drop.Count; i++) record.Keys.Remove(drop[i]);
            if (record.Keys.Count == 0) Owned.Remove(path);
            _ownedDirty = true;
        }

        private static void RestoreValue(JObj map, string key, OriginalValue original)
        {
            string actual = FindKey(map, key);
            if (!original.Present)
            {
                if (actual != null) map.Remove(actual);
                return;
            }

            if (actual != null && !string.Equals(actual, key, StringComparison.Ordinal))
                map.Remove(actual);
            map[key] = original.Value;
        }

        private static string FindKey(JObj map, string key)
        {
            if (map == null) return null;
            foreach (string existing in map.Keys)
                if (string.Equals(existing, key, StringComparison.OrdinalIgnoreCase))
                    return existing;
            return null;
        }

        private static bool SameValue(object left, object right)
        {
            if (left == null || right == null) return left == null && right == null;

            try
            {
                return string.Equals(Json.Write(left, false), Json.Write(right, false),
                    StringComparison.Ordinal);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void DeleteJournal()
        {
            _ownedDirty = false;
            try
            {
                if (File.Exists(JournalPath)) File.Delete(JournalPath);
            }
            catch (Exception)
            {
            }
        }

        public static int Release(out List<string> errors)
        {
            lock (Gate)
            {
                errors = new List<string>();

                // Only touch the locations Discover knows about. The journal is
                // user-writable data and must not be able to point the cleanup
                // at an arbitrary file.
                HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<ClientTarget> targets = Discover();
                for (int i = 0; i < targets.Count; i++) paths.Add(targets[i].Path);

                int removed = 0;
                foreach (string path in paths)
                {
                    try
                    {
                        if (!File.Exists(path)) continue;

                        string text = File.ReadAllText(path);
                        if (text.Trim().Length == 0) continue;

                        JObj existing;
                        bool broken = false;
                        try
                        {
                            existing = Json.ParseObject(text);
                        }
                        catch (FormatException)
                        {
                            string salvage = path + ".broken-" +
                                DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                            File.Copy(path, salvage, true);
                            errors.Add(path + ": " + Locale.L(
                                "JSON inválido, cópia em ", "invalid JSON, copy at ", "JSON inválido, copia en ") +
                                Path.GetFileName(salvage));
                            existing = new JObj();
                            broken = true;
                        }

                        if (!broken && existing.Count == 0) continue;

                        removed += existing.Count;

                        // Closing is the opposite of applying: the next Roblox
                        // started without BRStrap must see no flags at all.
                        Library.WriteAtomic(path, Json.Write(new JObj(), true));
                        Stamps.Clear();
                    }
                    catch (Exception ex)
                    {
                        errors.Add(path + ": " + ex.Message);
                    }
                }

                Owned.Clear();
                _ownedLoaded = true;
                _ownedDirty = false;
                DeleteJournal();
                _lastPayload = null;
                Stamps.Clear();
                return removed;
            }
        }

        // A flag only counts as changed when it already existed in the file and
        // the value really differs. New keys are additions, not changes.
        // Roblox treats flag names case-insensitively, so the existing key
        // is looked up the same way MergeForWrite matches it.
        internal static void CollectChanges(JObj existing, JObj payload,
            IList<FlagChange> changes, HashSet<string> seen)
        {
            if (existing == null || payload == null) return;

            foreach (KeyValuePair<string, object> pair in payload)
            {
                string existingKey = FindKey(existing, pair.Key);
                if (existingKey == null) continue;

                string before = ValueText(existing[existingKey]);
                string after = ValueText(pair.Value);
                if (string.Equals(before, after, StringComparison.Ordinal)) continue;
                if (seen != null && !seen.Add(existingKey)) continue;

                changes.Add(new FlagChange
                {
                    Name = pair.Key,
                    Before = before,
                    After = after
                });
            }
        }

        private static string ValueText(object value)
        {
            if (value == null) return "null";
            if (value is bool) return (bool)value ? "true" : "false";
            if (value is long) return ((long)value).ToString(CultureInfo.InvariantCulture);
            if (value is int) return ((int)value).ToString(CultureInfo.InvariantCulture);
            if (value is double) return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static void Remember(List<ClientTarget> targets, List<string> written)
        {
            Stamps.Clear();
            HashSet<string> success = new HashSet<string>(written, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < targets.Count; i++)
            {
                if (!success.Contains(targets[i].Path)) continue;

                try
                {
                    FileInfo info = new FileInfo(targets[i].Path);
                    if (info.Exists) Stamps[targets[i].Path] = info.LastWriteTimeUtc.Ticks + ":" + info.Length;
                }
                catch (IOException)
                {
                }
            }
        }

        public static bool NeedsReapply(out string reason)
        {
            lock (Gate)
            {
                reason = null;
                if (_lastPayload == null) return false;

                List<ClientTarget> targets = Discover();
                for (int i = 0; i < targets.Count; i++)
                {
                    string stamp;
                    try
                    {
                        FileInfo info = new FileInfo(targets[i].Path);
                        if (!info.Exists)
                        {
                            reason = Locale.L("arquivo sumiu: ", "file disappeared: ", "archivo desapareció: ") +
                    targets[i].Label;
                            return true;
                        }
                        stamp = info.LastWriteTimeUtc.Ticks + ":" + info.Length;
                    }
                    catch (IOException)
                    {
                        continue;
                    }

                    string known;
                    if (!Stamps.TryGetValue(targets[i].Path, out known) || known != stamp)
                    {
                        reason = Locale.L("alterado: ", "changed: ", "modificado: ") + targets[i].Label;
                        return true;
                    }
                }
                return false;
            }
        }

        public static ApplyResult Reapply()
        {
            lock (Gate)
            {
                if (_lastPayload == null) return new ApplyResult();
                // Automatic reapply is restoring the app's own state; it must
                // not create a backup folder on every retry.
                return Apply(_lastPayload, true, false);
            }
        }

        // Manual snapshot from the Backups section. Copies the current
        // ClientAppSettings targets into a new timestamped folder with a
        // manifest, exactly like the automatic pre-write backups. There is no
        // restore path anymore: a saved backup is only a file copy to keep or
        // inspect (restoring could recreate old Roblox version folders or
        // write flags back after the app was cleaned).
        public static string SaveBackup(out List<string> errors)
        {
            errors = new List<string>();
            lock (Gate)
            {
                List<ClientTarget> targets = Discover();
                if (targets.Count == 0)
                {
                    errors.Add(Locale.L("nenhum ClientSettings encontrado", "no ClientSettings found", "ningún ClientSettings encontrado"));
                    return string.Empty;
                }

                if (!HasBackupContent(targets))
                {
                    errors.Add(Locale.L("não há flags nos ClientAppSettings para salvar em backup",
                        "there are no flags in ClientAppSettings to back up",
                        "no hay flags en ClientAppSettings para guardar en copia"));
                    return string.Empty;
                }

                string folder;
                try
                {
                    EnsureFolders();
                    folder = NewBackupFolder();
                }
                catch (Exception ex)
                {
                    errors.Add("backup: " + ex.Message);
                    return string.Empty;
                }

                List<object> manifest = new List<object>();
                for (int i = 0; i < targets.Count; i++)
                {
                    ClientTarget target = targets[i];
                    try
                    {
                        string backup = Backup(target, folder);
                        JObj item = new JObj();
                        item["target"] = target.Path;
                        if (backup != null)
                        {
                            item["backup"] = backup;
                            item["existed"] = true;
                        }
                        else
                        {
                            item["existed"] = false;
                        }
                        manifest.Add(item);
                    }
                    catch (Exception ex)
                    {
                        errors.Add(target.Label + ": " + ex.Message);
                    }
                }
                try
                {
                    JObj root = new JObj();
                    root["created"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                    root["files"] = manifest;
                    File.WriteAllText(Path.Combine(folder, "manifest.json"),
                        Json.Write(root, true), new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    errors.Add("manifest: " + ex.Message);
                    try { Directory.Delete(folder, true); } catch (Exception) { }
                    return string.Empty;
                }
                return folder;
            }
        }
    }
}
