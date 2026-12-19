// Settings, the saved flag set, presets, and the import/export text formats.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BRStrap.Core
{
    public sealed class Settings
    {
        public int FrameCap = 0;
        public bool AutoReapply = true;
        public int IntervalSeconds = 2;
        public bool AutoApplyOnLaunch = true;

        // When true, only flags that also exist in a saved preset are applied.
        public bool PresetOnly = false;

        // "Otimizacao completa": the fixed performance set from Optimizer is
        // added to the payload and the memory pass.
        public bool Optimize = false;

        // Ask GitHub for a newer BRstrap when the app starts. Off by default
        // while AppUpdater.AutoSyncEnabled is false; the update page toggle can
        // still turn it back on at runtime.
        public bool AutoUpdateCheck = AppUpdater.AutoSyncEnabled;

        // Light log mode: white list background with dark text.
        public bool LightLogs = false;

        // Windows glass: lowers the shell alpha and enables a DWM blur behind
        // the window so the desktop wallpaper stays visible.
        public bool Glass = false;

        // Show BRstrap on the Discord profile while the app is open.
        public bool DiscordPresence = true;

        // Appearance: empty strings mean the built-in palette.
        public string AccentColor = string.Empty;
        public string SecondaryColor = string.Empty;
        public string BackgroundImage = string.Empty;
        public int BackgroundDim = 45;
        public string WindowLayout = "horizontal";

        // Full version-<hash> folder the user picked on the settings page.
        // Empty means "use the newest installed build".
        public string PreferredVersion = string.Empty;

        public static Settings Load()
        {
            return Load(ClientSettings.SettingsPath);
        }

        public static Settings Load(string path)
        {
            Settings settings = new Settings();
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return settings;

                JObj root = Json.ParseObject(File.ReadAllText(path));

                object cap = root["frameCap"];
                if (cap is long)
                {
                    long value = (long)cap;
                    if (value >= 0 && value <= int.MaxValue) settings.FrameCap = (int)value;
                }

                if (root["autoReapply"] is bool) settings.AutoReapply = (bool)root["autoReapply"];
                if (root["autoApplyOnLaunch"] is bool)
                    settings.AutoApplyOnLaunch = (bool)root["autoApplyOnLaunch"];
                if (root["presetOnly"] is bool) settings.PresetOnly = (bool)root["presetOnly"];
                // Modo Desempenho fica inacessivel por enquanto: o valor salvo e ignorado.
                settings.Optimize = false;

                if (root["autoUpdateCheck"] is bool)
                    settings.AutoUpdateCheck =
                        (bool)root["autoUpdateCheck"] && AppUpdater.AutoSyncEnabled;

                // whiteLogs was the old name for the inverted log mode. Reading
                // it keeps a setting chosen before this update from vanishing.
                if (root["lightLogs"] is bool) settings.LightLogs = (bool)root["lightLogs"];
                else if (root["whiteLogs"] is bool) settings.LightLogs = (bool)root["whiteLogs"];

                if (root["glass"] is bool) settings.Glass = (bool)root["glass"];
                if (root["discordPresence"] is bool)
                    settings.DiscordPresence = (bool)root["discordPresence"];

                string preferred = root["preferredVersion"] as string;
                if (!string.IsNullOrEmpty(preferred)) settings.PreferredVersion = preferred.Trim();

                settings.AccentColor = ReadColor(root["accentColor"]);
                settings.SecondaryColor = ReadColor(root["secondaryColor"]);

                string background = root["backgroundImage"] as string;
                if (!string.IsNullOrEmpty(background)) settings.BackgroundImage = background.Trim();

                string layout = root["windowLayout"] as string;
                if (!string.IsNullOrEmpty(layout))
                {
                    layout = layout.Trim().ToLowerInvariant();
                    if (layout == "vertical" || layout == "horizontal") settings.WindowLayout = layout;
                }

                object dim = root["backgroundDim"];
                if (dim is long)
                {
                    long value = (long)dim;
                    if (value >= 0 && value <= 90) settings.BackgroundDim = (int)value;
                }

                object interval = root["intervalSeconds"];
                if (interval is long)
                {
                    long value = (long)interval;
                    if (value >= 1 && value <= 60) settings.IntervalSeconds = (int)value;
                }
            }
            catch (FormatException)
            {
                // Corrupt settings fall back to defaults; never blocks the app.
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (System.Security.SecurityException)
            {
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                ClientSettings.EnsureFolders();
            }
            catch (IOException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
            catch (System.Security.SecurityException)
            {
                return;
            }

            Save(ClientSettings.SettingsPath);
        }

        public void Save(string path)
        {
            if (string.IsNullOrEmpty(path)) return;

            JObj root = new JObj();
            root["frameCap"] = (long)FrameCap;
            root["autoReapply"] = AutoReapply;
            root["intervalSeconds"] = (long)IntervalSeconds;
            root["autoApplyOnLaunch"] = AutoApplyOnLaunch;
            root["presetOnly"] = PresetOnly;
            root["optimize"] = Optimize;
            root["autoUpdateCheck"] = AutoUpdateCheck;
            root["lightLogs"] = LightLogs;
            root["glass"] = Glass;
            root["discordPresence"] = DiscordPresence;
            root["preferredVersion"] = PreferredVersion ?? string.Empty;
            root["accentColor"] = AccentColor ?? string.Empty;
            root["secondaryColor"] = SecondaryColor ?? string.Empty;
            root["backgroundImage"] = BackgroundImage ?? string.Empty;
            root["backgroundDim"] = (long)BackgroundDim;
            root["windowLayout"] = WindowLayout ?? "horizontal";

            SaveQuietly(path, Json.Write(root, true));
        }

        // Settings are saved straight from UI handlers, so a locked or
        // read-only file must not take the app down with it.
        private static void SaveQuietly(string path, string text)
        {
            try
            {
                Library.WriteAtomic(path, text);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (System.Security.SecurityException)
            {
            }
        }

        // Only #RRGGBB reaches the theme; anything else falls back to default.
        private static string ReadColor(object value)
        {
            string text = value as string;
            if (string.IsNullOrEmpty(text)) return string.Empty;

            text = text.Trim();
            if (text.StartsWith("#", StringComparison.Ordinal)) text = text.Substring(1);
            if (text.Length != 6) return string.Empty;

            for (int i = 0; i < text.Length; i++)
                if (!Uri.IsHexDigit(text[i])) return string.Empty;

            return "#" + text.ToUpperInvariant();
        }
    }

    // One flag on its way in or out of a file. Name is the key Roblox reads;
    // Type decides whether the value lands as bool, number, or string.
    public sealed class FlagSeed
    {
        public string Name;
        public string Value;
        public FlagType Type;
        public bool Enabled = true;
        public string Origin = "import";

        public FlagSeed()
        {
        }

        public FlagSeed(string name, string value, FlagType type, bool enabled, string origin)
        {
            Name = name;
            Value = value ?? string.Empty;
            Type = type;
            Enabled = enabled;
            Origin = origin;
        }
    }

    public static class Library
    {
        // Accepts every shape the strap family writes:
        //   { "flags": [ {name,value,type,enabled}, ... ] }
        //   [ {name,value,type,enabled}, ... ]
        //   { "name": "...", "value": "...", "type": "int" }
        //   { "FlagName": value, ... }
        // and plain text "FlagName=value" lines.
        public static List<FlagSeed> ParseFlags(string text, out List<string> errors)
        {
            errors = new List<string>();
            List<FlagSeed> list = new List<FlagSeed>();

            if (text == null) return list;
            text = text.Trim();
            if (text.Length == 0) return list;

            if (text.StartsWith("{", StringComparison.Ordinal) ||
                text.StartsWith("[", StringComparison.Ordinal))
            {
                try
                {
                    object root = Json.Parse(text);
                    ReadNode(root, list, errors);
                }
                catch (FormatException ex)
                {
                    errors.Add("JSON inválido: " + ex.Message);
                }
                return list;
            }

            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;

                int split = line.IndexOf('=');
                if (split < 0) split = line.IndexOf(':');
                if (split <= 0)
                {
                    errors.Add("linha " + (i + 1) + " sem valor");
                    continue;
                }

                string name = line.Substring(0, split).Trim().Trim('"', '\'');
                string value = line.Substring(split + 1).Trim().Trim('"', '\'');
                if (name.Length == 0)
                {
                    errors.Add("linha " + (i + 1) + " sem nome");
                    continue;
                }

                list.Add(new FlagSeed(name, value, Catalog.ParseType(null, name, value), true, "import"));
            }

            return list;
        }

        // Older call sites want name/value pairs; types come back inferred.
        public static List<KeyValuePair<string, string>> ParseImport(string text, out List<string> errors)
        {
            List<FlagSeed> seeds = ParseFlags(text, out errors);
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < seeds.Count; i++)
                list.Add(new KeyValuePair<string, string>(seeds[i].Name, seeds[i].Value));
            return list;
        }

        private static void ReadNode(object node, List<FlagSeed> list, List<string> errors)
        {
            JObj obj = node as JObj;
            if (obj != null)
            {
                bool hasContainer = false;
                object flags = null;
                if (obj.Has("flags")) { flags = obj["flags"]; hasContainer = true; }
                else if (obj.Has("fastflags")) { flags = obj["fastflags"]; hasContainer = true; }
                else if (obj.Has("entries")) { flags = obj["entries"]; hasContainer = true; }

                if (hasContainer)
                {
                    List<object> array = flags as List<object>;
                    if (array != null)
                    {
                        for (int i = 0; i < array.Count; i++)
                            ReadItem(array[i], list, errors, i);
                        return;
                    }

                    JObj mapFlags = flags as JObj;
                    if (mapFlags != null)
                    {
                        ReadNode(mapFlags, list, errors);
                        return;
                    }

                    errors.Add("campo flags inválido (esperado lista ou objeto)");
                    return;
                }

                if (IsSingleFlag(obj))
                {
                    ReadItem(obj, list, errors, 0);
                    return;
                }

                // Flat map: {"FlagName": value, ...}
                foreach (KeyValuePair<string, object> pair in obj)
                {
                    if (pair.Value is JObj || pair.Value is List<object>) continue;
                    if (IsMetaKey(pair.Key)) continue;

                    string value = ValueText(pair.Value);
                    list.Add(new FlagSeed(pair.Key, value,
                        Catalog.ParseType(null, pair.Key, value), true, "import"));
                }
                return;
            }

            List<object> items = node as List<object>;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                    ReadItem(items[i], list, errors, i);
                return;
            }

            errors.Add("JSON sem lista de flags");
        }

        private static bool IsSingleFlag(JObj obj)
        {
            return obj.Has("name") &&
                   (obj.Has("value") || obj.Has("val") || obj.Has("valor"));
        }

        private static void ReadItem(object node, List<FlagSeed> list, List<string> errors, int index)
        {
            JObj item = node as JObj;
            if (item == null)
            {
                errors.Add("item " + (index + 1) + " não é objeto");
                return;
            }

            string name = FirstString(item, "name", "flag", "key", "nome");
            if (string.IsNullOrEmpty(name))
            {
                errors.Add("item " + (index + 1) + " sem nome");
                return;
            }

            object raw = First(item, "value", "val", "valor");
            if (raw is JObj || raw is List<object>)
            {
                errors.Add("item " + (index + 1) + " com valor inválido");
                return;
            }

            string value = ValueText(raw);
            string typeLabel = FirstString(item, "type", "tipo");
            bool enabled = FirstBool(item, true, "enabled", "active", "ativo");
            string origin = FirstString(item, "origin", "origem");
            if (string.IsNullOrEmpty(origin)) origin = "import";

            list.Add(new FlagSeed(name.Trim(), value,
                Catalog.ParseType(typeLabel, name, value), enabled, origin));
        }

        private static bool IsMetaKey(string key)
        {
            string lower = (key ?? string.Empty).ToLowerInvariant();
            return lower == "version" || lower == "name" || lower == "profile" ||
                   lower == "profiles" || lower == "type" || lower == "enabled" ||
                   lower == "value" || lower == "origin";
        }

        private static object First(JObj obj, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                object value = obj[keys[i]];
                if (value != null) return value;
            }
            return null;
        }

        private static string FirstString(JObj obj, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                string text = obj[keys[i]] as string;
                if (!string.IsNullOrEmpty(text)) return text;
            }
            return null;
        }

        private static bool FirstBool(JObj obj, bool fallback, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                object value = obj[keys[i]];
                if (value is bool) return (bool)value;
                if (value is string)
                {
                    string text = ((string)value).Trim().ToLowerInvariant();
                    if (text == "true" || text == "1") return true;
                    if (text == "false" || text == "0") return false;
                }
            }
            return fallback;
        }

        public static List<FlagSeed> LoadSetDetailed(string path)
        {
            bool failed;
            return LoadSetDetailed(path, out failed);
        }

        // failed is true only when the file exists but could not be read. The
        // caller can then avoid overwriting a set it never saw.
        public static List<FlagSeed> LoadSetDetailed(string path, out bool failed)
        {
            failed = false;
            List<FlagSeed> list = new List<FlagSeed>();
            if (!File.Exists(path)) return list;

            try
            {
                object root = Json.Parse(File.ReadAllText(path));
                ReadNode(root, list, new List<string>());
            }
            catch (FormatException)
            {
                // Keep the unreadable file instead of letting the next save
                // overwrite it with an empty set.
                PreserveBroken(path);
                return list;
            }
            catch (IOException)
            {
                failed = true;
                return list;
            }
            catch (UnauthorizedAccessException)
            {
                failed = true;
                return list;
            }
            return list;
        }

        private static void PreserveBroken(string path)
        {
            try
            {
                string broken = path + ".broken-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                if (!File.Exists(broken)) File.Move(path, broken);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public static List<KeyValuePair<string, string>> LoadSet(string path)
        {
            List<FlagSeed> seeds = LoadSetDetailed(path);
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < seeds.Count; i++)
                list.Add(new KeyValuePair<string, string>(seeds[i].Name, seeds[i].Value));
            return list;
        }

        public static void SaveSet(string path, IEnumerable<KeyValuePair<string, string>> entries)
        {
            List<FlagSeed> seeds = new List<FlagSeed>();
            foreach (KeyValuePair<string, string> pair in entries)
            {
                seeds.Add(new FlagSeed(pair.Key, pair.Value,
                    Catalog.ParseType(null, pair.Key, pair.Value), true, "set"));
            }
            SaveSetDetailed(path, seeds);
        }

        public static void SaveSetDetailed(string path, IEnumerable<FlagSeed> entries)
        {
            ClientSettings.EnsureFolders();

            List<object> flags = new List<object>();
            foreach (FlagSeed seed in entries)
            {
                JObj item = new JObj();
                item["name"] = seed.Name;
                item["value"] = seed.Value ?? string.Empty;
                item["type"] = Catalog.TypeName(seed.Type);
                item["enabled"] = seed.Enabled;
                item["origin"] = seed.Origin ?? "custom";
                flags.Add(item);
            }

            JObj root = new JObj();
            root["version"] = (long)1;
            root["flags"] = flags;

            WriteAtomic(path, Json.Write(root, true));
        }

        // A temp file plus replace keeps the previous content intact if the
        // process dies halfway through the write. The temp name is unique so
        // the app and the CLI can write at the same time.
        internal static void WriteAtomic(string path, string text)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(temp, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None))
                using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(text);
                    writer.Flush();
                    stream.Flush(true);
                }

                int attempt = 0;
                while (true)
                {
                    try
                    {
                        if (File.Exists(path))
                            File.Replace(temp, path, null);
                        else
                            File.Move(temp, path);
                        return;
                    }
                    catch (IOException)
                    {
                        // Another process may hold the target for a moment.
                        if (++attempt >= 5) throw;
                        System.Threading.Thread.Sleep(50);
                    }
                }
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public static string[] Presets()
        {
            if (!Directory.Exists(ClientSettings.PresetDir)) return new string[0];

            string[] files;
            try
            {
                files = Directory.GetFiles(ClientSettings.PresetDir, "*.json");
            }
            catch (IOException)
            {
                return new string[0];
            }
            catch (UnauthorizedAccessException)
            {
                return new string[0];
            }

            List<string> names = new List<string>();
            for (int i = 0; i < files.Length; i++)
                names.Add(Path.GetFileNameWithoutExtension(files[i]));

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names.ToArray();
        }

        public static string PresetPath(string name)
        {
            return Path.Combine(ClientSettings.PresetDir, SafeName(name) + ".json");
        }

        public static string SafeName(string name)
        {
            StringBuilder builder = new StringBuilder();
            char[] invalid = Path.GetInvalidFileNameChars();

            name = name ?? string.Empty;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                    if (invalid[j] == c) { bad = true; break; }
                builder.Append(bad ? '_' : c);
            }

            string clean = builder.ToString().Trim();
            if (clean.Length == 0) return "preset";
            if (IsReservedDeviceName(clean)) return "_" + clean;
            return clean;
        }

        // Windows refuses CON.json, NUL.txt, COM1.json etc. even with an
        // extension, so those names are prefixed instead of becoming an
        // unopenable preset file.
        private static bool IsReservedDeviceName(string name)
        {
            int dot = name.IndexOf('.');
            string stem = (dot >= 0 ? name.Substring(0, dot) : name).TrimEnd();
            if (stem.Length == 0) return false;

            string upper = stem.ToUpperInvariant();
            if (upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL")
                return true;

            if (upper.Length == 4 &&
                (upper.StartsWith("COM", StringComparison.Ordinal) ||
                 upper.StartsWith("LPT", StringComparison.Ordinal)))
            {
                char digit = upper[3];
                if ((digit >= '1' && digit <= '9') ||
                    digit == '\u00B9' || digit == '\u00B2' || digit == '\u00B3')
                    return true;
            }
            return false;
        }

        public static string ValueText(object value)
        {
            if (value == null) return string.Empty;
            if (value is bool) return ((bool)value) ? "true" : "false";
            if (value is double)
                return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }
}
