using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Keep byte-for-byte formatting outside our own member. Only index keys and
// spans when editing client JSON/JSONC. Never deserialize other clients' data
// into CLR types or serialize an entire config back over someone's comments.
internal static class AgentJson
{
    internal const int Limit = 1024 * 1024;
    internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    internal static string Write(object value)
    {
        return new JavaScriptSerializer { MaxJsonLength = Limit * 8, RecursionLimit = 64 }.Serialize(value);
    }

    internal static Map Object(params object[] pairs)
    {
        var result = new Map();
        for (int i = 0; i < pairs.Length; i += 2) result.Add((string)pairs[i], pairs[i+1]);
        return result;
    }

    internal static T Get<T>(this Map data, string key, T fallback = default(T))
    {
        object value;
        if (data == null || !data.TryGetValue(key, out value)) return fallback;
        if (!(value is T)) throw new ArgumentException("Invalid field: " + key);
        return (T)value;
    }

    internal static Map Read(string text)
    {
        var parsed = new Reader(text, false).Read().Value as Map;
        if (parsed == null) throw new InvalidDataException();
        return parsed;
    }

    internal sealed class Span
    {
        internal int Key, Start, End, Comma = -1;
        internal object Value;
        internal Dictionary<string, Span> Fields;

        internal Span Field(string key)
        {
            if (Fields == null) throw new InvalidDataException();
            Span item;
            return Fields.TryGetValue(key, out item) ? item : null;
        }
    }

    internal static Span Index(string json) { return new Reader(json, true).Read(); }

    private sealed class Reader
    {
        private readonly string s;
        private readonly bool config;
        private int at;
        internal Reader(string text, bool comments) { s = text; config = comments; }
        private char Peek { get { return at < s.Length ? s[at] : '\0'; } }
        private bool Take(char c) { if (Peek != c) return false; at++; return true; }
        private void Need(char c) { if (!Take(c)) throw new InvalidDataException(); }
        private void Space()
        {
            while (true)
            {
                if (Take(' ') || Take('\t') || Take('\r') || Take('\n')) continue;
                if (!config || !Take('/')) return;
                if (Take('/')) { while (at < s.Length && Peek != '\n' && Peek != '\r') at++; }
                else
                {
                    Need('*');
                    int end = s.IndexOf("*/", at, StringComparison.Ordinal);
                    if (end < 0) throw new InvalidDataException();
                    at = end + 2;
                }
            }
        }

        internal Span Read()
        {
            var value = Parse(0);
            Space();
            if (at != s.Length) throw new InvalidDataException();
            return value;
        }

        private string Quoted(bool decode)
        {
            Need('"');
            int start = at;
            StringBuilder buffer = null;
            while (Peek != '"')
            {
                if (Peek < ' ') throw new InvalidDataException();
                if (Peek != '\\') { at++; continue; }
                if (decode)
                {
                    if (buffer == null) buffer = new StringBuilder();
                    buffer.Append(s, start, at - start);
                }
                at++;
                char c = Peek;
                if (Take('u'))
                {
                    ushort hex;
                    if (at + 4 > s.Length || !UInt16.TryParse(s.Substring(at,4), NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture, out hex)) throw new InvalidDataException();
                    at += 4;
                    c = (char)hex;
                }
                else
                {
                    int i = "\"\\/bfnrt".IndexOf(c);
                    if (i < 0) throw new InvalidDataException();
                    c = "\"\\/\b\f\n\r\t"[i];
                    at++;
                }
                if (decode) buffer.Append(c);
                start = at;
            }
            int length = at++ - start;
            if (!decode) return null;
            return buffer == null ? s.Substring(start, length) : buffer.Append(s, start, length).ToString();
        }

        private void Digits()
        {
            int start = at;
            while (Peek >= '0' && Peek <= '9') at++;
            if (start == at) throw new InvalidDataException();
        }

        private object Primitive()
        {
            if (Peek == '"') return Quoted(!config);
            foreach (string word in new[] {"null", "true", "false"})
                if (at + word.Length <= s.Length && String.CompareOrdinal(s, at, word, 0, word.Length) == 0)
                {
                    at += word.Length;
                    return word == "null" ? null : (object)(word == "true");
                }
            int start = at;
            Take('-');
            if (!Take('0')) Digits();
            if (Take('.')) Digits();
            if (Take('E') || Take('e')) { if (!Take('-')) Take('+'); Digits(); }
            if (config) return null;
            long number;
            string token = s.Substring(start, at-start);
            if (Int64.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                return number >= Int32.MinValue && number <= Int32.MaxValue ? (object)(int)number : number;
            return Decimal.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private Span Parse(int depth)
        {
            if (depth > 64) throw new InvalidDataException();
            Space();
            var span = new Span { Start = at };
            bool obj = Take('{');
            if (obj || Take('['))
            {
                var fields = obj ? new Dictionary<string,Span>() : null;
                var list = !obj && !config ? new List<object>() : null;
                char stop = obj ? '}' : ']';
                Space();
                if (Peek != stop) while (true)
                {
                    int key = at;
                    string name = null;
                    if (obj) { name = Quoted(true); Space(); Need(':'); }
                    var child = Parse(depth + 1);
                    child.Key = key;
                    if (obj) fields.Add(name, child);
                    else if (!config) list.Add(child.Value);
                    Space();
                    if (!Take(',')) break;
                    child.Comma = at-1;
                    Space();
                    if (config && Peek == stop) break;
                }
                Need(stop);
                if (config) span.Fields = fields;
                else span.Value = obj ? (object)fields.ToDictionary(p => p.Key, p => p.Value.Value) : list.ToArray();
            }
            else span.Value = Primitive();
            span.End = at;
            return span;
        }
    }
}
