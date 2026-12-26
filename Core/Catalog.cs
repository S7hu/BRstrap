// The only flag source this app knows: the offsets.json that ships beside it.
// name -> numeric offset.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace BRStrap.Core
{
    public enum FlagType { Toggle, Number, Text }

    public sealed class FlagInfo
    {
        public string Name { get; set; }
        public long Offset { get; set; }
        public FlagType Type { get; set; }

        public string OffsetHex
        {
            get { return Offset > 0 ? "0x" + Offset.ToString("X", CultureInfo.InvariantCulture) : "manual"; }
        }

        public string TypeLabel
        {
            get
            {
                if (Type == FlagType.Number) return "int";
                if (Type == FlagType.Text) return "string";
                return "bool";
            }
        }

        public string DefaultText
        {
            get
            {
                if (Type == FlagType.Number) return "0";
                if (Type == FlagType.Text) return string.Empty;
                return "false";
            }
        }

        // Parsed by content, not by the inferred type: a toggle flag set to "1"
        // still lands in the file as the number 1, exactly as typed.
        public object Value(string text)
        {
            return Value(text, Type);
        }

        // Explicit type wins over the guess. A flag typed as String stays a
        // string even when the text looks numeric.
        public object Value(string text, FlagType type)
        {
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0) text = DefaultTextFor(type);

            if (type == FlagType.Text) return text;

            if (type == FlagType.Toggle)
            {
                if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase)) return false;
                if (text == "1") return true;
                if (text == "0") return false;
                bool flag;
                return bool.TryParse(text, out flag) ? flag : false;
            }

            long whole;
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out whole))
                return whole;

            double real;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out real) &&
                !double.IsNaN(real) && !double.IsInfinity(real))
                return real;

            return text;
        }

        public static string DefaultTextFor(FlagType type)
        {
            if (type == FlagType.Number) return "0";
            if (type == FlagType.Text) return string.Empty;
            return "false";
        }
    }

    public sealed class Catalog
    {
        public readonly List<FlagInfo> Flags = new List<FlagInfo>();
        public string Source = string.Empty;
        public bool External;
        public string LoadWarning = string.Empty;
        public int BuildScanCount;
        public int BuildScanUpdated;
        public string BuildScanVersion = string.Empty;

        private static readonly object KnownGate = new object();
        private static HashSet<string> _knownNames;

        // The names shipped in the embedded offsets.json. The scanner uses
        // them as a trusted allow-list: the snapshot holds real flags whose
        // spelling predates the camelCase rule (CLI20390_2, mi_option_*,
        // RBXASSERT_CLI*, kCageHoleNum, VCS...). Only the keys are read, and
        // only once per process.
        internal static bool IsKnownName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 4) return false;
            HashSet<string> names = _knownNames;
            if (names == null)
            {
                lock (KnownGate)
                {
                    if (_knownNames == null) _knownNames = LoadEmbeddedNames();
                    names = _knownNames;
                }
            }
            return names.Contains(name);
        }

        private static HashSet<string> LoadEmbeddedNames()
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                string embedded = EmbeddedName();
                if (embedded == null) return names;
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(embedded))
                using (StreamReader reader = new StreamReader(stream))
                {
                    JObj root = Json.ParseObject(reader.ReadToEnd());
                    foreach (string key in root.Keys)
                        if (!string.IsNullOrEmpty(key)) names.Add(key);
                }
            }
            catch (Exception)
            {
                // An unreadable resource simply leaves the allow-list empty.
            }
            return names;
        }

        public static Catalog Load(string explicitPath)
        {
            string path = explicitPath;
            if (string.IsNullOrEmpty(path))
            {
                string beside = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "offsets.json");
                if (File.Exists(beside)) path = beside;
            }

            Catalog catalog = new Catalog();

            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                // A truncated or foreign offsets file must not leave the app
                // with an empty catalog: keep the embedded one as the floor.
                Catalog external = new Catalog();
                try
                {
                    external.Read(File.ReadAllText(path));
                    external.Source = path;
                    external.External = true;
                    if (external.Flags.Count > 0) return external;

                    catalog.LoadWarning = "offsets externo vazio (" +
                        Path.GetFileName(path) + "): usando o embutido";
                }
                catch (Exception ex)
                {
                    catalog.LoadWarning = "offsets externo ignorado (" +
                        Path.GetFileName(path) + "): " + ex.Message;
                }
            }

            string embedded = EmbeddedName();
            if (embedded == null)
                throw new FileNotFoundException("offsets.json not beside the exe and not embedded");

            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(embedded))
            using (StreamReader reader = new StreamReader(stream))
            {
                catalog.Read(reader.ReadToEnd());
            }

            catalog.Source = embedded + " (embedded)";
            catalog.External = false;
            return catalog;
        }

        public static Catalog Empty()
        {
            return new Catalog();
        }

        private static string EmbeddedName()
        {
            string[] names = Assembly.GetExecutingAssembly().GetManifestResourceNames();
            for (int i = 0; i < names.Length; i++)
                if (names[i].EndsWith("offsets.json", StringComparison.OrdinalIgnoreCase))
                    return names[i];
            return null;
        }

        private void Read(string json)
        {
            JObj map = Json.ParseObject(json);

            Dictionary<string, bool> seen = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in map)
            {
                if (seen.ContainsKey(pair.Key)) continue;

                long offset;
                if (!ToOffset(pair.Value, out offset) || offset <= 0) continue;

                seen[pair.Key] = true;
                Flags.Add(new FlagInfo
                {
                    Name = pair.Key,
                    Offset = offset,
                    Type = GuessType(pair.Key)
                });
            }

            Flags.Sort(delegate (FlagInfo a, FlagInfo b)
            {
                return string.CompareOrdinal(a.Name, b.Name);
            });
        }

        private static bool ToOffset(object value, out long offset)
        {
            offset = 0;
            if (value is long) { offset = (long)value; return true; }
            if (value is int) { offset = (int)value; return true; }
            if (value is double)
            {
                double d = (double)value;
                if (d != Math.Floor(d)) return false;
                offset = (long)d;
                return true;
            }

            string text = value as string;
            if (text != null)
                return long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out offset);
            return false;
        }

        public FlagInfo Find(string name)
        {
            for (int i = 0; i < Flags.Count; i++)
                if (string.Equals(Flags[i].Name, name, StringComparison.Ordinal))
                    return Flags[i];
            return null;
        }

        // Merges the names read from the installed client on top of the shipped
        // catalog. The per-build cache is rebuilt when Roblox updates, so the
        // extra flags always follow the current build. Nothing is written to
        // offsets.json: the merge lives for this session only.
        public int MergeBuildScan(IDictionary<string, long> rvas, string version)
        {
            if (!string.IsNullOrEmpty(version)) BuildScanVersion = version;
            if (rvas == null || rvas.Count == 0) return 0;

            Dictionary<string, FlagInfo> byName =
                new Dictionary<string, FlagInfo>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Flags.Count; i++) byName[Flags[i].Name] = Flags[i];

            int added = 0;
            int updated = 0;
            foreach (KeyValuePair<string, long> pair in rvas)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value <= 0) continue;

                FlagInfo existing;
                if (byName.TryGetValue(pair.Key, out existing))
                {
                    // The shipped RVA may be from another build: the scan is
                    // the current one, so it wins while this build is active.
                    if (existing.Offset != pair.Value)
                    {
                        existing.Offset = pair.Value;
                        updated++;
                    }
                    continue;
                }

                FlagInfo info = new FlagInfo
                {
                    Name = pair.Key,
                    Offset = pair.Value,
                    Type = GuessType(pair.Key)
                };
                Flags.Add(info);
                byName[pair.Key] = info;
                added++;
            }

            if (added > 0)
            {
                Flags.Sort(delegate (FlagInfo a, FlagInfo b)
                {
                    return string.CompareOrdinal(a.Name, b.Name);
                });
            }
            BuildScanCount += added;
            BuildScanUpdated += updated;
            return added;
        }

        // The file stores bare names (prefix stripped), so the type comes off the
        // tail. A wrong guess is harmless: values parse by content.
        public static FlagType GuessType(string name)
        {
            string lower = name.ToLowerInvariant();

            // DFString/FString etc. hold text even when the value is empty or
            // numeric-looking; otherwise an empty value would fall through to
            // Toggle and be written as false. The engine prefixes also settle
            // bool/int without relying on the suffix heuristics below.
            if (lower.StartsWith("dfstring", StringComparison.Ordinal) ||
                lower.StartsWith("fstring", StringComparison.Ordinal) ||
                lower.StartsWith("sfstring", StringComparison.Ordinal) ||
                lower.StartsWith("string", StringComparison.Ordinal))
                return FlagType.Text;
            string[] numberPrefixes =
            {
                "DFDouble", "DFInt64", "DFInt", "FDouble", "FInt64", "FInt",
                "SFDouble", "SFInt"
            };
            for (int i = 0; i < numberPrefixes.Length; i++)
            {
                string prefix = numberPrefixes[i];
                if (name != null && name.Length > prefix.Length &&
                    name.StartsWith(prefix, StringComparison.Ordinal) &&
                    char.IsUpper(name[prefix.Length]))
                    return FlagType.Number;
            }

            string[] boolPrefixes = { "DFFlag", "FFlag", "SFFlag" };
            for (int i = 0; i < boolPrefixes.Length; i++)
            {
                string prefix = boolPrefixes[i];
                if (name != null && name.Length > prefix.Length &&
                    name.StartsWith(prefix, StringComparison.Ordinal) &&
                    char.IsUpper(name[prefix.Length]))
                    return FlagType.Toggle;
            }

            if (lower.EndsWith("bool", StringComparison.Ordinal) ||
                lower.EndsWith("enabled", StringComparison.Ordinal) ||
                lower.EndsWith("disabled", StringComparison.Ordinal) ||
                lower.EndsWith("allowed", StringComparison.Ordinal))
                return FlagType.Toggle;

            string[] numbers =
            {
                "ms", "tenthsms", "hundredths", "percent", "percentage", "seconds", "minutes",
                "count", "rate", "size", "bytes", "steps", "interval", "delay", "max", "min",
                "limit", "retries", "threads", "timeout", "capacity", "budget", "threshold",
                "duration", "frequency", "tries", "samples", "distance", "fps"
            };
            for (int i = 0; i < numbers.Length; i++)
                if (lower.EndsWith(numbers[i], StringComparison.Ordinal))
                    return FlagType.Number;

            string[] texts = { "url", "path", "string", "domain", "token", "endpoint", "format" };
            for (int i = 0; i < texts.Length; i++)
                if (lower.EndsWith(texts[i], StringComparison.Ordinal))
                    return FlagType.Text;

            return FlagType.Toggle;
        }

        // A type label from an import wins. Without one, name and value decide.
        public static FlagType ParseType(string label, string name, string value)
        {
            string text = (label ?? string.Empty).Trim().ToLowerInvariant();
            if (text == "int" || text == "integer" || text == "number" || text == "num" ||
                text == "float" || text == "double" || text == "long")
                return FlagType.Number;
            if (text == "bool" || text == "boolean" || text == "toggle" || text == "switch")
                return FlagType.Toggle;
            if (text == "string" || text == "str" || text == "text")
                return FlagType.Text;

            FlagType guessed = GuessType(name ?? string.Empty);
            if (guessed != FlagType.Toggle) return guessed;

            string raw = (value ?? string.Empty).Trim();
            if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase))
                return FlagType.Toggle;

            long whole;
            if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out whole))
                return FlagType.Number;

            double real;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out real) &&
                !double.IsNaN(real) && !double.IsInfinity(real))
                return FlagType.Number;

            return raw.Length == 0 ? FlagType.Toggle : FlagType.Text;
        }

        public static string TypeName(FlagType type)
        {
            if (type == FlagType.Number) return "Int";
            if (type == FlagType.Text) return "String";
            return "Bool";
        }

        public static string DefaultTextFor(FlagType type)
        {
            if (type == FlagType.Number) return "0";
            if (type == FlagType.Text) return string.Empty;
            return "false";
        }
    }
}
