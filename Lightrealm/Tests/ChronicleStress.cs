using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    public static class ChronicleStress
    {
        static bool _started, _began, _finished, _savedLoaded, _leaving;
        static int _frames, _stuckFrames, _steps, _hereSteps, _hereBudget, _leaveTries, _deaths, _visits, _rebirths, _worldFuzz, _worldFuzzFail;
        static string _lastState = "", _cmdsPath, _log;
        static Random _r = new Random();
        static readonly Queue<string> _queue = new();
        static readonly Dictionary<string, int> _tries = new(), _noSubject = new(), _silent = new(), _excCount = new(), _visitTypes = new(), _stuck = new(), _states = new();
        static readonly Dictionary<string, HashSet<string>> _replies = new();
        static readonly Dictionary<string, string> _excExample = new();
        static readonly List<string> _notes = new();
        static Location _here;
        static DateTime _t0;
        static int MaxSteps => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_STRESS_STEPS"), out var n) ? n : 1500;

        static World W => Game1.GameWorld;
        static Party Party => W?.GamePlayerAssociation?.ActiveParty;

        static void Log(string s) => File.AppendAllText(_log, s + Environment.NewLine);
        static void Cmd(string s) { File.AppendAllText(_cmdsPath, s + Environment.NewLine); _lastCmdLine = s; CheckDangling("command: " + s); }

        static readonly HashSet<string> _danglingSeen = new();
        static readonly HashSet<string> _checkpointSeen = new();
        static string SafeName(int id) { try { var e = W.EntityLedger.GetValueOrDefault(id); return e == null ? "" : (e.Name ?? e.ReferredToNames.FirstOrDefault() ?? ""); } catch { return "?"; } }
        static void CheckDangling(string after)
        {
            try
            {
                if (W == null)
                {
                    return;
                }
                bool Missing(int id) => !W.EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id);
                var hits = new List<string>();
                void Check(string where, IEnumerable<int> ids)
                {
                    var seen = new HashSet<int>();
                    foreach (int id in ids)
                    {
                        if (Missing(id))
                        {
                            hits.Add($"{where} missing #{id}");
                        }
                        else if (!seen.Add(id))
                        {
                            hits.Add($"{where} duplicate #{id} ({W.EntityLedger.GetValueOrDefault(id)?.GetType().Name} {SafeName(id)})");
                        }
                    }
                }
                Check("World.AllFactions", W.AllFactions._entityIds);   // crash 2026-11-15: a stale faction id here
                var me = Game1.MostRecentPartyTurnArchitect;
                if (me != null && W.EntityLedger.ContainsKey(me.ID))
                {
                    Check("player.Clothing", me.Clothing._entityIds);
                    Check("player.Inventory", me.Inventory._entityIds);
                    Check("player.BodyParts", me.BodyParts._entityIds);
                }
                var d = Game1.LastLoadedDistrict;
                if (d != null && d.IsLoaded)
                {
                    for (int i = 0; i < 49; i++)
                    {
                        Check($"block{i}.Objects", d.DistrictMap[i].Objects._entityIds);
                        Check($"block{i}.Architects", d.DistrictMap[i].Architects._entityIds);
                    }
                    foreach (var st in d.Location.AllStructures._entityIds.Where(id => !Missing(id)).Select(id => (Structure)W.EntityLedger[id]))
                        foreach (var r in st.Rooms._entityIds.Where(id => !Missing(id)).Select(id => (Room)W.EntityLedger[id]))
                        {
                            Check($"room({st.Type}).Objects", r.Objects._entityIds);
                            Check($"room({st.Type}).Architects", r.Architects._entityIds);
                        }
                }
                foreach (var h in hits)
                {
                    string kind = h.Split(' ')[0];
                    if (_danglingSeen.Add(h))
                    {
                        Log($"  DANGLING {h} first seen after: {Trim(after, 200)}");
                    }
                }
            }
            catch (Exception ex) { Log("  DANGLING check failed: " + ex.Message); }
        }
        static void Note(string s)
        {
            if (_notes.Count < 300)
            {
                _notes.Add(s);
            }
            Log("  NOTE " + s);
        }
        static void Count(Dictionary<string, int> d, string k) => d[k] = (d.TryGetValue(k, out var v) ? v : 0) + 1;

        public static void Tick(Game1 game)
        {
            if (_finished)
            {
                return;
            }
            _log ??= Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "chronicle_stress.txt";
            _cmdsPath ??= Path.ChangeExtension(_log, null) + "_cmds.txt";

            if (Game1.GameState == "mainscreen" && !_started)
            {
                _started = true;
                _t0 = DateTime.Now;
                StressCommon.InstallCrashLogger(_log, () => $"step {_steps}, at {_here?.Name} ({_here?.Type}), state {Game1.GameState}, player {Game1.MostRecentPartyTurnArchitect?.Name}");
                Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 100;
                if (Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") is { Length: > 0 } seed)
                {
                    Game1.SeedPrompt = seed; // a fixed world (e.g. one from a crash report)
                }
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                return;
            }
            if (!_began)
            {
                if (Game1.GameState == "choosegamemode" && W != null)
                {
                    Begin();
                }
                return;
            }

            string st = Game1.GameState;
            if (st != _lastState)
            {
                Count(_states, st);
                _lastState = st;
                _stuckFrames = 0;
            }
            else
            {
                _stuckFrames++;
            }

            try
            {
                switch (st)
                {
                    case "travelmenu":
                        if (++_frames % 3 == 0)
                        {
                            Travel();
                        }
                        break;
                    case "switchtotravelexposition": break;
                    case "exposition":
                        _pending = null; _arrived = true;
                        if (_stuckFrames % 15 == 14)
                        {
                            UIPreview.InjectKeys.Add(Party?.CurrentEvent != null ? (_r.Next(3) == 0 ? Keys.N : Keys.Y) : Keys.Space);
                        }
                        break;
                    case "partyturn": PartyTurn(); break;
                    case "otherturn": break;
                    case "reaction":
                        if (_stuckFrames % 10 == 9)
                        {
                            UIPreview.InjectKeys.Add(new[] { Keys.S, Keys.D, Keys.J }[_r.Next(3)]);
                        }
                        break;
                    case "messagereply":
                        if (_stuckFrames % 10 == 9)
                        {
                            UIPreview.InjectKeys.Add(new[] { Keys.T, Keys.M, Keys.I, Keys.D, Keys.F, Keys.X }[_r.Next(6)]);
                        }
                        break;
                    case "trypickup": case "trydrop": case "trytake": case "tryplace":
                        if (_stuckFrames % 10 == 9)
                        {
                            UIPreview.InjectKeys.Add(_stuckFrames > 60 ? Keys.Escape : Keys.D1);
                        }
                        break;
                    case "crafting":
                        // Escape backs out one screen at a time (ingredients -> recipes -> out).
                        if (_stuckFrames % 10 == 9)
                        {
                            UIPreview.InjectKeys.Add(Keys.Escape);
                        }
                        break;
                    case "dead": Died(); break;
                    case "ascendant": Note($"step {_steps}: the 'ascend' path moved the game into Ascendant mode"); Finish(game); return;
                    default:
                        if (_stuckFrames > 0 && _stuckFrames % 40 == 0)
                        {
                            UIPreview.InjectKeys.Add(new[] { Keys.Escape, Keys.Enter, Keys.Space, Keys.D1, Keys.X }[(_stuckFrames / 40) % 5]);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Exc("harness:" + st, ex, "");
            }

            if (_stuckFrames > 2400)
            {
                Count(_stuck, st);
                Note($"STUCK in state '{st}' for 2400 frames at step {_steps} ({_here?.Name}); forcing travel menu");
                _stuckFrames = 0;
                try { ForceToTravel(); } catch (Exception ex) { Exc("forcetravel", ex, ""); Finish(game); }
            }
            if (_steps >= MaxSteps || (DateTime.Now - _t0).TotalMinutes > 40)
            {
                Finish(game);
            }
        }

        // start

        static void Begin()
        {
            _began = true;
            Log($"WORLD {W.Name}: seed {W.Seed}, age {W.MaxAge}, locations {W.AllLocations.Count}, architects {W.AllHistoricalArchitects.Count}, ledger {W.EntityLedger.Count}");
            StressCommon.ScanLedger("after worldgen").ForEach(s => Log("  LEDGER " + s));
            BecomeSomeone(first: true);
        }

        static void BecomeSomeone(bool first)
        {
            var w = W;
            var pool = w.AllHistoricalArchitects.Where(a => a.IsAlive && !a.Bound && a.Location != null && w.HumanoidRaces.Contains(a.Race)
                && (w.GamePlayerAssociation == null || !w.GamePlayerAssociation.Associates.Contains(a))).ToList();
            var chosen = pool[_r.Next(pool.Count)];
            Game1.TheChosenOne = chosen;
            chosen.PopulateSelf(true);
            w.GamePlayerAssociation = new Association(new EntityList<Architect>() { chosen }, "adventurer", chosen, chosen.Location, true);
            Game1.MostRecentPartyTurnArchitect = chosen;
            w.GamePlayerAssociation.Associates.Add(chosen);
            if (chosen.District != null)
            {
                chosen.District.DistrictArchitects.Remove(chosen);
            }
            if (chosen.Group != null)
            {
                chosen.Group.Architects.Remove(chosen);
            }
            chosen.Group = w.GamePlayerAssociation.ActiveParty;
            chosen.Level = 1;
            w.GameMode = "chronicle";
            bool power = Environment.GetEnvironmentVariable("LIGHTREALM_POWER") == "1";
            if (power)
            {
                chosen.SpellsKnown.AddRange(w.AllSpells);
                chosen.SkillsKnown.AddRange(w.AllSkills);
                chosen.Invocations.AddRange(new[] { "wind", "alacrity", "shadows", "lightning", "mindreaving", "telepathy", "siphoning", "detection", "slashing", "transformation", "blight", "abjuration", "swiftness" });
                chosen.PathOfBodyLevel = chosen.PathOfDeathLevel = chosen.PathOfLifeLevel = chosen.PathOfShadowLevel = 8;
                chosen.PathOfStarsLevel = chosen.PathOfHeatLevel = chosen.PathOfRealityLevel = chosen.PathOfLightLevel = 8;
                for (int i = 0; i < 8; i++) chosen.Inventory.Add(w.MagicalSuperLoot(_r.Next(3, 10)));
            }
            Log($"{(first ? "PLAYER" : "REBIRTH")}: {chosen.Name} ({chosen.Race.Name}, {chosen.Profession}, age {chosen.Age}) in {chosen.Location.Name} ({chosen.Location.Type}); power kit {power}; inventory {chosen.Inventory.Count}");
            Game1.UpdateTravelButtons();
            Game1.SwitchState("travelmenu", false);
            _here = null; _leaving = false;
        }

        // travel

        static Location _pending;
        static int _pendingFrames;
        static bool _arrived;

        static void Travel()
        {
            var p = Party;
            if (p == null)
            {
                return;
            }

            // Still trying to get into the chosen place
            if (_pending != null)
            {
                _pendingFrames += 3;
                p.MapCursorX = _pending.Region.X; p.MapCursorZ = _pending.Region.Z;
                if (p.MapCursorDistrict >= _pending.Districts.Count)
                {
                    p.MapCursorDistrict = 0;
                }
                if (_pendingFrames % 30 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Enter);
                }
                if (_pendingFrames > 900)
                {
                    Note($"travel menu would not enter {_pending.Name} ({_pending.Type}) after 900 frames");
                    _pending = null;
                }
                return;
            }

            // Between visits: let the world move and poke history.
            if (_visits > 0 && _arrived)
            {
                _arrived = false;
                _here = null;
                try
                {
                    int months = _r.Next(0, 3);
                    for (int i = 0; i < months; i++) W.ProgressDays(28, true);
                    for (int i = 0; i < 6; i++)
                    {
                        string s;
                        try { s = StressCommon.FuzzWorldAction(_r); _worldFuzz++; }
                        catch (Exception ex) { _worldFuzzFail++; Exc("worldaction", ex, ""); continue; }
                        if (_r.Next(10) == 0)
                        {
                            Cmd("  [world] " + s);
                        }
                    }
                }
                catch (Exception ex) { Exc("progressdays", ex, ""); }
                foreach (var line in StressCommon.ScanLedger($"step {_steps}")) Log("  LEDGER " + line);

                if (!_savedLoaded && _steps > MaxSteps / 4)
                {
                    SaveLoad();
                    return;
                }
            }

            // Pick somewhere new, cycling through the kinds of places.
            var locs = W.AllLocations.Where(l => l.Region != null && l.Districts.Count > 0).ToList();
            string[] kinds = { "settlement", "lair", "other", "any", "settlement", "sanctum" };
            string kind = kinds[_visits % kinds.Length];
            List<Location> pick = kind switch
            {
                "settlement" => locs.Where(l => l.Type is "town" or "city" or "village" or "camp").ToList(),
                "lair" => locs.Where(l => W.CalamityStructures.Contains(l.Type)).ToList(),
                "sanctum" => locs.Where(l => l.Type is "sanctum" or "prism" or "spire" or "core" or "heart").ToList(),
                "other" => locs.Where(l => !(l.Type is "town" or "city" or "village" or "camp") && !W.CalamityStructures.Contains(l.Type)).ToList(),
                _ => locs,
            };
            if (pick.Count == 0)
            {
                pick = locs;
            }
            Location dest = null;
            for (int tries = 0; tries < 30 && dest == null; tries++)
            {
                var cand = pick[_r.Next(pick.Count)];
                string hz = Hazard(cand);
                if (hz == null)
                {
                    dest = cand;
                    break;
                }
                if (_hazardsSeen.Add(cand.Name + hz))
                {
                    Count(_hazards, hz.Split(':')[0]);
                    Note($"HAZARD (would crash District.Load) at {cand.Name} ({cand.Type}): {hz}");
                }
                if (_hazardTrips < 4)
                {
                    _hazardTrips++;
                    Note($"visiting hazard {cand.Name} on purpose to confirm the crash");
                    dest = cand;
                    _confirming = hz;
                }
            }
            if (dest == null)
            {
                dest = pick[_r.Next(pick.Count)];
            }
            p.MapCursorX = dest.Region.X;
            p.MapCursorZ = dest.Region.Z;
            p.MapCursorDistrict = _r.Next(dest.Districts.Count);
            _here = dest; _visits++; _pending = dest; _pendingFrames = 0;
            Count(_visitTypes, dest.Type);
            _hereSteps = 0; _hereBudget = _r.Next(20, 60); _leaving = false; _leaveTries = 0;
            Cmd($"=== VISIT {_visits}: {dest.Name} ({dest.Type}, district {p.MapCursorDistrict}/{dest.Districts.Count}, pop {SafePop(dest)}) as {Game1.MostRecentPartyTurnArchitect?.Name}");
        }

        static int SafePop(Location l) { try { return l.TruePopulation(); } catch { return -1; } }

        static readonly HashSet<string> _hazardsSeen = new();
        static readonly Dictionary<string, int> _hazards = new();
        static int _hazardTrips;
        static string _confirming;

        static string Hazard(Location l)
        {
            bool Missing(int id) => !W.EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id);
            var structs = l.AllStructures._entityIds.Where(id => !Missing(id)).Select(id => (Structure)W.EntityLedger[id]).ToList();
            if (l.AllStructures._entityIds.Any(Missing))
            {
                return "dangling structure in AllStructures";
            }
            if (l.Prism != null)
            {
                if (l.Prism.HistoricalObjects._entityIds.Any(Missing))
                {
                    return "prism-dangling-heirloom: prism holds a deleted heirloom";
                }
                if (l.Prism.Rooms.Count == 0 && l.Prism.HistoricalObjects.Count > 0 && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 1)
                {
                    return $"prism-no-rooms: prism has {l.Prism.HistoricalObjects.Count} heirloom(s) and no rooms (loaded from a district it isn't in)";
                }
            }
            foreach (var st in structs)
            {
                if (st.HistoricalObjects._entityIds.Any(Missing))
                {
                    return $"dangling-heirloom: {st.Type} '{st.Name}' lists a deleted heirloom";
                }
                if (!st.Regenerate && st.Rooms.Count == 0 && st.HistoricalObjects.Count > 0)
                {
                    return $"noregen-no-rooms: {st.Type} '{st.Name}' marked non-regenerating with no rooms but has heirlooms";
                }
            }
            foreach (var d in l.Districts)
                if (d.DistrictArchitects._entityIds.Any(Missing))
                {
                    return "dangling-architect: a district lists a deleted person";
                }
            return null;
        }

        static void SaveLoad()
        {
            _savedLoaded = true;
            var w = W;
            string name = (w.GamePlayerAssociation?.ActiveParty != null)
                ? $"Legacy of {w.GamePlayerAssociation.ActiveParty.originalLeader.Name}, leader of {w.GamePlayerAssociation.ActiveParty.Name} in {char.ToLower(w.Name[0]) + w.Name.Substring(1)}" : w.Name;
            string dir = Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", name);
            bool existed = Directory.Exists(dir);
            try
            {
                int ledger = w.EntityLedger.Count, locs = w.AllLocations.Count, events = w.HistoricalEvents.Count;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Game1.LastSaveError = null;
                Game1.SaveGame(w, false);
                long saveMs = sw.ElapsedMilliseconds; sw.Restart();
                string files = Directory.Exists(dir) ? string.Join(", ", Directory.GetFiles(dir).Select(f => Path.GetFileName(f) + " " + new FileInfo(f).Length / 1024 + "KB")) : "(no folder)";
                if (!Directory.Exists(dir) || Game1.LastSaveError != null)
                {
                    Note($"SAVE FAILED at step {_steps} in the travel menu: LastSaveError = '{Game1.LastSaveError}'; folder: {files}; save name '{name}'");
                    return;
                }
                Game1.GameWorld = null;
                Game1.Announcements.Clear();
                Game1.LoadGame(dir);
                Log($"SAVE/LOAD at step {_steps}: save {saveMs} ms ({files}), load {sw.ElapsedMilliseconds} ms, ledger {ledger} -> {W?.EntityLedger.Count}, locations {locs} -> {W?.AllLocations.Count}, events {events} -> {W?.HistoricalEvents.Count}, state after load '{Game1.GameState}', player {Game1.MostRecentPartyTurnArchitect?.Name}");
                if (W == null)
                {
                    Note("load left GameWorld null; restoring the pre-save world");
                    Game1.GameWorld = w;
                }
                foreach (var line in StressCommon.ScanLedger("after load")) Log("  LEDGER " + line);
                if (Game1.GameState != "travelmenu")
                {
                    Note($"after loading, state was '{Game1.GameState}', not the travel menu");
                    Game1.SwitchState("travelmenu", false);
                }
            }
            catch (Exception ex) { Exc("saveload", ex, dir); }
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

        static void ForceToTravel()
        {
            if (Game1.MostRecentPartyTurnArchitect != null)
            {
                Game1.MostRecentPartyTurnArchitect.Crafting = false;
            }
            var me = Game1.MostRecentPartyTurnArchitect;
            if (Game1.LastLoadedDistrict != null && Game1.LastLoadedDistrict.IsLoaded)
            {
                Game1.LastLoadedDistrict.Unload();
            }
            else
            {
                me?.District?.Unload();
            }
            Game1.CommandBuilderStage = "none";
            Game1.UpdateTravelButtons();
            Game1.SwitchState("travelmenu", false);
        }

        // turns

        static bool MyTurn()
        {
            var p = Party;
            if (p == null || Game1.LoadedArchitects.Count == 0)
            {
                return false;
            }
            int i = Game1.ArchitectIndex % Game1.LoadedArchitects.Count;
            var a = Game1.LoadedArchitects[i];
            return p.Architects.Contains(a) && a == Game1.MostRecentPartyTurnArchitect;
        }

        static string _lastCmdLine = "";
        static void PartyTurn()
        {
            if (_pending != null)
            {
                _pending = null;
            }
            _arrived = true;
            if (_stuckFrames == 0)
            {
                CheckDangling("other turns (NPCs/world), after last command: " + _lastCmdLine);
            }
            if (Game1.CommandBuilderStage != "none" || Game1.InInventory)
            {
                if (_stuckFrames % 30 == 29)
                {
                    Game1.CommandBuilderStage = "none";
                    Game1.InInventory = false;
                }
                return;
            }
            if (!MyTurn())
            {
                return;
            }
            if (++_frames % 2 != 0)
            {
                return;
            }
            var me = Game1.MostRecentPartyTurnArchitect;

            if (!_leaving && _hereSteps >= _hereBudget)
            {
                _leaving = true;
                _leaveTries = 0;
            }
            if (_leaving)
            {
                Leave(me);
                return;
            }

            if (_queue.Count == 0)
            {
                var all = Game1.RecognizedCommands.Keys.Where(k => k != "game_menu").ToList();
                for (int i = all.Count - 1; i > 0; i--) { int j = _r.Next(i + 1); (all[i], all[j]) = (all[j], all[i]); }
                foreach (var c in all) _queue.Enqueue(c);
            }
            if (_r.Next(100) < 30 && Wander(me))
            {
                _hereSteps++;
                return;
            }
            string cmd = _queue.Dequeue();
            if (cmd == "ascend" && _r.Next(4) != 0)
            {
                cmd = "examine"; // keep the mode switch rare
            }
            RunOne(me, cmd);
            _hereSteps++;
        }

        static void RunOne(Architect me, string cmd)
        {
            var types = Game1.RecognizedCommands[cmd].Item2;
            var subjects = new List<Entity>();
            foreach (var t in types)
            {
                if (string.IsNullOrWhiteSpace(t))
                {
                    continue;
                }
                Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
                Game1.RelevantEntities.Clear();
                Game1.SetUpRelevantEntities(t.Trim(), subjects.LastOrDefault());
                var cands = Game1.RelevantEntities.Where(e => e != null).Distinct().ToList();
                if (cands.Count == 0)
                {
                    Count(_noSubject, cmd + "[" + t.Trim() + "]");
                    Count(_tries, cmd);
                    Cmd($"{_steps} {cmd}: no '{t.Trim()}' subjects available");
                    _steps++;
                    return;
                }
                var notMe = cands.Where(e => e != me && !(e is Object o && me.BodyParts.Contains(o))).ToList();
                subjects.Add(notMe.Count > 0 && _r.Next(10) < 8 ? notMe[_r.Next(notMe.Count)] : cands[_r.Next(cands.Count)]);
            }

            int ann = Game1.Announcements.Count;
            string subj = string.Join(", ", subjects.Select(s => SafeRef(s)));
            Count(_tries, cmd);
            _steps++;
            try
            {
                me.LastCommand = cmd;
                me.LastEntities = new List<Entity>(subjects);
                CommandProcessor.RunCommand(me, cmd, subjects, Game1.LoadedArchitects, W, Game1.r, cmd.Replace('_', ' '));
                if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Game1.LoadedArchitects.Count > 0)
                {
                    if (me.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        Game1.GameState = "otherturn";
                    }
                }
            }
            catch (Exception ex)
            {
                Exc(cmd, ex, subj);
                if (Game1.GameState == "partyturn" && Game1.LoadedArchitects.Count > 0)
                {
                    Game1.GameState = "otherturn";
                }
            }
            var said = Game1.Announcements.Skip(ann).Select(a => a.Data).Where(t => !string.IsNullOrWhiteSpace(t)).Take(3).ToList();
            if (said.Count == 0)
            {
                Count(_silent, cmd);
            }
            if (!_replies.TryGetValue(cmd, out var set))
            {
                _replies[cmd] = set = new HashSet<string>();
            }
            foreach (var s in said)
            {
                if (set.Count < 12)
                {
                    set.Add(Trim(s, 160));
                }
            }
            Cmd($"{_steps} [{me.Location?.Name}/{me.Structure?.Type ?? "outside"}] {cmd}({subj}) -> {(said.Count == 0 ? "(nothing)" : string.Join(" | ", said.Select(s => Trim(s, 140))))}");
        }

        static string SafeRef(Entity e) { try { return e.ReferredToNames.Count > 0 ? e.ReferredToNames[0] : e.Name; } catch { return "?" + e.GetType().Name; } }
        static string Trim(string s, int n) => s.Length > n ? s.Substring(0, n) + "…" : s;

        static bool Wander(Architect me)
        {
            if (me.YLevelInFeet > 0)
            {
                return false;
            }
            if (me.Room != null || me.Structure != null)
            {
                if (_r.Next(4) == 0)
                {
                    RunOne(me, "leave_structure");
                    _wandered++;
                    return true;
                }
                return false;
            }
            if (_r.Next(2) == 0)
            {
                Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
                Game1.RelevantEntities.Clear();
                Game1.SetUpRelevantEntities("enterable", null);
                var doors = Game1.RelevantEntities.Where(e => e != null).ToList();
                if (doors.Count > 0)
                {
                    RunWith(me, "enter", doors[_r.Next(doors.Count)]);
                    _wandered++;
                    return true;
                }
            }
            // Head for the busiest neighbouring block.
            var d = me.District; var b = me.Block;
            if (d == null || b == null)
            {
                return false;
            }
            string best = null; int bestN = -1;
            foreach (var (name, dx, dz) in new[] { ("north", 0, -1), ("south", 0, 1), ("east", 1, 0), ("west", -1, 0), ("northeast", 1, -1), ("northwest", -1, -1), ("southeast", 1, 1), ("southwest", -1, 1) })
            {
                int nx = b.X + dx, nz = b.Z + dz;
                if (nx < 0 || nz < 0 || nx > 6 || nz > 6)
                {
                    continue;
                }
                int n = d.DistrictMap[nx + nz * 7].Architects.Count + d.DistrictMap[nx + nz * 7].Objects.Count / 3 + _r.Next(3);
                if (n > bestN)
                {
                    bestN = n;
                    best = name;
                }
            }
            if (best == null)
            {
                return false;
            }
            Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
            Game1.RelevantEntities.Clear();
            Game1.SetUpRelevantEntities("direction", null);
            var de = Game1.RelevantEntities.FirstOrDefault(e => (e.Name ?? e.Metadata ?? "").ToLower() == best || e.ReferredToNames.Contains(best));
            if (de == null)
            {
                return false;
            }
            RunWith(me, "move_direction", de);
            _wandered++;
            return true;
        }

        static int _wandered;

        static void RunWith(Architect me, string cmd, Entity subject)
        {
            int ann = Game1.Announcements.Count;
            Count(_tries, cmd + "*");
            _steps++;
            try
            {
                CommandProcessor.RunCommand(me, cmd, new List<Entity> { subject }, Game1.LoadedArchitects, W, Game1.r, cmd.Replace('_', ' '));
                if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Game1.LoadedArchitects.Count > 0)
                {
                    if (me.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        Game1.GameState = "otherturn";
                    }
                }
            }
            catch (Exception ex)
            {
                Exc(cmd, ex, SafeRef(subject));
                if (Game1.GameState == "partyturn" && Game1.LoadedArchitects.Count > 0)
                {
                    Game1.GameState = "otherturn";
                }
            }
            var said = Game1.Announcements.Skip(ann).Select(a => a.Data).Where(t => !string.IsNullOrWhiteSpace(t)).Take(2).ToList();
            Cmd($"{_steps} [{me.Location?.Name}/{me.Structure?.Type ?? "outside"}] ~{cmd}({SafeRef(subject)}) -> {(said.Count == 0 ? "(nothing)" : string.Join(" | ", said.Select(x => Trim(x, 120))))}");
        }

        static void Leave(Architect me)
        {
            _leaveTries++;
            if (_leaveTries > 40)
            {
                Note($"could not walk out of {_here?.Name} ({_here?.Type}) in 40 turns (block {me.Block?.X},{me.Block?.Z}, in {me.Structure?.Type ?? "no structure"}, y {me.YLevelInFeet}); forced travel");
                ForceToTravel();
                return;
            }
            if (me.YLevelInFeet > 0)
            {
                RunOne(me, me.InFlight ? "toggle_flight" : "get_down");
                return;
            }
            if (me.Structure != null || me.Room != null)
            {
                RunOne(me, "leave_structure");
                return;
            }
            var b = me.Block;
            if (b == null)
            {
                ForceToTravel();
                return;
            }
            int x = b.X, z = b.Z;
            string dir = Math.Min(x, 6 - x) < Math.Min(z, 6 - z) ? (x <= 3 ? "west" : "east") : (z <= 3 ? "north" : "south");
            Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
            Game1.RelevantEntities.Clear();
            Game1.SetUpRelevantEntities("direction", null);
            var d = Game1.RelevantEntities.FirstOrDefault(e => (e.Name ?? e.Metadata ?? "").ToLower() == dir || e.ReferredToNames.Contains(dir));
            if (d == null)
            {
                Note("no direction entity named " + dir);
                ForceToTravel();
                return;
            }
            int ann = Game1.Announcements.Count;
            try
            {
                CommandProcessor.RunCommand(me, "move_direction", new List<Entity> { d }, Game1.LoadedArchitects, W, Game1.r, "move " + dir);
                if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Game1.LoadedArchitects.Count > 0)
                {
                    if (me.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        Game1.GameState = "otherturn";
                    }
                }
            }
            catch (Exception ex)
            {
                Exc("move_direction(leave)", ex, dir);
                if (Game1.GameState == "partyturn" && Game1.LoadedArchitects.Count > 0)
                {
                    Game1.GameState = "otherturn";
                }
            }
            _steps++;
        }

        static void Died()
        {
            if (_stuckFrames != 5)
            {
                return;
            }
            _deaths++;
            var last = Game1.Announcements.Skip(Math.Max(0, Game1.Announcements.Count - 4)).Select(a => Trim(a.Data ?? "", 120));
            Log($"  DEATH {_deaths} at step {_steps} in {_here?.Name} ({_here?.Type}): {string.Join(" | ", last)}");
            Cmd($"--- DIED: {string.Join(" | ", last)}");
            try
            {
                if (Game1.LastLoadedDistrict != null && Game1.LastLoadedDistrict.IsLoaded)
                {
                    Game1.LastLoadedDistrict.Unload();
                }
                Game1.Announcements.Clear(); // the real flow leaves the dead screen before unloading
                Game1.LoadedArchitects.Clear();
                _rebirths++;
                BecomeSomeone(first: false);
            }
            catch (Exception ex) { Exc("rebirth", ex, ""); }
        }

        static void Exc(string where, Exception ex, string subj)
        {
            var frame = (ex.StackTrace ?? "").Split('\n').FirstOrDefault(l => l.Contains(".cs:line"))?.Trim() ?? "";
            frame = frame.Contains(" in ") ? frame.Substring(frame.LastIndexOf('\\') + 1) : frame;
            string key = $"{where} | {ex.GetType().Name}: {Trim(ex.Message, 90)} @ {frame}";
            Count(_excCount, key);
            if (!_excExample.ContainsKey(key))
            {
                _excExample[key] = subj;
                Log($"  EXCEPTION step {_steps} in {where} ({subj}) at {_here?.Name} ({_here?.Type}), state {Game1.GameState}: {ex.GetType().Name}: {ex.Message}\n{string.Join("\n", (ex.StackTrace ?? "").Split('\n').Take(8))}");
            }
            Cmd($"!!! EXCEPTION in {where}({subj}): {ex.GetType().Name}: {ex.Message}");
        }

        // report

        static void Finish(Game1 game)
        {
            if (_finished)
            {
                return;
            }
            _finished = true;
            try { foreach (var line in StressCommon.ScanLedger("end")) Log("  LEDGER " + line); } catch (Exception ex) { Log("ledger scan failed: " + ex.Message); }
            var sb = new StringBuilder();
            sb.AppendLine($"WANDER moves {_wandered}");
            sb.AppendLine("HAZARDS: " + string.Join(", ", _hazards.Select(k => $"{k.Key} {k.Value}")));
            sb.AppendLine($"END after {_steps} commands, {(DateTime.Now - _t0).TotalMinutes:0.0} min: visits {_visits}, deaths {_deaths}, rebirths {_rebirths}, world actions {_worldFuzz} (threw {_worldFuzzFail}), year {(W != null ? W.Cycle / 290304000 : 0)}");
            sb.AppendLine("VISITED: " + string.Join(", ", _visitTypes.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
            sb.AppendLine("STATES: " + string.Join(", ", _states.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
            if (_stuck.Count > 0)
            {
                sb.AppendLine("STUCK: " + string.Join(", ", _stuck.Select(k => $"{k.Key} {k.Value}")));
            }
            sb.AppendLine($"EXCEPTIONS ({_excCount.Values.Sum()} total, {_excCount.Count} distinct):");
            foreach (var kv in _excCount.OrderByDescending(k => k.Value)) sb.AppendLine($"  {kv.Value}x {kv.Key}   [e.g. subjects: {Trim(_excExample[kv.Key], 120)}]");
            sb.AppendLine("COMMANDS (tries / no-subject / silent):");
            foreach (var kv in _tries.OrderBy(k => k.Key))
            {
                int ns = _noSubject.Where(x => x.Key.StartsWith(kv.Key + "[")).Sum(x => x.Value);
                int si = _silent.TryGetValue(kv.Key, out var s) ? s : 0;
                var reps = _replies.TryGetValue(kv.Key, out var set) ? set : new HashSet<string>();
                sb.AppendLine($"  {kv.Key}: {kv.Value} / {ns} / {si}   replies: {string.Join(" || ", reps.Take(6))}");
            }
            sb.AppendLine("NO-SUBJECT SLOTS: " + string.Join(", ", _noSubject.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
            sb.AppendLine("NOTES:"); foreach (var n in _notes) sb.AppendLine("  " + n);
            sb.AppendLine("LEDGER REPORTS:"); foreach (var n in StressCommon.LedgerReports) sb.AppendLine("  " + n);
            Log(sb.ToString());
            game.Exit();
        }
    }
}
