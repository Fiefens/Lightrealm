using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    /// <summary>
    /// LIGHTREALM_UITEST=unittests (test-only): in-game unit tests for niche actions and odd situations.
    ///
    /// Generates a world (LIGHTREALM_AGE, default 60), becomes an adventurer, walks into a town, then runs every test
    /// once, in order. Each test sets up a situation, runs an action or world step, and checks what should be true
    /// afterwards. After every test the entity ledger is scanned, so a test that leaves dangling references fails even
    /// if it didn't throw. Results go to LIGHTREALM_UITEST_LOG (default unit_tests.txt); the game exits when done.
    /// </summary>
    public static class UnitTests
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

        // ------------------------------------------------------------------ driver
        public static void Tick(Game1 game)
        {
            _frames++;
            switch (_phase)
            {
                case Phase.Start:
                    if (Game1.GameState != "mainscreen") return;
                    try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }   // off-screen: nothing to look at
                    StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"unit tests, last test {(_results.Count > 0 ? _results[^1].name : "(none)")}");
                    Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 60;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    _phase = Phase.WaitWorld;
                    return;

                case Phase.WaitWorld:
                    if (Game1.GameState == "choosegamemode" && W != null) { BecomeAdventurer(); _phase = Phase.Travel; _frames = 0; }
                    return;

                case Phase.Travel:
                    if (Game1.GameState == "travelmenu")
                    {
                        _town ??= W.AllLocations.FirstOrDefault(l => (l.Type == "town" || l.Type == "city") && l.Region != null && l.Districts.Count > 0)
                                  ?? W.AllLocations.First(l => l.Region != null && l.Districts.Count > 0);
                        var p = W.GamePlayerAssociation.ActiveParty;
                        p.MapCursorX = _town.Region.X; p.MapCursorZ = _town.Region.Z; p.MapCursorDistrict = 0;
                        if (_frames % 30 == 0) UIPreview.InjectKeys.Add(Keys.Enter);
                    }
                    else if (Game1.GameState == "exposition") { if (_frames % 15 == 0) UIPreview.InjectKeys.Add(Keys.Space); }
                    else if (Game1.GameState == "partyturn" && Me?.Block != null && Me.Room == null && Me.Structure == null) { _phase = Phase.Run; }
                    else if (_frames % 40 == 0) UIPreview.InjectKeys.Add(Keys.Escape);
                    if (_frames > 6000) { Record("setup: reach a town", "FAIL", $"stuck in state {Game1.GameState}"); Finish(game); }
                    return;

                case Phase.Run:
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
            if (chosen.District != null) chosen.District.DistrictArchitects.Remove(chosen);
            if (chosen.Group != null) chosen.Group.Architects.Remove(chosen);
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

        // ------------------------------------------------------------------ test plumbing
        class Check : Exception { public Check(string m) : base(m) { } }
        class Skip : Exception { public Skip(string m) : base(m) { } }

        static void Expect(bool ok, string what) { if (!ok) throw new Check(what); }
        static void Need(bool ok, string why) { if (!ok) throw new Skip(why); }

        static void Record(string name, string result, string detail) => _results.Add((name, result, detail));

        static void Test(string name, Action body)
        {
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
                if (leaks.Count > 0 && result != "FAIL") { result = "FAIL"; detail = "left dangling references: " + string.Join(" | ", leaks.Take(3)); }
            }
            catch (Exception ex) { if (result != "FAIL") { result = "FAIL"; detail = "ledger scan threw " + ex.GetType().Name; } }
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
            if (i < 0) return caller.Trim();
            string method = caller.Substring(0, i).Trim();
            if (method.StartsWith("at ")) method = method.Substring(3);
            string file = Path.GetFileName(caller.Substring(i + 4).Split(new[] { ":line " }, StringSplitOptions.None)[0]);
            string lineNo = caller.Split(new[] { ":line " }, StringSplitOptions.None).Last().Trim();
            return $"{method} ({file}:{lineNo})";
        }

        /// <summary>Puts the game back into the player's turn so every test starts from the same place.</summary>
        static void ResetState()
        {
            Game1.GameState = "partyturn";
            Game1.StateToSwitchTo = "";
            Game1.CommandBuilderStage = "none";
            Game1.InInventory = false;
            if (Me != null) { Me.Crafting = false; }
        }

        /// <summary>Runs a command as the player would. Returns what the game announced.</summary>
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

        // ------------------------------------------------------------------ quest helpers
        static bool InLedger(int id) => W.EntityLedger.ContainsKey(id) || Game1.TemporaryEntityLedger.ContainsKey(id);
        static bool Alive(Entity e) => e != null && InLedger(e.ID);
        static List<Quest> LiveQuests() => W.AllQuests._entityIds.Where(InLedger).Select(id => (Quest)W.EntityLedger[id]).ToList();
        static List<Objective> Objs(Quest q) => q.Objectives._entityIds.Where(InLedger).Select(id => (Objective)W.EntityLedger[id]).ToList();

        /// <summary>Everything that should be true of a quest that is live in the world.</summary>
        static List<string> QuestProblems(Quest q)
        {
            var p = new List<string>();
            if (q.Objectives._entityIds.Any(id => !InLedger(id))) p.Add("holds a deleted objective");
            var os = Objs(q);
            if (os.Count != 2) p.Add($"has {os.Count} objectives");
            for (int i = 0; i < os.Count; i++)
            {
                var o = os[i];
                if (o.ParentQuest != q) p.Add("objective's parent isn't its quest");
                if (o.Hook == null) p.Add("hook is null");
                else if (!Alive(o.Hook)) p.Add("hook was deleted");
                else if (o.Hook.HookedObjective != o) p.Add("hook doesn't point back at its objective");
                if (o.ObjectiveLocation == null || !Alive(o.ObjectiveLocation)) p.Add("objective location missing");
                else if (!o.ObjectiveLocation.Objectives._entityIds.Contains(o.ID)) p.Add("objective not listed at its location");
                if (o.InflictUponEntityX != null && !Alive(o.InflictUponEntityX)) p.Add($"'{o.ActualTask}' target was deleted");
                if (o.InflictUponEntityY != null && !Alive(o.InflictUponEntityY)) p.Add($"'{o.ActualTask}' second target was deleted");
                if (!Alive(o.AppearingEntity)) p.Add("the entity that appears after the objective is missing");
            }
            if (os.Count == 2 && os[0].NextObjective != os[1]) p.Add("objectives aren't linked");
            if (os.Count > 0 && !os.Any(o => o.IsActiveObjective || o.MarkedAsComplete)) p.Add("no objective is active");
            if (!Alive(q.FragmentReward)) p.Add("reward crystal missing");
            else if (q.LocationOfFragmentReward == null || !q.LocationOfFragmentReward.BuriedObjects._entityIds.Contains(q.FragmentReward.ID)) p.Add("reward isn't buried where the quest says");
            return p;
        }

        static string Tally(IEnumerable<string> problems) =>
            string.Join("; ", problems.GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}"));

        /// <summary>A quest the test can use, making new ones (as the world does) until one fits.</summary>
        static Quest FindQuest(Func<Quest, bool> fits)
        {
            var q = LiveQuests().FirstOrDefault(x => QuestProblems(x).Count == 0 && fits(x));
            for (int i = 0; q == null && i < 60; i++)
            {
                var n = new Quest(W);
                if (n.Failed) continue;
                W.AllQuests.Add(n);
                if (fits(n)) q = n;
            }
            return q;
        }

        /// <summary>Removes an entity from every entity list that holds it, then deletes it: a full "destroyed".</summary>
        static void Destroy(Entity e)
        {
            var owners = W.EntityLedger.Values.Where(x => x != null).Cast<object>().Append(W).ToList();
            foreach (var owner in owners)
                for (var t = owner.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    foreach (var fi in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                    {
                        if (fi.FieldType.GetField("_entityIds") == null) continue;
                        var list = fi.GetValue(owner);
                        var ids = list?.GetType().GetField("_entityIds")?.GetValue(list);
                        if (ids is List<int> li) li.RemoveAll(id => id == e.ID);
                        else if (ids is HashSet<int> hs) hs.Remove(e.ID);
                    }
            e.Delete();
        }

        /// <summary>After a quest dissolves: nothing still treats it as live, and its pieces are either gone or back in the world.</summary>
        static List<string> DissolveProblems(Quest q, List<Entity> hooks)
        {
            var p = new List<string>();
            if (W.AllQuests._entityIds.Contains(q.ID)) p.Add("quest still listed in the world");
            if (Alive(q.FragmentReward) && q.LocationOfFragmentReward?.BuriedObjects._entityIds.Contains(q.FragmentReward.ID) == true) p.Add("reward crystal still buried");
            var party = W.GamePlayerAssociation?.ActiveParty;
            if (party != null)
            {
                if (party.ActiveObjectives._entityIds.Any(id => !InLedger(id))) p.Add("the party still follows a deleted objective");
                if (party.Intrigue.Any(t => t.AttachedQuest == q)) p.Add("intrigue still mentions the quest");
            }
            foreach (var l in W.AllLocations)
                if (l.Objectives._entityIds.Any(id => !InLedger(id))) { p.Add($"a {l.Type} still lists a deleted objective"); break; }
            var objHooks = hooks.Where(h => h is Object).Select(h => h.ID).Distinct().ToList();
            var held = StressCommon.HoldersOf(objHooks);
            foreach (var h in hooks.Where(h => h != null))
            {
                if (Alive(h))
                {
                    if (h.HookedObjective != null) p.Add("a surviving hook still points at its objective");
                    if (Game1.LoadedHooks.Contains(h)) p.Add("a surviving hook is still a loaded hook");
                }
                else if (held.TryGetValue(h.ID, out var hl) && hl.Count > 0) p.Add("a deleted hook is still held by " + hl[0]);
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

        // ------------------------------------------------------------------ the tests
        static void RunAll()
        {
            // Anything already dangling straight out of worldgen is recorded once, so it isn't blamed on the first test.
            var baseline = StressCommon.ScanLedger("baseline");
            Record("baseline: dangling references from worldgen before any test", baseline.Count == 0 ? "PASS" : "INFO", string.Join(" | ", baseline.Take(4)));
            var cloth = W.Cloths.Count > 0 ? W.Cloths[0] : W.Stones[0];
            var wood = W.Woods.Count > 0 ? W.Woods[0] : W.Stones[0];

            // ---- posture and animation state ----
            Test("posture: go_prone puts you on the ground and on the prone sheet", () =>
            {
                Run("go_prone");
                Expect(Me.OnGround, "OnGround is false after go_prone");
                Expect(CharacterSheets.For(Me, Game1.FrameTick).State == CharacterSheets.Prone, "character sheet is not 'prone' while on the ground");
                Run("stand_up");
                Expect(!Me.OnGround || Game1.Announcements.Count > 0, "stand_up neither stood up nor said why not");
            });
            Test("posture: go_prone twice and stand_up while standing don't break anything", () =>
            {
                Run("go_prone"); Run("go_prone"); Run("stand_up"); Run("stand_up");
                Expect(CharacterSheets.For(Me, Game1.FrameTick).State == (Me.OnGround ? CharacterSheets.Prone : CharacterSheets.Idle), "sheet state doesn't follow OnGround");
            });
            Test("animation: a timed sheet state ends by itself", () =>
            {
                long t = Game1.FrameTick;
                Me.SetSheetState("hurt", 5);
                Expect(Me.CurrentSheetState(t) == "hurt", "state not set");
                Expect(CharacterSheets.For(Me, t).State == CharacterSheets.Idle || Me.OnGround, "a state with no sheet should fall back to idle");
                Expect(Me.CurrentSheetState(t + 6) == CharacterSheets.Idle, "timed state didn't end after its frames");
                Me.SetSheetState(CharacterSheets.Idle);
            });
            Test("animation: hair frames stay in range and blinks are brief and occasional", () =>
            {
                int blinking = 0;
                for (long t = 0; t < 3600; t++)
                {
                    int f = CharacterSheets.HairFrame(Me, t);
                    Expect(f >= 0 && f < CharacterSheetLayout.HairFrames, $"hair frame {f} out of range at tick {t}");
                    if (CharacterSheets.IsBlinking(Me, t)) blinking++;
                }
                double share = blinking / 3600.0;
                Expect(share > 0.01 && share < 0.06, $"eyes shut {share:P1} of the time");
            });

            // ---- clothing and inventory ----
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
                // some starting characters hold something in both hands ("Your hands are full." is correct then)
                foreach (var held in new[] { Me.MainHeldObject, Me.OffHeldObject }.Where(h => h != null).Distinct().ToList())
                    if (!Me.Inventory.Contains(held)) Me.Inventory.Add(held);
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
            Test("items: binding two carried items", () =>
            {
                Need(Game1.RecognizedCommands.ContainsKey("bind"), "no bind command");
                var a = Item("log", wood); var b = Item("log", wood);
                Run("bind", a, b);
            });

            // ---- stale references: a subject deleted between choosing it and the command running ----
            Test("stale: examining an object that no longer exists", () => { var cup = Item("small cup"); cup.Delete(); Me.Inventory.Remove(cup); Run("examine", cup); });
            Test("stale: giving away an item that no longer exists", () =>
            {
                var npc = Npc(); var cup = Item("small cup"); cup.Delete(); Me.Inventory.Remove(cup);
                Run("give_item", cup, npc);
            });
            Test("stale: wielding an item that no longer exists", () => { var d = Item("knife"); d.Delete(); Me.Inventory.Remove(d); Run("wield_item", d); Expect(Me.MainHeldObject != d && Me.OffHeldObject != d, "holding a deleted knife"); });

            // ---- combat edge cases ----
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

            // ---- conversation edge cases ----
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

            // ---- abilities used without the ability ----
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
                if (parts.Count > 0) Run("retract", parts[0]);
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
                var c = new Object(null, "invocation crystal", new EntityList<Material>() { W.Archaeon }, false, false, null, null, 10, false, null, null, null, false);
                Me.Inventory.Add(c);
                Run("invoke_crystal", c);
            });

            // ---- writing and memory ----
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

            // ---- places ----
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
                // a step takes two calls: the first sets the heading (CurrentlyMovingPlace), the second moves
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

            // ---- art and data coverage ----
            Test("art: every structure in the world has a sheet cell", () =>
            {
                var missing = new SortedSet<string>();
                foreach (var l in W.AllLocations)
                    foreach (var s in l.AllStructures)
                        if (StructureArt.Key(s) == "fort" && s.Type != "fort") missing.Add(s.Type);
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
                        if (!set.Hair.TryGetValue($"{style}_{col}", out var frames) || frames.Any(r => r.Width == 0)) problems.Add($"hair {style}_{col}");
                foreach (var w in Game1.AllWeapons)
                {
                    string k = w.Replace(" ", "").ToLower();
                    if (!set.Weapons.ContainsKey(k + "l") || !set.Weapons.ContainsKey(k + "r")) problems.Add("weapon " + w);
                }
                foreach (var c in new[] { "small hat", "large hat", "hood", "cape", "amulet", "flair", "left glove", "right glove", "left wristwrap", "right wristwrap",
                                          "skirt", "straps", "pants", "shorts", "kilt", "wraps", "left boot", "right boot", "left shoe", "right shoe", "helmet", "leggings",
                                          "undergarment", "brassiere", "left gauntlet", "right gauntlet" })
                    if (!set.Layers.ContainsKey(c)) problems.Add("clothing " + c);
                foreach (var c in new[] { "shortsleeve shirt", "longsleeve shirt", "uppershirt", "robe", "chestplate" })
                    foreach (var sex in new[] { "male", "female" })
                        if (!set.Layers.ContainsKey(c + " " + sex)) problems.Add($"clothing {c} {sex}");
                Expect(problems.Count == 0, "missing: " + string.Join(", ", problems));
            });

            // ---- world simulation ----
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

            // ---- quests: generation, hooks, and what happens when they can't be finished ----
            Test("quests: every quest the world made is whole", () =>
            {
                var qs = LiveQuests();
                Need(qs.Count > 0, "the world has no quests yet");
                var bad = qs.Select(q => QuestProblems(q)).Where(x => x.Count > 0).ToList();
                Expect(bad.Count == 0, $"{bad.Count} of {qs.Count} quests are broken: " + Tally(bad.SelectMany(x => x)));
            });
            Test("quests: making 40 new quests", () =>
            {
                int made = 0, failed = 0, eventsBefore = W.HistoricalEvents.Count;
                var bad = new List<string>();
                for (int i = 0; i < 40; i++)
                {
                    var q = new Quest(W);
                    if (q.Failed)
                    {
                        failed++;
                        // a quest that gave up must not leave objectives or hooks behind in the world
                        var left = W.EntityLedger.Values.OfType<Objective>().Where(o => o.ParentQuest == q).ToList();
                        if (left.Count > 0) bad.Add("a failed quest left an objective in the world");
                        if (left.Any(o => o.Hook?.HookedObjective == o)) bad.Add("a failed quest left a live hook");
                        continue;
                    }
                    made++;
                    W.AllQuests.Add(q);
                    bad.AddRange(QuestProblems(q));
                }
                // nobody should die "under mysterious circumstances" for an attempt that never became a quest
                var hooksInPlay = new HashSet<int>(LiveQuests().SelectMany(q => Objs(q)).Where(o => o.Hook != null).Select(o => o.Hook.ID));
                int orphanDeaths = W.HistoricalEvents.Skip(eventsBefore).Count(ev => ev.EventData.Contains("died under mysterious circumstances") && ev.Entities._entityIds.All(id => !hooksInPlay.Contains(id)));
                if (orphanDeaths > 0) bad.Add($"{orphanDeaths} people died for quests that were never made");
                Record("quests: generation results (info)", "INFO", $"{made} made, {failed} gave up. Reasons so far: " + string.Join("; ", Quest.QuestFailureReasons.OrderByDescending(k => k.Value).Take(5).Select(k => $"{k.Key} x{k.Value}")));
                Expect(made > 0, "every attempt failed");
                Expect(bad.Count == 0, Tally(bad));
            });
            Test("quests: quests are built from real history", () =>
            {
                var qs = LiveQuests().Where(q => QuestProblems(q).Count == 0).ToList();
                Need(qs.Count >= 5, "fewer than 5 whole quests");
                var mentioned = new HashSet<int>(W.HistoricalEvents.Where(e => e?.Entities != null).SelectMany(e => e.Entities._entityIds));
                bool RealPerson(Entity e) => e is Architect a && (mentioned.Contains(a.ID) || a.AssociatedEvents.Count > 0);
                bool RealThing(Entity e) => e is Object o && (o.Name != null || W.AllArtifacts._entityIds.Contains(o.ID) || mentioned.Contains(o.ID));
                bool RealPlace(Entity e) => e is Location || e is Plan || e is Structure;
                int person = 0, thing = 0, place = 0, none = 0;
                var hookKinds = new List<string>();
                foreach (var q in qs)
                {
                    var es = Objs(q).SelectMany(o => new[] { o.Hook, o.InflictUponEntityX, o.InflictUponEntityY }).Where(e => e != null).ToList();
                    hookKinds.AddRange(Objs(q).Select(o => o.Hook is Architect ? (RealPerson(o.Hook) ? "real person" : "made-up person") : (RealThing(o.Hook) ? "real object" : "made-up object")));
                    if (es.Any(RealPerson)) person++;
                    else if (es.Any(RealThing)) thing++;
                    else if (es.Any(RealPlace)) place++;
                    else none++;
                }
                Record("quests: what quests are made of (info)", "INFO", $"of {qs.Count} quests: {person} involve a real character, {thing} a historical object (no character), {place} only a real place or plan, {none} nothing historical. Hooks: " + Tally(hookKinds));
                Expect(person > 0, "no quest involves a real character");
                Expect(none == 0, $"{none} quests involve nothing historical at all");
            });
            Test("quests: examining a hook starts the quest", () =>
            {
                Need(Me.Room == null && Me.Block != null, "player isn't outside on a block");
                var q = FindQuest(x => Objs(x)[0].Hook is Object && Objs(x)[0].RequiredInteraction == "examine" && Objs(x)[0].IsActiveObjective);
                Need(q != null, "no quest starts by examining an object");
                var o = Objs(q)[0]; var hook = (Object)o.Hook;
                Me.Block.Objects.Add(hook); hook.Block = Me.Block; Game1.LoadedHooks.Add(hook);
                Run("examine", hook);
                var party = W.GamePlayerAssociation.ActiveParty;
                Expect(party.ActiveObjectives.Contains(o), "the objective wasn't added to the party's objectives");
                Expect(party.Intrigue.Any(t => t.AttachedQuest == q), "no intrigue was recorded for the quest");
            });
            Test("quests: a quest the party is following dissolves cleanly", () =>
            {
                var party = W.GamePlayerAssociation.ActiveParty;
                var o = party.ActiveObjectives._entityIds.Where(InLedger).Select(id => (Objective)W.EntityLedger[id]).FirstOrDefault();
                Need(o != null, "the party isn't following any objective");
                var q = o.ParentQuest;
                var hooks = Objs(q).Select(x => x.Hook).ToList();
                var hookHere = hooks[0] as Object;
                q.Dissolve("unit test");
                // the game re-checks followed objectives every 50 cycles by walking this list
                foreach (var f in party.ActiveObjectives) { var _ = f.ParentQuest; }
                Expect(!party.ActiveObjectives._entityIds.Contains(o.ID), "the dissolved objective is still followed");
                var p = DissolveProblems(q, hooks);
                Expect(p.Count == 0, string.Join("; ", p));
                if (hookHere != null && Me.Block.Objects._entityIds.Contains(hookHere.ID)) Expect(Alive(hookHere), "the hook lying here was deleted out from under the block");
            });
            Test("quests: when a hook character dies, the quest dissolves", () =>
            {
                var q = FindQuest(x => Objs(x).Any(o => o.Hook is Architect a && a.HookSupposedToBeAlive && a.IsAlive && !o.MarkedAsComplete
                                                       && !W.GamePlayerAssociation.Associates.Contains(a) && o.ObjectiveLocation.Districts.All(d => !d.IsLoaded)));
                Need(q != null, "no quest hangs on a living character");
                var hooks = Objs(q).Select(x => x.Hook).ToList();
                var victim = (Architect)Objs(q).First(o => o.Hook is Architect a && a.HookSupposedToBeAlive).Hook;
                var carried = victim.Inventory._entityIds.Concat(victim.Clothing._entityIds).ToList();
                victim.IsAlive = false;
                Expect(q.Obsolete().Item1, "the quest still counts as completable");
                W.ProgressDays(1, true);
                var p = DissolveProblems(q, hooks);
                Expect(p.Count == 0, string.Join("; ", p));
                // what the hook carried either went back into the world or was cleaned up
                var held = StressCommon.HoldersOf(carried);
                int floating = carried.Count(id => InLedger(id) && held[id].Count == 0);
                int ghost = carried.Count(id => !InLedger(id) && held[id].Count > 0);
                Expect(floating == 0, $"{floating} of the hook's {carried.Count} items are in no place at all");
                Expect(ghost == 0, $"{ghost} deleted items are still held somewhere");
            });
            foreach (var task in new[] { "steal x", "deliver y to x", "reactivate x", "deactivate x" })
                Test($"quests: destroying the object a '{task}' quest needs dissolves it", () =>
                {
                    Entity Needed(Objective o) => task == "deliver y to x" ? o.InflictUponEntityY : o.InflictUponEntityX;
                    var q = FindQuest(x => Objs(x).Any(o => o.ActualTask == task && Needed(o) is Object && !o.MarkedAsComplete));
                    Need(q != null, $"no '{task}' quest with an object");
                    var o = Objs(q).First(x => x.ActualTask == task && Needed(x) is Object);
                    var hooks = Objs(q).Select(x => x.Hook).ToList();
                    Destroy(Needed(o));
                    Expect(q.Obsolete().Item1, "the quest still counts as completable with its object gone");
                    W.ProgressDays(1, true);
                    var p = DissolveProblems(q, hooks);
                    Expect(p.Count == 0, string.Join("; ", p));
                });
            Test("quests: destroying a hook object before anyone finds it dissolves the quest", () =>
            {
                var q = FindQuest(x => Objs(x)[0].Hook is Object && Objs(x)[0].ObjectiveLocation.Districts.All(d => !d.IsLoaded));
                Need(q != null, "no quest with an object hook in an unloaded place");
                var hooks = Objs(q).Select(x => x.Hook).ToList();
                Destroy(hooks[0]);
                var o0 = Objs(q)[0];
                Expect(q.Obsolete().Item1, "the quest still counts as completable with its hook gone (nobody can ever find it)"
                    + $" [task '{o0.ActualTask}', hook '{o0.HookType}', marked {o0.MarkedAsComplete}, completed {W.GamePlayerAssociation?.ActiveParty?.Architects.Any(a => o0.Completed(a))},"
                    + $" hook in ledger {W.EntityLedger.ContainsKey(hooks[0].ID)}, objectives {Objs(q).Count}]");
                W.ProgressDays(1, true);
                var p = DissolveProblems(q, hooks);
                Expect(p.Count == 0, string.Join("; ", p));
            });
            Test("quests: dissolving 15 quests leaves nothing behind", () =>
            {
                var qs = LiveQuests().Take(15).ToList();
                Need(qs.Count > 0, "no quests");
                var bad = new List<string>();
                foreach (var q in qs)
                {
                    var hooks = Objs(q).Select(x => x.Hook).ToList();
                    try { q.Dissolve("unit test"); } catch (Exception ex) { bad.Add("Dissolve threw " + ex.GetType().Name + " @ " + Where(ex)); continue; }
                    bad.AddRange(DissolveProblems(q, hooks));
                    if (q.Objectives._entityIds.Any(id => !InLedger(id))) bad.Add("the dissolved quest still lists its deleted objectives");
                }
                Expect(bad.Count == 0, Tally(bad));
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

            // ---- districts: load and unload every kind of place ----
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

            Test("quests: hooks show up when their town loads", () =>
            {
                var os = LiveQuests().Where(q => QuestProblems(q).Count == 0).Select(q => Objs(q).FirstOrDefault(o => o.IsActiveObjective && !o.MarkedAsComplete)).Where(o => o != null
                         && o.ObjectiveLocation.Districts.Count > 0 && o.ObjectiveLocation.Districts.All(d => !d.IsLoaded)
                         && o.ObjectiveLocation.Objectives._entityIds.Count(id => InLedger(id) && ((Objective)W.EntityLedger[id]).IsActiveObjective) <= 4).Take(3).ToList();
                Need(os.Count > 0, "no active objective in an unloaded place");
                var bad = new List<string>();
                foreach (var o in os)
                {
                    var d = o.ObjectiveLocation.Districts[0];
                    d.Load();
                    bool placed = o.Hook is Object ob ? d.DistrictMap.Any(b => b.Objects.Contains(ob)) : Game1.LoadedArchitects.Contains(o.Hook as Architect);
                    if (!Game1.LoadedHooks.Contains(o.Hook)) bad.Add($"{o.HookType} hook not loaded");
                    else if (!placed) bad.Add($"{o.HookType} hook loaded but not on any block");
                    d.Unload();
                    if (!Alive(o.Hook) || o.Hook.HookedObjective != o) bad.Add($"{o.HookType} hook lost after leaving");
                    d.Load();
                    if (!Game1.LoadedHooks.Contains(o.Hook)) bad.Add($"{o.HookType} hook not there on the second visit");
                    d.Unload();
                }
                Expect(bad.Count == 0, Tally(bad));
            });

            // ---- saving last: loading replaces the world ----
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
                    if (W == null) Game1.GameWorld = w;
                    try { if (!existed && Directory.Exists(dir)) Directory.Delete(dir, true); if (!existed && Directory.Exists(dir + "_backup")) Directory.Delete(dir + "_backup", true); } catch { }
                }
            });
        }
    }
}
