using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class BoatPlaytest
    {
        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;
        static Party P => W.GamePlayerAssociation.ActiveParty;
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") is { Length: > 0 } p ? p : "boatplay.txt";
        static int TurnsPerEvent => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_BOAT_TURNS"), out var t) ? t : 25;

        static readonly string[] Events = { Pirates.UnitType, "bandits", "traveler", "vagabond", "adventurer", "priest", "wildcreatures", "shiba", "shadebeast", "construct", "breakhull" };

        static string _phase = "start";
        static int _frames, _stateFrames, _event, _turns, _pass, _fail;
        static void Shot(string name)
        {
            string b = Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT");
            if (string.IsNullOrEmpty(b))
            {
                return;
            }
            UIPreview.ShotName = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(b)), name + ".png"); UIPreview.ExitAfterShot = false; UIPreview.ReadyToShoot = true;
        }

        static int _aimShots, _shotIn, _stateLog, _annStart;

        static void PirateCheck()
        {
            if (Events[_event] != Pirates.UnitType)
            {
                return;
            }
            var said = Game1.Announcements.Skip(_annStart).Select(a => a.Data ?? "").ToList();
            int theirShots = said.Count(l => l.Contains("fires a cannon at " + Me.ReferredToNames[0]) || l.Contains("fires a cannon at " + Me.Name));
            int closer = said.Count(l => l.Contains("gets closer to"));
            Check(theirShots > 0, $"[pirates] the pirates fired their cannons ({theirShots} shots)");
            Check(closer == 0, $"[pirates] nobody tried to close in across the water ({closer} 'gets closer' lines)");
        } static bool _aimClicked, _aimWasOn;
        static int _lastHull, _wait, _watchTurns = -1, _watchFrames;
        static bool _sunk;
        static string _lastState;
        static Location _cove;
        static Unit _unit;
        static readonly StringBuilder _log = new();
        static readonly Random _r = new Random(7);

        static void Log(string s) { _log.AppendLine(s); try { File.WriteAllText(LogPath, $"BOAT PLAYTEST: {_pass} passed, {_fail} failed. World '{W?.Name}', seed {W?.Seed}. Phase {_phase}, state {Game1.GameState}.\n\n" + _log); } catch { } }
        static void Check(bool ok, string what)
        {
            if (ok)
            {
                _pass++;
            }
            else
            {
                _fail++;
            }
            Log($"[{(ok ? "PASS" : "FAIL")}] {what}");
        }
        static void Go(string phase) { _phase = phase; _stateFrames = 0; Log($"-- {phase} (state {Game1.GameState})"); }

        public static void Tick(Game1 game)
        {
            _frames++; _stateFrames++;
            if (Game1.GameState != _lastState)
            {
                if (_phase == "play" && _stateLog++ < 80)
                {
                    Log($"   state {_lastState} -> {Game1.GameState} (turn {_turns}, aiming {CannonGame.Active}, last cmd {Me?.LastCommand})");
                }
                _lastState = Game1.GameState;
                _stateFrames = 0;
            }
            if (W?.GamePlayerAssociation != null && Environment.GetEnvironmentVariable("LIGHTREALM_BOAT_DIAG") == "1")
            {
                foreach (var a in Game1.LoadedArchitects.Where(a => a != null && ((a.MainHeldObject != null && a.MainInteractionAppendage == null) || (a.OffHeldObject != null && a.OffInteractionAppendage == null))))
                    Log($"  diag: {a.Name} race {a.Race?.Name} prof {a.Profession} parts {a.BodyParts.Count} main {a.MainHeldObject?.Type} off {a.OffHeldObject?.Type} appendage names {a.Race?.MainInteractionAppendage}/{a.Race?.OffInteractionAppendage} unit {a.Unit?.Type}");
            }
            if (W?.GamePlayerAssociation != null && Environment.GetEnvironmentVariable("LIGHTREALM_BOAT_DIAG") == "1")
            {
                foreach (var a in Game1.LoadedArchitects.Where(a => a != null && a.BodyParts.Count == 0))
                    Log($"  diag0: {a.Name} race {a.Race?.Name} alive {a.IsAlive} prof {a.Profession} unit {a.Unit?.Type} block {a.Block?.ID} state {Game1.GameState} phase {_phase}");
            }
            try { Step(game); }
            catch (Exception ex) { _fail++; Log($"[FAIL] {_phase}: the driver threw {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}"); Done(game); }
            if (_stateFrames > 3000)
            {
                Check(false, $"{_phase}: stuck in state {Game1.GameState} for 3000 frames");
                Done(game);
            }
        }

        static void Done(Game1 game) { _phase = "done"; Log(("\n" + Loc.En("boat_playtest.done"))); game.Exit(); }

        static bool Through()
        {
            switch (Game1.GameState)
            {
                case "exposition":
                    if (_stateFrames % 15 == 5 && P?.CurrentEvent == null)
                    {
                        UIPreview.InjectKeys.Add(Keys.Space);
                    }
                    return true;
                case "savinggame": case "otherturn": case "switchtotravelexposition": return true;
                case "reaction": case "messagereply":
                    if (_stateFrames % 20 == 10)
                    {
                        UIPreview.InjectKeys.Add(Game1.GameState == "messagereply" ? Keys.T : Keys.S);
                    }
                    return true;   // (as a player answers them: Escape opened the menu over them)
                case "optionsmenu":
                    if (_stateFrames % 20 == 10)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    return true;   // (an Escape that landed after the prompt it was for closed)
            }
            return false;
        }

        static void Step(Game1 game)
        {
            switch (_phase)
            {
                case "start":
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                    StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"boat playtest, phase {_phase}, event {(_event < Events.Length ? Events[_event] : "-")}, turn {_turns}");
                    Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 60;
                    if (Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") is { Length: > 0 } seed)
                    {
                        Game1.SeedPrompt = seed;
                    }
                    Game1.SwitchState("generatingworld", false);
                    Go("world");
                    return;

                case "world":
                    if (Game1.GameState != "choosegamemode" || W == null)
                    {
                        return;
                    }
                    _cove = W.AllLocations.Where(l => l != null && l.Type == "cove" && l.Districts.Count > 0).OrderBy(l => l.ID).FirstOrDefault();
                    if (_cove == null)
                    {
                        Check(false, "this world has no cove (pick another LIGHTREALM_DET_SEED)");
                        Done(game);
                        return;
                    }
                    BecomeAdventurer();
                    Go("to cove");
                    return;

                case "to cove":
                    if (Game1.GameState == "travelmenu")
                    {
                        P.MapCursorX = _cove.X; P.MapCursorZ = _cove.Z; P.MapCursorDistrict = 0;
                        if (_stateFrames % 30 == 10)
                        {
                            UIPreview.InjectKeys.Add(Keys.Enter);
                        }
                        return;
                    }
                    if (Through())
                    {
                        return;
                    }
                    if (Game1.GameState == "partyturn" && Me?.Location == _cove)
                    {
                        Check(true, $"arrived at the cove {_cove.Name}");
                        Go("buy");
                    }
                    else if (_stateFrames % 40 == 20)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    return;

                case "buy":
                {
                    if (Game1.GameState != "partyturn")
                    {
                        Through();
                        return;
                    }
                    var catalog = _cove.Districts.SelectMany(d => d.DistrictMap).SelectMany(b => b.Structures).SelectMany(s => s.Rooms).SelectMany(r => r.Objects).FirstOrDefault(o => o?.Type == Pirates.ShipCatalog);
                    Check(catalog != null, "the cove has a Ship Catalog");
                    if (catalog == null)
                    {
                        Done(game);
                        return;
                    }
                    var cave = _cove.AllStructures.First(s => s.Rooms.Any(r => r.Objects.Contains(catalog)));
                    Check(cave.Block.Architects.Count(Pirates.IsCoveDebtshiba) == Pirates.CoveDebtshibas, $"debtshibas in pirate hats guard the cave ({cave.Block.Architects.Count(Pirates.IsCoveDebtshiba)})");
                    // walk there (as the party would: to the cave's block, then in)
                    Relocation.MoveWithin(Me, cave.Block, null, null);
                    Me.CooldownCycles = 0; Me.Enter(cave, false);
                    if (Me.Room?.Objects.Contains(catalog) != true)
                    {
                        Relocation.MoveWithin(Me, cave.Block, cave, cave.Rooms.First(r => r.Objects.Contains(catalog)));
                    }
                    for (int i = 0; i < Pirates.VesselPrice; i++) Me.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null));
                    Me.CooldownCycles = 0;
                    _wait = 0;
                    Go("buy button");
                    return;
                }

                case "buy button":
                    // the Buy Vessel button
                    if (Game1.GameState != "partyturn")
                    {
                        Through();
                        return;
                    }
                    if (P.Vessel != null)
                    {
                        Check(!P.Vessel.Active, "bought a vessel with the Buy Vessel button (it waits for us to leave)");
                        // the cave keeps a debt book like a market: the ship is owed until fragments are left here
                        var book = Me.Structure;
                        Check(book != null && book.KeepsBook && book.MarketDebtOf(Me) == -Pirates.VesselPrice * Pirates.FragmentValue, $"buying in the cove owes its price ({book?.MarketDebtOf(Me)})");
                        var vit = Me.Inventory.Where(o => o.Type == "fragment" && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium).Take(Pirates.VesselPrice).ToList();
                        foreach (var f in vit) { Me.CooldownCycles = 0; CommandProcessor.RunCommand(Me, "drop_item", new List<Entity> { f }, Game1.LoadedArchitects, W, Game1.r, CommandProcessor.ClickShortcut); }
                        Check(book == null || book.MarketDebtOf(Me) >= 0, $"dropping {vit.Count} fragments in the cave paid the ship ({book?.MarketDebtOf(Me)})");
                        Check(Me.Room != null && vit.All(f => Me.Room.Objects.Contains(f)), "the fragments stay in the cave");
                        Go("leave cove");
                        return;
                    }
                    if (++_wait > 600)
                    {
                        Check(false, $"the Buy Vessel button bought nothing (visible {Game1.BuyVesselButton.Visible}, locked {Game1.BuyVesselButton.InvisibleLock})");
                        Done(game);
                        return;
                    }
                    if (_wait % 30 == 10 && Me.CooldownCycles <= 0 && !Game1.BuyVesselButton.InvisibleLock)
                    {
                        UIPreview.InjectClick = Game1.BuyVesselButton.Hitbox.Center;
                    }
                    return;

                case "leave cove":
                    if (_stateFrames == 1)
                    {
                        Me.CooldownCycles = 0;
                        Me.Exit();
                        Shot("cove_debtshibas");
                        return;
                    }
                    if (_stateFrames < 4)
                    {
                        return;
                    }
                    if (Game1.GameState != "partyturn")
                    {
                        Through();
                        return;
                    }
                    for (int i = 0; i < 5 && Me.Room != null; i++) { Me.CooldownCycles = 0; Me.Exit(); }
                    LocationTransfer.LeaveLocation(Me.Location, true);
                    Go("aboard");
                    return;

                case "aboard":
                    if (Game1.GameState != "travelmenu")
                    {
                        Through();
                        return;
                    }
                    Check(P.Vessel?.Active == true && W.WorldMap[P.Vessel.X + P.Vessel.Z * W.Width].Biome == "ocean", $"the vessel waits on the water ({P.Vessel?.X},{P.Vessel?.Z})");
                    // step onto it from the cove's tile (the cove may be its tile already)
                    var (vx, vz) = (P.Vessel.X, P.Vessel.Z);
                    if (P.MapCursorX != vx || P.MapCursorZ != vz)
                    {
                        P.MapCursorX = vx;
                        P.MapCursorZ = vz;
                    } // (walking the coast to it)
                    Check(Pirates.Aboard(P), "aboard on the travel map");
                    Go("sail");
                    return;

                case "sail":
                {
                    if (Game1.GameState != "travelmenu")
                    {
                        Through();
                        return;
                    }
                    if (_event >= Events.Length)
                    {
                        Go("home");
                        return;
                    }
                    if (P.Vessel == null)
                    {
                        // sunk in the last fight
                        P.Vessel = new Vessel { Active = true, X = P.MapCursorX, Z = P.MapCursorZ };
                        Log(("  " + Loc.En("boat_playtest.test_a_new_vessel_after_the")));
                    }
                    _sunk = false;
                    // the next open-sea tile: put the disturbance there and sail onto it
                    var next = Neighbours(P.MapCursorX, P.MapCursorZ).Select(t => W.WorldMap[t.x + t.z * W.Width])
                                  .Where(r => r.Biome == "ocean" && r.Location == null && string.IsNullOrEmpty(r.PortName) && r.Units.Count == 0).OrderBy(_ => _r.Next()).FirstOrDefault();
                    if (next == null)
                    {
                        // hemmed in (a coast, a crowd of units): sail on a tile over any water and look again
                        var on = Neighbours(P.MapCursorX, P.MapCursorZ).Where(t => W.WorldMap[t.x + t.z * W.Width].Biome == "ocean" && W.WorldMap[t.x + t.z * W.Width].Location == null).OrderBy(_ => _r.Next()).FirstOrDefault();
                        if (on == default || ++_wait > 20)
                        {
                            Check(false, $"no open sea to sail to (at {P.MapCursorX},{P.MapCursorZ}, aboard {Pirates.Aboard(P)})");
                            Done(game);
                            return;
                        }
                        int ox = P.MapCursorX, oz = P.MapCursorZ;
                        game.TravelStep(on.x - ox, on.z - oz);
                        if (P.MapCursorX == ox && P.MapCursorZ == oz)
                        {
                            Check(false, $"couldn't sail on from {ox},{oz} (aboard {Pirates.Aboard(P)}, vessel at {P.Vessel?.X},{P.Vessel?.Z})");
                            Done(game);
                            return;
                        }
                        return;
                    }
                    _wait = 0;
                    string kind = Events[_event];
                    _unit = MakeUnit(kind == "breakhull" ? Pirates.UnitType : kind, next);
                    next.Units.Add(_unit);
                    int fx = P.MapCursorX, fz = P.MapCursorZ;
                    game.TravelStep(next.X - fx, next.Z - fz);
                    Check(P.MapCursorX == next.X && P.MapCursorZ == next.Z && Pirates.Aboard(P), $"[{kind}] sailed one tile aboard ({fx},{fz} -> {next.X},{next.Z})");
                    Check(Game1.StoredEvent == _unit, $"[{kind}] found the disturbance at sea");
                    Go("approach");
                    return;
                }

                case "approach":
                    // the real keys: Enter on the map (approach the disturbance), then Y (approach cautiously)
                    if (Game1.GameState == "travelmenu")
                    {
                        if (_stateFrames % 30 == 10)
                        {
                            UIPreview.InjectKeys.Add(Keys.Enter);
                        }
                        return;
                    }
                    if (Game1.GameState == "exposition" && P.CurrentEvent != null)
                    {
                        if (_stateFrames % 30 == 10)
                        {
                            UIPreview.InjectKeys.Add(Keys.Y);
                        }
                        return;
                    }
                    if (Through())
                    {
                        return;
                    }
                    if (Game1.GameState == "partyturn")
                    {
                        string kind = Events[_event];
                        Check(Me.District?.IsLoaded == true && Me.Location.X == _unit.Region.X && Me.Location.Z == _unit.Region.Z, $"[{kind}] approached: loaded at the tile");
                        Check(Pirates.OnBoat(Me), $"[{kind}] aboard in the encounter (block {Me.Block?.Biome}, vessel block {P.Vessel?.BlockId})");
                        if (kind == "breakhull")
                        {
                            Pirates.HullTakes(Me, 100000);
                            Check(P.Vessel == null && !Pirates.OnBoat(Me), "[breakhull] the hull broke mid-fight");
                            _turns = TurnsPerEvent - 3;
                        }
                        else
                        {
                            _turns = 0;
                        }
                        _annStart = Game1.Announcements.Count;
                        Go("play");
                    }
                    return;

                case "play":
                {
                    if (P.Vessel == null && Events[_event] != "breakhull" && !_sunk)
                    {
                        _sunk = true;
                        Check(_lastHull <= Pirates.HullMax / 2, $"[{Events[_event]}] the foe sank our vessel (turn {_turns}, hull was {_lastHull}/{Pirates.HullMax} a turn before): we swim");
                    }
                    if (P.Vessel != null)
                    {
                        _lastHull = P.Vessel.Hull;
                    }
                    foreach (var pa in P.Architects.Where(x => x.IsAlive && x.Energy < x.MaxEnergy / 3)) { pa.Energy = pa.MaxEnergy; pa.Bleeding = 0; pa.Pain = 0; }
                    if (Game1.GameState == "dead")
                    {
                        Check(true, $"[{Events[_event]}] the party fell at sea (turn {_turns}): the death screen came up cleanly");
                        Done(game);
                        return;
                    }
                    if (!string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        return; // (a screen fade: no input until it's done, as in play)
                    }
                    if (Game1.GameState == "travelmenu" && Me.Block == null)
                    {
                        // sailed off the edge of the encounter: that's leaving it too
                        Check(Pirates.Aboard(P) || _sunk || Events[_event] == "breakhull", $"[{Events[_event]}] sailed out of the encounter, still aboard (turn {_turns})");
                        PirateCheck();
                        if (Events[_event] == "breakhull")
                        {
                            Go("swim");
                            return;
                        }
                        _event++;
                        Go("sail");
                        return;
                    }
                    // a watchdog: the turns stopped coming (say why, and move on)
                    if (_turns != _watchTurns)
                    {
                        _watchTurns = _turns;
                        _watchFrames = 0;
                    }
                    else if (++_watchFrames > 6000)
                    {
                        Check(false, $"[{Events[_event]}] turns stopped at {_turns}: state {Game1.GameState}, me {Me?.Name} cooldown {Me?.CooldownCycles} alive {Me?.IsAlive} block {Me?.Block?.ID} room {Me?.Room != null} switching '{Game1.StateToSwitchTo}' cmd stage {Game1.CommandBuilderStage} inv {Game1.InInventory} turnArch {Game1.MostRecentPartyTurnArchitect?.Name} combat {Me?.CombatCycles}");
                        Done(game); return;
                    }
                    if (Game1.GameState != "partyturn")
                    {
                        Through();
                        return;
                    }
                    if (!P.Architects.Any(a => a.IsAlive))
                    {
                        Check(false, $"[{Events[_event]}] the party died at sea (turn {_turns})");
                        Done(game);
                        return;
                    }
                    // aiming the cannon: every other shot clicked on the red diamond, the rest left to miss
                    if (CannonGame.Active)
                    {
                        if (_aimShots % 2 == 0 && CannonGame.OnTarget && !_aimClicked)
                        {
                            UIPreview.InjectClick = CannonGame.Centre;
                            _aimClicked = true;
                            if (_aimShots < 3)
                            {
                                Shot("aim_" + _aimShots);
                            }
                        }
                        _aimWasOn = true;
                        return;
                    }
                    if (_aimWasOn)
                    {
                        _aimWasOn = false;
                        _aimClicked = false;
                        _aimShots++;
                        if (_aimShots <= 4)
                        {
                            _shotIn = 14;
                        }
                    }
                    if (_shotIn > 0 && --_shotIn == 0)
                    {
                        Shot("cannon_" + _aimShots);
                    }
                    if (Me.CooldownCycles > 0 || _stateFrames < 2)
                    {
                        return;
                    }
                    if (_turns >= TurnsPerEvent)
                    {
                        Check(true, $"[{Events[_event]}] played {_turns} turns at sea");
                        PirateCheck();
                        Go("leave event");
                        return;
                    }
                    _turns++;
                    if (_turns == 3)
                    {
                        Shot("boat_" + Events[_event]); // (with LIGHTREALM_UISHOT: the scene at sea)
                    }
                    Act();
                    return;
                }

                case "leave event":
                    if (!string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        return;
                    }
                    if (Game1.GameState != "partyturn")
                    {
                        Through();
                        return;
                    }
                    for (int i = 0; i < 5 && Me.Room != null; i++) { Me.CooldownCycles = 0; Me.Exit(); }
                    var here = Me.District;
                    LocationTransfer.LeaveLocation(Me.Location, true);
                    Check(!here.IsLoaded && (P.Vessel == null || P.Vessel.BlockId == 0), $"[{Events[_event]}] left the encounter");
                    if (Events[_event] == "breakhull")
                    {
                        Check(P.Vessel == null, "[breakhull] no vessel after leaving");
                        Go("swim");
                        return;
                    }
                    Check(Pirates.Aboard(P) || _sunk, $"[{Events[_event]}] still aboard on the map");
                    _event++;
                    Go("sail");
                    return;

                case "swim":
                {
                    if (Game1.GameState != "travelmenu")
                    {
                        Through();
                        return;
                    }
                    int fx = P.MapCursorX, fz = P.MapCursorZ;
                    var to = Neighbours(fx, fz).First();
                    game.TravelStep(to.x - fx, to.z - fz);
                    Check(P.MapCursorX != fx || P.MapCursorZ != fz, "[breakhull] swam on with no vessel (not stranded)");
                    Check(CannonGame.Hits > 0 && CannonGame.Misses > 0, $"the aiming game was played: {CannonGame.Hits} hits (clicked on target), {CannonGame.Misses} misses ({_aimShots} shots)");
                    Done(game);
                    return;
                }

                case "home":
                    // all events done (the hull test is last): nothing else
                    Check(CannonGame.Hits > 0 && CannonGame.Misses > 0, $"the aiming game was played: {CannonGame.Hits} hits (clicked on target), {CannonGame.Misses} misses ({_aimShots} shots)");
                    Done(game);
                    return;
            }
        }

        static void Act()
        {
            var foes = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && a.District == Me.District && !P.Architects.Contains(a) && a.Block != null).ToList();
            var target = foes.FirstOrDefault(f => Math.Max(Math.Abs(f.Block.X - Me.Block.X), Math.Abs(f.Block.Z - Me.Block.Z)) <= Pirates.CannonReach);
            if (target != null && Pirates.CanFireCannon(Me) && Me.Energy >= Pirates.CannonEnergy && _turns % 3 == 0)
            {
                Run("fire_cannon", target, "fire cannon at " + target.Name);
                return;
            }
            var dirs = new[] { "north", "south", "east", "west", "northeast", "northwest", "southeast", "southwest" };
            string dir = dirs[_r.Next(dirs.Length)];
            Me.Move(dir);   // (the first press aims, the second goes: two turns, as typed)
        }

        static void Run(string cmd, Entity subject, string typed)
        {
            Me.LastCommand = cmd; Me.LastEntities = new List<Entity> { subject };
            CommandProcessor.RunCommand(Me, cmd, new List<Entity> { subject }, Game1.LoadedArchitects, W, Game1.r, typed);
        }

        static IEnumerable<(int x, int z)> Neighbours(int x, int z) =>
            new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1) }.Select(t => (x: x + t.Item1, z: z + t.Item2)).Where(t => t.x >= 0 && t.z >= 0 && t.x < W.Width && t.z < W.Length);

        static Unit MakeUnit(string kind, Region at)
        {
            if (kind == Pirates.UnitType)
            {
                var u = Pirates.Spawn(W, _cove);
                if (u != null)
                {
                    u.Region.Units.Remove(u);
                    u.Region = at;
                    return u;
                }
            }
            var crew = new EntityList<Architect>();
            var race = W.BanditRace(_cove);
            Architect A(Race r, string prof, string kit, int level)
            {
                var a = new Architect("", Game1.Sexes[W.rnd.Next(2)], r ?? race, W.rnd.Next(16, 39), prof, new EntityList<Object>(), null, null, null, "", level, false);
                if (kit != null)
                {
                    a.KitOutArchitect(kit);
                }
                a.Name = W.GenerateUniqueArchitectName(a);
                a.HomeLocation = _cove;
                crew.Add(a);
                return a;
            }
            switch (kind)
            {
                case "bandits": for (int i = 0; i < 4; i++) A(null, "bandit", "generic2", 3).OppositionTags.Add("intruders"); break;
                case "traveler": A(null, "traveler", null, 3); break;
                case "vagabond": A(W.HumanoidRaces[0], "vagabond", "vagabond", 3); break;
                case "adventurer": A(W.HumanoidRaces[0], "adventurer", "adventurer", 3); break;
                case "priest": A(W.HumanoidRaces[0], "priest", "priest", 1); break;
                case "wildcreatures": { var wr = W.WildRaces[0]; for (int i = 0; i < 4; i++) A(wr, "beast", null, 2); break; }
                case "shiba": A(W.GetRace("shiba"), "shiba", null, 3); break;
                case "shadebeast": A(W.GetRace("shadebeast"), "shadebeast", null, 3); break;
                case "construct": A(W.ConstructRaces[0], "construct", null, 3); break;
            }
            var unit = new Unit(at, kind == "traveler", kind, crew, kind == "traveler" ? _cove : null);
            foreach (var a in crew) a.Unit = unit;
            return unit;
        }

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
            chosen.Level = 5;   // (a fighting chance against pirates)
            W.GameMode = "chronicle";
            Game1.UpdateTravelButtons();
            Game1.SwitchState("travelmenu", false);
        }
    }
}
