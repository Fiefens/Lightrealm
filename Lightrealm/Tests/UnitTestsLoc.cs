using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void LocTests()
        {
            Test("loc: xlsx written by the tool reads back exactly (braces, newlines, quotes, blank cells)", () =>
            {
                var rows = new List<LocRow>
                {
                    new LocRow { Id = "a.one", Text = "Hello, {name}!", Context = "greeting" },
                    new LocRow { Id = "a.two", Text = "Line 1\nLine 2 <b>&amp;\"quoted\"</b>", Context = "" },
                    new LocRow { Id = "a.three", Text = "  spaces kept  ", Context = "x" },
                };
                var ms = new MemoryStream();
                LocXlsx.Write(ms, rows);
                ms.Position = 0;
                var back = LocXlsx.Read(ms);
                Expect(back.Count == 3, $"read {back.Count} rows");
                for (int i = 0; i < 3; i++)
                    Expect(back[i].Id == rows[i].Id && back[i].Text == rows[i].Text && back[i].Context == rows[i].Context, $"row {i}: '{back[i].Id}' '{back[i].Text}' '{back[i].Context}'");
            });

            Test("loc: xlsx saved by Excel (shared strings, rich text, numbers, formulas, gaps, extra sheet/columns) reads", () =>
            {
                var back = LocXlsx.Read(new MemoryStream(ExcelLikeFile()));
                Expect(back.Count == 4, $"rows {back.Count}: " + string.Join(" | ", back.Select(r => r.Id)));
                Expect(back[0].Id == "s.shared" && back[0].Text == "Shared text" && back[0].Context == "note", $"shared: {back[0].Text}/{back[0].Context}");
                Expect(back[1].Id == "s.rich" && back[1].Text == "Bold and plain", $"rich text: '{back[1].Text}' (phonetic runs skipped)");
                Expect(back[2].Id == "s.num" && back[2].Text == "1.5", $"number: '{back[2].Text}'");
                Expect(back[3].Id == "s.formula" && back[3].Text == "cached", $"formula: '{back[3].Text}' (row {back[3].Row})");
                Expect(back[3].Row == 9, $"sparse row number {back[3].Row}");
            });

            Test("loc: templates: placeholders, escapes, errors (no | syntax)", () =>
            {
                string F(string t, params (string, string)[] a) => LocTemplate.Parse(t).Format(n => a.FirstOrDefault(x => x.Item1 == n).Item2);
                Expect(F("Hi {name}.", ("name", "Ana")) == "Hi Ana.", "plain");
                Expect(F(@"a \{b\} c\\d") == @"a {b} c\d", "escapes: " + F(@"a \{b\} c\\d"));
                Expect(F("a | b", ("x", "1")) == "a | b", "pipe is plain text");
                Expect(LocTemplate.Parse("broken {name").Error != null, "unterminated brace accepted");
                Expect(LocTemplate.Parse("bad } here").Error != null, "stray brace accepted");
                Expect(LocTemplate.Parse("{a} and {b.them}").Names().SetEquals(new[] { "a", "b" }), "names");
            });

            // a private language folder: English + a partial "Testish" with mistakes in it
            string saved = Loc.LangDir;
            string dir = Path.Combine(Path.GetTempPath(), "lightrealm_loc_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocXlsx.Write(Path.Combine(dir, "English.xlsx"), new[]
                {
                    new LocRow { Id = Loc.NativeNameId, Text = "English" },
                    new LocRow { Id = "t.hello", Text = "Hello, {name}." },
                    new LocRow { Id = "t.bye", Text = "Goodbye." },
                    new LocRow { Id = "t.hit", Text = "You hit {target}." },
                    new LocRow { Id = "t.count", Text = "{n} {apples}" },
                    new LocRow { Id = "t.count.apples.one", Text = "apple" },
                    new LocRow { Id = "t.count.apples.other", Text = "apples" },
                    new LocRow { Id = "t.band", Text = "{who} is {organized} band. {They} {take} {their} pick of {them}{home}." },
                    new LocRow { Id = "t.band.organized.yes", Text = "an organized" },
                    new LocRow { Id = "t.band.organized.other", Text = "a loose" },
                    new LocRow { Id = "t.band.home.other", Text = " at {home}" },
                    new LocRow { Id = "t.watch", Text = "Deal with {w.them}, then {them}." },
                    new LocRow { Id = "gender.they.female", Text = "she" }, new LocRow { Id = "gender.they.male", Text = "he" }, new LocRow { Id = "gender.they.other", Text = "they" },
                    new LocRow { Id = "gender.them.female", Text = "her" }, new LocRow { Id = "gender.them.male", Text = "him" }, new LocRow { Id = "gender.them.other", Text = "them" },
                    new LocRow { Id = "gender.their.female", Text = "her" }, new LocRow { Id = "gender.their.male", Text = "his" }, new LocRow { Id = "gender.their.other", Text = "their" },
                    new LocRow { Id = "gender.take.female", Text = "takes" }, new LocRow { Id = "gender.take.male", Text = "takes" }, new LocRow { Id = "gender.take.other", Text = "take" },
                    new LocRow { Id = "t.drops", Text = "lets fall" },              // English edited from the code's "drops"
                    new LocRow { Id = "t.dropped", Text = "dropped" },
                    new LocRow { Id = "t.cup", Text = "A small cup made of /m." },
                    new LocRow { Id = "t.goback", Text = "Go back to {giver}, in {core}." },   // an interpolated line ($"...{giver.Name}...")
                    new LocRow { Id = "t.report", Text = "Report to {giver}" },
                });
                LocXlsx.Write(Path.Combine(dir, "Testish.xlsx"), new[]
                {
                    new LocRow { Id = Loc.NativeNameId, Text = "Testisch" },
                    new LocRow { Id = "t.hello", Text = "Hallo, {name}!" },
                    new LocRow { Id = "t.bye", Text = "Tschuss {wrong}." },          // placeholder mismatch -> English
                    new LocRow { Id = "t.hit", Text = "" },                          // untranslated -> English
                    new LocRow { Id = "t.count", Text = "{n} {apples}" },
                    new LocRow { Id = "t.count.apples.one", Text = "Apfel" },
                    new LocRow { Id = "t.count.apples.other", Text = "Aepfel" },
                    new LocRow { Id = "t.nothere", Text = "orphan" },                // not in English -> ignored
                    new LocRow { Id = "t.hit.3p", Text = "{actor} trifft {target}." },
                    new LocRow { Id = "t.dropped", Text = "liess fallen" },
                    new LocRow { Id = "t.cup", Text = "Eine kleine Tasse aus /m." },
                    new LocRow { Id = "t.goback", Text = "Zurueck nach {core}, zu {giver}." },   // the slots swapped round
                    new LocRow { Id = "t.report", Text = "Melde dich bei {giver}" },
                });
                File.WriteAllText(Path.Combine(dir, "Bad_Name.xlsx"), "x");
                File.WriteAllText(Path.Combine(dir, "~$Testish.xlsx"), "lock");
                File.WriteAllText(Path.Combine(dir, "Broken.xlsx"), "not a zip");
                Loc.LangDir = dir;
                LocSource.Map["drops"] = "t.drops"; LocSource.Map["dropped"] = "t.dropped"; LocSource.Map["A small cup made of /m."] = "t.cup";
                LocSource.Map["Go back to {giver}, in {core}."] = "t.goback"; LocSource.Map["Report to {giver}"] = "t.report";
                Loc.Reload();

                Test("loc: English is the base; a translation overrides per ID and falls back for the rest", () =>
                {
                    Expect(Loc.Load("English") && Loc.IsEnglish, "English didn't load");
                    Expect(Loc.T("t.hello", ("name", "Ana")) == "Hello, Ana.", Loc.T("t.hello", ("name", "Ana")));
                    Expect(Loc.Load("Testish") && Loc.Current == "Testish", "Testish didn't load");
                    Expect(Loc.T("t.hello", ("name", "Ana")) == "Hallo, Ana!", "translated: " + Loc.T("t.hello", ("name", "Ana")));
                    Expect(Loc.T("t.bye") == "Goodbye.", "placeholder mismatch should fall back: " + Loc.T("t.bye"));
                    Expect(Loc.T("t.hit", ("target", "x")) == "You hit x.", "blank should fall back");
                    Expect(Loc.T("t.count", ("n", 1)) == "1 Apfel" && Loc.T("t.count", ("n", 3)) == "3 Aepfel", "plural: " + Loc.T("t.count", ("n", 3)));
                    Loc.Load("English");
                    Expect(Loc.T("t.count", ("n", 1)) == "1 apple" && Loc.T("t.count", ("n", 0)) == "0 apples", "English plural");
                    string band = Loc.T("t.band", ("who", "Bo"), ("organized", "yes"), ("sex", "female"), ("them", "spoils"), ("home", "Fen"));
                    Expect(band == "Bo is an organized band. She takes her pick of spoils at Fen.", "choices/pronouns: " + band);
                    band = Loc.T("t.band", ("who", "Bo"), ("organized", "no"), ("sex", ""), ("them", "x"), ("home", ""));
                    Expect(band == "Bo is a loose band. They take their pick of x.", "other/empty: " + band);
                    string w = Loc.T("t.watch", ("w", "Al"), ("w.sex", "male"), ("sex", "female"));
                    Expect(w == "Deal with him, then her.", "second person: " + w);
                    Expect(Loc.Render(Loc.S("t.band", ("who", "Bo"), ("organized", "yes"), ("sex", "male"), ("them", "y"), ("home", "")), true) == "Bo is an organized band. He takes his pick of y.", "LocString render");
                    Loc.Load("Testish");
                    Expect(Loc.T("t.missing") == "[t.missing]", "missing ID");
                    Expect(Loc.LastProblems.Any(p => p.Contains("t.bye")) && Loc.LastProblems.Any(p => p.Contains("t.nothere")), "problems not reported: " + string.Join(" | ", Loc.LastProblems));
                });

                Test("loc: text built in code (history, names, descriptions) follows the language file where it's drawn", () =>
                {
                    Loc.Load("English");
                    Expect(Loc.Show("Bo drops the cup.") == "Bo lets fall the cup.", "edited English piece: " + Loc.Show("Bo drops the cup."));
                    Expect(Loc.Show("Bo dropped the cup.") == "Bo dropped the cup.", "unedited piece changed");
                    Expect(Loc.Show("Drops of water") == "Lets fall of water", "capital at line start: " + Loc.Show("Drops of water"));
                    Expect(Loc.Show("Raindrops fall") == "Raindrops fall", "matched inside a word");
                    Loc.Load("Testish");
                    Expect(Loc.Show("Bo dropped the cup.") == "Bo liess fallen the cup.", "translated piece: " + Loc.Show("Bo dropped the cup."));
                    Expect(Loc.Show("A small cup made of iron.") == "Eine kleine Tasse aus iron.", "slot pattern: " + Loc.Show("A small cup made of iron."));
                    Expect(Loc.Show("Go back to Ana Bell, in Rarnist Asleep.") == "Zurueck nach Rarnist Asleep, zu Ana Bell.", "named slots in another order: " + Loc.Show("Go back to Ana Bell, in Rarnist Asleep."));
                    Expect(Loc.Show("Report to Ana Bell") == "Melde dich bei Ana Bell", "a slot ending the line takes the whole name: " + Loc.Show("Report to Ana Bell"));
                    string made = Loc.T("t.hello", ("name", "dropped"));
                    Expect(Loc.Show(made) == made, "translated twice: " + Loc.Show(made));
                    Expect(Loc.T("t.hit", ("target", "Bo dropped")) == "You hit Bo liess fallen.", "raw argument not shown: " + Loc.T("t.hit", ("target", "Bo dropped")));
                    Loc.Load("English");
                });

                Test("loc: a missing or unreadable language falls back to English without throwing", () =>
                {
                    Expect(!Loc.Load("Nope"), "a missing file loaded");
                    Expect(Loc.IsEnglish && Loc.T("t.bye") == "Goodbye.", "not back on English");
                    Expect(!Loc.Load("Broken"), "a corrupt file loaded");
                    Expect(Loc.IsEnglish, "not back on English after a corrupt file");
                });

                Test("loc: the language list has only valid files, by their own names, with coverage", () =>
                {
                    var list = Loc.Scan();
                    Expect(list.Count == 2 && list[0].IsEnglish && list[1].Name == "Testish", "list: " + string.Join(", ", list.Select(l => l.Name)));
                    Expect(list[1].NativeName == "Testisch", "native name " + list[1].NativeName);
                    Expect(Math.Abs(list[1].Coverage - 8 / 28.0) < 0.01, $"coverage {list[1].Coverage} (hello, count + its 2 plural rows, dropped, cup, goback, report of 28)");
                });

                Test("loc: log lines keep English for the game and show the selected language", () =>
                {
                    Loc.Load("Testish");
                    var t = new TextStorage(Loc.S("t.hello", ("name", "Ana")), Color.White, new EntityList<Entity>());
                    Expect(t.Data == "Hello, Ana.", "Data isn't English: " + t.Data);
                    Expect(t.Display == "Hallo, Ana!", "Display: " + t.Display);
                    Loc.Load("English");
                    Expect(t.Display == "Hello, Ana.", "Display after switching back: " + t.Display);
                    var cat = Loc.Cat("Ana: ", Loc.S("t.hello", ("name", "Bo")));
                    Loc.Load("Testish");
                    Expect(cat.English == "Ana: Hello, Bo." && cat.Render() == "Ana: Hallo, Bo!", $"Cat: {cat.English} / {cat.Render()}");
                    LocString plus = "x " ; plus += Loc.S("t.bye");
                    Expect(plus.English == "x Goodbye.", "+= " + plus.English);
                    Expect(Loc.RenderOther(Loc.S("t.hit", ("target", "Bo")), "Ana") == "Ana trifft Bo.", "third person: " + Loc.RenderOther(Loc.S("t.hit", ("target", "Bo")), "Ana"));
                    Expect(Loc.RenderOther(Loc.S("t.hello", ("name", "Bo")), "Ana") == "Ana: Hallo, Bo!", "no .3p row: " + Loc.RenderOther(Loc.S("t.hello", ("name", "Bo")), "Ana"));
                });
            }
            finally
            {
                LocSource.Map.Remove("drops"); LocSource.Map.Remove("dropped"); LocSource.Map.Remove("A small cup made of /m.");
                Loc.LangDir = saved;
                Loc.Reload();
                Loc.Load(Loc.English);
                try { Directory.Delete(dir, true); } catch { }
            }

            Test("loc: the game's English file loads and has every label and screen ID", () =>
            {
                Expect(Loc.IsEnglish, "not English");
                Expect(Loc.Has(Loc.NativeNameId), "English.xlsx missing or empty (Content/lang)");
                var missing = LocLabels.Map.Values.Distinct().Where(id => !Loc.Has(id)).ToList();
                Expect(missing.Count == 0, $"{missing.Count} label IDs not in English.xlsx: " + string.Join(", ", missing.Take(5)));
                foreach (var id in new[] { "language.title", "language.back", "language.reload", "language.coverage" })
                    Expect(Loc.Has(id), id + " missing");
                Expect(Loc.Label("Play") != "" && Loc.Label("not a label at all") == "not a label at all", "Label lookups");
            });

            Test("loc: switching language mid-game changes the screen only (the world's text stays English)", () =>
            {
                var en = Game1.Announcements.Select(a => a.Data).ToList();
                Loc.Load("English");
                Expect(Game1.Announcements.Select(a => a.Data).SequenceEqual(en), "Data changed");
            });
        }

        // a hand-made file shaped like Excel's own output
        static byte[] ExcelLikeFile()
        {
            var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                void Put(string n, string x) { using var w = new StreamWriter(zip.CreateEntry(n).Open(), new UTF8Encoding(false)); w.Write(x); }
                const string M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                Put("xl/workbook.xml", $"<workbook xmlns=\"{M}\" xmlns:r=\"{R}\"><sheets><sheet name=\"Mine\" sheetId=\"7\" r:id=\"rId9\"/><sheet name=\"Other\" sheetId=\"8\" r:id=\"rId10\"/></sheets></workbook>");
                Put("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId10\" Target=\"worksheets/sheet1.xml\" Type=\"x\"/><Relationship Id=\"rId9\" Target=\"worksheets/sheet2.xml\" Type=\"x\"/></Relationships>");
                Put("xl/sharedStrings.xml", $"<sst xmlns=\"{M}\"><si><t>ID</t></si><si><t>s.shared</t></si><si><t>Shared text</t></si><si><r><rPr><b/></rPr><t>Bold</t></r><r><t xml:space=\"preserve\"> and plain</t></r><rPh><t>PHONETIC</t></rPh></si><si><t>note</t></si></sst>");
                Put("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"{M}\"><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>WRONG SHEET</t></is></c></row></sheetData></worksheet>");
                Put("xl/worksheets/sheet2.xml", $"<worksheet xmlns=\"{M}\"><sheetData>" +
                    "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"inlineStr\"><is><t>Text</t></is></c></row>" +
                    "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>1</v></c><c r=\"B2\" t=\"s\"><v>2</v></c><c r=\"C2\" t=\"s\"><v>4</v></c><c r=\"E2\" t=\"inlineStr\"><is><t>ignored col</t></is></c></row>" +
                    "<row r=\"3\"><c r=\"A3\" t=\"inlineStr\"><is><t>s.rich</t></is></c><c r=\"B3\" t=\"s\"><v>3</v></c></row>" +
                    "<row r=\"4\"/>" +
                    "<row r=\"5\"><c r=\"A5\" t=\"inlineStr\"><is><t>s.num</t></is></c><c r=\"B5\"><v>1.5</v></c></row>" +
                    "<row r=\"9\"><c r=\"A9\" t=\"inlineStr\"><is><t>s.formula</t></is></c><c r=\"B9\" t=\"str\"><f>LOWER(\"CACHED\")</f><v>cached</v></c></row>" +
                    "</sheetData></worksheet>");
            }
            return ms.ToArray();
        }
    }
}
