using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DouShen
{
    /// <summary>
    /// 极简 JSON 工具：只支持本程序用到的对象、数组、字符串、布尔、数字。
    /// 不引第三方库，保证单 exe 即可运行。
    /// </summary>
    internal static class Json
    {
        // ---------- 序列化 ----------
        public static string Write(object value)
        {
            StringBuilder sb = new StringBuilder();
            WriteValue(sb, value, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value, int indent)
        {
            if (value == null) { sb.Append("null"); return; }

            if (value is IDictionary<string, object>)
            {
                IDictionary<string, object> d = (IDictionary<string, object>)value;
                if (d.Count == 0) { sb.Append("{}"); return; }
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in d)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.AppendLine();
                    sb.Append(new string(' ', (indent + 1) * 2));
                    WriteString(sb, kv.Key);
                    sb.Append(": ");
                    WriteValue(sb, kv.Value, indent + 1);
                }
                sb.AppendLine();
                sb.Append(new string(' ', indent * 2));
                sb.Append('}');
            }
            else if (value is IList<object>)
            {
                IList<object> a = (IList<object>)value;
                if (a.Count == 0) { sb.Append("[]"); return; }
                sb.Append('[');
                bool first = true;
                foreach (object item in a)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.AppendLine();
                    sb.Append(new string(' ', (indent + 1) * 2));
                    WriteValue(sb, item, indent + 1);
                }
                sb.AppendLine();
                sb.Append(new string(' ', indent * 2));
                sb.Append(']');
            }
            else if (value is bool)
            {
                sb.Append(((bool)value) ? "true" : "false");
            }
            else if (value is int || value is long)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            else if (value is double)
            {
                sb.Append(((double)value).ToString("R", CultureInfo.InvariantCulture));
            }
            else
            {
                WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (s != null)
            {
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else sb.Append(c);
                            break;
                    }
                }
            }
            sb.Append('"');
        }

        // ---------- 解析 ----------
        public static object Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int pos = 0;
            object value = ParseValue(text, ref pos);
            return value;
        }

        public static Dictionary<string, object> ParseObject(string text)
        {
            return Parse(text) as Dictionary<string, object>;
        }

        private static object ParseValue(string text, ref int pos)
        {
            SkipSpace(text, ref pos);
            if (pos >= text.Length) return null;
            char c = text[pos];
            if (c == '{') return ParseObjectBody(text, ref pos);
            if (c == '[') return ParseArray(text, ref pos);
            if (c == '"') return ParseString(text, ref pos);
            if (c == 't' || c == 'f') return ParseBool(text, ref pos);
            if (c == 'n') { pos += 4; return null; }
            return ParseNumber(text, ref pos);
        }

        private static Dictionary<string, object> ParseObjectBody(string text, ref int pos)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            pos++; // {
            SkipSpace(text, ref pos);
            if (pos < text.Length && text[pos] == '}') { pos++; return d; }
            while (pos < text.Length)
            {
                SkipSpace(text, ref pos);
                string key = ParseString(text, ref pos);
                SkipSpace(text, ref pos);
                if (pos < text.Length && text[pos] == ':') pos++;
                object val = ParseValue(text, ref pos);
                d[key] = val;
                SkipSpace(text, ref pos);
                if (pos < text.Length && text[pos] == ',') { pos++; continue; }
                if (pos < text.Length && text[pos] == '}') { pos++; break; }
                break;
            }
            return d;
        }

        private static List<object> ParseArray(string text, ref int pos)
        {
            List<object> a = new List<object>();
            pos++; // [
            SkipSpace(text, ref pos);
            if (pos < text.Length && text[pos] == ']') { pos++; return a; }
            while (pos < text.Length)
            {
                object val = ParseValue(text, ref pos);
                a.Add(val);
                SkipSpace(text, ref pos);
                if (pos < text.Length && text[pos] == ',') { pos++; continue; }
                if (pos < text.Length && text[pos] == ']') { pos++; break; }
                break;
            }
            return a;
        }

        private static string ParseString(string text, ref int pos)
        {
            StringBuilder sb = new StringBuilder();
            pos++; // opening quote
            while (pos < text.Length)
            {
                char c = text[pos++];
                if (c == '"') break;
                if (c == '\\' && pos < text.Length)
                {
                    char e = text[pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (pos + 4 <= text.Length)
                            {
                                string hex = text.Substring(pos, 4);
                                sb.Append((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                                pos += 4;
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static object ParseBool(string text, ref int pos)
        {
            if (text[pos] == 't') { pos += 4; return true; }
            pos += 5;
            return false;
        }

        private static object ParseNumber(string text, ref int pos)
        {
            int start = pos;
            while (pos < text.Length)
            {
                char c = text[pos];
                if (char.IsDigit(c) || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') pos++;
                else break;
            }
            string num = text.Substring(start, pos - start);
            long l;
            if (long.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
            {
                if (l >= int.MinValue && l <= int.MaxValue) return (int)l;
                return l;
            }
            double d;
            if (double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return 0;
        }

        private static void SkipSpace(string text, ref int pos)
        {
            while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
        }

        // ---------- 取值辅助 ----------
        public static string GetString(IDictionary<string, object> d, string key, string fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            return Convert.ToString(d[key], CultureInfo.InvariantCulture);
        }

        public static bool GetBool(IDictionary<string, object> d, string key, bool fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            if (d[key] is bool) return (bool)d[key];
            return Convert.ToString(d[key], CultureInfo.InvariantCulture) == "true";
        }

        public static int GetInt(IDictionary<string, object> d, string key, int fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToInt32(d[key], CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        public static long GetLong(IDictionary<string, object> d, string key, long fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToInt64(d[key], CultureInfo.InvariantCulture); } catch { return fallback; }
        }
    }
}
