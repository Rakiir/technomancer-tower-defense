using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Technomancer.Core
{
    /// <summary>
    /// Tiny dependency-free JSON reader/writer for save files.
    /// Objects parse to Dictionary&lt;string, object&gt;, arrays to List&lt;object&gt;,
    /// numbers to double, plus string, bool and null.
    /// </summary>
    public static class MiniJson
    {
        // ------------------------------------------------------------ Writing

        public sealed class Writer
        {
            private readonly StringBuilder _sb = new StringBuilder(1024);
            private bool _needComma;

            public Writer BeginObject() { Separator(); _sb.Append('{'); _needComma = false; return this; }
            public Writer EndObject() { _sb.Append('}'); _needComma = true; return this; }
            public Writer BeginArray() { Separator(); _sb.Append('['); _needComma = false; return this; }
            public Writer EndArray() { _sb.Append(']'); _needComma = true; return this; }

            public Writer Key(string key)
            {
                Separator();
                WriteString(key);
                _sb.Append(':');
                _needComma = false;
                return this;
            }

            public Writer Value(string v) { Separator(); if (v == null) _sb.Append("null"); else WriteString(v); _needComma = true; return this; }
            public Writer Value(bool v) { Separator(); _sb.Append(v ? "true" : "false"); _needComma = true; return this; }
            public Writer Value(long v) { Separator(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); _needComma = true; return this; }
            public Writer Value(double v)
            {
                Separator();
                if (double.IsNaN(v) || double.IsInfinity(v)) v = 0;
                _sb.Append(v.ToString("R", CultureInfo.InvariantCulture));
                _needComma = true;
                return this;
            }

            public Writer Field(string k, string v) => Key(k).Value(v);
            public Writer Field(string k, bool v) => Key(k).Value(v);
            public Writer Field(string k, long v) => Key(k).Value(v);
            public Writer Field(string k, double v) => Key(k).Value(v);

            public Writer Field(string k, long[] values)
            {
                Key(k).BeginArray();
                if (values != null) foreach (var v in values) Value(v);
                return EndArray();
            }

            private void Separator()
            {
                if (_needComma) _sb.Append(',');
                _needComma = false;
            }

            private void WriteString(string s)
            {
                _sb.Append('"');
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': _sb.Append("\\\""); break;
                        case '\\': _sb.Append("\\\\"); break;
                        case '\n': _sb.Append("\\n"); break;
                        case '\r': _sb.Append("\\r"); break;
                        case '\t': _sb.Append("\\t"); break;
                        default:
                            if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else _sb.Append(c);
                            break;
                    }
                }
                _sb.Append('"');
            }

            public override string ToString() => _sb.ToString();
        }

        // ------------------------------------------------------------ Reading

        public static object Parse(string json)
        {
            if (json == null) throw new FormatException("null input");
            int i = 0;
            object v = ParseValue(json, ref i, 0);
            SkipWs(json, ref i);
            if (i != json.Length) throw new FormatException("Trailing characters at " + i);
            return v;
        }

        public static bool TryParse(string json, out object value)
        {
            try { value = Parse(json); return true; }
            catch (FormatException) { value = null; return false; }
            catch (OverflowException) { value = null; return false; }
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static object ParseValue(string s, ref int i, int depth)
        {
            if (depth > 64) throw new FormatException("Nesting too deep");
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("Unexpected end");
            char c = s[i];
            switch (c)
            {
                case '{': return ParseObject(s, ref i, depth);
                case '[': return ParseArray(s, ref i, depth);
                case '"': return ParseString(s, ref i);
                case 't': Expect(s, ref i, "true"); return true;
                case 'f': Expect(s, ref i, "false"); return false;
                case 'n': Expect(s, ref i, "null"); return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref i);
                    throw new FormatException("Unexpected character '" + c + "' at " + i);
            }
        }

        private static void Expect(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw new FormatException("Expected " + word);
            i += word.Length;
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i, int depth)
        {
            var d = new Dictionary<string, object>();
            i++; // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new FormatException("Expected key at " + i);
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("Expected ':' at " + i);
                i++;
                d[key] = ParseValue(s, ref i, depth + 1);
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("Unterminated object");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw new FormatException("Expected ',' or '}' at " + i);
            }
        }

        private static List<object> ParseArray(string s, ref int i, int depth)
        {
            var list = new List<object>();
            i++; // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return list; }
            while (true)
            {
                list.Add(ParseValue(s, ref i, depth + 1));
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("Unterminated array");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return list; }
                throw new FormatException("Expected ',' or ']' at " + i);
            }
        }

        private static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("Bad unicode escape");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException("Bad escape");
                }
            }
            throw new FormatException("Unterminated string");
        }

        private static double ParseNumber(string s, ref int i)
        {
            int start = i;
            if (s[i] == '-') i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++;
            string num = s.Substring(start, i - start);
            if (!double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                throw new FormatException("Bad number '" + num + "'");
            return v;
        }

        // ------------------------------------------------------------ Typed helpers

        public static double GetNumber(Dictionary<string, object> d, string key, double fallback)
        {
            if (d != null && d.TryGetValue(key, out var v) && v is double n && !double.IsNaN(n) && !double.IsInfinity(n)) return n;
            return fallback;
        }

        public static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d != null && d.TryGetValue(key, out var v) && v is bool b) return b;
            return fallback;
        }

        public static string GetString(Dictionary<string, object> d, string key, string fallback)
        {
            if (d != null && d.TryGetValue(key, out var v) && v is string s) return s;
            return fallback;
        }

        public static Dictionary<string, object> GetObject(Dictionary<string, object> d, string key)
        {
            if (d != null && d.TryGetValue(key, out var v)) return v as Dictionary<string, object>;
            return null;
        }

        public static List<object> GetArray(Dictionary<string, object> d, string key)
        {
            if (d != null && d.TryGetValue(key, out var v)) return v as List<object>;
            return null;
        }

        public static long[] GetLongArray(Dictionary<string, object> d, string key, int length)
        {
            var result = new long[length];
            var arr = GetArray(d, key);
            if (arr == null) return result;
            for (int i = 0; i < length && i < arr.Count; i++)
                if (arr[i] is double n && n >= 0 && n < 9e15) result[i] = (long)n;
            return result;
        }
    }
}
