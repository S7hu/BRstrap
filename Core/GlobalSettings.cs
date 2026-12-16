// Roblox's own user settings, stored outside FastFlags in
// GlobalBasicSettings_13.xml. The engine clamps TaskSchedulerTargetFps to 240,
// but the frame rate policy reads FramerateCap directly with no such clamp.
// So the cap above 240 lives here while the FastFlags only keep the zero/user
// cap path enabled:
//   DFIntTaskSchedulerTargetFps=0
//   FFlagApplicationFrameRatePolicy=true
//   FFlagApplicationFrameRateClampToDisplay=false
// The graphics quality level is managed here too: "Modo Desempenho" lowers it
// to the minimum and puts the original value back when turned off.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace BRStrap.Core
{
    public static class GlobalSettings
    {
        public const int DefaultFramerateCap = 240;
        private const string FileName = "GlobalBasicSettings_13.xml";

        public const string TargetFpsFlag = "DFIntTaskSchedulerTargetFps";
        public const string PolicyFlag = "FFlagApplicationFrameRatePolicy";
        public const string ClampFlag = "FFlagApplicationFrameRateClampToDisplay";

        // Old BRStrap files carried these around; they either do not exist in
        // the current client or fight the user cap path. They are removed from
        // the payload and from ClientAppSettings when the uncap is written.
        private static readonly string[] ObsoleteBareNames =
        {
            "TaskSchedulerLimitTargetFpsTo2402",
            "GameBasicSettingsFramerateCap5",
            "TargetRefreshRate"
        };

        // One XML property BRStrap manages, with its own backup entry.
        private sealed class ManagedProp
        {
            public string XmlName;
            public string Key;
            public int Fallback;
            public Regex Pattern;

            public ManagedProp(string xmlName, string key, int fallback)
            {
                XmlName = xmlName;
                Key = key;
                Fallback = fallback;
                Pattern = new Regex(
                    "(<int\\s+name\\s*=\\s*[\\\"']" + Regex.Escape(xmlName) +
                    "[\\\"']\\s*>)([^<]*)(</int>)",
                    RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            }
        }

        private static readonly ManagedProp FramerateProp =
            new ManagedProp("FramerateCap", "framerate", DefaultFramerateCap);

        // The in-game graphics slider. 1 is the lowest level (least detail).
        private static readonly ManagedProp QualityProp =
            new ManagedProp("GraphicsQualityLevel", "quality", 5);

        private static readonly object Gate = new object();

        public static string FilePath
        {
            get { return Path.Combine(ClientSettings.RobloxRoot, FileName); }
        }

        public static string BackupPath
        {
            get { return Path.Combine(ClientSettings.AppDir, "global-settings.json"); }
        }

        public static bool HasBackup
        {
            get
            {
                try { return File.Exists(BackupPath); }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
        }

        // The app restores these values when it closes, so the next open must
        // capture the fresh state as the new "original" baseline.
        public static void ForgetBackup()
        {
            try
            {
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        // ---------- FastFlag uncap overlay (pure, also covered by selftest) ----------

        public static bool HasUncapFlags(JObj payload)
        {
            if (payload == null) return false;
            foreach (string key in payload.Keys)
            {
                if (string.Equals(key, ClampFlag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsForcedTargetKey(string name)
        {
            string bare = MemoryEngine.StripPrefix(name);
            if (string.Equals(bare, "TaskSchedulerTargetFps", StringComparison.OrdinalIgnoreCase))
                return true;

            for (int i = 0; i < ObsoleteBareNames.Length; i++)
            {
                if (string.Equals(bare, ObsoleteBareNames[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // True for keys that must not survive in a ClientAppSettings file that
        // is being written with the uncap overlay (e.g. an old 240/99999 cap).
        public static bool IsObsoleteExistingKey(string name)
        {
            return IsForcedTargetKey(name);
        }

        // Rewrites a payload in place so it drives the policy/user cap path.
        // The real frame limit comes from GlobalBasicSettings_13.xml; this only
        // keeps the engine away from the TaskSchedulerTargetFps clamp of 240.
        public static void ApplyFlags(JObj payload, int cap)
        {
            if (payload == null || cap <= 0) return;

            List<string> remove = new List<string>();
            foreach (string key in payload.Keys)
            {
                if (IsForcedTargetKey(key)) remove.Add(key);
            }
            for (int i = 0; i < remove.Count; i++)
                payload.Remove(remove[i]);

            payload[TargetFpsFlag] = 0L;
            payload[PolicyFlag] = true;
            payload[ClampFlag] = false;
        }

        // ---------- pure XML helpers (also covered by the selftest) ----------

        private static bool TryRead(string xml, Regex pattern, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(xml)) return false;

            Match match = pattern.Match(xml);
            if (!match.Success) return false;

            return int.TryParse(match.Groups[2].Value.Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out value);
        }

        private static string Set(string xml, ManagedProp prop, int value)
        {
            if (xml == null) return null;

            string text = value.ToString(CultureInfo.InvariantCulture);
            if (prop.Pattern.IsMatch(xml))
            {
                return prop.Pattern.Replace(xml, delegate(Match match)
                {
                    return match.Groups[1].Value + text + match.Groups[3].Value;
                });
            }

            int close = xml.IndexOf("</Properties>", StringComparison.OrdinalIgnoreCase);
            if (close < 0) return xml;

            int lineStart = xml.LastIndexOf('\n', close);
            lineStart = lineStart < 0 ? 0 : lineStart + 1;
            string newline = xml.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            string closingIndent = xml.Substring(lineStart, close - lineStart);
            string propIndent = closingIndent + "\t";
            string line = propIndent + "<int name=\"" + prop.XmlName + "\">" + text +
                "</int>" + newline;
            return xml.Insert(lineStart, line);
        }

        private static string Remove(string xml, Regex pattern)
        {
            if (string.IsNullOrEmpty(xml)) return xml;
            return pattern.Replace(xml, string.Empty);
        }

        public static bool TryReadCapText(string xml, out int cap)
        {
            return TryRead(xml, FramerateProp.Pattern, out cap);
        }

        public static string SetCapText(string xml, int cap)
        {
            return Set(xml, FramerateProp, cap);
        }

        public static string RemoveCapText(string xml)
        {
            return Remove(xml, FramerateProp.Pattern);
        }

        public static bool TryReadQualityText(string xml, out int level)
        {
            return TryRead(xml, QualityProp.Pattern, out level);
        }

        public static string SetQualityText(string xml, int level)
        {
            return Set(xml, QualityProp, level);
        }

        public static string RemoveQualityText(string xml)
        {
            return Remove(xml, QualityProp.Pattern);
        }

        // ---------- backup of the values before BRStrap touched them ----------

        private sealed class PropBackup
        {
            public string Path = string.Empty;
            public bool HadValue = true;
            public int Value;
            // Value BRstrap wrote over the original. -1 when the backup came
            // from an older build or was created before the write.
            public int Applied = -1;
        }

        private static JObj LoadBackupRoot()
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

        private static void SaveBackupRoot(JObj root)
        {
            Directory.CreateDirectory(ClientSettings.AppDir);
            Library.WriteAtomic(BackupPath, Json.Write(root, true));
        }

        private static PropBackup ReadBackup(JObj root, ManagedProp prop)
        {
            if (root == null) return null;

            JObj node = root[prop.Key] as JObj;
            // Old flat format: { version, path, hadValue, original } for the cap.
            if (node == null && prop.Key == FramerateProp.Key && root["original"] is long)
                node = root;
            if (node == null) return null;

            PropBackup info = new PropBackup();
            string path = node["path"] as string;
            if (!string.IsNullOrEmpty(path)) info.Path = path;
            if (node["hadValue"] is bool) info.HadValue = (bool)node["hadValue"];
            info.Value = prop.Fallback;
            if (node["original"] is long)
            {
                long value = (long)node["original"];
                if (value >= 0 && value <= int.MaxValue) info.Value = (int)value;
            }
            if (node["applied"] is long)
            {
                long applied = (long)node["applied"];
                if (applied >= 0 && applied <= int.MaxValue) info.Applied = (int)applied;
            }
            return info;
        }

        private static void EnsureBackup(ManagedProp prop, string path, string xml, int applied)
        {
            JObj root = LoadBackupRoot();
            if (ReadBackup(root, prop) != null) return;

            PropBackup info = new PropBackup();
            info.Path = path;

            int current;
            if (TryRead(xml, prop.Pattern, out current))
            {
                info.HadValue = true;
                // Values above Roblox's own cap are leftovers from a
                // previous uncap run, not the user's original setting.
                info.Value = (prop == FramerateProp && current > DefaultFramerateCap)
                    ? DefaultFramerateCap
                    : current;
            }
            else
            {
                info.HadValue = false;
                info.Value = prop.Fallback;
            }

            JObj node = new JObj();
            node["path"] = info.Path;
            node["hadValue"] = info.HadValue;
            node["original"] = (long)info.Value;
            node["applied"] = (long)applied;
            root["version"] = (long)3;
            root[prop.Key] = node;
            SaveBackupRoot(root);
        }

        // A backup left by an earlier close is only authoritative while the
        // XML still holds what BRstrap wrote. If it was already restored, the
        // next session can capture a fresh baseline; if the user changed the
        // cap to another normal value in the meantime, that value is the new
        // original. Values above the Roblox cap are treated as BRstrap residue.
        public static void ReconcileBackup()
        {
            lock (Gate)
            {
                try
                {
                    if (!File.Exists(BackupPath)) return;

                    JObj root = LoadBackupRoot();
                    PropBackup cap = ReadBackup(root, FramerateProp);
                    if (cap == null) return;
                    if (!File.Exists(FilePath)) return;

                    string xml = File.ReadAllText(FilePath);
                    int current;
                    if (!TryRead(xml, FramerateProp.Pattern, out current)) return;

                    if (current == cap.Value)
                    {
                        ForgetBackup();
                        return;
                    }
                    if (current > DefaultFramerateCap) return;
                    if (cap.Applied >= 0 && current == cap.Applied) return;

                    // Old backups have no "applied" value; keep them instead of
                    // guessing and losing the real original.
                    if (cap.Applied < 0) return;

                    ForgetBackup();
                }
                catch (Exception)
                {
                }
            }
        }

        private static string WriteProp(string xml, ManagedProp prop, int value,
            string path, IList<string> errors)
        {
            try
            {
                EnsureBackup(prop, path, xml, value);
            }
            catch (Exception ex)
            {
                // Without the original safely on disk, changing the XML would
                // make the change impossible to undo. Skip this property.
                if (errors != null) errors.Add("backup do GlobalBasicSettings: " + ex.Message);
                return xml;
            }

            int current;
            bool has = TryRead(xml, prop.Pattern, out current);
            if (has && current == value) return xml;

            string updated = Set(xml, prop, value);
            if (updated == xml && !has && errors != null)
                errors.Add("GlobalBasicSettings: " + prop.XmlName + " não encontrado");
            return updated;
        }

        private static string RestoreProp(string xml, ManagedProp prop, IList<string> errors)
        {
            PropBackup info = ReadBackup(LoadBackupRoot(), prop);
            if (info == null) return xml;

            int current;
            if (info.HadValue)
            {
                if (TryRead(xml, prop.Pattern, out current) && current == info.Value)
                    return xml;
                return Set(xml, prop, info.Value);
            }
            return Remove(xml, prop.Pattern);
        }

        // ---------- live file access ----------

        // cap > 0 writes FramerateCap (the effective uncap); optimize lowers the
        // graphics quality. Turning each one off puts the original value back.
        // force writes even while Roblox is open (explicit user action); the
        // watchdog only writes with the client closed so the client cannot
        // overwrite the XML when it saves its settings on exit.
        public static bool Sync(int cap, bool optimize, bool force, IList<string> errors)
        {
            lock (Gate)
            {
                try
                {
                    if (!force && RobloxClient.Running() != 0) return false;

                    string path = FilePath;
                    if (!File.Exists(path))
                    {
                        if (force && errors != null)
                            errors.Add("GlobalBasicSettings_13.xml não encontrado");
                        return false;
                    }

                    string text = File.ReadAllText(path);
                    string updated = text;

                    if (cap > 0) updated = WriteProp(updated, FramerateProp, cap, path, errors);
                    else updated = RestoreProp(updated, FramerateProp, errors);

                    if (optimize) updated = WriteProp(updated, QualityProp, 1, path, errors);
                    else updated = RestoreProp(updated, QualityProp, errors);

                    if (updated == text) return false;
                    Library.WriteAtomic(path, updated);
                    return true;
                }
                catch (Exception ex)
                {
                    if (errors != null) errors.Add("GlobalBasicSettings: " + ex.Message);
                    return false;
                }
            }
        }

        public static bool RestoreOriginal(bool force, IList<string> errors)
        {
            lock (Gate)
            {
                try
                {
                    if (!File.Exists(BackupPath)) return false;
                    if (!force && RobloxClient.Running() != 0) return false;

                    JObj root = LoadBackupRoot();
                    PropBackup cap = ReadBackup(root, FramerateProp);
                    PropBackup quality = ReadBackup(root, QualityProp);
                    if (cap == null && quality == null) return false;

                    string path = cap != null && !string.IsNullOrEmpty(cap.Path)
                        ? cap.Path
                        : FilePath;
                    if (!File.Exists(path)) return false;

                    string text = File.ReadAllText(path);
                    string updated = text;
                    if (cap != null) updated = RestoreProp(updated, FramerateProp, errors);
                    if (quality != null) updated = RestoreProp(updated, QualityProp, errors);

                    if (updated == text) return false;
                    Library.WriteAtomic(path, updated);
                    return true;
                }
                catch (Exception ex)
                {
                    if (errors != null) errors.Add("GlobalBasicSettings: " + ex.Message);
                    return false;
                }
            }
        }
    }
}
