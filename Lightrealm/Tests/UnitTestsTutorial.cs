using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        // builds the camp in this world, runs
        static void InCamp(Action<TutorialWorld.Camp> body)
        {
            var assoc = W.GamePlayerAssociation; var me = Game1.MostRecentPartyTurnArchitect; var chosen = Game1.TheChosenOne;
            var loaded = Game1.LoadedArchitects.ToList(); var last = Game1.LastLoadedDistrict; bool wasLoaded = last?.IsLoaded ?? false;
            var drift = W.Drift; string mode = W.GameMode; string state = Game1.GameState;
            var world = W;
            Tutorial.Testing = true;
            try
            {
                Tutorial.Start();
                Need(Tutorial.Camp?.Bandit != null && Tutorial.Camp.Head != null, "the camp wasn't built");
                body(Tutorial.Camp);
            }
            finally
            {
                Game1.GameWorld = world;   // (finishing the tutorial clears the game and goes to world creation)
                if (Tutorial.Active && Tutorial.Camp != null)
                {
                    TutorialWorld.Clear(W, Tutorial.Camp);
                }
                Tutorial.Reset();
                Tutorial.Testing = false;
                DriftScreen.Close(); InteractionWheel.Close();
                W.GamePlayerAssociation = assoc; Game1.MostRecentPartyTurnArchitect = me; Game1.TheChosenOne = chosen;
                Game1.LoadedArchitects = loaded;
                Game1.LastLoadedDistrict = last;
                if (last != null)
                {
                    last.IsLoaded = wasLoaded;
                }
                W.Drift = drift; W.GameMode = mode; Game1.GameState = state;
            }
        }

        // One frame of the tutorial (the step check runs on the player's turn)
        static void Tick(double s = 0.1) { Game1.GameState = "partyturn"; Tutorial.Update((float)s, Point.Zero); }

        static string StepId => Tutorial.Current?.Id ?? "(none)";

        static void ExpectStep(string id, string after) => Expect(StepId == id, $"after {after}: step is {StepId}, expected {id}");

        static void GoTo(Architect a, Block b, Room r)
        {
            a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);
            a.Block = b; a.Room = r;
            if (r != null)
            {
                r.Architects.Add(a);
            }
            else
            {
                b.Architects.Add(a);
            }
        }

        static void TutorialTests()
        {
            // each goal, done straight from the world's state
            void Do(TutorialWorld.Camp c, string goal)
            {
                var me = Tutorial.Me;
                switch (goal)
                {
                    case "arm":
                        GoTo(me, c.Storehouse.Block, c.Storehouse.Rooms[0]); Tick();
                        Expect(StepId == "take", "in the storehouse it said " + StepId);
                        c.Storehouse.Rooms[0].Objects.Remove(c.Rack[0]); me.Inventory.Add(c.Rack[0]); Tick();
                        Expect(StepId == "hold", "carrying a weapon it said " + StepId);
                        me.Inventory.Remove(c.Rack[0]); me.MainHeldObject = c.Rack[0];
                        break;
                    case "trade":
                        GoTo(me, c.Stall.Block, c.Stall.Rooms[0]); Tick();
                        Expect(StepId == "trade", "in the stall it said " + StepId);
                        Expect(CompanionDirector.Wealth(me) >= c.Stock.Max(o => o.Value()), $"the purse ({CompanionDirector.Wealth(me)}) doesn't cover the stall ({c.Stock.Max(o => o.Value())})");
                        c.Stall.Rooms[0].Objects.Remove(c.Stock[0]); me.Inventory.Add(c.Stock[0]); c.Stall.AddMarketDebt(me, -c.Stock[0].Value()); Tick();
                        Expect(StepId == "pay" && !Tutorial.Finished.Contains("trade"), "owing for it, it said " + StepId);
                        c.Stall.ClearMarketDebts();
                        break;
                    case "path": PathScreen.Channel(me, PathScreen.Paths[0]); break;
                    case "spell":
                        GoTo(me, c.Library.Block, c.Library.Rooms[0]); Tick();
                        Expect(StepId == "tome", "in the library it said " + StepId);
                        c.Library.Rooms[0].Objects.Remove(c.Tome); me.Inventory.Add(c.Tome); Tick();
                        Expect(StepId == "read", "carrying the tome it said " + StepId);
                        Run("read_object", c.Tome); Tick();
                        Expect(me.SpellsKnown.Contains(c.Tome.SpecialKnowledge) && StepId == "cast", "reading the tome taught nothing: " + StepId);
                        Tutorial.Cast(me);
                        break;
                    case "shiba":
                        GoTo(me, c.Den.Block, null); Tutorial.TestPick("shiba"); Tick();
                        Expect(StepId == "den", "outside the den it said " + StepId);
                        GoTo(me, c.Den.Block, c.Den.Rooms[0]); Tick();
                        Expect(StepId == "pet", "in the den it said " + StepId);
                        Run("pet", c.Shiba);
                        break;
                    case "bandit":
                        GoTo(me, c.Shrine.Block, c.Shrine.Rooms[0]); Tick();
                        Expect(!c.Bandit.TutorialSickness, "the bandit is still held still with the player in the shrine");
                        Surrender.Yield(c.Bandit, me);
                        break;
                }
                Tick();
                Expect(Tutorial.Finished.Contains(goal), goal + " didn't count as done");
                GoTo(me, c.Head.Block, null); Tick();
            }

            foreach (var order in new[] { "arm trade path spell shiba bandit", "bandit shiba spell path trade arm", "spell bandit arm shiba trade path" })
            {
                Test($"tutorial: the six goals finish in any order ({order})", () => InCamp(c =>
                {
                    var world = W; var todo = order.Split(' ');
                    Expect(!CompanionDirector.HasWeapon(c.Player), "the player starts armed");
                    Expect(StepId == "(none)" || StepId == "intro", "it opened with " + StepId);
                    Tick(); ExpectStep("intro", "the start");
                    for (int i = 0; i < todo.Length; i++)
                    {
                        Do(c, todo[i]);
                        Expect(Tutorial.Finished.Count == i + 1, $"after {todo[i]}: {string.Join(",", Tutorial.Finished)}");
                        Expect(i == todo.Length - 1 || (Tutorial.TestFocus != null && !Tutorial.Finished.Contains(Tutorial.TestFocus)), "no next thing to do after " + todo[i]);
                        Expect(Tutorial.Current != null && !string.IsNullOrEmpty(Tutorial.Current.Text), "nothing to say after " + todo[i]);
                    }
                    ExpectStep("leave", "all six");
                    Expect(Tutorial.TryLeave(Tutorial.Me), "walking off the edge wasn't taken by the tutorial");
                    Tick();
                    Expect(!Tutorial.Active, "walking off the edge didn't end the tutorial");
                    Game1.GameWorld = world;   // (cleared on the way to world creation)
                    Expect(Game1.GameState == "driftrole" || Game1.GameState == "worldgenscreen", $"the end went to {Game1.GameState}, not Drift");
                    var left = TutorialWorld.Leftovers(W, c);
                    Expect(left.Count == 0, "the camp left traces in the world: " + string.Join(" | ", left.Take(6)));
                }));
            }

            Test("tutorial: the opening goes through the camp head, and the list can be picked from", () => InCamp(c =>
            {
                var me = Tutorial.Me;
                Tick(31); ExpectStep("move", "the intro");
                GoTo(me, c.Head.Block, null); Tick(); ExpectStep("wheel", "walking to the head");
                InteractionWheel.DebugOpen(c.Head, new Rectangle(1200, 700, 80, 80), new Point(1240, 740));
                Tick(); ExpectStep("ask", "the wheel on the head");
                Expect(InteractionWheel.DebugLabels.Contains("ask_for_work"), "no Ask for work on the head's wheel: " + string.Join(",", InteractionWheel.DebugLabels));
                InteractionWheel.Close();
                Run("ask_for_work", c.Head);
                Expect(DriftScreen.Open && DriftScreen.Mode == "job", "asking the head for work didn't open the job dialog");
                DriftScreen.Choose("more"); DriftScreen.Choose("take");
                Tick(); Expect(Tutorial.TestFocus == "arm", "after the job it pointed at " + Tutorial.TestFocus);
                Tutorial.TestPick("shiba"); Tick(); Expect(Tutorial.TestFocus == "shiba" && StepId == "search", $"picking the shiba gave {Tutorial.TestFocus}/{StepId}");
                string Line() => Tutorial.Current.Text;
                GoTo(me, c.District.DistrictMap.First(b => b.X == 3 && b.Z == 3), null); Tick(); Expect(Line() == Loc.T("tutorial.shiba.warmer"), "a step closer said " + Line());
                GoTo(me, c.Head.Block, null); Tick(); Expect(Line() == Loc.T("tutorial.shiba.colder"), "a step away said " + Line());
                // wandering somewhere else: it talks about that instead, then goes back
                GoTo(me, c.Library.Block, c.Library.Rooms[0]); Tick(); Expect(Tutorial.TestFocus == "spell", "in the library it was on " + Tutorial.TestFocus);
                GoTo(me, c.Library.Block, null); Tick(); Expect(Tutorial.TestFocus == "shiba", "back outside it forgot the pick: " + Tutorial.TestFocus);
            }));

            Test("tutorial: walking off early asks once, then lets you go", () => InCamp(c =>
            {
                var world = W;
                Tick();
                Expect(Tutorial.TryLeave(Tutorial.Me), "the edge wasn't handled");
                Tick();
                Expect(Tutorial.Active && Tutorial.Text(Tutorial.Me) == Loc.T("tutorial.leave_early"), "no word about leaving early");
                Tutorial.TryLeave(Tutorial.Me); Tick();
                Expect(!Tutorial.Active, "the second time didn't leave");
                Game1.GameWorld = world;
            }));

            Test("tutorial: the fight runs through every lesson before the bandit falters", () => InCamp(c =>
            {
                var me = c.Player; var b = c.Bandit;
                var sword = new Object(null, "shortsword", new EntityList<Material> { W.Metals[0] }, null);
                me.MainHeldObject = sword; sword.Owner = me;
                foreach (bool ignores in new[] { false, true })
                {
                    Tutorial.TestLesson(Tutorial.Lesson.React); Tutorial.TestFalter(false);
                    b.Energy = b.MaxEnergy;
                    GoTo(me, c.Shrine.Block, c.Shrine.Rooms[0]); Tick();
                    var seen = new List<Tutorial.Lesson>(); int strikes = 0;
                    Tutorial.Reacted();
                    while (!Tutorial.Faltered && strikes < 80)
                    {
                        Tick();
                        if (!seen.Contains(Tutorial.At)) seen.Add(Tutorial.At);
                        if (!ignores && Tutorial.At is (Tutorial.Lesson.Reposition or Tutorial.Lesson.Retract))
                        {
                            Expect(me.BodyParts.Max(p => p.Exposure) >= 50, $"{Tutorial.At} with nothing open");
                            Tutorial.Acted(me, "reposition", null); Tick();
                            if (!seen.Contains(Tutorial.At)) seen.Add(Tutorial.At);
                        }
                        foreach (var p in b.BodyParts) p.Integrity = 100;
                        var part = b.BodyParts.OrderByDescending(p => p.Exposure).First();
                        Tutorial.Struck(me, ignores ? null : part); strikes++;
                        part.TakeDamageFromObject(sword, 25, me, "slash");
                        Expect(b.IsAlive, "the bandit died mid-lesson");
                        Tick();
                    }
                    Expect(Tutorial.Faltered, "80 strikes and no end to it");
                    Expect(strikes >= 7, $"over in {strikes} strikes");
                    Expect(seen.Contains(Tutorial.Lesson.Reposition) && seen.Contains(Tutorial.Lesson.Aim) && seen.Contains(Tutorial.Lesson.Retract), "lessons seen: " + string.Join(",", seen));
                    Record($"tutorial: strikes in the fight ({(ignores ? "ignoring the lessons" : "following them")})", "INFO", strikes.ToString());
                }
            }));

            // the fight: real rules, can't be lost, the bandit falters first
            Test("tutorial: the player's energy never drops below 30% across 200 fights with the bandit", () => InCamp(c =>
            {
                var me = c.Player; var b = c.Bandit;
                var w = b.MainHeldObject;
                Need(w != null, "the bandit has no weapon");
                decimal lowest = decimal.MaxValue; int bled = 0, broken = 0;
                for (int f = 0; f < 200; f++)
                {
                    me.Energy = me.MaxEnergy; me.Bleeding = 0; me.Pain = 0;
                    foreach (var p in me.BodyParts) p.Integrity = 100;
                    for (int hit = 0; hit < 12; hit++)
                    {
                        var part = me.BodyParts[W.rnd.Next(me.BodyParts.Count)];
                        part.TakeDamageFromObject(w, 6 + W.rnd.Next(10), b, "slash");
                        lowest = Math.Min(lowest, me.Energy);
                        if (me.Bleeding > 0)
                        {
                            bled++;
                        }
                        if (me.BodyParts.Any(p => p.Integrity <= 0))
                        {
                            broken++;
                        }
                    }
                }
                Expect(lowest >= Math.Ceiling(me.MaxEnergy * 0.3m) - 1, $"energy fell to {lowest} of {me.MaxEnergy}");
                Expect(bled == 0, $"the player bled {bled} times");
                Expect(broken == 0, $"a body part broke {broken} times");
                Expect(me.IsAlive, "the player died");
            }));

            Test("tutorial: the bandit always falters before it can die", () => InCamp(c =>
            {
                var me = c.Player; var b = c.Bandit;
                var sword = new Object(null, "shortsword", new EntityList<Material> { W.Metals[0] }, null);
                me.MainHeldObject = sword; sword.Owner = me;
                for (int f = 0; f < 50; f++)
                {
                    b.Energy = b.MaxEnergy; b.IsAlive = true;
                    foreach (var p in b.BodyParts) p.Integrity = 100;
                    Tutorial.TestFalter(false);
                    GoTo(me, c.Shrine.Block, c.Shrine.Rooms[0]); Tutorial.TestLesson(Tutorial.Lesson.Finish);
                    for (int hit = 0; hit < 60 && !Tutorial.Faltered; hit++)
                    {
                        b.BodyParts[W.rnd.Next(b.BodyParts.Count)].TakeDamageFromObject(sword, 10 + W.rnd.Next(20), me, "slash");
                        Tick();
                        Expect(b.IsAlive && b.Energy > 0, $"fight {f}: the bandit died before faltering (energy {b.Energy})");
                    }
                    Expect(Tutorial.Faltered, $"fight {f}: 60 hits and the bandit never faltered (energy {b.Energy}/{b.MaxEnergy})");
                    Expect(Surrender.DemandChance(me, b) == 100, "a demand to a faltering bandit isn't certain");
                }
            }));

            Test("tutorial: the job dialog's answers all take the job; ordinary companion tips are held", () => InCamp(c =>
            {
                Tick(6); GoTo(c.Player, c.Head.Block, null); Tick(); Tick();
                foreach (var answer in new[] { "take", "sorry" })
                {
                    Tutorial.TestJob(false);
                    Quests.QuestRuntime.Interacted(c.Player, c.Head, DriftDirector.AskForWork);
                    Expect(DriftScreen.Open, "the dialog didn't open");
                    DriftScreen.Choose(answer);
                    Expect(!DriftScreen.Open && Tutorial.TestJobTaken, $"\"{answer}\" didn't take the job");
                }
                Expect(W.AllQuests.All(q => q?.Plan?.Seed == null || !q.Plan.Seed.Contains("tutorial")), "the tutorial's job became a quest");
                int before = Companion.TestQueued;
                Companion.Queue(c.Player, "rest", "a tip");
                Expect(Companion.TestQueued == before, "a companion tip got through during the tutorial");
            }));
        }
    }
}
