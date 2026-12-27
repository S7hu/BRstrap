// Reads/writes Roblox's own GlobalBasicSettings_13.xml for the frame cap and
// graphics quality. Caps up to 240 use the in-game cap stored here with
// DFIntTaskSchedulerTargetFps at 0; above 240 the scheduler flag itself carries
// the cap (see ApplyFlags). The original values are saved and restored when
// the mode is turned off or the app closes.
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

        // Level 1 is the lowest manual graphics setting. SavedQualityLevel 0
        // is "Automatic", which lets the client pick quality on its own.
        public const int PerformanceQualityLevel = 1;
        private const string FileName = "GlobalBasicSettings_13.xml";

        public const string TargetFpsFlag = "DFIntTaskSchedulerTargetFps";

        // The task scheduler clamps TaskSchedulerTargetFps to 240, so caps up
        // to that value stay on the in-game/XML path with the flag at its
        // default 0. Above 240 the scheduler flag itself must carry the cap:
        // current clients do not read FramerateCap from the XML on launch, and
        // the old policy/clamp flags are not flags of this client at all.
        public const int SchedulerClampLimit = 240;

        // Old BRStrap files carried these around; they either do not exist in
        // the current client or fight the user cap path. They are removed from
        // the payload and from ClientAppSettings when the cap overlay is written.
        private static readonly string[] ObsoleteBareNames =
        {
            "TaskSchedulerLimitTargetFpsTo2402",
            "GameBasicSettingsFramerateCap5",
            "TargetRefreshRate",
            "ApplicationFrameRatePolicy",
            "ApplicationFrameRateClampToDisplay"
        };

        // One XML property BRStrap manages, with its own backup entry.
        private sealed class ManagedProp
        {
            public string XmlName;
            public string Key;
            public int Fallback;
            public string Tag;
            public Regex Pattern;
            public bool IsBool;

            public ManagedProp(string xmlName, string key, int fallback, string tag, bool isBool)
            {
                XmlName = xmlName;
                Key = key;
                Fallback = fallback;
                Tag = tag;
                IsBool = isBool;
                // Accept int/token/bool on read so a client that serializes the
                // property with the other tag does not get a duplicate entry.
                // Self-closing tags count as the same property (no value yet)
                // so Set replaces them instead of inserting a duplicate.
                string name = Regex.Escape(xmlName);
                string value = "[\\\"']" + name + "[\\\"']";
                Pattern = new Regex(
                    "(?<normal>(?<open><(?<tag>int|token|bool)\\s+name\\s*=\\s*" + value +
                    "\\s*>)(?<value>[^<]*)(?<close></\\k<tag>>))" +
                    "|(?<self><(?<selftag>int|token|bool)\\s+name\\s*=\\s*" + value + "\\s*/>)",
                    RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            }

            public ManagedProp(string xmlName, string key, int fallback, string tag)
                : this(xmlName, key, fallback, tag, false)
            {
            }
        }

        private static readonly ManagedProp FramerateProp =
            new ManagedProp("FramerateCap", "framerate", DefaultFramerateCap, "int");

        // The in-game graphics slider. 1 is the lowest level (least detail).
        private static readonly ManagedProp QualityProp =
            new ManagedProp("GraphicsQualityLevel", "quality", 5, "int");

        // The saved quality the client loads on the next launch. In Roblox 0
        // means "Automatic" (the client picks quality itself); 1..10 are the
        // explicit levels. With GraphicsOptimizationMode=0 (Performance) the
        // 1..3 range is used, so 1 is the lowest explicit level of that range.
        // Both are XML tokens, not ints.
        private static readonly ManagedProp SavedQualityProp =
            new ManagedProp("SavedQualityLevel", "savedQuality", 0, "token");

        private static readonly ManagedProp OptimizationModeProp =
            new ManagedProp("GraphicsOptimizationMode", "optimizationMode", 1, "token");

        // "Modo Desempenho" also forces fullscreen and lowers the stored window
        // size as a fallback for windowed/old sessions, so the Roblox window
        // fills the display without BRstrap changing the Windows resolution
        // (and without writing any FastFlag). This is reversible via the
        // existing backup/restore flow.
        private static readonly ManagedProp FullscreenProp =
            new ManagedProp("Fullscreen", "fullscreen", 0, "bool", true);

        private static readonly ManagedProp[] ManagedProps =
        {
            FramerateProp, QualityProp, SavedQualityProp, OptimizationModeProp, FullscreenProp
        };

        // Written while Modo Desempenho is on. SavedQualityLevel is 1 rather
        // than 0 because 0 means "Automatic" and makes the client ignore the
        // manual quality level; 0 for the optimization mode is Performance.
        private static readonly ManagedProp[] PerformanceProps =
        {
            QualityProp, SavedQualityProp, OptimizationModeProp, FullscreenProp
        };
        private static readonly int[] PerformanceValues =
        {
            PerformanceQualityLevel, PerformanceQualityLevel, 0, 1
        };

        private static readonly Regex StartSizePattern = new Regex(
            "(?<block><Vector2\\s+name\\s*=\\s*[\\\"']StartScreenSize[\\\"']\\s*>[\\s\\S]*?</Vector2>)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex StartSizeXPattern = new Regex(
            "(?<open><X\\s*>)(?<value>[^<]*)(?<close></X>)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex StartSizeYPattern = new Regex(
            "(?<open><Y\\s*>)(?<value>[^<]*)(?<close></Y>)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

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

        // ---------- FastFlag framecap overlay (pure, also covered by selftest) ----------

        // Value the overlay writes for DFIntTaskSchedulerTargetFps: the cap
        // itself above 240, otherwise 0 (client default -> XML/in-game cap).
        public static int SchedulerCapValue(int cap)
        {
            return cap > SchedulerClampLimit ? cap : 0;
        }

        public static bool HasUncapFlags(JObj payload)
        {
            if (payload == null) return false;
            foreach (string key in payload.Keys)
            {
                string bare = MemoryEngine.StripPrefix(key);
                if (string.Equals(bare, "TaskSchedulerTargetFps", StringComparison.OrdinalIgnoreCase))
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

        // Rewrites a payload in place so the stored frame cap drives the client:
        // replaces any TaskSchedulerTargetFps variant and drops the old FPS
        // keys. Caps up to 240 keep the scheduler flag at 0 and rely on the
        // FramerateCap stored in GlobalBasicSettings_13.xml; above 240 the
        // scheduler flag carries the cap itself.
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

            payload[TargetFpsFlag] = (long)SchedulerCapValue(cap);
        }

        // ---------- pure XML helpers (also covered by the selftest) ----------

        private static string FormatValue(ManagedProp prop, int value)
        {
            if (prop != null && prop.IsBool) return value != 0 ? "true" : "false";
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryRead(string xml, Regex pattern, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(xml)) return false;

            Match match = pattern.Match(xml);
            if (!match.Success || !match.Groups["value"].Success) return false;

            string raw = match.Groups["value"].Value.Trim();
            bool b;
            if (bool.TryParse(raw, out b))
            {
                value = b ? 1 : 0;
                return true;
            }
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static string Set(string xml, ManagedProp prop, int value)
        {
            if (xml == null) return null;

            string text = FormatValue(prop, value);
            if (prop.Pattern.IsMatch(xml))
            {
                return prop.Pattern.Replace(xml, delegate(Match match)
                {
                    if (match.Groups["normal"].Success)
                        return match.Groups["open"].Value + text + match.Groups["close"].Value;

                    string tag = match.Groups["selftag"].Value;
                    string open = match.Groups["self"].Value;
                    int slash = open.LastIndexOf('/');
                    open = open.Substring(0, slash).TrimEnd() + ">";
                    return open + text + "</" + tag + ">";
                });
            }

            int close = xml.IndexOf("</Properties>", StringComparison.OrdinalIgnoreCase);
            if (close < 0) return xml;

            int lineStart = xml.LastIndexOf('\n', close);
            lineStart = lineStart < 0 ? 0 : lineStart + 1;
            string newline = xml.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            string closingIndent = xml.Substring(lineStart, close - lineStart);
            string propIndent = closingIndent + "\t";
            string line = propIndent + "<" + prop.Tag + " name=\"" + prop.XmlName + "\">" + text +
                "</" + prop.Tag + ">" + newline;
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

        public static bool TryReadSavedQualityText(string xml, out int level)
        {
            return TryRead(xml, SavedQualityProp.Pattern, out level);
        }

        public static string SetSavedQualityText(string xml, int level)
        {
            return Set(xml, SavedQualityProp, level);
        }

        public static string RemoveSavedQualityText(string xml)
        {
            return Remove(xml, SavedQualityProp.Pattern);
        }

        public static bool TryReadOptimizationModeText(string xml, out int mode)
        {
            return TryRead(xml, OptimizationModeProp.Pattern, out mode);
        }

        public static string SetOptimizationModeText(string xml, int mode)
        {
            return Set(xml, OptimizationModeProp, mode);
        }

        public static string RemoveOptimizationModeText(string xml)
        {
            return Remove(xml, OptimizationModeProp.Pattern);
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
                if (value >= int.MinValue && value <= int.MaxValue) info.Value = (int)value;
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
            PropBackup existing = ReadBackup(root, prop);
            if (existing != null)
            {
                // A backup from the same file is authoritative. A backup
                // pointing at another file (or one that no longer holds the
                // value BRstrap wrote) is stale and is replaced below, so the
                // restore always targets the file that was actually changed.
                if (string.IsNullOrEmpty(existing.Path) ||
                    string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase))
                    return;
                bool oldApplied = false;
                try
                {
                    int oldNow;
                    oldApplied = existing.Applied >= 0 && File.Exists(existing.Path) &&
                        TryRead(File.ReadAllText(existing.Path), prop.Pattern, out oldNow) &&
                        oldNow == existing.Applied;
                }
                catch (Exception)
                {
                    oldApplied = false;
                }
                if (oldApplied) return;
            }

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
        // XML still holds what BRstrap wrote. If every property was already
        // restored, the next session can capture a fresh baseline; a property
        // the user changed to another normal value drops only its own entry.
        // Values above the Roblox cap are treated as BRstrap residue.
        public static void ReconcileBackup()
        {
            lock (Gate)
            {
                try
                {
                    if (!File.Exists(BackupPath)) return;

                    JObj root = LoadBackupRoot();
                    if (!File.Exists(FilePath)) return;
                    string xml = File.ReadAllText(FilePath);

                    bool any = false;
                    bool keep = false;
                    bool dropped = false;
                    int remaining = 0;
                    for (int i = 0; i < ManagedProps.Length; i++)
                    {
                        ManagedProp prop = ManagedProps[i];
                        PropBackup info = ReadBackup(root, prop);
                        if (info == null) continue;
                        any = true;
                        remaining++;

                        int current;
                        bool has = TryRead(xml, prop.Pattern, out current);
                        if (!has)
                        {
                            if (!info.HadValue) continue; // absent before and now
                            keep = true; // original had a value and it is missing
                            continue;
                        }
                        if (info.HadValue && current == info.Value)
                            continue; // restored to the original value
                        if (info.Applied >= 0 && current == info.Applied)
                        {
                            keep = true; // still holds what BRstrap wrote
                            continue;
                        }
                        if (info.Applied < 0)
                        {
                            // Old backups have no "applied" value; keep them
                            // instead of guessing and losing the real original.
                            keep = true;
                            continue;
                        }
                        if (prop == FramerateProp && current > DefaultFramerateCap)
                        {
                            keep = true; // leftover from an uncap run
                            continue;
                        }

                        // Another normal value: the user changed it in the
                        // meantime, so this property's old baseline is stale.
                        root.Remove(prop.Key);
                        remaining--;
                        dropped = true;
                    }

                    // Custom StartScreenSize backup (fullscreen/low-res perf mode).
                    bool hadSize; string originalSize;
                    ReadCustomBackup("startScreenSize", out hadSize, out originalSize);
                    if (hadSize)
                    {
                        any = true;
                        remaining++;
                        int cw, ch, ow = 0, oh = 0;
                        bool hasSize = TryReadStartSizeText(xml, out cw, out ch);
                        string[] parts = (originalSize ?? string.Empty).Split('x');
                        bool origOk = parts.Length == 2 &&
                            int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ow) &&
                            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out oh) &&
                            ow > 0 && oh > 0;
                        if (origOk && hasSize && cw == ow && ch == oh)
                        {
                            root.Remove("startScreenSize");
                            remaining--;
                            dropped = true;
                        }
                        else if (!origOk && !hasSize)
                        {
                            root.Remove("startScreenSize");
                            remaining--;
                            dropped = true;
                        }
                        else
                        {
                            // Still different/missing: keep backup until we can restore safely.
                            keep = true;
                        }
                    }

                    if (!any) return;
                    if (remaining == 0)
                    {
                        ForgetBackup();
                        return;
                    }
                    if (!keep)
                    {
                        // The XML may already look restored, but a running
                        // client can still write back the values BRstrap had
                        // in memory when it exits. Keep the original baseline
                        // until the client is closed.
                        if (RobloxClient.GameRunning() != 0)
                        {
                            if (dropped) SaveBackupRoot(root);
                            return;
                        }
                        ForgetBackup();
                        return;
                    }
                    if (dropped) SaveBackupRoot(root);
                }
                catch (Exception)
                {
                }
            }
        }

        public static bool TryReadFullscreenText(string xml, out bool fullscreen)
        {
            fullscreen = false;
            int value;
            if (!TryRead(xml, FullscreenProp.Pattern, out value)) return false;
            fullscreen = value != 0;
            return true;
        }

        public static string SetFullscreenText(string xml, bool fullscreen)
        {
            return Set(xml, FullscreenProp, fullscreen ? 1 : 0);
        }

        // Quality writes done by Sync when Modo Desempenho is on, without
        // touching files (used by the selftest).
        public static string ApplyPerformanceText(string xml)
        {
            if (string.IsNullOrEmpty(xml)) return xml;
            string updated = xml;
            for (int i = 0; i < PerformanceProps.Length; i++)
                updated = Set(updated, PerformanceProps[i], PerformanceValues[i]);
            return updated;
        }

        public static bool TryReadStartSizeText(string xml, out int width, out int height)
        {
            width = 0; height = 0;
            if (string.IsNullOrEmpty(xml)) return false;
            Match block = StartSizePattern.Match(xml);
            if (!block.Success) return false;
            Match x = StartSizeXPattern.Match(block.Groups["block"].Value);
            Match y = StartSizeYPattern.Match(block.Groups["block"].Value);
            if (!x.Success || !y.Success) return false;
            double xd, yd;
            if (!double.TryParse(x.Groups["value"].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out xd)) return false;
            if (!double.TryParse(y.Groups["value"].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out yd)) return false;
            width = (int)Math.Round(xd);
            height = (int)Math.Round(yd);
            return width > 0 && height > 0;
        }

        public static string SetStartSizeText(string xml, int width, int height)
        {
            if (string.IsNullOrEmpty(xml)) return xml;
            Match block = StartSizePattern.Match(xml);
            if (!block.Success) return xml;
            string inner = block.Groups["block"].Value;
            string replaced = StartSizeXPattern.Replace(inner,
                m => m.Groups["open"].Value + width.ToString(CultureInfo.InvariantCulture) + m.Groups["close"].Value, 1);
            replaced = StartSizeYPattern.Replace(replaced,
                m => m.Groups["open"].Value + height.ToString(CultureInfo.InvariantCulture) + m.Groups["close"].Value, 1);
            if (replaced == inner) return xml;
            return xml.Substring(0, block.Index) + replaced + xml.Substring(block.Index + block.Length);
        }

        private static void EnsureCustomBackup(string key, string path, bool hadValue, string original)
        {
            JObj root = LoadBackupRoot();
            if (root[key] is JObj) return;
            JObj node = new JObj();
            node["path"] = path;
            node["hadValue"] = hadValue;
            node["original"] = original ?? string.Empty;
            root["version"] = (long)3;
            root[key] = node;
            SaveBackupRoot(root);
        }

        private static string ReadCustomBackup(string key, out bool hadValue, out string original)
        {
            hadValue = false; original = string.Empty;
            JObj root = LoadBackupRoot();
            JObj node = root[key] as JObj;
            if (node == null) return null;
            string path = node["path"] as string;
            if (node["hadValue"] is bool) hadValue = (bool)node["hadValue"];
            string o = node["original"] as string;
            original = o ?? string.Empty;
            return path;
        }

        private static void RemoveCustomBackup(string key)
        {
            JObj root = LoadBackupRoot();
            if (!(root[key] is JObj)) return;
            root.Remove(key);
            SaveBackupRoot(root);
        }

        public static void GetLowResolution(int screenWidth, int screenHeight, out int width, out int height)
        {
            if (screenWidth <= 0) screenWidth = 1366;
            if (screenHeight <= 0) screenHeight = 768;

            // Half resolution already cuts the pixel count to a quarter; on
            // 1440p or 4K there is room to go a little lower. Keep the monitor
            // aspect so the upscale does not stretch the image.
            double scale = screenHeight >= 2000 ? 0.4 : (screenHeight >= 1300 ? 0.45 : 0.5);
            width = RoundEven(screenWidth * scale);
            height = RoundEven(screenHeight * scale);

            if (width < 640)
            {
                width = RoundEven(Math.Min(640, screenWidth));
                height = RoundEven(width * (double)screenHeight / screenWidth);
            }
            if (height < 360)
            {
                height = RoundEven(Math.Min(360, screenHeight));
                width = RoundEven(height * (double)screenWidth / screenHeight);
            }

            width = Math.Min(width, RoundEven(screenWidth));
            height = Math.Min(height, RoundEven(screenHeight));
        }

        private static int RoundEven(double value)
        {
            int even = ((int)Math.Round(value) / 2) * 2;
            return even < 2 ? 2 : even;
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
                if (errors != null) errors.Add(Locale.L("backup do GlobalBasicSettings: ",
                    "GlobalBasicSettings backup: ",
                    "copia de seguridad de GlobalBasicSettings: ") + ex.Message);
                return xml;
            }

            int current;
            bool has = TryRead(xml, prop.Pattern, out current);
            if (has && current == value) return xml;

            string updated = Set(xml, prop, value);
            if (updated == xml && !has && errors != null)
                errors.Add(Locale.L("GlobalBasicSettings: ", "GlobalBasicSettings: ",
                    "GlobalBasicSettings: ") + prop.XmlName +
                    Locale.L(" não encontrado", " not found", " no encontrado"));
            return updated;
        }

        private static string RestoreProp(string xml, ManagedProp prop, PropBackup info)
        {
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

        // True when xml already carries the backed-up original for this prop.
        private static bool IsPropRestored(string xml, ManagedProp prop, PropBackup info)
        {
            if (info == null) return false;
            int current;
            bool has = TryRead(xml, prop.Pattern, out current);
            return info.HadValue ? (has && current == info.Value) : !has;
        }

        // Drops the backup entries already restored, deleting the file when
        // nothing is left. Called with Roblox closed: a running client can
        // still write its in-memory values back on exit, so its baseline is
        // kept until the next start's ReconcileBackup.
        private static void PruneRestoredBackup(string xml, bool sizeDone)
        {
            JObj root = LoadBackupRoot();
            bool removed = false;
            for (int i = 0; i < ManagedProps.Length; i++)
            {
                PropBackup info = ReadBackup(root, ManagedProps[i]);
                if (info == null) continue;
                if (!IsPropRestored(xml, ManagedProps[i], info)) continue;
                root.Remove(ManagedProps[i].Key);
                removed = true;
            }

            if (sizeDone && root["startScreenSize"] is JObj)
            {
                root.Remove("startScreenSize");
                removed = true;
            }

            if (!removed) return;

            bool anyLeft = false;
            for (int i = 0; i < ManagedProps.Length; i++)
                if (ReadBackup(root, ManagedProps[i]) != null) anyLeft = true;
            if (root["startScreenSize"] is JObj) anyLeft = true;

            if (!anyLeft)
            {
                ForgetBackup();
                return;
            }
            root["version"] = (long)3;
            SaveBackupRoot(root);
        }

        // ---------- live file access ----------

        // cap > 0 writes FramerateCap (the effective uncap); optimize writes the
        // manual quality at level 1 (SavedQualityLevel 0 would mean Automatic),
        // selects the Performance optimization mode, turns fullscreen on and
        // lowers the stored window size. Turning each one off puts the
        // original values back. force writes even while Roblox is open
        // (explicit user action); the watchdog only writes with the client
        // closed so the client cannot overwrite the XML when it saves its
        // settings on exit.
        public static bool Sync(int cap, bool optimize, bool force, IList<string> errors)
        {
            lock (Gate)
            {
                try
                {
                    // Only the game window process counts: the launch-to-tray
                    // helper stays alive after the player closes and must not
                    // keep the XML from being repaired for the next launch.
                    if (!force && RobloxClient.GameRunning() != 0) return false;

                    string path = FilePath;
                    if (!File.Exists(path))
                    {
                        if (force && errors != null)
                            errors.Add(Locale.L("GlobalBasicSettings_13.xml não encontrado",
                    "GlobalBasicSettings_13.xml not found",
                    "GlobalBasicSettings_13.xml no encontrado"));
                        return false;
                    }

                    string text = File.ReadAllText(path);
                    string updated = text;

                    if (cap > 0) updated = WriteProp(updated, FramerateProp, cap, path, errors);
                    else updated = RestoreProp(updated, FramerateProp, ReadBackup(LoadBackupRoot(), FramerateProp));

                    if (optimize)
                    {
                        for (int i = 0; i < PerformanceProps.Length; i++)
                            updated = WriteProp(updated, PerformanceProps[i], PerformanceValues[i], path, errors);

                        // Lower the stored window size as a fallback for windowed
                        // sessions; Fullscreen (on) lets the Roblox window cover
                        // the display while Windows keeps its own resolution.
                        int curW, curH;
                        if (TryReadStartSizeText(updated, out curW, out curH))
                        {
                            bool hadSize;
                            string originalSize;
                            ReadCustomBackup("startScreenSize", out hadSize, out originalSize);

                            int baseW = curW;
                            int baseH = curH;
                            if (hadSize && !string.IsNullOrEmpty(originalSize))
                            {
                                int ow, oh;
                                string[] parts = originalSize.Split('x');
                                if (parts.Length == 2 &&
                                    int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ow) &&
                                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out oh) &&
                                    ow > 0 && oh > 0)
                                {
                                    baseW = ow;
                                    baseH = oh;
                                }
                            }

                            int targetW, targetH;
                            GetLowResolution(baseW, baseH, out targetW, out targetH);
                            // Only reduce (never increase), and keep target stable across repeated syncs.
                            if (targetW > 0 && targetH > 0 && targetW < baseW && targetH < baseH && (curW != targetW || curH != targetH))
                            {
                                bool backedUp = hadSize;
                                if (!backedUp)
                                {
                                    try
                                    {
                                        EnsureCustomBackup("startScreenSize", path, true,
                                            curW.ToString(CultureInfo.InvariantCulture) + "x" + curH.ToString(CultureInfo.InvariantCulture));
                                        backedUp = true;
                                    }
                                    catch (Exception ex)
                                    {
                                        if (errors != null) errors.Add(Locale.L("backup do GlobalBasicSettings: ",
                    "GlobalBasicSettings backup: ",
                    "copia de seguridad de GlobalBasicSettings: ") + ex.Message);
                                    }
                                }

                                if (backedUp)
                                    updated = SetStartSizeText(updated, targetW, targetH);
                            }
                        }
                    }
                    else
                    {
                        JObj restoreRoot = LoadBackupRoot();
                        updated = RestoreProp(updated, QualityProp, ReadBackup(restoreRoot, QualityProp));
                        updated = RestoreProp(updated, SavedQualityProp, ReadBackup(restoreRoot, SavedQualityProp));
                        updated = RestoreProp(updated, OptimizationModeProp, ReadBackup(restoreRoot, OptimizationModeProp));
                        updated = RestoreProp(updated, FullscreenProp, ReadBackup(restoreRoot, FullscreenProp));
                    }

                    bool removeSizeBackup = false;
                    if (!optimize)
                    {
                        bool hadSize; string originalSize;
                        ReadCustomBackup("startScreenSize", out hadSize, out originalSize);

                        if (hadSize)
                        {
                            int ow = 0, oh = 0;
                            string[] parts = (originalSize ?? string.Empty).Split('x');
                            bool origOk = parts.Length == 2 &&
                                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ow) &&
                                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out oh) &&
                                ow > 0 && oh > 0;

                            if (!origOk)
                            {
                                // Invalid backup payload; nothing safe to restore.
                                removeSizeBackup = true;
                            }
                            else
                            {
                                int curW, curH;
                                bool hasSize = TryReadStartSizeText(updated, out curW, out curH);
                                if (hasSize && curW == ow && curH == oh)
                                {
                                    removeSizeBackup = true;
                                }
                                else
                                {
                                    string restored = SetStartSizeText(updated, ow, oh);
                                    int rw, rh;
                                    bool restoredOk = TryReadStartSizeText(restored, out rw, out rh) && rw == ow && rh == oh;
                                    if (restoredOk)
                                    {
                                        updated = restored;
                                        removeSizeBackup = true;
                                    }
                                    else
                                    {
                                        // Could not restore size safely; keep backup for a later attempt.
                                        removeSizeBackup = false;
                                        if (errors != null) errors.Add(Locale.L("GlobalBasicSettings: StartScreenSize não restaurado",
                    "GlobalBasicSettings: StartScreenSize not restored",
                    "GlobalBasicSettings: StartScreenSize no restablecido"));
                                    }
                                }
                            }
                        }
                    }

                    bool closed = RobloxClient.GameRunning() == 0;
                    if (updated == text)
                    {
                        if (!optimize && closed) PruneRestoredBackup(updated, removeSizeBackup);
                        return false;
                    }

                    Library.WriteAtomic(path, updated);
                    if (!optimize && closed) PruneRestoredBackup(updated, removeSizeBackup);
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
                    JObj root = File.Exists(BackupPath) ? LoadBackupRoot() : new JObj();
                    if (!force && RobloxClient.GameRunning() != 0) return false;
                    PropBackup[] backups = new PropBackup[ManagedProps.Length];
                    bool any = false;
                    string path = null;
                    for (int i = 0; i < ManagedProps.Length; i++)
                    {
                        backups[i] = ReadBackup(root, ManagedProps[i]);
                        if (backups[i] == null) continue;
                        any = true;
                        if (string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(backups[i].Path))
                            path = backups[i].Path;
                    }

                    bool hadSize; string originalSize;
                    string sizePath = ReadCustomBackup("startScreenSize", out hadSize, out originalSize);
                    if (hadSize)
                    {
                        any = true;
                        if (string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(sizePath)) path = sizePath;
                    }

                    if (!any) return false;
                    if (string.IsNullOrEmpty(path)) path = FilePath;
                    if (!File.Exists(path)) return false;

                    string text = File.ReadAllText(path);
                    string updated = text;
                    for (int i = 0; i < ManagedProps.Length; i++)
                    {
                        if (backups[i] == null) continue;
                        updated = RestoreProp(updated, ManagedProps[i], backups[i]);
                    }

                    bool sizeDone = false;
                    if (hadSize)
                    {
                        int ow = 0, oh = 0;
                        string[] parts = (originalSize ?? string.Empty).Split('x');
                        bool origOk = parts.Length == 2 &&
                            int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ow) &&
                            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out oh) &&
                            ow > 0 && oh > 0;

                        if (!origOk)
                        {
                            // Invalid backup payload; nothing safe to restore.
                            sizeDone = true;
                        }
                        else
                        {
                            int curW, curH;
                            bool hasSize = TryReadStartSizeText(updated, out curW, out curH);
                            if (hasSize && curW == ow && curH == oh)
                            {
                                sizeDone = true;
                            }
                            else
                            {
                                string restored = SetStartSizeText(updated, ow, oh);
                                int rw, rh;
                                bool restoredOk = TryReadStartSizeText(restored, out rw, out rh) && rw == ow && rh == oh;
                                if (restoredOk)
                                {
                                    updated = restored;
                                    sizeDone = true;
                                }
                                else
                                {
                                    if (errors != null) errors.Add(Locale.L("GlobalBasicSettings: StartScreenSize não restaurado",
                    "GlobalBasicSettings: StartScreenSize not restored",
                    "GlobalBasicSettings: StartScreenSize no restablecido"));
                                }
                            }
                        }
                    }

                    if (updated != text) Library.WriteAtomic(path, updated);
                    if (RobloxClient.GameRunning() == 0) PruneRestoredBackup(updated, sizeDone);
                    return updated != text;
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
