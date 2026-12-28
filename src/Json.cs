using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Meong
{
    /// <summary>Number kept as its original text, so echoed tool input is never altered.</summary>
    sealed class JNum { public readonly string Raw; public JNum(string r) { Raw = r; } public override string ToString() { return Raw; } }

    /// <summary>Tiny JSON reader/writer: avoids loading System.Web just for this.</summary>
    static class Json
    {
        public static object Parse(string s)
        {
            int i = 0; object v = Val(s, ref i, 0); Ws(s, ref i);
            if (i != s.Length) throw new FormatException("trailing data");
            return v;
        }
        static void Ws(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++; }
        static char At(string s, int i) { if (i >= s.Length) throw new FormatException("unexpected end"); return s[i]; }

        static object Val(string s, ref int i, int depth)
        {
            if (depth > 200) throw new FormatException("too deep");
            Ws(s, ref i);
            char c = At(s, i);
            if (c == '{')
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (At(s, i) == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); if (At(s, i) != '"') throw new FormatException("key expected");
                    string k = Str(s, ref i); Ws(s, ref i);
                    if (At(s, i++) != ':') throw new FormatException(": expected");
                    d[k] = Val(s, ref i, depth + 1); Ws(s, ref i);
                    char e = At(s, i++); if (e == '}') return d; if (e != ',') throw new FormatException(", expected");
                }
            }
            if (c == '[')
            {
                List<object> l = new List<object>();
                i++; Ws(s, ref i);
                if (At(s, i) == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Val(s, ref i, depth + 1)); Ws(s, ref i);
                    char e = At(s, i++); if (e == ']') return l; if (e != ',') throw new FormatException(", expected");
                }
            }
            if (c == '"') return Str(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && (char.IsDigit(s[i]) || "+-.eE".IndexOf(s[i]) >= 0)) i++;
            double dummy;
            string raw = s.Substring(st, i - st);
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out dummy)) throw new FormatException("bad value");
            return new JNum(raw);
        }

        static string Str(string s, ref int i)
        {
            i++;
            StringBuilder b = new StringBuilder();
            while (true)
            {
                char c = At(s, i++);
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                c = At(s, i++);
                switch (c)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("bad escape");
                        b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)); i += 4; break;
                    default: b.Append(c); break;
                }
            }
        }

        public static string Write(object v) { StringBuilder b = new StringBuilder(); W(b, v); return b.ToString(); }
        static void W(StringBuilder b, object v)
        {
            if (v == null) { b.Append("null"); return; }
            string s = v as string;
            if (s != null) { Q(b, s); return; }
            if (v is bool) { b.Append((bool)v ? "true" : "false"); return; }
            IDictionary<string, object> d = v as IDictionary<string, object>;
            if (d != null)
            {
                b.Append('{'); bool first = true;
                foreach (KeyValuePair<string, object> k in d) { if (!first) b.Append(','); first = false; Q(b, k.Key); b.Append(':'); W(b, k.Value); }
                b.Append('}'); return;
            }
            System.Collections.IEnumerable l = v as System.Collections.IEnumerable;
            if (l != null)
            {
                b.Append('['); bool first = true;
                foreach (object o in l) { if (!first) b.Append(','); first = false; W(b, o); }
                b.Append(']'); return;
            }
            b.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
        }
        static void Q(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c == '\n') b.Append("\\n");
                else if (c == '\r') b.Append("\\r");
                else if (c == '\t') b.Append("\\t");
                else if (c < 32 || c == '\u2028' || c == '\u2029' || char.IsSurrogate(c)) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            b.Append('"');
        }

        public static Dictionary<string, object> Obj(params object[] kv)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
        /// <summary>Walks nested objects; returns null when anything on the way is missing.</summary>
        public static object Get(object o, params string[] path)
        {
            foreach (string p in path)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(p, out o)) return null;
            }
            return o;
        }
        public static string S(object o, params string[] path) { return Get(o, path) as string; }
        public static bool B(object o, string key, bool def) { object v = Get(o, key); return v is bool ? (bool)v : def; }
        public static List<object> L(object o, params string[] path) { return Get(o, path) as List<object> ?? new List<object>(); }
    }
}
