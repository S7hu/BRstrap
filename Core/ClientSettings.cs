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
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Stamps =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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

        public static string Describe()
        {
            List<ClientTarget> list = Discover();
            if (list.Count == 0) return "nenhum ClientSettings encontrado";
            return list.Count + " arquivo(s) alvo";
        }

        public static ApplyResult Apply(JObj payload)
        {
            lock (Gate)
            {
                EnsureFolders();

                ApplyResult result = new ApplyResult();
                result.Entries = payload == null ? 0 : payload.Count;

                List<ClientTarget> targets = Discover();
                if (targets.Count == 0)
                {
                    result.Errors.Add("nenhum ClientSettings encontrado");
                    return result;
                }

                try
                {
                    result.BackupFolder = NewBackupFolder();
                }
                catch (Exception ex)
                {
                    result.Errors.Add("backup: " + ex.Message);
                    return result;
                }

                List<object> manifest = new List<object>();
                HashSet<string> changed = new HashSet<string>(StringComparer.Ordinal);

                for (int i = 0; i < targets.Count; i++)
                {
                    ClientTarget target = targets[i];
                    try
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

                        Write(target, payload, result, changed);
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add(target.Label + ": " + ex.Message);
                    }
                }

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

                _lastPayload = payload;
                Remember(targets);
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
            HashSet<string> changed)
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
                        result.Errors.Add(target.Label + ": JSON invalido, copia em " +
                            Path.GetFileName(salvage));
                        existing = new JObj();
                    }
                }
            }

            CollectChanges(existing, payload, result.Changes, changed);
            JObj merged = Merge(existing, payload);

            string directory = Path.GetDirectoryName(target.Path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            // Atomic: a crash or a second writer must not leave Roblox with a
            // truncated settings file.
            Library.WriteAtomic(target.Path, Json.Write(merged, true));
            result.Files++;
            result.Written.Add(target.Path);
        }

        // A flag only counts as changed when it already existed in the file and
        // the value really differs. New keys are additions, not changes.
        internal static void CollectChanges(JObj existing, JObj payload,
            IList<FlagChange> changes, HashSet<string> seen)
        {
            if (existing == null || payload == null) return;

            foreach (KeyValuePair<string, object> pair in payload)
            {
                if (!existing.Has(pair.Key)) continue;

                string before = ValueText(existing[pair.Key]);
                string after = ValueText(pair.Value);
                if (string.Equals(before, after, StringComparison.Ordinal)) continue;
                if (seen != null && !seen.Add(pair.Key)) continue;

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

        private static void Remember(List<ClientTarget> targets)
        {
            Stamps.Clear();
            for (int i = 0; i < targets.Count; i++)
            {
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
                return Apply(_lastPayload);
            }
        }

        public static List<string> RestoreLatest(out List<string> errors)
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
                    manifest = Json.ParseObject(File.ReadAllText(manifestPath));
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
            }

            if (manifest == null)
            {
                errors.Add("nenhum backup com manifest legivel");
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

                    string source = Path.Combine(newest, backup);
                    if (!File.Exists(source))
                    {
                        errors.Add("faltou " + backup);
                        continue;
                    }

                    string directory = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                        Directory.CreateDirectory(directory);
                    File.Copy(source, target, true);
                    restored.Add(target);
                }
                catch (Exception ex)
                {
                    errors.Add(target + ": " + ex.Message);
                }
            }

            // The watcher must not reapply the flags we just undid.
            Stamps.Clear();
            _lastPayload = null;
            return restored;
        }
    }
}
