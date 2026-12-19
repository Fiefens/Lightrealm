using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    public static class AscendantStress
    {
        static int _phase, _frames, _step;
        static bool _started;
        static Random _r = new Random(12345);
        static string _log, _events, _rolls;
        static readonly Dictionary<string, int> _opCount = new(), _opFail = new();
        static readonly Dictionary<string, int[]> _results = new();   // action -> MaV, MiV, MiD, MaD
        static readonly List<string> _violations = new();
        static int _eventIdx;
        static int _conquestTries, _conquestWins, _assocDeaths;
        static Location _conquestTarget;
        static int _conquestWait;
        static long _subsidy;
        static int _topUps;
        static int _captured, _rescues, _armiesSeen, _armyWins, _armyLosses, _hires, _incomeTotal, _missionSpend;
        static readonly HashSet<Expedition> _armySeen = new();
        static readonly HashSet<string> _skipTargets = new();
        static string _lastOp = "";
        static bool _savedLoaded;

        static int ChaosSteps => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_STRESS_STEPS"), out var n) ? n : 700;
        const int ConquestSteps = 400;

        static World W => Game1.GameWorld;
        static Association A => Game1.GameWorld.GamePlayerAssociation;

        static void Log(string s) => File.AppendAllText(_log, s + Environment.NewLine);

        public static void Tick(Game1 game)
        {
            _log ??= Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "stress.txt";
            _events ??= Path.ChangeExtension(_log, null) + "_events.txt";
            _rolls ??= Path.ChangeExtension(_log, null) + "_rolls.csv";

            if (Game1.GameState == "mainscreen" && !_started)
            {
                _started = true;
                Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 120;
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                return;
            }
            if (_phase == 0 && Game1.GameState == "choosegamemode" && W != null)
            {
                _phase = 1;
                W.GameMode = "ascendant";
                // the game takes the first civilization of the chosen race
                var civ = W.Civilizations.Where(c => c.Alpha != null && c.Alpha.IsAlive && W.HumanoidRaces.Contains(c.PrimaryInhabitantRace)
                        && W.Civilizations.First(o => o.PrimaryInhabitantRace == c.PrimaryInhabitantRace && o.Alpha != null) == c)
                    .OrderByDescending(c => c.Citizens.Count(a => a.IsAlive && !a.Bound)).FirstOrDefault();
                Game1.CurrentlySelectingRace = civ != null ? W.Races.IndexOf(civ.PrimaryInhabitantRace) : 1;
                Game1.CurrentlySelectingStarterValue = 2;   // monarch: the most people to break things with
                Game1.SwitchState("choosefounderoptions", false);
                return;
            }
            if (_phase == 1)
            {
                if (Game1.GameState == "choosefounderoptions" && ++_frames % 20 == 0)
                {
                    UIPreview.InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.Enter);
                }
                if (Game1.GameState == "ascendant")
                {
                    _phase = 2; _frames = 0;
                    File.WriteAllText(_rolls, "phase,action,mode,attack,defense,chance,result,squadSize,present,armed,armored,defNamed,defMilitia,calamity,lost,captured,defLost,militiaLost,locType,locPop,biome\n");
                    _eventIdx = A.LatestHistoricalAnalysisIndex;
                    WorldgenSummary();
                    StressCommon.InstallCrashLogger(_log, () => $"phase {_phase} step {_step}, last op {_lastOp}");
                    foreach (var line in StressCommon.ScanLedger("start")) Log("  LEDGER " + line);
                    Log($"START {A.Name}: parties {A.Parties.Count}, associates {A.Associates.Count}, wealth {AscendantOps.Wealth()}, year {W.Cycle / 290304000}");
                    for (int i = 0; i < 4000; i++) A.Resources.Add(AscendantOps.NewFragment());   // enough money to keep playing
                }
                return;
            }
            if (_phase < 2)
            {
                return; // still generating the world / choosing the founder
            }

            if (Game1.GameState == "associationcollapse")
            {
                Log($"ASSOCIATION ENDED at step {_step} (phase {_phase}): reason {Game1.AssocCollapseReason}");
                Finish(game);
                return;
            }
            if (Game1.GameState != "ascendant")
            {
                if (++_frames > 600)
                {
                    Log("LEFT ASCENDANT to " + Game1.GameState + " at step " + _step);
                    Finish(game);
                }
                return;
            }
            _frames = 0;

            // Keep the money flowing so the mechanics get exercised
            int wealth = AscendantOps.Wealth();
            int floor = Math.Max(1000, AscendantOps.UpkeepPerDay() * 400);
            if (wealth < floor)
            {
                int add = floor * 2 - wealth;
                for (int i = 0; i < add; i++) A.Resources.Add(AscendantOps.NewFragment());
                _subsidy += add;
            }
            if (A.AscendantInstability > 100)
            {
                _subsidy += A.AscendantInstability;
                A.AscendantInstability = 0;
            }

            try
            {
                if (_phase == 2)
                {
                    Chaos(game);
                    if (++_step >= ChaosSteps)
                    {
                        Summary("after chaos");
                        _phase = 3;
                        _step = 0;
                    }
                }
                else if (_phase == 3)
                {
                    Conquest(game);
                    if (++_step >= ConquestSteps)
                    {
                        Summary("after conquest");
                        Finish(game);
                    }
                }
            }
            catch (Exception ex)
            {
                Count(_opFail, "EXCEPTION");
                Log($"EXCEPTION at step {_step}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                if (++_step >= (_phase == 2 ? ChaosSteps : ConquestSteps))
                {
                    Summary($"after phase {_phase} (last step threw)");
                    if (_phase == 2)
                    {
                        _phase = 3;
                        _step = 0;
                    }
                    else
                    {
                        Finish(game);
                    }
                }
            }

            if (A.AscendantInstability > 0)
            {
                _subsidy += A.AscendantInstability;
                A.AscendantInstability = 0;
            }
            if (_phase >= 2)
            {
                CheckInvariants();
                DumpEvents();
                TrackResponse();
            }
            if (_step % 100 == 0 && _step > 0)
            {
                Summary($"phase {_phase} step {_step}");
                try { foreach (var line in StressCommon.ScanLedger($"phase {_phase} step {_step}")) Log("  LEDGER " + line); } catch (Exception ex) { Log("ledger scan threw " + ex.Message); }
            }
        }

        // chaos

        static readonly string[] Ops =
        {
            "action", "action", "action", "action", "assault", "found", "build", "build", "band", "disband", "move",
            "deploy", "deploy", "war", "peace", "skipday", "skipweek", "skipweek", "skipmonth", "paydebt", "sell", "give", "take",
            "tab", "items", "itemsdead", "select", "leader", "killmember", "rescue",
            "worldevent", "worldevent", "lair", "oddfound", "preview", "saveload", "buildmany", "oddmission",
        };

        static void Chaos(Game1 game)
        {
            AscendantOps.Tidy();
            // the chaos bot is reckless
            if (A.Associates.Count(a => !a.Bound) < 6 && A.Parties.Count > 0)
            {
                var spare = W.AllHistoricalArchitects.Where(a => a.IsAlive && !a.Bound && !a.IsCalamity && !a.IsColossal && a.Group == null && a.Location != null && !A.Associates.Contains(a)).Take(4).ToList();
                foreach (var a in spare) { A.Associates.Add(a); A.Parties[0].Architects.Add(a); _topUps++; }
            }
            string op = Ops[_r.Next(Ops.Length)];
            _lastOp = op;
            Count(_opCount, op);
            bool ok = true;
            var parties = A.Parties.ToList();
            var p = parties.Count > 0 ? parties[_r.Next(parties.Count)] : null;

            switch (op)
            {
                case "action":
                    {
                        var loc = p?.Leader?.Location;
                        if (loc == null)
                        {
                            ok = false;
                            break;
                        }
                        var d = loc.Districts[_r.Next(loc.Districts.Count)];
                        string[] acts = { "recruitment", "takeover", "incite", "killassorted", "kidnapassorted", "killtarget", "kidnaptarget", "artifacttheft", "razebuilding" };
                        string act = acts[_r.Next(acts.Length)];
                        ok = RunAction(p, act, loc, d);
                        break;
                    }
                case "assault":
                    {
                        var loc = p?.Leader?.Location;
                        if (loc == null)
                        {
                            ok = false;
                            break;
                        }
                        if (!AscendantOps.IsEnemyLocation(loc) && loc.HomeCivilization != null && loc.HomeCivilization != AscendantOps.PlayerCivilization())
                        {
                            AscendantOps.DeclareWar(loc.HomeCivilization);
                        }
                        if (!AscendantOps.IsEnemyLocation(loc))
                        {
                            ok = false;
                            break;
                        }
                        Roll("assault", p, loc, () => AscendantOps.Assault(p, loc, loc.Districts[0]));
                        break;
                    }
                case "found":
                    {
                        if (p == null)
                        {
                            ok = false;
                            break;
                        }
                        var home = p.Leader?.Location?.Region ?? W.WorldMap[A.AscendantX + A.AscendantZ * W.Width];
                        var spots = W.WorldMap.Where(r => Math.Abs(r.X - home.X) < 8 && Math.Abs(r.Z - home.Z) < 8 && AscendantOps.CannotFound(p, r) == null).ToList();
                        if (spots.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        ok = AscendantOps.Found(p, spots[_r.Next(spots.Count)]) != null;
                        break;
                    }
                case "build":
                    {
                        var mine = W.AllLocations.Where(AscendantOps.Controls).ToList();
                        if (mine.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        var l = mine[_r.Next(mine.Count)];
                        var (type, cost, _) = AscendantOps.Buildable[_r.Next(AscendantOps.Buildable.Length)];
                        ok = AscendantOps.Build(l, l.Districts[_r.Next(l.Districts.Count)], type, cost) != null;
                        break;
                    }
                case "band":
                    {
                        if (p == null || p.Architects.Count < 1)
                        {
                            ok = false;
                            break;
                        }
                        var pick = p.Architects.ToList(); Shuffle(pick); pick = pick.Take(_r.Next(1, pick.Count + 1)).ToList();
                        ok = AscendantOps.Band(pick) != null;
                        break;
                    }
                case "disband":
                    {
                        if (parties.Count < 2)
                        {
                            ok = false;
                            break;
                        }
                        var others = parties.Where(x => x != p).ToList(); var into = others[_r.Next(others.Count)];
                        ok = AscendantOps.Disband(p, into);
                        break;
                    }
                case "move":
                    {
                        if (parties.Count < 2 || p.Architects.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        AscendantOps.MoveMember(p.Architects[_r.Next(p.Architects.Count)], parties.Where(x => x != p).First());
                        break;
                    }
                case "deploy":
                    {
                        if (p == null)
                        {
                            ok = false;
                            break;
                        }
                        var near = W.AllLocations.Where(l => l.Region != null && p.Leader?.Location != null && Math.Abs(l.Region.X - p.Leader.Location.Region.X) + Math.Abs(l.Region.Z - p.Leader.Location.Region.Z) < 20).ToList();
                        if (near.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        AscendantOps.Deploy(p, near[_r.Next(near.Count)]);
                        break;
                    }
                case "war":
                    {
                        var civs = W.Civilizations.Where(c => c.Capitol != null && c != AscendantOps.PlayerCivilization()).ToList();
                        if (civs.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        AscendantOps.DeclareWar(civs[_r.Next(civs.Count)]);
                        break;
                    }
                case "peace":
                    {
                        var en = A.Enemies.ToList();
                        if (en.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        AscendantOps.MakePeace(en[_r.Next(en.Count)]);
                        break;
                    }
                case "skipday": AscendantOps.SkipDays(1); break;
                case "skipweek": AscendantOps.SkipDays(7); break;
                case "skipmonth": AscendantOps.SkipDays(28); break;
                case "paydebt": A.AscendantInstability += _r.Next(0, 40); AscendantOps.PayDebt(); break;
                case "sell":
                    {
                        var goods = A.Resources.Where(o => o.Type != "fragment" && o.Type != "prism").ToList();
                        if (goods.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        AscendantOps.Sacrifice(new[] { goods[_r.Next(goods.Count)] });
                        break;
                    }
                case "give":
                    {
                        var goods = A.Resources.Where(o => o.Type != "fragment").ToList();
                        var who = A.Associates.ToList();
                        if (goods.Count == 0 || who.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        var o = goods[_r.Next(goods.Count)];
                        A.Resources.Remove(o); who[_r.Next(who.Count)].Inventory.Add(o);
                        break;
                    }
                case "take":
                    {
                        var who = A.Associates.Where(a => a.Inventory != null && a.Inventory.Count > 0).ToList();
                        if (who.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        var a = who[_r.Next(who.Count)];
                        var o = a.Inventory[_r.Next(a.Inventory.Count)];
                        a.Inventory.Remove(o); A.Resources.Add(o);
                        break;
                    }
                case "tab": AscendantView.DebugSelect(null, new[] { "Tile", "Squads", "Treasury", "Act", "War" }[_r.Next(5)]); break;
                case "items":
                    if (A.Associates.Count > 0)
                    {
                        AscendantView.DebugItems(A.Associates[_r.Next(A.Associates.Count)]);
                    }
                    break;
                case "itemsdead":
                    {
                        var dead = W.AllHistoricalArchitects.Where(a => !a.IsAlive).Take(50).ToList();
                        if (dead.Count > 0)
                        {
                            AscendantView.DebugItems(dead[_r.Next(dead.Count)]);
                        }
                        break;
                    }
                case "select":
                    {
                        var r = W.WorldMap[_r.Next(W.WorldMap.Count())];
                        AscendantView.DebugSelect(r, "Tile");
                        game.ZoomOnMap = _r.Next(4) == 0;
                        break;
                    }
                case "leader":
                    if (p != null && p.Architects.Count > 0)
                    {
                        AscendantOps.SetLeader(p, p.Architects[_r.Next(p.Architects.Count)]);
                    }
                    break;
                case "rescue":
                    {
                        var caps = AscendantOps.Captives();
                        if (caps.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        var c = caps[_r.Next(caps.Count)];
                        var at = c.Location;
                        var rp = A.Parties.FirstOrDefault(q => at != null && AscendantOps.Present(q, at) > 0);
                        if (rp == null)
                        {
                            if (p != null && at != null)
                            {
                                AscendantOps.Deploy(p, at);
                            }
                            ok = false;
                            break;
                        }
                        Roll("rescue", rp, at, () => AscendantOps.RunMission(rp, "rescue", new EntityList<Entity> { at, c.District ?? at.Districts[0], c }));
                        if (!c.Bound)
                        {
                            _rescues++;
                        }
                        break;
                    }
                case "worldevent":
                    for (int i = 0; i < 3; i++)
                    {
                        try
                        {
                            string s = StressCommon.FuzzWorldAction(_r);
                            if (_r.Next(5) == 0)
                            {
                                Log($"  step {_step}: world: {s}");
                            }
                        }
                        catch (Exception ex) { ok = false; Count(_opFail, "worldevent-throw"); Log($"  step {_step}: WORLD ACTION THREW {ex.GetType().Name}: {ex.Message}\n{string.Join("\n", (ex.StackTrace ?? "").Split('\n').Take(6))}"); }
                    }
                    break;
                case "lair":
                    {
                        // Send a squad at a calamity lair and try to take or raid it.
                        var lairs = W.AllLocations.Where(l => W.CalamityStructures.Contains(l.Type) && l.Districts.Count > 0).ToList();
                        if (p == null || lairs.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        var here = p.Leader?.Location;
                        if (here == null || !W.CalamityStructures.Contains(here.Type))
                        {
                            AscendantOps.Deploy(p, lairs[_r.Next(lairs.Count)]);
                            AscendantOps.SkipDays(14);
                            here = p.Leader?.Location;
                        }
                        if (here == null || !W.CalamityStructures.Contains(here.Type))
                        {
                            ok = false;
                            break;
                        }
                        string act = new[] { "takeover", "killassorted", "razebuilding", "killtarget", "kidnaptarget", "artifacttheft" }[_r.Next(6)];
                        var gov = here.Government;
                        WorldActionInitiator.LastContest = null;
                        ok = RunAction(p, act, here, here.Districts[_r.Next(here.Districts.Count)]);
                        Log($"  step {_step}: LAIR {act} at {here.Name} ({here.Type}) -> {WorldActionInitiator.LastContest?.Result ?? "no contest"}; governed {gov?.Name} -> {here.Government?.Name}; calamity there alive: {W.Calamity.Any(c => c != null && c.IsAlive && (c.HomeLocation == here || c.Location == here))}");
                        break;
                    }
                case "oddfound":
                    {
                        // Founding on water, void, an occupied tile, or far from the squad must be refused cleanly.
                        if (p == null)
                        {
                            ok = false;
                            break;
                        }
                        var odd = new List<Region>();
                        odd.Add(W.WorldMap.FirstOrDefault(r => r.Biome == "ocean"));
                        odd.Add(W.WorldMap.FirstOrDefault(r => r.Biome == "void"));
                        odd.Add(W.WorldMap.FirstOrDefault(r => r.Location != null));
                        odd.Add(W.WorldMap[_r.Next(W.WorldMap.Length)]);
                        foreach (var r in odd.Where(x => x != null))
                        {
                            string why = AscendantOps.CannotFound(p, r);
                            if (why != null)
                            {
                                var made = AscendantOps.Found(p, r);
                                if (made != null)
                                {
                                    Log($"  ODD: Found() built {made.Name} on {r.Biome} at {r.X},{r.Z} although CannotFound said '{why}'");
                                }
                            }
                        }
                        break;
                    }
                case "preview":
                    {
                        var loc = p?.Leader?.Location;
                        if (loc == null)
                        {
                            ok = false;
                            break;
                        }
                        foreach (var act in new[] { "takeover", "recruitment", "incite", "killassorted", "kidnapassorted", "razebuilding", "assault", "rescue" })
                        {
                            var pv = AscendantOps.Preview(p, act, new EntityList<Entity> { loc, loc.Districts[0] });
                            if (pv != null && (double.IsNaN(pv.WinChance) || pv.WinChance < 0 || pv.WinChance > 1))
                            {
                                Log($"  ODD: preview {act} at {loc.Name} gave chance {pv.WinChance}");
                            }
                            AscendantOps.CannotRun(p, act, loc);
                        }
                        break;
                    }
                case "saveload":
                    if (_savedLoaded || _step < 300)
                    {
                        ok = false;
                        break;
                    }
                    _savedLoaded = true;
                    SaveLoad();
                    break;
                case "buildmany":
                    {
                        var mine = W.AllLocations.Where(AscendantOps.Controls).ToList();
                        if (mine.Count == 0)
                        {
                            ok = false;
                            break;
                        }
                        var l = mine[_r.Next(mine.Count)];
                        foreach (var (type, cost, _) in AscendantOps.Buildable)
                        {
                            var d = l.Districts[_r.Next(l.Districts.Count)];
                            string why = AscendantOps.CannotBuild(l, d, cost);
                            var b = AscendantOps.Build(l, d, type, cost);
                            if (why == null && b == null)
                            {
                                Log($"  ODD: Build({type}) in {l.Name} returned null although CannotBuild allowed it");
                            }
                        }
                        break;
                    }
                case "oddmission":
                    {
                        // Missions somewhere the squad isn't, and on a dead target.
                        if (p == null)
                        {
                            ok = false;
                            break;
                        }
                        var far = W.AllLocations.Where(l => l.Districts.Count > 0 && AscendantOps.Present(p, l) == 0).OrderBy(_ => _r.Next()).FirstOrDefault();
                        if (far != null)
                        {
                            string why = AscendantOps.CannotRun(p, "takeover", far);
                            if (why == null)
                            {
                                Log($"  ODD: CannotRun allowed a takeover of {far.Name} with nobody present");
                            }
                        }
                        var dead = W.AllHistoricalArchitects.FirstOrDefault(a => !a.IsAlive && a.Location != null && a.District != null);
                        var loc = p.Leader?.Location;
                        if (dead != null && loc != null)
                        {
                            try { AscendantOps.RunMission(p, "killtarget", new EntityList<Entity> { loc, loc.Districts[0], dead }); }
                            catch (Exception ex) { Log($"  step {_step}: killtarget on a dead person threw {ex.GetType().Name}: {ex.Message}"); ok = false; }
                        }
                        break;
                    }
                case "killmember":
                    // Rare: an associate dies outside an action (illness, accident). Everything should cope.
                    if (_r.Next(6) == 0 && A.Associates.Count > 6)
                    {
                        A.Associates[_r.Next(A.Associates.Count)].IsAlive = false;
                        _assocDeaths++;
                    }
                    break;
            }
            if (!ok)
            {
                Count(_opFail, op);
            }
            AscendantOps.Tidy();
        }

        static void SaveLoad()
        {
            var w = W;
            string name = (w.GamePlayerAssociation?.ActiveParty != null)
                ? $"Legacy of {w.GamePlayerAssociation.ActiveParty.originalLeader.Name}, leader of {w.GamePlayerAssociation.ActiveParty.Name} in {char.ToLower(w.Name[0]) + w.Name.Substring(1)}" : w.Name;
            string dir = Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", name);
            bool existed = Directory.Exists(dir);
            try
            {
                int ledger = w.EntityLedger.Count, assoc = A.Associates.Count, parties = A.Parties.Count, armies = A.Expeditions?.Count ?? 0;
                Game1.SaveGame(w, false);
                Game1.GameWorld = null;
                Game1.LoadGame(dir);
                Log($"SAVE/LOAD at step {_step}: ledger {ledger} -> {W.EntityLedger.Count}, associates {assoc} -> {A.Associates.Count}, squads {parties} -> {A.Parties.Count}, armies {armies} -> {A.Expeditions?.Count ?? 0}, grudges {A.Grudges?.Count ?? 0}, state '{Game1.GameState}'");
                foreach (var line in StressCommon.ScanLedger("after load")) Log("  LEDGER " + line);
            }
            catch (Exception ex) { Log($"SAVE/LOAD THREW {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}"); }
            finally
            {
                try
                {
                    if (!existed && Directory.Exists(dir))
                    {
                        Directory.Delete(dir, true);
                    }
                    if (!existed && Directory.Exists(dir + "_backup"))
                    {
                        Directory.Delete(dir + "_backup", true);
                    }
                }
                catch { }
            }
        }

        static bool RunAction(Party p, string act, Location loc, District d)
        {
            var ents = new EntityList<Entity> { loc, d };
            Entity target = null;
            if (act == "killtarget" || act == "kidnaptarget")
            {
                var ts = d.DistrictArchitects.Where(t => t.IsAlive && !A.Associates.Contains(t)).ToList();
                if (ts.Count == 0)
                {
                    return false;
                }
                target = ts[_r.Next(ts.Count)]; ents.Add(target);
            }
            else if (act == "razebuilding")
            {
                var ss = loc.AllStructures.Where(s => s.Block.District == d).ToList();
                if (ss.Count == 0)
                {
                    return false;
                }
                ents.RemoveAt(1); ents.Add(ss[_r.Next(ss.Count)]);
            }
            else if (act == "artifacttheft")
            {
                var objs = loc.AllStructures.Where(s => s.Block.District == d).SelectMany(s => s.HistoricalObjects.Select(o => (s, o))).ToList();
                if (objs.Count == 0)
                {
                    return false;
                }
                var (s, o) = objs[_r.Next(objs.Count)];
                o.TemporaryStructureStorage = s; ents.Add(s); ents.Add(o);
            }
            Roll(act, p, loc, () => AscendantOps.RunMission(p, act, ents));
            return true;
        }

        static void Roll(string label, Party p, Location loc, Action run)
        {
            int before = A.Associates.Count(a => a.IsAlive);
            int capBefore = AscendantOps.Captives().Count;
            int wealthBefore = AscendantOps.Wealth();
            var govBefore = loc.Government;
            WorldActionInitiator.LastContest = null;
            run();
            _missionSpend += Math.Max(0, wealthBefore - AscendantOps.Wealth());
            var c = WorldActionInitiator.LastContest;
            if (c != null)
            {
                string res = c.Result;
                if (!_results.TryGetValue(label, out var arr))
                {
                    _results[label] = arr = new int[4];
                }
                arr[res == "MaV" ? 0 : res == "MiV" ? 1 : res == "MiD" ? 2 : 3]++;
                File.AppendAllText(_rolls, $"{_phase},{label},{c.Mode},{c.Attack.Strength:0.0},{c.Defense.Strength:0.0},{c.WinChance:0.00},{res},{p.Architects.Count + c.AttackersLost.Count + c.AttackersCaptured.Count},{c.Attack.People},{c.Attack.Armed},{c.Attack.Armored},{c.Defense.People},{c.Defense.Militia},{(c.Defense.CalamityPresent ? 1 : 0)},{c.AttackersLost.Count},{c.AttackersCaptured.Count},{c.DefendersLost.Count},{c.MilitiaLost},{loc.Type},{SafePop(loc)},{loc.Region?.Biome}\n");
            }
            else if (label == "recruitment")
            {
                if (!_results.TryGetValue(label, out var arr))
                {
                    _results[label] = arr = new int[4];
                }
                arr[WorldActionInitiator.LastRecruit != null ? 0 : 3]++;
            }
            int lost = before - A.Associates.Count(a => a.IsAlive);
            if (lost > 0)
            {
                _assocDeaths += lost;
                Log($"  step {_step}: {label} at {loc.Name} cost {lost} associate(s)");
            }
            int capd = AscendantOps.Captives().Count - capBefore;
            if (capd > 0)
            {
                _captured += capd;
                Log($"  step {_step}: {label} at {loc.Name}: {capd} associate(s) captured");
            }
            if (label == "takeover" && loc.Government != govBefore)
            {
                Log($"  step {_step}: takeover of {loc.Name} ({loc.Type}, pop {SafePop(loc)}) by {p.Name} ({c?.Attack.People} present, att {c?.Attack.Strength:0} vs def {c?.Defense.Strength:0}) -> now governed by {loc.Government?.Name}");
            }
        }

        static int SafePop(Location l) { try { return l.TruePopulation(); } catch { return -1; } }

        // conquest bot

        static void Conquest(Game1 game)
        {
            AscendantOps.Tidy();
            // Merge everyone into one big squad: the strongest way to play.
            while (A.Parties.Count > 1) AscendantOps.Disband(A.Parties[1], A.Parties[0]);
            var p = A.Parties.FirstOrDefault();
            if (p == null)
            {
                return;
            }
            var here = p.Leader?.Location;

            // Grow: recruit wherever the squad stands, now and then.
            if (here != null && _r.Next(3) == 0 && AscendantOps.CannotRun(p, "recruitment", here) == null)
            {
                Roll("recruitment", p, here, () => AscendantOps.RunMission(p, "recruitment", new EntityList<Entity> { here, here.Districts[_r.Next(here.Districts.Count)] }));
            }

            if (_conquestTarget == null || AscendantOps.Controls(_conquestTarget) || !W.AllLocations.Contains(_conquestTarget))
            {
                var from = here?.Region ?? W.WorldMap[A.AscendantX + A.AscendantZ * W.Width];
                // the bot skips places it can see it would lose
                _conquestTarget = W.AllLocations.Where(l => !AscendantOps.Controls(l) && l.Region != null && l.Districts.Count > 0 && !_skipTargets.Contains(l.Name))
                    .OrderBy(l => Math.Abs(l.Region.X - from.X) + Math.Abs(l.Region.Z - from.Z)).FirstOrDefault();
                if (_conquestTarget == null)
                {
                    Log("CONQUEST: nothing left it dares to take");
                    _skipTargets.Clear();
                    return;
                }
                AscendantOps.Deploy(p, _conquestTarget);
                _conquestWait = 0;
            }

            if (here != _conquestTarget)
            {
                AscendantOps.SkipDays(7);
                if (++_conquestWait > 20)
                {
                    Log($"CONQUEST: gave up reaching {_conquestTarget.Name}");
                    _skipTargets.Add(_conquestTarget.Name);
                    _conquestTarget = null;
                }
                return;
            }

            var ents = new EntityList<Entity> { _conquestTarget, _conquestTarget.Districts[0] };
            var pv = AscendantOps.Preview(p, "takeover", ents);
            if (pv != null && pv.WinChance < 0.35)
            {
                Log($"  step {_step}: skipping {_conquestTarget.Name} ({_conquestTarget.Type}, pop {SafePop(_conquestTarget)}): att {pv.Attack.Strength:0} vs def {pv.Defense.Strength:0}, chance {pv.WinChance:0.00}");
                _skipTargets.Add(_conquestTarget.Name);
                _conquestTarget = null;
                AscendantOps.SkipDays(1);
                return;
            }
            _conquestTries++;
            Roll("takeover", p, _conquestTarget, () => AscendantOps.RunMission(p, "takeover", ents));
            if (AscendantOps.Controls(_conquestTarget))
            {
                _conquestWins++;
                _conquestTarget = null;
            }
            else
            {
                AscendantOps.SkipDays(3); // regroup
            }
        }

        // checks + reporting

        static void CheckInvariants()
        {
            void V(string s)
            {
                if (_violations.Count < 400 && !_violations.Contains(s))
                {
                    _violations.Add(s);
                    Log("  VIOLATION step " + _step + ": " + s);
                }
            }
            AscendantOps.Tidy();
            foreach (var p in A.Parties)
            {
                if (p.Architects.Count == 0)
                {
                    V($"empty squad {p.Name}");
                }
                if (p.Architects.Any(a => !a.IsAlive))
                {
                    V($"dead member in {p.Name}");
                }
                if (p.Architects.Count != p.Architects.Distinct().Count())
                {
                    V($"duplicate member in {p.Name}");
                }
                if (p.Leader == null || !p.Architects.Contains(p.Leader))
                {
                    V($"leader not in squad {p.Name}");
                }
                if (!W.Groups.Contains(p))
                {
                    V($"squad {p.Name} missing from World.Groups");
                }
            }
            foreach (var a in A.Associates)
            {
                int n = A.Parties.Count(p => p.Architects.Contains(a));
                if (n != (a.Bound ? 0 : 1))
                {
                    V($"associate {a.Name} (bound {a.Bound}) is in {n} squads");
                }
            }
            if (A.ActiveParty != null && !A.Parties.Contains(A.ActiveParty))
            {
                V("active squad not in association");
            }
            if (A.AscendantInstability < 0)
            {
                V("negative debt");
            }
            if (A.Resources.Any(o => o == null))
            {
                V("null in stockpile");
            }
            foreach (var l in W.AllLocations)
                if (l.Government is Party gp && !A.Parties.Contains(gp) && gp.Architects.Count == 0 && l.Government != null && W.Groups.Contains(gp) == false && gp.Name != null && A.Name != null && gp.ToString() != null && gp.Leader == null)
                {
                    V($"{l.Name} governed by a dissolved squad");
                }
            if (A.Enemies.Contains(A))
            {
                V("association is its own enemy");
            }
            if (A.Parties.Any(p => A.Enemies.Contains(p)))
            {
                V("own squad listed as enemy");
            }
        }

        static void TrackResponse()
        {
            foreach (var ex in AscendantResponse.Armies)
            {
                if (_armySeen.Add(ex))
                {
                    _armiesSeen++;
                }
            }
        }

        static void WorldgenSummary()
        {
            var ev = W.HistoricalEvents.Select(e => e.EventData ?? "").ToList();
            int C(string k) => ev.Count(t => t.Contains(k));
            var lairs = W.AllLocations.Where(l => W.CalamityStructures.Contains(l.Type)).ToList();
            int lairHeld = lairs.Count(l => l.Government is Architect ga && ga.IsCalamity && ga.IsAlive);
            int calAlive = W.Calamity.Count(c => c != null && c.IsAlive);
            Log($"WORLDGEN (legacy rolls: {WorldActionInitiator.LegacyRolls}, obsession {W.CalamityIdeologicalObsession}): events {ev.Count}, locations {W.AllLocations.Count}, pop {W.AllLocations.Sum(SafePop)}, wars {W.Wars.Count}, calamities alive {calAlive}/{W.Calamity.Count}, lairs {lairs.Count} (held by a calamity {lairHeld})");
            Log("WORLDGEN rolls: " + string.Join("; ", WorldActionInitiator.Tally.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)));
            Log($"WORLDGEN events: took control {C(Loc.En("chronicle_view.took_control")) + C("taken control")}, failed takeovers {C("attempted to take control") + C("humiliating defeat while trying to take")}, fighting reports {C(Loc.En("world_action_initiator.in_the_fighting_at"))}, stealth casualty reports {C(Loc.En("world_action_initiator.after_the_attempt_at"))}, burned {C("burned ") + C("ablaze")}, massacres {C("massacre")}, kidnappings {C("kidnapp")}, captured {C((Loc.En("world_action_initiator.captured") + " "))}, assassinated {C(Loc.En("world_action_initiator.assassinated"))}, freed {C("freed ")}, driven out {C(Loc.En("world_action_initiator.was_driven_out_of"))}, away-unharmed {C(Loc.En("world_action_initiator.away_from")) + C("was not present at the time")}");
        }

        static void DumpEvents()
        {
            var sb = new StringBuilder();
            while (_eventIdx < W.HistoricalEvents.Count)
            {
                var e = W.HistoricalEvents[_eventIdx++];
                var (_, relevant) = A.TestForRelevance(e);
                string t = e.EventData ?? "";
                if (t.Contains((" " + Loc.En("world.hired") + " ")) && t.Contains(" of " + A.Name))
                {
                    _hires++;
                }
                if (t.Contains("took it back from " + A.Name))
                {
                    _armyWins++;
                }
                if (t.Contains("could not break its defenders") || t.Contains("was routed at"))
                {
                    _armyLosses++;
                }
                if (relevant || t.Contains(A.Name))
                {
                    sb.AppendLine($"[{_phase}:{_step}] {t}");
                }
            }
            if (sb.Length > 0)
            {
                File.AppendAllText(_events, sb.ToString());
            }
        }

        static void Summary(string when)
        {
            int controlled = W.AllLocations.Count(AscendantOps.Controls);
            var grudges = W.Civilizations.Select(c => AscendantResponse.Grudge(c)).Where(g => g > 0).OrderByDescending(g => g).Take(5);
            Log($"SUMMARY {when}: year {W.Cycle / 290304000}, associates {A.Associates.Count} (captive {AscendantOps.Captives().Count}), squads {A.Parties.Count}, controlled {controlled}/{W.AllLocations.Count}, wealth {AscendantOps.Wealth()}, upkeep {AscendantOps.UpkeepPerDay()}/day, income {AscendantOps.IncomePerDay():0.0}/day (raw {AscendantOps.RawIncomePerDay():0.0}), debt {A.AscendantInstability}, enemies {A.Enemies.Count}, associate deaths {_assocDeaths}, captured {_captured}, rescues {_rescues}, armies {_armiesSeen} (won {_armyWins}, repelled {_armyLosses}, marching {AscendantResponse.Armies.Count}), hired blades {_hires}, grudges [{string.Join(",", grudges)}], conquest {_conquestWins}/{_conquestTries}, mission spend {_missionSpend}, subsidy so far {_subsidy}, harness top-ups {_topUps}");
        }

        static void Finish(Game1 game)
        {
            if (_phase < 0)
            {
                return;
            }
            _phase = -1;
            Log("OPS: " + string.Join(", ", _opCount.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value} (fail {(_opFail.TryGetValue(k.Key, out var f) ? f : 0)})")));
            if (_opFail.TryGetValue("EXCEPTION", out var ex))
            {
                Log("EXCEPTIONS: " + ex);
            }
            Log("RESULTS (MaV/MiV/MiD/MaD): " + string.Join("; ", _results.OrderBy(k => k.Key).Select(k => $"{k.Key} {string.Join("/", k.Value)}")));
            Log("VIOLATIONS: " + _violations.Count);
            try { foreach (var line in StressCommon.ScanLedger("end")) Log("  LEDGER " + line); } catch { }
            Log("LEDGER REPORTS:\n  " + string.Join("\n  ", StressCommon.LedgerReports));
            game.Exit();
        }

        static void Shuffle<T>(List<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = _r.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
        static void Count(Dictionary<string, int> d, string k) => d[k] = (d.TryGetValue(k, out var v) ? v : 0) + 1;
    }
}
