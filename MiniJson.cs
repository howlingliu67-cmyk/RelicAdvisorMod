using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RelicAdvisorMod
{
    /// <summary>极简 JSON 解析器（不依赖被 HybridCLR 裁剪的 System.Text.Json 或 Newtonsoft）。</summary>
    internal static class MiniJson
    {
        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            int i = 0;
            SkipWs(text, ref i);
            object value = ParseValue(text, ref i);
            SkipWs(text, ref i);
            return value;
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\uFEFF') i++;
                else break;
            }
        }

        private static object ParseValue(string s, ref int i)
        {
            if (i >= s.Length) throw new FormatException("JSON 意外结束");
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't') { Expect(s, ref i, "true"); return true; }
            if (c == 'f') { Expect(s, ref i, "false"); return false; }
            if (c == 'n') { Expect(s, ref i, "null"); return null; }
            return ParseNumber(s, ref i);
        }

        private static void Expect(string s, ref int i, string lit)
        {
            if (i + lit.Length > s.Length || string.CompareOrdinal(s, i, lit, 0, lit.Length) != 0)
                throw new FormatException("JSON 非法字面量，位置 " + i);
            i += lit.Length;
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++; // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new FormatException("JSON 对象键必须是字符串，位置 " + i);
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("JSON 缺少冒号，位置 " + i);
                i++;
                SkipWs(s, ref i);
                object val = ParseValue(s, ref i);
                d[key] = val;
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("JSON 对象未闭合");
                char c = s[i++];
                if (c == ',') continue;
                if (c == '}') return d;
                throw new FormatException("JSON 对象非法字符，位置 " + (i - 1));
            }
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            var list = new List<object>();
            i++; // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return list; }
            while (true)
            {
                SkipWs(s, ref i);
                list.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("JSON 数组未闭合");
                char c = s[i++];
                if (c == ',') continue;
                if (c == ']') return list;
                throw new FormatException("JSON 数组非法字符，位置 " + (i - 1));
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
                        if (i + 4 > s.Length) throw new FormatException("JSON \\u 转义不完整");
                        int code = int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        sb.Append((char)code);
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("JSON 字符串未闭合");
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            while (i < s.Length)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') i++;
                else break;
            }
            if (start == i) throw new FormatException("JSON 非法数字，位置 " + start);
            string tok = s.Substring(start, i - start);
            double d;
            if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                throw new FormatException("JSON 数字解析失败: " + tok);
            return d;
        }
    }

    internal static class JsonExt
    {
        public static Dictionary<string, object> AsDict(object o)
        {
            return o as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        public static List<object> AsList(object o)
        {
            return o as List<object> ?? new List<object>();
        }

        public static string Str(this Dictionary<string, object> d, string key, string def = "")
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is string) return (string)v;
            return def;
        }

        public static double Num(this Dictionary<string, object> d, string key, double def = 0.0)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is double) return (double)v;
            return def;
        }

        public static int Int(this Dictionary<string, object> d, string key, int def = 0)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is double) return (int)Math.Round((double)v);
            return def;
        }

        public static int? NullableInt(this Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is double) return (int)Math.Round((double)v);
            return null;
        }

        public static double? NullableNum(this Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is double) return (double)v;
            return null;
        }

        public static bool Bool(this Dictionary<string, object> d, string key, bool def = false)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is bool) return (bool)v;
            return def;
        }

        public static bool Has(this Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null;
        }

        public static List<string> StrList(this Dictionary<string, object> d, string key)
        {
            var list = new List<string>();
            object v;
            if (d == null || !d.TryGetValue(key, out v)) return list;
            var arr = v as List<object>;
            if (arr == null) return list;
            for (int i = 0; i < arr.Count; i++)
            {
                var s = arr[i] as string;
                if (s != null) list.Add(s);
            }
            return list;
        }

        public static Dictionary<string, object> Sub(this Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v)) return v as Dictionary<string, object> ?? new Dictionary<string, object>();
            return new Dictionary<string, object>();
        }
    }
}
