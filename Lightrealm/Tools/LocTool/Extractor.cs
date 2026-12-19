#nullable enable
using System.Text;
using System.Text.RegularExpressions;
using Lightrealm;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LocTool;

enum Sink { None, Draw, Store, StoreViaString, Label }

static class Extractor
{
    static readonly string[] SkipFilePatterns =
    {
        @"^UnitTests", @"Test\.cs$", @"Tests\.cs$", @"Stress\.cs$", @"Fuzz\.cs$", @"^MpScenarios\.cs$", @"^MpLocalCheck\.cs$",
        @"^StressCommon\.cs$", @"^UIPreview\.cs$", @"^ConsoleCommands\.cs$", @"^HangWatch\.cs$", @"^WorldWatch\.cs$",
        @"^LairAudit\.cs$", @"^GenProfile\.cs$", @"^CombatSim\.cs$", @"^RigDump\.cs$", @"^NetSelfTest\.cs$",
        @"Run\.cs$", @"Playtest\.cs$", @"^HistoryAudit\.cs$", @"^Loc[A-Z].*\.cs$", @"^Loc\.cs$", @"^LanguageScreen\.cs$", @"^CombatBalance\.cs$", @"^CombatSimEngine\.cs$", @"^CombatSimPaths\.cs$", @"^AlbumVisualizer\.cs$", @"\.g\.cs$", @"^ScreenTour\.cs$", @"^QuestPlayTest\.cs$",
    };

