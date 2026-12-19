using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Quests
{
    public static partial class QuestPlayTest
    {
        enum Phase { Start, WaitWorld, Play, Done }
        static Phase _phase = Phase.Start;
        static int _frames, _idle, _settle;
        static IEnumerator<string> _co;
        static string _awaiting = "";
        static Location _dest; static District _destD;
        static int _travelFrames;
        static readonly StringBuilder _log = new();
        static int _pass, _fail;
        static readonly List<string> _fails = new();
        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;
        static Party P => W.GamePlayerAssociation.ActiveParty;
        static string Out => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "questplay.txt";
        static int Want => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_QP_N"), out var n) ? n : 5;

        static void Log(string s) { _log.AppendLine(s); Console.WriteLine("[questplay] " + s); }
        static void Check(bool ok, string what)
        {
            if (ok)
            {
                _pass++;
            }
            else
            {
                _fail++;
                _fails.Add(what);
            }
            Log($"  {(ok ? "PASS" : "FAIL")}: {what}");
        }

        static Game1 _game;
        public static void Tick(Game1 game)
        {
            _game = game;
            _frames++;
            if (PerfClock != null)
            {
                PerfFrames.Add(PerfClock.Elapsed.TotalMilliseconds);
                PerfClock.Restart();
            }
            switch (_phase)
            {
                case Phase.Start:
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                    StressCommon.InstallCrashLogger(Out + ".crash.txt", () => $"questplay, awaiting {_awaiting}");
                    Game1.SeedPrompt = Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") ?? "31337";
                    Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 220;
                    Autosave.EveryNLocations = 0;   // never write a save during the test
                    Game1.SwitchState("generatingworld", false);
                    _phase = Phase.WaitWorld;
                    return;

                case Phase.WaitWorld:
                    if (Game1.GameState != "choosegamemode" || W == null)
                    {
                        return;
                    }
                    if (Drift)
                    {
                        _co = DriftScript().GetEnumerator();
                        _phase = Phase.Play;
                        return;
                    } // (Drift/DriftPlayTest.cs: through the real mode screen)
                    BecomeAdventurer();
                    _co = Script().GetEnumerator();
                    _phase = Phase.Play;
                    return;

                case Phase.Play:
                    Play(game);
                    return;
            }
        }

        // the driver

        static bool Ready => Game1.GameState == "partyturn" && Game1.CommandBuilderStage == "none" && string.IsNullOrEmpty(Game1.StateToSwitchTo);

        static void Play(Game1 game)
        {
            if (Me != null && Me.IsAlive)
            {
                // the player can't die: this checks the quest, not the fight
                if (Me.Energy < Me.MaxEnergy * 0.6m)
                {
                    Me.Energy = Me.MaxEnergy;
                }
                Me.Bleeding = 0; Me.Pain = 0; Me.Bound = false; Me.UnconsciousCycles = 0; Me.DestabilizedCycles = 0; Me.HoldCycles = 0; Me.BlindCycles = 0; Me.FireSeconds = 0;
            }
            switch (Game1.GameState)
            {
                case "reaction":
                    if (_frames % 6 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.S);
                    }
                    return;
                case "messagereply":
                    if (_frames % 6 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.M);
                    }
                    return;
                case "exposition":
                    if (_frames % 15 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Space);
                    }
                    return;
                case "trypickup": case "trytake": case "trydrop": case "tryplace":
                    if (_frames % 20 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.D3);
                    }
                    return;   // (how many of a stack: all)
                case "savinggame": case "loadinggame": case "otherturn": return;
                case "choosegamemode":
                    if (Drift && _frames % 30 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.D);
                    }
                    return;
                case "driftrole":
                    if (_frames % 30 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.D1);
                    }
                    return;
                case "optionsmenu":
                    if (_frames % 30 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    return;
                case "gathering":
                    // the real gathering screen
                    if (_gatherDone != null && !_gatherDone() && ++_gatherFrames < 1500)
                    {
                        if (_frames % 12 == 0 && !GatherScreen.Swinging)
                        {
                            GatherScreen.DebugSwingOnTarget(_gatherKey);
                            GatherScreen.DebugStrikeNext = true;
                        }
                    } // (a swing, struck dead centre)
                    else if (_frames % 20 == 0)
                    {
                        // enough (or given up): leave the screen, and head back to town on the map
                        _gatherRegion = null; _leftTown = true;
                        if (_dest == null && _gatherHome != null)
                        {
                            _dest = _gatherHome;
                            _destD = _gatherHome.Districts[0];
                            _travelFrames = 0;
                        }
                        UIPreview.InjectKeys.Add(Keys.X);
                    }
                    return;
                case "travelmenu" when _gatherRegion != null:
                {
                    var gp = P;
                    gp.MapCursorX = _gatherRegion.X; gp.MapCursorZ = _gatherRegion.Z;
                    _leftTown = true;
                    if (++_travelFrames % 30 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.S);
                    }
                    if (_travelFrames > 3000)
                    {
                        Check(false, "never got to gather");
                        _gatherRegion = null;
                    }
                    return;
                }
                case "travelmenu":
                    if (_dest == null)
                    {
                        Log("  (on the world map with nowhere to go)");
                        _dest = Me.Location;
                        _destD = Me.District ?? Me.Location.Districts[0];
                    }
                    var p = P;
                    p.MapCursorX = _dest.Region.X; p.MapCursorZ = _dest.Region.Z; p.MapCursorDistrict = Math.Max(0, _dest.Districts.IndexOf(_destD));
                    if (++_travelFrames % 30 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Enter);
                        if (_travelFrames == 30)
                        {
                            Log($"    (map: cursor on {_dest.Name}, district {p.MapCursorDistrict} = {_destD?.Name})");
                        }
                    }
                    if (_travelFrames > 3000)
                    {
                        Check(false, $"travel to {_dest.Name} never happened (still on the map)");
                        Finish(game);
                    }
                    return;
            }
            if (Game1.GameState != "partyturn" && _seenStates.Add(Game1.GameState))
            {
                Log($"    (screen: {Game1.GameState} while {_awaiting})");
            }
            if (Game1.GameState != "partyturn")
            {
                if (++_idle == 30 && Game1.GameState != "optionsmenu")
                {
                    UIPreview.InjectKeys.Add(Keys.Escape);
                }
                if (_idle > 900)
                {
                    Check(false, $"stuck on screen '{Game1.GameState}' while {_awaiting}");
                    Finish(game);
                }
                return;
            }
            _idle = 0;
            if (_dest != null)
            {
                if (Me.Location == _dest && Me.District == _destD && Me.Block != null)
                {
                    _dest = null;
                    _destD = null;
                    _travelFrames = 0;
                }
                else if (Me.Location == _dest && Me.Block != null && _travelFrames > 0)
                {
                    _dest = null;
                    _destD = null;
                    _travelFrames = 0;
                    Log($"  (arrived in {Me.Location.Name}, district {Me.District?.Name})");
                }
            }
            if (!Ready)
            {
                return;
            }
            if (_settle-- > 0)
            {
                return;
            }
            LogSaid();
            foreach (var a in Game1.LoadedArchitects)
                if (a != null && a.IsAlive && (a.MainInteractionAppendage == null || a.OffInteractionAppendage == null) && _noHands.Add(a.ID))
                {
                    Log($"    (no {(a.MainInteractionAppendage == null ? "main" : "off")} hand set: {a.Name}, {a.Race?.Name}, {a.Profession}, transient {a.Transient}, quest guard {W.AllQuests.ToList().Any(q => q?.Plan?.Steps.Any(s => s.Obstacles.Any(o => o.Live.Contains(a.ID))) == true)})");
                }
            bool more;
            try { more = _co.MoveNext(); }
            catch (Exception ex)
            {
                Check(false, $"the test script threw {ex.GetType().Name}: {ex.Message} @ {ex.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}");
                more = false;
            }
            if (!more)
            {
                Finish(game);
                return;
            }
            _awaiting = _co.Current ?? "";
            _settle = 1;
        }

        static string Limbo()
        {
            var listed = new HashSet<Architect>(W.AllLocations.Where(l => l?.Districts != null).SelectMany(l => l.Districts).SelectMany(d => d.DistrictArchitects.Concat(d.ArchitectsToAdd)));
            var lost = W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.Location != null && !listed.Contains(a) && !Game1.LoadedArchitects.Contains(a)
                                                            && a.NextMigrationLocation == null && a.Unit == null && !P.Architects.Contains(a)).ToList();
            return $"{lost.Count} of {W.AllHistoricalArchitects.Count(a => a != null && a.IsAlive)} living people in history are in no district's list (e.g. {string.Join(", ", lost.Take(3).Select(a => $"{a.Name} [{a.Profession}, {a.Location?.Type}, bound {a.Bound}]"))})";
        }

        static void Finish(Game1 game)
        {
            if (_phase == Phase.Done)
            {
                return;
            }
            Log("limbo at the end: " + Limbo());
            _phase = Phase.Done;
            Autosave.EveryNLocations = Autosave.DefaultEveryNLocations;
            var head = new StringBuilder();
            head.AppendLine($"QUESTPLAY seed {Game1.SeedPrompt}: {_pass} passed, {_fail} failed");
            foreach (var f in _fails) head.AppendLine("  FAIL " + f);
            head.AppendLine();
            File.WriteAllText(Out, head.ToString() + _log);
            game.Exit();
        }

        static void BecomeAdventurer()
        {
            var chosen = W.AllHistoricalArchitects.Where(a => a.IsAlive && a.Location != null && W.HumanoidRaces.Contains(a.Race) && a.AssociatedQuest == null).OrderBy(a => a.ID).First();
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
            var metal = W.Metals.OrderBy(m => m.ID).FirstOrDefault() ?? W.Stones[0];
            chosen.MainHeldObject = new Object(null, "longsword", new EntityList<Material> { metal }, null);
            // what a quester carries: a pickaxe (gathering ore), a cup worth offering, coin for a toll
            chosen.Inventory.Add(new Object(null, "pickaxe", new EntityList<Material> { metal }, null));
            for (int i = 0; i < 4; i++) chosen.Inventory.Add(new Object(null, "small chalice", new EntityList<Material> { metal }, null));
            chosen.Wealth = Math.Max(chosen.Wealth, 2000);
            W.GameMode = "chronicle";
            // the player can't die
            Architect.TestEveryCycle = a => { if (a == chosen && a.IsAlive) { a.Energy = Math.Max(a.Energy, a.MaxEnergy); a.Bleeding = 0; a.Pain = 0; } };
            Game1.UpdateTravelButtons();
            _dest = chosen.Location; _destD = chosen.District ?? chosen.Location.Districts[0];
            Game1.SwitchState("travelmenu", false);
        }

        // actions

        static int _mark; static string _lastCmd; static int _loud;
        static Region _gatherRegion; static Func<bool> _gatherDone; static int _gatherKey, _gatherFrames;
        static Location _gatherHome; static bool _leftTown;
        static readonly HashSet<string> _seenStates = new() { "partyturn", "travelmenu", "exposition", "otherturn", "reaction", "messagereply", "savinggame", "loadinggame", "generatingworld", "choosegamemode", "mainscreen", "switchtotravelexposition" };
        static readonly HashSet<string> Quiet = new() { "basic_attack", "approach_target", "reposition" };
        static void Run(string cmd, params Entity[] subjects) { _mark = Game1.Announcements.Count; _lastCmd = cmd; Game1.RunCommandWithSubjects(cmd, subjects.ToList()); }
        static void LogSaid()
        {
            if (_lastCmd == null || (Quiet.Contains(_lastCmd) && _loud-- <= 0))
            {
                _lastCmd = null;
                return;
            }
            var said = Game1.Announcements.Skip(_mark).Select(a => a?.Data).Where(s => !string.IsNullOrWhiteSpace(s) && !s.StartsWith("O---")).Take(6).ToList();
            if (said.Count > 0)
            {
                Log($"    [{_lastCmd}] " + string.Join(" | ", said));
            }
            _lastCmd = null;
        }
        static string Recent(int n) => string.Join(" | ", Game1.Announcements.Skip(Math.Max(0, Game1.Announcements.Count - n)).Select(a => a?.Data).Where(s => !string.IsNullOrWhiteSpace(s)));

        static bool GoTo(Block b, Room r)
        {
            if (b == null)
            {
                return false;
            }
            Me.Room?.Architects.Remove(Me); Me.Block?.Architects.Remove(Me);
            Me.Block = b; Me.Room = r;
            if (r != null)
            {
                r.Architects.Add(Me);
            }
            else
            {
                b.Architects.Add(Me);
            }
            return true;
        }
        static bool GoTo(Architect a)
        {
            if (a == null)
            {
                return false;
            }
            var (lb, lr) = Listed(a);
            if (lb != null && (lb != a.Block || lr != a.Room) && _mismatch.Add(a.ID))
            {
                Log($"    (GAME BUG? {a.Name}'s fields say block {a.Block?.X},{a.Block?.Z} room {a.Room != null}, but they're listed in block {lb.X},{lb.Z} room {lr != null})");
            }
            if (lb == null && a.Block != null && _mismatch.Add(a.ID))
            {
                Log($"    (GAME BUG? {a.Name} isn't listed in any block or room of the loaded district - nobody can reach them)");
            }
            return lb != null ? GoTo(lb, lr) : a.Block != null && GoTo(a.Block, a.Room);
        }
        static readonly HashSet<int> _mismatch = new(), _closeLog = new(), _noHands = new();
        static (Block, Room) Listed(Architect t)
        {
            var d = Me.District;
            if (d == null)
            {
                return (null, null);
            }
            foreach (var b in d.DistrictMap)
            {
                if (b.Architects.Contains(t))
                {
                    return (b, null);
                }
                foreach (var s in b.Structures)
                {
                    foreach (var r in s.Rooms)
                    {
                        if (r.Architects.Contains(t))
                        {
                            return (b, r);
                        }
                    }
                }
            }
            return (null, null);
        }

        static void Close(Architect t)
        {
            // where they're really listed
            var (lb, lr) = Listed(t);
            if (lb != null && (lb != t.Block || lr != t.Room) && _mismatch.Add(t.ID))
            {
                Log($"    (GAME BUG? {t.Name}'s fields say block {t.Block?.X},{t.Block?.Z} room {t.Room != null}, but they're listed in block {lb.X},{lb.Z} room {lr != null})");
            }
            if (lb == null && _mismatch.Add(t.ID))
            {
                Log($"    (GAME BUG? {t.Name} isn't listed in any block or room of the loaded district - nobody can reach them)");
            }
            if (lb != null && (lb != Me.Block || lr != Me.Room))
            {
                GoTo(lb, lr);
            }
            else if (lb == null && (t.Block != Me.Block || t.Room != Me.Room))
            {
                GoTo(t);
            }
            Me.GetDistance(t);   // first contact sets where they stand
            int dist = Me.GetDistance(t);
            int reach = Math.Max(0, (Me.MainHeldObject?.IsWeapon == true ? Me.MainHeldObject.WeaponMaximumRange : 0));
            if (dist > reach)
            {
                Me.ModifyDistance(t, reach - dist);
            }
            if (_closeLog.Add(t.ID))
            {
                Log($"    (closing on {t.Name}: distance {Me.GetDistance(t)}, weapon {Me.MainHeldObject?.Name ?? Me.MainHeldObject?.Type ?? "none"} range {Me.MainHeldObject?.WeaponMaximumRange}, height {Me.YLevelInFeet} vs {t.YLevelInFeet}, same list {(Me.Room?.Architects ?? Me.Block.Architects).Contains(t)})");
            }
        }

        static (Block B, Room R, Architect Holder) Find(Object o)
        {
            foreach (var a in Game1.LoadedArchitects)
            {
                if (QuestLocate.Holds(a, o) && a.Block != null)
                {
                    return (a.Block, a.Room, a);
                }
            }
            var d = Me.District;
            if (d == null)
            {
                return (null, null, null);
            }
            foreach (var b in d.DistrictMap)
            {
                if (b.Objects.Contains(o) || b.BuriedObjects.Contains(o))
                {
                    return (b, null, null);
                }
                foreach (var s in b.Structures)
                {
                    foreach (var r in s.Rooms)
                {
                    if (r.Objects.Contains(o))
                    {
                        return (b, r, null);
                    }
                    foreach (var c in r.Objects)
                    {
                        if (c.ContainedObjects.Contains(o))
                        {
                            return (b, r, null);
                        }
                    }
                }
                }
            }
            return (null, null, null);
        }

        // the district of a location where an entity will be when it loads
        static District DistrictOf(Entity e) => e switch
        {
            Architect a when QuestLocate.OnTheRoad(a) => QuestLocate.Heading(a).Districts[0],   // where the world will set them down
            Architect a => a.District ?? a.Location?.Districts.FirstOrDefault(),
            Structure s => s.Block?.District,
            Object o when QuestLocate.Holder(o) is Architect h => h.District ?? h.Location?.Districts.FirstOrDefault(),
            Object o when QuestLocate.Item(o).Kept is Structure s => s.Block?.District,
            Object o when o.ConsoleDropLocation != null && QuestLocate.Item(o).At == o.ConsoleDropLocation => o.ConsoleDropLocation.Districts.FirstOrDefault(d => d.DistrictMap.Any(b => b.Objects.Contains(o))) ?? o.ConsoleDropLocation.Districts[0],
            Object o => QuestLocate.Item(o).At?.Districts.FirstOrDefault(d => d.DistrictMap.Any(b => b.Objects.Contains(o) || b.Structures.Any(s => s.Rooms.Any(r => r.Objects.Contains(o))))) ?? QuestLocate.Item(o).At?.Districts.FirstOrDefault(),
            _ => null,
        };

        static IEnumerable<string> Travel(Location l, District d)
        {
            if (l == null)
            {
                yield break;
            }
            d ??= l.Districts[0];
            if (Me.Location == l && Me.District == d)
            {
                yield break;
            }
            Log($"  travelling to {l.Name} ({l.Type}), district {d.Name}");
            // a player can't walk away mid-fight: deal with whoever is on them first
            foreach (var s in ClearAttackers()) yield return s;
            var edge = Me.District.DistrictMap[3 * 7 + 0];   // west edge, middle
            GoTo(edge, null);
            _dest = l; _destD = d; _travelFrames = 0;
            Me.Move("west");
            if (Me.CooldownCycles > 0)
            {
                Game1.IncrementAndCycleWorld();
            }
            yield return "walk off the edge";
            if (_dest != null && Game1.GameState == "partyturn")
            {
                Me.Move("west");
                if (Me.CooldownCycles > 0)
                {
                    Game1.IncrementAndCycleWorld();
                }
            }
            yield return "walk off the edge (again)";
            for (int i = 0; i < 50 && _dest != null && Game1.GameState == "partyturn" && _travelFrames == 0 && !(Me.Location == l && Me.District == d); i++)
            {
                // still standing here: the walk off the edge didn't take - say why and try again
                if (i == 0)
                {
                    Log($"    (didn't leave: combat {Me.CombatCycles}, block {Me.Block?.X},{Me.Block?.Z}, room {Me.Room != null}, moving {Me.CurrentlyMovingPlace}; game said: {Recent(3)})");
                }
                foreach (var s in ClearAttackers()) yield return s;
                GoTo(Me.District.DistrictMap[3 * 7 + 0], null);
                Me.Move("west");
                if (Me.CooldownCycles > 0)
                {
                    Game1.IncrementAndCycleWorld();
                }
                yield return "walk off the edge (retry)";
                if (_travelFrames == 0 && Game1.GameState == "partyturn")
                {
                    Me.Move("west");
                    if (Me.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    yield return "walk off the edge (retry 2)";
                }
            }
            for (int i = 0; i < 50 && _dest != null; i++) yield return "travelling";
            // a location with several districts
            if (Me.Location != l)
            {
                Check(false, $"travel to {l.Name} failed (in {Me.Location?.Name}, state {Game1.GameState}, in combat {Me.CombatCycles}, block {Me.Block?.X},{Me.Block?.Z}). Game said: {Recent(5)}");
            }
            else if (Me.District != d)
            {
                Log($"  (landed in district {Me.District?.Name}, wanted {d.Name} - going round on the map to it)");
                for (int tries = 0; tries < 2 && Me.District != d && Me.Location == l; tries++)
                {
                    foreach (var s in ClearAttackers()) yield return s;
                    GoTo(Me.District.DistrictMap[3 * 7 + 0], null);
                    _dest = l; _destD = d; _travelFrames = 0;
                    Me.Move("west");
                    if (Me.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    yield return "walk off the edge (to the other district)";
                    for (int i = 0; i < 50 && _dest != null; i++) yield return "travelling";
                }
                if (Me.District != d)
                {
                    Log($"  (still in district {Me.District?.Name})");
                }
            }
        }

        static IEnumerable<string> Fight(Architect t, Func<bool> done, int turns = 80, bool chase = true)
        {
            _loud = 4;   // say what the first blows did
            for (int i = 0; i < turns && !done() && t.IsAlive; i++)
            {
                if (chase)
                {
                    foreach (var s in Chase(t)) yield return s;
                }
                if (Listed(t).Item1 == null)
                {
                    break;
                }
                Close(t);
                Run("basic_attack", t);
                yield return $"fighting {t.Name}";
            }
        }

        static IEnumerable<string> Chase(Architect t)
        {
            if (Listed(t).Item1 != null || !t.IsAlive)
            {
                yield break;
            }
            for (int day = 0; day < 12 && QuestLocate.OnTheRoad(t); day += 2)
            {
                // on the road
                if (day == 0)
                {
                    Log($"    ({t.Name} fled, heading for {QuestLocate.Heading(t)?.Name}{(t.Unit != null && t.Location == null ? " (travelling the map)" : "")} - following; journal says: {P.Intrigue.LastOrDefault()?.Data})");
                }
                W.ProgressDays(2, true);
            }
            if (!QuestLocate.Reachable(t))
            {
                Log($"    ({t.Name} fled and can't be found: location {t.Location?.Name}, district {t.District?.Name}, heading {t.NextMigrationLocation?.Name})");
                yield break;
            }
            Log($"    ({t.Name} fled to {t.Location.Name}, district {t.District?.Name} - following)");
            foreach (var s in Travel(t.Location, t.District)) yield return s;
            for (int tries = 0; tries < 3 && Listed(t).Item1 == null && Me.District == t.District; tries++)
            {
                if (tries > 0)
                {
                    W.ProgressDays(1, true); // (still on their way in: give it a day)
                }
                // they arrived while we stood here
                var away = W.AllLocations.Where(l => l != Me.Location && l.Region != null && l.Districts.Count > 0 && W.SettlementTypes.Contains(l.Type))
                                         .OrderBy(l => Math.Abs(l.Region.X - Me.Location.Region.X) + Math.Abs(l.Region.Z - Me.Location.Region.Z)).FirstOrDefault();
                var back = (t.Location, t.District);
                Log($"    ({t.Name} arrived after we did - stepping out to {away?.Name} and back)");
                foreach (var s in Travel(away, away?.Districts[0])) yield return s;
                foreach (var s in Travel(back.Location, back.District)) yield return s;
                if (Listed(t).Item1 == null)
                {
                    Log($"    (still not here: their district {t.District?.Name} (ours {Me.District?.Name}), on its list {t.District?.DistrictArchitects.Contains(t)}, waiting to be added {t.District?.ArchitectsToAdd.Contains(t)}, loaded {Game1.LoadedArchitects.Contains(t)}, block {(t.Block == null ? "none" : t.Block.District?.Location?.Name + "/" + t.Block.District?.Name)}, room {t.Room != null}, unit {t.Unit?.TargetLocation?.Name}, migrating {t.NextMigrationLocation?.Name})");
                }
            }
        }

        static IEnumerable<string> ClearAttackers()
        {
            for (int round = 0; round < 12; round++)
            {
                var foe = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && a != Me && a.UnconsciousCycles == 0 && !P.Architects.Contains(a) && !a.Bound
                                                            && (a.TargetArchitect == Me || (Me.CombatCycles > 0 && a.Block == Me.Block && a.Room == Me.Room && a.CombatCycles > 0)))
                                                .OrderBy(a => a.Block == Me.Block ? 0 : 1).ThenBy(a => a.ID).FirstOrDefault();
                if (foe == null)
                {
                    break;
                }
                Log($"    (fighting off {foe.Name}, {foe.Profession})");
                foreach (var s in Fight(foe, () => !foe.IsAlive || foe.UnconsciousCycles > 0, 60, chase: false)) yield return s;   // (someone who runs off is gone: no chase)
            }
            // and let the fight wind down
            for (int i = 0; i < 20 && Me.CombatCycles > 0; i++) { Run("reposition"); yield return "catching breath"; }
        }

        static IEnumerable<string> Pass(Func<bool> until, int turns = 12)
        {
            for (int i = 0; i < turns && !until(); i++) { Run("reposition"); yield return "letting time pass"; }
        }

        // the script

        // LIGHTREALM_QP_TOMB=1: frame timing inside the most crowded tomb (the tomb lag)
        public static System.Diagnostics.Stopwatch PerfClock;
        public static List<double> PerfFrames;
        static IEnumerable<string> TombPerf()
        {
            yield return "arrive";
            var tombs = W.AllLocations.Where(l => l != null && l.Type == "tomb" && l.Districts.Count > 0 && l.Region != null).ToList();
            Location tomb = tombs.OrderByDescending(l => W.AllHistoricalArchitects.Count(a => a != null && a.Location == l)).FirstOrDefault();
            if (tomb == null)
            {
                Check(false, "no tomb");
                yield break;
            }
            Log($"tomb {tomb.Name}: {W.AllHistoricalArchitects.Count(a => a != null && a.Location == tomb)} people say they're here ({W.AllHistoricalArchitects.Count(a => a != null && a.Location == tomb && !a.IsAlive)} dead)");
            foreach (var s in Travel(tomb, tomb.Districts[0])) yield return s;
            var st = Me.District.DistrictMap.SelectMany(b => b.Structures).OrderByDescending(s => s.Rooms.Sum(r => r.Architects.Count + r.Objects.Count)).FirstOrDefault();
            if (st == null)
            {
                Check(false, "no structure in the tomb");
                yield break;
            }
            var room = st.Rooms.OrderByDescending(r => r.Architects.Count + r.Objects.Count).First();
            int Deep(Object o, int depth = 0) => depth > 6 || o == null ? 0 : 1 + o.ContainedObjects.Sum(c => Deep(c, depth + 1));
            Log($"loaded: {Game1.LoadedArchitects.Count} architects ({Game1.LoadedArchitects.Count(a => a != null && !a.IsAlive)} dead); structure rooms {st.Rooms.Count}; busiest room: {room.Architects.Count} people, {room.Objects.Count} objects ({room.Objects.Sum(o => Deep(o))} with contents), crypt {room.IsCrypt}");
            Log($"all rooms: {st.Rooms.Sum(r => r.Architects.Count)} people, {st.Rooms.Sum(r => r.Objects.Count)} objects ({st.Rooms.Sum(r => r.Objects.Sum(o => Deep(o)))} with contents)");
            GoTo(room.Structure.Block, room);
            yield return "in the room";
            {
                var dead = Game1.LoadedArchitects.Where(a => a != null && !a.IsAlive).ToList();
                var alive = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive).ToList();
                var sw0 = System.Diagnostics.Stopwatch.StartNew();
                for (int k = 0; k < 10; k++) foreach (var a in dead) a.UpdateSelfActionsAndSuch();
                double tDead = sw0.Elapsed.TotalMilliseconds / 10; sw0.Restart();
                for (int k = 0; k < 10; k++)
                {
                    foreach (var a in alive)
                    {
                        if (a != Me)
                        {
                            a.UpdateSelfActionsAndSuch();
                        }
                    }
                }
                double tAlive = sw0.Elapsed.TotalMilliseconds / 10; sw0.Restart();
                for (int k = 0; k < 10; k++) Game1.UpdateNonPlayerWorld();
                double tWorld = sw0.Elapsed.TotalMilliseconds / 10;
                Log($"per cycle: dead updates {tDead:0.00} ms ({dead.Count}), alive {tAlive:0.00} ms ({alive.Count}), world {tWorld:0.00} ms");
                Log($"settled corpses {dead.Count(Game1.SettledCorpse)}; not: broadcast {dead.Count(a => !a.BroadcastedDeathMessage)}, burning {dead.Count(a => a.FireSeconds > 0)}, cause '{dead.FirstOrDefault(a => !Game1.SettledCorpse(a))?.DeathCause}' / '{dead.FirstOrDefault(a => !Game1.SettledCorpse(a))?.MostRecentHPLossReason}'");
                // one real wait, timed in parts
                var sw1 = System.Diagnostics.Stopwatch.StartNew();
                int steps = 0; int idx0 = Game1.ArchitectIndex; double c0 = W.Cycle;
                for (int k = 0; k < 2000 && W.Cycle < c0 + 20; k++) { Game1.IncrementAndCycleWorld(); steps++; }
                Log($"20 world cycles by IncrementAndCycleWorld alone: {sw1.Elapsed.TotalMilliseconds:0.0} ms, {steps} steps");
                double T(Action f) { var s2 = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 20; k++) f(); return s2.Elapsed.TotalMilliseconds / 20; }
                Log($"per call: RoomWatch {T(RoomWatch.Cycle):0.00} ms, Timeline {T(Timeline.OnWorldCycle):0.00} ms, realm tick {T(Realms.RealmRuntime.Tick):0.00} ms, world {T(Game1.UpdateNonPlayerWorld):0.00} ms, quest tick {T(QuestRuntime.Tick):0.00} ms");
            }
            for (int pass = 0; pass < 2; pass++)
            {
                PerfFrames = new List<double>(); PerfClock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 120; i++) yield return "idle frames";
                Log($"idle frames ({(pass == 0 ? "first" : "second")}): avg {PerfFrames.Average():0.0} ms, max {PerfFrames.Max():0.0} ms over {PerfFrames.Count}");
                PerfFrames = new List<double>(); PerfClock = System.Diagnostics.Stopwatch.StartNew();
                var sw = System.Diagnostics.Stopwatch.StartNew(); ulong c0 = (ulong)W.Cycle;
                for (int i = 0; i < 15; i++) { Run("wait", Entity.Transient(Loc.En("command_processor.ten_seconds"))); yield return "waiting"; }
                Log($"15 waits: {sw.Elapsed.TotalMilliseconds:0} ms, {(ulong)W.Cycle - c0} cycles; frames avg {PerfFrames.Average():0.0} ms, max {PerfFrames.Max():0.0} ms over {PerfFrames.Count}");
            }
            PerfClock = null;
        }

        // LIGHTREALM_QP_AUDIT=1
        static IEnumerable<string> QuestAudit()
        {
            QuestModules.EnsureReady();
            yield return "arrive";
            string Counts()
            {
                var all = W.AllQuests.ToList().Where(q => q?.Plan != null).ToList();
                var waiting = all.Where(q => q.Plan.State == "waiting").ToList();
                var hooks = waiting.Select(q => QuestLocate.Live(q.Plan.HookId)).ToList();
                int here = waiting.Count(q => QuestLocate.Live(q.Plan.HookId) is Architect h && h.Location == Me.Location);
                int loaded = waiting.Count(q => QuestLocate.Live(q.Plan.HookId) is Architect h && Game1.LoadedArchitects.Contains(h));
                int inSettlement = waiting.Count(q => QuestLocate.Live(q.Plan.HookId) is Architect h && h.Location != null && W.SettlementTypes.Contains(h.Location.Type));
                return $"quests {all.Count} (waiting {waiting.Count}, active {all.Count(q => q.Plan.State == "active")}); hooks alive {hooks.Count(h => h is Architect a && a.IsAlive)}, in a settlement {inSettlement}, in this town {here}, in this district now {loaded}; queued {W.QuestsQueued}, made {W.SuccessfulQuests}, failed to make {W.FailedQuests}, side quests on {W.AllowSideQuests}";
            }
            Log($"start ({Me.Location?.Name}): " + Counts());
            Log("  waiting seeds: " + string.Join(", ", W.AllQuests.ToList().Where(q => q?.Plan?.State == "waiting").GroupBy(q => q.Plan.Seed.Split(':')[0]).Select(g => g.Key + " " + g.Count())));
            for (int m = 1; m <= 12; m++)
            {
                W.ProgressDays(28, true);
                if (m % 3 == 0)
                {
                    Log($"after {m} months: " + Counts());
                }
                yield return "months";
            }
            int tries = 0, made = 0;
            for (int i = 0; i < 40; i++)
            {
                tries++;
                if (QuestGen.TryMake(W) != null)
                {
                    made++;
                }
            }
            Log($"QuestGen.TryMake now: {made} of {tries} succeed");
        }

        // LIGHTREALM_QP_FORT=1: a faction's fort or bastion is held, and stocked
        static IEnumerable<string> FortCheck()
        {
            yield return "arrive";
            var forts = W.AllLocations.Where(l => l != null && l.Region != null && l.Districts.Count > 0 && FactionGarrison.Owner(l) != null).ToList();
            Log($"faction forts/bastions: {forts.Count} ({forts.Count(l => l.Type == "bastion")} bastions); factions {W.AllFactions.Count}, members {W.AllFactions.Sum(f => f.SatelliteGroups.Sum(g => g.Architects.Count))}");
            var fort = forts.OrderByDescending(l => l.Type == "bastion").FirstOrDefault();
            if (fort == null)
            {
                Check(false, "no faction fort in this world");
                yield break;
            }
            foreach (var s in Travel(fort, fort.Districts[0])) yield return s;
            var guards = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && a.HomeLocation == fort && a.OppositionTags.Contains("intruders")).ToList();
            foreach (var g in guards)
                Log($"  {g.Name}: level {g.Level} {g.Race?.Name}, armour {g.Clothing.Count(c => c != null && c.Materials.FirstOrDefault()?.Type == "metal")} metal pieces, weapon {g.MainHeldObject?.Name ?? g.MainHeldObject?.Type ?? "none"} ({g.MainHeldObject?.Rarity}), carrying {g.Inventory.Count} ({string.Join(", ", g.Inventory.Take(4).Select(i => i.Name ?? i.Type))})");
            Check(guards.Count(g => g.Level >= FactionGarrison.MinLevel(fort)) >= FactionGarrison.Wanted(fort), $"{fort.Name} ({fort.Type}) is held by {FactionGarrison.Wanted(fort)}+ guards of level {FactionGarrison.MinLevel(fort)}+ (found {guards.Count(g => g.Level >= FactionGarrison.MinLevel(fort))})");
            var rooms = Me.District.DistrictMap.SelectMany(b => b.Structures).Where(s => s.Type == fort.Type).SelectMany(s => s.Rooms).ToList();
            var magic = rooms.SelectMany(r => r.Objects).Where(o => o != null && (o.Imbuements.Count > 0 || (o.Rarity != null && o.Rarity != "common"))).ToList();
            Log($"  stores: {rooms.Count} rooms, {magic.Count} magical/rare things ({string.Join(", ", magic.Take(6).Select(o => o.Name ?? o.Type))})");
            Check(magic.Count >= rooms.Count / 2, "the fort keeps a good store of magical loot");
            Log("  history: " + W.HistoricalEvents.LastOrDefault(e => e.EventData.Contains("to hold " + fort.Name))?.EventData);
        }

        static IEnumerable<string> Script()
        {
            if (Environment.GetEnvironmentVariable("LIGHTREALM_QP_FORT") == "1")
            {
                foreach (var s in FortCheck()) yield return s;
                yield break;
            }
            if (Environment.GetEnvironmentVariable("LIGHTREALM_QP_TOMB") == "1")
            {
                foreach (var s in TombPerf()) yield return s;
                yield break;
            }
            if (Environment.GetEnvironmentVariable("LIGHTREALM_QP_AUDIT") == "1")
            {
                foreach (var s in QuestAudit()) yield return s;
                yield break;
            }
            QuestModules.EnsureReady();
            yield return "arrive";
            // quests to play: one of each kind of first step where possible
            var pool = W.AllQuests.ToList().Where(q => q?.Plan != null && q.Plan.State == "waiting").ToList();
            // LIGHTREALM_QP_SEED=warfront
            string only = Environment.GetEnvironmentVariable("LIGHTREALM_QP_SEED");
            if (!string.IsNullOrEmpty(only))
            {
                pool = pool.Where(q => q.Plan.Seed.StartsWith(only + ":")).ToList();
                var make = QuestGen.Seeds.FirstOrDefault(s => s.Id == only).Make;
                for (int i = 0; i < 40 && make != null && pool.Count < Want; i++)
                {
                    var s = make(W);
                    if (s == null)
                    {
                        continue;
                    }
                    var n = QuestGen.BuildFrom(W, s, only);
                    if (n != null)
                    {
                        W.AllQuests.Add(n);
                        pool.Add(n);
                    }
                }
                Log($"only '{only}' quests: {pool.Count}");
            }
            for (int i = 0; i < 60 && pool.Count < Want * 3 && string.IsNullOrEmpty(only); i++)
            {
                var n = QuestGen.TryMake(W);
                if (n != null)
                {
                    W.AllQuests.Add(n);
                    pool.Add(n);
                }
            }
            var picks = pool.GroupBy(q => q.Plan.Steps[0].Objective).Select(g => g.OrderByDescending(q => q.Plan.Steps.Count).First())
                            .Concat(pool.OrderByDescending(q => q.Plan.Steps.Count)).Distinct().Take(Want).ToList();
            Log($"world: {W.AllQuests.Count} quests ({pool.Count} waiting). Playing {picks.Count}.");
            Log("limbo after worldgen: " + Limbo());
            int qn = 0;
            foreach (var q in picks)
            {
                qn++;
                Log("");
                Log($"QUEST {qn}: {q.Plan.Seed}");
                for (int i = 0; i < q.Plan.Steps.Count; i++) Log($"  plan {i + 1}. {q.Plan.Steps[i].Objective} [{(q.Plan.Steps[i].Link == "" ? "first" : q.Plan.Steps[i].Link)}] {q.Plan.Steps[i].Journal}  obstacles: {string.Join(",", q.Plan.Steps[i].Obstacles.Select(o => o.Module))}");
                foreach (var s in PlayQuest(q)) yield return s;
                if (q.Plan.State == "active")
                {
                    QuestRuntime.Fail(q, "test moved on");
                }
            }
        }

        static IEnumerable<string> PlayQuest(Quest q)
        {
            if (q.Plan.HookModule == "document")
            {
                var doc = QuestLocate.Live(q.Plan.HookId) as Object;
                if (doc == null)
                {
                    Log("  (INFO: the note was lost before we got there)");
                    yield break;
                }
                foreach (var s in Travel(QuestLocate.Item(doc).At, DistrictOf(doc))) yield return s;
                var (db, dr, dh) = Find(doc);
                Check(db != null, $"the note ({doc.Name}) is where it was left: {QuestLocate.Where(doc)}");
                if (db == null)
                {
                    yield break;
                }
                GoTo(db, dr);
                var box = (dr?.Objects ?? db.Objects).FirstOrDefault(x => x.ContainedObjects.Contains(doc));
                if (box != null)
                {
                    Run("take_item_from", doc, box);
                }
                else
                {
                    Run("pick_up_item", doc);
                }
                yield return "picking up the note";
                Run("read_object", doc);
                yield return "reading the note";
                Check(q.Plan.State == "active", "reading the note started the quest");
                if (q.Plan.State != "active")
                {
                    yield break;
                }
                foreach (var s in Steps(q)) yield return s;
                yield break;
            }
            var hook = QuestLocate.Live(q.Plan.HookId) as Architect;
            if (hook == null || !hook.IsAlive)
            {
                Log("  (INFO: the one who asked died before we got there - the quest goes with them)");
                yield break;
            }
            // go to them, find them, talk
            foreach (var s in Travel(hook.Location, hook.District ?? hook.Location.Districts[0])) yield return s;
            if (q.Plan.State != "waiting")
            {
                Log($"  (INFO: the quest ended before we met the hook: {q.Plan.EndedEarly ?? q.Plan.State})");
                yield break;
            }
            Check(Game1.LoadedArchitects.Contains(hook) && hook.Block != null, $"the one who needs help ({hook.Name}) is there when their district loads");
            if (!GoTo(hook))
            {
                yield break;
            }
            yield return "beside the hook";
            foreach (var s in Pass(() => { if (!QuestLocate.Together(Me, hook)) GoTo(hook); return q.Plan.SightSaid; }, 8)) yield return s;
            Check(q.Plan.SightSaid, "what you notice about them was said when you came near");
            int intrigue = P.Intrigue.Count;
            GoTo(hook);   // (they may have wandered a step while we waited)
            Run("greet", hook);
            yield return "greeting the hook";
            Check(q.Plan.State == "active", "greeting them started the quest");
            if (q.Plan.State != "active")
            {
                yield break;
            }
            Check(P.Intrigue.Any(t => t.AttachedQuest == q), "the journal got a line");
            var place0 = QuestModules.Objective(q.Plan.Steps[0].Objective).Place(StepCtx.For(q, q.Plan.Steps[0]));
            Check(place0 == null || P.CurrentlyMarkedRegions.Contains(place0.Region), "the place they named is marked on the map");
            foreach (var s in Steps(q)) yield return s;
        }

        static IEnumerable<string> Steps(Quest q)
        {
            // each step, for real
            int guard = 0;
            while (q.Plan.State == "active" && guard++ < 8)
            {
                var st = q.Plan.Step; int at = q.Plan.Current;
                Log($"  step {at + 1}: {st.Objective} - {st.Journal}");
                foreach (var s in DoStep(q, st)) yield return s;
                foreach (var s in Pass(() => q.Plan.Current != at || q.Plan.State != "active")) yield return s;
                Check(q.Plan.Current != at || q.Plan.State == "done", $"step {at + 1} ({st.Objective}) completed by playing it{(q.Plan.State == "failed" ? " (quest FAILED: " + st.FailReason + ")" : "")}");
                if (q.Plan.Current == at && q.Plan.State == "active")
                {
                    yield break;
                }
            }
            Check(q.Plan.State == "done", "the quest finished");
            if (q.Plan.EndedEarly != null)
            {
                Log($"  (ended early: {q.Plan.EndedEarly})");
            }
            if (q.Plan.Finale == "drift")
            {
                foreach (var s in DriftJobFinished(q)) yield return s;
            }
            else if (q.Plan.Finale == "journey")
            {
            } // (Drift/JourneyPlayTest.cs checks a leg's ending)
            else
            {
            var crystal = QuestLocate.Live(q.Plan.CrystalId) as Object;
            Check(crystal != null && QuestLocate.Holds(Me, crystal), "the invocation crystal manifested in the player's hands");
            }
            Check(!P.Intrigue.Any(t => t.AttachedQuest == q), "the journal let go of the finished quest");
        }

        static bool Moved(Quest q, QuestStep st) => q.Plan.State != "active" || q.Plan.Step == null || !q.Plan.Step.AllWays().Contains(st);

        static readonly HashSet<string> Playable = new() { "recover", "return", "deliver", "kill", "capture", "free", "persuade", "confront", "device", "repair", "network", "hold",
                                                           "mark", "raze", "burn_one", "strip", "offer", "craft", "gather", "recoverdoc", "lay", "reach", "subdue", "talk", "clear" };

        static IEnumerable<string> DoStep(Quest q, QuestStep st)
        {
            var c = StepCtx.For(q, st);
            var m = QuestModules.Objective(st.Objective);
            var place = m.Place(c);
            Entity target = st.Objective switch
            {
                "recover" => c.E("item"), "free" => c.E("captive"), "kill" or "capture" or "persuade" or "confront" => c.E("target"), "device" => c.E("device"),
                "return" or "deliver" => c.E("to"), "talk" => c.E("who"), "repair" => c.E("device"), "network" => c.E("device"), "recoverdoc" => c.E("item"),
                "mark" or "raze" or "strip" or "hold" => c.E("structure") ?? c.E("place"),
                "lay" => c.E("at"),
                _ => c.E("item") ?? c.E("target"),
            };
            var d = DistrictOf(target) ?? (c.E<Structure>("structure") is Structure ts ? ts.Block?.District : null) ?? place?.Districts.FirstOrDefault();
            if (st.Objective == "gather")
            {
                foreach (var s in PlaceStep(q, st, c)) yield return s;
                yield break;
            } // (out in the wild: no town to go to)
            if (st.Objective == "repair" && c.E<Object>("part") is Object pt && !Devices.HasPart(Me, c.E<Object>("device"), st))
            {
                foreach (var s in PlaceStep(q, st, c)) yield return s;
                yield break;
            } // (the part first)
            Log($"    (target {target?.GetType().Name} {target?.Name}; place {place?.Name}; district {d?.Name} of {d?.Location?.Name})");
            foreach (var s in Travel(place, d)) yield return s;
            yield return "arrived";

            // someone on the move: find them first (the obstacles are around them)
            if (target is Architect mover)
            {
                foreach (var s in Chase(mover)) yield return s;
            }
            foreach (var o in st.Obstacles.Where(o => o.Module is not ("ambush" or "waves" or "pylons" or "gatekeeper" or "lockeddoor")))
                Check(o.Live.Count > 0, $"{o.Module} is in place around the objective ({o.Live.Count})");
            foreach (var s in Obstacles(q, st)) yield return s;

            switch (st.Objective)
            {
                case "recover":
                {
                    var item = c.E<Object>("item");
                    var (b, r, holder) = Find(item);
                    Check(b != null, $"{item?.Name} is really where the directions said ({QuestLocate.Where(item)})");
                    if (b == null && QuestLocate.Holder(item) is Architect hh)
                    {
                        Log($"    (holder {hh.Name}: location {hh.Location?.Name}, district {hh.District?.Name}, listed in it {hh.District?.DistrictArchitects.Contains(hh)}, loaded {Game1.LoadedArchitects.Contains(hh)}, block {hh.Block != null}, migrating to {hh.NextMigrationLocation?.Name}; we're in {Me.District?.Name})");
                    }
                    if (b == null)
                    {
                        yield break;
                    }
                    if (holder != null && !P.Architects.Contains(holder))
                    {
                        // someone carries it: beat them until they give it up (or fall), then pick it up
                        foreach (var s in Fight(holder, () => !QuestLocate.Holds(holder, item) || CaptureObjective.Defeated(holder), 150)) yield return s;
                        foreach (var s in Pass(() => !QuestLocate.Holds(holder, item), 8)) yield return s;
                        var (b2, r2, h2) = Find(item);
                        Check(h2 == null && b2 != null, $"{holder.Name} gave up {item.Name} once beaten ({(holder.IsAlive ? "alive" : "dead")})");
                        if (b2 == null || h2 != null)
                        {
                            yield break;
                        }
                        GoTo(b2, r2);
                        Run("pick_up_item", item);
                        yield return "picking it up";
                    }
                    else
                    {
                        GoTo(b, r);
                        if (r == null && b.BuriedObjects.Contains(item))
                        {
                            Run("dig");
                            yield return "digging it up";
                            Check(b.Objects.Contains(item), $"digging turned up {item.Name}");
                        }
                        var box = (r?.Objects ?? b.Objects).FirstOrDefault(x => x.ContainedObjects.Contains(item));
                        if (box != null)
                        {
                            Run("take_item_from", item, box);
                        }
                        else
                        {
                            Run("pick_up_item", item);
                        }
                        yield return "picking it up";
                    }
                    Check(QuestLocate.Holds(Me, item), $"the player now holds {item.Name}");
                    break;
                }
                case "return":
                case "deliver":
                {
                    var to = c.E<Architect>("to"); var item = c.E<Object>("item");
                    Check(Game1.LoadedArchitects.Contains(to), $"{to?.Name} is there to receive it");
                    if (!GoTo(to))
                    {
                        yield break;
                    }
                    if (!QuestLocate.Holds(Me, item))
                    {
                        Check(false, $"the player doesn't have {item?.Name} to give");
                        yield break;
                    }
                    Run("give_item", item, to);
                    yield return "giving it";
                    break;
                }
                case "kill":
                {
                    var t = c.E<Architect>("target");
                    if (t != null)
                    {
                        foreach (var s in Chase(t)) yield return s;
                    }
                    Check(t != null && Game1.LoadedArchitects.Contains(t), $"{t?.Name} is there");
                    if (t == null || !Game1.LoadedArchitects.Contains(t))
                    {
                        yield break;
                    }
                    Log($"    ({t.Name}: level {t.Level}, energy {t.Energy}/{t.MaxEnergy}; player level {Me.Level})");
                    foreach (var s in Fight(t, () => !t.IsAlive, 300)) yield return s;
                    Check(!t.IsAlive, $"{t.Name} was killed in the fight (their energy now {t.Energy}/{t.MaxEnergy}, unconscious {t.UnconsciousCycles}, same block {t.Block == Me.Block})");
                    break;
                }
                case "capture":
                {
                    var t = c.E<Architect>("target");
                    if (t != null)
                    {
                        foreach (var s in Chase(t)) yield return s;
                    }
                    Check(t != null && Game1.LoadedArchitects.Contains(t), $"{t?.Name} is there");
                    if (t == null || !Game1.LoadedArchitects.Contains(t))
                    {
                        yield break;
                    }
                    Log($"    ({t.Name}: level {t.Level}, energy {t.Energy}/{t.MaxEnergy}; player level {Me.Level})");
                    _loud = 4;
                    for (int i = 0; i < 200 && t.IsAlive && !t.ArchitectsWhoISurrenderedTo.Contains(Me) && !Moved(q, st); i++)
                    {
                        foreach (var s in Chase(t)) yield return s;
                        if (Listed(t).Item1 == null)
                        {
                            break;
                        }
                        Close(t);
                        if (CaptureObjective.Defeated(t))
                        {
                            Run("reposition"); // beaten: wait for them to yield
                        }
                        else
                        {
                            Run("basic_attack", t);
                        }
                        yield return $"wearing down {t.Name}";
                    }
                    Check(t.IsAlive, $"{t.Name} is still alive after being beaten");
                    Check(t.ArchitectsWhoISurrenderedTo.Contains(Me) || Moved(q, st), $"{t.Name} yielded once beaten (energy now {t.Energy}/{t.MaxEnergy}, unconscious {t.UnconsciousCycles}, beside {QuestLocate.Together(Me, t)})");
                    var bring = c.E<Architect>("bring");
                    if (bring != null && !Moved(q, st))
                    {
                        // tie them up for real, and lead them to whoever wants them
                        foreach (var s in Pass(() => st.Vals.TryGetValue("phase", out var ph) && ph == "bring", 6)) yield return s;
                        Check(P.Intrigue.Any(i => i.AttachedQuest == q && i.Data.Contains("bring them to")), "the journal says to bring them in");
                        Check(Listed(t).Item1 != null, $"{t.Name} stayed where they yielded");
                        foreach (var s in Chase(t)) yield return s;
                        Close(t);
                        Run("tie_up", t);
                        yield return "tying them up";
                        Check(t.Bound && t.DraggedBy == Me, $"{t.Name} is tied and on the player's rope");
                        if (!(t.Bound && t.DraggedBy == Me))
                        {
                            yield break;
                        }
                        // a fight on the way out can knock the player down, and the rope with them
                        foreach (var s in ClearAttackers()) yield return s;
                        if (t.DraggedBy != Me && t.IsAlive)
                        {
                            Log($"    (the rope was dropped in the fight - tying {t.Name} again)");
                            Close(t); Run("tie_up", t); yield return "tying them again";
                        }
                        Log($"    (leading {t.Name} to {bring.Name} in {QuestLocate.WhereIs(bring)?.Name}; before: alive {t.IsAlive}, rope {t.DraggedBy?.Name}, bound {t.Bound}, in {t.Location?.Name}/{t.District?.Name}, energy {t.Energy})");
                        foreach (var s in Travel(QuestLocate.WhereIs(bring), bring.District)) yield return s;
                        Log($"    (after the trip: alive {t.IsAlive}, rope {t.DraggedBy?.Name}, bound {t.Bound}, in {t.Location?.Name}/{t.District?.Name}, listed there {t.District?.DistrictArchitects.Contains(t)}, transient {t.Transient}, significant {t.Significant})");
                        foreach (var s in Pass(() => Listed(t).Item1 != null, 4)) yield return s;
                        Check(t.Location == Me.Location && Listed(t).Item1 != null, $"{t.Name} came along on the rope (in {t.Location?.Name}, listed here {Listed(t).Item1 != null})");
                        if (Listed(bring).Item1 == null)
                        {
                            foreach (var s in Chase(bring)) yield return s;
                        }
                        GoTo(bring);
                        foreach (var s in Pass(() => Moved(q, st), 10)) yield return s;
                        Check(QuestLocate.Together(t, bring) || Moved(q, st), $"{t.Name} stands with {bring.Name}");
                    }
                    break;
                }
                case "free":
                {
                    var a = c.E<Architect>("captive");
                    Check(a != null && Game1.LoadedArchitects.Contains(a) && a.Block != null, $"{a?.Name} is held there");
                    if (!GoTo(a))
                    {
                        yield break;
                    }
                    Run("free", a);
                    yield return "freeing them";
                    Check(!a.Bound, $"{a.Name} is unbound");
                    break;
                }
                case "persuade":
                {
                    var t = c.E<Architect>("target");
                    Check(t != null && Listed(t).Item1 != null, $"{t?.Name} is there to be persuaded");
                    if (t == null || Listed(t).Item1 == null)
                    {
                        yield break;
                    }
                    // the real command; the minigame is played (and won) on this screen
                    PersuadeScreen.AutoWin = true;
                    Close(t);
                    Run("persuade", t);
                    yield return "persuading";
                    foreach (var s in Pass(() => Moved(q, st) || !Persuasion.Waiting.ContainsKey(Me.ID), 4)) yield return s;
                    PersuadeScreen.AutoWin = null;
                    Check(st.V("by:persuaded") == Me.ID.ToString() || Moved(q, st), $"{t.Name} was persuaded ({st.V("ask")})");
                    break;
                }
                case "confront":
                {
                    var t = c.E<Architect>("target");
                    Check(t != null && Listed(t).Item1 != null, $"{t?.Name} is there to be confronted");
                    if (t == null || Listed(t).Item1 == null)
                    {
                        yield break;
                    }
                    string demand = st.V("demand");
                    for (int round = 0; round < 3 && !Moved(q, st) && st.V("complied") == null; round++)
                    {
                        // face to face: the menu should open by itself (after following them, if they ran)
                        foreach (var s in Chase(t)) yield return s;
                        if (Listed(t).Item1 == null)
                        {
                            Log($"    ({t.Name} ran and can't be found here)");
                            break;
                        }
                        Close(t);
                        foreach (var s in Pass(() => Persuasion.Mine()?.Mode == "confront", 6)) { Close(t); yield return s; }
                        Check(Persuasion.Mine()?.Mode == "confront", $"standing with {t.Name}, the demand menu opened (round {round + 1})");
                        if (Persuasion.Mine()?.Mode != "confront")
                        {
                            break;
                        }
                        PersuadeScreen.AutoChoice = "demand";
                        foreach (var s in Pass(() => Persuasion.Mine() == null, 3)) yield return s;
                        PersuadeScreen.AutoChoice = null;
                        if (st.V("complied") != null)
                        {
                            break;
                        }
                        Log($"    ({t.Name} refused ({demand}); beating them, then asking again)");
                        foreach (var s in Fight(t, () => CaptureObjective.Defeated(t) || !t.IsAlive, 150)) yield return s;
                    }
                    Check(st.V("complied") != null || Moved(q, st), $"{t.Name} gave in to the demand ({demand})");
                    if (demand == "item" && c.E<Object>("item") is Object it && !QuestLocate.Holds(Me, it))
                    {
                        // they threw it down: pick it up for what comes next
                        var (b, r, h) = Find(it);
                        if (b != null && h == null)
                        {
                            GoTo(b, r);
                            Run("pick_up_item", it);
                            yield return "picking it up";
                        }
                        Check(QuestLocate.Holds(Me, it), $"the player picked up {it.Name}");
                    }
                    break;
                }
                default:
                    foreach (var s in PlaceStep(q, st, c)) yield return s;
                    break;
            }
        }

        // obstacles

        static IEnumerable<string> Obstacles(Quest q, QuestStep st)
        {
            foreach (var o in st.Obstacles.ToList())
                switch (o.Module)
                {
                    case "gatekeeper" when o.V("passed") != "1" && Gatekeeper.Keeper(o) is Architect k && k.IsAlive:
                    {
                        Log($"    (a keeper: {k.Name}, level {k.Level}, wants: {o.V("demand")})");
                        GoTo(k.Block, null);
                        foreach (var s in Pass(() => Persuasion.Mine()?.Mode == "gate", 6)) { GoTo(k.Block, null); yield return s; }
                        Check(Persuasion.Mine()?.Mode == "gate", $"the keeper ({k.Name}) put their price to the player");
                        PersuadeScreen.AutoChoice = "demand";
                        foreach (var s in Pass(() => Persuasion.Mine() == null, 3)) yield return s;
                        PersuadeScreen.AutoChoice = null;
                        Check(o.V("passed") == "1", $"paying the keeper's price ({o.V("demand")}) let the player in");
                        break;
                    }
                    case "lockeddoor" when o.Ents.TryGetValue("structure", out int sid) && QuestLocate.Live(sid) is Structure ls && ls.Reinforced:
                    {
                        var holder = o.Live.Select(QuestLocate.Live).OfType<Architect>().FirstOrDefault(a => a.IsAlive);
                        var key = o.Ents.TryGetValue("key", out int kid) ? QuestLocate.Live(kid) as Object : null;
                        Log($"    (the door of {Where.Name(ls)} is locked; the key is on {holder?.Name ?? "nobody"})");
                        if (holder != null && key != null && QuestLocate.Holds(holder, key))
                        {
                            foreach (var s in Fight(holder, () => !QuestLocate.Holds(holder, key), 150)) yield return s;
                        }
                        foreach (var s in Pass(() => key == null || Find(key).B != null || QuestLocate.Holds(Me, key), 4)) yield return s;
                        if (key != null && !QuestLocate.Holds(Me, key) && Find(key) is var (kb, kr, kh) && kb != null && kh == null)
                        {
                            GoTo(kb, kr);
                            Run("pick_up_item", key);
                            yield return "picking up the key";
                        }
                        Check(key != null && QuestLocate.Holds(Me, key), "the key fell from its beaten holder and the player took it");
                        GoTo(ls.Block, null);
                        Run("enter", ls);
                        yield return "unlocking the door";
                        Check(!ls.Reinforced, $"the key opened {Where.Name(ls)}");
                        break;
                    }
                    case "pylons":
                    {
                        var d = Me.District;
                        var pylons = Wards.Pylons(st, d).ToList();
                        if (pylons.Count == 0)
                        {
                            break;
                        }
                        Log($"    ({pylons.Count} pylon(s) hold the objective)");
                        foreach (var py in pylons)
                        {
                            var (pb, pr, _) = Find(py);
                            if (pb == null)
                            {
                                continue;
                            }
                            for (int i = 0; i < 120 && py.Integrity > 0 && Find(py).B != null; i++)
                            {
                                foreach (var s in ClearAttackers()) yield return s;
                                GoTo(pb, pr); Run("basic_attack", py); yield return "striking a pylon";
                            }
                        }
                        foreach (var s in Pass(() => !Wards.Locked(st, d), 4)) yield return s;
                        Check(!Wards.Locked(st, d), "the pylons fell, and the objective is free");
                        break;
                    }
                }
        }

        static IEnumerable<string> Toggle(Object dev, Func<bool> done)
        {
            for (int i = 0; i < 40 && !done(); i++)
            {
                foreach (var s in ClearAttackers()) yield return s;   // the device brings the guards running
                var (b, r, _) = Find(dev);
                if (b == null)
                {
                    break;
                }
                GoTo(b, r);
                Run("toggle_console", dev);
                yield return "working the device";
            }
        }

        // places

        static IEnumerable<string> PlaceStep(Quest q, QuestStep st, StepCtx c)
        {
            switch (st.Objective)
            {
                case "device":
                {
                    var dev = c.E<Object>("device");
                    Check(Find(dev).B != null, $"the {st.V("purpose", "device")} is really there");
                    bool want = st.V("on", "true") != "false";
                    foreach (var s in Toggle(dev, () => Moved(q, st) || (dev.ConsoleOn == want && dev.LastToggler == Me))) yield return s;
                    Log($"    (the device took {st.V(Loc.En("devices.tries") + dev.ID) ?? "?"} good tries of {Devices.Needed(dev)})");
                    break;
                }
                case "repair":
                {
                    var dev = c.E<Object>("device");
                    var part = c.E<Object>("part");
                    if (part != null && !QuestLocate.Holds(Me, part) && !Devices.HasPart(Me, dev, st))
                    {
                        // fetch the part first, wherever it is
                        Log($"    (fetching the part: {QuestLocate.Where(part)})");
                        foreach (var s in Travel(QuestLocate.Item(part).At, DistrictOf(part))) yield return s;
                        var (pb, pr, ph) = Find(part);
                        Check(pb != null && ph == null, $"the part is where they said ({QuestLocate.Where(part)})");
                        if (pb == null)
                        {
                            yield break;
                        }
                        GoTo(pb, pr);
                        var box = (pr?.Objects ?? pb.Objects).FirstOrDefault(x => x.ContainedObjects.Contains(part));
                        if (box != null)
                        {
                            Run("take_item_from", part, box);
                        }
                        else
                        {
                            Run("pick_up_item", part);
                        }
                        yield return "taking the part";
                        foreach (var s in Travel(QuestModules.Objective("repair").Place(c), DistrictOf(dev))) yield return s;
                        foreach (var s in Obstacles(q, st)) yield return s;
                    }
                    Check(Devices.HasPart(Me, dev, st), $"the player carries the part ({Devices.PartWords(dev, st)})");
                    foreach (var s in Toggle(dev, () => Moved(q, st) || (!dev.ConsoleBroken && dev.ConsoleOn))) yield return s;
                    Check(!dev.ConsoleBroken, "the part went in and the device is whole");
                    break;
                }
                case "network":
                {
                    bool want = st.V("on", "true") != "false";
                    foreach (var key in new[] { "device", "device2", "device3" })
                    {
                        var dev = c.E<Object>(key);
                        if (dev == null || (dev.ConsoleOn == want && dev.LastToggler == Me))
                        {
                            continue;
                        }
                        var at = QuestLocate.Item(dev).At ?? dev.ConsoleDropLocation;
                        foreach (var s in Travel(at, DistrictOf(dev))) yield return s;
                        foreach (var s in Obstacles(q, st)) yield return s;
                        Check(Find(dev).B != null, $"{key} of the network is really at {at?.Name}");
                        foreach (var s in Toggle(dev, () => dev.ConsoleOn == want && dev.LastToggler == Me)) yield return s;
                        Check(dev.ConsoleOn == want, $"{key} of the network is set");
                    }
                    break;
                }
                case "hold":
                {
                    var s0 = c.E<Structure>("structure");
                    if (s0 != null && s0.Rooms.Count > 0)
                    {
                        GoTo(s0.Block, s0.Rooms[0]);
                    }
                    Log($"    (holding {Where.Name(s0)} for {HoldObjective.Length(c)} cycles)");
                    for (int i = 0; i < 400 && !Moved(q, st); i++)
                    {
                        // fight whoever reaches the post (chasing raiders across town would be leaving it)
                        var atPost = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && a != Me && a.UnconsciousCycles == 0 && !P.Architects.Contains(a) && a.TargetArchitect == Me && s0 != null && a.Block == s0.Block).OrderBy(a => a.ID).FirstOrDefault();
                        if (atPost != null)
                        {
                            foreach (var s in Fight(atPost, () => !atPost.IsAlive || atPost.UnconsciousCycles > 0, 40, chase: false)) yield return s;
                        }
                        if (s0 != null && s0.Rooms.Count > 0 && Me.Room?.Structure != s0)
                        {
                            GoTo(s0.Block, s0.Rooms[0]); // (back to the post after a fight)
                        }
                        Run("wait", Entity.Transient(Loc.En("command_processor.ten_seconds"))); yield return "holding";   // (standing guard: time passes)
                    }
                    Check(Moved(q, st), $"held it to the end ({st.V("held")} of {HoldObjective.Length(c)}; waves sent {st.Obstacles.FirstOrDefault(o => o.Module == "waves")?.V("sent")})");
                    break;
                }
                case "mark":
                {
                    var s0 = c.E<Structure>("structure");
                    var banner = c.E<Object>("item");
                    Check(banner != null && QuestLocate.Holds(Me, banner), "the player was handed the banner");
                    if (banner == null || s0 == null || s0.Rooms.Count == 0)
                    {
                        yield break;
                    }
                    var top = MarkObjective.Top(s0).First();
                    GoTo(s0.Block, top);
                    Run("drop_item", banner);
                    yield return "planting the banner";
                    Check(top.Objects.Contains(banner), "the banner lies at the top of the building");
                    break;
                }
                case "raze":
                case "burn_one":   // (a journey way: one building burnt down, played the same)
                {
                    var s0 = c.E<Structure>("structure");
                    if (s0 == null || s0.Rooms.Count == 0)
                    {
                        Check(false, "the building to burn isn't here");
                        yield break;
                    }
                    for (int round = 0; round < 40 && !s0.Burned; round++)
                    {
                        foreach (var s in ClearAttackers()) yield return s;
                        var unlit = s0.Rooms.FirstOrDefault(r => !Fire.Burning(r) && !Fire.BurntOut(r));
                        if (unlit != null)
                        {
                            GoTo(s0.Block, unlit);
                            Run("raze");
                            yield return "setting a room alight";
                            continue;
                        }
                        GoTo(s0.Block, null);   // (out of the flames, and let it burn)
                        for (int i = 0; i < 30 && !s0.Burned; i++) { Run("reposition"); yield return "watching it burn"; }
                    }
                    Check(s0.Burned, $"{Where.Name(s0)} burnt to the ground");
                    break;
                }
                case "strip":
                {
                    var s0 = c.E<Structure>("structure");
                    if (s0 == null || s0.Rooms.Count == 0)
                    {
                        Check(false, "the building to strip isn't here");
                        yield break;
                    }
                    for (int i = 0; i < 300 && !Moved(q, st); i++)
                    {
                        foreach (var s in ClearAttackers()) yield return s;
                        var left = StripObjective.Left(c, s0);
                        var next = left.FirstOrDefault(o => s0.Rooms.Any(r => r.Objects.Contains(o) || r.Objects.Any(x => x.ContainedObjects.Contains(o))));
                        if (next == null)
                        {
                            GoTo(s0.Block, s0.Rooms[0]);
                            Run("reposition");
                            yield return "looking around";
                            if (left.Count > 0 && i > 20)
                            {
                                Log($"    ({left.Count} things left that aren't in any room: {string.Join(", ", left.Take(3).Select(x => x.Type))})");
                                break;
                            }
                            continue;
                        }
                        var room = s0.Rooms.First(r => r.Objects.Contains(next) || r.Objects.Any(x => x.ContainedObjects.Contains(next)));
                        GoTo(s0.Block, room);
                        var box = room.Objects.FirstOrDefault(x => x.ContainedObjects.Contains(next));
                        if (box != null)
                        {
                            Run("take_item_from", next, box);
                        }
                        else
                        {
                            Run("pick_up_item", next);
                        }
                        yield return "taking everything";
                    }
                    Check(StripObjective.Left(c, s0).Count == 0, $"nothing carriable is left in {Where.Name(s0)}");
                    break;
                }
                case "offer":
                {
                    var altar = Me.District?.DistrictMap.SelectMany(b => b.Structures).Where(s => s.Type == "shrine").SelectMany(s => s.Rooms).SelectMany(r => r.Objects).FirstOrDefault(o => o.Type == "altar");
                    if (altar == null)
                    {
                        foreach (var d in c.E<Location>("place")?.Districts ?? new EntityList<District>())
                    {
                        if (d == Me.District)
                        {
                            continue;
                        }
                        foreach (var s in Travel(d.Location, d)) yield return s;
                        altar = Me.District?.DistrictMap.SelectMany(b => b.Structures).Where(s => s.Type == "shrine").SelectMany(s => s.Rooms).SelectMany(r => r.Objects).FirstOrDefault(o => o.Type == "altar");
                        if (altar != null)
                        {
                            break;
                        }
                    }
                    }
                    Check(altar != null, "the shrine's altar is there");
                    if (altar == null)
                    {
                        yield break;
                    }
                    GoTo(altar.Room.Structure.Block, altar.Room);
                    var gift = Me.Inventory.FirstOrDefault(o => o.Type == "small chalice" && !o.Materials.Contains(W.Prismite) && !o.Materials.Contains(W.Shadesteel)) ?? Me.Inventory.FirstOrDefault(o => o.Materials.Any(m => m.Type == "metal") && o.Type != "pickaxe");
                    Check(gift != null, "the player has something of metal to offer");
                    if (gift == null)
                    {
                        yield break;
                    }
                    Run("give_item", gift, altar);
                    yield return "offering it";
                    Check(st.V("converted") != null, "the god made the offering divine");
                    if (int.TryParse(st.V("converted"), out int gid) && QuestLocate.Live(gid) is Object made && !QuestLocate.Holds(Me, made))
                    {
                        Run("pick_up_item", made);
                        yield return "taking it back";
                    }
                    break;
                }
                case "craft":
                {
                    var forge = Me.District?.DistrictMap.SelectMany(b => b.Structures).Where(s => s.Type == "forge").SelectMany(s => s.Rooms).SelectMany(r => r.Objects).FirstOrDefault(o => o.Type == "forge");
                    Check(forge != null, "there's a forge here");
                    if (forge == null)
                    {
                        yield break;
                    }
                    GoTo(forge.Room.Structure.Block, forge.Room);
                    Run("craft");
                    yield return "at the forge";
                    // the crafting screen's picks, made the way every copy makes them (Game1.CraftShared)
                    int ri = Game1.Recipes.FindIndex(r => r.Item1 == st.V("type"));
                    var need = Game1.Recipes[ri].Item2;
                    var picked = Me.Inventory.Where(o => o.Type == "ore").Take(need.Count).ToList();
                    Check(picked.Count >= need.Count, $"the player has the {need.Count} ore it takes");
                    var made = _game.CraftShared(Me, ri, picked);
                    Me.Crafting = false;
                    Check(made != null && made.Type == st.V("type"), $"crafted a {st.V("type")}");
                    yield return "crafted";
                    break;
                }
                case "gather":
                {
                    var region = GatherObjective.Nearest(c);
                    Check(region != null && P.CurrentlyMarkedRegions.Contains(region), "the place to gather is marked on the map");
                    if (region == null)
                    {
                        yield break;
                    }
                    string type = st.V("type"); int n = GatherObjective.Count(c);
                    _gatherKey = type switch { "log" => 1, "stone" => 2, "ore" => 3, "pile" => 4, "bunch" => 5, _ => 6 };
                    _gatherDone = () => Me.Inventory.Count(o => o.Type == type) >= n;
                    _gatherRegion = region; _gatherFrames = 0;
                    Log($"    (gathering {n} {type} at the {region.Biome} tile {region.X},{region.Z})");
                    _gatherHome = (st.Ents.ContainsKey("place") ? c.E<Location>("place") : null) ?? Me.Location;
                    foreach (var s in ClearAttackers()) yield return s;
                    // walk off the edge
                    _leftTown = false; _travelFrames = 0;
                    for (int i = 0; i < 20 && !_leftTown; i++)
                    {
                        GoTo(Me.District.DistrictMap[3 * 7 + 0], null);
                        Me.Move("west");
                        if (Me.CooldownCycles > 0)
                        {
                            Game1.IncrementAndCycleWorld();
                        }
                        yield return "off to gather";
                    }
                    for (int i = 0; i < 80 && _dest != null; i++) yield return "back from gathering";
                    Check(_gatherDone(), $"gathered {n} {type} on the gathering screen (have {Me.Inventory.Count(o => o.Type == type)})");
                    _gatherDone = null; _gatherRegion = null;
                    break;
                }
                case "recoverdoc":
                {
                    var doc = c.E<Object>("item");
                    var (b, r, h) = Find(doc);
                    Check(b != null, $"{doc?.Name} is where they said ({QuestLocate.Where(doc)})");
                    if (b == null)
                    {
                        yield break;
                    }
                    if (h != null && !P.Architects.Contains(h))
                    {
                        foreach (var s in Fight(h, () => !QuestLocate.Holds(h, doc), 150)) yield return s;
                        (b, r, h) = Find(doc);
                    }
                    GoTo(b, r);
                    var box = (r?.Objects ?? b.Objects).FirstOrDefault(x => x.ContainedObjects.Contains(doc));
                    if (!QuestLocate.Holds(Me, doc))
                    {
                        if (box != null)
                        {
                            Run("take_item_from", doc, box);
                        }
                        else
                        {
                            Run("pick_up_item", doc);
                        }
                        yield return "taking the document";
                    }
                    Run("read_object", doc);
                    yield return "reading it";
                    break;
                }
                case "lay":
                {
                    var it = c.E<Object>("item"); var at = c.E<Object>("at");
                    var (sb, sr, _) = Find(at);
                    Check(sb != null, $"{at?.Name} is where they said ({QuestLocate.Item(at).At?.Name})");
                    if (sb == null)
                    {
                        yield break;
                    }
                    if (!QuestLocate.Holds(Me, it))
                    {
                        Check(false, $"the player doesn't have {it?.Name} to lay down");
                        yield break;
                    }
                    GoTo(sb, sr);
                    Run("drop_item", it);
                    yield return "laying it down";
                    break;
                }
                case "reach":
                    Check(Me.Location == c.E<Location>("place"), $"the player is in {c.E<Location>("place")?.Name}");
                    break;
                case "subdue":
                {
                    var t = c.E<Architect>("target");
                    if (t != null)
                    {
                        foreach (var s in Chase(t)) yield return s;
                    }
                    Check(t != null && Game1.LoadedArchitects.Contains(t), $"{t?.Name} is there");
                    if (t == null || !Game1.LoadedArchitects.Contains(t))
                    {
                        yield break;
                    }
                    Log($"    ({t.Name}: level {t.Level}, energy {t.Energy}/{t.MaxEnergy}; player level {Me.Level})");
                    foreach (var s in Fight(t, () => !t.IsAlive || CaptureObjective.Defeated(t) || t.ArchitectsWhoISurrenderedTo.Contains(Me) || Moved(q, st), 300)) yield return s;
                    Check(!t.IsAlive || CaptureObjective.Defeated(t) || t.ArchitectsWhoISurrenderedTo.Contains(Me) || Moved(q, st), $"{t.Name} was dealt with ({(t.IsAlive ? $"alive, energy {t.Energy}/{t.MaxEnergy}" : "dead")})");
                    break;
                }
                case "talk":
                {
                    var who = c.E<Architect>("who");
                    foreach (var s in Chase(who)) yield return s;
                    if (!GoTo(who))
                    {
                        Check(false, $"{who?.Name} is there to talk to");
                        yield break;
                    }
                    Run("greet", who);
                    yield return "talking";
                    break;
                }
                case "clear":
                {
                    var s0 = c.E<Structure>("structure");
                    for (int i = 0; i < 20 && !Moved(q, st); i++)
                    {
                        var foe = Game1.LoadedArchitects.Where(a => a.IsAlive && !P.Architects.Contains(a) && (s0 == null ? a.Location == Me.Location : a.Room?.Structure == s0)).OrderBy(a => a.ID).FirstOrDefault();
                        if (foe == null)
                        {
                            break;
                        }
                        foreach (var s in Fight(foe, () => !foe.IsAlive, 200)) yield return s;
                    }
                    if (s0 != null && s0.Rooms.Count > 0)
                    {
                        GoTo(s0.Block, s0.Rooms[0]);
                    }
                    break;
                }
                default:
                    Check(false, $"the test doesn't know how to play '{st.Objective}' yet");
                    yield break;
            }
        }
    }
}
