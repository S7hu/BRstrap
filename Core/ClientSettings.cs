// Where flags land and how they get there: merge, backup, restore, watchdog.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        public static string RobloxRoot { get { return Path.Combine(LocalAppData, "Roblox"); } }
        public static string BloxstrapRoot { get { return Path.Combine(LocalAppData, "Bloxstrap"); } }

        public static string AppDir { get { return Path.Combine(LocalAppData, "BRStrap"); } }
        public static string BackupDir { get { return Path.Combine(AppDir, "backups"); } }
        public static string PresetDir { get { return Path.Combine(AppDir, "presets"); } }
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

            AddPair(list, Path.Combine(RobloxRoot, "ClientSettings"), "Roblox (shared)", "roblox-shared");

            string versions = Path.Combine(RobloxRoot, "Versions");
            if (Directory.Exists(versions))
            {
                string[] dirs;
                try
                {
                    dirs = Directory.GetDirectories(versions, "version-*");
                }
                catch (IOException)
                {
                    dirs = new string[0];
                }
                catch (UnauthorizedAccessException)
                {
                    dirs = new string[0];
                }

                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string settings = Path.Combine(dirs[i], "ClientSettings");
                    if (!Directory.Exists(settings)) continue;
                    AddPair(list, settings, "Roblox " + Path.GetFileName(dirs[i]),
                        "roblox-" + Path.GetFileName(dirs[i]));
                }
            }

            AddPair(list, Path.Combine(BloxstrapRoot, "ClientSettings"), "Bloxstrap", "bloxstrap");

            return list;
        }

        private static void AddPair(List<ClientTarget> list, string folder, string label, string owner)
        {
            if (!Directory.Exists(folder)) return;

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

        // Backups and manifests are local data. Never copy to or delete a path
        // outside the folders the app manages, even if the JSON was edited.
        private static bool IsManagedTarget(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;

            string full;
            try { full = Path.GetFullPath(path); }
            catch (Exception) { return false; }

            string name = Path.GetFileName(full);
            if (!string.Equals(name, "ClientAppSettings.json", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(name, "ClientAppSettings.txt", StringComparison.OrdinalIgnoreCase))
                return false;

            string dir = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(dir)) return false;

            if (string.Equals(dir, Path.GetFullPath(Path.Combine(RobloxRoot, "ClientSettings")),
                    StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(dir, Path.GetFullPath(Path.Combine(BloxstrapRoot, "ClientSettings")),
                    StringComparison.OrdinalIgnoreCase))
                return true;

            string versions = Path.GetFullPath(Path.Combine(RobloxRoot, "Versions"));
            if (!dir.StartsWith(versions + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                return false;

            string[] parts = dir.Substring(versions.Length + 1).Split(Path.DirectorySeparatorChar);
            return parts.Length == 2 &&
                parts[0].StartsWith("version-", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(parts[1], "ClientSettings", StringComparison.OrdinalIgnoreCase);
        }

        public static string Describe()
        {
            List<ClientTarget> list = Discover();
            if (list.Count == 0) return "nenhum ClientSettings encontrado";
            return list.Count + " arquivo(s) alvo";
        }

        public static ApplyResult Apply(JObj payload)
        {
            return Apply(payload, false, true, true);
        }

        // stripManaged forces the BRStrap-managed optimization keys out of the
        // files even when the payload no longer carries them (turning the
        // "otimizacao completa" option off).
        public static ApplyResult Apply(JObj payload, bool stripManaged)
        {
            return Apply(payload, stripManaged, true, true);
        }

        // One-shot write used by --apply. The flags are meant to outlive the
        // process, so they are not registered for the exit cleanup.
        public static ApplyResult ApplyOnce(JObj payload)
        {
            return Apply(payload, false, false, true);
        }

        private static ApplyResult Apply(JObj payload, bool stripManaged, bool track, bool saveBackup)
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
                    result.Errors.Add("nenhum ClientSettings encontrado");
                    return result;
                }

                // An empty target has nothing worth preserving. Skipping the
                // folder keeps "Restaurar backup" pointing at a state that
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

                        Write(target, payload, result, changed, stripManaged, track);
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
        // count as empty: backing those up only creates noise and makes the
        // restore button target the clean file written on exit.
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

        // Restoring a backup full of "{}" would only clear the flags again.
        // Walk past those folders so the restore button finds real content.
        private static bool ManifestHasContent(string folder, JObj manifest)
        {
            List<object> files = manifest["files"] as List<object>;
            if (files == null) return false;

            for (int i = 0; i < files.Count; i++)
            {
                JObj item = files[i] as JObj;
                if (item == null) continue;

                string backup = item["backup"] as string;
                if (backup == null) continue;

                try
                {
                    string source = Path.Combine(folder, backup);
                    if (!File.Exists(source)) continue;

                    string text = File.ReadAllText(source).Trim();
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
        // The optimization keys are BRStrap-managed too: they are dropped when
        // the payload carries them (so stale values do not survive) or when the
        // caller forces it (option turned off). Tested by the selftest.
        public static JObj MergeForWrite(JObj existing, JObj payload)
        {
            return MergeForWrite(existing, payload, false);
        }

        public static JObj MergeForWrite(JObj existing, JObj payload, bool stripManaged)
        {
            bool uncap = existing != null && GlobalSettings.HasUncapFlags(payload);
            bool stripOptimization = existing != null &&
                (stripManaged || ContainsOptimizationFlags(payload));

            JObj baseMap = existing;
            if (uncap || stripOptimization)
            {
                baseMap = new JObj();
                foreach (KeyValuePair<string, object> pair in existing)
                {
                    if (stripOptimization && Optimizer.IsOptimizationKey(pair.Key)) continue;
                    if (uncap && GlobalSettings.IsObsoleteExistingKey(pair.Key)) continue;
                    SetFlag(baseMap, pair.Key, pair.Value);
                }
            }
            return Merge(baseMap, payload);
        }

        private static bool ContainsOptimizationFlags(JObj payload)
        {
            if (payload == null) return false;
            foreach (string key in payload.Keys)
                if (Optimizer.IsOptimizationKey(key)) return true;
            return false;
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
            HashSet<string> changed, bool stripManaged, bool track)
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
                        result.Errors.Add(target.Label + ": JSON inválido, copia em " +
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

                if (!stripManaged)
                    ReleaseUnused(target.Path, existing, payload);
            }

            JObj merged = MergeForWrite(existing, payload, stripManaged);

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

        // Explicit undo (Restaurar backup): the journal no longer describes
        // the files, so the next exit must not write over the restored state.
        private static void ForgetApplied()
        {
            Owned.Clear();
            _ownedLoaded = true;
            _ownedDirty = false;
            DeleteJournal();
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
                            errors.Add(path + ": JSON inválido, copia em " +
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
                            reason = "arquivo sumiu: " + targets[i].Label;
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
                        reason = "alterado: " + targets[i].Label;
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
                return Apply(_lastPayload, false, true, false);
            }
        }

        public static List<string> RestoreLatest(out List<string> errors)
        {
            lock (Gate) return RestoreLatestLocked(out errors);
        }

        private static List<string> RestoreLatestLocked(out List<string> errors)
        {
            errors = new List<string>();
            List<string> restored = new List<string>();

            if (!Directory.Exists(BackupDir))
            {
                errors.Add("nenhuma pasta de backup");
                return restored;
            }

            string[] folders;
            try
            {
                folders = Directory.GetDirectories(BackupDir);
            }
            catch (Exception ex)
            {
                errors.Add("backups: " + ex.Message);
                return restored;
            }

            if (folders.Length == 0)
            {
                errors.Add("nenhum backup gravado");
                return restored;
            }

            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);

            // A failed apply can leave a folder without a manifest; walk back
            // until one with a readable manifest is found.
            string newest = null;
            JObj manifest = null;
            for (int f = folders.Length - 1; f >= 0 && manifest == null; f--)
            {
                string manifestPath = Path.Combine(folders[f], "manifest.json");
                if (!File.Exists(manifestPath)) continue;

                try
                {
                    JObj candidate = Json.ParseObject(File.ReadAllText(manifestPath));
                    if (!ManifestHasContent(folders[f], candidate)) continue;
                    manifest = candidate;
                    newest = folders[f];
                }
                catch (FormatException)
                {
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (Exception)
                {
                    // A malformed manifest must not crash the settings page.
                }
            }

            if (manifest == null)
            {
                errors.Add("nenhum backup com flags para restaurar");
                return restored;
            }

            List<object> files = manifest["files"] as List<object>;
            if (files == null)
            {
                errors.Add("manifest sem lista de arquivos");
                return restored;
            }

            for (int i = 0; i < files.Count; i++)
            {
                JObj item = files[i] as JObj;
                if (item == null) continue;

                string target = item["target"] as string;
                string backup = item["backup"] as string;
                if (target == null) continue;
                if (!IsManagedTarget(target))
                {
                    errors.Add("manifesto: alvo inválido");
                    continue;
                }

                // Manifests from older builds have no "existed" key.
                bool existed = !(item["existed"] is bool) || (bool)item["existed"];

                try
                {
                    if (!existed)
                    {
                        if (File.Exists(target))
                        {
                            File.Delete(target);
                            restored.Add(target);
                        }
                        continue;
                    }

                    if (backup == null) continue;

                    string source;
                    try
                    {
                        source = Path.GetFullPath(Path.Combine(newest, backup));
                    }
                    catch (Exception)
                    {
                        errors.Add("manifesto: backup inválido");
                        continue;
                    }

                    string backupRoot = Path.GetFullPath(newest) + Path.DirectorySeparatorChar;
                    if (!source.StartsWith(backupRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add("manifesto: backup inválido");
                        continue;
                    }

                    if (!File.Exists(source))
                    {
                        errors.Add("faltou " + backup);
                        continue;
                    }

                    string directory = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                        Directory.CreateDirectory(directory);
                    Library.WriteAtomic(target, File.ReadAllText(source));
                    restored.Add(target);
                }
                catch (Exception ex)
                {
                    errors.Add(target + ": " + ex.Message);
                }
            }

            // Restoring is an explicit undo: the apply pass must not treat it as
            // stale and write the flags right back. The exit journal would also
            // be stale, because the files no longer hold the applied set.
            Stamps.Clear();
            _lastPayload = null;
            ForgetApplied();
            return restored;
        }
    }
}
