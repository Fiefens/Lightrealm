using System.Text;
using Lightrealm;

namespace LocTool;

static class Program
{
    public const string NativeNameId = "language.native";
    public static string Root = "";
    public static string LangDir => Path.Combine(Root, "Content", "lang");
    public static string EnglishPath => Path.Combine(LangDir, "English.xlsx");
    public static string NewEnglishPath => Path.Combine(LangDir, "NewEnglishProcess.xlsx");

    static int Main(string[] args)
    {
        Root = FindRoot();
        if (args.Length == 0)
        {
            Console.WriteLine("commands: extract | add | new | sync | check | pseudo | dump");
            return 1;
        }
        try
        {
            switch (args[0])
            {
                case "extract": return Extractor.Run(args.Skip(1).ToArray());
                case "add": return Add(args);
                case "addtsv": return AddTsv(args);
                case "remove": return Remove(args);
                case "new": return New(args);
                case "sync": return Sync();
                case "check": return Check();
                case "pseudo": return Pseudo(args.Length > 1 ? args[1] : null);
                case "dump": return Dump(args);
                case "prune": return Extractor.Prune();
                default: Console.WriteLine("unknown command " + args[0]); return 1;
            }
        }
        catch (IOException e) when (e.Message.Contains("being used"))
        {
            Console.WriteLine("A language file is open in another program (Excel?). Close it and run again.\n" + e.Message);
            return 2;
        }
    }

    static string FindRoot()
    {
        var d = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Lightrealm.csproj"))) d = d.Parent;
        if (d == null)
        {
            throw new Exception("run from inside the Lightrealm project folder");
        }
        return d.FullName;
    }

    public static List<LocRow> ReadEnglish() => File.Exists(EnglishPath) ? LocXlsx.Read(EnglishPath) : new List<LocRow>();

    public static void WriteEnglish(List<LocRow> rows)
    {
        Directory.CreateDirectory(LangDir);
        if (!rows.Any(r => r.Id == NativeNameId))
        {
            rows.Insert(0, new LocRow { Id = NativeNameId, Text = "English", Context = "This language's name in itself (shown in the language list), e.g. Español." });
        }
        // NewEnglishProcess.xlsx: column A = English Text, column B = the user's rewrite, row for row with English.xlsx.
        // Its rewrites are matched to IDs by sheet row against English as it is on disk now, then written back in the new order.
        Dictionary<string, string> rewrite = null;
        if (File.Exists(NewEnglishPath))
        {
            var byRow = new Dictionary<int, string>();
            foreach (var r in LocXlsx.Read(NewEnglishPath)) byRow[r.Row] = r.Text;
            var before = ReadEnglish();
            int neLast = byRow.Count == 0 ? 1 : byRow.Keys.Max();
            int enLast = before.Count == 0 ? 1 : before.Max(r => r.Row);
            if (neLast > enLast)
            {
                Console.WriteLine($"NewEnglishProcess.xlsx has rows past English.xlsx's last row ({neLast} vs {enLast}): not lined up, left alone.");
            }
            else
            {
                rewrite = new Dictionary<string, string>();
                foreach (var r in before) rewrite[r.Id] = byRow.TryGetValue(r.Row, out var v) ? v : "";
            }
        }
        LocXlsx.Write(EnglishPath, rows);
        if (rewrite != null)
        {
            var ne = rows.Select(r => new LocRow { Id = r.Text, Text = rewrite.TryGetValue(r.Id, out var v) ? v : "" });
            LocXlsx.Write(NewEnglishPath, ne, "NewEnglish", "English", null);
        }
    }