    static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "Tools" };
    static readonly HashSet<string> NoConvertDirs = new(StringComparer.OrdinalIgnoreCase) { "Diagnostics", "Server", "Rig" };

    public static IEnumerable<string> GameFiles()
    {
        foreach (var f in Directory.EnumerateFiles(Program.Root, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(Program.Root, f);
            var parts = rel.Split(Path.DirectorySeparatorChar);
            if (parts.Take(parts.Length - 1).Any(SkipDirs.Contains))
            {
                continue;
            }
            yield return f;
        }
    }

    static bool Convertible(string path)
    {
        string name = Path.GetFileName(path);
        var parts = Path.GetRelativePath(Program.Root, path).Split(Path.DirectorySeparatorChar);
        if (parts.Take(parts.Length - 1).Any(NoConvertDirs.Contains))
        {
            return false;
        }
        return !SkipFilePatterns.Any(p => Regex.IsMatch(name, p));
    }

    // state
    static CSharpCompilation _comp = null!;
    static readonly Dictionary<SyntaxTree, SemanticModel> _models = new();
    static SemanticModel M(SyntaxNode n)
    {
        if (!_models.TryGetValue(n.SyntaxTree, out var m))
        {
            _models[n.SyntaxTree] = m = _comp.GetSemanticModel(n.SyntaxTree);
        }
        return m;
    }

    static readonly Dictionary<ISymbol, Sink> _paramSinks = new(SymbolEqualityComparer.Default);
    static readonly HashSet<ISymbol> _mixed = new(SymbolEqualityComparer.Default);
    static readonly Dictionary<string, List<(int start, int len, string text)>> _edits = new();
    static readonly List<LocRow> _newRows = new();
    static readonly Dictionary<string, string> _idByAreaText = new();   // area + "\u0001" + template -> id
    static readonly HashSet<string> _usedIds = new();
    static readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);
    static readonly List<string> _report = new();
    static int _converted, _labelsFound;

    public static int Run(string[] args)
    {
        bool dry = args.Contains("--dry");
        var extra = new List<string>();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--extra")
            {
                extra.Add(args[i + 1]);
            }
        }

        var files = GameFiles().ToList();
        Console.WriteLine($"parsing {files.Count} files...");
        var parse = new CSharpParseOptions(LanguageVersion.CSharp10, preprocessorSymbols: new[] { "DEBUG", "TRACE", "NET6_0", "NET" });
        var trees = new List<SyntaxTree>();
        var texts = new Dictionary<string, (string text, bool bom)>();
        foreach (var f in files)
        {
            var bytes = File.ReadAllBytes(f);
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = new UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
            texts[f] = (text, bom);
            trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(text), parse, f));
        }
        foreach (var dir in extra)
            foreach (var f in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
                trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(File.ReadAllText(f)), parse, f));

        var refs = new List<MetadataReference>();
        foreach (var p in ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)) refs.Add(MetadataReference.CreateFromFile(p));
        string bin = Path.Combine(Program.Root, "bin", "Debug", "net6.0");
        if (Directory.Exists(bin))
        {
            foreach (var dll in Directory.GetFiles(bin, "*.dll"))
                if (!dll.EndsWith("Lightrealm.dll") && !refs.Any(r => Path.GetFileName(r.Display) == Path.GetFileName(dll)))
                {
                    refs.Add(MetadataReference.CreateFromFile(dll));
                }
        }
        _comp = CSharpCompilation.Create("Lightrealm", trees, refs, new CSharpCompilationOptions(OutputKind.WindowsApplication, allowUnsafe: true));
        var errs = _comp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Console.WriteLine($"compiled for analysis: {errs.Count} errors");
        foreach (var e in errs.Take(5)) Console.WriteLine("  " + e);

        var english = Program.ReadEnglish();
        foreach (var r in english)
        {
            _usedIds.Add(r.Id);
            int dot = r.Id.IndexOf('.');
            if (dot > 0 && r.Text.Length > 0)
            {
                _idByAreaText.TryAdd(r.Id.Substring(0, dot) + "\u0001" + r.Text, r.Id);
            }
        }

        var gameTrees = trees.Where(t => texts.ContainsKey(t.FilePath)).ToList();
        var convTrees = gameTrees.Where(t => Convertible(t.FilePath)).ToList();

        Console.WriteLine("finding display parameters...");
        FindParamSinks(gameTrees);
        Console.WriteLine($"  {_paramSinks.Count(k => k.Value == Sink.Draw)} display, {_paramSinks.Count(k => k.Value == Sink.Store)} log/message, {_paramSinks.Count(k => k.Value == Sink.StoreViaString)} log-through-string parameters; {_mixed.Count} mixed (left alone)");

        Console.WriteLine("finding display variables and methods...");
        FindVariables(gameTrees);
        foreach (var sv in _storeVars) _storeVarNames.Add(sv.Name);
        var displayVars = _displayVars;
        var displayMethods = FindDisplayMethods(gameTrees);
        Console.WriteLine($"  {_displayVars.Count} display variables, {_storeVars.Count} log variables, {displayMethods.Count} methods");
        FindLabelTables(gameTrees);
        Console.WriteLine($"  {_labelReads.Count} table reads shown, {_tableLabels} table texts");

        Console.WriteLine("converting...");
        foreach (var t in convTrees) ConvertTree(t, displayVars, displayMethods);
        CollectLabels(convTrees);
        CatalogLeftovers(convTrees);
        Console.WriteLine($"  {_shownWraps} draw calls through Loc.Show, {_source.Count} built-in text pieces catalogued");
        Console.WriteLine($"  {_converted} expressions converted, {_newRows.Count} new English rows, {_labels.Count} button labels");

        ReportLeftovers(convTrees);   // (after the catalog)
        string repDir = Path.Combine(Program.Root, "Tools", "LocTool", "report");
        Directory.CreateDirectory(repDir);
        File.WriteAllLines(Path.Combine(repDir, "extract-report.txt"), _report);
        Console.WriteLine($"report: {Path.Combine(repDir, "extract-report.txt")} ({_report.Count} lines)");

        File.WriteAllLines(Path.Combine(repDir, "new-rows.tsv"), _newRows.Select(r => r.Id + "	" + r.Text + "	" + r.Context));   // (what a real run would append)
        if (dry)
        {
            Console.WriteLine("--dry: nothing written");
            return 0;
        }

        foreach (var (file, edits) in _edits)
        {
            var (text, bom) = texts[file];
            var sorted = edits.OrderByDescending(e => e.start).ToList();
            var sb = new StringBuilder(text);
            int lastStart = int.MaxValue;
            foreach (var e in sorted)
            {
                if (e.start + e.len > lastStart)
                {
                    continue; // overlapping: keep the outer/later one
                }
                sb.Remove(e.start, e.len).Insert(e.start, e.text);
                lastStart = e.start;
            }
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(bom));
        }
        english.AddRange(_newRows);
        Program.WriteEnglish(english);
        WriteLabels();
        WriteSource();
        Console.WriteLine($"rewrote {_edits.Count} files; English.xlsx has {english.Count} rows");
        return 0;
    }

    // sinks

    static bool IsStringType(ITypeSymbol? t) => t != null && t.SpecialType == SpecialType.System_String;
    static bool IsLocString(ITypeSymbol? t) => t != null && t.Name == "LocString";

    static Sink ParamSink(IMethodSymbol m, IParameterSymbol p)
    {
        if (m.Name == "DrawString" && m.ContainingType?.Name == "SpriteBatch" && p.Name == "text")
        {
            return Sink.Draw;
        }
        if (m.Name == "MeasureString" && m.ContainingType?.Name == "SpriteFont" && IsStringType(p.Type))
        {
            return Sink.Draw;
        }
        if (IsLocString(p.Type))
        {
            return Sink.Store;
        }
        if (m.MethodKind == MethodKind.Constructor && m.ContainingType?.Name == "Button" && p.Name == "text")
        {
            return Sink.Label;
        }
        var def = p.OriginalDefinition;
        if (_paramSinks.TryGetValue(def, out var k))
        {
            return k;
        }
        return Sink.None;
    }

    static IParameterSymbol? ParamFor(ArgumentSyntax arg, out IMethodSymbol? method)
    {
        method = null;
        if (arg.Parent is not BaseArgumentListSyntax list)
        {
            return null;
        }
        var call = list.Parent;
        if (call == null)
        {
            return null;
        }
        var sym = M(call).GetSymbolInfo(call).Symbol as IMethodSymbol;
        if (sym == null)
        {
            return null;
        }
        method = sym;
        if (arg.NameColon != null)
        {
            return sym.Parameters.FirstOrDefault(p => p.Name == arg.NameColon.Name.Identifier.Text);
        }
        int idx = list.Arguments.IndexOf(arg);
        if (idx < 0 || idx >= sym.Parameters.Length)
        {
            return null;
        }
        var prm = sym.Parameters[idx];
        if (prm.IsParams)
        {
            return null;
        }
        return prm;
    }

    static Sink FlowOf(ExpressionSyntax e)
    {
        SyntaxNode n = e;
        while (true)
        {
            var p = n.Parent;
            if (p is ParenthesizedExpressionSyntax)
            {
                n = p;
                continue;
            }
            if (p is InterpolationSyntax && p.Parent is InterpolatedStringExpressionSyntax ise)
            {
                n = ise;
                continue;
            }
            if (p is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression) && IsStringType(M(b).GetTypeInfo(b).Type))
            {
                n = b;
                continue;
            }
            if (p is ConditionalExpressionSyntax c && (c.WhenTrue == n || c.WhenFalse == n))
            {
                n = c;
                continue;
            }
            if (p is BinaryExpressionSyntax co && co.IsKind(SyntaxKind.CoalesceExpression))
            {
                n = co;
                continue;
            }
            if (p is MemberAccessExpressionSyntax ma && ma.Expression == n && p.Parent is InvocationExpressionSyntax inv0
                && ma.Name.Identifier.Text is "ToUpper" or "ToUpperInvariant" or "Trim" or "TrimEnd" or "TrimStart" or "ToLower" or "ToLowerInvariant" or "Replace" or "Substring" or "PadRight" or "PadLeft")
            {
                n = inv0;
                continue;
            }
            if (p is AssignmentExpressionSyntax asg && asg.Right == n && M(asg).GetSymbolInfo(asg.Left).Symbol is ISymbol ls)
            {
                return _displayVars.Contains(ls) ? Sink.Draw : _storeVars.Contains(ls) ? Sink.Store : Sink.None;
            }
            if (p is EqualsValueClauseSyntax ev && ev.Parent is VariableDeclaratorSyntax vdec && M(vdec).GetDeclaredSymbol(vdec) is ISymbol ds)
            {
                return _displayVars.Contains(ds) ? Sink.Draw : _storeVars.Contains(ds) ? Sink.Store : Sink.None;
            }
            if (p is ArgumentSyntax a0 && a0.Parent?.Parent is InvocationExpressionSyntax inv1 && CalleeName(inv1) is "Capitalize" or "Cap")
            {
                n = inv1;
                continue;
            }
            if (p is ArgumentSyntax arg)
            {
                var prm = ParamFor(arg, out var m);
                return prm == null || m == null ? Sink.None : ParamSink(m, prm);
            }
            return Sink.None;
        }
    }

    static string CalleeName(InvocationExpressionSyntax inv) => inv.Expression switch
    {
        IdentifierNameSyntax id => id.Identifier.Text,
        MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
        _ => ""
    };

    static bool IsLogicUse(ExpressionSyntax e)
    {
        SyntaxNode n = e;
        while (n.Parent is ParenthesizedExpressionSyntax) n = n.Parent;
        var p = n.Parent;
        if (p is BinaryExpressionSyntax b && (b.IsKind(SyntaxKind.EqualsExpression) || b.IsKind(SyntaxKind.NotEqualsExpression)))
        {
            var other = b.Left == n ? b.Right : b.Left;
            if (other is LiteralExpressionSyntax lit && (lit.IsKind(SyntaxKind.NullLiteralExpression) || lit.Token.ValueText == ""))
            {
                return false;
            }
            if (other is MemberAccessExpressionSyntax em && em.ToString() is "string.Empty" or "String.Empty")
            {
                return false;
            }
            return true;
        }
        // searching it for a word
        if (p is MemberAccessExpressionSyntax ma && ma.Expression == n && p.Parent is InvocationExpressionSyntax mi
            && ma.Name.Identifier.Text is "StartsWith" or "EndsWith" or "Contains" or "Equals" or "IndexOf" or "LastIndexOf" or "CompareTo"
            && mi.ArgumentList.Arguments.Any(x => x.Expression is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression) && Regex.IsMatch(l.Token.ValueText, "[A-Za-z]")
                                                   || x.Expression is not LiteralExpressionSyntax && IsStringType(M(x.Expression).GetTypeInfo(x.Expression).Type)))
        {
            return true;
        }
        if (p is SwitchStatementSyntax || p is SwitchExpressionSyntax || p is IsPatternExpressionSyntax)
        {
            return true;
        }
        if (p is BracketedArgumentListSyntax || (p is ArgumentSyntax && p.Parent is BracketedArgumentListSyntax))
        {
            return true;
        }
        if (p is ArgumentSyntax a && a.Parent?.Parent is InvocationExpressionSyntax inv
            && CalleeName(inv) is "Equals" or "Compare" or "ContainsKey" or "TryGetValue" or "Contains" or "IndexOf" or "Remove" or "StartsWith" or "EndsWith" or "Matches" or "IsMatch")
        {
            return true;
        }
        return false;
    }

    static void FindParamSinks(List<SyntaxTree> trees)
    {
        var methods = new List<(IMethodSymbol sym, SyntaxNode body)>();
        foreach (var t in trees)
            foreach (var n in t.GetRoot().DescendantNodes())
            {
                SyntaxNode? body = n switch
                {
                    BaseMethodDeclarationSyntax bm => (SyntaxNode?)bm.Body ?? bm.ExpressionBody,
                    LocalFunctionStatementSyntax lf => (SyntaxNode?)lf.Body ?? lf.ExpressionBody,
                    _ => null
                };
                if (body == null)
                {
                    continue;
                }
                if (M(n).GetDeclaredSymbol(n) is IMethodSymbol ms && ms.Parameters.Any(p => IsStringType(p.Type)))
                {
                    methods.Add((ms, body));
                }
            }
        // uses of each string parameter
        var uses = new Dictionary<IParameterSymbol, List<IdentifierNameSyntax>>(SymbolEqualityComparer.Default);
        foreach (var (sym, body) in methods)
        {
            var names = sym.Parameters.Where(p => IsStringType(p.Type)).ToDictionary(p => p.Name, p => p);
            foreach (var id in body.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (!names.TryGetValue(id.Identifier.Text, out var prm))
                {
                    continue;
                }
                if (!SymbolEqualityComparer.Default.Equals(M(id).GetSymbolInfo(id).Symbol, prm))
                {
                    continue;
                }
                if (!uses.TryGetValue(prm, out var l))
                {
                    uses[prm] = l = new List<IdentifierNameSyntax>();
                }
                l.Add(id);
            }
        }
        foreach (var (prm, l) in uses)
        {
            if (l.Any(IsLogicUse))
            {
                _mixed.Add(prm);
            }
        }
        bool changed = true;
        int rounds = 0;
        while (changed && rounds++ < 20)
        {
            changed = false;
            foreach (var (prm, l) in uses)
            {
                if (_mixed.Contains(prm))
                {
                    continue;
                }
                var kinds = l.Select(FlowOf).Where(k => k != Sink.None).Distinct().ToList();
                if (kinds.Count == 0)
                {
                    continue;
                }
                Sink k = kinds.Contains(Sink.Store) || kinds.Contains(Sink.StoreViaString) ? Sink.StoreViaString
                       : kinds.Contains(Sink.Label) ? Sink.None : Sink.Draw;
                if (k == Sink.None)
                {
                    continue;
                }
                if (!_paramSinks.TryGetValue(prm, out var old) || old != k)
                {
                    _paramSinks[prm] = k;
                    changed = true;
                }
            }
        }
        foreach (var (prm, k) in _paramSinks.Where(x => x.Value == Sink.StoreViaString).OrderBy(x => x.Key.ContainingSymbol.ToDisplayString()))
            _report.Add($"LOG-THROUGH-STRING\t{prm.ContainingSymbol.ToDisplayString()} ({prm.Name}): string parameter reaches a log line/message; make it LocString to localize its callers");
        foreach (var prm in _mixed.Where(p => uses[(IParameterSymbol)p].Any(u => FlowOf(u) != Sink.None)).OrderBy(p => p.ContainingSymbol.ToDisplayString()))
            _report.Add($"MIXED-PARAM\t{prm.ContainingSymbol.ToDisplayString()} ({prm.Name}): shown and also compared; callers left in English");
    }

    static readonly HashSet<ISymbol> _displayVars = new(SymbolEqualityComparer.Default);
    static readonly HashSet<ISymbol> _storeVars = new(SymbolEqualityComparer.Default);

    static Sink StoreFlowOf(ExpressionSyntax e)
    {
        SyntaxNode n = e;
        while (true)
        {
            var p = n.Parent;
            if (p is ParenthesizedExpressionSyntax)
            {
                n = p;
                continue;
            }
            if (p is InterpolationSyntax ip && ip.AlignmentClause == null && ip.FormatClause == null && p.Parent is InterpolatedStringExpressionSyntax ise)
            {
                n = ise;
                continue;
            }
            if (p is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression) && IsStringType(M(b).GetTypeInfo(b).Type))
            {
                n = b;
                continue;
            }
            if (p is ConditionalExpressionSyntax c && (c.WhenTrue == n || c.WhenFalse == n))
            {
                n = c;
                continue;
            }
            if (p is ArgumentSyntax arg && arg.Parent is ArgumentListSyntax)
            {
                var prm = ParamFor(arg, out var m);
                return prm != null && m != null && IsLocString(prm.Type) ? Sink.Store : Sink.None;
            }
            return Sink.None;
        }
    }

    // display: locals and UI fields/auto-properties whose every read is shown
    static void FindVariables(List<SyntaxTree> trees)
    {
        var candidates = new Dictionary<string, List<ISymbol>>();
        var decls = new Dictionary<ISymbol, SyntaxNode>(SymbolEqualityComparer.Default);
        foreach (var t in trees)
            foreach (var n in t.GetRoot().DescendantNodes())
            {
                ISymbol? s = null;
                if (n is VariableDeclaratorSyntax vd)
                {
                    s = M(n).GetDeclaredSymbol(vd);
                }
                else if (n is PropertyDeclarationSyntax pd && pd.AccessorList != null && pd.AccessorList.Accessors.All(a => a.Body == null && a.ExpressionBody == null))
                {
                    s = M(n).GetDeclaredSymbol(pd);
                }
                if (s is ILocalSymbol ls && IsStringType(ls.Type) && !ls.IsConst)
                {
                }
                else if (s is IFieldSymbol fs && IsStringType(fs.Type) && !fs.IsConst && (fs.IsStatic || !IsWorldType(fs.ContainingType)))
                {
                }
                else if (s is IPropertySymbol ps && IsStringType(ps.Type) && !ps.IsStatic && !IsWorldType(ps.ContainingType) && !ps.IsVirtual && !ps.IsOverride)
                {
                }
                else
                {
                    continue;
                }
                if (!candidates.TryGetValue(s.Name, out var l))
                {
                    candidates[s.Name] = l = new List<ISymbol>();
                }
                l.Add(s);
                decls[s] = n;
            }
        var refs = new Dictionary<ISymbol, List<IdentifierNameSyntax>>(SymbolEqualityComparer.Default);
        foreach (var t in trees)
            foreach (var id in t.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (!candidates.TryGetValue(id.Identifier.Text, out var cands))
                {
                    continue;
                }
                var sym = M(id).GetSymbolInfo(id).Symbol;
                if (sym == null || !cands.Any(c => SymbolEqualityComparer.Default.Equals(c, sym)))
                {
                    continue;
                }
                if (!refs.TryGetValue(sym, out var l))
                {
                    refs[sym] = l = new List<IdentifierNameSyntax>();
                }
                l.Add(id);
            }
        foreach (var (sym, l) in refs)
        {
            bool anyShown = false, anyStored = false, okDraw = true, okStore = sym is not IPropertySymbol;
            if (decls[sym] is VariableDeclaratorSyntax vd0 && vd0.Parent is VariableDeclarationSyntax vds && vds.Variables.Count != 1)
            {
                okStore = false;
            }
            if (decls[sym] is VariableDeclaratorSyntax vd1 && vd1.Parent?.Parent is not LocalDeclarationStatementSyntax && vd1.Parent?.Parent is not FieldDeclarationSyntax)
            {
                okStore = false;
            }
            foreach (var id in l)
            {
                ExpressionSyntax e = id.Parent is MemberAccessExpressionSyntax ma && ma.Name == id ? ma : id;
                bool isWrite = e.Parent is AssignmentExpressionSyntax asg0 && asg0.Left == e;
                if (!Convertible(id.SyntaxTree.FilePath) && !isWrite)
                {
                    okDraw = okStore = false;
                    break;
                } // read by tests/tools
                if (isWrite)
                {
                    var asg = (AssignmentExpressionSyntax)e.Parent!;
                    if (asg.IsKind(SyntaxKind.SimpleAssignmentExpression) || asg.IsKind(SyntaxKind.AddAssignmentExpression))
                    {
                        // the assignment's own value used (a = b = "x") can't change type
                        if (asg.Parent is not ExpressionStatementSyntax)
                        {
                            okStore = false;
                        }
                        continue;
                    }
                    okDraw = okStore = false; break;
                }
                if (e.Parent is ArgumentSyntax a && (a.RefKindKeyword.IsKind(SyntaxKind.OutKeyword) || a.RefKindKeyword.IsKind(SyntaxKind.RefKeyword)))
                {
                    okDraw = okStore = false;
                    break;
                }
                if (IsEmptyCheck(e))
                {
                    okStore = false;
                    continue;
                }
                var k = FlowOf(e);
                if (k == Sink.Draw)
                {
                    anyShown = true;
                    okStore = false;
                    continue;
                }
                okDraw = false;
                if (StoreFlowOf(e) == Sink.Store)
                {
                    anyStored = true;
                    continue;
                }
                okStore = false;
                if (!okDraw && !okStore)
                {
                    break;
                }
            }
            if (okDraw && anyShown)
            {
                _displayVars.Add(sym);
            }
            else if (okStore && anyStored)
            {
                _storeVars.Add(sym);
            }
        }
    }

    static bool IsWorldType(INamedTypeSymbol? t)
    {
        for (var c = t; c != null; c = c.BaseType)
        {
            if (c.Name == "Entity")
            {
                return true;
            }
            if (c.GetAttributes().Any(a => a.AttributeClass?.Name == "SerializableAttribute"))
            {
                return true;
            }
            if ((c.TypeKind == TypeKind.Class) && c.IsSerializable)
            {
                return true;
            }
        }
        return false;
    }

    static bool IsEmptyCheck(ExpressionSyntax e)
    {
        SyntaxNode n = e;
        while (n.Parent is ParenthesizedExpressionSyntax) n = n.Parent;
        if (n.Parent is BinaryExpressionSyntax b && (b.IsKind(SyntaxKind.EqualsExpression) || b.IsKind(SyntaxKind.NotEqualsExpression)))
        {
            var other = b.Left == n ? b.Right : b.Left;
            return other is LiteralExpressionSyntax lit && (lit.IsKind(SyntaxKind.NullLiteralExpression) || lit.Token.ValueText == "")
                   || other.ToString() is "string.Empty" or "String.Empty";
        }
        if (n.Parent is ArgumentSyntax a && a.Parent?.Parent is InvocationExpressionSyntax inv && CalleeName(inv) is "IsNullOrEmpty" or "IsNullOrWhiteSpace")
        {
            return true;
        }
        if (n.Parent is MemberAccessExpressionSyntax ma && ma.Expression == n && ma.Name.Identifier.Text == "Length")
        {
            return true;
        }
        return false;
    }

    // string-returning methods/properties whose every call is shown (never compared or logged)
    static HashSet<ISymbol> FindDisplayMethods(List<SyntaxTree> trees)
    {
        var result = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var cands = new Dictionary<string, List<ISymbol>>();
        foreach (var t in trees)
            foreach (var n in t.GetRoot().DescendantNodes())
            {
                ISymbol? s = n switch
                {
                    MethodDeclarationSyntax md => M(n).GetDeclaredSymbol(md),
                    PropertyDeclarationSyntax pd when pd.AccessorList == null || pd.AccessorList.Accessors.All(a => a.Body != null || a.ExpressionBody != null) => M(n).GetDeclaredSymbol(pd),
                    _ => null
                };
                if (s is IMethodSymbol m && IsStringType(m.ReturnType) && !m.IsOverride && !m.IsVirtual && !m.IsAbstract && m.MethodKind == MethodKind.Ordinary)
                {
                }
                else if (s is IPropertySymbol p && IsStringType(p.Type) && p.SetMethod == null && !p.IsOverride && !p.IsVirtual && !p.IsAbstract)
                {
                }
                else
                {
                    continue;
                }
                if (!cands.TryGetValue(s.Name, out var l))
                {
                    cands[s.Name] = l = new List<ISymbol>();
                }
                l.Add(s);
            }
        var calls = new Dictionary<ISymbol, List<ExpressionSyntax>>(SymbolEqualityComparer.Default);
        var bad = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var t in trees)
            foreach (var id in t.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (!cands.TryGetValue(id.Identifier.Text, out var cs))
                {
                    continue;
                }
                var sym = M(id).GetSymbolInfo(id).Symbol;
                if (sym == null)
                {
                    var ci = M(id).GetSymbolInfo(id).CandidateSymbols;
                    if (ci.Length > 0)
                    {
                        sym = ci[0];
                    }
                }
                if (sym == null)
                {
                    continue;
                }
                sym = sym.OriginalDefinition;
                if (!cs.Any(c => SymbolEqualityComparer.Default.Equals(c, sym)))
                {
                    continue;
                }
                ExpressionSyntax e = id.Parent is MemberAccessExpressionSyntax ma && ma.Name == id ? ma : id;
                if (sym is IMethodSymbol)
                {
                    if (e.Parent is InvocationExpressionSyntax inv && inv.Expression == e)
                    {
                        e = inv;
                    }
                    else
                    {
                        bad.Add(sym);
                        continue;
                    } // method group (delegate)
                }
                if (!Convertible(id.SyntaxTree.FilePath))
                {
                    bad.Add(sym);
                    continue;
                }
                if (!calls.TryGetValue(sym, out var l))
                {
                    calls[sym] = l = new List<ExpressionSyntax>();
                }
                l.Add(e);
            }
        foreach (var (sym, l) in calls)
        {
            if (bad.Contains(sym))
            {
                continue;
            }
            if (l.All(e => FlowOf(e) == Sink.Draw))
            {
                result.Add(sym);
            }
        }
        return result;
    }

    // conversion

    sealed class Ctx
    {
        public string File = "", Area = "", Where = "";
        public bool Store;
    }

    static void ConvertTree(SyntaxTree tree, HashSet<ISymbol> displayVars, HashSet<ISymbol> displayMethods)
    {
        var root = tree.GetRoot();
        string area = AreaOf(tree.FilePath);
        var done = new List<TextSpan>();

        bool Covered(TextSpan s) => done.Any(d => d.Contains(s) || s.Contains(d) || d.OverlapsWith(s));

        void Do(ExpressionSyntax e, bool store, string where)
        {
            if (Covered(e.Span))
            {
                return;
            }
            var ctx = new Ctx { File = tree.FilePath, Area = area, Where = where, Store = store };
            string? code = Conv(e, ctx);
            if (code == null)
            {
                string t = Text(e);
                if (t != e.ToString())
                {
                    code = t;
                }
                else if (!store)
                {
                    code = ReplaceShownMembers(e);
                }
                if (code == null)
                {
                    return;
                }
            }
            else
            {
                _converted++;
            }
            AddEdit(tree.FilePath, e.Span, code);
            done.Add(e.Span);
        }

        foreach (var arg in root.DescendantNodes().OfType<ArgumentSyntax>())
        {
            if (arg.Parent is not ArgumentListSyntax)
            {
                continue;
            }
            var prm = ParamFor(arg, out var m);
            if (prm == null || m == null)
            {
                continue;
            }
            var k = ParamSink(m, prm);
            if (k == Sink.Draw)
            {
                Do(arg.Expression, false, WhereOf(arg));
            }
            else if (k == Sink.Store)
            {
                Do(arg.Expression, true, WhereOf(arg));
            }
        }
        // display variables
        foreach (var n in root.DescendantNodes())
        {
            if (n is VariableDeclaratorSyntax vd && M(vd).GetDeclaredSymbol(vd) is ISymbol s && (displayVars.Contains(s) || _storeVars.Contains(s)))
            {
                bool st = _storeVars.Contains(s);
                if (vd.Initializer != null)
                {
                    Do(vd.Initializer.Value, st, WhereOf(vd));
                }
                if (st && vd.Parent is VariableDeclarationSyntax decl)
                {
                    AddEdit(tree.FilePath, decl.Type.Span, "LocString");
                }
            }
            else if (n is AssignmentExpressionSyntax asg && (asg.IsKind(SyntaxKind.SimpleAssignmentExpression) || asg.IsKind(SyntaxKind.AddAssignmentExpression)))
            {
                var ls = M(asg).GetSymbolInfo(asg.Left).Symbol;
                if (ls != null && displayVars.Contains(ls))
                {
                    Do(asg.Right, false, WhereOf(asg));
                }
                else if (ls != null && _storeVars.Contains(ls))
                {
                    Do(asg.Right, true, WhereOf(asg));
                }
            }
        }
        // display methods: every returned value
        foreach (var n in root.DescendantNodes())
        {
            ISymbol? s = n switch
            {
                MethodDeclarationSyntax md => M(n).GetDeclaredSymbol(md),
                PropertyDeclarationSyntax pd => M(n).GetDeclaredSymbol(pd),
                _ => null
            };
            if (s == null || !displayMethods.Contains(s))
            {
                continue;
            }
            var exprBody = n is MethodDeclarationSyntax md2 ? md2.ExpressionBody : ((PropertyDeclarationSyntax)n).ExpressionBody;
            if (exprBody != null)
            {
                Do(exprBody.Expression, false, WhereOf(n));
            }
            foreach (var ret in n.DescendantNodes(x => x is not LocalFunctionStatementSyntax && x is not LambdaExpressionSyntax && x is not AnonymousMethodExpressionSyntax).OfType<ReturnStatementSyntax>())
                if (ret.Expression != null)
                {
                    Do(ret.Expression, false, WhereOf(ret));
                }
        }
        WrapDrawCalls(tree, root, Covered, done);
        WrapSplits(tree, root, Covered, done);
        // text-table reads not already inside a converted expression
        foreach (var kv in _labelReads.Where(kv => kv.Key.file == tree.FilePath).ToList())
        {
            var span = new TextSpan(kv.Key.start, kv.Key.len);
            if (Covered(span))
            {
                continue;
            }
            AddEdit(tree.FilePath, span, (kv.Value ? "Loc.LabelS(" : "Loc.Label(") + root.FindNode(span, getInnermostNodeForTie: false).ToString() + ")");
            done.Add(span);
        }
    }

    static void AddEdit(string file, TextSpan span, string text)
    {
        if (!_edits.TryGetValue(file, out var l))
        {
            _edits[file] = l = new List<(int, int, string)>();
        }
        l.Add((span.Start, span.Length, text));
    }

    static string AreaOf(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        return Regex.Replace(name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
    }

    static string WhereOf(SyntaxNode n)
    {
        var member = n.AncestorsAndSelf().FirstOrDefault(a => a is BaseMethodDeclarationSyntax || a is PropertyDeclarationSyntax || a is LocalFunctionStatementSyntax);
        string mname = member switch
        {
            MethodDeclarationSyntax md => md.Identifier.Text,
            ConstructorDeclarationSyntax cd => cd.Identifier.Text + " (constructor)",
            PropertyDeclarationSyntax pd => pd.Identifier.Text,
            LocalFunctionStatementSyntax lf => lf.Identifier.Text,
            _ => "?"
        };
        int line = n.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        return $"{Path.GetFileName(n.SyntaxTree.FilePath)} > {mname} (line {line})";
    }

    static string? ReplaceShownMembers(ExpressionSyntax e)
    {
        var map = new Dictionary<string, string>
        {
            ["TextStorage.Data"] = "Display",
            ["Message.MessageContent"] = "ContentShown", ["Message.PositiveResponse"] = "PositiveShown",
            ["Message.DirectRefusalResponse"] = "RefusalShown", ["Message.IgnorantResponse"] = "IgnorantShown",
            ["Message.DerailingResponse"] = "DerailingShown", ["Message.FlatteringResponse"] = "FlatteringShown",
        };
        var hits = new List<(TextSpan span, string name)>();
        foreach (var ma in e.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            var s = M(ma).GetSymbolInfo(ma).Symbol;
            if (s is IPropertySymbol p && map.TryGetValue(p.ContainingType.Name + "." + p.Name, out var nn))
            {
                hits.Add((ma.Name.Span, nn));
            }
        }
        if (hits.Count == 0)
        {
            return null;
        }
        var text = e.ToString();
        int baseStart = e.SpanStart;
        foreach (var (span, name) in hits.OrderByDescending(h => h.span.Start))
            text = text.Remove(span.Start - baseStart, span.Length).Insert(span.Start - baseStart, name);
        return text;
    }

    static ExpressionSyntax Unwrap(ExpressionSyntax e)
    {
        while (e is ParenthesizedExpressionSyntax p) e = p.Expression;
        return e;
    }

    static bool IsTextLiteral(ExpressionSyntax e) =>
        Unwrap(e) is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression);

    static readonly Regex Letters = new(@"[A-Za-z].*[A-Za-z]", RegexOptions.Singleline);

    static bool WorthTranslating(string templateWithoutPlaceholders)
    {
        if (!Letters.IsMatch(templateWithoutPlaceholders))
        {
            return false;
        }
        var t = templateWithoutPlaceholders.Trim();
        if (t.StartsWith("http://") || t.StartsWith("https://") || t.StartsWith("www."))
        {
            return false;
        }
        if (Regex.IsMatch(t, @"^[\w\-]+\.(png|txt|json|xlsx|mp3|wav|ogg|cs|xnb|log)$", RegexOptions.IgnoreCase))
        {
            return false;
        }
        return true;
    }

    static string? Conv(ExpressionSyntax e0, Ctx ctx)
    {
        var e = Unwrap(e0);
        switch (e)
        {
            case LiteralExpressionSyntax lit when lit.IsKind(SyntaxKind.StringLiteralExpression):
                {
                    string v = lit.Token.ValueText;
                    if (!WorthTranslating(v))
                    {
                        return null;
                    }
                    return Call(ctx, LocTemplate.Escape(v), new List<(string, string, string)>());
                }
            case InterpolatedStringExpressionSyntax ise:
                {
                    var pieces = new List<object>();
                    foreach (var c in ise.Contents)
                    {
                        if (c is InterpolatedStringTextSyntax txt)
                        {
                            pieces.Add(Unescape(txt, ise));
                        }
                        else if (c is InterpolationSyntax hole)
                        {
                            pieces.Add(hole);
                        }
                    }
                    return FromPieces(pieces, ctx);
                }
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression) && IsStringType(M(b).GetTypeInfo(b).Type):
                {
                    var ops = new List<ExpressionSyntax>();
                    Flatten(b, ops);
                    // leading non-string operands (a + b + "x") add numerically first: keep them as one value
                    int firstStr = ops.FindIndex(o => IsStringType(M(o).GetTypeInfo(o).Type) || IsTextLiteral(o) || Unwrap(o) is InterpolatedStringExpressionSyntax);
                    if (firstStr < 0)
                    {
                        return null;
                    }
                    if (!ops.Any(o => IsTextLiteral(o) || Unwrap(o) is InterpolatedStringExpressionSyntax || IsCharLiteral(o)))
                    {
                        return null;
                    }
                    var pieces = new List<object>();
                    if (firstStr > 1)
                    {
                        pieces.Add(new RawHole("(" + string.Join(" + ", ops.Take(firstStr).Select(o => Text(o))) + ")", ops[firstStr - 1]));
                        ops = ops.Skip(firstStr).ToList();
                    }
                    foreach (var o in ops)
                    {
                        var u = Unwrap(o);
                        if (u is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression))
                        {
                            pieces.Add(l.Token.ValueText);
                        }
                        else if (IsCharLiteral(u))
                        {
                            pieces.Add(((LiteralExpressionSyntax)u).Token.ValueText);
                        }
                        else if (u.ToString() is "Environment.NewLine" or "System.Environment.NewLine")
                        {
                            pieces.Add("\n");
                        }
                        else if (u is InterpolatedStringExpressionSyntax inner)
                        {
                            foreach (var c in inner.Contents)
                            {
                                if (c is InterpolatedStringTextSyntax txt)
                                {
                                    pieces.Add(Unescape(txt, inner));
                                }
                                else if (c is InterpolationSyntax hole)
                                {
                                    pieces.Add(hole);
                                }
                            }
                        }
                        else
                        {
                            pieces.Add(o);
                        }
                    }
                    return FromPieces(pieces, ctx);
                }
            case ConditionalExpressionSyntax c:
                {
                    string? a = Conv(c.WhenTrue, ctx), bb = Conv(c.WhenFalse, ctx);
                    if (a == null && bb == null)
                    {
                        return null;
                    }
                    if (!ctx.Store && (a == null && !IsStringType(M(c.WhenTrue).GetTypeInfo(c.WhenTrue).Type) || bb == null && !IsStringType(M(c.WhenFalse).GetTypeInfo(c.WhenFalse).Type)))
                    {
                        return null;
                    }
                    return $"({Text(c.Condition)} ? {a ?? Text(c.WhenTrue)} : {bb ?? Text(c.WhenFalse)})";
                }
            case ElementAccessExpressionSyntax pick when pick.Expression is ImplicitArrayCreationExpressionSyntax or ArrayCreationExpressionSyntax:
                {
                    var init = pick.Expression is ImplicitArrayCreationExpressionSyntax ia ? ia.Initializer : ((ArrayCreationExpressionSyntax)pick.Expression).Initializer;
                    if (init == null || init.Expressions.Count == 0)
                    {
                        return null;
                    }
                    var els = init.Expressions.Select(x => Conv(x, ctx)).ToList();
                    if (els.All(x => x == null))
                    {
                        return null;
                    }
                    var parts = init.Expressions.Select((x, i) => els[i] ?? Text(x));
                    return $"new {(ctx.Store ? "LocString" : "string")}[] {{ {string.Join(", ", parts)} }}[{string.Join(", ", pick.ArgumentList.Arguments.Select(a => Text(a.Expression)))}]";
                }
            case InvocationExpressionSyntax inv when !ctx.Store && CalleeName(inv) == "Capitalize" && inv.ArgumentList.Arguments.Count == 1:
                {
                    var inner = Conv(inv.ArgumentList.Arguments[0].Expression, ctx);
                    return inner == null ? null : $"{inv.Expression}({inner})";
                }
            case InvocationExpressionSyntax fmt when (fmt.Expression.ToString() is "string.Format" or "String.Format") && fmt.ArgumentList.Arguments.Count >= 2 && IsTextLiteral(fmt.ArgumentList.Arguments[0].Expression):
                return FromFormat(fmt, ctx);
        }
        return null;
    }

    static bool IsCharLiteral(ExpressionSyntax e) => Unwrap(e) is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.CharacterLiteralExpression);

    static void Flatten(ExpressionSyntax e, List<ExpressionSyntax> ops)
    {
        var u = e is ParenthesizedExpressionSyntax ? e : e;
        if (u is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression) && IsStringType(M(b).GetTypeInfo(b).Type))
        {
            Flatten(b.Left, ops);
            ops.Add(b.Right);
        }
        else
        {
            ops.Add(e);
        }
    }

    sealed record RawHole(string Code, ExpressionSyntax NameFrom);

    static string Unescape(InterpolatedStringTextSyntax txt, InterpolatedStringExpressionSyntax ise)
    {
        // TextToken.ValueText has the string's escapes resolved ({{ -> {, \n -> newline)
        return txt.TextToken.ValueText;
    }

    static string? FromFormat(InvocationExpressionSyntax fmt, Ctx ctx)
    {
        string f = ((LiteralExpressionSyntax)Unwrap(fmt.ArgumentList.Arguments[0].Expression)).Token.ValueText;
        var args = fmt.ArgumentList.Arguments.Skip(1).Select(a => a.Expression).ToList();
        var pieces = new List<object>();
        var rx = new Regex(@"\{\{|\}\}|\{(\d+)(,[^:}]*)?(:[^}]*)?\}");
        int pos = 0;
        foreach (Match m in rx.Matches(f))
        {
            if (m.Index > pos)
            {
                pieces.Add(f.Substring(pos, m.Index - pos));
            }
            if (m.Value == "{{")
            {
                pieces.Add("{");
            }
            else if (m.Value == "}}")
            {
                pieces.Add("}");
            }
            else
            {
                int i = int.Parse(m.Groups[1].Value);
                if (i >= args.Count)
                {
                    return null;
                }
                string extra = m.Groups[2].Value + m.Groups[3].Value;
                pieces.Add(extra.Length == 0 ? args[i] : new RawHole($"string.Format(\"{{0{extra}}}\", {Text(args[i])})", args[i]));
            }
            pos = m.Index + m.Length;
        }
        if (pos < f.Length)
        {
            pieces.Add(f.Substring(pos));
        }
        return FromPieces(pieces, ctx);
    }

    static string? FromPieces(List<object> pieces, Ctx ctx)
    {
        var tpl = new StringBuilder();
        var plain = new StringBuilder();
        var args = new List<(string name, string code, string desc)>();
        var byCode = new Dictionary<string, string>();
        foreach (var p in pieces)
        {
            if (p is string s)
            {
                tpl.Append(LocTemplate.Escape(s));
                plain.Append(s);
                continue;
            }
            string code, desc; ExpressionSyntax nameFrom;
            switch (p)
            {
                case InterpolationSyntax hole:
                    {
                        nameFrom = hole.Expression;
                        string inner = ValueCode(hole.Expression, ctx);
                        string extra = (hole.AlignmentClause?.ToString() ?? "") + (hole.FormatClause != null ? ":" + hole.FormatClause.FormatStringToken.ValueText : "");
                        code = extra.Length == 0 ? inner : $"string.Format(\"{{0{extra.Replace("\"", "\\\"")}}}\", {Text(hole.Expression)})";
                        desc = hole.Expression.ToString();
                        break;
                    }
                case RawHole rh: code = rh.Code; desc = rh.Code; nameFrom = rh.NameFrom; break;
                case ExpressionSyntax ex: code = ValueCode(ex, ctx); desc = ex.ToString(); nameFrom = ex; break;
                default: continue;
            }
            if (!byCode.TryGetValue(code, out var name))
            {
                name = NameFor(nameFrom);
                string bn = name; int k = 2;
                while (args.Any(a => a.name == name)) name = bn + k++;
                byCode[code] = name;
                args.Add((name, code, Squash(desc)));
            }
            tpl.Append('{').Append(name).Append('}');
        }
        if (!WorthTranslating(plain.ToString()))
        {
            if (!ctx.Store || !args.Any(a => a.code.StartsWith("Loc.") || IsStoreVarCode(a.code)))
            {
                return null;
            }
            var parts = new List<string>();
            foreach (var p in pieces)
            {
                if (p is string lit)
                {
                    parts.Add(SymbolDisplay.FormatLiteral(lit, true));
                }
                else
                {
                    var src = p is InterpolationSyntax h ? (ExpressionSyntax)h.Expression : p is RawHole rh ? null : p as ExpressionSyntax;
                    var key = p is RawHole rh2 ? rh2.Code : ValueCodeNoCount(src!, ctx);
                    if (src != null && !IsStringType(M(src).GetTypeInfo(src).Type) && !IsStoreVarCode(key) && !key.StartsWith("Loc."))
                    {
                        key = "Convert.ToString(" + key + ")";
                    }
                    parts.Add(key);
                }
            }
            return "Loc.Cat(" + string.Join(", ", parts) + ")";
        }
        return Call(ctx, tpl.ToString(), args);
    }

    static bool IsStoreVarCode(string code) => _storeVarNames.Contains(code.Trim());
    static readonly HashSet<string> _storeVarNames = new();

    static string ValueCodeNoCount(ExpressionSyntax e, Ctx ctx)
    {
        int before = _converted;
        var c = ValueCode(e, ctx);
        _converted = before;
        return c;
    }

    static string Squash(string s) => Regex.Replace(s, @"\s+", " ");

    static string ValueCode(ExpressionSyntax e, Ctx ctx)
    {
        var u = Unwrap(e);
        if (u is ConditionalExpressionSyntax || u is InterpolatedStringExpressionSyntax || IsTextLiteral(u)
            || u is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression))
        {
            var c = Conv(u, ctx);
            if (c != null)
            {
                _converted++;
                return c;
            }
        }
        return Text(e);
    }

    static readonly HashSet<string> Generic = new() { "Name", "Names", "ReferredToNames", "ToString", "Value", "Text", "Humanize", "ToLower", "ToUpper", "ToLowerInvariant", "ToUpperInvariant", "Trim", "First", "FirstOrDefault", "Data", "Capitalize", "Pluralize", "Singularize", "Titleize", "ToTitleCase", "Key" };

    static string NameFor(ExpressionSyntax e)
    {
        var segs = new List<string>();
        void Walk(ExpressionSyntax x)
        {
            x = Unwrap(x);
            switch (x)
            {
                case IdentifierNameSyntax id: segs.Add(id.Identifier.Text); break;
                case GenericNameSyntax g: segs.Add(g.Identifier.Text); break;
                case MemberAccessExpressionSyntax ma: Walk(ma.Expression); segs.Add(ma.Name.Identifier.Text); break;
                case ElementAccessExpressionSyntax ea: Walk(ea.Expression); break;
                case ConditionalAccessExpressionSyntax ca: Walk(ca.Expression); WalkBinding(ca.WhenNotNull); break;
                case InvocationExpressionSyntax inv:
                    if (CalleeName(inv) is "Capitalize" or "Cap" && inv.ArgumentList.Arguments.Count == 1)
                    {
                        Walk(inv.ArgumentList.Arguments[0].Expression);
                        break;
                    }
                    Walk(inv.Expression); break;
                case CastExpressionSyntax c: Walk(c.Expression); break;
                case PostfixUnaryExpressionSyntax pu: Walk(pu.Operand); break;
                case ThisExpressionSyntax: segs.Add("this"); break;
                default: break;
            }
        }
        void WalkBinding(ExpressionSyntax x)
        {
            foreach (var n in x.DescendantNodesAndSelf().OfType<SimpleNameSyntax>()) segs.Add(n.Identifier.Text);
        }
        Walk(e);
        if (segs.Count == 0)
        {
            return Unwrap(e) is ConditionalExpressionSyntax ? "choice" : "value";
        }
        int i = segs.Count - 1;
        string suffix = "";
        if (segs[i] is "Count" or "Length" or "LongCount")
        {
            suffix = "_count";
            i--;
        }
        while (i > 0 && Generic.Contains(segs[i])) i--;
        if (i < 0)
        {
            return "count";
        }
        string s = segs[i];
        if (Generic.Contains(s) && s.EndsWith("Names"))
        {
            s = "name";
        }
        string snake = Regex.Replace(s, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant().Trim('_');
        snake = Regex.Replace(snake, "[^a-z0-9_]", "");
        if (snake.Length <= 1 || snake == "this")
        {
            snake = segs.Contains("Name") || segs.Contains("ReferredToNames") ? "name" : "value";
        }
        if (char.IsDigit(snake[0]))
        {
            snake = "v" + snake;
        }
        return snake + suffix;
    }

    static string Call(Ctx ctx, string template, List<(string name, string code, string desc)> args)
    {
        string id = IdFor(ctx, template, args);
        var sb = new StringBuilder("Loc.").Append(ctx.Store ? 'S' : 'T').Append("(\"").Append(id).Append('"');
        foreach (var a in args) sb.Append(", (\"").Append(a.name).Append("\", ").Append(a.code).Append(')');
        sb.Append(')');
        return sb.ToString();
    }

    static string IdFor(Ctx ctx, string template, List<(string name, string code, string desc)> args)
    {
        string key = ctx.Area + "\u0001" + template;
        if (_idByAreaText.TryGetValue(key, out var existing))
        {
            return existing;
        }
        string slugSrc = Regex.Replace(template, @"\{[^}]*\}", " ");
        var words = Regex.Matches(slugSrc.ToLowerInvariant(), "[a-z0-9]+").Select(m => m.Value).Take(6).ToList();
        string slug = words.Count == 0 ? "text" : string.Join("_", words);
        string baseId = ctx.Area + "." + slug, id = baseId;
        int n = 2;
        while (_usedIds.Contains(id)) id = baseId + "_" + n++;
        _usedIds.Add(id);
        _idByAreaText[key] = id;
        var context = new StringBuilder(ctx.Where);
        foreach (var a in args) context.Append("\n{").Append(a.name).Append("} = ").Append(a.desc.Length > 120 ? a.desc.Substring(0, 117) + "..." : a.desc);
        _newRows.Add(new LocRow { Id = id, Text = template, Context = context.ToString() });
        return id;
    }

    // text tables (dictionaries/lists of text)

    static readonly Dictionary<(string file, int start, int len), bool> _labelReads = new();
    static int _tableLabels;

    abstract record Step;
    sealed record IndexStep : Step;
    sealed record TupleStep(int I) : Step;

    static void FindLabelTables(List<SyntaxTree> trees)
    {
        var cands = new Dictionary<string, List<ISymbol>>();
        var inits = new Dictionary<ISymbol, List<ExpressionSyntax>>(SymbolEqualityComparer.Default);
        foreach (var t in trees)
            foreach (var vd in t.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                var s = M(vd).GetDeclaredSymbol(vd);
                ITypeSymbol? type = s is IFieldSymbol f ? f.Type : s is ILocalSymbol l ? l.Type : null;
                if (s == null || type == null || !HoldsText(type, 0))
                {
                    continue;
                }
                if (!cands.TryGetValue(s.Name, out var cl))
                {
                    cands[s.Name] = cl = new List<ISymbol>();
                }
                cl.Add(s);
                inits[s] = new List<ExpressionSyntax>();
                if (vd.Initializer != null)
                {
                    inits[s].Add(vd.Initializer.Value);
                }
            }
        var reads = new Dictionary<ISymbol, List<(ExpressionSyntax end, List<Step> path)>>(SymbolEqualityComparer.Default);
        foreach (var t in trees)
            foreach (var id in t.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (!cands.TryGetValue(id.Identifier.Text, out var cs))
                {
                    continue;
                }
                var sym = M(id).GetSymbolInfo(id).Symbol;
                if (sym == null || !cs.Any(c => SymbolEqualityComparer.Default.Equals(c, sym)))
                {
                    continue;
                }
                ExpressionSyntax e = id.Parent is MemberAccessExpressionSyntax ma0 && ma0.Name == id ? ma0 : id;
                // writes: x = new ..., x.Add(...), x[k] = v
                if (e.Parent is AssignmentExpressionSyntax asg && asg.Left == e)
                {
                    inits[sym].Add(asg.Right);
                    continue;
                }
                if (e.Parent is MemberAccessExpressionSyntax am && am.Expression == e && am.Name.Identifier.Text is "Add" or "Insert" && am.Parent is InvocationExpressionSyntax addInv)
                {
                    inits[sym].Add(addInv);
                    continue;
                }
                if (e.Parent is ElementAccessExpressionSyntax wea && wea.Expression == e && wea.Parent is AssignmentExpressionSyntax wasg && wasg.Left == wea)
                {
                    inits[sym].Add(wasg);
                    continue;
                }
                if (!Convertible(id.SyntaxTree.FilePath))
                {
                    continue;
                }
                foreach (var r in ClimbPath(e, new List<Step>(), 0))
                {
                    if (!reads.TryGetValue(sym, out var rl))
                    {
                        reads[sym] = rl = new List<(ExpressionSyntax, List<Step>)>();
                    }
                    rl.Add(r);
                }
            }
        foreach (var (sym, rl) in reads)
        {
            var shown = new List<(ExpressionSyntax end, List<Step> path, bool store)>();
            foreach (var (end, path) in rl)
            {
                // already wrapped by hand (Loc.Label(table[k])): register the texts, no new edit
                if (end.Parent is ArgumentSyntax wa && wa.Parent?.Parent is InvocationExpressionSyntax wi && wi.Expression.ToString() is "Loc.Label" or "Loc.LabelS")
                {
                    shown.Add((end, path, false));
                    continue;
                }
                if (IsLogicUse(end))
                {
                    continue;
                }
                var k = FlowOf(end);
                if (k == Sink.Draw)
                {
                    shown.Add((end, path, false));
                }
                else if (k == Sink.Store)
                {
                    if (StoreFlowOf(end) == Sink.Store)
                    {
                        shown.Add((end, path, true));
                    }
                }
                // anything else
            }
            if (shown.Count == 0)
            {
                continue;
            }
            var texts = new List<(LiteralExpressionSyntax lit, SyntaxNode at)>();
            foreach (var path in shown.Select(x => x.path).Distinct(new PathEq()))
                foreach (var root in inits[sym])
                {
                    if (root is InvocationExpressionSyntax addInv)
                    {
                        CollectAdd(addInv, path, texts);
                        continue;
                    }
                    if (root is AssignmentExpressionSyntax ia && ia.Left is ElementAccessExpressionSyntax)
                    {
                        if (path.Count > 0 && path[0] is IndexStep)
                        {
                            Collect(ia.Right, path, 1, texts);
                        }
                        continue;
                    }
                    Collect(root, path, 0, texts);
                }
            texts = texts.GroupBy(x => x.lit.SpanStart).Select(g => g.First()).ToList();
            var worth = texts.Where(x => WorthTranslating(x.lit.Token.ValueText) && LooksLikeText(x.lit.Token.ValueText)).ToList();
            if (worth.Count == 0)
            {
                continue;
            }
            // a table of words may be ids
            double sentences = worth.Count(x => x.lit.Token.ValueText.Trim().Contains(' ')) / (double)worth.Count;
            bool sentenceTable = sentences >= 0.7;
            int wrapped = 0;
            foreach (var (end, path, store) in shown)
            {
                if (!(end.Parent is ArgumentSyntax wa2 && wa2.Parent?.Parent is InvocationExpressionSyntax wi2 && wi2.Expression.ToString() is "Loc.Label" or "Loc.LabelS"))
                {
                    _labelReads[(end.SyntaxTree.FilePath, end.SpanStart, end.Span.Length)] = store;
                }
                wrapped++;
            }
            if (wrapped == 0)
            {
                continue;
            }
            foreach (var (lit, at) in worth)
            {
                string v = lit.Token.ValueText;
                if (_labels.ContainsKey(v))
                {
                    continue;
                }
                string area = AreaOf(lit.SyntaxTree.FilePath);
                string ctx = $"Table {sym.Name}: {WhereOf(lit)}";
                if (Regex.IsMatch(v, @"\[[A-Z_]+\]"))
                {
                    ctx += "\nKeep the [BRACKETED] words exactly as they are: the game fills them in.";
                }
                _labels[v] = IdFor(new Ctx { Area = area, Where = ctx }, LocTemplate.Escape(v), new List<(string, string, string)>());
                _tableLabels++;
            }
        }
    }

    // words a player reads, not ids or command patterns
    static bool LooksLikeText(string v)
    {
        if (v.Contains('~') || v.Contains("/p") || v.Contains("/m"))
        {
            return false;
        }
        if (!v.Contains(' ') && (v.Contains('_') || v.Contains(':') || v.ToLowerInvariant() == v))
        {
            return false;
        }
        return true;
    }

    sealed class PathEq : IEqualityComparer<List<Step>>
    {
        public bool Equals(List<Step>? a, List<Step>? b) => a != null && b != null && a.SequenceEqual(b);
        public int GetHashCode(List<Step> p) => p.Count;
    }

    // collections
    static bool HoldsText(ITypeSymbol t, int depth)
    {
        if (depth > 4)
        {
            return false;
        }
        if (t is IArrayTypeSymbol at)
        {
            return IsStringType(at.ElementType) || HoldsText(at.ElementType, depth + 1);
        }
        if (t is INamedTypeSymbol nt)
        {
            if (nt.IsTupleType)
            {
                return nt.TupleElements.Any(e => IsStringType(e.Type) || HoldsText(e.Type, depth + 1));
            }
            if (!nt.IsGenericType)
            {
                return false;
            }
            string n = nt.ConstructedFrom.Name;
            if (n is "Dictionary" or "SortedDictionary" or "IReadOnlyDictionary" or "IDictionary")
            {
                return IsStringType(nt.TypeArguments[1]) || HoldsText(nt.TypeArguments[1], depth + 1);
            }
            if (n is "List" or "IList" or "IReadOnlyList" or "IEnumerable" or "HashSet" or "Queue")
            {
                return IsStringType(nt.TypeArguments[0]) || HoldsText(nt.TypeArguments[0], depth + 1);
            }
        }
        return false;
    }

    static IEnumerable<(ExpressionSyntax end, List<Step> path)> ClimbPath(ExpressionSyntax cur, List<Step> path, int depth)
    {
        if (depth > 6)
        {
            yield break;
        }
        while (true)
        {
            var type = M(cur).GetTypeInfo(cur).Type;
            if (IsStringType(type))
            {
                yield return (cur, path);
                yield break;
            }
            var p = cur.Parent;
            if (p is ElementAccessExpressionSyntax ea && ea.Expression == cur)
            {
                path = path.Append(new IndexStep()).ToList();
                cur = ea;
                continue;
            }
            if (p is MemberAccessExpressionSyntax ma && ma.Expression == cur)
            {
                var sym = M(ma).GetSymbolInfo(ma).Symbol;
                if (sym is IFieldSymbol f && f.ContainingType.IsTupleType)
                {
                    var under = f.CorrespondingTupleField ?? f;
                    int i = f.ContainingType.TupleElements.ToList().FindIndex(x => SymbolEqualityComparer.Default.Equals(x.CorrespondingTupleField ?? x, under));
                    if (i < 0)
                    {
                        yield break;
                    }
                    path = path.Append(new TupleStep(i)).ToList(); cur = ma; continue;
                }
                if (sym is IPropertySymbol kvp && kvp.ContainingType?.Name == "KeyValuePair" && kvp.Name == "Value")
                {
                    cur = ma;
                    continue;
                }
                if (sym is IPropertySymbol vals && vals.Name == "Values" && vals.ContainingType?.Name is "Dictionary" or "SortedDictionary")
                {
                    path = path.Append(new IndexStep()).ToList();
                    cur = ma;
                    continue;
                }
                if (ma.Name.Identifier.Text is "First" or "Last" or "FirstOrDefault" or "LastOrDefault" or "ElementAt" && ma.Parent is InvocationExpressionSyntax inv)
                {
                    path = path.Append(new IndexStep()).ToList();
                    cur = inv;
                    continue;
                }
                if (ma.Name.Identifier.Text == "TryGetValue" && ma.Parent is InvocationExpressionSyntax tg && tg.ArgumentList.Arguments.Count == 2)
                {
                    var outArg = tg.ArgumentList.Arguments[1];
                    ISymbol? v = outArg.Expression switch
                    {
                        DeclarationExpressionSyntax de when de.Designation is SingleVariableDesignationSyntax sv => M(de).GetDeclaredSymbol(sv),
                        IdentifierNameSyntax idn => M(idn).GetSymbolInfo(idn).Symbol,
                        _ => null
                    };
                    if (v is not ILocalSymbol)
                    {
                        yield break;
                    }
                    var scope = tg.Ancestors().FirstOrDefault(a => a is BlockSyntax || a is ArrowExpressionClauseSyntax);
                    if (scope == null)
                    {
                        yield break;
                    }
                    var np = path.Append(new IndexStep()).ToList();
                    foreach (var u in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
                        if (u.Identifier.Text == v.Name && u.SpanStart > tg.Span.End && SymbolEqualityComparer.Default.Equals(M(u).GetSymbolInfo(u).Symbol, v)
                            && !(u.Parent is AssignmentExpressionSyntax wa && wa.Left == u))
                        {
                            foreach (var r in ClimbPath(u, np, depth + 1)) yield return r;
                        }
                }
                yield break;
            }
            if (p is ForEachStatementSyntax fe && fe.Expression == cur)
            {
                var v = M(fe).GetDeclaredSymbol(fe);
                if (v == null)
                {
                    yield break;
                }
                var np = path.Append(new IndexStep()).ToList();
                foreach (var u in fe.Statement.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
                    if (u.Identifier.Text == v.Name && SymbolEqualityComparer.Default.Equals(M(u).GetSymbolInfo(u).Symbol, v))
                    {
                        foreach (var r in ClimbPath(u, np, depth + 1)) yield return r;
                    }
                yield break;
            }
            yield break;
        }
    }

    static void CollectAdd(InvocationExpressionSyntax add, List<Step> path, List<(LiteralExpressionSyntax, SyntaxNode)> into)
    {
        var args = add.ArgumentList.Arguments;
        if (args.Count == 0 || path.Count == 0 || path[0] is not IndexStep)
        {
            return;
        }
        Collect(args[args.Count - 1].Expression, path, 1, into);   // Add(v), Add(k, v), Insert(i, v)
    }

    static void Collect(ExpressionSyntax e, List<Step> path, int i, List<(LiteralExpressionSyntax, SyntaxNode)> into)
    {
        e = Unwrap(e);
        if (i == path.Count)
        {
            if (e is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
            {
                into.Add((lit, lit));
            }
            else if (e is ConditionalExpressionSyntax c)
            {
                Collect(c.WhenTrue, path, i, into);
                Collect(c.WhenFalse, path, i, into);
            }
            return;
        }
        var step = path[i];
        InitializerExpressionSyntax? init = e switch
        {
            BaseObjectCreationExpressionSyntax oc => oc.Initializer,
            ArrayCreationExpressionSyntax ac => ac.Initializer,
            ImplicitArrayCreationExpressionSyntax ia => ia.Initializer,
            InitializerExpressionSyntax ie => ie,
            _ => null
        };
        if (step is IndexStep)
        {
            if (init == null)
            {
                return;
            }
            foreach (var el in init.Expressions)
            {
                if (el is InitializerExpressionSyntax kv && kv.IsKind(SyntaxKind.ComplexElementInitializerExpression) && kv.Expressions.Count > 0)
                {
                    Collect(kv.Expressions[kv.Expressions.Count - 1], path, i + 1, into);
                }
                else if (el is AssignmentExpressionSyntax ka && ka.Left is ImplicitElementAccessSyntax)
                {
                    Collect(ka.Right, path, i + 1, into);
                }
                else
                {
                    Collect(el, path, i + 1, into);
                }
            }
        }
        else if (step is TupleStep ts && e is TupleExpressionSyntax tup && ts.I < tup.Arguments.Count)
        {
            Collect(tup.Arguments[ts.I].Expression, path, i + 1, into);
        }
    }

    static string Text(ExpressionSyntax e)
    {
        string file = e.SyntaxTree.FilePath;
        var inner = _labelReads.Where(kv => kv.Key.file == file && kv.Key.start >= e.SpanStart && kv.Key.start + kv.Key.len <= e.Span.End).OrderByDescending(kv => kv.Key.start).ToList();
        string s = e.ToString();
        if (inner.Count == 0)
        {
            return s;
        }
        int baseStart = e.SpanStart;
        int last = int.MaxValue;
        foreach (var kv in inner)
        {
            if (kv.Key.start + kv.Key.len > last)
            {
                continue;
            }
            int at = kv.Key.start - baseStart;
            string orig = s.Substring(at, kv.Key.len);
            s = s.Remove(at, kv.Key.len).Insert(at, (kv.Value ? "Loc.LabelS(" : "Loc.Label(") + orig + ")");
            last = kv.Key.start;
        }
        return s;
    }

    // button labels

    static void CollectLabels(List<SyntaxTree> trees)
    {
        foreach (var t in trees)
            foreach (var n in t.GetRoot().DescendantNodes())
            {
                if (n is ArgumentSyntax arg && arg.Parent is ArgumentListSyntax && arg.Parent.Parent is ObjectCreationExpressionSyntax oc)
                {
                    var prm = ParamFor(arg, out var m);
                    if (prm != null && m != null && ParamSink(m, prm) == Sink.Label)
                    {
                        LabelsFrom(arg.Expression, arg);
                    }
                }
                else if (n is AssignmentExpressionSyntax asg && asg.IsKind(SyntaxKind.SimpleAssignmentExpression)
                         && M(asg).GetSymbolInfo(asg.Left).Symbol is IFieldSymbol f && f.Name == "Text" && f.ContainingType.Name == "Button")
                {
                    LabelsFrom(asg.Right, asg);
                }
            }
    }

    static void LabelsFrom(ExpressionSyntax e, SyntaxNode at)
    {
        e = Unwrap(e);
        if (e is ConditionalExpressionSyntax c)
        {
            LabelsFrom(c.WhenTrue, at);
            LabelsFrom(c.WhenFalse, at);
            return;
        }
        if (e is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
        {
            string v = lit.Token.ValueText;
            if (!WorthTranslating(v) || _labels.ContainsKey(v))
            {
                return;
            }
            string id = IdFor(new Ctx { Area = "button", Where = "Button label: " + WhereOf(at) }, LocTemplate.Escape(v), new List<(string, string, string)>());
            _labels[v] = id;
            return;
        }
        if (e is InterpolatedStringExpressionSyntax || e is BinaryExpressionSyntax)
        {
            _report.Add($"BUTTON-DYNAMIC\t{WhereOf(at)}\t{Squash(e.ToString())}");
        }
    }

    static void WriteLabels()
    {
        string path = Path.Combine(Program.Root, "Localization", "LocLabels.g.cs");
        // keep existing entries
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(path))
        {
            var rx = new Regex(@"\[(""(?:[^""\\]|\\.)*"")\]\s*=\s*""([^""]+)""");
            foreach (Match m in rx.Matches(File.ReadAllText(path)))
                all[Regex.Unescape(m.Groups[1].Value.Substring(1, m.Groups[1].Value.Length - 2))] = m.Groups[2].Value;
        }
        foreach (var (k, v) in _labels) all[k] = v;
        var sb = new StringBuilder();
        sb.Append("// <auto-generated> by Tools/LocTool (extract). Button labels the code also uses as keys: code literal -> language-file ID. </auto-generated>\r\n");
        sb.Append("using System.Collections.Generic;\r\n\r\nnamespace Lightrealm\r\n{\r\n    public static class LocLabels\r\n    {\r\n");
        sb.Append("        public static readonly Dictionary<string, string> Map = new Dictionary<string, string>(System.StringComparer.Ordinal)\r\n        {\r\n");
        foreach (var (k, v) in all) sb.Append("            [").Append(SymbolDisplay.FormatLiteral(k, true)).Append("] = \"").Append(v).Append("\",\r\n");
        sb.Append("        };\r\n    }\r\n}\r\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    // the rest: Loc.Show and the source catalog

    static readonly Dictionary<string, string> _source = new(StringComparer.Ordinal);   // code literal -> ID
    static int _shownWraps;

    static readonly string[] NoShowFiles = { "CodeEditor.cs", "PixelEditor.cs" };
    static readonly string[] NoCatalogFiles = { "CodeEditor.cs" };
    static readonly Regex InputLike = new(@"Prompt|JoinCode|Seed|Chat|Input|Typed|Buffer|Query|Search", RegexOptions.Compiled);

    static void WrapDrawCalls(SyntaxTree tree, SyntaxNode root, Func<TextSpan, bool> covered, List<TextSpan> done)
    {
        if (NoShowFiles.Contains(Path.GetFileName(tree.FilePath)))
        {
            return;
        }
        foreach (var arg in root.DescendantNodes().OfType<ArgumentSyntax>())
        {
            if (arg.Parent is not ArgumentListSyntax)
            {
                continue;
            }
            var prm = ParamFor(arg, out var m);
            if (prm == null || m == null)
            {
                continue;
            }
            bool baseSink = m.Name == "DrawString" && m.ContainingType?.Name == "SpriteBatch" && prm.Name == "text"
                         || m.Name == "MeasureString" && m.ContainingType?.Name == "SpriteFont" && IsStringType(prm.Type);
            if (!baseSink)
            {
                continue;
            }
            var e = arg.Expression;
            if (covered(e.Span))
            {
                continue;
            }
            string src = e.ToString();
            if (src.StartsWith("Loc.") || Unwrap(e) is LiteralExpressionSyntax)
            {
                continue;
            }
            if (!IsStringType(M(e).GetTypeInfo(e).Type))
            {
                continue; // StringBuilder overloads
            }
            if (InputLike.IsMatch(src))
            {
                continue;
            }
            var member = arg.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (member != null && member.Identifier.Text is "TextBox" or "TextField")
            {
                continue;
            }
            // text drawn in capitals: find it in its own case, then capitalise ("HERE: VOID")
            if (Unwrap(e) is InvocationExpressionSyntax up && up.ArgumentList.Arguments.Count == 0 && up.Expression is MemberAccessExpressionSyntax upm
                && upm.Name.Identifier.Text is "ToUpper" or "ToUpperInvariant")
            {
                AddEdit(tree.FilePath, e.Span, "Loc.Show(" + Text(upm.Expression) + ")." + upm.Name.Identifier.Text + "()");
            }
            else
            {
                AddEdit(tree.FilePath, e.Span, "Loc.Show(" + Text(e) + ")");
            }
            done.Add(e.Span);
            _shownWraps++;
        }
    }

    static void WrapSplits(SyntaxTree tree, SyntaxNode root, Func<TextSpan, bool> covered, List<TextSpan> done)
    {
        if (NoShowFiles.Contains(Path.GetFileName(tree.FilePath)))
        {
            return;
        }
        foreach (var inv in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (inv.Expression is not MemberAccessExpressionSyntax ma || ma.Name.Identifier.Text != "Split")
            {
                continue;
            }
            if (inv.ArgumentList.Arguments.Count == 0)
            {
                continue;
            }
            var a0 = inv.ArgumentList.Arguments[0].Expression;
            if (!(a0 is LiteralExpressionSyntax l && (l.Token.ValueText == " " || l.Token.ValueText == "\n")))
            {
                continue;
            }
            var recv = ma.Expression;
            if (!IsStringType(M(recv).GetTypeInfo(recv).Type))
            {
                continue;
            }
            string src = recv.ToString();
            if (src.StartsWith("Loc.") || InputLike.IsMatch(src) || covered(recv.Span))
            {
                continue;
            }
            var method = inv.Ancestors().FirstOrDefault(x => x is BaseMethodDeclarationSyntax || x is LocalFunctionStatementSyntax);
            if (method == null)
            {
                continue;
            }
            bool draws = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(x => CalleeName(x) is "DrawString" or "MeasureString");
            if (!draws)
            {
                continue;
            }
            if (method is MethodDeclarationSyntax md && md.Identifier.Text is "TextBox" or "TextField")
            {
                continue;
            }
            AddEdit(tree.FilePath, recv.Span, "Loc.Show(" + Text(recv) + ")");
            done.Add(recv.Span);
            _shownWraps++;
        }
    }

    static readonly HashSet<string> NotShownCalls = new()
    {
        "WriteLine", "Write", "WriteAllText", "WriteAllLines", "AppendAllText", "AppendAllLines", "ReadAllText", "ReadAllLines",
        "GetEnvironmentVariable", "SetEnvironmentVariable", "Load", "Combine", "GetFullPath", "Exists", "IsMatch", "Match", "Matches",
        "Replace", "Split", "StartsWith", "EndsWith", "Contains", "IndexOf", "Equals", "Compare", "ContainsKey", "TryGetValue",
        "SwitchState", "Animate", "Record", "Check", "Expect", "Need", "Fail", "Assert", "Trace", "Detail", "Stamp", "Sub",
        "Start", "PlaySound", "Play", "GetString", "Parse", "TryParse", "Format", "nameof", "Make", "Send", "Get", "Remove",
        "InstallCrashLogger", "Passive", "OnAnimate", "MoreSpells", "Diag", "Log", "Print", "Run", "RunCommand", "Has", "Is",
    };

    // text the code also uses as a key (kept as a literal): what LocSource/LocLabels already hold, case labels and
    // other constants, and words in the data files
    static HashSet<string> KeyTexts(List<SyntaxTree> trees)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var rx = new Regex(@"\[(""(?:[^""\\]|\\.)*"")\]\s*=\s*""([^""]+)""");
        foreach (var file in new[] { "LocSource.g.cs", "LocLabels.g.cs" })
        {
            string path = Path.Combine(Program.Root, "Localization", file);
            if (!File.Exists(path))
            {
                continue;
            }
            foreach (Match m in rx.Matches(File.ReadAllText(path)))
            {
                keys.Add(Regex.Unescape(m.Groups[1].Value.Substring(1, m.Groups[1].Value.Length - 2)));
            }
        }
        foreach (var t in trees)
        {
            foreach (var lit in t.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (lit.IsKind(SyntaxKind.StringLiteralExpression) && IsKeyUse(lit))
                {
                    keys.Add(lit.Token.ValueText.Trim());
                }
            }
        }
        foreach (var dir in new[] { Path.Combine(Program.Root, "Content", "data"), Path.Combine(Program.Root, "Content", "realms") })
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }
            foreach (var f in Directory.GetFiles(dir))
            {
                foreach (var field in Regex.Split(File.ReadAllText(f), @"[\t,;:|=\r\n\[\]""]"))
                {
                    if (field.Trim().Length > 0)
                    {
                        keys.Add(field.Trim());
                        keys.Add(field.Trim().ToLowerInvariant());
                    }
                }
            }
        }
        return keys;
    }

    static void CatalogLeftovers(List<SyntaxTree> trees)
    {
        var keyTexts = KeyTexts(trees);
        foreach (var t in trees)
        {
            if (NoCatalogFiles.Contains(Path.GetFileName(t.FilePath)))
            {
                continue;
            }
            _edits.TryGetValue(t.FilePath, out var edits);
            foreach (var lit in t.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (!lit.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    continue;
                }
                string v = lit.Token.ValueText;
                if (_labels.ContainsKey(v) || _source.ContainsKey(v))
                {
                    continue;
                }
                if (!CatalogText(v, IsFragment(lit), out bool single))
                {
                    continue;
                }
                if (edits != null && edits.Any(e => lit.SpanStart >= e.start && lit.Span.End <= e.start + e.len && !(e.text.StartsWith("Loc.Show(") || e.text.StartsWith("Loc.Label"))))
                {
                    continue;
                }
                if (!CatalogPlace(lit, single))
                {
                    continue;
                }
                string ctx = (single ? "A name/word the game also uses internally (item, body part, material...); this changes how it reads wherever it's shown.\n"
                                     : "Built into other text (history, names, descriptions, lines made from parts): it's swapped wherever it appears on screen, so keep it a phrase that reads on its own.\n")
                             + WhereOf(lit);
                string id = IdFor(new Ctx { Area = single ? "term" : AreaOf(t.FilePath), Where = ctx }, EscapeKeepSlots(v.Trim()), new List<(string, string, string)>());
                // the code reads it from English.xlsx; words the code also uses as keys stay and are matched where shown
                if (!single && !InAnyEdit(edits, lit) && !IsKeyUse(lit) && !keyTexts.Contains(v.Trim()) && !keyTexts.Contains(v.Trim().ToLowerInvariant()))
                {
                    AddEdit(t.FilePath, lit.Span, WrapSpaces(v, $"Loc.En(\"{id}\")"));
                    continue;
                }
                _source[v.Trim()] = id;
            }
            // interpolated text
            foreach (var istr in t.GetRoot().DescendantNodes().OfType<InterpolatedStringExpressionSyntax>())
            {
                if (istr.Ancestors().OfType<InterpolatedStringExpressionSyntax>().Any())
                {
                    continue; // (the outer one covers it)
                }
                string? code = InterpTemplate(istr);
                if (code == null)
                {
                    continue;
                }
                code = code.Trim();
                string bareText = Slot.Replace(code, " ");
                if (Regex.Matches(bareText, "[A-Za-z]{2,}").Count < 2 || bareText.Trim().Length < 6)
                {
                    continue;
                }
                if (_source.ContainsKey(code))
                {
                    continue;
                }
                if (!CatalogText(code, false, out bool single) || single)
                {
                    continue;
                }
                if (edits != null && edits.Any(e => istr.SpanStart >= e.start && istr.Span.End <= e.start + e.len && !(e.text.StartsWith("Loc.Show(") || e.text.StartsWith("Loc.Label"))))
                {
                    continue;
                }
                if (!CatalogPlace(istr, false))
                {
                    continue;
                }
                // debug plumbing: errors, breadcrumbs, test traces
                if (IsDebugPlumbing(istr))
                {
                    continue;
                }
                string ctx = "Built into other text from parts; {names} are filled in by the game (keep each one, in any order). It's swapped wherever it appears on screen.\n" + WhereOf(istr);
                string id = IdFor(new Ctx { Area = AreaOf(t.FilePath), Where = ctx }, EscapeKeepSlots(code), new List<(string, string, string)>());
                if (!InAnyEdit(edits, istr) && !IsKeyUse(istr) && !keyTexts.Contains(code))
                {
                    AddEdit(t.FilePath, istr.Span, EnCall(istr, id, _comp.GetSemanticModel(t)));
                    continue;
                }
                _source[code] = id;
            }
        }
    }

    static bool InAnyEdit(List<(int start, int len, string text)>? edits, SyntaxNode n)
        => edits != null && edits.Any(e => n.SpanStart < e.start + e.len && n.Span.End > e.start);

    // places that need a constant: case labels, patterns, attributes, defaults, const
    static bool IsKeyUse(SyntaxNode n)
    {
        foreach (var a in n.Ancestors())
        {
            switch (a)
            {
                case CaseSwitchLabelSyntax:
                case ConstantPatternSyntax:
                case AttributeArgumentSyntax:
                case ParameterSyntax:
                    return true;
                case FieldDeclarationSyntax fd when fd.Modifiers.Any(SyntaxKind.ConstKeyword):
                    return true;
                case LocalDeclarationStatementSyntax ld when ld.Modifiers.Any(SyntaxKind.ConstKeyword):
                    return true;
                case StatementSyntax:
                case MemberDeclarationSyntax:
                    return false;
            }
        }
        return false;
    }

    // spaces around the text stay in the code
    static string WrapSpaces(string v, string call)
    {
        string key = v.Trim();
        int a = v.IndexOf(key, StringComparison.Ordinal);
        string lead = v.Substring(0, a), trail = v.Substring(a + key.Length);
        if (lead.Length == 0 && trail.Length == 0)
        {
            return call;
        }
        var sb = new StringBuilder("(");
        if (lead.Length > 0)
        {
            sb.Append(SymbolDisplay.FormatLiteral(lead, true)).Append(" + ");
        }
        sb.Append(call);
        if (trail.Length > 0)
        {
            sb.Append(" + ").Append(SymbolDisplay.FormatLiteral(trail, true));
        }
        return sb.Append(')').ToString();
    }

    // $"Go back to {giver.Name}" -> Loc.En("id", ("giver", giver.Name))
    static string EnCall(InterpolatedStringExpressionSyntax istr, string id, SemanticModel model)
    {
        var sb = new StringBuilder();
        var text = new StringBuilder();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in istr.Contents)
        {
            if (c is InterpolatedStringTextSyntax tx)
            {
                text.Append(tx.TextToken.ValueText);
                continue;
            }
            var ip = (InterpolationSyntax)c;
            string name = SlotName(ip.Expression);
            string n = name;
            char suffix = 'B';
            while (!used.Add(n))
            {
                n = name + suffix++;
            }
            text.Append('{').Append(n).Append('}');
            var type = model.GetTypeInfo(ip.Expression).Type;
            string val = ip.AlignmentClause != null || ip.FormatClause != null || type?.Name == "LocString" ? "$\"" + ip.ToString() + "\"" : ip.Expression.ToString();
            sb.Append(", (\"").Append(n).Append("\", ").Append(val).Append(')');
        }
        return WrapSpaces(text.ToString(), $"Loc.En(\"{id}\"{sb})");
    }

    static readonly Regex DebugCallee = new(@"^(Crumbs|TestTrace|WorldWatch|HangWatch|GenProfile|Console|Debug|Trace|Profiler)(?![A-Za-z0-9_])");
    static bool IsDebugPlumbing(SyntaxNode n)
    {
        foreach (var a in n.Ancestors())
        {
            if (a is ThrowStatementSyntax || a is ThrowExpressionSyntax)
            {
                return true;
            }
            if (a is ConditionalAccessExpressionSyntax ca && DebugCallee.IsMatch(ca.Expression.ToString()))
            {
                return true;
            }
            if (a is InvocationExpressionSyntax inv && DebugCallee.IsMatch(inv.Expression.ToString()))
            {
                return true;
            }
        }
        return false;
    }

    static string? InterpTemplate(InterpolatedStringExpressionSyntax istr)
    {
        var sb = new StringBuilder();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in istr.Contents)
        {
            if (c is InterpolatedStringTextSyntax tx)
            {
                string v = tx.TextToken.ValueText;
                if (v.Contains('{') || v.Contains('}'))
                {
                    return null;
                }
                sb.Append(v);
            }
            else if (c is InterpolationSyntax ip)
            {
                string name = SlotName(ip.Expression);
                string n = name; char suffix = 'B';
                while (!used.Add(n)) n = name + suffix++;
                sb.Append('{').Append(n).Append('}');
            }
        }
        return sb.ToString();
    }

    static readonly HashSet<string> SlotNoise = new(StringComparer.Ordinal)
    {
        "Name", "Names", "ReferredToNames", "ToString", "ToLower", "ToLowerInvariant", "ToUpper", "ToUpperInvariant", "Trim", "TrimEnd",
        "Value", "Text", "Count", "Length", "Game1", "Loc", "string", "String", "Math", "Round", "Abs", "Join", "Capitalize", "FirstOrDefault",
        "Last", "LastOrDefault", "Select", "ToList", "ToArray", "Where", "Any", "GetValueOrDefault", "Substring", "Replace", "T", "S", "this",
    };

    static string SlotName(ExpressionSyntax e)
    {
        string s = e.ToString();
        s = Regex.Replace(s, @"""(?:[^""\\]|\\.)*""", "");   // string literals inside
        for (int i = 0; i < 4; i++) s = Regex.Replace(s, @"\([^()]*\)|\[[^\[\]]*\]", "");
        var words = Regex.Matches(s, @"[A-Za-z][A-Za-z0-9_]*").Select(m => m.Value).Where(w => !SlotNoise.Contains(w)).ToList();
        if (s.Contains('?') && s.Contains(':') && !s.Contains("?."))
        {
            return "T"; // a ternary
        }
        string pick = words.Count > 0 ? words[^1] : "T";
        pick = new string(pick.Where(char.IsLetter).ToArray());
        if (pick.Length == 0)
        {
            return "T";
        }
        if (pick.Length > 1)
        {
            pick = char.ToLowerInvariant(pick[0]) + pick.Substring(1);
        }
        return pick.Length > 20 ? pick.Substring(0, 20) : pick;
    }

    // the slots code fills in after the fact: {T}, /m (material), ^p (person), [ITEM]
    static readonly Regex Slot = new(@"\{[A-Za-z]+\}|/m\b|\^p\b|\[[A-Z_]+\]", RegexOptions.Compiled);

    static bool CatalogText(string v, bool fragment, out bool single)
    {
        single = false;
        string s = v.Trim();
        if (s.Length < 2 || !Regex.IsMatch(s, "[A-Za-z].*[A-Za-z]"))
        {
            return false;
        }
        string bare = Slot.Replace(s, "X");
        // ~ is a typed command's slot
        if (bare.Contains('~') && !(char.IsUpper(bare[0]) || bare.Contains(". ") || bare.Contains('"') || bare.Contains('\'')))
        {
            return false;
        }
        bool sentence = char.IsUpper(bare[0]) && bare.Contains(' ');
        if (bare.Contains("/p") || bare.Contains('\\') || bare.Contains("://") || bare.Contains('{') || bare.Contains('}'))
        {
            return false;
        }
        if (bare.Contains('_') && !sentence)
        {
            return false;
        }
        if (bare.Contains('/') && !sentence && !bare.Contains(". ") && !bare.Contains(", "))
        {
            return false; // paths, content names
        }
        if (Regex.IsMatch(s, @"\.(png|txt|json|xlsx|mp3|ogg|xnb|cs|log|sav|dat)\b", RegexOptions.IgnoreCase) && !s.Contains(' '))
        {
            return false;
        }
        if (Regex.IsMatch(s, @"^[a-z]+:[a-z]"))
        {
            return false; // "device:water pump", "loc: x"
        }
        if (Regex.IsMatch(s, @"\d") && !s.Contains(' '))
        {
            return false;
        }
        if (Regex.IsMatch(s, @"^[a-z]+ \d+$"))
        {
            return false; // "sphere 1"
        }
        if (Regex.IsMatch(s, @"^(loc|map|update|draw|gen|ui|net|mp|ai|fx):", RegexOptions.IgnoreCase))
        {
            return false; // profiler labels
        }
        if (!s.Contains(' '))
        {
            if (Stopwords.Contains(s))
            {
                return false; // a bare "the"/"to"
            }
            if (fragment)
            {
                return Regex.IsMatch(s, @"^\(?[A-Za-z][A-Za-z'-]+\)?[.,!?:;]?$"); // " dropped ", "Texture ", "(empty)"
            }
            if (Regex.IsMatch(s, @"^[A-Z][a-z]{2,}[:]?$"))
            {
                return true; // a one-word label: "Recipes", "Game"
            }
            if (!Regex.IsMatch(s, @"^[a-z][a-z'-]+$") || s.Length < 3)
            {
                return false;
            }
            if (Regex.IsMatch(s, "^(enter|arrive|leave|exit|return|start|stop|toggle|open|close|wait)[a-z]{3,}$"))
            {
                return false; // event/state ids
            }
            single = true;
        }
        return true;
    }

    static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "to", "of", "in", "on", "at", "by", "for", "from", "with", "and", "or", "but", "nor", "is", "are", "was", "were",
        "be", "been", "it", "its", "his", "her", "hers", "him", "their", "them", "they", "he", "she", "you", "your", "we", "our", "us", "me",
        "my", "as", "into", "onto", "than", "then", "that", "this", "these", "those", "not", "no", "so", "if", "up", "out", "off", "over",
        "has", "have", "had", "do", "does", "did", "will", "would", "can", "could", "should", "may", "might", "must", "who", "whom", "what",
        "which", "when", "where", "why", "how", "all", "any", "some", "each", "every", "other", "own", "same", "such", "too", "very", "just",
        "also", "only", "about", "after", "before", "again", "while", "there", "here", "being", "both", "more", "most", "less", "few",
    };

    static bool IsFragment(LiteralExpressionSyntax lit)
    {
        var v = lit.Token.ValueText;
        if (v.Length > 0 && (char.IsWhiteSpace(v[0]) || char.IsWhiteSpace(v[^1])))
        {
            return true;
        }
        SyntaxNode n = lit;
        while (n.Parent is ParenthesizedExpressionSyntax) n = n.Parent;
        return n.Parent is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression);
    }

    static string EscapeKeepSlots(string v)
    {
        var sb = new StringBuilder();
        int last = 0;
        foreach (Match m in Regex.Matches(v, @"\{[A-Za-z]+\}"))
        {
            sb.Append(LocTemplate.Escape(v.Substring(last, m.Index - last))).Append(m.Value);
            last = m.Index + m.Length;
        }
        sb.Append(LocTemplate.Escape(v.Substring(last)));
        return sb.ToString();
    }

    // where a literal sits
    static bool CatalogPlace(ExpressionSyntax lit, bool single)
    {
        string fileName = Path.GetFileName(lit.SyntaxTree.FilePath);
        // test/diagnostic text inside game files (the tutorial's leftovers check, its step log file)
        if (lit.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.Text == "Leftovers"
            || lit.Ancestors().OfType<ClassDeclarationSyntax>().Any(c => c.Identifier.Text == "StepLog"))
        {
            return false;
        }
        bool lowLevel = fileName.StartsWith("Entity") || fileName.StartsWith("HashSet") || fileName == "SerializableRandom.cs";
        if (lit.Ancestors().Any(a => a is AttributeSyntax || (a is ThrowStatementSyntax || a is ThrowExpressionSyntax) && lowLevel || a is CaseSwitchLabelSyntax
                                     || a is SwitchExpressionArmSyntax sa && sa.Pattern.Span.Contains(lit.Span) || a is ConstantPatternSyntax))
        {
            return false;
        }
        if (IsLogicUse(lit) && !single)
        {
            return false;
        }
        SyntaxNode n = lit;
        while (n.Parent is ParenthesizedExpressionSyntax || n.Parent is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression)
               || n.Parent is InterpolationSyntax || n.Parent is InterpolatedStringExpressionSyntax || n.Parent is ConditionalExpressionSyntax) n = n.Parent;
        if (n.Parent is ArgumentSyntax a && a.Parent?.Parent is InvocationExpressionSyntax inv)
        {
            string callee = CalleeName(inv);
            string target = inv.Expression is MemberAccessExpressionSyntax ma ? ma.Expression.ToString() : "";
            if (NotShownCalls.Contains(callee) && !(callee == "Log" && single == false && target.Length == 0))
            {
                return false;
            }
            if (target is "Console" or "Debug" or "File" or "Directory" or "Path" or "Environment" or "Regex" or "Trace" or "Content" or "GenProfile" or "HangWatch")
            {
                return false;
            }
        }
        if (n.Parent is BracketedArgumentListSyntax || n.Parent is ArgumentSyntax && n.Parent.Parent is BracketedArgumentListSyntax)
        {
            return false; // d["key"]
        }
        if (single)
        {
            // single words
            if (n.Parent is InitializerExpressionSyntax init)
            {
                if (Path.GetFileName(lit.SyntaxTree.FilePath).StartsWith("RealmValidator"))
                {
                    return false; // content filter word lists
                }
                if (init.IsKind(SyntaxKind.ComplexElementInitializerExpression))
                {
                    bool keysShown = Regex.IsMatch(init.Ancestors().OfType<VariableDeclaratorSyntax>().FirstOrDefault()?.Identifier.Text ?? "", "categor|tab", RegexOptions.IgnoreCase);
                    if (init.Expressions.IndexOf((ExpressionSyntax)n) == 0 && !keysShown)
                    {
                        return false; // a dictionary key (tab names are shown)
                    }
                    init = init.Parent as InitializerExpressionSyntax ?? init;
                }
                int strings = init.DescendantNodes().OfType<LiteralExpressionSyntax>().Count(x => x.IsKind(SyntaxKind.StringLiteralExpression));
                if (strings < 3)
                {
                    return false;
                }
                // only tables that define things the player sees by name
                string owner = init.Ancestors().Select(x => x switch
                {
                    VariableDeclaratorSyntax vd => vd.Identifier.Text,
                    AssignmentExpressionSyntax asg => asg.Left.ToString(),
                    _ => null
                }).FirstOrDefault(x => x != null) ?? "";
                var created = init.Parent as BaseObjectCreationExpressionSyntax;
                if (created is ObjectCreationExpressionSyntax oce && oce.Type.ToString().StartsWith("HashSet"))
                {
                    return false;
                }
                return Regex.IsMatch(owner, "(Action|Categor|Tab|Menu|Option|Weapon|Armou?r|Item|Size|Material|Metal|Wood|Stone|Cloth|Gem|Part|Race|Structure|Creature|Animal|Beast|Furniture|Tool|Food|Plant|Clothing|Garment|Shield|Ammo|Book|Subject|Field|Color|Colour|Element|Rank|Title|Profession|Job|Personalit|Trait|Biome|Terrain|District|Location|Room|Device|Trap|Spell|Skill|Gift|Invocation|Imbuement|Path|Deit)", RegexOptions.IgnoreCase);
            }
            if (n.Parent is ArgumentSyntax a2 && a2.Parent?.Parent is BaseObjectCreationExpressionSyntax oc)
            {
                string ty = oc is ObjectCreationExpressionSyntax o ? o.Type.ToString() : "";
                return ty is "Object" or "Material" or "Race" or "Structure" or "BodyPart" or "Deity" or "Power" or "Imbuement" or "Trap";
            }
            if (n.Parent is ArgumentSyntax a3 && a3.Parent?.Parent is InvocationExpressionSyntax ai && CalleeName(ai) == "Add"
                && ai.ArgumentList.Arguments.Count(x => x.Expression is LiteralExpressionSyntax) >= 1 && ai.Ancestors().OfType<MethodDeclarationSyntax>().Any(md => md.Identifier.Text is "LoadContent" or "Initialize"))
            {
                return true;
            }
            return false;
        }
        return true;
    }

    public static int Prune()
    {
        string path = Path.Combine(Program.Root, "Localization", "LocSource.g.cs");
        if (!File.Exists(path))
        {
            return 0;
        }
        var rx = new Regex(@"\[(""(?:[^""\\]|\\.)*"")\]\s*=\s*""([^""]+)""");
        var keep = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var dropped = new HashSet<string>();
        foreach (Match m in rx.Matches(File.ReadAllText(path)))
        {
            string k = Regex.Unescape(m.Groups[1].Value.Substring(1, m.Groups[1].Value.Length - 2)), id = m.Groups[2].Value;
            if (CatalogText(k, true, out _))
            {
                keep[k] = id;
            }
            else
            {
                dropped.Add(id);
            }
        }
        foreach (var id in keep.Values) dropped.Remove(id);
        foreach (var (id, _) in Program.CodeIds()) dropped.Remove(id);
        _source.Clear();
        foreach (var (k, v) in keep) _source[k] = v;
        File.Delete(path);
        WriteSource();
        var en = Program.ReadEnglish();
        int before = en.Count;
        en.RemoveAll(r => dropped.Contains(r.Id));
        Program.WriteEnglish(en);
        Console.WriteLine($"pruned {before - en.Count} rows ({dropped.Count} IDs)");
        return 0;
    }

    static void WriteSource()
    {
        string path = Path.Combine(Program.Root, "Localization", "LocSource.g.cs");
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(path))
        {
            var rx = new Regex(@"\[(""(?:[^""\\]|\\.)*"")\]\s*=\s*""([^""]+)""");
            foreach (Match m in rx.Matches(File.ReadAllText(path)))
                all[Regex.Unescape(m.Groups[1].Value.Substring(1, m.Groups[1].Value.Length - 2))] = m.Groups[2].Value;
        }
        foreach (var (k, v) in _source) all[k] = v;
        var sb = new StringBuilder();
        sb.Append("// <auto-generated> by Tools/LocTool (extract). Text the code builds into other text (history, names, descriptions): code literal -> language-file ID. Used by Loc.Show. </auto-generated>\r\n");
        sb.Append("using System.Collections.Generic;\r\n\r\nnamespace Lightrealm\r\n{\r\n    public static class LocSource\r\n    {\r\n");
        sb.Append("        public static readonly Dictionary<string, string> Map = new Dictionary<string, string>(System.StringComparer.Ordinal)\r\n        {\r\n");
        foreach (var (k, v) in all) sb.Append("            [").Append(SymbolDisplay.FormatLiteral(k, true)).Append("] = \"").Append(v).Append("\",\r\n");
        sb.Append("        };\r\n    }\r\n}\r\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    // report

    static void ReportLeftovers(List<SyntaxTree> trees)
    {
        int left = 0;
        foreach (var t in trees)
        {
            _edits.TryGetValue(t.FilePath, out var edits);
            foreach (var lit in t.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (!lit.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    continue;
                }
                string v = lit.Token.ValueText;
                if (!v.Contains(' ') || !Regex.IsMatch(v, "[A-Za-z]{2,}.*[A-Za-z]{2,}"))
                {
                    continue;
                }
                if (edits != null && edits.Any(e => lit.SpanStart >= e.start && lit.Span.End <= e.start + e.len))
                {
                    continue;
                }
                if (_labels.ContainsKey(v) || _source.ContainsKey(v.Trim()))
                {
                    continue;
                }
                if (lit.Ancestors().Any(a => a is AttributeSyntax))
                {
                    continue;
                }
                left++;
                _report.Add($"NOT-CONVERTED\t{WhereOf(lit)}\t{Squash(v)}");
            }
        }
        _report.Insert(0, $"# {left} sentence-like literals left in code (logic, debug, or not traced to the screen); {_converted} converted");
    }
}
