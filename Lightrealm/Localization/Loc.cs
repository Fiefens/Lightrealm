using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lightrealm
{
    [Serializable]
    public sealed class LocString
    {
        public string Id;          // language-file ID; null for raw text
        public string Raw;         // raw text (when Id is null)
        public string[] Names;     // argument names
        public LocString[] Args;   // argument values (raw text or nested LocStrings)
        public LocString[] Parts;  // a concatenation (Loc.Cat / +): rendered one after another

        public bool IsRaw => Id == null && Parts == null;

        public static implicit operator LocString(string raw) => raw == null ? null : new LocString { Raw = raw };
        public static LocString operator +(LocString a, LocString b) => Loc.Cat(a, b);

        public string Render(bool english = false) => Loc.Render(this, english);
        // the text in English (what the game's logic and the shared world see)
        public string English => Loc.Render(this, true);
        public override string ToString() => Render();
    }

    public sealed class LangInfo
    {
        public string Name;          // = file name without .xlsx
        public string NativeName;    // the file's "language.native" text
        public string Path;
        public double Coverage;      // translated share of English's IDs (English = 1)
        public int Problems;
        public bool IsEnglish => Name == Loc.English;
    }

    public static partial class Loc
    {
        public const string English = "English";
        public const string NativeNameId = "language.native";

        sealed class Table
        {
            public readonly Dictionary<string, LocTemplate> Map = new Dictionary<string, LocTemplate>(StringComparer.Ordinal);
            public readonly HashSet<string> Choices = new HashSet<string>(StringComparer.Ordinal);
        }

        static Table _en, _cur;
        static readonly object _lock = new object();
        static readonly HashSet<string> _warned = new HashSet<string>();
        static readonly (string, object)[] NoArgs = new (string, object)[0];

        // Where language files are read from (the game's Content/lang folder)
        public static string LangDir = System.IO.Path.Combine(AppContext.BaseDirectory, "Content", "lang");
        public static string Current { get; private set; } = English;
        public static bool IsEnglish => _cur == null || ReferenceEquals(_cur, _en);
        // bumps on every load; caches of rendered text compare against it
        public static int Version { get; private set; }
        // fires after the language (or its file) changes
        public static event Action Changed;
        public static List<string> LastProblems { get; private set; } = new List<string>();

        static Table EnTable { get { if (_en == null) LoadEnglish(); return _en; } }

        // API

        // the text for
        public static string T(string id) => T(id, NoArgs);

        public static string T(string id, params (string name, object value)[] args)
        {
            var t = Lookup(id, false);
            if (t == null)
            {
                return Missing(id);
            }
            return Made(Fill(t, id, n => ArgText(args, n, false), false));
        }

        public static LocString S(string id) => new LocString { Id = id };

        public static LocString S(string id, params (string name, object value)[] args)
        {
            var s = new LocString { Id = id, Names = new string[args.Length], Args = new LocString[args.Length] };
            for (int i = 0; i < args.Length; i++)
            {
                s.Names[i] = args[i].name;
                s.Args[i] = args[i].value is LocString ls ? ls : new LocString { Raw = Convert.ToString(args[i].value) ?? "" };
            }
            return s;
        }

        public static string Label(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            string id = LabelId(text);
            return id != null && Has(id) ? T(id) : Show(text);
        }

        public static LocString LabelS(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            string id = LabelId(text);
            return id != null && Lookup(id, true) != null ? new LocString { Id = id } : (LocString)text;
        }

        // concatenation that keeps each piece's translation
        public static LocString Cat(params LocString[] parts)
        {
            var list = new List<LocString>();
            foreach (var p in parts)
            {
                if (p == null)
                {
                    continue;
                }
                if (p.Parts != null)
                {
                    list.AddRange(p.Parts);
                }
                else
                {
                    list.Add(p);
                }
            }
            return new LocString { Parts = list.ToArray() };
        }

        public static bool Has(string id) => Lookup(id, false) != null;

        // english text for what the game builds and keeps
        static readonly ConcurrentDictionary<string, string> _enCache = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        static readonly ConcurrentDictionary<string, byte> _enSeen = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        static readonly ConcurrentDictionary<string, string> _sourceText = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        static readonly ConcurrentDictionary<string, string> _labelText = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        static readonly ConcurrentQueue<(string Code, string Id)> _newSources = new ConcurrentQueue<(string Code, string Id)>();   // seen since Show's index was built

        public static string En(string id)
        {
            if (_enCache.TryGetValue(id, out var s))
            {
                return s;
            }
            var t = Lookup(id, true);
            if (t == null)
            {
                return Missing(id);
            }
            s = Fill(t, id, n => null, true);
            Seen(id, t, _sourceText);
            _enCache[id] = s;
            return s;
        }

        public static string En(string id, params (string name, object value)[] args)
        {
            var t = Lookup(id, true);
            if (t == null)
            {
                return Missing(id);
            }
            Seen(id, t, _sourceText);
            return Fill(t, id, n => ArgText(args, n, true), true);
        }

        // a button label the code also uses as a key
        public static string EnLabel(string id)
        {
            var t = Lookup(id, true);
            if (t == null)
            {
                return Missing(id);
            }
            Seen(id, t, _labelText);
            return t.Format(n => null);
        }

        // remembers which id made which english text, so Show and Label can find the translation
        static void Seen(string id, LocTemplate t, ConcurrentDictionary<string, string> into)
        {
            if (_enSeen.TryAdd(id, 0))
            {
                string code = t.Format(n => null);
                if (into.TryAdd(code, id))
                {
                    _newSources.Enqueue((code, id));
                }
            }
        }

        static string LabelId(string text)
        {
            if (_labelText.TryGetValue(text, out var id) || LocLabels.Map.TryGetValue(text, out id))
            {
                return id;
            }
            return null;
        }

        // First letter upper case
        public static string Cap(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return s ?? "";
            }
            return char.ToUpper(s[0], CultureInfo.InvariantCulture) + s.Substring(1);
        }

        public static string Render(LocString s, bool english)
        {
            if (s == null)
            {
                return "";
            }
            if (s.Parts != null)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var p in s.Parts) sb.Append(Render(p, english));
                return sb.ToString();
            }
            if (s.Id == null)
            {
                return english ? s.Raw ?? "" : Show(s.Raw ?? "");
            }
            var t = Lookup(s.Id, english);
            if (t == null)
            {
                return Missing(s.Id);
            }
            string r = Fill(t, s.Id, n => LsArg(s, n, english), english);
            return english ? r : Made(r);
        }

        public static string RenderOther(LocString s, string actorName)
        {
            if (s == null)
            {
                return "";
            }
            if (s.Id != null)
            {
                var t3 = Lookup(s.Id + ".3p", false);
                if (t3 != null)
                {
                    return Fill(t3, s.Id + ".3p", n => n == "actor" ? actorName : LsArg(s, n, false), false);
                }
            }
            return actorName + ": " + Render(s, false);
        }

        // loading

        public static bool Load(string language)
        {
            var en = EnTable;
            if (string.IsNullOrWhiteSpace(language) || string.Equals(language, English, StringComparison.OrdinalIgnoreCase))
            {
                lock (_lock) { _cur = en; Current = English; Version++; }
                Changed?.Invoke();
                return true;
            }
            var problems = new List<string>();
            string path = System.IO.Path.Combine(LangDir, language + ".xlsx");
            var rows = TryRead(path, problems);
            if (rows == null)
            {
                LastProblems = problems; WriteLog(problems);
                lock (_lock) { _cur = en; Current = English; Version++; }
                Changed?.Invoke();
                return false;
            }
            var table = Build(rows, en, problems, language);
            LastProblems = problems; WriteLog(problems);
            lock (_lock) { _cur = table; Current = language; Version++; }
            Changed?.Invoke();
            return true;
        }

        public static void Reload()
        {
            string lang = Current;
            lock (_lock) { _en = null; _cur = null; _warned.Clear(); }
            _enCache.Clear();
            _enSeen.Clear();
            LoadEnglish();
            Load(lang);
        }

        static void LoadEnglish()
        {
            lock (_lock)
            {
                if (_en != null)
                {
                    return;
                }
                var problems = new List<string>();
                var rows = TryRead(System.IO.Path.Combine(LangDir, English + ".xlsx"), problems);
                if (rows == null)
                {
                    // safety net: the copy built into the game
                    try
                    {
                        using var s = typeof(Loc).Assembly.GetManifestResourceStream("Lightrealm.lang.English.xlsx");
                        if (s != null)
                        {
                            var ms = new MemoryStream();
                            s.CopyTo(ms);
                            ms.Position = 0;
                            rows = LocXlsx.Read(ms);
                            problems.Add("English.xlsx: using the built-in copy");
                        }
                    }
                    catch (Exception e) { problems.Add("built-in English: " + e.Message); }
                }
                _en = Build(rows ?? new List<LocRow>(), null, problems, English);
                if (_cur == null)
                {
                    _cur = _en;
                }
                if (problems.Count > 0)
                {
                    LastProblems = problems;
                    WriteLog(problems);
                }
            }
        }

        static List<LocRow> TryRead(string path, List<string> problems)
        {
            if (!File.Exists(path))
            {
                problems.Add(System.IO.Path.GetFileName(path) + ": missing");
                return null;
            }
            try { return LocXlsx.Read(path); }
            catch (Exception e) { problems.Add(System.IO.Path.GetFileName(path) + ": unreadable (" + e.Message + ")"); return null; }
        }

        static Table Build(List<LocRow> rows, Table english, List<string> problems, string language)
        {
            var t = new Table();
            foreach (var r in rows)
            {
                if (r.Id.Length == 0)
                {
                    if (r.Text.Length > 0)
                    {
                        problems.Add($"{language} row {r.Row}: text without an ID");
                    }
                    continue;
                }
                if (r.Text.Length == 0)
                {
                    continue; // untranslated: English is used
                }
                if (t.Map.ContainsKey(r.Id))
                {
                    problems.Add($"{language} row {r.Row}: duplicate ID {r.Id} (first one kept)");
                    continue;
                }
                var tpl = LocTemplate.Parse(r.Text);
                if (tpl.Error != null)
                {
                    problems.Add($"{language} row {r.Row} ({r.Id}): {tpl.Error}");
                    continue;
                }
                if (english != null)
                {
                    if (!english.Map.TryGetValue(r.Id, out var en))
                    {
                        if (r.Id != NativeNameId && !r.Id.EndsWith(".3p", StringComparison.Ordinal))
                        {
                            problems.Add($"{language} row {r.Row}: ID {r.Id} isn't in English (ignored)");
                        }
                        if (r.Id != NativeNameId && !r.Id.EndsWith(".3p", StringComparison.Ordinal))
                        {
                            continue;
                        }
                    }
                    else if (!en.Names().SetEquals(tpl.Names()))
                    {
                        problems.Add($"{language} row {r.Row} ({r.Id}): placeholders {Show(tpl.Names())} don't match English {Show(en.Names())} (English used)");
                        continue;
                    }
                }
                t.Map[r.Id] = tpl;
            }
            foreach (var key in t.Map.Keys)
            {
                int b = key.LastIndexOf('.');
                if (b <= 0)
                {
                    continue;
                }
                int a2 = key.LastIndexOf('.', b - 1);
                if (a2 <= 0)
                {
                    continue;
                }
                t.Choices.Add(key.Substring(0, a2) + "|" + key.Substring(a2 + 1, b - a2 - 1));
            }
            return t;
        }

        static string Show(HashSet<string> names) => names.Count == 0 ? "(none)" : string.Join(", ", names.OrderBy(n => n).Select(n => "{" + n + "}"));

        // language list

        static readonly Regex FileName = new Regex(@"^\p{L}[\p{L} ()\-]*\.xlsx$", RegexOptions.IgnoreCase);

        public static List<LangInfo> Scan()
        {
            var list = new List<LangInfo>();
            var problems = new List<string>();
            var en = EnTable;
            int enCount = en.Map.Keys.Count(k => k != NativeNameId);
            list.Add(new LangInfo { Name = English, NativeName = NativeOf(en, English), Path = System.IO.Path.Combine(LangDir, "English.xlsx"), Coverage = 1 });
            if (Directory.Exists(LangDir))
            {
                foreach (var path in Directory.GetFiles(LangDir, "*.xlsx").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string file = System.IO.Path.GetFileName(path);
                    if (file.StartsWith("~$"))
                    {
                        continue; // Excel's lock file
                    }
                    string name = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (string.Equals(name, English, StringComparison.OrdinalIgnoreCase) || string.Equals(name, "NewEnglishProcess", StringComparison.OrdinalIgnoreCase))
                    {
                        continue; // NewEnglishProcess = English plus the rewrite in progress, not a language
                    }
                    if (!FileName.IsMatch(file))
                    {
                        problems.Add(file + ": not a valid language file name (letters, spaces, () and - only)");
                        continue;
                    }
                    if (list.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
                    {
                        problems.Add(file + ": duplicate language");
                        continue;
                    }
                    var rows = TryRead(path, problems);
                    if (rows == null)
                    {
                        continue;
                    }
                    var p2 = new List<string>();
                    var table = Build(rows, en, p2, name);
                    problems.AddRange(p2);
                    int translated = table.Map.Keys.Count(k => k != NativeNameId && en.Map.ContainsKey(k));
                    if (translated == 0 && !table.Map.ContainsKey(NativeNameId))
                    {
                        problems.Add(file + ": no usable rows");
                        continue;
                    }
                    list.Add(new LangInfo
                    {
                        Name = name, NativeName = NativeOf(table, name), Path = path, Problems = p2.Count,
                        Coverage = enCount == 0 ? 0 : Math.Min(1.0, translated / (double)enCount),
                    });
                }
            }
            WriteLog(problems);
            return list;
        }

        static string NativeOf(Table t, string fallback) =>
            t.Map.TryGetValue(NativeNameId, out var n) && n.Source.Trim().Length > 0 ? n.Source.Trim() : fallback;

        public static string DefaultLanguage()
        {
            try
            {
                var ui = CultureInfo.CurrentUICulture;
                var names = new List<string> { ui.EnglishName };
                var c = ui;
                while (c != null && !string.IsNullOrEmpty(c.Name)) { names.Add(c.EnglishName); c = c.Parent; }
                foreach (var n in names)
                {
                    string plain = Regex.Replace(n, @"\s*\(.*\)$", "");
                    foreach (var cand in new[] { n, plain })
                        if (File.Exists(System.IO.Path.Combine(LangDir, cand + ".xlsx")))
                        {
                            return cand;
                        }
                }
            }
            catch { }
            return English;
        }

        // internals

        static LocTemplate Lookup(string id, bool english)
        {
            if (id == null)
            {
                return null;
            }
            var cur = _cur;
            var en = EnTable;
            if (!english && cur != null && !ReferenceEquals(cur, en) && cur.Map.TryGetValue(id, out var t))
            {
                return t;
            }
            return en.Map.TryGetValue(id, out t) ? t : null;
        }

        static string Fill(LocTemplate t, string id, Func<string, string> arg, bool english, string rawName = null)
        {
            return t.Format(arg, (name, lastNumber) =>
            {
                if (name == rawName)
                {
                    return null;
                }
                if (name.IndexOf('.') < 0)
                {
                    string v = arg(name);
                    if (HasChoice(id, name, english))
                    {
                        string key = v != null ? (v.Length == 0 ? "none" : v.ToLowerInvariant())
                                               : LocTemplate.PluralKey(lastNumber ?? arg("n"));
                        if (key == null)
                        {
                            return null;
                        }
                        string subId = id + "." + name + "." + key;
                        var sub = Lookup(subId, english);
                        if (sub == null && key != "none")
                        {
                            subId = id + "." + name + ".other";
                            sub = Lookup(subId, english);
                        }
                        return sub == null ? "" : Fill(sub, subId, arg, english, name);
                    }
                    if (v != null)
                    {
                        return null;
                    }
                }
                int dot = name.LastIndexOf('.');
                string word = dot < 0 ? name : name.Substring(dot + 1);
                if (word.Length == 0)
                {
                    return null;
                }
                string lower = char.ToLowerInvariant(word[0]) + word.Substring(1);
                if (Lookup("gender." + lower + ".other", english) == null)
                {
                    return null;
                }
                string sex = (arg(dot < 0 ? "sex" : name.Substring(0, dot) + ".sex") ?? "").ToLowerInvariant();
                var g = Lookup("gender." + lower + "." + (sex == "female" || sex == "male" ? sex : "other"), english)
                        ?? Lookup("gender." + lower + ".other", english);
                string w = g.Format(n => null);
                return char.IsUpper(word[0]) ? Cap(w) : w;
            });
        }

        // True when row
        static bool HasChoice(string id, string name, bool english)
        {
            if (id == null)
            {
                return false;
            }
            var cur = _cur; var en = EnTable;
            string key = id + "|" + name;
            if (en.Choices.Contains(key))
            {
                return true;
            }
            return !english && cur != null && !ReferenceEquals(cur, en) && cur.Choices.Contains(key);
        }

        static string ArgText((string name, object value)[] args, string n, bool english)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].name != n)
                {
                    continue;
                }
                var v = args[i].value;
                if (v is LocString ls)
                {
                    return Render(ls, english);
                }
                string text = Convert.ToString(v) ?? "";
                return english ? text : Show(text);   // names and pieces made elsewhere (an item's name, a place)
            }
            return null;
        }

        static string LsArg(LocString s, string n, bool english)
        {
            if (s.Names == null)
            {
                return null;
            }
            for (int i = 0; i < s.Names.Length; i++)
                if (s.Names[i] == n)
                {
                    return Render(s.Args[i], english);
                }
            return null;
        }

        static string Missing(string id)
        {
            lock (_warned)
            {
                if (_warned.Add(id ?? ""))
                {
                    System.Diagnostics.Debug.WriteLine("Loc: missing text for ID " + id);
                }
            }
            return "[" + id + "]";
        }

        static void WriteLog(List<string> problems)
        {
            if (problems == null || problems.Count == 0)
            {
                return;
            }
            if (Environment.GetEnvironmentVariable("LIGHTREALM_UITEST") is { Length: > 0 })
            {
                return; // tests don't write to Documents
            }
            try
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), ".LightrealmData");
                Directory.CreateDirectory(dir);
                File.AppendAllLines(System.IO.Path.Combine(dir, "lang-scan.log"),
                    new[] { "--- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }.Concat(problems));
            }
            catch { }
        }
    }
}