    static int Add(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("add ID \"text\" [\"context\"]");
            return 1;
        }
        var rows = ReadEnglish();
        var row = rows.FirstOrDefault(r => r.Id == args[1]);
        if (row == null)
        {
            rows.Add(row = new LocRow { Id = args[1] });
        }
        row.Text = args[2];
        if (args.Length > 3)
        {
            row.Context = args[3];
        }
        WriteEnglish(rows);
        Console.WriteLine($"{args[1]} = {args[2]}");
        return 0;
    }

    static int Remove(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("remove ID [ID...] (ID* = prefix)");
            return 1;
        }
        var rows = ReadEnglish();
        int before = rows.Count;
        foreach (var id in args.Skip(1))
            rows.RemoveAll(r => id.EndsWith("*") ? r.Id.StartsWith(id.TrimEnd('*')) : r.Id == id);
        WriteEnglish(rows);
        Console.WriteLine($"{before - rows.Count} removed");
        return 0;
    }

    static int AddTsv(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("addtsv FILE");
            return 1;
        }
        var rows = ReadEnglish();
        int added = 0, changed = 0;
        foreach (var line in File.ReadAllLines(args[1]))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            var parts = line.Split('	');
            if (parts.Length < 2)
            {
                Console.WriteLine("skipped (no tab): " + line);
                continue;
            }
            var row = rows.FirstOrDefault(r => r.Id == parts[0]);
            if (row == null)
            {
                rows.Add(row = new LocRow { Id = parts[0] });
                added++;
            }
            else
            {
                changed++;
            }
            row.Text = parts[1];
            if (parts.Length > 2)
            {
                row.Context = parts[2];
            }
        }
        WriteEnglish(rows);
        Console.WriteLine($"{added} added at the end, {changed} changed");
        return 0;
    }

    static int New(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("new LANGUAGE");
            return 1;
        }
        string path = Path.Combine(LangDir, args[1] + ".xlsx");
        if (File.Exists(path))
        {
            Console.WriteLine(path + " already exists (use sync)");
            return 1;
        }
        var en = ReadEnglish();
        var rows = new List<LocRow> { new LocRow { Id = NativeNameId, Text = "", Context = "This language's own name for itself, e.g. Español" } };
        rows.AddRange(en.Where(r => r.Id != NativeNameId && r.Text.Length > 0).Select(r => new LocRow { Id = r.Id }));
        LocXlsx.Write(path, rows, args[1]);
        Console.WriteLine($"wrote {path} ({rows.Count} IDs, no text yet)");
        return 0;
    }

    static IEnumerable<string> OtherLanguageFiles() =>
        Directory.Exists(LangDir)
            ? Directory.GetFiles(LangDir, "*.xlsx").Where(p => !Path.GetFileName(p).StartsWith("~$") && !p.EndsWith("English.xlsx", StringComparison.OrdinalIgnoreCase) && !p.EndsWith("NewEnglishProcess.xlsx", StringComparison.OrdinalIgnoreCase))
            : Enumerable.Empty<string>();

    static int Sync()
    {
        var en = ReadEnglish();
        var enIds = new HashSet<string>(en.Where(r => r.Text.Length > 0).Select(r => r.Id));
        foreach (var path in OtherLanguageFiles())
        {
            string lang = Path.GetFileNameWithoutExtension(path);
            if (lang == "Pseudo")
            {
                continue;
            }
            var rows = LocXlsx.Read(path);
            var have = new HashSet<string>(rows.Select(r => r.Id));
            int added = 0;
            foreach (var r in en)
                if (r.Text.Length > 0 && r.Id != NativeNameId && have.Add(r.Id))
                {
                    rows.Add(new LocRow { Id = r.Id });
                    added++;
                }
            var stale = rows.Where(r => r.Id != NativeNameId && !r.Id.EndsWith(".3p") && !enIds.Contains(r.Id) && r.Id.Length > 0).ToList();
            LocXlsx.Write(path, rows, lang);
            Console.WriteLine($"{lang}: +{added} new IDs; {stale.Count} IDs no longer in English (kept, ignored by the game)");
            foreach (var s in stale.Take(20)) Console.WriteLine("   stale: " + s.Id);
        }
        return 0;
    }

    static int Check()
    {
        int problems = 0;
        var en = ReadEnglish();
        var enMap = new Dictionary<string, LocTemplate>();
        foreach (var r in en)
        {
            if (r.Id.Length == 0)
            {
                continue;
            }
            if (enMap.ContainsKey(r.Id))
            {
                Console.WriteLine($"English row {r.Row}: duplicate ID {r.Id}");
                problems++;
                continue;
            }
            var t = LocTemplate.Parse(r.Text);
            if (t.Error != null)
            {
                Console.WriteLine($"English row {r.Row} ({r.Id}): {t.Error}");
                problems++;
            }
            if (r.Text.Length == 0)
            {
                Console.WriteLine($"English row {r.Row} ({r.Id}): blank (the game shows [{r.Id}])");
                problems++;
            }
            enMap[r.Id] = t;
        }
        // every ID the code uses must be in English
        var used = CodeIds();
        foreach (var (id, where) in used)
            if (!enMap.ContainsKey(id))
            {
                Console.WriteLine($"{where}: ID {id} isn't in English.xlsx");
                problems++;
            }
        var usedSet = new HashSet<string>(used.Select(u => u.id));
        foreach (var label in LabelIds()) usedSet.Add(label);
        int unused = enMap.Keys.Count(k => k != NativeNameId && !usedSet.Contains(k));
        Console.WriteLine($"English: {enMap.Count} IDs, {usedSet.Count} used by the code, {unused} unused");

        foreach (var path in OtherLanguageFiles())
        {
            string lang = Path.GetFileNameWithoutExtension(path);
            var rows = LocXlsx.Read(path);
            int done = 0, bad = 0;
            foreach (var r in rows)
            {
                if (r.Text.Length == 0 || r.Id == NativeNameId)
                {
                    continue;
                }
                var t = LocTemplate.Parse(r.Text);
                if (t.Error != null)
                {
                    Console.WriteLine($"{lang} row {r.Row} ({r.Id}): {t.Error}");
                    bad++;
                    continue;
                }
                if (!enMap.TryGetValue(r.Id, out var e))
                {
                    if (!r.Id.EndsWith(".3p"))
                    {
                        Console.WriteLine($"{lang} row {r.Row}: {r.Id} isn't in English");
                    }
                    continue;
                }
                if (!e.Names().SetEquals(t.Names()))
                {
                    Console.WriteLine($"{lang} row {r.Row} ({r.Id}): placeholders differ from English");
                    bad++;
                    continue;
                }
                done++;
            }
            int total = enMap.Count(k => k.Key != NativeNameId);
            Console.WriteLine($"{lang}: {done}/{total} translated ({(total == 0 ? 0 : 100.0 * done / total):0.#}%), {bad} rows with problems");
            problems += bad;
        }
        return problems == 0 ? 0 : 1;
    }

    public static List<(string id, string where)> CodeIds()
    {
        var list = new List<(string, string)>();
        var rx = new System.Text.RegularExpressions.Regex(@"\bLoc\.(?:T|S|Has|En|EnLabel)\(\s*""([^""]+)""|\b(?:LocId|HintId)\s*=\s*""([^""]+)""");
        foreach (var f in Extractor.GameFiles().Where(f => !Path.GetFileName(f).StartsWith("UnitTests")))
        {
            var lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
                foreach (System.Text.RegularExpressions.Match m in rx.Matches(lines[i]))
                    list.Add((m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, $"{Path.GetRelativePath(Root, f)}:{i + 1}"));
        }
        return list;
    }

    static IEnumerable<string> LabelIds()
    {
        var rx = new System.Text.RegularExpressions.Regex(@"\[(""(?:[^""\\]|\\.)*"")\]\s*=\s*""([^""]+)""");
        foreach (var file in new[] { "LocLabels.g.cs", "LocSource.g.cs" })
        {
            string p = Path.Combine(Root, "Localization", file);
            if (!File.Exists(p))
            {
                continue;
            }
            foreach (System.Text.RegularExpressions.Match m in rx.Matches(File.ReadAllText(p))) yield return m.Groups[2].Value;
        }
    }

    static int Pseudo(string? outPath)
    {
        var en = ReadEnglish();
        var rows = new List<LocRow> { new LocRow { Id = NativeNameId, Text = "Pseudo" } };
        foreach (var r in en)
        {
            if (r.Id == NativeNameId || r.Text.Length == 0)
            {
                continue;
            }
            rows.Add(new LocRow { Id = r.Id, Text = PseudoText(r.Text), Context = "generated by LocTool pseudo" });
        }
        LocXlsx.Write(outPath ?? Path.Combine(LangDir, "Pseudo.xlsx"), rows, "Pseudo");
        Console.WriteLine($"wrote Pseudo.xlsx ({rows.Count} rows). Text that shows without [! ... !] wasn't extracted.");
        return 0;
    }

    // ASCII only
    static string PseudoText(string s)
    {
        var sb = new StringBuilder("[!");
        int depth = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                sb.Append(c).Append(s[++i]);
                continue;
            }
            if (c == '{')
            {
                depth++;
            }
            if (c == '}')
            {
                depth--;
            }
            if (depth == 0 && c >= 'a' && c <= 'z' && "aeiou".IndexOf(c) >= 0)
            {
                sb.Append(char.ToUpperInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        int pad = Math.Max(1, (int)(s.Length * 0.3));
        sb.Append(' ').Append(new string('~', pad)).Append("!]");
        return sb.ToString();
    }

    static int Dump(string[] args)
    {
        string lang = args.Length > 1 ? args[1] : "English";
        foreach (var r in LocXlsx.Read(Path.Combine(LangDir, lang + ".xlsx")))
            Console.WriteLine($"{r.Id}\t{r.Text.Replace("\n", "\\n")}\t{r.Context.Replace("\n", "\\n")}");
        return 0;
    }
}
