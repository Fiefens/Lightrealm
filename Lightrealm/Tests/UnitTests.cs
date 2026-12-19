using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        enum Phase { Start, WaitWorld, Travel, Run, Done }
        static Phase _phase = Phase.Start;
        static int _frames;
        static Location _town;
        static readonly List<(string name, string result, string detail)> _results = new();
        static readonly StringBuilder _log = new();
        static readonly Random _r = new Random(4242);

        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;

        // driver
        public static void Tick(Game1 game)
        {
            if (_inFrames)
            {
                return; // a test is running real frames of the game
            }
            _game = game;
            _frames++;
            switch (_phase)
            {
                case Phase.Start:
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }   // off-screen: nothing to look at
                    StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"unit tests, last test {(_results.Count > 0 ? _results[^1].name : "(none)")}");
                    Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 60;
                    if (Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") is { Length: > 0 } seed)
                    {
                        Game1.SeedPrompt = seed; // a fixed world (e.g. one from a crash report)
                    }
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    _phase = Phase.WaitWorld;
                    return;

                case Phase.WaitWorld:
                    if (Game1.GameState == "choosegamemode" && W != null)
                    {
                        BecomeAdventurer();
                        _phase = Phase.Travel;
                        _frames = 0;
                    }
                    return;

                case Phase.Travel:
                    if (Game1.GameState == "travelmenu")
                    {
                        _town ??= W.AllLocations.FirstOrDefault(l => (l.Type == "town" || l.Type == "city") && l.Region != null && l.Districts.Count > 0)
                                  ?? W.AllLocations.First(l => l.Region != null && l.Districts.Count > 0);
                        var p = W.GamePlayerAssociation.ActiveParty;
                        p.MapCursorX = _town.Region.X; p.MapCursorZ = _town.Region.Z; p.MapCursorDistrict = 0;
                        if (_frames % 30 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Enter);
                        }
                    }
                    else if (Game1.GameState == "exposition")
                    {
                        if (_frames % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                    }
                    else if (Game1.GameState == "partyturn" && Me?.Block != null && Me.Room == null && Me.Structure == null)
                    {
                        _phase = Phase.Run;
                    }
                    else if (_frames % 40 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    if (_frames > 6000)
                    {
                        Record("setup: reach a town", "FAIL", $"stuck in state {Game1.GameState}");
                        Finish(game);
                    }
                    return;

                case Phase.Run:
                    if (Environment.GetEnvironmentVariable("LIGHTREALM_UITEST") == "roundshots")
                    {
                        RoundShots(game);
                        return;
                    }
                    RunAll();
                    Finish(game);
                    return;
            }
        }

        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "unit_tests.txt";

        static void BecomeAdventurer()
        {
            var chosen = W.AllHistoricalArchitects.First(a => a.IsAlive && a.Location != null && W.HumanoidRaces.Contains(a.Race));
            Game1.TheChosenOne = chosen;
            chosen.PopulateSelf(true);
            W.GamePlayerAssociation = new Association(new EntityList<Architect>() { chosen }, "adventurer", chosen, chosen.Location, true);
            Game1.MostRecentPartyTurnArchitect = chosen;
            W.GamePlayerAssociation.Associates.Add(chosen);
            if (chosen.District != null)
            {
                chosen.District.DistrictArchitects.Remove(chosen);
            }
            if (chosen.Group != null)
            {
                chosen.Group.Architects.Remove(chosen);
            }
            chosen.Group = W.GamePlayerAssociation.ActiveParty;
            chosen.Level = 1;
            W.GameMode = "chronicle";
            Game1.UpdateTravelButtons();
            Game1.SwitchState("travelmenu", false);
        }

        static void Finish(Game1 game)
        {
            _phase = Phase.Done;
            int pass = _results.Count(r => r.result == "PASS"), fail = _results.Count(r => r.result == "FAIL"), skip = _results.Count(r => r.result == "SKIP");
            var sb = new StringBuilder();
            sb.AppendLine($"UNIT TESTS: {pass} passed, {fail} failed, {skip} skipped ({_results.Count} total). World '{W?.Name}', seed {W?.Seed}, age {W?.MaxAge}.");
            sb.AppendLine();
            foreach (var (name, result, detail) in _results.OrderBy(r => r.result == "FAIL" ? 0 : r.result == "SKIP" ? 2 : 1))
                sb.AppendLine($"[{result}] {name}{(string.IsNullOrEmpty(detail) ? "" : "  --  " + detail)}");
            sb.AppendLine();
            sb.AppendLine("---- what the game said during each test ----");
            sb.Append(_log);
            File.WriteAllText(LogPath, sb.ToString());
            game.Exit();
        }

        // test plumbing
        class Check : Exception { public Check(string m) : base(m) { } }
        class Skip : Exception { public Skip(string m) : base(m) { } }

        static void Expect(bool ok, string what)
        {
            if (!ok)
            {
                throw new Check(what);
            }
        }
        static void Need(bool ok, string why)
        {
            if (!ok)
            {
                throw new Skip(why);
            }
        }

        static void Record(string name, string result, string detail) => _results.Add((name, result, detail));

        static readonly string Only = Environment.GetEnvironmentVariable("LIGHTREALM_UT_ONLY");
        static void Test(string name, Action body)
        {
            if (!string.IsNullOrEmpty(Only) && name.IndexOf(Only, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }
            ResetState();
            int ann = Game1.Announcements.Count;
            string result = "PASS", detail = "";
            try { body(); }
            catch (Check c) { result = "FAIL"; detail = c.Message; }
            catch (Skip s) { result = "SKIP"; detail = s.Message; }
            catch (Exception ex) { result = "FAIL"; detail = $"threw {ex.GetType().Name}: {ex.Message} @ {Where(ex)}"; }
            // anything this test left pointing at deleted entities
            try
            {
                var leaks = StressCommon.ScanLedger(name);
                if (leaks.Count > 0 && result != "FAIL")
                {
                    result = "FAIL";
                    detail = "left dangling references: " + string.Join(" | ", leaks.Take(3));
                }
            }
            catch (Exception ex)
            {
                if (result != "FAIL")
                {
                    result = "FAIL";
                    detail = "ledger scan threw " + ex.GetType().Name;
                }
            }
            var said = Game1.Announcements.Skip(ann).Select(a => a.Data).Where(t => !string.IsNullOrWhiteSpace(t)).Take(4).ToList();
            _log.AppendLine($"{name}: {(said.Count == 0 ? "(silent)" : string.Join(" | ", said.Select(s => s.Length > 150 ? s.Substring(0, 150) + "..." : s)))}");
            Record(name, result, detail);
        }

        static string Where(Exception ex)
        {
            // first frame that isn't one of the generic helpers, so the report names the real caller
            var lines = (ex.StackTrace ?? "").Split('\n').Where(l => l.Contains(".cs:line")).ToList();
            var caller = lines.FirstOrDefault(l => !l.Contains("EntityList.cs") && !l.Contains("SerializableRandom.cs")) ?? lines.FirstOrDefault() ?? "";
            int i = caller.IndexOf(" in ");
            if (i < 0)
            {
                return caller.Trim();
            }
            string method = caller.Substring(0, i).Trim();
            if (method.StartsWith("at "))
            {
                method = method.Substring(3);
            }
            string file = Path.GetFileName(caller.Substring(i + 4).Split(new[] { ":line " }, StringSplitOptions.None)[0]);
            string lineNo = caller.Split(new[] { ":line " }, StringSplitOptions.None).Last().Trim();
            return $"{method} ({file}:{lineNo})";
        }

        static void ResetState()
        {
            Game1.GameState = "partyturn";
            Game1.StateToSwitchTo = "";
            Game1.CommandBuilderStage = "none";
            Game1.InInventory = false;
            if (Me != null)
            {
                Me.Crafting = false;
            }
        }

        static List<string> Run(string cmd, params Entity[] subjects)
        {
            int ann = Game1.Announcements.Count;
            Me.LastCommand = cmd;
            Me.LastEntities = new List<Entity>(subjects);
            CommandProcessor.RunCommand(Me, cmd, subjects.ToList(), Game1.LoadedArchitects, W, Game1.r, cmd.Replace('_', ' '));
            ResetState();
            return Game1.Announcements.Skip(ann).Select(a => a.Data ?? "").ToList();
        }

        static List<Entity> Candidates(string subjectType, Entity parent = null)
        {
            Game1.AllSubjects = Game1.CollectAllSubjects(Me, "none");
            Game1.RelevantEntities.Clear();
            Game1.SetUpRelevantEntities(subjectType, parent);
            return Game1.RelevantEntities.Where(e => e != null).Distinct().ToList();
        }

        static Object Item(string type, Material m = null)
        {
            var o = new Object(null, type, new EntityList<Material>() { m ?? W.Stones[0] }, null);
            Me.Inventory.Add(o);
            return o;
        }

        // quest helpers
        static bool InLedger(int id) => W.EntityLedger.ContainsKey(id) || Game1.TemporaryEntityLedger.ContainsKey(id);
        static bool Alive(Entity e) => e != null && InLedger(e.ID);

        // everything that should be true of a quest that is live in the world
        static List<string> QuestProblems(Quest q)
        {
            var p = new List<string>();
            if (q.Objectives._entityIds.Any(id => !InLedger(id)))
            {
                p.Add("holds a deleted objective");
            }
            var os = q.Objectives._entityIds.Where(InLedger).Select(id => (Objective)W.EntityLedger[id]).ToList();
            if (os.Count != 2)
            {
                p.Add($"has {os.Count} objectives");
            }
            for (int i = 0; i < os.Count; i++)
            {
                var o = os[i];
                if (o.ParentQuest != q)
                {
                    p.Add("objective's parent isn't its quest");
                }
                if (o.Hook == null)
                {
                    p.Add("hook is null");
                }
                else if (!Alive(o.Hook))
                {
                    p.Add("hook was deleted");
                }
                else if (o.Hook.HookedObjective != o)
                {
                    p.Add("hook doesn't point back at its objective");
                }
                if (o.ObjectiveLocation == null || !Alive(o.ObjectiveLocation))
                {
                    p.Add("objective location missing");
                }
                else if (!o.ObjectiveLocation.Objectives._entityIds.Contains(o.ID))
                {
                    p.Add("objective not listed at its location");
                }
                if (o.InflictUponEntityX != null && !Alive(o.InflictUponEntityX))
                {
                    p.Add($"'{o.ActualTask}' target was deleted");
                }
                if (o.InflictUponEntityY != null && !Alive(o.InflictUponEntityY))
                {
                    p.Add($"'{o.ActualTask}' second target was deleted");
                }
                if (!Alive(o.AppearingEntity))
                {
                    p.Add("the entity that appears after the objective is missing");
                }
            }
            if (os.Count == 2 && os[0].NextObjective != os[1])
            {
                p.Add("objectives aren't linked");
            }
            if (os.Count > 0 && !os.Any(o => o.IsActiveObjective || o.MarkedAsComplete))
            {
                p.Add("no objective is active");
            }
            if (!Alive(q.FragmentReward))
            {
                p.Add("reward crystal missing");
            }
            else if (q.LocationOfFragmentReward == null || !q.LocationOfFragmentReward.BuriedObjects._entityIds.Contains(q.FragmentReward.ID))
            {
                p.Add("reward isn't buried where the quest says");
            }
            return p;
        }

        static string Tally(IEnumerable<string> problems) =>
            string.Join("; ", problems.GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}"));

        static List<Quest> Plans() => W.AllQuests._entityIds.Where(InLedger).Select(id => (Quest)W.EntityLedger[id]).ToList().Where(q => q.Plan != null && !q.Dissolved).ToList();

        // everything that should be true of a quest made by the generator
        static List<string> PlanProblems(Quest q)
        {
            var p = new List<string>();
            var plan = q.Plan;
            if (plan.Steps.Count == 0)
            {
                p.Add("no steps");
                return p;
            }
            if (plan.HookModule == "document")
            {
                if (!(Quests.QuestLocate.Live(plan.HookId) is Object doc) || doc.AssociatedQuest != q)
                {
                    p.Add("the note doesn't point at its quest");
                }
            }
            else if (!(Quests.QuestLocate.Live(plan.HookId) is Architect h) || !h.IsAlive)
            {
                p.Add("hook isn't a living person");
            }
            else if (h.AssociatedQuest != q)
            {
                p.Add("hook doesn't point at its quest");
            }
            foreach (var st in plan.Steps)
            {
                var m = Quests.QuestModules.Objective(st.Objective);
                if (m == null)
                {
                    p.Add($"unknown objective {st.Objective}");
                    continue;
                }
                if (st.Ents.Values.Any(id => Quests.QuestLocate.Live(id) == null))
                {
                    p.Add($"{st.Objective}: refers to something deleted");
                }
                if (string.IsNullOrEmpty(st.Journal))
                {
                    p.Add($"{st.Objective}: no journal line");
                }
                if (string.IsNullOrEmpty(st.Say))
                {
                    p.Add($"{st.Objective}: nobody says it");
                }
                if (m.Place(Quests.StepCtx.For(q, st)) == null && st.Objective != "gather")
                {
                    p.Add($"{st.Objective}: no place to go"); // (gathering is out in the wild: a marked tile)
                }
                foreach (var o in st.Obstacles)
                    if (Quests.QuestModules.Obstacle(o.Module)?.Fits(st.GuardedAs, Quests.StepCtx.For(q, st)) != true)
                    {
                        p.Add($"{o.Module} doesn't fit {st.GuardedAs}");
                    }
            }
            var first = Quests.QuestModules.Objective(plan.Steps[0].Objective)?.Validate(Quests.StepCtx.For(q, plan.Steps[0]));
            if (first != null)
            {
                p.Add("first step can't be done: " + first);
            }
            if (plan.Steps.Skip(1).Any(st => st.Link == ""))
            {
                p.Add("a later step has no connection");
            }
            return p;
        }

        static void Destroy(Entity e)
        {
            var owners = W.EntityLedger.Values.Where(x => x != null).Cast<object>().Append(W).ToList();
            foreach (var owner in owners)
                for (var t = owner.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    foreach (var fi in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                    {
                        if (fi.FieldType.GetField("_entityIds") == null)
                        {
                            continue;
                        }
                        var list = fi.GetValue(owner);
                        var ids = list?.GetType().GetField("_entityIds")?.GetValue(list);
                        if (ids is List<int> li)
                        {
                            li.RemoveAll(id => id == e.ID);
                        }
                        else if (ids is HashSet<int> hs)
                        {
                            hs.Remove(e.ID);
                        }
                    }
            e.Delete();
        }

        static List<string> DissolveProblems(Quest q, List<Entity> hooks)
        {
            var p = new List<string>();
            if (W.AllQuests._entityIds.Contains(q.ID))
            {
                p.Add("quest still listed in the world");
            }
            if (Alive(q.FragmentReward) && q.LocationOfFragmentReward?.BuriedObjects._entityIds.Contains(q.FragmentReward.ID) == true)
            {
                p.Add("reward crystal still buried");
            }
            var party = W.GamePlayerAssociation?.ActiveParty;
            if (party != null)
            {
                if (party.ActiveObjectives._entityIds.Any(id => !InLedger(id)))
                {
                    p.Add("the party still follows a deleted objective");
                }
                if (party.Intrigue.Any(t => t.AttachedQuest == q))
                {
                    p.Add("intrigue still mentions the quest");
                }
            }
            foreach (var l in W.AllLocations)
                if (l.Objectives._entityIds.Any(id => !InLedger(id)))
                {
                    p.Add($"a {l.Type} still lists a deleted objective");
                    break;
                }
            var objHooks = hooks.Where(h => h is Object).Select(h => h.ID).Distinct().ToList();
            var held = StressCommon.HoldersOf(objHooks);
            foreach (var h in hooks.Where(h => h != null))
            {
                if (Alive(h))
                {
                    if (h.HookedObjective != null)
                    {
                        p.Add("a surviving hook still points at its objective");
                    }
                    if (Game1.LoadedHooks.Contains(h))
                    {
                        p.Add("a surviving hook is still a loaded hook");
                    }
                }
                else if (held.TryGetValue(h.ID, out var hl) && hl.Count > 0)
                {
                    p.Add("a deleted hook is still held by " + hl[0]);
                }
            }
            return p;
        }

        static Architect Npc()
        {
            var a = Game1.LoadedArchitects.FirstOrDefault(x => x != Me && x.IsAlive && x.Block == Me.Block && x.Room == Me.Room && W.HumanoidRaces.Contains(x.Race))
                 ?? Game1.LoadedArchitects.FirstOrDefault(x => x != Me && x.IsAlive && x.Block == Me.Block && x.Room == Me.Room);
            Need(a != null, "nobody else on the player's block");
            return a;
        }

        static bool Said(List<string> said, string fragment) => said.Any(s => s.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0);

        // the tests
        static void RunAll()
        {
            // anything already dangling straight out of worldgen is recorded once
            var baseline = StressCommon.ScanLedger("baseline");
            Record("baseline: dangling references from worldgen before any test", baseline.Count == 0 ? "PASS" : "INFO", string.Join(" | ", baseline.Take(4)));
            var cloth = W.Cloths.Count > 0 ? W.Cloths[0] : W.Stones[0];
            var wood = W.Woods.Count > 0 ? W.Woods[0] : W.Stones[0];

            // posture and animation state
            Test("posture: go_prone puts you on the ground", () =>
            {
                Run("go_prone");
                Expect(Me.OnGround, "OnGround is false after go_prone");
                Run("stand_up");
                Expect(!Me.OnGround || Game1.Announcements.Count > 0, "stand_up neither stood up nor said why not");
            });
            Test("posture: go_prone twice and stand_up while standing don't break anything", () =>
            {
                Run("go_prone"); Run("go_prone"); Run("stand_up"); Run("stand_up");
                Expect(CharacterSheets.For(Me, Game1.FrameTick).State == CharacterSheets.Idle, "there is only the idle sheet");
            });
            Test("animation: hair frames stay in range and blinks are brief and occasional", () =>
            {
                int blinking = 0;
                for (long t = 0; t < 3600; t++)
                {
                    int f = CharacterSheets.HairFrame(Me, t);
                    Expect(f >= 0 && f < CharacterSheetLayout.HairFrames, $"hair frame {f} out of range at tick {t}");
                    if (CharacterSheets.IsBlinking(Me, t))
                    {
                        blinking++;
                    }
                }
                double share = blinking / 3600.0;
                Expect(share > 0.01 && share < 0.06, $"eyes shut {share:P1} of the time");
            });

            // clothing and inventory
            Test("clothing: hanging a cup off your clothes keeps it in exactly one place", () =>
            {
                var cup = Item("big cup");
                Run("wear_item", cup);                       // the game lets you hang things off what you wear
                bool worn = Me.Clothing.Contains(cup), carried = Me.Inventory.Contains(cup);
                Expect(worn != carried, worn ? "cup is both hung on clothing and carried" : "cup is neither worn nor carried");
            });
            Test("clothing: wearing the same hat twice wears it once", () =>
            {
                var hat = Item("small hat", cloth);
                Run("wear_item", hat);
                Run("wear_item", hat);
                Expect(Me.Clothing._entityIds.Count(id => id == hat.ID) <= 1, "hat listed twice in Clothing");
                Expect(!(Me.Clothing.Contains(hat) && Me.Inventory.Contains(hat)), "hat is both worn and carried");
            });
            Test("clothing: take off and put back on", () =>
            {
                var hood = Item("hood", cloth);
                Run("wear_item", hood);
                Need(Me.Clothing.Contains(hood), "couldn't put the hood on to begin with");
                Run("remove_worn_item", hood);
                Expect(!Me.Clothing.Contains(hood), "hood still worn after taking it off");
                Expect(Me.Inventory.Contains(hood) || Me.MainHeldObject == hood || Me.OffHeldObject == hood, "hood vanished when taken off");
                Run("wear_item", hood);
                Expect(Me.Clothing.Contains(hood), "couldn't put the hood back on");
            });
            Test("clothing: a worn item destroyed in place doesn't break the wearer", () =>
            {
                var cape = Item("cape", cloth);
                Run("wear_item", cape);
                Need(Me.Clothing.Contains(cape), "couldn't put the cape on");
                cape.Delete();
                try
                {
                    int n = 0;
                    foreach (var o in Me.Clothing) n++;      // the draw code and many commands walk this list
                    Run("examine", Me);
                }
                finally { Me.Clothing._entityIds.Remove(cape.ID); }   // don't let this poison the tests after it
            });
            Test("hands: wield then holster a dagger", () =>
            {
                var dagger = Item("dagger");
                // some starting characters hold something in both hands
                foreach (var held in new[] { Me.MainHeldObject, Me.OffHeldObject }.Where(h => h != null).Distinct().ToList())
                    if (!Me.Inventory.Contains(held))
                    {
                        Me.Inventory.Add(held);
                    }
                Me.MainHeldObject = null; Me.OffHeldObject = null;
                Run("wield_item", dagger);
                Expect(Me.MainHeldObject == dagger || Me.OffHeldObject == dagger, "dagger not in a hand after wield_item");
                Run("holster_item", dagger);
                Expect(Me.MainHeldObject != dagger && Me.OffHeldObject != dagger, "dagger still held after holster_item");
                Expect(Me.Inventory.Contains(dagger), "dagger not back in the inventory");
            });
            Test("hands: heat_object and holster with empty hands", () =>
            {
                Me.MainHeldObject = null; Me.OffHeldObject = null;
                var c = Candidates("hand_object");
                Expect(c.Count == 0, "empty hands still offer hand objects");   // so the UI can't even offer holster/heat here
            });
            Test("items: eating a stone", () => { var s = Item("stone"); Run("consume", s); });
            Test("items: reading something with no writing", () => { var cup = Item("big cup"); Run("read_object", cup); });
            Test("items: throwing an item at nothing in particular", () =>
            {
                var cup = Item("small cup");
                Run("throw_item", cup);
                Expect(!(Me.Inventory.Contains(cup) && Me.Block.Objects.Contains(cup)), "thrown cup is in two places at once");
            });
            Test("items: putting a cup inside a stone", () =>
            {
                var cup = Item("small cup"); var stone = Item("stone");
                Run("place_item_in", cup, stone);
                Expect(!(Me.Inventory.Contains(cup) && stone.ContainedObjects.Contains(cup)), "cup is both carried and inside the stone");
            });
            Test("items: giving an item to yourself", () =>
            {
                var cup = Item("small cup");
                Run("give_item", cup, Me);
                Expect(Me.Inventory._entityIds.Count(id => id == cup.ID) <= 1, "cup duplicated in the inventory");
            });
            Test("items: ditching an empty inventory", () =>
            {
                var saved = Me.Inventory.ToList();
                foreach (var o in saved) Me.Inventory.Remove(o);
                try { Run("ditch_inventory"); Run("drop_haul"); }
                finally { foreach (var o in saved) if (!Me.Inventory.Contains(o)) Me.Inventory.Add(o); }
            });
            Test("items: drop then pick back up", () =>
            {
                var cup = Item("big mug");
                Run("drop_item", cup);
                Expect(!Me.Inventory.Contains(cup), "mug still carried after dropping it");
                Run("pick_up_item", cup);
                Expect(Me.Inventory.Contains(cup) || Me.MainHeldObject == cup || Me.OffHeldObject == cup, "couldn't pick the mug back up");
                Expect(!Me.Block.Objects.Contains(cup), "picked-up mug is still on the ground too");
            });
            Test("items: clicking one of several books picks up that one", () =>
            {
                var ground = Me.Room?.Objects ?? Me.Block.Objects;
                var books = new List<Object>();
                for (int i = 0; i < 3; i++)
                {
                    var b = new Object(null, "book", new EntityList<Material>() { W.Stones[0] }, null) { Name = (Loc.En("game1.tome") + " ") + i };
                    ground.Add(b); books.Add(b);
                }
                Game1.GameState = "partyturn";
                CommandProcessor.RunCommand(Me, "pick_up_item", new List<Entity> { books[1] }, Game1.LoadedArchitects, W, Game1.r, CommandProcessor.ClickShortcut);
                Expect(Game1.GameState != "trypickup", "a click opened the how-many prompt");
                Expect(Me.Inventory.Contains(books[1]), "the clicked book wasn't picked up");
                Expect(ground.Contains(books[0]) && ground.Contains(books[2]), "another book was picked up instead");
                // identical, unnamed: still no prompt from a click
                var c1 = new Object(null, "book", new EntityList<Material>() { W.Stones[0] }, null); var c2 = new Object(null, "book", new EntityList<Material>() { W.Stones[0] }, null);
                ground.Add(c1); ground.Add(c2);
                CommandProcessor.RunCommand(Me, "pick_up_item", new List<Entity> { c2 }, Game1.LoadedArchitects, W, Game1.r, CommandProcessor.ClickShortcut);
                Expect(Game1.GameState != "trypickup" && Me.Inventory.Contains(c2), "click on one of two identical books didn't take that one");
                ResetState(); Me.TryPickUpItemType = "";
                // the typed command on identical items still asks how many
                var d1 = new Object(null, "book", new EntityList<Material>() { W.Stones[0] }, null); var d2 = new Object(null, "book", new EntityList<Material>() { W.Stones[0] }, null);
                ground.Add(d1); ground.Add(d2);
                CommandProcessor.RunCommand(Me, "pick_up_item", new List<Entity> { d1 }, Game1.LoadedArchitects, W, Game1.r, "pick up book");
                Expect(Me.TryPickUpItemType == "book", "typed pick-up of a stack didn't ask how many");
                Me.TryPickUpItemType = ""; ResetState();
            });
            Test("reality: fortify everything", () =>
            {
                int lvl = Me.PathOfRealityLevel; Me.PathOfRealityLevel = Math.Max(2, lvl);
                try
                {
                    var cup = Item("big mug");
                    var part = Me.BodyParts.First();
                    bool partWas = part.RealityAugmented; part.RealityAugmented = false;
                    int before = cup.Integrity, pBefore = part.Integrity;
                    Run("fortify_everything");
                    Expect(!cup.RealityAugmented && cup.Integrity == before, "carried item was fortified (only body parts and worn things should be)");
                    Expect(part.RealityAugmented && part.Integrity == pBefore + 20, "body part wasn't fortified");
                }
                finally { Me.PathOfRealityLevel = lvl; }
            });
            Test("world: calamity lairs", () =>
            {
                int Count(string t) => W.AllLocations.Count(l => l.Type == t);
                int keeps = Count("keep"), towers = Count("tower"), forts = Count("fortress"), monuments = Count("monument");
                Record("world: calamity lair counts", "INFO", $"monuments {monuments}, fortresses {forts}, towers {towers}, keeps {keeps} (age {Game1.CurrentlySelectedWorldAge}, land {W.LandFraction:0.00})");
                var sh = W.AllLocations.FirstOrDefault(l => l.Type == "stronghold");
                if (sh != null)
                {
                    double u = WorldWedges.Unit(W);
                    string Band(double d) => d < WorldWedges.MonumentHi * u ? "monument ring" : d < WorldWedges.FortressHi * u ? "fortress ring" : d <= WorldWedges.RingsEnd * u ? "tower ring" : "outside";
                    var rows = W.AllLocations.Where(l => l.Type is "keep" or "tower" or "fortress" or "monument")
                        .GroupBy(l => Band(Math.Sqrt((l.X - sh.X) * (l.X - sh.X) + (l.Z - sh.Z) * (l.Z - sh.Z))))
                        .OrderBy(g => g.Key).Select(g => g.Key + ": " + string.Join(" ", g.GroupBy(l => l.Type).OrderBy(t => t.Key).Select(t => t.Key + " " + t.Count())));
                    Record("world: calamity ring spread", "INFO", $"stronghold ({sh.X},{sh.Z}) unit {u:0.0}; " + string.Join("; ", rows));
                }
                var bases = W.AllFactions.Where(f => f != null).SelectMany(f => f.Outposts.Prepend(f.Base)).Where(l => l != null && (l.Type == "fort" || l.Type == "bastion")).Distinct().ToList();
                int members = W.AllFactions.Where(f => f != null && f.Organized).Sum(f => f.SatelliteGroups.Sum(g => g.Architects.Count(a => a != null && a.IsAlive)));
                Record("world: faction bases", "INFO", $"bastions {bases.Count(l => l.Type == "bastion")}, forts {bases.Count(l => l.Type == "fort")}, organized factions {W.AllFactions.Count(f => f != null && f.Organized)}, living members {members} ({(bases.Count > 0 ? members / (double)bases.Count : 0):0.0} per base)");
                Need(towers > 0, "no towers yet in this world");
                Expect(keeps >= towers, $"fewer keeps ({keeps}) than towers ({towers})");
            });
            Test("items: binding two carried items", () =>
            {
                Need(Game1.RecognizedCommands.ContainsKey("bind"), "no bind command");
                var a = Item("log", wood); var b = Item("log", wood);
                Run("bind", a, b);
            });

            // stale references: a subject deleted between choosing it and the command running
            Test("stale: examining an object that no longer exists", () => { var cup = Item("small cup"); cup.Delete(); Me.Inventory.Remove(cup); Run("examine", cup); });
            Test("stale: giving away an item that no longer exists", () =>
            {
                var npc = Npc(); var cup = Item("small cup"); cup.Delete(); Me.Inventory.Remove(cup);
                Run("give_item", cup, npc);
            });
            Test("stale: wielding an item that no longer exists", () => { var d = Item("knife"); d.Delete(); Me.Inventory.Remove(d); Run("wield_item", d); Expect(Me.MainHeldObject != d && Me.OffHeldObject != d, "holding a deleted knife"); });

            // combat edge cases
            Test("combat: attacking a building with a weapon", () =>
            {
                var s = Me.Block.Structures.FirstOrDefault();
                Need(s != null, "no building on this block");
                var knife = Item("knife");
                Run("wield_item", knife);
                var said = Run("attack_with_weapon", s, knife);
                Expect(Said(said, "ineffective") || Said(said, "cannot"), "no 'ineffective'/'cannot' message for hitting a building");
            });
            Test("combat: attacking yourself", () => { var said = Run("basic_attack", Me); });
            Test("combat: attacking someone who just left the block", () =>
            {
                var npc = Npc();
                var other = Me.District.DistrictMap.FirstOrDefault(b => b != Me.Block);
                Need(other != null, "no other block");
                var oldBlock = npc.Block;
                Me.Block.Architects.Remove(npc); other.Architects.Add(npc); npc.Block = other;
                try { Run("basic_attack", npc); }
                finally { other.Architects.Remove(npc); oldBlock.Architects.Add(npc); npc.Block = oldBlock; }
            });
            Test("combat: engage, back off, then surrender", () =>
            {
                var npc = Npc();
                Run("engage_target", npc);
                Run("distance_from_target", npc);
                Run("surrender", npc);
                Run("demand_surrender", npc);
            });
            Test("combat: aim at a body part type nobody has", () =>
            {
                var npc = Npc();
                var parts = Candidates("body_part_type", npc);
                Need(parts.Count > 0, "no body part types offered");
                Run("attack_specific_body_part", npc, parts[_r.Next(parts.Count)]);
            });

            // conversation edge cases
            Test("talk: asking a nameless person for a story", () =>
            {
                var npc = Npc();
                string old = npc.Name;
                try { npc.Name = ""; Run("ask_story", npc); Run("ask_history", npc, npc); Run("ask_name", npc); }
                finally { npc.Name = old; }
            });
            Test("talk: asking who rules here", () => { var npc = Npc(); var said = Run("ask_ruler", npc); Expect(said.Count > 0, "ask_ruler gave no answer"); });
            Test("talk: asking about the building you're standing next to", () => { var npc = Npc(); Run("ask_current_structure", npc); Run("ask_location", npc); });
            Test("talk: demanding an item they don't have", () => { var npc = Npc(); var mine = Item("small cup"); Run("demand_item", npc, mine); Expect(Me.Inventory.Contains(mine), "my own cup was taken by demanding it"); });
            Test("talk: asking someone to join twice", () => { var npc = Npc(); Run("ask_them_join", npc); Run("ask_them_join", npc); Expect(W.GamePlayerAssociation.ActiveParty.Architects.Count(a => a == npc) <= 1, "joined the party twice"); });
            Test("talk: every pleasantry in a row", () =>
            {
                var npc = Npc();
                foreach (var c in new[] { "greet", "thank", "apologize", "compliment", "insult", "ask_health", "ask_news", "ask_interests", "ask_family", "ask_profession", "ask_traveling", "farewell" })
                    Run(c, npc);
            });

            // abilities used without the ability
            Test("magic: casting a spell you don't know", () =>
            {
                Need(W.AllSpells.Count > 0, "world has no spells");
                Entity spell = W.AllSpells[0];
                Run("cast_spell", spell);
            });
            Test("magic: raising the living, dismembering the living", () => { var npc = Npc(); Run("raise_dead", npc); Run("dismember_corpse", npc); Expect(npc.IsAlive, "a living person was killed by raise_dead / dismember_corpse"); });
            Test("magic: split, liquify, blip on odd targets", () =>
            {
                var cup = Item("small cup");
                Run("split", cup); Run("liquify", Me); Run("blip", Me);
            });
            Test("magic: shadow form on and off", () => { Run("become_shadow"); Run("exit_invisibility"); Run("exit_invisibility"); });
            Test("magic: inflame and unflame", () => { Run("inflame"); Run("unflame"); Run("unflame"); });
            Test("magic: evocations with nothing to aim at", () => { Run("conjure_spark"); Run("evoke_blindness"); Run("evoke_nexus"); Run("evoke_healing"); });
            Test("flight: toggling flight and boosting without wings", () => { Run("flight_boost"); Run("toggle_flight"); Run("toggle_flight"); Run("flight_boost"); });
            Test("body: reposition, retract a real part, fix hair", () =>
            {
                Run("reposition");
                var parts = Candidates("reposition_part");
                if (parts.Count > 0)
                {
                    Run("retract", parts[0]);
                }
                Run("fix_hair");
            });
            Test("skills: using the first skill the game offers", () =>
            {
                var skills = Candidates("skill");
                Need(skills.Count > 0, "no skills offered");
                Run("use_skill", skills[0]);
            });
            Test("console: toggling something that isn't a console", () => { var cup = Item("small cup"); Run("toggle_console", cup); });
            Test("crystal: invoking a crystal (made the way quests make them)", () =>
            {
                var c = new Object(null, Loc.En("pirates.invocation_crystal"), new EntityList<Material>() { W.Archaeon }, false, false, null, null, 10, false, null, null, null, false);
                Me.Inventory.Add(c);
                Run("invoke_crystal", c);
            });

            // writing and memory
            Test("compose: writing each kind of composition", () =>
            {
                var kinds = Candidates("composition_types");
                Need(kinds.Count > 0, "no composition types offered");
                foreach (var k in kinds.Take(4)) Run("write_composition", k);
            });
            Test("memory: recalling whatever the game offers", () =>
            {
                var mem = Candidates("rememberance");
                Need(mem.Count > 0, "nothing to recall");
                Run("recall_information", mem[0]);
            });
            Test("time: waiting the shortest time offered", () =>
            {
                var t = Candidates("timelength");
                Need(t.Count > 0, "no wait lengths offered");
                Run("wait", t[0]);
            });

            // places
            Test("places: leaving a building you're not in", () => { Run("leave_structure"); Expect(Me.Block != null, "lost the block after leave_structure outside"); });
            Test("places: entering a building and leaving again", () =>
            {
                var doors = Candidates("enterable");
                Need(doors.Count > 0, "nothing enterable here");
                var block = Me.Block;
                Run("enter", doors[0]);
                Run("leave_structure");
                Run("leave_structure");
                Expect(Me.Block == block, "came out on a different block");
            });
            Test("places: claiming a building while standing outside", () => { Run("claim_structure"); });
            Test("places: walking to the edge of the district", () =>
            {
                // a step takes two calls
                var trail = new List<int>();
                for (int i = 0; i < 20 && Me.Block != null && Me.Block.Z > 0; i++)
                {
                    trail.Add(Me.Block.Z);
                    var north = Candidates("direction").FirstOrDefault(d => (d.Name ?? d.Metadata ?? "").ToLower() == "north" || d.ReferredToNames.Contains("north"));
                    Need(north != null, "no 'north' direction offered");
                    Run("move_direction", north);
                }
                Expect(Me.Block == null || Me.Block.Z == 0, "couldn't reach the north edge, Z by call: " + string.Join(",", trail));
            });

            // art and data coverage
            Test("art: every structure in the world has a sheet cell", () =>
            {
                var missing = new SortedSet<string>();
                foreach (var l in W.AllLocations)
                    foreach (var s in l.AllStructures)
                        if (StructureArt.Key(s) == "fort" && s.Type != "fort")
                        {
                            missing.Add(s.Type);
                        }
                Expect(missing.Count == 0, "drawn with the fallback building: " + string.Join(", ", missing));
            });
            Test("art: every biome in the world has a platform", () =>
            {
                var biomes = new SortedSet<string>();
                foreach (var l in W.AllLocations) foreach (var d in l.Districts) foreach (var b in d.DistrictMap) if (b?.Biome != null) biomes.Add(b.Biome);
                var missing = biomes.Where(b => !Game1.PlatformBiomes.Contains(b)).ToList();
                Expect(missing.Count == 0, "no platform art for: " + string.Join(", ", missing));
            });
            Test("art: every brand, hair, clothing and weapon has character sheet cells", () =>
            {
                var set = CharacterSheets.IdleSet;
                var problems = new List<string>();
                foreach (var b in Game1.BrandIDs) if (!set.Brands.ContainsKey(b)) problems.Add("brand " + b);
                foreach (var style in new[] { "vibrant", "windswept", "diminished", "swirl" })
                    foreach (var col in new[] { "black", "gray", "white" })
                        if (!set.Hair.TryGetValue($"{style}_{col}", out var frames) || frames.Any(r => r.Width == 0))
                        {
                            problems.Add($"hair {style}_{col}");
                        }
                foreach (var w in Game1.AllWeapons)
                {
                    string k = w.Replace(" ", "").ToLower();
                    if (!set.Weapons.ContainsKey(k + "l") || !set.Weapons.ContainsKey(k + "r"))
                    {
                        problems.Add("weapon " + w);
                    }
                }
                foreach (var c in new[] { "small hat", "large hat", "hood", "cape", "amulet", "flair", "left glove", "right glove", "left wristwrap", "right wristwrap",
                                          "skirt", "straps", "pants", "shorts", "kilt", "wraps", "left boot", "right boot", "left shoe", "right shoe", "helmet", "leggings",
                                          "undergarment", "brassiere", "left gauntlet", "right gauntlet" })
                    if (!set.Layers.ContainsKey(c))
                    {
                        problems.Add("clothing " + c);
                    }
                foreach (var c in new[] { "shortsleeve shirt", "longsleeve shirt", "uppershirt", "robe", "chestplate" })
                    foreach (var sex in new[] { "male", "female" })
                        if (!set.Layers.ContainsKey(c + " " + sex))
                        {
                            problems.Add($"clothing {c} {sex}");
                        }
                Expect(problems.Count == 0, "missing: " + string.Join(", ", problems));
            });

            // world simulation
            Test("world: a day passes", () => { W.ProgressDays(1, true); });
            Test("world: a month passes", () => { W.ProgressDays(28, true); });
            Test("world: someone dies, then a month passes", () =>
            {
                var victim = W.AllHistoricalArchitects.FirstOrDefault(a => a.IsAlive && a != Me && !W.GamePlayerAssociation.Associates.Contains(a) && a.District != Me.District);
                Need(victim != null, "nobody to kill");
                victim.IsAlive = false;
                W.ProgressDays(28, true);
            });
            Test("world: a year passes", () =>
            {
                double before = W.Cycle;
                W.ProgressDays(336, true);
                Expect(W.Cycle > before, "the world clock didn't move");
            });

            // quests: generation, hooks, and what happens when they can't be finished
            Test("traps: every kind springs on the unaware and spares those who know", () =>
            {
                Need(Me.Block != null, "player isn't on a block");
                var here = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                var people = Me.Room != null ? Me.Room.Architects : Me.Block.Architects;
                var npc = people.FirstOrDefault(a => a != Me && a.IsAlive && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a));
                var bad = new List<string>();
                foreach (var kind in Traps.Kinds.Where(k => k != "rope trap"))
                {
                    // fresh state each time
                    Me.ImmuneToRopeTrapCycles = 0; Me.BlindCycles = 0; Me.HoldCycles = 0; Me.Bleeding = 0; Me.Pain = 0; Me.FireSeconds = 0; Me.DestabilizedCycles = 0;
                    if (npc != null)
                    {
                        npc.ImmuneToRopeTrapCycles = 0;
                        npc.BlindCycles = 0;
                        npc.Pain = 0;
                        npc.Bleeding = 0;
                    }
                    var t = new Object(null, kind, new EntityList<Material>() { W.Metals.First() }, null);
                    Expect(t.Weight >= 1000000, $"{kind} can be carried off");
                    t.Block = Me.Block; t.Room = Me.Room; here.Add(t);
                    if (npc != null)
                    {
                        t.AwareArchitects.Add(npc);
                    }
                    decimal energy = Me.Energy;
                    Traps.Update(t);
                    bool hit = kind switch
                    {
                        "caltrops" => Me.Bleeding > 0,
                        "flash trap" => Me.BlindCycles > 0,
                        "snare pit" => Me.HoldCycles > 0 && Me.Energy < energy,
                        "noise trap" => true,
                        "gas trap" => Me.Pain > 0,
                        "spark trap" => Me.FireSeconds > 0,
                        _ => false,
                    };
                    if (!hit)
                    {
                        bad.Add($"{kind} didn't do anything to the unaware player");
                    }
                    if (npc != null && (npc.BlindCycles > 0 || npc.Pain > 0 || npc.Bleeding > 0))
                    {
                        bad.Add($"{kind} hurt someone who knew about it");
                    }
                    bool gone = (Me.Room != null ? Me.Room.ObjectsToRemove : Me.Block.ObjectsToRemove).Contains(t);
                    if (kind == "caltrops" ? gone : !gone)
                    {
                        bad.Add(kind == "caltrops" ? "caltrops vanished (they stay)" : $"{kind} didn't spring away");
                    }
                    // a second pass: no one is caught twice in a row
                    int blind = Me.BlindCycles; Traps.Update(t);
                    if (kind == "caltrops" && Me.Bleeding > 8)
                    {
                        bad.Add("caltrops hit the same person twice");
                    }
                    here.Remove(t);
                    (Me.Room != null ? Me.Room.ObjectsToRemove : Me.Block.ObjectsToRemove).Remove(t);
                    t.AwareArchitects.Clear(); t.Delete();
                }
                Me.ImmuneToRopeTrapCycles = 0; Me.BlindCycles = 0; Me.HoldCycles = 0; Me.Bleeding = 0; Me.Pain = 0; Me.FireSeconds = 0; Me.DestabilizedCycles = 0;
                Expect(bad.Count == 0, string.Join("; ", bad));
            });
            Test("traps: disarming takes every kind apart", () =>
            {
                Need(Me.Block != null, "player isn't on a block");
                var here = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                var laid = Traps.Kinds.Select(k => { var t = new Object(null, k, new EntityList<Material>() { W.Metals.First() }, Me); t.Block = Me.Block; t.Room = Me.Room; t.AwareArchitects.Add(Me); here.Add(t); return t; }).ToList();
                var said = Run("disarm_traps");
                var removing = Me.Room != null ? Me.Room.ObjectsToRemove : Me.Block.ObjectsToRemove;
                Expect(laid.All(removing.Contains), $"left armed: {string.Join(", ", laid.Where(t => !removing.Contains(t)).Select(t => t.Type))}");
                Expect(said.Any(s => s.Contains("disarm")), "nothing was said: " + string.Join(" | ", said.Take(3)));
                foreach (var t in laid) { here.Remove(t); removing.Remove(t); t.AwareArchitects.Clear(); t.Delete(); }
            });
            Test("captives: tie up the surrendered, lead them on a rope, let go, untie", () =>
            {
                Need(Me.Block != null && Me.Room == null, "player isn't outside on a block");
                // someone to tie up
                var anyone = Game1.LoadedArchitects.FirstOrDefault(x => x != Me && x.IsAlive && x.Block != null && x.Room == null && W.HumanoidRaces.Contains(x.Race) && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(x) && x.Block != Me.Block);
                if (!Game1.LoadedArchitects.Any(x => x != Me && x.IsAlive && x.Block == Me.Block && x.Room == Me.Room) && anyone != null)
                {
                    anyone.Block.Architects.Remove(anyone);
                    anyone.Block = Me.Block;
                    Me.Block.Architects.Add(anyone);
                }
                var npc = Npc();
                npc.Bound = false; npc.DraggedBy = null; npc.ArchitectsWhoISurrenderedTo.Clear(); npc.Energy = npc.MaxEnergy; npc.UnconsciousCycles = 0; npc.HoldCycles = 0;
                Run("tie_up", npc);
                Expect(!npc.Bound && npc.DraggedBy == null, "tied someone who wasn't beaten");
                npc.Energy = npc.MaxEnergy * 0.2m;
                Run("tie_up", npc);
                Expect(!npc.Bound, "tied someone who was beaten but hadn't surrendered");
                npc.ArchitectsWhoISurrenderedTo.Add(Me);
                var said = Run("tie_up", npc);
                Expect(npc.Bound && npc.DraggedBy == Me, "surrendered, they still couldn't be tied: " + string.Join(" | ", said.Take(2)));
                // the player steps to the next block: the captive comes along
                var from = Me.Block;
                var next = Me.District.DistrictMap.First(b => b != from && Math.Abs(b.X - from.X) + Math.Abs(b.Z - from.Z) == 1);
                from.Architects.Remove(Me); Me.Block = next; next.Architects.Add(Me);
                Captives.Follow(npc);
                Expect(npc.Block == next && next.Architects.Contains(npc) && !from.Architects.Contains(npc), "the captive didn't follow to the next block");
                // the party travels: the captive comes too
                var elsewhere = W.AllLocations.First(l => l != Me.Location && l.Districts.Count > 0);
                var homeD = Me.District; var homeL = Me.Location;
                Captives.Travelled(elsewhere, elsewhere.Districts[0]);
                Expect(npc.Location == elsewhere && elsewhere.Districts[0].DistrictArchitects.Contains(npc) && !homeD.DistrictArchitects.Contains(npc), "the captive didn't travel with the party");
                // back (as if they travelled back with us), then let go and untie
                Captives.Travelled(homeL, homeD);
                Game1.LoadedArchitects.Add(npc); npc.Block = next; next.Architects.Add(npc);
                Run("let_go", npc);
                Expect(npc.DraggedBy == null && npc.Bound, "letting go should leave them tied, off the rope");
                Run("free", npc);
                Expect(!npc.Bound, "untying didn't free them");
                next.Architects.Remove(Me); Me.Block = from; from.Architects.Add(Me);
            });
            Test("persuasion: an ask is made, won or lost; three losses and they refuse for good", () =>
            {
                Need(Me.Block != null, "player isn't on a block");
                var npc = Npc();
                npc.TargetArchitect = null; npc.CombatCycles = 0; npc.Task = "";
                npc.SetOpinion(Me, -10, "none");   // (only someone against you can be talked round)
                Persuasion.Waiting.Clear();
                var said = Run("persuade", npc);
                Expect(Persuasion.Waiting.TryGetValue(Me.ID, out var p) && p.Target == npc.ID && p.Ask == "let_pass", "persuading didn't start (no pending ask): " + string.Join(" | ", said.Take(2)));
                Expect(said.Any(s => s.Contains(npc.ReferredToNames[0].Split(' ')[0]) || s.Contains("let us through")), "the character didn't say what they want: " + string.Join(" | ", said.Take(2)));
                Expect(p != null && p.Bars >= 3 && p.Bars <= 5 && p.Window > 0, $"odd minigame: {p?.Bars} bars, window {p?.Window}");
                Expect(Persuasion.Mine() == p, "the minigame isn't this player's to play");
                int before = npc.GetOpinion(Me);
                Persuasion.Resolve(Me.ID, true);
                Expect(!Persuasion.Waiting.ContainsKey(Me.ID), "a decided persuasion is still pending");
                Expect(npc.GetOpinion(Me) > before, "winning didn't warm them to the player");
                // a quest step that wants them talked round: three failures and it's over
                var q = new Quest(W, plot: true);
                q.Plan = new Quests.QuestPlan { HookId = npc.ID, AskerId = npc.ID, Seed = "unit persuade", State = "active", Current = 0 };
                var st = new Quests.QuestStep { Objective = "persuade", Say = "x", Journal = "Persuade them.", State = "active" }.Ent("target", npc).Val("ask", "drop_grudge");
                q.Plan.Steps.Add(st); W.AllQuests.Add(q);
                for (int i = 0; i < 3; i++) { Run("persuade", npc); Expect(Persuasion.Waiting.TryGetValue(Me.ID, out var pi) && pi.Ask == "drop_grudge", $"try {i + 1}: the quest's ask wasn't chosen"); Persuasion.Resolve(Me.ID, false); }
                Expect(st.V("refused") == "1", "three failures didn't end it");
                Expect(npc.TargetArchitect == Me, "they didn't turn on the player after three failures");
                Quests.QuestRuntime.Tick();
                Expect(q.Plan.State == "failed", $"the quest didn't fail (state {q.Plan.State})");
                npc.TargetArchitect = null; npc.Task = ""; npc.CombatCycles = 0;
                Persuasion.Waiting.Clear();
            });
            Test("confront: face to face the menu opens; refused, beaten, they give it up", () =>
            {
                Need(Me.Block != null, "player isn't on a block");
                var npc = Npc();
                npc.TargetArchitect = null; npc.CombatCycles = 0; npc.Task = ""; npc.Energy = npc.MaxEnergy;
                var thing = new Object(null, "small chalice", new EntityList<Material>() { W.Metals.First() }, npc) { Name = "the Unit Chalice" };
                npc.Inventory.Add(thing);
                Persuasion.Waiting.Clear();
                var q = new Quest(W, plot: true);
                q.Plan = new Quests.QuestPlan { HookId = npc.ID, AskerId = npc.ID, Seed = "unit confront", State = "active", Current = 0 };
                var st = new Quests.QuestStep { Objective = "confront", Say = "x", Journal = "Make them give it back.", State = "active" }.Ent("target", npc).Ent("item", thing).Val("demand", "item");
                q.Plan.Steps.Add(st); W.AllQuests.Add(q);
                Quests.QuestRuntime.Tick();
                Expect(Persuasion.Waiting.TryGetValue(Me.ID, out var p) && p.Mode == "confront", "standing with them didn't open the demand menu");
                // beaten first, so the demand is met for sure
                npc.Energy = npc.MaxEnergy * 0.2m;
                Persuasion.ResolveConfront(Me.ID, "demand");
                Expect(st.V("complied") == Me.ID.ToString(), "a beaten target didn't give in");
                Expect(!Quests.QuestLocate.Holds(npc, thing) && (Me.Room != null ? Me.Room.Objects : Me.Block.Objects).Contains(thing), "they didn't drop the item");
                Quests.QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the confront step didn't finish the quest (state {q.Plan.State})");
                (Me.Room != null ? Me.Room.Objects : Me.Block.Objects).Remove(thing);
                npc.Energy = npc.MaxEnergy;
            });
            // quests (Quests/): made from real history, chained, guarded, and completable
            LocTests();       // localization (UnitTestsLoc.cs)
            ConsoleTests();   // console commands (UnitTestsConsole.cs)
            PathTests();   // path rework registry/helpers (UnitTestsPaths.cs)
            EnemyTests();  // escape, enemies on paths, omens, tomes (UnitTestsEnemies.cs)
            AiTests();     // path rework P1: combat AI (UnitTestsAI.cs)
            PlaceTests();   // devices, fire, places, documents, keepers
            ClearingTests();   // clearings and potions (UnitTestsClearings.cs)
            CompanionTests();   // the companion rework (UnitTestsCompanion.cs)
            PlaytestTests();   // 2026-11-29 playtest fixes (UnitTestsPlaytest.cs)
            StaleRefTests();   // unload deletion leaves no dangling ids
            HistorySimTests();   // wars, garrisons, rival thefts, rebuilding
            BoatTests();   // the party's vessel in the real game (UnitTestsBoats.cs)
            UiRoundTests();   // planning doc
            ChronicleRoundTests();
            VisualsTests();   // planning doc
            AscendantRecruitTests();   // Ascendant recruiting (UnitTestsAscendant.cs)
            DriftTests();   // Drift: faction life, plan foiling, the job board
            // the real templates are being rewritten
            bool fixturesWere = StoryTemplates.Fixtures;
            StoryTemplates.Fixtures = true;
            try { JourneyTestsInner(); JourneyFrameworkTests(); }
            finally { StoryTemplates.Fixtures = fixturesWere; }   // Drift journeys
            TutorialTests();   // the tutorial's camp, steps, fight and cleanup
            CombatFeedbackTests();   // threat tiers, death recap, path suggestions
            ReactionTests();   // personality reactions + speech bubbles
            Test("quests: making 40 quests from history", () =>
            {
                Quests.QuestModules.EnsureReady();
                int made = 0; var seeds = new List<string>(); var links = new List<string>(); var obstacles = new List<string>(); var bad = new List<string>();
                for (int i = 0; i < 40; i++)
                {
                    var q = Quests.QuestGen.TryMake(W);
                    if (q == null)
                    {
                        continue;
                    }
                    made++; W.AllQuests.Add(q);
                    seeds.Add(q.Plan.Seed.Split(':')[0]);
                    bad.AddRange(PlanProblems(q));
                    foreach (var st in q.Plan.Steps) { links.Add(string.IsNullOrEmpty(st.Link) ? "(first) " + st.Objective : st.Link + " -> " + st.Objective); obstacles.AddRange(st.Obstacles.Select(o => o.Module)); }
                }
                Record("quests: seeds (info)", "INFO", $"{made} made. Seeds: {Tally(seeds)}");
                Record("quests: links (info)", "INFO", Tally(links));
                Record("quests: obstacles (info)", "INFO", Tally(obstacles));
                var steps = Plans().Select(q => q.Plan.Steps.Count).ToList();
                if (steps.Count > 0)
                {
                    Record("quests: length (info)", "INFO", $"steps per quest: {string.Join(",", steps.GroupBy(x => x).OrderBy(g => g.Key).Select(g => $"{g.Key}x{g.Count()}"))}");
                }
                if (made == 0)
                {
                    Need(!W.AllQuests.Any(q => q?.Plan != null && q.Plan.State == "waiting"), "every kind of quest this world can make already has its quota waiting");
                }
                Expect(made > 0, "no quest could be made from this world's history");
                Expect(bad.Count == 0, Tally(bad));
            });
            Test("quests: every generated quest can be completed (solver)", () =>
            {
                var waiting = Plans().Where(q => q.Plan.State == "waiting").ToList();
                var qs = waiting.Take(Math.Min(25, Math.Max(1, waiting.Count - 4))).ToList();   // (a few left for the tests after)
                Need(qs.Count > 0, "no waiting quests");
                var party = W.GamePlayerAssociation.ActiveParty;
                var home = (Me.Location, Me.District, Me.Block, Me.Room);
                int done = 0; var stuck = new List<string>();
                foreach (var q in qs)
                {
                    int crystalsBefore = Me.Inventory.Count(o => o.Type == Loc.En("pirates.invocation_crystal"));
                    Quests.QuestRuntime.Start(q, Me);
                    for (int guard = 0; guard < 40 && q.Plan.State == "active"; guard++)
                    {
                        var st = q.Plan.Step; if (st == null) break;
                        var c = Quests.StepCtx.For(q, st);
                        var m = Quests.QuestModules.Objective(st.Objective);
                        try { m.Solve(c, Me); } catch (Exception ex) { stuck.Add($"{st.Objective} ({st.Link}): Solve threw {ex.GetType().Name} @ {Where(ex)}"); break; }
                        int at = q.Plan.Current;
                        Quests.QuestRuntime.Tick();
                        if (q.Plan.State == "active" && q.Plan.Current == at)
                        {
                            var status = m.Check(Quests.StepCtx.For(q, st), out var why);
                            stuck.Add($"{st.Objective} ({(st.Link == "" ? "first" : st.Link)}): still {status} after solving {why}");
                            break;
                        }
                    }
                    if (q.Plan.State == "done" && Me.Inventory.Count(o => o.Type == Loc.En("pirates.invocation_crystal")) > crystalsBefore)
                    {
                        done++;
                    }
                    else if (q.Plan.State == "failed")
                    {
                        stuck.Add($"failed: {q.Plan.Steps.FirstOrDefault(x => x.State == "failed")?.FailReason}");
                    }
                    else if (q.Plan.State == "done")
                    {
                        stuck.Add("finished but no crystal manifested");
                    }
                    // back where we were (the solver walks the player around)
                    Me.Location = home.Location; Me.District = home.District; Me.Block = home.Block; Me.Room = home.Room;
                    if (q.Plan.State == "active")
                    {
                        Quests.QuestRuntime.Fail(q, "unit test");
                    }
                }
                Record("quests: solver (info)", "INFO", $"{done} of {qs.Count} completed to the crystal. {Tally(stuck)}");
                Expect(done == qs.Count, $"{qs.Count - done} quests couldn't be completed: {Tally(stuck)}");
                Expect(!party.Intrigue.Any(t => t.AttachedQuest != null && t.AttachedQuest.Plan != null && t.AttachedQuest.Plan.State != "active"), "the journal still lists finished quests");
            });
            Test("quests: any talk with the one who needs help starts the quest", () =>
            {
                Need(Me.Room == null && Me.Block != null, "player isn't outside on a block");
                Quest q = Plans().FirstOrDefault(x => x.Plan.State == "waiting" && Quests.QuestLocate.Live(x.Plan.HookId) is Architect h && h.IsAlive);
                for (int i = 0; q == null && i < 10; i++) { q = Quests.QuestGen.TryMake(W); if (q != null) W.AllQuests.Add(q); }
                Need(q != null, "no quest could be made");
                var hook = (Architect)Quests.QuestLocate.Live(q.Plan.HookId);
                hook.Room?.Architects.Remove(hook); hook.Block?.Architects.Remove(hook);
                hook.Room = null; Me.Block.Architects.Add(hook); hook.Block = Me.Block; hook.District = Me.District;
                if (!Game1.LoadedArchitects.Contains(hook))
                {
                    Game1.LoadedArchitects.Add(hook);
                }
                hook.PopulateSelf(true);
                var said = Run("greet", hook);
                var party = W.GamePlayerAssociation.ActiveParty;
                Expect(q.Plan.State == "active" && q.Plan.Current == 0, "greeting them didn't start the quest");
                Expect(party.Intrigue.Any(t => t.AttachedQuest == q && t.Data == q.Plan.Steps[0].Journal), "the journal didn't get the step's line");
                Expect(said.Any(x => x.Contains(hook.Name.Split(' ')[0]) && x.Contains(": \"")), "they didn't say what they need: " + string.Join(" | ", said.Take(3)));
                Record("quests: what the hook said (info)", "INFO", string.Join(" | ", said.Take(2)) + " || journal: " + q.Plan.Steps[0].Journal);
                Quests.QuestRuntime.Fail(q, "unit test");
                Expect(!party.Intrigue.Any(t => t.AttachedQuest == q), "the journal still holds the failed quest");
                Expect(hook.AssociatedQuest == null, "the hook still belongs to the failed quest");
            });
            Test("quests: when the one who'd ask dies, their quest dissolves quietly", () =>
            {
                var q = Plans().FirstOrDefault(x => x.Plan.State == "waiting" && Quests.QuestLocate.Live(x.Plan.HookId) is Architect h && h.IsAlive && !Game1.LoadedArchitects.Contains(h));
                Need(q != null, "no waiting quest with an unloaded hook");
                var hook = (Architect)Quests.QuestLocate.Live(q.Plan.HookId);
                hook.IsAlive = false;
                var (gone, why) = q.Obsolete();
                Expect(gone, "the quest doesn't notice its asker died");
                q.Dissolve(why);
                Expect(!W.AllQuests.Contains(q), "the dissolved quest is still listed");
                Expect(hook.AssociatedQuest == null, "the dead hook still points at the quest");
            });
            Test("worldgen: building instructions are cleaned up and lairs keep their treasure", () =>
            {
                int packets = W.EntityLedger.Values.OfType<LocationBuilderPacket>().Count();
                Expect(packets == 0, $"{packets} worldgen packets are still in the ledger");
                var lairs = W.AllLocations.Where(l => W.CalamityStructures.Contains(l.Type) && l.AllStructures.Count > 0).ToList();
                Need(lairs.Count > 0, "no lairs");
                int bare = lairs.Count(l => l.AllStructures.All(st => st.HistoricalObjects.Count == 0));
                Record("worldgen: lair treasure (info)", "INFO", $"{lairs.Count - bare} of {lairs.Count} lairs hold treasure before anyone visits ({string.Join(",", lairs.Select(l => l.Type).Distinct())})");
            });

            // districts: load and unload every kind of place
            var here = Game1.LastLoadedDistrict;
            Test("districts: unload the player's district", () => { Need(here != null && here.IsLoaded, "no loaded district"); here.Unload(); });
            foreach (var type in W.AllLocations.Where(l => l.Districts.Count > 0).Select(l => l.Type).Distinct().OrderBy(t => t).ToList())
            {
                var loc = W.AllLocations.First(l => l.Type == type && l.Districts.Count > 0);
                Test($"districts: load and unload a {type}", () =>
                {
                    var d = loc.Districts[_r.Next(loc.Districts.Count)];
                    int ledger = W.EntityLedger.Count;
                    d.Load();
                    d.Unload();
                    d.Load();
                    d.Unload();
                    Expect(W.EntityLedger.Count < ledger + 4000, $"ledger grew from {ledger} to {W.EntityLedger.Count} over two visits");
                });
            }

            Test("quests: obstacles come with the district and leave with it", () =>
            {
                Quests.QuestModules.EnsureReady();
                Quest q = null; Quests.QuestStep st = null; District d = null;
                for (int tries = 0; tries < 30 && q == null; tries++)
                {
                    foreach (var cand in Plans().Where(x => x.Plan.State == "waiting"))
                    {
                        foreach (var s in cand.Plan.Steps.Where(s => s.Objective == "recover" || s.Objective == "free" || s.Objective == "capture"))
                        {
                            var place = Quests.QuestModules.Objective(s.Objective).Place(Quests.StepCtx.For(cand, s));
                            if (place == null || place.Districts.Count == 0 || place.Districts.Any(x => x.IsLoaded))
                            {
                                continue;
                            }
                            q = cand; st = s; break;
                        }
                        if (q != null)
                        {
                            break;
                        }
                    }
                    if (q == null)
                    {
                        var n = Quests.QuestGen.TryMake(W);
                        if (n != null)
                        {
                            W.AllQuests.Add(n);
                        }
                    }
                }
                Need(q != null, "no quest step in an unloaded place");
                st.Obstacles.Clear();
                st.Guard("knowingguards", ("count", "3")); st.Guard("traps", ("count", "2"));
                q.Plan.State = "active"; q.Plan.Current = q.Plan.Steps.IndexOf(st); st.State = "active";
                var place2 = Quests.QuestModules.Objective(st.Objective).Place(Quests.StepCtx.For(q, st));
                int people = W.AllHistoricalArchitects.Count, pop = place2.TruePopulation(), ledger = W.EntityLedger.Count;
                var guards = st.Obstacles[0]; var traps = st.Obstacles[1];
                foreach (var dd in place2.Districts) { dd.Load(); if (guards.Live.Count > 0) { d = dd; break; } dd.Unload(); }
                Need(d != null, "the objective wasn't found in any of its location's districts when loaded");
                int wantGuards = Math.Min(3, Quests.KnowingGuards.MaxFor(Quests.ObstacleBase.PartyLevel(Quests.StepCtx.For(q, st))));   // (capped by the party's level)
                Expect(guards.Live.Count == wantGuards, $"{guards.Live.Count} guards spawned, wanted {wantGuards}");
                Expect(traps.Live.Count == 2, $"{traps.Live.Count} traps laid, wanted 2");
                var gs = guards.Live.Select(Quests.QuestLocate.Live).OfType<Architect>().ToList();
                Expect(gs.All(g => g.Transient && Game1.LoadedArchitects.Contains(g)), "guards aren't loaded, transient people");
                Expect(traps.Live.Select(Quests.QuestLocate.Live).OfType<Object>().All(t => gs.All(g => t.AwareArchitects.Contains(g))), "guards don't know their traps");
                Expect(!gs.Any(g => W.AllHistoricalArchitects.Contains(g)), "a guard joined history");
                gs[0].IsAlive = false;
                Quests.QuestRuntime.Tick();
                Expect(guards.Downed == 1, $"downed count {guards.Downed}, wanted 1");
                d.Unload();
                Expect(guards.Live.Count == 0 && traps.Live.Count == 0, "obstacles survived the unload");
                Expect(!Game1.LoadedArchitects.Any(a => gs.Contains(a)), "a guard is still loaded after the unload");
                Expect(W.AllHistoricalArchitects.Count == people, $"history's people changed {people} -> {W.AllHistoricalArchitects.Count}");
                Expect(!place2.Districts.Any(x => x.DistrictArchitects.Any(a => gs.Contains(a))), "a quest guard became a resident of the district");
                Record("quests: population across the visit (info)", "INFO", $"{pop} -> {place2.TruePopulation()} at {place2.Name} ({place2.Type}), objective {st.Objective}");
                var piece = st.Ents.Select(kv => (kv.Key, Quests.QuestLocate.Live(kv.Value))).ToList();
                Expect(piece.All(p => p.Item2 != null), "after the unload, a piece of the step is gone: " + string.Join(", ", st.Ents.Select(kv => $"{kv.Key} {kv.Value} {(Quests.QuestLocate.Live(kv.Value) == null ? "GONE" : "ok")}")) + $" (objective {st.Objective}, place {place2.Name} {place2.Type})");
                d.Load();
                Expect(guards.Live.Count == wantGuards - 1, $"{guards.Live.Count} guards back on the second visit, wanted {wantGuards - 1} (one was killed)");
                d.Unload();
                Quests.QuestRuntime.Fail(q, "unit test");
                Expect(W.EntityLedger.Count < ledger + 4000, $"ledger grew {ledger} -> {W.EntityLedger.Count}");
            });

            // saving last: loading replaces the world
            Test("save: save and load round trip keeps the world", () =>
            {
                var w = W;
                string name = w.GamePlayerAssociation?.ActiveParty != null
                    ? $"Legacy of {w.GamePlayerAssociation.ActiveParty.originalLeader.Name}, leader of {w.GamePlayerAssociation.ActiveParty.Name} in {char.ToLower(w.Name[0]) + w.Name.Substring(1)}" : w.Name;
                string dir = Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", name);
                bool existed = Directory.Exists(dir);
                int ledger = w.EntityLedger.Count, locs = w.AllLocations.Count, events = w.HistoricalEvents.Count, quests = w.AllQuests.Count;
                try
                {
                    Game1.LastSaveError = null;
                    Game1.SaveGame(w, false);
                    Expect(Game1.LastSaveError == null && Directory.Exists(dir), "save failed: " + Game1.LastSaveError);
                    Game1.GameWorld = null;
                    Game1.LoadGame(dir);
                    Expect(W != null, "loading left no world");
                    Expect(W.AllLocations.Count == locs, $"locations {locs} -> {W.AllLocations.Count}");
                    Expect(W.HistoricalEvents.Count == events, $"events {events} -> {W.HistoricalEvents.Count}");
                    Expect(W.AllQuests.Count == quests, $"quests {quests} -> {W.AllQuests.Count}");
                    Expect(Math.Abs(W.EntityLedger.Count - ledger) <= ledger / 50 + 10, $"ledger {ledger} -> {W.EntityLedger.Count}");
                }
                finally
                {
                    if (W == null)
                    {
                        Game1.GameWorld = w;
                    }
                    try { if (!existed && Directory.Exists(dir)) Directory.Delete(dir, true); if (!existed && Directory.Exists(dir + "_backup")) Directory.Delete(dir + "_backup", true); } catch { }
                }
            });
        }
    }
}
