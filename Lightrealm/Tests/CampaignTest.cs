using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms
{
    public static class CampaignTest
    {
        enum Phase { Start, ToBoss, Fight, Leave, ToGate, EnterGate, BetweenRealms, Done }
        static Phase _phase = Phase.Start;
        static int _frames, _pass, _fail, _steps, _realmNo;
        static bool _reloaded;
        static readonly StringBuilder _log = new();
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "campaign_run.txt";
        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;
        static Campaign C => W?.Campaign;
        static int _itemsBefore, _levelBefore;
        static string _phaseNote = "";

        static void Log(string s) { _log.AppendLine(s); File.WriteAllText(LogPath, _log.ToString()); }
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
            Log((ok ? "PASS " : "FAIL ") + name + (detail == "" ? "" : "  " + detail));
        }
        static void Go(Phase p) { _phase = p; _frames = 0; _steps = 0; Log($"-- {p} (state {Game1.GameState})"); }

        static Location Loc(string blueprintId) => (Location)W.EntityLedger[W.Realm.Entities[blueprintId]];
        static void Run(string cmd, params Entity[] subjects) => Game1.RunCommandWithSubjects(cmd, subjects.ToList());

        public static void Tick(Game1 game)
        {
            _frames++;
            try { Step(game); }
            catch (Exception ex) { Check("no exceptions", false, $"{_phase}: {ex}"); Finish(game); }
            if (_frames > 9000 && _phase != Phase.Done)
            {
                Check("progress", false, $"stuck in {_phase}, state {Game1.GameState} {_phaseNote}");
                Finish(game);
            }
        }

        static void Step(Game1 game)
        {
            switch (_phase)
            {
                case Phase.Start:
                {
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                    StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"campaign run, {_phase}, realm {_realmNo}");
                    Realmwalker.SkipAutosaveForTests = true;
                    var c = new Campaign { Mode = CampaignMode.Prequeue };
                    foreach (var id in new[] { "test-valley", "test-ridge", "test-hollow" })
                    {
                        var e = RealmLibrary.Find(id);
                        if (e == null)
                        {
                            Check("test realms installed", false, id + " not found in " + RealmLibrary.OfficialFolder);
                            Finish(game);
                            return;
                        }
                        c.Realms.Add(CampaignRealm.From(e.Load()));
                    }
                    var spec = new CharacterSpec
                    {
                        Name = "Tess Realmwalker", Race = "nightfell", Sex = "female", HairId = 2, WeaponMetal = "copper", WeaponType = "shortsword",
                        Inspirations = new List<string> { "Gain +5 Max Energy." }, BestStat = "Agility", WorstStat = "Charisma",
                    };
                    Realmwalker.Start(c, c.Realms[0], new List<CharacterSpec> { spec });
                    Check("campaign starts", C != null && C.Current == 0 && Me != null && Me.Level == 1 && Me.Name == "Tess Realmwalker" && Me.Race.Name == "nightfell" && Me.MainHeldObject?.Type == "shortsword",
                        $"level {Me?.Level} {Me?.Race?.Name} holding {Me?.MainHeldObject?.Type}");
                    Check("best stat 7, worst stat 1, the rest 2-6", Me.Agility == 7 && Me.Charisma == 1
                        && new[] { Me.Strength, Me.Dexterity, Me.Endurance, Me.Focus, Me.Creativity }.OrderBy(v => v).SequenceEqual(new[] { 2, 3, 4, 5, 6 }),
                        $"STR {Me.Strength} DEX {Me.Dexterity} AGL {Me.Agility} END {Me.Endurance} CHA {Me.Charisma} FOC {Me.Focus} CRE {Me.Creativity}");
                    Check("in realm 1 at its gateway", W.Realm.RealmId == "test-valley" && Me.Location.ID == W.Realm.GatewayLocationId && (Game1.GameState == "travelmenu" || Game1.StateToSwitchTo == "travelmenu"), Game1.GameState + "/" + Game1.StateToSwitchTo);
                    _realmNo = 1;
                    Go(Phase.ToBoss);
                    return;
                }

                case Phase.ToBoss:
                    if (Travel(Loc(W.Realm.Entities.ContainsKey("keep") ? "keep" : "village")))
                    {
                        Go(Phase.Fight);
                    }
                    return;

                case Phase.Fight:
                    if (!ReadyForAction())
                    {
                        return;
                    }
                    if (Fight())
                    {
                        Go(Phase.Leave);
                    }
                    return;

                case Phase.Leave:
                    if (Game1.GameState == "travelmenu" || Game1.GameState == "exposition")
                    {
                        Go(Phase.ToGate);
                        return;
                    }
                    if (!ReadyForAction())
                    {
                        return;
                    }
                    if (Me.Room != null)
                    {
                        Run("leave_structure");
                        return;
                    }
                    WalkOff();
                    return;

                case Phase.ToGate:
                    if (Travel(Loc(W.Realm.Entities.First(kv => kv.Value == W.Realm.GatewayLocationId).Key)))
                    {
                        Go(Phase.EnterGate);
                    }
                    return;

                case Phase.EnterGate:
                    if (Game1.GameState == Realmwalker.StateRealmEnd)
                    {
                        Go(Phase.BetweenRealms);
                        return;
                    }
                    if (!ReadyForAction())
                    {
                        return;
                    }
                    if (_steps++ == 0)
                    {
                        Check($"realm {_realmNo}: can enter the gateway", Realmwalker.CanEnterGateway(Me));
                        _itemsBefore = Me.Inventory.Count() + Me.Clothing.Count() + Me.BodyParts.Count();
                        _thingsBefore = Things(Me);
                        _levelBefore = Me.Level;
                        Run("enter_gateway");
                    }
                    else if (_steps > 300)
                    {
                        Check($"realm {_realmNo}: gateway ends the realm", false, $"state {Game1.GameState}, pending {C.RealmEndPending}");
                        Finish(game);
                    }
                    return;

                case Phase.BetweenRealms:
                {
                    var r = C.CurrentRealm;
                    Check($"realm {_realmNo}: completed", r.State == CampaignRealmState.Completed && r.LevelledUp.Contains(Me.Name), $"{r.State}, levelled: {string.Join(",", r.LevelledUp)}");
                    var leak = StressCommon.ScanLedger($"realm {_realmNo}");
                    Check($"realm {_realmNo}: no dangling references", leak.Count == 0, string.Join(" | ", leak.Take(5)));
                    if (_realmNo == 3)
                    {
                        Check("campaign not over yet", !C.Over);
                        Me.IsAlive = false;
                        Realmwalker.Poll();
                        Check("a death ends the campaign", C.Over && (Game1.GameState == Realmwalker.StateCampaignOver || Game1.StateToSwitchTo == Realmwalker.StateCampaignOver) && C.OverReason.Contains(Me.Name), C.OverReason);
                        Check("three realms completed", C.RealmsCompleted == 3, C.RealmsCompleted.ToString());
                        Finish(game);
                        return;
                    }

                    var next = C.NextQueued;
                    string oldName = Me.Name; int oldId = Me.ID; var oldWorld = W;
                    Realmwalker.TravelTo(next);
                    _realmNo++;
                    int items = Me.Inventory.Count() + Me.Clothing.Count() + Me.BodyParts.Count();
                    Check($"realm {_realmNo}: party carried over", W != oldWorld && Me.Name == oldName && Me.Level == _levelBefore && items == _itemsBefore && W.EntityLedger.ContainsKey(Me.ID) && W.EntityLedger[Me.ID] == Me,
                        $"level {Me.Level} (was {_levelBefore}), things {items} (was {_itemsBefore}), id {oldId}->{Me.ID}" + (items != _itemsBefore ? $"\n      before: {_thingsBefore}\n      after:  {Things(Me)}" : ""));
                    Check($"realm {_realmNo}: built and entered", W.Realm.RealmId == next.RealmId && C.Current == _realmNo - 1 && Me.Location.ID == W.Realm.GatewayLocationId);
                    var leak2 = StressCommon.ScanLedger($"realm {_realmNo} start");
                    Check($"realm {_realmNo}: no dangling references after the move", leak2.Count == 0, string.Join(" | ", leak2.Take(5)));

                    if (_realmNo == 2 && !_reloaded)
                    {
                        SaveAndReload();
                    }
                    Go(Phase.ToBoss);
                    return;
                }
            }
        }

        static bool Travel(Location to)
        {
            _phaseNote = "to " + to.Name;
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
            else if (s == "savinggame" || s == "loadinggame" || s == "otherturn")
            {
            }
            else if (_frames % 40 == 0)
            {
                UIPreview.InjectKeys.Add(Keys.Escape);
            }
            return false;
        }

        static bool ReadyForAction()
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
            if (s != "partyturn")
            {
                return false;
            }
            return Game1.CommandBuilderStage == "none" && string.IsNullOrEmpty(Game1.StateToSwitchTo);
        }

        static Architect _boss;

        static bool Fight()
        {
            int realmLevel = W.Realm.Level;
            if (_steps == 0)
            {
                _boss = (Architect)W.EntityLedger[W.Realm.Entities["boss"]];
                Check($"realm {_realmNo}: boss is level {realmLevel + 1}", _boss.Level == realmLevel + 1, $"level {_boss.Level}");
                Bring(_boss);
                _levelBefore = Me.Level;
                Me.Energy = Me.MaxEnergy;
            }
            _steps++;
            if (_steps <= 3)
            {
                if (_boss.IsAlive)
                {
                    Run("basic_attack", _boss);
                }
                else
                {
                    Run("reposition");
                }
                return false;
            }

            // finish it: its own tick runs the death and the level-up, a turn or a few later
            if (_boss.IsAlive && _waits < 12)
            {
                _boss.Energy = -1;
                Me.Energy = Me.MaxEnergy;
                _waits++;
                Run("reposition");
                return false;
            }
            if (!_capTest)
            {
                Check($"realm {_realmNo}: boss defeated", !_boss.IsAlive, $"after {_waits} turns");
                Check($"realm {_realmNo}: levelled up to {realmLevel + 1}", Me.Level == realmLevel + 1, $"level {Me.Level} (was {_levelBefore})");
                _waits = 0;
                if (_realmNo != 1)
                {
                    return true;
                }
                // the cap: a much stronger foe gives no further level in a level 1 realm
                var foe = new Architect(null, "male", W.GetRace("luminarch"), 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 7, false);
                foe.Name = W.GenerateUniqueArchitectName(foe);
                foe.PopulateSelf(true);
                Bring(foe);
                _boss = foe;
                _capTest = true;
                return false;
            }
            Check("realm 1: level cap holds (no level past realm level + 1)", !_boss.IsAlive && Me.Level == realmLevel + 1, $"foe dead {!_boss.IsAlive}, level {Me.Level}");
            _capTest = false; _waits = 0;
            return true;
        }

        static string _thingsBefore = "";
        static string Things(Architect a) =>
            $"inventory {a.Inventory.Count()} [{string.Join(",", a.Inventory.Select(o => o.Type))}] clothing {a.Clothing.Count()} [{string.Join(",", a.Clothing.Select(o => o.Type))}] body {a.BodyParts.Count()}";

        static int _waits;
        static bool _capTest;

        static void Bring(Architect a)
        {
            a.Room?.Architects.Remove(a);
            a.Block?.Architects.Remove(a);
            a.Room = null;
            a.Block = Me.Block;
            a.District = Me.District;
            a.Location = Me.Location;
            Me.Block.Architects.Add(a);
            if (!Game1.LoadedArchitects.Contains(a))
            {
                Game1.LoadedArchitects.Add(a);
            }
            a.TargetArchitect = Me;
            a.CombatCycles = 5;
            Me.ModifyDistance(a, -Me.PeekDistance(a));
        }

        // walks west until the party steps off the district onto the map
        static void WalkOff()
        {
            if (_steps++ > 40)
            {
                return;
            }
            Me.Move("west");
            if (Me.CooldownCycles > 0)
            {
                Game1.IncrementAndCycleWorld();
            }
        }

        static void SaveAndReload()
        {
            _reloaded = true;
            string before = DeterminismTest.WorldHash(W);
            var c = C; int current = c.Current; string name = Me.Name; int level = Me.Level;
            Game1.SaveGame(W, false);
            string dir = Directory.GetDirectories(Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData"))
                                  .Where(d => !d.EndsWith("_backup") && !d.EndsWith("_incomplete")).OrderByDescending(Directory.GetLastWriteTimeUtc).First();
            Game1.GameWorld = null;
            Game1.LoadGame(dir);
            Check("save and reload mid-campaign", C != null && C.Current == current && C.Realms.Count == 3 && Me.Name == name && Me.Level == level && W.Realm?.RealmId == "test-ridge",
                $"campaign {C != null}, current {C?.Current}, me {Me?.Name} level {Me?.Level}, hash {before} -> {DeterminismTest.WorldHash(W)}");
        }

        static void Finish(Game1 game)
        {
            if (_phase == Phase.Done)
            {
                return;
            }
            _phase = Phase.Done;
            _log.Insert(0, $"campaignrun: {_pass} passed, {_fail} failed{Environment.NewLine}");
            File.WriteAllText(LogPath, _log.ToString());
            Environment.ExitCode = _fail == 0 ? 0 : 1;
            game.Exit();
        }
    }
}
