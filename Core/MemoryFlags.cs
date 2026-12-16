// Persistent ledger of flags injected into Roblox memory: one row per flag
// with the value and date/time of its last successful injection.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BRStrap.Core;

namespace BRStrap.Core
{
    public sealed class MemoryFlagRecord
    {
        public MemoryFlagRecord(string name, string value, DateTime when, string pid)
        {
            Name = name ?? string.Empty;
            Value = value ?? string.Empty;
            When = when;
            Pid = pid ?? string.Empty;
        }

        public string Name { get; private set; }
        public string Value { get; private set; }
        public DateTime When { get; private set; }
        public string Pid { get; private set; }

        public string Stamp
        {
            get
            {
                return When.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
            }
        }
    }

    internal static class MemoryFlagStore
    {
        private const string WhenFormat = "yyyy-MM-dd HH:mm:ss";
        private static readonly object Gate = new object();

        public static string FilePath
        {
            get { return System.IO.Path.Combine(ClientSettings.AppDir, "memory-flags.json"); }
        }

        public static List<MemoryFlagRecord> Load()
        {
            return Load(FilePath);
        }

        public static List<MemoryFlagRecord> Load(string path)
        {
            lock (Gate)
            {
                return LoadUnlocked(path);
            }
        }

        // Merges the applied flags and writes the ledger atomically. Existing
        // flags keep one row but get the new value and date/time; flags that
        // were not applied now stay with their previous timestamp.
        public static void Record(IList<MemoryAppliedFlag> applied, DateTime when,
            string pids, string path)
        {
            if (applied == null || applied.Count == 0) return;

            lock (Gate)
            {
                List<MemoryFlagRecord> records = LoadUnlocked(path);
                Dictionary<string, int> index =
                    new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < records.Count; i++) index[records[i].Name] = i;

                for (int i = 0; i < applied.Count; i++)
                {
                    MemoryAppliedFlag flag = applied[i];
                    if (flag == null || string.IsNullOrEmpty(flag.Name)) continue;

                    MemoryFlagRecord record = new MemoryFlagRecord(flag.Name,
                        flag.Value ?? string.Empty, when, pids);
                    int at;
                    if (index.TryGetValue(flag.Name, out at)) records[at] = record;
                    else
                    {
                        index[flag.Name] = records.Count;
                        records.Add(record);
                    }
                }

                Sort(records);

                try
                {
                    string dir = System.IO.Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    Library.WriteAtomic(path, Serialize(records));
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
        }

        internal static string Serialize(IList<MemoryFlagRecord> records)
        {
            List<object> flags = new List<object>();
            for (int i = 0; i < records.Count; i++)
            {
                MemoryFlagRecord record = records[i];
                JObj item = new JObj();
                item["name"] = record.Name;
                item["value"] = record.Value;
                item["when"] = record.When.ToString(WhenFormat, CultureInfo.InvariantCulture);
                item["pid"] = record.Pid;
                flags.Add(item);
            }

            JObj root = new JObj();
            root["version"] = (long)1;
            root["flags"] = flags;
            return Json.Write(root, true) + Environment.NewLine;
        }

        // Human-readable export for sharing: same columns as the dialog table.
        internal static string ToText(IList<MemoryFlagRecord> records, DateTime exportedAt)
        {
            int count = records == null ? 0 : records.Count;
            int nameWidth = 24;
            for (int i = 0; i < count; i++)
            {
                int length = records[i].Name.Length;
                if (length > nameWidth) nameWidth = length;
            }
            if (nameWidth > 64) nameWidth = 64;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("BRstrap — flags na memória");
            sb.AppendLine("Exportado em " +
                exportedAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Total: " + count.ToString(CultureInfo.InvariantCulture) +
                (count == 1 ? " flag" : " flags"));
            sb.AppendLine();
            sb.AppendLine("DATA E HORA".PadRight(21) + "FLAG".PadRight(nameWidth) + "  VALOR");
            for (int i = 0; i < count; i++)
            {
                MemoryFlagRecord record = records[i];
                string name = record.Name.Length > nameWidth
                    ? record.Name.Substring(0, nameWidth) : record.Name;
                sb.AppendLine(record.Stamp.PadRight(21) + name.PadRight(nameWidth) + "  " +
                    record.Value);
            }
            return sb.ToString();
        }

        internal static List<MemoryFlagRecord> Parse(string text)
        {
            List<MemoryFlagRecord> records = new List<MemoryFlagRecord>();
            if (string.IsNullOrEmpty(text)) return records;

            JObj root = Json.ParseObject(text);
            List<object> flags = root["flags"] as List<object>;
            if (flags == null) return records;

            for (int i = 0; i < flags.Count; i++)
            {
                JObj item = flags[i] as JObj;
                if (item == null) continue;

                string name = item["name"] as string;
                if (string.IsNullOrEmpty(name)) continue;

                string whenText = item["when"] as string;
                DateTime when;
                if (string.IsNullOrEmpty(whenText) ||
                    !DateTime.TryParseExact(whenText, WhenFormat, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out when))
                    continue;

                string value = item["value"] as string;
                string pid = item["pid"] as string;
                records.Add(new MemoryFlagRecord(name, value ?? string.Empty, when,
                    pid ?? string.Empty));
            }

            Sort(records);
            return records;
        }

        private static List<MemoryFlagRecord> LoadUnlocked(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return new List<MemoryFlagRecord>();
                return Parse(File.ReadAllText(path));
            }
            catch (FormatException)
            {
                return new List<MemoryFlagRecord>();
            }
            catch (IOException)
            {
                return new List<MemoryFlagRecord>();
            }
            catch (UnauthorizedAccessException)
            {
                return new List<MemoryFlagRecord>();
            }
            catch (System.Security.SecurityException)
            {
                return new List<MemoryFlagRecord>();
            }
        }

        private static void Sort(List<MemoryFlagRecord> records)
        {
            records.Sort(delegate (MemoryFlagRecord a, MemoryFlagRecord b)
            {
                int byTime = b.When.CompareTo(a.When);
                if (byTime != 0) return byTime;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }
    }
}
