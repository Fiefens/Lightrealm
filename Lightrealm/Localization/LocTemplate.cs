using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Lightrealm
{
    public sealed class LocTemplate
    {
        abstract class Part { }
        sealed class Lit : Part { public string Text; }
        sealed class Arg : Part { public string Name; }

        readonly List<Part> _parts = new List<Part>();
        public string Source { get; private set; }
        // Null when the text parsed; otherwise what is wrong with it
        public string Error { get; private set; }

        LocTemplate() { }

        public static LocTemplate Parse(string text)
        {
            var t = new LocTemplate { Source = text ?? "" };
            try { t.ParseInto(t.Source); }
            catch (FormatException e) { t.Error = e.Message; t._parts.Clear(); t._parts.Add(new Lit { Text = t.Source }); }
            return t;
        }

        void ParseInto(string s)
        {
            var sb = new StringBuilder();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length && (s[i + 1] == '{' || s[i + 1] == '}' || s[i + 1] == '\\'))
                {
                    sb.Append(s[i + 1]); i += 2; continue;
                }
                if (c == '}')
                {
                    throw new FormatException("unmatched '}' at " + i);
                }
                if (c == '{')
                {
                    if (sb.Length > 0)
                    {
                        _parts.Add(new Lit { Text = sb.ToString() });
                        sb.Clear();
                    }
                    int start = ++i;
                    while (i < s.Length && s[i] != '}' && s[i] != '{') i++;
                    if (i >= s.Length)
                    {
                        throw new FormatException("unterminated '{' at " + (start - 1));
                    }
                    string name = s.Substring(start, i - start).Trim();
                    if (name.Length == 0 || s[i] == '{')
                    {
                        throw new FormatException("empty or bad placeholder at " + (start - 1));
                    }
                    _parts.Add(new Arg { Name = name }); i++;
                    continue;
                }
                sb.Append(c); i++;
            }
            if (sb.Length > 0)
            {
                _parts.Add(new Lit { Text = sb.ToString() });
            }
        }

        public static string BaseName(string n) { int d = n.IndexOf('.'); return d < 0 ? n : n.Substring(0, d); }

        // every placeholder name the text uses (attributes stripped)
        public HashSet<string> Names()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in _parts)
            {
                if (p is Arg a)
                {
                    set.Add(BaseName(a.Name));
                }
            }
            return set;
        }

        public bool Uses(string name)
        {
            foreach (var p in _parts)
            {
                if (p is Arg a && a.Name == name)
                {
                    return true;
                }
            }
            return false;
        }

        // fills the text
        public string Format(Func<string, string> arg, Func<string, string, string> extra = null)
        {
            if (_parts.Count == 1 && _parts[0] is Lit only)
            {
                return only.Text;
            }
            var sb = new StringBuilder();
            string lastNumber = null;
            foreach (var p in _parts)
            {
                if (p is Lit l)
                {
                    sb.Append(l.Text);
                    continue;
                }
                var a = (Arg)p;
                string v = extra?.Invoke(a.Name, lastNumber);
                if (v == null)
                {
                    v = arg(BaseName(a.Name));
                    if (v != null && IsNumber(v))
                    {
                        lastNumber = v;
                    }
                }
                sb.Append(v ?? "{" + a.Name + "}");
            }
            return sb.ToString();
        }

        public static bool IsNumber(string v) =>
            double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out _) || double.TryParse(v, NumberStyles.Float, CultureInfo.CurrentCulture, out _);

        // "one" for 1, "other" for any other number, null when
        public static string PluralKey(string v)
        {
            if (v == null)
            {
                return null;
            }
            if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
                || double.TryParse(v, NumberStyles.Float, CultureInfo.CurrentCulture, out n))
            {
                return n == 1 ? "one" : "other";
            }
            return null;
        }

        // escapes plain text so it reads back unchanged
        public static string Escape(string s)
        {
            if (s.IndexOfAny(new[] { '{', '}', '\\' }) < 0)
            {
                return s;
            }
            var sb = new StringBuilder(s.Length + 4);
            foreach (char c in s)
            {
                if (c == '{' || c == '}' || c == '\\')
                {
                    sb.Append('\\');
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
