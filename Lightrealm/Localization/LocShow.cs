using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    public static partial class Loc
    {
        sealed class Piece { public string From, To; }
        sealed class Pattern { public System.Text.RegularExpressions.Regex Re; public string[] Slots; public string To; }
        static readonly System.Text.RegularExpressions.Regex SlotRx = new System.Text.RegularExpressions.Regex(@"\{[A-Za-z]+\}|/m\b|\^p\b|\[[A-Z_]+\]");
        static List<Pattern> _patterns = new List<Pattern>();
        static Dictionary<string, string> _exactUpper = new Dictionary<string, string>(StringComparer.Ordinal);   // panel titles drawn in capitals
        static List<Piece> _punctPieces = new List<Piece>();   // "(empty)"

        static int _showVersion = -1;
        static bool _showIdentity = true;
        static Dictionary<string, string> _exact = new Dictionary<string, string>(StringComparer.Ordinal);
        static Dictionary<string, List<Piece>> _byFirstWord = new Dictionary<string, List<Piece>>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> _showCache = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly HashSet<string> _rendered = new HashSet<string>(StringComparer.Ordinal);
        static readonly object _showLock = new object();

        public static string Show(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return s;
            }
            EnsureShowIndex();
            if (_showIdentity)
            {
                return s;
            }
            lock (_showLock)
            {
                if (_showCache.TryGetValue(s, out var c))
                {
                    return c;
                }
                if (_rendered.Contains(s))
                {
                    return s; // already made from the language file
                }
            }
            string r = ShowCore(s);
            lock (_showLock)
            {
                if (_showCache.Count > 40000)
                {
                    _showCache.Clear();
                }
                _showCache[s] = r;
            }
            return r;
        }

        // remembers text Loc made (so Show doesn't translate it a second time)
        static string Made(string s)
        {
            if (_showIdentity || s == null || s.Length == 0)
            {
                return s;
            }
            lock (_showLock)
            {
                if (_rendered.Count > 40000)
                {
                    _rendered.Clear();
                }
                _rendered.Add(s);
            }
            return s;
        }

        // Rebuilt only when the language changes or a newly seen English line translates to something else.
        // (Rebuilding on every first-seen line was a big in-game stutter: thousands of lines appear as you play.)
        static void EnsureShowIndex()
        {
            if (_showVersion == Version && _newSources.IsEmpty)
            {
                return;
            }
            lock (_showLock)
            {
                if (_showVersion == Version)
                {
                    bool changed = false;
                    while (_newSources.TryDequeue(out var n))
                        if (!changed && Lookup(n.Id, false) is LocTemplate t && t.Format(_ => null) != n.Code)
                        {
                            changed = true;
                        }
                    if (!changed)
                    {
                        return;
                    }
                }
                while (_newSources.TryDequeue(out _)) { }
                var exact = new Dictionary<string, string>(StringComparer.Ordinal);
                var byFirst = new Dictionary<string, List<Piece>>(StringComparer.OrdinalIgnoreCase);
                var patterns = new List<Pattern>();
                var upper = new Dictionary<string, string>(StringComparer.Ordinal);
                var punct = new List<Piece>();
                void Add(string code, string id, bool pieces)
                {
                    var t = Lookup(id, false);
                    if (t == null)
                    {
                        return;
                    }
                    string to = t.Format(n => null);
                    if (to == code)
                    {
                        return; // unchanged: nothing to do
                    }
                    exact[code] = to;
                    upper[code.ToUpperInvariant()] = to.ToUpperInvariant();
                    if (!pieces)
                    {
                        return;
                    }
                    if (SlotRx.IsMatch(code))
                    {
                        var pat = MakePattern(code, to);
                        if (pat != null)
                        {
                            patterns.Add(pat);
                        }
                        return;
                    }
                    string from = code.Trim();
                    if (from.Length < 2)
                    {
                        return;
                    }
                    if (!char.IsLetter(from[0]))
                    {
                        if (from.Any(char.IsLetter))
                        {
                            punct.Add(new Piece { From = from, To = to.Trim() });
                        }
                        return;
                    }
                    string toTrim = to.Trim();
                    string first = FirstWord(from, 0);
                    if (!byFirst.TryGetValue(first, out var l))
                    {
                        byFirst[first] = l = new List<Piece>();
                    }
                    l.Add(new Piece { From = from, To = toTrim });
                }
                foreach (var kv in LocLabels.Map) Add(kv.Key, kv.Value, false);
                foreach (var kv in _labelText) Add(kv.Key, kv.Value, false);
                foreach (var kv in LocSource.Map) Add(kv.Key, kv.Value, true);
                foreach (var kv in _sourceText) Add(kv.Key, kv.Value, true);
                foreach (var l in byFirst.Values) l.Sort((a, b) => b.From.Length.CompareTo(a.From.Length));
                _exact = exact;
                _byFirstWord = byFirst;
                _patterns = patterns;
                _exactUpper = upper;
                _punctPieces = punct;
                _showIdentity = exact.Count == 0;
                _showCache.Clear();
                _rendered.Clear();
                _showVersion = Version;
            }
        }

        static string FirstWord(string s, int i)
        {
            int j = i;
            while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '\'' || s[j] == '-')) j++;
            return s.Substring(i, j - i);
        }

        static Pattern MakePattern(string code, string to)
        {
            var parts = SlotRx.Split(code);
            var slots = SlotRx.Matches(code).Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToArray();
            if (parts.Sum(p => p.Trim().Length) < 6)
            {
                return null; // nearly all slot: would match anything
            }
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                sb.Append(System.Text.RegularExpressions.Regex.Escape(parts[i]));
                if (i < slots.Length)
                {
                    sb.Append(i == 0 && parts[0].Length == 0 ? @"([^.!?:""\n]+?)"
                    : i == slots.Length - 1 && parts[i + 1].Length == 0 ? @"([^.!?\n]+)"   // a slot ending the text: the whole name, not one letter
                    : "(.+?)");
                }
            }
            string body = sb.ToString();
            if (char.IsLetter(code[0]))
            {
                body = "(?<![A-Za-z])" + body;
            }
            try { return new Pattern { Re = new System.Text.RegularExpressions.Regex(body, System.Text.RegularExpressions.RegexOptions.CultureInvariant), Slots = slots, To = to }; }
            catch { return null; }
        }

        static string ApplyPatterns(string s)
        {
            foreach (var p in _patterns)
            {
                var m = p.Re.Match(s);
                if (!m.Success)
                {
                    continue;
                }
                string to = p.To;
                for (int i = 0; i < p.Slots.Length && i + 1 < m.Groups.Count; i++) to = ReplaceFirst(to, p.Slots[i], m.Groups[i + 1].Value);
                s = s.Substring(0, m.Index) + to + s.Substring(m.Index + m.Length);
            }
            return s;
        }

        static string ReplaceFirst(string s, string what, string with)
        {
            int i = s.IndexOf(what, StringComparison.Ordinal);
            return i < 0 ? s : s.Substring(0, i) + with + s.Substring(i + what.Length);
        }

        static string ShowCore(string s)
        {
            if (_patterns.Count > 0)
            {
                s = ApplyPatterns(s);
            }
            if (_exact.TryGetValue(s, out var whole))
            {
                return whole;
            }
            if (_exactUpper.TryGetValue(s, out whole))
            {
                return whole;
            }
            foreach (var p in _punctPieces)
            {
                if (s.Contains(p.From))
                {
                    s = s.Replace(p.From, p.To);
                }
            }
            if (_exact.TryGetValue(s, out whole))
            {
                return whole;
            }
            string trimmed = s.Trim();
            if (trimmed.Length != s.Length && _exact.TryGetValue(trimmed, out whole))
            {
                return s.Substring(0, s.IndexOf(trimmed, StringComparison.Ordinal)) + whole + s.Substring(s.IndexOf(trimmed, StringComparison.Ordinal) + trimmed.Length);
            }
            StringBuilder sb = null;
            int i = 0, copied = 0;
            while (i < s.Length)
            {
                bool wordStart = char.IsLetter(s[i]) && (i == 0 || !char.IsLetterOrDigit(s[i - 1]));
                if (!wordStart)
                {
                    i++;
                    continue;
                }
                string first = FirstWord(s, i);
                if (_byFirstWord.TryGetValue(first, out var cands))
                {
                    Piece hit = null;
                    foreach (var p in cands)
                    {
                        int len = p.From.Length;
                        if (i + len > s.Length)
                        {
                            continue;
                        }
                        if (i + len < s.Length && char.IsLetterOrDigit(s[i + len]))
                        {
                            continue;
                        }
                        // the first letter may be capitalised by the game
                        if (char.ToLowerInvariant(s[i]) != char.ToLowerInvariant(p.From[0]))
                        {
                            continue;
                        }
                        if (string.CompareOrdinal(s, i + 1, p.From, 1, len - 1) != 0)
                        {
                            continue;
                        }
                        if (s[i] != p.From[0] && !(i == 0 || IsSentenceStart(s, i)))
                        {
                            continue;
                        }
                        hit = p; break;
                    }
                    if (hit != null)
                    {
                        sb ??= new StringBuilder(s.Length + 16);
                        sb.Append(s, copied, i - copied);
                        string to = hit.To;
                        if (to.Length > 0 && char.IsUpper(s[i]) && !char.IsUpper(hit.From[0]))
                        {
                            to = char.ToUpperInvariant(to[0]) + to.Substring(1);
                        }
                        sb.Append(to);
                        i += hit.From.Length;
                        copied = i;
                        continue;
                    }
                }
                i += Math.Max(1, first.Length);
            }
            if (sb == null)
            {
                return s;
            }
            sb.Append(s, copied, s.Length - copied);
            return sb.ToString();
        }

        static bool IsSentenceStart(string s, int i)
        {
            int k = i - 1;
            while (k >= 0 && s[k] == ' ') k--;
            return k < 0 || s[k] == '.' || s[k] == '!' || s[k] == '?' || s[k] == '\n' || s[k] == '"' || s[k] == ':';
        }
    }
}
