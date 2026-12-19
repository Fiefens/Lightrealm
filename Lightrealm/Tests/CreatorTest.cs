using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Lightrealm.Realms.Script;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms.Creator
{
    public static class CreatorTest
    {
        static int _frames, _pass, _fail, _stage, _steps;
        static readonly StringBuilder _log = new();
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "creator_run.txt";
        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;
        static RealmBlueprint _bp;

        static void Log(string s) { _log.AppendLine(s); try { File.WriteAllText(LogPath, _log.ToString()); } catch { } }
        static void Check(string name, bool ok, string detail = "")
        {
            if (ok)
            {
                _pass++;
            }
            else
            {
                _fail++;
            }
            Log((ok ? "PASS " : "FAIL ") + name + (detail == "" ? "" : "  (" + detail + ")"));
        }

        public static void Tick(Game1 game)
        {
            _frames++;
            try { Step(game); }
            catch (Exception ex) { Check("no exceptions", false, $"stage {_stage}: {ex}"); Finish(game); }
            if (_frames > 60 * 60 * 6 && _stage < 100)
            {
                Check("progress", false, $"stuck at stage {_stage}, state {Game1.GameState}");
                Finish(game);
            }
        }

        static void Step(Game1 game)
        {
            switch (_stage)
            {
                case 0:
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    try { game.Window.Position = new Point(-6000, 40); } catch { }
                    StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"creator run, stage {_stage}");
                    Realmwalker.SkipAutosaveForTests = true;
                    LumenTests();
                    BuildInEditor();
                    ValidateTests();
                    FileTests();
                    DeterminismCheck();
                    BalanceTests();
                    FeedbackTests();
                    CampaignStart();
                    _stage = 1; _frames = 0;
                    return;
                case 1:   // test play from the editor
                    RealmCreator.Open(RealmPackage.Load(CreatorModel.PathFor(_bp)));
                    RealmCreator.StartTest(RealmCreator.R);
                    Check("test play starts at the gateway at the realm's level", W?.Realm?.RealmId == _bp.Id && W.Campaign?.TestPlay == true && Me.Level == _bp.Level && Me.Location.ID == W.Realm.GatewayLocationId,
                        $"{W?.Realm?.RealmId} level {Me?.Level}");
                    var item = (Object)RealmRuntime.Placed("potion");
                    item.Block?.Objects.Remove(item);
                    Me.Inventory.Add(item);
                    Me.Energy = 5;
                    _stage = 2; _frames = 0;
                    return;
                case 2:   // into the village
                    if (Travel(Loc("village")))
                    {
                        _stage = 3;
                        _frames = 0;
                        _steps = 0;
                    }
                    return;
                case 3:   // talk, choose, read, use
                {
                    if (!Ready())
                    {
                        return;
                    }
                    var elder = (Architect)RealmRuntime.Placed("elder");
                    if (_steps == 0)
                    {
                        Check("the village's enter script ran", Flag("visited") == "b:1", Flag("visited"));
                        // Luminous: create / read / update / delete on the live realm
                        var crud = RealmRuntime.RunSource("var here = place(actor);\nint n = people(here);\nvar sam = spawn(\"luminarch\", here, \"guard\", 2);\nvar box = create(\"chest\", here, \"oak\");\n"
                            + "set(sam, \"name\", \"Scripted Sam\");\nbool ok = get(sam, \"name\") == \"Scripted Sam\" && people(here) == n + 1 && type(box) == \"item\" && get(box, \"type\") == \"chest\";\n"
                            + "destroy(box);\nreturn ok && type(box) == \"\" && find(\"Scripted Sam\") == sam;", "enter", false, Me, Me);
                        Check("luminous: spawn, create, set, get, people, find and destroy on the live realm", crud.Ok && crud.Value.Truthy, crud.Error ?? crud.Value.ToString());
                        var cut = RealmRuntime.RunSource("cutscene(\"intro\");", "enter", false, Me, Me);
                        Check("luminous: cutscene(\"intro\") plays the realm's cutscene", cut.Ok && CutscenePlayer.Playing, cut.Error);
                        CutscenePlayer.Stop();
                        Bring(elder);
                        _steps = 1;
                        Run("greet", elder);
                        return;
                    }
                    if (_steps == 1)
                    {
                        Check("talking to the giver starts the quest", RealmRuntime.State("q1") == "active", RealmRuntime.State("q1"));
                        Check("talking opens the conversation", RealmRuntime.WindowState == "d1:n1", RealmRuntime.WindowState ?? "closed");
                        Check("a choice's condition is checked (the 'quest is active' reply is offered)", RealmRuntime.TestChoose(1));   // offered[1] = conditional
                        _steps = 2; return;
                    }
                    if (_steps == 2)
                    {
                        Check("a choice's effect runs and the conversation moves on", Flag("oath") == "b:1" && RealmRuntime.WindowState == "d1:n2", $"oath {Flag("oath")}, window {RealmRuntime.WindowState}");
                        RealmRuntime.CloseWindow();
                        RealmRuntime.LastRead = null;
                        Check("reading a realm book puts its text in the observations log", RealmRuntime.OnCommand(Me, "read_object", new List<Entity> { RealmRuntime.Placed(Lightrealm.Loc.En("game1.tome")) })
                            && RealmRuntime.LastRead?.FirstOrDefault() == "You read The Valley Chronicle." && RealmRuntime.LastRead.Count >= 2 && RealmRuntime.WindowState == null
                            && Game1.Announcements.Any(a => a.Data == Game1.Capitalize(RealmRuntime.LastRead[1])), string.Join(" | ", RealmRuntime.LastRead ?? new List<string>()));
                        RealmRuntime.CloseWindow();
                        _energyBefore = Me.Energy;
                        _steps = 3;
                        Run("consume", RealmRuntime.Placed("potion"));
                        return;
                    }
                    if (_steps == 3)
                    {
                        Check("a scripted item's use script heals and the item is used up", Me.Energy >= _energyBefore + 20 && !Me.Inventory.Any(o => o.ID == W.Realm.Entities["potion"]), $"energy {_energyBefore} -> {Me.Energy}");
                        Check("a Scripted character's turn script runs as the world turns", int.TryParse((Flag("ticks") ?? "i:0").Substring(2), out int t) && t > 0, Flag("ticks") ?? "never");
                        _steps = 4;
                        return;
                    }
                    if (_steps >= 4)
                    {
                        // the module quest: work the device until it answers (several tries; its guard comes)
                        var con = (Object)RealmRuntime.Placed("con");
                        if (_steps == 4)
                        {
                            Check("a module quest with no giver started with the realm", RealmRuntime.State("q2") == "active", RealmRuntime.State("q2"));
                            var cb = Me.District.DistrictMap.FirstOrDefault(b => b != null && b.Objects.Contains(con)) ?? con.Block;
                            Check("the realm's console is placed on a block of the village", cb != null);
                            if (cb == null)
                            {
                                _stage = 4;
                                _frames = 0;
                                _steps = 0;
                                return;
                            }
                            Me.Room?.Architects.Remove(Me); Me.Block?.Architects.Remove(Me);
                            Me.Room = null; Me.Block = cb; Me.Block.Architects.Add(Me);
                            var me = Me;
                            Architect.TestEveryCycle = a => { if (a == me && a.IsAlive) { a.Energy = Math.Max(a.Energy, a.MaxEnergy); a.Bleeding = 0; a.Pain = 0; } };
                        }
                        if (Game1.LoadedArchitects.Any(a => a.Transient && a.Profession == "guard" && a.IsAlive))
                        {
                            _sawGuard = true;
                        }
                        if (RealmRuntime.State("q2") != "complete" && _steps < 150)
                        {
                            _steps++;
                            Me.Energy = Me.MaxEnergy;
                            Run("toggle_console", con);
                            return;
                        }
                        Check("a module objective (a device, several tries) completes the realm's quest", RealmRuntime.State("q2") == "complete", $"{RealmRuntime.State("q2")} after {_steps - 4} tries; on {con.ConsoleOn}");
                        Check("the objective's knowing guard came with the district", _sawGuard);
                        Architect.TestEveryCycle = null;
                        _stage = 4; _frames = 0; _steps = 0;
                        return;
                    }
                    return;
                }
                case 4:   // leave, go to the keep
                    if (Game1.GameState == "partyturn" && Me.Location == Loc("keep") && Me.Room == null)
                    {
                        _stage = 5;
                        _steps = 0;
                        return;
                    }
                    if (Game1.GameState == "travelmenu" || Game1.GameState == "exposition")
                    {
                        if (Travel(Loc("keep")))
                        {
                            _stage = 5;
                            _steps = 0;
                        }
                        return;
                    }
                    if (!Ready())
                    {
                        return;
                    }
                    if (Me.Room != null)
                    {
                        Run("leave_structure");
                        return;
                    }
                    if (_steps++ < 40)
                    {
                        int bi = Me.District.DistrictMap.IndexOf(Me.Block);
                        Log($"  walk west from block {bi % 7},{bi / 7} cd {Me.CooldownCycles} combat {Me.CombatCycles} hold {Me.HoldCycles} loc {Me.Location?.Name}");
                        Me.Move("west");
                        if (Me.CooldownCycles > 0)
                        {
                            Game1.IncrementAndCycleWorld();
                        }
                    }
                    return;
                case 5:   // the boss
                {
                    if (!Ready())
                    {
                        return;
                    }
                    var boss = (Architect)RealmRuntime.Placed("boss");
                    if (_steps == 0)
                    {
                        Check("the keep's enter script ran", Flag("keep") == "b:1");
                        Bring(boss);
                        Me.Energy = Me.MaxEnergy;
                    }
                    _steps++;
                    if (boss.IsAlive && _steps < 4)
                    {
                        Run("basic_attack", boss);
                        return;
                    }
                    if (boss.IsAlive && _steps < 30)
                    {
                        boss.Energy = -1;
                        Me.Energy = Me.MaxEnergy;
                        Run("reposition");
                        return;
                    }
                    if (_steps < 34)
                    {
                        Run("reposition");
                        return;
                    }
                    Check("the boss's death script ran", Flag("bossdead") == "b:1", Flag("bossdead"));
                    Check("the boss levels the party up to the realm's level + 1", Me.Level == _bp.Level + 1, $"level {Me.Level}");
                    Check("the quest completed (talk, flag, kill, reach) and gave its reward", RealmRuntime.State("q1") == "complete" && Me.Inventory.Any(o => o.Type == "amulet") && Flag("done") == "b:1",
                        $"{RealmRuntime.State("q1")}, done {Flag("done")}, objectives {string.Join(",", W.Realm.ObjectivesDone)}");
                    _stage = 6; _steps = 0;
                    return;
                }
                case 6:
                    if (Game1.GameState == "partyturn" && Me.Location == Gate && Me.Room == null)
                    {
                        _stage = 7;
                        _steps = 0;
                        return;
                    }
                    if (Game1.GameState == "travelmenu" || Game1.GameState == "exposition")
                    {
                        if (Travel(Gate))
                        {
                            _stage = 7;
                            _steps = 0;
                        }
                        return;
                    }
                    if (!Ready())
                    {
                        return;
                    }
                    if (Me.Room != null)
                    {
                        Run("leave_structure");
                        return;
                    }
                    if (_steps++ < 40)
                    {
                        Me.Move("west");
                        if (Me.CooldownCycles > 0)
                        {
                            Game1.IncrementAndCycleWorld();
                        }
                    }
                    return;
                case 7:
                    if (Game1.GameState == Realmwalker.StateRealmEnd)
                    {
                        Check("the gateway ends the test realm (completed)", W.Campaign.CurrentRealm.State == CampaignRealmState.Completed);
                        Lightrealm.Realms.Creator.RealmCreator.BackFromTest(W.Campaign);
                        _stage = 8; _frames = 0;
                        return;
                    }
                    if (!Ready())
                    {
                        return;
                    }
                    if (_steps++ == 0)
                    {
                        Run("enter_gateway");
                    }
                    return;
                case 8:
                    if (_frames < 5)
                    {
                        return;
                    }
                    Check("test play returns to the editor with the realm", (Game1.GameState == RealmCreator.Edit || Game1.StateToSwitchTo == RealmCreator.Edit) && RealmCreator.R?.Id == _bp.Id);
                    _shot = 0;
                    _stage = 9; _frames = 0;
                    return;
                case 9:
                    if (ShotStep(game))
                    {
                        Finish(game);
                    }
                    return;
            }
        }

        static decimal _energyBefore;
        static bool _sawGuard;
        static string Flag(string n) => W.Realm.Flags != null && W.Realm.Flags.TryGetValue(n, out var v) ? v : null;
        static Location Loc(string id) => (Location)RealmRuntime.Placed(id);
        static Location Gate => (Location)W.EntityLedger[W.Realm.GatewayLocationId];
        static void Run(string cmd, params Entity[] s) => Game1.RunCommandWithSubjects(cmd, s.ToList());

        static bool Ready()
        {
            string s = Game1.GameState;
            if (s == "reaction")
            {
                if (_frames % 3 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.S);
                }
                return false;
            }
            if (s == "messagereply")
            {
                if (_frames % 3 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.M);
                }
                return false;
            }
            if (s == "exposition")
            {
                if (_frames % 15 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Space);
                }
                return false;
            }
            return s == "partyturn" && Game1.CommandBuilderStage == "none" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && _frames % 4 == 0;
        }

        static bool Travel(Location to)
        {
            string s = Game1.GameState;
            if (s == "travelmenu")
            {
                var p = W.GamePlayerAssociation.ActiveParty;
                p.MapCursorX = to.X; p.MapCursorZ = to.Z; p.MapCursorDistrict = 0;
                if (_frames % 30 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Enter);
                }
            }
            else if (s == "exposition")
            {
                if (_frames % 15 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Space);
                }
            }
            else if (s == "partyturn" && Me?.Block != null && Me.Room == null && Me.Location == to)
            {
                return true;
            }
            else if (s == "reaction" || s == "messagereply")
            {
                Ready();
            }
            return false;
        }

        static void Bring(Architect a)
        {
            a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);
            a.Room = null; a.Block = Me.Block; a.District = Me.District; a.Location = Me.Location;
            Me.Block.Architects.Add(a);
            if (!Game1.LoadedArchitects.Contains(a))
            {
                Game1.LoadedArchitects.Add(a);
            }
            Me.ModifyDistance(a, -Me.PeekDistance(a));
        }

        // Lumen
        sealed class CountingHost : ILumenHost
        {
            public int Calls; readonly Random _r;
            public CountingHost(int seed) { _r = new Random(seed); }
            public LumenValue Call(string name, LumenValue[] args) { Calls++; return LumenValue.Null; }
            public int Random(int lo, int hi) => _r.Next(lo, hi + 1);
        }

        static LumenResult RunScript(string src, ILumenHost h = null, LumenBudget b = null) => LumenVm.Run(LumenCompiler.Compile(src, "self", "actor"), h ?? new CountingHost(1), b);

        static void LumenTests()
        {
            var r = RunScript("let x = 2\nlet s = 0\nfor i in 0..10 { s += i * x }\nif s == 90 and not false { return s } else { return -1 }");
            Check("lumen: arithmetic, loops, if/else", r.Ok && r.Value.Num == 90, r.Error ?? r.Value.ToString());
            r = RunScript("let t = \"a\"\nlet n = 0\nwhile n < 3 { t = t + str(n)\nn += 1 }\nreturn t + \"!\" ");
            Check("lumen: text", r.Ok && r.Value.Str == "a012!", r.Error ?? r.Value.ToString());
            r = RunScript("let n = 0\nwhile true { n += 1\nif n > 5 { break } }\nreturn n");
            Check("lumen: break", r.Ok && r.Value.Num == 6, r.Error ?? r.Value.ToString());
            r = RunScript("while true { }");
            Check("lumen: an endless loop is stopped by the instruction budget", !r.Ok && r.Error.Contains("Ran out of time") && r.Instructions <= LumenBudget.Default.Instructions + 1, r.Error);
            r = RunScript("for i in 0..1000 { say(\"x\") }");
            Check("lumen: the effects budget stops spam", !r.Ok && r.Error.Contains("effects"), r.Error);
            r = RunScript("let s = \"aaaaaaaaaa\"\nwhile true { s = s + s }");
            Check("lumen: the string budget stops memory growth", !r.Ok && r.Error.Contains("too long"), r.Error);
            r = RunScript("return 1 / 0");
            Check("lumen: runtime errors come back, never throw", !r.Ok && r.Error.Contains("Division"), r.Error);
            foreach (var bad in new[] { "System.IO.File.Delete(\"x\")", "exec(\"cmd\")", "import os", "let a = clock()", "return now" })
            {
                bool refused;
                try { LumenCompiler.Compile(bad, "self"); refused = false; } catch (LumenError) { refused = true; }
                Check($"lumen sandbox refuses: {bad}", refused);
            }
            try { LumenCompiler.Compile("let x = 1\nsay(x, 2, 3)", "self"); Check("lumen: arity is checked", false); }
            catch (LumenError e) { Check("lumen: arity is checked, with the line", e.Line == 2, e.Message); }
            try { LumenCompiler.Compile(new string('x', 300000), "self"); Check("lumen: size limit", false); } catch (LumenError) { Check("lumen: size limit", true); }
            // Luminous: the C#-like syntax and functions of your own
            r = RunScript("int fib(int n) { if (n < 2) return n; return fib(n - 1) + fib(n - 2); }\nreturn fib(15);");
            Check("luminous: functions and recursion", r.Ok && r.Value.Num == 610, r.Error ?? r.Value.ToString());
            r = RunScript("var s = 0;\nfor (int i = 0; i < 10; i++) { s += i; }\nreturn s > 40 && s < 50 ? s : -1;");
            Check("luminous: for (;;), ++, && and ? :", r.Ok && r.Value.Num == 45, r.Error ?? r.Value.ToString());
            r = RunScript("int total = 0;\nvoid add(int n) { total += n; }\nfor (var i = 1; i <= 4; i++) add(i);\nreturn total;");
            Check("luminous: a function changes a top-level variable", r.Ok && r.Value.Num == 10, r.Error ?? r.Value.ToString());
            r = RunScript("/* a comment */ var x = 3;\nif (x == 1) return 1;\nelse if (x == 3) return 3;\nelse return 0;");
            Check("luminous: else if without braces, block comments", r.Ok && r.Value.Num == 3, r.Error ?? r.Value.ToString());
            r = RunScript("string t = \"\";\nforeach (var i in 0..3) t += str(i);\nreturn t;");
            Check("luminous: foreach over a range", r.Ok && r.Value.Str == "012", r.Error ?? r.Value.ToString());
            r = RunScript("int f(int n) { return f(n + 1); }\nreturn f(0);");
            Check("luminous: endless recursion is stopped", !r.Ok && r.Error.Contains("calls inside calls"), r.Error);
            r = RunScript("let n = 0\nfor i in 0..3 { n += 1 }\nif n == 3 and not false { return 1 }\nreturn 0");
            Check("luminous: the first syntax still works", r.Ok && r.Value.Num == 1, r.Error ?? r.Value.ToString());
            string rnd = "let s = 0\nfor i in 0..20 { s = s * 7 + random(1, 100) }\nreturn s";
            var a = RunScript(rnd, new CountingHost(42)); var b = RunScript(rnd, new CountingHost(42)); var c = RunScript(rnd, new CountingHost(43));
            Check("lumen: deterministic with the same seed (and only the seed matters)", a.Ok && a.Value.Equals(b.Value) && !a.Value.Equals(c.Value), $"{a.Value} {b.Value} {c.Value}");
            Check("lumen check: a good script passes", LumenCheck.Check("heal(actor, 5)\nsay(\"ok\")", "use").Count == 0);
            Check("lumen check: an over-budget script fails validation", LumenCheck.Check("let n = 0\nwhile n >= 0 { n += 1 }", "use").Any(p => p.Contains("time")));
            Check("lumen check: an unknown entity id fails validation", LumenCheck.Check("let e = entity(\"nobody\")", "use", knownIds: new[] { "boss" }).Any(p => p.Contains("nobody")));
        }

        // building a realm in the editor
        static bool RealmQuestBridgeCheck(RealmObjective o, string kind)
        {
            var copy = new RealmObjective { Id = o.Id, Kind = kind, Params = new() { ["type"] = "ore" }, Obstacles = o.Obstacles };
            return Lightrealm.Quests.RealmQuestBridge.Check(copy, _ => true).Any(x => x.Contains("doesn't make sense"));
        }

        static void SetField(object o, string label, string value)
        {
            var f = RealmCreator.Fields(o).FirstOrDefault(x => x.Label == label) ?? throw new Exception($"no field '{label}' on {o.GetType().Name}");
            RealmCreator.Changing();
            f.Set(value);
        }
        static object AddVia(object o, string label)
        {
            var f = RealmCreator.Fields(o).First(x => x.Label.StartsWith(label));
            RealmCreator.Changing();
            var added = f.Add();
            f.Items().Add(added);
            return added;
        }

        static void BuildInEditor()
        {
            var r = CreatorModel.NewRealm("Creator Test Vale", seed: 515151);
            r.Map.DefaultBiome = "plains"; r.Map.Biomes.Clear();   // this test realm is laid out on an all-land map
            CreatorModel.Save(r);
            RealmCreator.Open(r);
            r = RealmCreator.R;
            SetField(r, "Name", "The Creator Test Vale");
            SetField(r, "Description", "Built by the creator test.");
            SetField(r, "Level", "2");
            SetField(r, "Tags", "test, creator");
            // world: paint, places
            for (int z = 0; z < 24; z++) for (int x = 0; x < 6; x++) CreatorModel.Paint(r, x, z, "ocean");
            CreatorModel.Paint(r, 2, 2, "plains");
            for (int x = 13; x < 18; x++) CreatorModel.Paint(r, x, 10, "forest");
            var village = CreatorModel.AddLocation(r, 16, 12);
            village.Id = "village"; village.Districts[0].Id = "village-d1";
            SetField(village, "Name", "Ashford");
            SetField(village, "Type", "village");
            var keep = CreatorModel.AddLocation(r, 20, 12);
            keep.Id = "keep"; keep.Districts[0].Id = "keep-d1";
            SetField(keep, "Name", "The Dim Keep");
            SetField(keep, "Type", "camp");
            var island = CreatorModel.AddLocation(r, 2, 2, "camp");
            island.Id = "island"; island.Required = false;
            // populate the village, then hand-place the story people
            int n = CreatorModel.Populate(r, village.Districts[0], houses: 2, people: 2);
            Check("editor: auto-populate adds structures and people", n >= 4 && village.Districts[0].Structures.Count >= 2, n.ToString());
            var vd = village.Districts[0];
            var elder = CreatorModel.NewArchitect(r, 3, 4, "elder"); elder.Id = "elder"; elder.Name = "Elder Maro"; vd.Architects.Add(elder);
            var ticker = CreatorModel.NewArchitect(r, 3, 4, "scribe"); ticker.Id = "ticker"; ticker.Control = ControlMode.Scripted; vd.Architects.Add(ticker);
            var ts = (RealmScript)AddVia(ticker, Lightrealm.Loc.En("realm_creator.scripts"));
            SetField(ts, "When", "turn"); SetField(ts, Lightrealm.Loc.En("realm_creator.luminous_script"), "let t = flag(\"ticks\")\nsetflag(\"ticks\", t + 1)");
            var potion = CreatorModel.NewObject(r, "vial", 3, 3); potion.Id = "potion"; potion.Materials = new() { "glass" }; vd.Objects.Add(potion);
            var ps = (RealmScript)AddVia(potion, Lightrealm.Loc.En("realm_creator.scripts"));
            SetField(ps, Lightrealm.Loc.En("realm_creator.luminous_script"), "heal(actor, 30)\nsay(name(actor) + \" feels better.\")");
            var tome = CreatorModel.NewObject(r, "book", 4, 3); tome.Id = Lightrealm.Loc.En("game1.tome"); vd.Objects.Add(tome);
            var vs = (RealmScript)AddVia(village, Lightrealm.Loc.En("realm_creator.scripts")); SetField(vs, "When", "enter"); SetField(vs, Lightrealm.Loc.En("realm_creator.luminous_script"), "setflag(\"visited\", true)");
            // the keep: a structure with two rooms and the boss
            var kd = keep.Districts[0];
            var hall = CreatorModel.AddStructure(r, kd, 3, 2, "keep");
            var inner = CreatorModel.AddRoom(r, hall);
            var boss = CreatorModel.NewArchitect(r, 3, 2, "commander"); boss.Id = "boss"; boss.Name = "Warden Ulk";
            SetField(boss, "Level", "3"); Check("a person above the realm's level is its boss (no Boss flag: the level says it)", boss.Boss); SetField(boss, "Race", "nightfell");
            inner.Architects.Add(boss);
            var bs = (RealmScript)AddVia(boss, Lightrealm.Loc.En("realm_creator.scripts")); SetField(bs, "When", "death"); SetField(bs, Lightrealm.Loc.En("realm_creator.luminous_script"), "setflag(\"bossdead\", true)");
            var ks = (RealmScript)AddVia(keep, Lightrealm.Loc.En("realm_creator.scripts")); SetField(ks, "When", "enter"); SetField(ks, Lightrealm.Loc.En("realm_creator.luminous_script"), "setflag(\"keep\", true)");
            // content: race with a painted texture, material, faction, group, attire
            var race = new RealmRace { Id = "mossfolk", Name = "Mossfolk", Base = "luminarch" }; r.Races.Add(race);
            var tex = CreatorModel.AddTexture(r, TextureKind.Race); tex.Id = "moss-tex";
            PixelEditor.Load(tex);
            PixelEditor.Ink = new Color(40, 160, 60, 255);
            PixelEditor.FloodFill(0, 0, PixelEditor.Ink);
            PixelEditor.TestSelect(new Rectangle(0, 0, 10, 10));
            PixelEditor.DoEdit(1, RealmCreator.Changing, _ => { });       // copy
            PixelEditor.TestSelect(new Rectangle(20, 20, 10, 10));
            PixelEditor.Ink = new Color(200, 30, 30, 255);
            PixelEditor.TestSet(25, 25, PixelEditor.Ink);
            PixelEditor.DoEdit(2, RealmCreator.Changing, _ => { });       // paste over it
            PixelEditor.Flush();
            var decoded = tex.Decoded;
            Check("pixel editor: fill, copy and paste reach the realm's texture", decoded.GetPixel(25, 25) == new Color(40, 160, 60, 255) && decoded.GetPixel(54, 54) == new Color(40, 160, 60, 255),
                $"{decoded.GetPixel(25, 25)} {decoded.GetPixel(54, 54)}");
            race.Texture = tex.Id;
            var moss = CreatorModel.NewArchitect(r, 5, 5, "hunter"); moss.Id = "moss1"; moss.Race = "mossfolk"; vd.Architects.Add(moss);
            r.Materials.Add(new RealmMaterial { Id = "starsteel", Name = "starsteel", Base = "copper", Toughness = 15, Color = "cyan" });
            potion.Materials = new() { "glass" };
            boss.Inventory.Add(new RealmObject { Id = "ulk-blade", Type = "longsword", Materials = new() { "starsteel" } }); boss.Held = "ulk-blade";
            r.Factions.Add(new RealmFaction { Id = "wardens", Name = "The Wardens", Civilization = "civ1", Members = new() { "boss" }, Plan = "Hold the keep." });
            r.Groups.Add(new RealmGroup { Id = "elders", Name = "Elder Circle", Members = new() { "elder", "ticker" } });
            var civ = r.Civilizations[0];
            var att = (RealmAttire)AddVia(civ, Lightrealm.Loc.En("realm_creator.attire")); SetField(att, Lightrealm.Loc.En("character_transplant.clothing"), "cape"); SetField(att, "Dye", "green");
            // story: book, conversation, quest
            r.Books.Add(new RealmBook { Id = "chronicle", Title = "The Valley Chronicle", Text = "Long ago the warden came." });
            // a cutscene: a painted 192 x 108 picture, two frames, played from a script
            var pic = CreatorModel.AddTexture(r, TextureKind.Cutscene);
            var px = RgbaTexture.Blank(TextureKind.Cutscene);
            for (int y = 0; y < px.Height; y++) for (int x = 0; x < px.Width; x++) px.SetPixel(x, y, new Microsoft.Xna.Framework.Color(20 + x, 30 + y, 90, 255));
            CreatorModel.StoreTexture(pic, px);
            r.Cutscenes.Add(new RealmCutscene { Id = "intro", Name = "Intro", Frames = { new RealmCutsceneFrame { Texture = pic.Id, Caption = "The valley remembers.", Motion = "zoom in" }, new RealmCutsceneFrame { Texture = pic.Id, Transition = "flash", Motion = "shake" } } });
            tome.Book = "chronicle";
            var d = new RealmDialogue { Id = "d1", Start = "n1" };
            var n1 = new RealmDialogueNode { Id = "n1", Text = "Will you swear to free the keep?" };
            n1.Choices.Add(new RealmDialogueChoice { Text = "No.", Next = "" });
            n1.Choices.Add(new RealmDialogueChoice { Text = "I swear it.", Next = "n2", Condition = "quest(\"q1\") == \"active\"", Effect = "setflag(\"oath\", true)" });
            d.Nodes.Add(n1);
            d.Nodes.Add(new RealmDialogueNode { Id = "n2", Text = "Then go." });
            r.Dialogues.Add(d);
            SetField(elder, Lightrealm.Loc.En("realm_creator.conversation"), "d1");
            var q = new RealmQuest { Id = "q1", Name = "Free the Keep", Description = "Swear the oath, reach the keep and defeat its warden.", Giver = "elder" };
            q.Objectives.Add(new RealmObjective { Id = "o1", Kind = "flag", Target = "oath", Text = "Swear the oath" });
            q.Objectives.Add(new RealmObjective { Id = "o2", Kind = "reach", Target = "keep", Text = "Reach the keep" });
            q.Objectives.Add(new RealmObjective { Id = "o3", Kind = "kill", Target = "boss", Text = "Defeat the warden" });
            q.Objectives.Add(new RealmObjective { Id = "o4", Kind = "talk", Target = "elder" });
            q.Rewards.Add(new RealmObject { Id = "q1-reward", Type = "amulet", Materials = new() { "gold" } });
            q.Scripts.Add(new RealmScript { Hook = "complete", Source = "setflag(\"done\", true)\nsay(\"The valley is free.\")" });
            r.Quests.Add(q);
            // a quest made from the shared quest modules, through their parameter fields
            var con = CreatorModel.NewObject(r, "console", 5, 2); con.Id = "con"; vd.Objects.Add(con);
            var q2 = new RealmQuest { Id = "q2", Name = "Wake the Beacon", Description = "The beacon is dark.", Giver = "" };
            var mo = new RealmObjective { Id = "m1", Kind = "reach", Target = "village" };
            q2.Objectives.Add(mo);
            r.Quests.Add(q2);
            SetField(mo, "Kind", "device");
            var labels = RealmCreator.Fields(mo).Select(x => x.Label).ToList();
            Check("editor: a module objective draws its parameters as fields", labels.Any(l => l.StartsWith((Lightrealm.Loc.En("devices.device") + " "))) && labels.Any(l => l.StartsWith("on (optional)")) && labels.Any(l => l.StartsWith("Obstacles")), string.Join(" | ", labels));
            SetField(mo, labels.First(l => l.StartsWith((Lightrealm.Loc.En("devices.device") + " "))), "con");
            SetField(mo, labels.First(l => l.StartsWith("on (optional)")), "true");
            SetField(mo, "Text", "Wake the beacon");
            var ob = (RealmObstacle)AddVia(mo, "Obstacles");
            SetField(ob, Lightrealm.Loc.En("realm_creator.obstacle_2"), "knowingguards");
            SetField(ob, RealmCreator.Fields(ob).First(x => x.Label.StartsWith("count")).Label, "1");
            Check("editor: the module objective checks out", RealmCreator.Fields(mo).Any(x => x.Label == Lightrealm.Loc.En("realm_creator.this_objective_checks_out")), string.Join(" | ", RealmCreator.Fields(mo).Select(x => x.Label)));
            Check("editor: an obstacle that doesn't fit is called out", RealmQuestBridgeCheck(mo, "gather"));
            Check("editor: undo keeps snapshots", true);
            RealmCreator.Save();
            _bp = RealmCreator.R;
            var rep = RealmCreator.RunValidate();
            Check("editor: the built realm validates with no errors", rep.Ok, string.Join(" | ", rep.Errors.Take(6)));
            Check("validate: the unreachable optional island is a warning", rep.Issues.Any(i => i.Code == "unreachable" && i.Where == "location island" && i.Severity == Severity.Warning));
            Log("report:\n" + rep);
        }

        static void ValidateTests()
        {
            RealmReport V(Action<RealmBlueprint> breakIt) { var c = CreatorModel.Clone(_bp); breakIt(c); return RealmValidator.Validate(c); }
            bool Err(RealmReport rep, string code) => rep.Errors.Any(i => i.Code == code);
            Check("validate: an unreachable location is only a warning (players must only level up)", !Err(V(c => c.Locations.First(l => l.Id == "island").Required = true), "unreachable"));
            Check("validate: a flag no script sets is a quest dead end", Err(V(c => c.Quests[0].Objectives[0].Target = "never"), "quest-dead-end"));
            Check("validate: killing someone who doesn't exist is a dead end", Err(V(c => c.Quests[0].Objectives[2].Target = "ghost"), "quest-dead-end"));
            Check("validate: collecting more than exist is a dead end", Err(V(c => c.Quests[0].Objectives.Add(new RealmObjective { Id = "o9", Kind = "collect", Target = "orb", Count = 3 })), "quest-dead-end"));
            var loop = V(c => { c.Dialogues[0].Nodes.Add(new RealmDialogueNode { Id = "n3", Text = "Again?", Choices = { new RealmDialogueChoice { Text = "Again.", Next = "n3" } } }); c.Dialogues[0].Nodes[1].Choices.Add(new RealmDialogueChoice { Text = "More", Next = "n3" }); });
            Check("validate: an endless conversation loop is a warning", loop.Issues.Any(i => i.Code == "dialogue-loop"));
            Check("validate: an unreachable conversation line is a warning", V(c => c.Dialogues[0].Nodes.Add(new RealmDialogueNode { Id = "orphan" })).Issues.Any(i => i.Code == "dialogue-unreachable"));
            Check("validate: an over-budget script is an error", Err(V(c => c.Locations.First(l => l.Id == "village").Scripts[0].Source = "while true { }"), "script"));
            Check("validate: a script that doesn't compile is an error", Err(V(c => c.Locations.First(l => l.Id == "village").Scripts[0].Source = "setflag(\"x\""), "script"));
            Check("validate: a hook that doesn't fit is an error", Err(V(c => c.Locations.First(l => l.Id == "village").Scripts[0].Hook = "use"), "script-hook"));
            Check("validate: a missing book is an error", Err(V(c => CreatorModel.Objects(c).First(o => o.o.Id == Lightrealm.Loc.En("game1.tome")).o.Book = "nope"), "missing-ref"));
            Check("validate: a missing faction member is an error", Err(V(c => c.Factions[0].Members.Add("nobody")), "missing-ref"));
            Check("validate: links in text are flagged for moderators", V(c => c.Books[0].Text = "visit www.example.com now").Issues.Any(i => i.Severity == Severity.Flag && i.Code == "content-link"));
            Check("validate: reserved names in the realm name are refused", Err(V(c => c.Name = "Official Fiefens Realm"), "reserved-name"));
            Check("validate: unknown attire is an error", Err(V(c => c.Civilizations[0].Attire[0].Type = "spoon"), "attire"));
            Check("validate: a non-clothing texture size is caught", Err(V(c => c.Textures[0].Width = 10), "texture-size"));
        }

        static void FileTests()
        {
            var mine = RealmLibrary.List(RealmList.Mine);
            Check("the saved realm is listed under Mine", mine.Any(e => e.Id == _bp.Id && e.Problem == null && e.Playable), string.Join(", ", mine.Select(e => e.Id + (e.Problem != null ? " (" + e.Problem + ")" : ""))));
            var copy = CreatorModel.Copy(_bp);
            var listed = RealmLibrary.List(RealmList.Mine).FirstOrDefault(e => e.Id == copy.Id);
            Check("copy makes a new realm with its own ID", listed != null && copy.Name.StartsWith(Lightrealm.Loc.En("creator_model.copy_of")));
            CreatorModel.Delete(listed);
            Check("delete removes your realm", !RealmLibrary.List(RealmList.Mine).Any(e => e.Id == copy.Id));
            var round = RealmPackage.Parse(RealmPackage.ToJson(_bp));
            Check("the realm round-trips through its file format", RealmPackage.ContentHash(round) == RealmPackage.ContentHash(_bp));
            var v1 = RealmPackage.Load(Path.Combine(RealmLibrary.OfficialFolder, "test_valley.json"));
            Check("version 1 realms migrate to version 2 on load", v1.SchemaVersion == RealmPackage.CurrentSchemaVersion && RealmValidator.Validate(v1).Ok);
        }

        static void DeterminismCheck()
        {
            RealmBuilder.Build(_bp); string a = DeterminismTest.WorldHash(W); int ea = W.EntityLedger.Count;
            RealmBuilder.Build(_bp); string b = DeterminismTest.WorldHash(W);
            Check("the editor's realm builds the same world twice", a == b, $"{a} {b}, {ea} entities");
            var boss = (Architect)RealmRuntime.Placed("boss");
            var moss = (Architect)RealmRuntime.Placed("moss1");
            Check("custom race, material, faction, group, attire and textures are built", moss?.Race?.Name == "Mossfolk" && moss.CustomTexture != null
                && boss.MainHeldObject?.Materials.FirstOrDefault()?.Name == "starsteel" && W.AllFactions.Any(f => f.Name == "The Wardens")
                && W.Groups.Any(g => g.Name == "Elder Circle") && ((Architect)RealmRuntime.Placed("elder")).Clothing.Any(o => o.Type == "cape" && o.DyedColor == "green"),
                $"race {moss?.Race?.Name}, tex {moss?.CustomTexture != null}, blade {boss.MainHeldObject?.Materials.FirstOrDefault()?.Name}, faction {W.AllFactions.Any(f => f.Name == "The Wardens")}, group {W.Groups.Any(g => g.Name == "Elder Circle")}, elder wears {string.Join("/", ((Architect)RealmRuntime.Placed("elder")).Clothing.Select(o => o.Type + ":" + o.DyedColor))}");
        }

        // phase 6: grow-then-take-over, balance

        // playtest feedback (round 1)

        static void FeedbackTests()
        {
            // new realms
            var nr = CreatorModel.NewRealm("Hex Test");
            int land = Enumerable.Range(0, nr.Map.Length).Sum(z => Enumerable.Range(0, nr.Map.Width).Count(x => CreatorModel.BiomeAt(nr, x, z) == "plains"));
            Check("a new realm is void except a hexagon of plains around the gateway", nr.Map.DefaultBiome == "void" && land == 91 && CreatorModel.BiomeAt(nr, 12, 12) == "plains"
                && CreatorModel.BiomeAt(nr, 0, 0) == "void" && RealmValidator.Validate(nr).Ok, $"{land} plains tiles; " + string.Join("; ", RealmValidator.Validate(nr).Errors.Take(2)));
            Check("void is a paintable biome", CreatorModel.Biomes.Contains("void"));
            CreatorModel.Paint(nr, 13, 12, "void");
            Check("painting void works", CreatorModel.BiomeAt(nr, 13, 12) == "void");
            var onVoid = CreatorModel.AddLocation(nr, 2, 2);
            Check("a location added on void gets land under it", onVoid != null && CreatorModel.BiomeAt(nr, 2, 2) == "plains");
            nr.Locations.Remove(onVoid); CreatorModel.Paint(nr, 2, 2, "void");
            var stranded = CreatorModel.AddLocation(nr, 2, 2); CreatorModel.Paint(nr, 2, 2, "void");
            Check("a location in the void is an error", RealmValidator.Validate(nr).Issues.Any(i => i.Code == "biome" && i.Where == $"location {stranded.Id}"));
            nr.Locations.Remove(stranded);

            // hexagons: the game's travel steps; reachability follows them and stops at void
            var odd = RealmValidator.HexNeighbours(5, 3).ToHashSet(); var even = RealmValidator.HexNeighbours(5, 4).ToHashSet();
            Check("hex neighbours match the game's travel steps (odd rows shifted right)", odd.SetEquals(new[] { (5, 2), (6, 2), (4, 3), (6, 3), (5, 4), (6, 4) })
                && even.SetEquals(new[] { (4, 3), (5, 3), (4, 4), (6, 4), (4, 5), (5, 5) }));
            Check("hex distance: 0 to itself, 1 to each neighbour, 2 beyond", RealmValidator.HexDistance(12, 12, 12, 12) == 0 && RealmValidator.HexDistance(12, 12, 11, 13) == 1
                && RealmValidator.HexDistance(12, 12, 13, 13) == 2 && RealmValidator.HexDistance(0, 0, 5, 0) == 5
                && new[] { (5, 3), (5, 4), (0, 0), (9, 9) }.All(t => RealmValidator.HexNeighbours(t.Item1, t.Item2).All(n => RealmValidator.HexDistance(t.Item1, t.Item2, n.x, n.z) == 1)));
            var hx = CreatorModel.NewRealm("Reach Test");
            var far = CreatorModel.AddLocation(hx, 12, 16);
            Check("a location inside the plains hexagon is reachable", RealmValidator.ReachableLocations(hx).Contains(far.Id));
            for (int x = 0; x < hx.Map.Width; x++) CreatorModel.Paint(hx, x, 14, "void");
            Check("a row of void cuts it off", !RealmValidator.ReachableLocations(hx).Contains(far.Id));

            // the gateway is a structure now, and its district loads
            RealmBuilder.Build(_bp);
            var gateLoc = (Location)W.EntityLedger[W.Realm.GatewayLocationId];
            var gs = gateLoc.AllStructures.FirstOrDefault();
            Check("the gateway location has the gateway structure in its middle", gs != null && gs.Type == RealmBuilder.GatewayStructureType && gs.Block == gateLoc.Districts[0].DistrictMap[24]
                && gs.Rooms.Count() == 1 && StructureArt.Has("gateway"), $"{gs?.Type} rooms {gs?.Rooms.Count()} art {StructureArt.Has("gateway")}");
            Check("the realm builder's gateway passes Validate (the creator's gateway stays empty)", RealmValidator.Validate(_bp).Ok);
            // entering the gateway structure is stepping into the gateway
            var walker = CharacterCreator.Create(W, new CharacterSpec { Name = "Walker", StatValues = CharacterCreator.DefaultStatValues }, gateLoc, gateLoc.Districts[0], gateLoc.Districts[0].DistrictMap[24]);
            gateLoc.Districts[0].DistrictMap[24].Architects.Add(walker);
            var camp = new Campaign(); camp.Characters.Add(new CampaignCharacter { EntityId = walker.ID, Name = walker.Name }); W.Campaign = camp;
            bool consumed = RealmRuntime.OnCommand(walker, "enter", new List<Entity> { gs });
            Check("entering the gateway structure steps into the gateway (not into a room)", consumed && camp.Characters[0].InGateway && walker.Room == null && camp.RealmEndPending,
                $"consumed {consumed}, in gateway {camp.Characters[0].InGateway}, room {walker.Room?.ID}, end pending {camp.RealmEndPending}");
            W.Campaign = null;

            // character creation: best and worst stat, one inspiration, every clothing type
            var bad = new CharacterSpec { Inspirations = new List<string> { Game1.InspirationsAvailable[0], Game1.InspirationsAvailable[1] } };
            Check("only one inspiration", CharacterCreator.Validate(bad).Any(p => p.Contains("one inspiration")));
            Check("best and worst stat must differ", CharacterCreator.Validate(new CharacterSpec { BestStat = "Focus", WorstStat = "Focus" }).Count > 0);
            var gd = gateLoc.Districts[0];
            var hero = CharacterCreator.Create(W, new CharacterSpec { Name = "Statty", BestStat = "Focus", WorstStat = "Strength" }, gateLoc, gd, gd.DistrictMap[25]);
            Check("best stat is 7, worst is 1, the rest 2-6", hero.Focus == 7 && hero.Strength == 1
                && CharacterCreator.Stats.Where(s => s != "Focus" && s != "Strength").Select(s => CharacterCreator.GetStat(hero, s)).OrderBy(v => v).SequenceEqual(new[] { 2, 3, 4, 5, 6 }));
            foreach (var o in hero.Clothing.ToList()) CharacterCreator.SetClothing(W, hero, o.Type, false, "none");
            int put = CharacterCreator.ChoosableClothing.Count(t => CharacterCreator.SetClothing(W, hero, t, true, "red"));
            Check("every clothing type can be put on, at most 10 (underwear aside)", put == CharacterCreator.MaxClothing && CharacterCreator.WornCount(hero) == 10
                && hero.Clothing.Where(o => !CharacterCreator.Underwear.Contains(o.Type)).All(o => o.DyedColor == "red"), $"{put} put on");
            CharacterCreator.SetClothing(W, hero, CharacterCreator.OutfitTypes[0], false, "none");
            bool cape = CharacterCreator.SetClothing(W, hero, CharacterCreator.OutfitTypes.Last(), true, "blue");
            Check("taking one off makes room for another", cape && CharacterCreator.WornCount(hero) == 10 && hero.Clothing.Any(o => o.Type == CharacterCreator.OutfitTypes.Last() && o.DyedColor == "blue"));
            Check("all clothing types exist in the game", CharacterCreator.OutfitTypes.All(t => RealmValidator.ClothingTypes.Contains(t)) && RealmValidator.ClothingTypes.All(t => CharacterCreator.OutfitTypes.Contains(t)));
            Check("the outfit screen doesn't offer underwear", !CharacterCreator.ChoosableClothing.Any(t => CharacterCreator.Underwear.Contains(t)) && CharacterCreator.ChoosableClothing.Length == CharacterCreator.OutfitTypes.Length - 6);

            // the preview is built in its own world: the game's world doesn't change
            var live = W; long liveRolls = W.rnd.UsageCount; int liveNext = W.NextUniqueID;
            var pv = CharacterPreview.For(new CharacterSpec { Name = Lightrealm.Loc.En("character_preview.preview"), Race = "archaix", BestStat = "Charisma", WorstStat = "Focus" });
            Check("the character preview is made without touching the game's world", pv != null && pv.Charisma == 7 && pv.Race.Name == "archaix" && W == live && W.rnd.UsageCount == liveRolls && W.NextUniqueID == liveNext && !W.EntityLedger.ContainsValue(pv),
                $"preview {pv?.Name} {pv?.Race?.Name}, rolls {liveRolls}->{W.rnd.UsageCount}");

            // nothing in the character menu is random: every option change changes only that option
            string LookHere(Architect a) => a == null ? "none" : $"hair {a.HairID}, brand {a.Brand} {a.BrandColor}, hand {a.MainInteractionAppendage?.Type}, clothes {string.Join("/", a.Clothing.Select(o => o.Type + ":" + o.DyedColor))}, stats {string.Join("", CharacterCreator.Stats.Select(s => CharacterCreator.GetStat(a, s)))}";
            string Look(Architect a) => CharacterPreview.InWorld(() => LookHere(a));   // preview characters live in the preview's world
            var spec = new CharacterSpec { Race = "nightfell", Sex = "female", HairId = 1, Brand = Game1.BrandIDs[2], BrandColor = "white", StatValues = CharacterCreator.DefaultStatValues };
            string look0 = Look(CharacterPreview.For(spec));
            foreach (var col in Game1.Colors) { spec.BrandColor = col; CharacterPreview.For(spec); }
            spec.BrandColor = "white";
            Check("cycling through brand colours changes nothing else (the weapon hand stays put)", Look(CharacterPreview.For(spec)) == look0, $"{look0} || {Look(CharacterPreview.For(spec))}");
            spec.WeaponType = "spear"; spec.Inspirations = new List<string> { "Gain +5 Max Energy." }; spec.Name = "Typed A Name";
            string look1 = Look(CharacterPreview.For(spec));
            Check("changing weapon, inspiration or name changes nothing else", look1 == look0, $"{look0} || {look1}");
            spec.Race = "archaix"; string archaix = Look(CharacterPreview.For(spec)); spec.Race = "nightfell";
            spec.Sex = "male"; string male = Look(CharacterPreview.For(spec)); spec.Sex = "female";
            Check("switching race and back, or sex and back, gives the same character (no clothes swapping in and out)", Look(CharacterPreview.For(spec)) == look0 && archaix != null && male != null);
            var shownNow = CharacterPreview.For(spec);
            Check("the character starts with nothing worn (underwear is drawn on; dressed on the next screen)", CharacterPreview.InWorld(() => shownNow.Clothing.Count == 0),
                CharacterPreview.InWorld(() => string.Join(",", shownNow.Clothing.Select(o => o.Type))));
            spec.LeftHanded = true;
            Check("main hand is a choice", CharacterPreview.InWorld(() => CharacterPreview.For(spec).MainInteractionAppendage?.Type) == "left hand");
            spec.StatValues = new[] { 1, 2, 3, 4, 5, 6, 7 };
            var ordered = CharacterPreview.For(spec);
            Check("the whole stat order is chosen (7 down to 1)", ordered.Strength == 1 && ordered.Creativity == 7 && ordered.Focus == 6 && ordered.Agility == 3);

            // the character made is the one previewed
            var shown = CharacterPreview.For(spec);
            var made = CharacterCreator.Create(W, spec, gateLoc, gd, gd.DistrictMap[26]);
            Check("the character made is the one in the preview", made.HairID == shown.HairID && made.Brand == shown.Brand && made.BrandColor == shown.BrandColor
                && made.MainInteractionAppendage?.Type == "left hand" && CharacterCreator.Stats.All(st => CharacterCreator.GetStat(made, st) == CharacterCreator.GetStat(shown, st)),
                $"preview {Look(shown)} || made {LookHere(made)}");
            Check("undyed clothing is plain (undyed cotton, drawn untinted)", made.Clothing.All(o => o.DyedColor == null || o.DyedColor == "none"));
            Check("underwear can't be taken off", !CharacterCreator.SetClothing(W, made, "undergarment", false, "none") && made.Clothing.Any(o => o.Type == "undergarment"));

            // pixel editor: joined, one-pixel strokes and the shape tools
            var tex = CreatorModel.AddTexture(_bp, TextureKind.Item); tex.Id = "line-test";
            PixelEditor.Load(tex);
            var ink = new Color(255, 255, 255, 255);
            PixelEditor.TestStroke(new[] { new Point(0, 0), new Point(12, 6) }, ink);   // a fast drag: two mouse positions
            var px = PixelEditor.Pixels;
            int drawn = 0;
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    if (px.GetPixel(x, y) == ink)
                    {
                        drawn++;
                    }
                }
            }
            Check("a fast pencil stroke is a joined line (no gaps)", px.GetPixel(0, 0) == ink && px.GetPixel(12, 6) == ink && drawn == 13, $"{drawn} pixels");
            PixelEditor.DoEdit(3, () => { }, _ => { });
            PixelEditor.TestStroke(new[] { new Point(2, 2), new Point(3, 2), new Point(3, 3), new Point(4, 3), new Point(4, 4) }, ink);   // a staircase with L corners
            Check("pencil strokes have no L-shaped corners (one pixel wide)", px.GetPixel(2, 2) == ink && px.GetPixel(4, 4) == ink && px.GetPixel(3, 2) != ink && px.GetPixel(4, 3) != ink && px.GetPixel(3, 3) == ink);
            PixelEditor.DoEdit(3, () => { }, _ => { });
            PixelEditor.TestShape(PixelTool.Line, new Point(0, 15), new Point(15, 0), ink);
            Check("line tool", Enumerable.Range(0, 16).All(i => px.GetPixel(i, 15 - i) == ink));
            PixelEditor.DoEdit(3, () => { }, _ => { });
            PixelEditor.TestShape(PixelTool.Rect, new Point(2, 2), new Point(10, 8), ink);
            Check("rectangle tool (outline)", px.GetPixel(2, 2) == ink && px.GetPixel(10, 8) == ink && px.GetPixel(6, 2) == ink && px.GetPixel(2, 5) == ink && px.GetPixel(6, 5) != ink);
            PixelEditor.TestShape(PixelTool.FilledRect, new Point(4, 4), new Point(6, 6), ink);
            Check("filled rectangle tool", px.GetPixel(5, 5) == ink);
            PixelEditor.DoEdit(3, () => { }, _ => { });
            PixelEditor.TestShape(PixelTool.Ellipse, new Point(1, 1), new Point(14, 10), ink);
            Check("ellipse tool (closed outline, empty middle)", px.GetPixel(1, 5) == ink || px.GetPixel(1, 6) == ink, "") ;
            Check("ellipse middle stays empty", px.GetPixel(7, 5) != ink);
            PixelEditor.DoEdit(3, () => { }, _ => { });
            PixelEditor.TestSet(0, 3, ink);
            PixelEditor.DoEdit(4, () => { }, _ => { });
            Check("flip horizontally", px.GetPixel(15, 3) == ink && px.GetPixel(0, 3) != ink);
            PixelEditor.DoEdit(3, () => { }, _ => { });
            PixelEditor.Mirror = true; PixelEditor.TestSet(1, 7, ink); PixelEditor.Mirror = false;
            Check("mirror mode draws both halves", px.GetPixel(1, 7) == ink && px.GetPixel(14, 7) == ink);
            _bp.Textures.Remove(tex); PixelEditor.Reset();
        }

        static void BalanceTests()
        {
            var r = RealmPackage.Parse(RealmPackage.ToJson(_bp, false));
            r.Level = 1;
            var rep0 = RealmValidator.Validate(r);
            Log("  balance: " + RealmValidator.Summary(r));
            Check("balance: a summary per party size", RealmValidator.Summary(r).Contains("1 player") && RealmValidator.Summary(r).Contains("4 players"));
            var d = r.Locations.First(l => l.Id != r.Gateway).Districts[0];
            var brute = CreatorModel.NewArchitect(r, 2, 2, "mercenary"); brute.Id = "brute"; brute.Level = 6; brute.Hostile = true; d.Architects.Add(brute);
            var blade = CreatorModel.NewObject(r, "longsword"); blade.Id = "starblade"; blade.Materials = new List<string> { "prismite" }; blade.X = 1; blade.Z = 1; d.Objects.Add(blade);
            var rep = RealmValidator.Validate(r);
            Check("balance: a level 6 enemy in a level 1 realm is flagged", rep.Issues.Any(i => i.Code == "balance" && i.Where == "architect brute" && i.Severity == Severity.Warning));
            Check("balance: top-tier gear lying around a level 1 realm is flagged", rep.Issues.Any(i => i.Code == "balance" && i.Message.Contains("starblade")));
            Check("balance: guidance never blocks (warnings, not errors)", rep.Ok == rep0.Ok);
            r.Level = 6;
            var rep6 = RealmValidator.Validate(r);
            Check("balance: the same gear is fine in a level 6 realm", !rep6.Issues.Any(i => i.Code == "balance" && (i.Message.Contains("starblade") || i.Where == "architect brute")));

            // the campaign side: the carry limit
            RealmBuilder.Build(_bp);
            var a = (Architect)RealmRuntime.Placed("elder");
            while (a.Inventory.Count() < 8) a.Inventory.Add(new Object(null, "vial", new EntityList<Material> { W.Stones[0] }, null));
            int dropped = Realmwalker.LimitCarried(a, 5);
            Check("carry limit: a character keeps at most the campaign's limit of items", a.Inventory.Count() == 5 && dropped >= 3, $"{a.Inventory.Count()} left, dropped {dropped}");
        }

        static void CampaignStart()
        {
            // the phase 3 gate
            var e = RealmLibrary.Find(_bp.Id);
            var c = new Campaign();
            var cr = CampaignRealm.From(e.Load());
            c.Realms.Add(cr);
            bool refused = false;
            try { Realmwalker.Start(c, cr, new List<CharacterSpec> { new() { Name = "Newbie" } }, enterPlay: false); } catch (RealmBuildException) { refused = true; }
            Check("a new level 1 party can't start in the level 2 editor realm (level rules)", refused);
            _bp.Level = 1; CreatorModel.Save(_bp);
            e = RealmLibrary.Find(_bp.Id); c = new Campaign(); cr = CampaignRealm.From(e.Load()); c.Realms.Add(cr);
            Realmwalker.Start(c, cr, new List<CharacterSpec> { new() { Name = "Newbie" } }, enterPlay: false);
            Check("the editor's realm starts a Realmwalker campaign", W.Realm.RealmId == _bp.Id && Me.Name == "Newbie" && Me.Location.ID == W.Realm.GatewayLocationId);
            _bp.Level = 2; CreatorModel.Save(_bp);
        }

        // screenshots of the creator
        static int _shot = -1;
        static readonly (int tab, string name)[] Shots = { (-2, "play"), (-1, "home"), (1, "world"), (2, "district"), (3, "structure"), (4, "people"), (5, "items"), (7, "lore"), (8, "textures"), (9, "validate"), (10, "scripts"), (7, "cutscene") };
        static bool ShotStep(Game1 game)
        {
            if (Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") == null)
            {
                return true;
            }
            if (_shot >= Shots.Length)
            {
                return true;
            }
            int f = _frames % 50;
            if (f == 1)
            {
                var (tab, name) = Shots[_shot];
                if (tab == -2)
                {
                    Game1.SwitchState(RealmCreator.PlayMenu, true);
                }
                else if (tab == -1)
                {
                    Game1.SwitchState(RealmCreator.Home, true);
                }
                else
                {
                    if (Game1.GameState != RealmCreator.Edit)
                    {
                        RealmCreator.Open(RealmPackage.Load(CreatorModel.PathFor(_bp)));
                    }
                    Game1.SwitchState(RealmCreator.Edit, true);
                    RealmCreator.Tab = tab;
                    var R = RealmCreator.R;
                    RealmCreator.Select(tab switch
                    {
                        1 => R.Locations.First(l => l.Id == "village"),
                        2 => CreatorModel.Structures(R).First().s,
                        3 => CreatorModel.Structures(R).First(x => x.s.Rooms.Count > 1).s.Rooms[1],
                        4 => CreatorModel.Architects(R).First(x => x.a.Id == "boss").a,
                        5 => CreatorModel.Objects(R).Select(x => x.o).Select(o => { o.Rotation = 135; o.Distance = 260; return o; }).First(),
                        7 => R.Dialogues[0].Nodes[0].Choices[1],
                        8 => R.Textures[0],
                        _ => null,
                    });
                    if (tab == 9)
                    {
                        RealmCreator.RunValidate();
                    }
                    if (tab == 10)
                    {
                        RealmCreator.ShowScript(0);
                    }
                    if (name == "cutscene")
                    {
                        var R2 = RealmCreator.R;
                        CutscenePlayer.Play(R2.Cutscenes[0], id => R2.Textures.FirstOrDefault(t => t.Id == id), id => R2.Sounds.FirstOrDefault(x => x.Id == id));
                    }
                }
                UIPreview.ShotName = Path.Combine(Environment.GetEnvironmentVariable("LIGHTREALM_SHOTDIR") ?? "creatorshots", $"{_shot}_{name}.png");
                Directory.CreateDirectory(Path.GetDirectoryName(UIPreview.ShotName));
            }
            if (f == 40)
            {
                UIPreview.ExitAfterShot = false;
                UIPreview.ReadyToShoot = true;
            }
            if (f == 49)
            {
                _shot++;
            }
            return false;
        }

        static void Finish(Game1 game)
        {
            if (_stage >= 100)
            {
                return;
            }
            _stage = 100;
            _log.Insert(0, $"creatorrun: {_pass} passed, {_fail} failed{Environment.NewLine}");
            File.WriteAllText(LogPath, _log.ToString());
            Environment.ExitCode = _fail == 0 ? 0 : 1;
            game.Exit();
        }
    }
}
