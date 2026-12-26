// Ordered JSON reader/writer. No dependencies: .NET Framework has none in the box.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BRStrap.Core
{
    public sealed class JObj : IEnumerable<KeyValuePair<string, object>>
    {
        private readonly List<string> _order = new List<string>();
        private readonly Dictionary<string, object> _values =
            new Dictionary<string, object>(StringComparer.Ordinal);

        public int Count { get { return _order.Count; } }

        public IEnumerable<string> Keys { get { return _order; } }

        public bool Has(string key) { return _values.ContainsKey(key); }

        public object this[string key]
        {
            get
            {
                object value;
                return _values.TryGetValue(key, out value) ? value : null;
            }
            set
            {
                if (!_values.ContainsKey(key)) _order.Add(key);
                _values[key] = value;
            }
        }

        public void Remove(string key)
        {
            if (_values.Remove(key)) _order.Remove(key);
        }

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator()
        {
            for (int i = 0; i < _order.Count; i++)
                yield return new KeyValuePair<string, object>(_order[i], _values[_order[i]]);
        }

        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    public static class Json
    {
        public static object Parse(string text)
        {
            if (text == null) throw new FormatException("empty input");
            int index = 0;
            object value = ReadValue(text, ref index, 0);
            Skip(text, ref index);
            if (index < text.Length) throw new FormatException("trailing data at " + index);
            return value;
        }

        public static JObj ParseObject(string text)
        {
            JObj map = Parse(text) as JObj;
            if (map == null) throw new FormatException("root is not an object");
            return map;
        }

        public static string Write(object value, bool pretty)
        {
            StringBuilder builder = new StringBuilder();
            WriteValue(builder, value, pretty, 0);
            return builder.ToString();
        }

        // ---------- reader ----------

        private const int MaxDepth = 128;

        private static object ReadValue(string text, ref int i, int depth)
        {
            if (depth > MaxDepth) throw new FormatException("nested too deep at " + i);

            Skip(text, ref i);
            if (i >= text.Length) throw new FormatException("unexpected end of input");

            char c = text[i];
            if (c == '{') return ReadObject(text, ref i, depth);
            if (c == '[') return ReadArray(text, ref i, depth);
            if (c == '"') return ReadString(text, ref i);
            if (c == 't') { Expect(text, ref i, "true"); return true; }
            if (c == 'f') { Expect(text, ref i, "false"); return false; }
            if (c == 'n') { Expect(text, ref i, "null"); return null; }
            return ReadNumber(text, ref i);
        }

        private static JObj ReadObject(string text, ref int i, int depth)
        {
            JObj map = new JObj();
            i++;
            Skip(text, ref i);
            if (i < text.Length && text[i] == '}') { i++; return map; }

            while (true)
            {
                Skip(text, ref i);
                if (i >= text.Length || text[i] != '"')
                    throw new FormatException("expected key at " + i);

                string key = ReadString(text, ref i);
                Skip(text, ref i);
                if (i >= text.Length || text[i] != ':')
                    throw new FormatException("expected ':' at " + i);
                i++;

                map[key] = ReadValue(text, ref i, depth + 1);
                Skip(text, ref i);

                if (i >= text.Length) throw new FormatException("unterminated object");
                if (text[i] == ',') { i++; continue; }
                if (text[i] == '}') { i++; return map; }
                throw new FormatException("expected ',' or '}' at " + i);
            }
        }

        private static List<object> ReadArray(string text, ref int i, int depth)
        {
            List<object> list = new List<object>();
            i++;
            Skip(text, ref i);
            if (i < text.Length && text[i] == ']') { i++; return list; }

            while (true)
            {
                list.Add(ReadValue(text, ref i, depth + 1));
                Skip(text, ref i);

                if (i >= text.Length) throw new FormatException("unterminated array");
                if (text[i] == ',') { i++; continue; }
                if (text[i] == ']') { i++; return list; }
                throw new FormatException("expected ',' or ']' at " + i);
            }
        }

        private static string ReadString(string text, ref int i)
        {
            i++;
            StringBuilder builder = new StringBuilder();

            while (i < text.Length)
            {
                char c = text[i++];
                if (c == '"') return builder.ToString();

                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (i >= text.Length) break;
                char escape = text[i++];
                switch (escape)
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (i + 4 > text.Length) throw new FormatException("bad \\u escape");
                        builder.Append((char)int.Parse(text.Substring(i, 4),
                            NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException("bad escape \\" + escape);
                }
            }

            throw new FormatException("unterminated string");
        }

        private static object ReadNumber(string text, ref int i)
        {
            int start = i;
            if (i < text.Length && (text[i] == '-' || text[i] == '+')) i++;

            bool real = false;
            while (i < text.Length)
            {
                char c = text[i];
                if (c >= '0' && c <= '9') { i++; continue; }
                if (c == '.' || c == 'e' || c == 'E' || c == '-' || c == '+') { real = true; i++; continue; }
                break;
            }

            if (i == start) throw new FormatException("expected value at " + start);
            string slice = text.Substring(start, i - start);

            if (!real)
            {
                long whole;
                if (long.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out whole))
                    return whole;
            }

            double number;
            if (double.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                return number;

            throw new FormatException("bad number '" + slice + "'");
        }

        private static void Expect(string text, ref int i, string word)
        {
            if (i + word.Length > text.Length ||
                string.CompareOrdinal(text, i, word, 0, word.Length) != 0)
                throw new FormatException("expected " + word + " at " + i);
            i += word.Length;
        }

        private static void Skip(string text, ref int i)
        {
            while (i < text.Length)
            {
                char c = text[i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\uFEFF') { i++; continue; }
                break;
            }
        }

        // ---------- writer ----------

        private static void WriteValue(StringBuilder builder, object value, bool pretty, int depth)
        {
            if (value == null) { builder.Append("null"); return; }

            string text = value as string;
            if (text != null) { WriteString(builder, text); return; }
            if (value is bool) { builder.Append(((bool)value) ? "true" : "false"); return; }
            if (value is long) { builder.Append(((long)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is int) { builder.Append(((int)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is double)
            {
                double number = (double)value;
                // PowerShell-style specials would produce invalid JSON.
                if (double.IsNaN(number) || double.IsInfinity(number))
                    WriteString(builder, number.ToString(CultureInfo.InvariantCulture));
                else
                    builder.Append(number.ToString("R", CultureInfo.InvariantCulture));
                return;
            }

            JObj map = value as JObj;
            if (map != null) { WriteObject(builder, map, pretty, depth); return; }

            IEnumerable list = value as IEnumerable;
            if (list != null) { WriteArray(builder, list, pretty, depth); return; }

            WriteString(builder, Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static void WriteObject(StringBuilder builder, JObj map, bool pretty, int depth)
        {
            if (map.Count == 0) { builder.Append("{}"); return; }

            builder.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, object> pair in map)
            {
                if (!first) builder.Append(',');
                first = false;

                if (pretty) NewLine(builder, depth + 1);
                WriteString(builder, pair.Key);
                builder.Append(':');
                if (pretty) builder.Append(' ');
                WriteValue(builder, pair.Value, pretty, depth + 1);
            }

            if (pretty) NewLine(builder, depth);
            builder.Append('}');
        }

        private static void WriteArray(StringBuilder builder, IEnumerable list, bool pretty, int depth)
        {
            builder.Append('[');
            bool first = true;
            foreach (object item in list)
            {
                if (!first) builder.Append(',');
                first = false;
                if (pretty) NewLine(builder, depth + 1);
                WriteValue(builder, item, pretty, depth + 1);
            }
            if (pretty && !first) NewLine(builder, depth);
            builder.Append(']');
        }

        private static void NewLine(StringBuilder builder, int depth)
        {
            builder.Append('\n');
            builder.Append(' ', depth * 2);
        }

        private static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < ' ') builder.Append("\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else builder.Append(c);
                        break;
                }
            }
            builder.Append('"');
        }
    }
}
