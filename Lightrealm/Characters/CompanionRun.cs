using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class CompanionRun
    {
        static int _phase, _frames, _shots;
        static Structure _market;
        static District _marketD;
        static readonly Stopwatch _sw = new();
        static readonly StringBuilder _log = new();
        static string _lastPopup = "";
        static double _shootAt = -1, _bought = -1, _held = -1;
        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;
        static string Dir => System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "companion.png"));
        static double T => _sw.Elapsed.TotalSeconds * CompanionDirector.Speed;
        static void Log(string s)
        {
            _log.AppendLine($"{T,6:0.0}s  {s}");
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "companion_run.txt"), _log.ToString()); } catch { }   // as it goes (a crash keeps it)
        }

        public static void Tick(Game1 game)
        {
            _frames++;
            switch (_phase)
            {
                case 0:
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    StressCommon.InstallCrashLogger(System.IO.Path.Combine(Dir, "companion_crash.txt"), () => $"companionrun phase {_phase} stage {_stage} state {Game1.GameState}");
                    Game1.SeedPrompt = Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") ?? "4242";
                    Game1.CurrentlySelectedWorldAge = 60;
                    Autosave.EveryNLocations = 0;
                    Game1.SwitchState("generatingworld", false);
                    _phase = 1;
                    return;

                case 1:
                    if (Game1.GameState != "choosegamemode" || W == null)
                    {
                        return;
                    }
                    Become();
                    _phase = 2; _frames = 0;
                    return;

                case 2:
                    if (Game1.GameState == "exposition")
                    {
                        if (_frames % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                        return;
                    }
                    if (Game1.GameState == "partyturn")
                    {
                        _phase = 3;
                        _frames = 0;
                    }
                    else if (_frames > 3000)
                    {
                        Fail("stuck on " + Game1.GameState);
                    }
                    return;

                case 3:
                    if (Game1.GameState == "exposition")
                    {
                        if (_frames % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                        return;
                    }
                    if (Game1.GameState != "partyturn")
                    {
                        return;
                    }
                    if (Me.Structure != _market)
                    {
                        if (_frames > 600)
                        {
                            Fail("couldn't enter the market");
                        }
                        return;
                    }
                    // the game starts here
                    Me.SentCompanionMessages.Clear();
                    Companion.Clear();
                    Game1.CompanionMessages.Add(CompanionDirector.IntroLine(Me));
                    CompanionDirector.Log = s => Log(s);
                    _sw.Restart();
                    Log($"in {_market.Name}, {CompanionDirector.Wealth(Me)} fragments, cheapest affordable weapon: {CompanionDirector.CheapestWeapon(Me)?.ReferredToNames[0] ?? "none"}");
                    _phase = 4;
                    return;

                case 4:
                    Watch();
                    // a screenshot shortly after each new popup
                    string popup = Game1.CompanionMessages.FirstOrDefault() ?? "";
                    if (popup != _lastPopup)
                    {
                        _lastPopup = popup;
                        if (popup.Length > 0)
                        {
                            Log((Loc.En("companion_run.popup") + " ") + popup);
                            _shootAt = T + 1.0;
                        }
                    }
                    if (CompanionDirector.Highlight != null || CompanionDirector.HighlightEntity != null)
                    {
                        if (_shootAt < 0 && _shots < 12 && !_pulseShot)
                        {
                            _pulseShot = true;
                            _shootAt = T + 0.5;
                            Log((Loc.En("companion_run.pulse") + " ") + (CompanionDirector.Highlight ?? CompanionDirector.HighlightEntity?.Name));
                        }
                    }
                    else
                    {
                        _pulseShot = false;
                    }
                    if (_shootAt > 0 && T >= _shootAt && _shots < 24)
                    {
                        _shootAt = -1; _shots++;
                        UIPreview.ShotName = System.IO.Path.Combine(Dir, $"companion_{_shots:00}.png"); UIPreview.ExitAfterShot = false; UIPreview.ReadyToShoot = true;
                    }
                    // buy the cheapest weapon (taken and paid at once), then a while later hold it
                    if (_bought < 0 && T > 55)
                    {
                        _bought = T;
                        var w = CompanionDirector.CheapestWeapon(Me) ?? new Object(null, "dagger", new EntityList<Material> { W.Metals[0] }, null);
                        Me.Room?.Objects.Remove(w);
                        Me.Inventory.Add(w);
                        Log((Loc.En("companion_run.bought") + " ") + w.ReferredToNames[0]);
                    }
                    if (_held < 0 && _bought > 0 && T > _bought + 25)
                    {
                        _held = T;
                        var w = Me.Inventory.FirstOrDefault(o => o.IsWeapon);
                        if (w != null)
                        {
                            Me.Inventory.Remove(w);
                            Me.MainHeldObject = w;
                            Log((Loc.En("companion_run.holding") + " ") + w.ReferredToNames[0]);
                        }
                    }
                    if (T > _held + 30 && _held > 0)
                    {
                        _stage = "town";
                        _stageAt = T;
                        Log(Loc.En("companion_run.leave_the_market"));
                        Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                        _phase = 5;
                    }
                    return;

                case 5:   // the town: idle outside for 50 s
                    Watch(); Shots();
                    if (Game1.GameState == "exposition")
                    {
                        if (_frames % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                        return;
                    }
                    if (T > _stageAt + 50)
                    {
                        Log(Loc.En("companion_run.open_the_world_map_leave_the"));
                        LocationTransfer.LeaveLocation(Me.Location, true);
                        _stageAt = T; _phase = 6;
                    }
                    return;

                case 6:   // the world map
                    Watch(); Shots();
                    if (Game1.GameState == "exposition")
                    {
                        if (_frames % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                        return;
                    }
                    if (_clearing != null && Me.Location == _clearing)
                    {
                        _stageAt = T;
                        _phase = 7;
                        Log(Loc.En("companion_run.arrived_at_the_clearing"));
                        return;
                    }
                    if (Game1.GameState != "travelmenu")
                    {
                        if (T > _stageAt + 30 && _clearing == null)
                        {
                            Fail("never got to the world map: " + Game1.GameState);
                        }
                        return;
                    }
                    if (T > _stageAt + 25)
                    {
                        var pp = W.GamePlayerAssociation.ActiveParty;
                        _clearing ??= W.AllLocations.Where(l => Clearings.Is(l) && l.ClearingState != 2 && l.Region != null)
                            .OrderBy(l => Math.Max(Math.Abs(l.Region.X - pp.MapCursorX), Math.Abs(l.Region.Z - pp.MapCursorZ))).ThenBy(l => l.ID).FirstOrDefault();
                        if (_clearing == null)
                        {
                            Fail("no clearing anywhere");
                            return;
                        }
                        if (_stage != "travel")
                        {
                            _stage = "travel";
                            Log($"== TRAVEL to {_clearing.Name} (kind {_clearing.ClearingKind})");
                        }
                        pp.MapCursorX = _clearing.Region.X; pp.MapCursorZ = _clearing.Region.Z; pp.MapCursorDistrict = 0;
                        if (_frames % 30 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Enter);
                        }
                        if (T > _stageAt + 90)
                        {
                            Fail("travel to the clearing never happened");
                        }
                    }
                    return;

                case 7:   // the clearing: the fight, then everything after it (Steps)
                    Watch(); Shots();
                    if (Game1.GameState == "exposition")
                    {
                        if (_frames % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                        return;
                    }
                    if (Game1.GameState != _lastState)
                    {
                        _lastState = Game1.GameState;
                        Log("state " + _lastState);
                    }
                    if (T > _stageAt + 400)
                    {
                        Fail("ran out of time in step " + _step);
                        return;
                    }
                    switch (Game1.GameState)
                    {
                        case "reaction":
                            if (_reactAt < 0)
                            {
                                _reactAt = T + 3;
                            }
                            if (T > _reactAt)
                            {
                                UIPreview.InjectKeys.Add(Keys.S);
                                _reactAt = -1;
                            }
                            return;
                        case "messagereply":
                            if (_frames % 30 == 0)
                            {
                                UIPreview.InjectKeys.Add(Keys.M);
                            }
                            return;
                        case "trypickup": case "trytake": case "trydrop": case "tryplace":
                            if (_frames % 20 == 0)
                            {
                                UIPreview.InjectKeys.Add(Keys.D3);
                            }
                            return;
                        case "optionsmenu":
                            if (_step != "settings" && _frames % 30 == 0)
                            {
                                UIPreview.InjectKeys.Add(Keys.Escape);
                            }
                            if (_step != "settings")
                            {
                                return;
                            }
                            break;
                        case "dead": Log("DEAD"); Finish(); return;
                    }
                    if (Game1.GameState != "partyturn" && Game1.GameState != "optionsmenu")
                    {
                        return;
                    }
                    Steps();
                    return;
            }
        }

        static string _step = "provoke";
        static double _stepAt;
        static Architect _foe;
        static void Next(string step) { _step = step; _stepAt = T; Log("-- " + step); }
        static void Act(string cmd, Entity target)
        {
            int ix = Game1.LoadedArchitects.IndexOf(Me);
            if (ix >= 0)
            {
                Game1.ArchitectIndex = ix; // (commands act for LoadedArchitects[ArchitectIndex])
            }
            int mark = Game1.Announcements.Count;
            Game1.RunCommandWithSubjects(cmd, new List<Entity> { target });
            _lastCmdMark = mark;
        }
        static int _lastCmdMark;
        static bool SaidSinceCmd(string bit) => Game1.Announcements.Skip(_lastCmdMark).Any(a => a?.Data != null && a.Data.Contains(bit));

        static void Steps()
        {
            double since = T - _stepAt;
            switch (_step)
            {
                case "provoke":
                {
                    var holders = Clearings.Holders(Me.Location, Me.District, W.GamePlayerAssociation.ActiveParty.Architects).ToList();
                    if (holders.Count == 0)
                    {
                        holders = Game1.LoadedArchitects.Where(x => x != null && x != Me && x.IsAlive && x.District == Me.District && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(x)).OrderBy(x => x.ID).Take(1).ToList();
                    }
                    _foe = holders.FirstOrDefault();
                    Log($"holders: {string.Join(", ", holders.Select(h => $"{h.Name} (lv {h.Level})"))}");
                    if (_foe == null)
                    {
                        Next("claim");
                        return;
                    }
                    Me.Room?.Architects.Remove(Me); Me.Block?.Architects.Remove(Me);
                    Me.Block = _foe.Block;
                    Me.Room = _foe.Room;
                    if (_foe.Room != null)
                    {
                        _foe.Room.Architects.Add(Me);
                    }
                    else
                    {
                        _foe.Block.Architects.Add(Me);
                    }
                    _foe.TargetArchitect = Me; _foe.Task = "killtarget"; _foe.CombatCycles = 200; Me.CombatCycles = 200;
                    _foe.ChangeOpinion(Me, -1900, "shock");
                    Next("idle in the fight");
                    return;
                }
                case "idle in the fight":
                    if (since > 20)
                    {
                        Next("fight");
                    }
                    return;
                case "fight":
                    if (_foe == null || !_foe.IsAlive)
                    {
                        Log($"KILLED {_foe?.Name}; souls {Me.SpendableLevels}, level {Me.Level}");
                        Next("after the fight");
                        return;
                    }
                    if (Game1.CommandBuilderStage != "none" || T < _nextSwing)
                    {
                        return;
                    }
                    _nextSwing = T + 1.2;
                    if (_needClose)
                    {
                        Act("approach_target", _foe);
                        _needClose = false;
                    }
                    else
                    {
                        Act("basic_attack", _foe);
                        _checkReach = true;
                    }
                    if (since > 240)
                    {
                        Log(Loc.En("companion_run.gave_up_the_foe_won_t"));
                        _foe.IsAlive = false;
                    }
                    return;
                case "after the fight":
                    // let the firsts come
                    Architect.TestEveryCycle = null;
                    if (since > 25)
                    {
                        Game1.InInventory = true;
                        Next("menu");
                    }
                    return;
                case "menu":
                    if (since > 4 && Me.SpendableLevels > 0)
                    {
                        var path = PathScreen.Paths.First(pp => pp.Name == "Heat");
                        PathScreen.Open = true; PathScreen.Channel(Me, path); PathScreen.Open = false;
                        Log($"CHANNELLED Heat (now {path.Get(Me)})");
                        Next("channelled");
                    }
                    else if (since > 8)
                    {
                        Next("channelled");
                    }
                    return;
                case "channelled":
                    if (since > 3)
                    {
                        Game1.InInventory = false;
                        Next("claim");
                    }
                    return;
                case "claim":
                    if (since < 12)
                    {
                        return; // (the channel line has its turn)
                    }
                    if (Clearings.Is(Me.Location) && Me.Location.ClearingState == 1 && Clearings.CampBlock(Me.District) is Block camp)
                    {
                        Me.Room?.Architects.Remove(Me); Me.Block?.Architects.Remove(Me);
                        Me.Block = camp; Me.Room = null; camp.Architects.Add(Me);
                        Log(Loc.En("companion_run.on_the_camp_block"));
                    }
                    Me.Energy = Me.MaxEnergy * 0.4m; Me.CombatCycles = 0;   // hurt, out of the fight: the rest nudge should come
                    Next("rest");
                    return;
                case "rest":
                    if (since > 45)
                    {
                        Next("rest done");
                    }
                    return;
                case "rest done":
                    if (since > 1.5)
                    {
                        ShotOnce(_step);
                    }
                    if (since > 3)
                    {
                        Game1.InInventory = false;
                        Game1.SwitchState("optionsmenu", false);
                        Next("settings");
                    }
                    return;
                case "settings":
                    if (since > 1.5)
                    {
                        ShotOnce(_step);
                    }
                    if (since > 3)
                    {
                        Game1.SwitchState("partyturn", false);
                        Finish();
                    }
                    return;
            }
        }
        static bool _needClose, _checkReach;
        static readonly HashSet<string> _shotSteps = new();
        static void ShotOnce(string tag)
        {
            if (_shotSteps.Add(tag))
            {
                _shootAt = T;
                Log("SHOT " + tag);
            }
        }

        static bool _pulseShot, _provoked;
        static string _stage = "market";
        static double _stageAt, _reactAt = -1, _nextSwing;
        static string _lastState;
        static int _swings;
        static Location _clearing;

        static void Watch()
        {
            if (_checkReach && Game1.CommandBuilderStage == "none")
            {
                _checkReach = false;
                if (SaidSinceCmd(Loc.En("companion_run.close_enough")))
                {
                    _needClose = true;
                }
            }
            if (_phase == 4)
            {
            } // (phase 4 does its own popup / pulse shots)
            else
            {
                string popup = Game1.CompanionMessages.FirstOrDefault() ?? "";
                if (popup != _lastPopup)
                {
                    _lastPopup = popup;
                    if (popup.Length > 0)
                    {
                        Log((Loc.En("companion_run.popup") + " ") + popup);
                        _shootAt = T + 1.0;
                    }
                }
                if (CompanionDirector.Highlight != null || CompanionDirector.HighlightEntity != null)
                {
                    if (!_pulseShot)
                    {
                        _pulseShot = true;
                        _shootAt = T + 0.5;
                        Log((Loc.En("companion_run.pulse") + " ") + (CompanionDirector.Highlight ?? CompanionDirector.HighlightEntity?.Name));
                    }
                }
                else
                {
                    _pulseShot = false;
                }
            }
        }

        static void Shots()
        {
            if (_shootAt > 0 && T >= _shootAt && _shots < 24)
            {
                _shootAt = -1; _shots++;
                UIPreview.ShotName = System.IO.Path.Combine(Dir, $"companion_{_shots:00}.png"); UIPreview.ExitAfterShot = false; UIPreview.ReadyToShoot = true;
            }
        }

        static void Become()
        {
            // someone in a town with a market
            _log.AppendLine($"locations with a market: {W.AllLocations.Count(l => l.Market != null)}, with traders too: {W.AllLocations.Count(l => l.Market != null && l.TradersAtThisLocation.Count > 0)}");
            var chosen = W.AllHistoricalArchitects.Where(a => a.IsAlive && a.Location?.Market != null && W.HumanoidRaces.Contains(a.Race) && a.AssociatedQuest == null)
                .OrderBy(a => a.ID).FirstOrDefault();
            if (chosen == null)
            {
                Fail("nobody lives in a town with a market");
                return;
            }
            _market = chosen.Location.Market; _marketD = _market.Block.District;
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
            chosen.Level = 0;
            chosen.MainHeldObject = null; chosen.OffHeldObject = null;
            chosen.Inventory.RemoveAll(o => o.IsWeapon);
            for (int i = 0; i < 80; i++) chosen.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null));
            chosen.CompanionColor = Game1.FlamingSphereNames.Keys.First(k => k != "nocomp");
            Companion.Mode = 2;
            CompanionDirector.Speed = double.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_COMPANION_SPEED"), out var sp) && sp > 0 ? sp : 6;
            CompanionDirector.IgnoreFocus = true;   // the test window isn't focused
            W.GameMode = "chronicle";
            Architect.TestEveryCycle = a => { if (a == chosen && a.IsAlive) { a.Energy = Math.Max(a.Energy, a.MaxEnergy); a.Bleeding = 0; a.Pain = 0; } };
            Game1.UpdateTravelButtons();
            chosen.Block?.Architects.Remove(chosen);
            chosen.District = _marketD;
            _marketD.Load();
            if (_market.Rooms.Count == 0)
            {
                Fail("the market has no rooms after loading");
                return;
            }
            chosen.Block = _market.Block;
            chosen.Room = _market.Rooms[0];
            _market.Rooms[0].Architects.Add(chosen);
            if (!Game1.LoadedArchitects.Contains(chosen))
            {
                Game1.LoadedArchitects.Add(chosen);
            }
            Game1.SwitchState("partyturn", false);
            _log.AppendLine($"chosen {chosen.Name} of {chosen.Location.Name}; market {_market.Name} in {_marketD.Name}");
        }

        static void Fail(string why) { _log.AppendLine((Loc.En("companion_run.fail") + " ") + why); Finish(); }

        static void Finish()
        {
            System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "companion_run.txt"), _log.ToString());
            UIPreview.ShotName = System.IO.Path.Combine(Dir, "companion_end.png"); UIPreview.ExitAfterShot = true; UIPreview.ReadyToShoot = true;
            _phase = 9;
        }
    }
}
