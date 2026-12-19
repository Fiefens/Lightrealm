using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class DeterminismTest
    {
        enum Phase { Start, WaitWorld, Travel, Script, Done }
        static Phase _phase = Phase.Start;
        static int _frames, _step, _wait, _checkpoint;
        static bool _reloadDone;
        static int _travels;
        static int _saidSoFar, _stuckFrames;
        static string _stuckState;
        static readonly StringBuilder _trace = new();
        static string _lastTrace;
        static bool _issued;
        static string _stepName;
        static Location _town;
        static readonly StringBuilder _summary = new();
        static readonly Random _jitter = new Random(Environment.TickCount);
        static int _escNote, _lingered;
        static int Jitter => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_DET_JITTER"), out var j) ? j : 0;
        static string Out => Environment.GetEnvironmentVariable("LIGHTREALM_DET_OUT") ?? "determinism";

        static World W => Game1.GameWorld;
        static Architect Me => Game1.MostRecentPartyTurnArchitect;

        public static void Tick(Game1 game)
        {
            _frames++;
            switch (_phase)
            {
                case Phase.Start:
                    if (Game1.GameState != "mainscreen")
                    {
                        return;
                    }
                    // keep the test window off the screen so it doesn't flash over whatever you're doing
                    try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                    StressCommon.InstallCrashLogger(Out + ".crash.txt", () => $"determinism, step {_step}");
                    Game1.SeedPrompt = Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") ?? "777";
                    Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 30;
                    Game1.Announcements.Clear();
                    // LIGHTREALM_DET_REALM=path
                    string realmPath = Environment.GetEnvironmentVariable("LIGHTREALM_DET_REALM");
                    if (!string.IsNullOrEmpty(realmPath))
                    {
                        Realms.RealmBuilder.Build(Realms.RealmPackage.Load(realmPath));
                        _summary.AppendLine("realm: " + Realms.RealmBuilder.LastBuildMetrics);
                        Checkpoint("realm built");
                        Realms.RealmBuilder.SpawnStarterParty(W);
                        W.GameMode = "chronicle";
                        Game1.UpdateTravelButtons();
                        Game1.SwitchState("travelmenu", false);
                        Checkpoint("adventurer");
                        _phase = Phase.Travel; _frames = 0;
                        return;
                    }
                    Game1.SwitchState("generatingworld", false);
                    _phase = Phase.WaitWorld;
                    return;

                case Phase.WaitWorld:
                    if (Game1.GameState == "choosegamemode" && W != null)
                    {
                        Checkpoint("worldgen");
                        if (Environment.GetEnvironmentVariable("LIGHTREALM_LAIRAUDIT") is { Length: > 0 } lairOut)
                        {
                            LairAudit.Write(W, lairOut);
                            game.Exit();
                            return;
                        } // (test aid: LairAudit.cs)                        BecomeAdventurer();
                        Checkpoint("adventurer");
                        _phase = Phase.Travel; _frames = 0;
                    }
                    return;

                case Phase.Travel:
                    if (Game1.GameState == "travelmenu" && !_reloadDone)
                    {
                        // LIGHTREALM_DET_RELOAD=1
                        _reloadDone = true;
                        string note = "";
                        if (Environment.GetEnvironmentVariable("LIGHTREALM_DET_RELOAD") == "1")
                        {
                            note = SaveAndReload();
                        }
                        Checkpoint("reload point" + note);
                        return;
                    }
                    if (Game1.GameState == "travelmenu")
                    {
                        // LIGHTREALM_DET_PLACE=<location type>
                        if (_town == null && Environment.GetEnvironmentVariable("LIGHTREALM_DET_PLACE") is { Length: > 0 } wantType)
                        {
                            _town = W.AllLocations.Where(l => l.Type == wantType && l.Region != null && l.Districts.Count > 0).OrderBy(l => l.ID).FirstOrDefault();
                        }
                        _town ??= W.AllLocations.Where(l => (l.Type == "town" || l.Type == "city") && l.Region != null && l.Districts.Count > 0).OrderBy(l => l.ID).FirstOrDefault()
                                  ?? W.AllLocations.Where(l => l.Region != null && l.Districts.Count > 0).OrderBy(l => l.ID).First();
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
                        Checkpoint(_travels == 0 ? "arrived" : (Loc.En("location_transfer.arrived_in") + " ") + _town.Name);
                        _phase = Phase.Script; _wait = NextWait();
                        WatchOffStep();
                    }
                    else if (_frames % 40 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                        if (Game1.GameState != "optionsmenu" && _escNote++ < 5)
                        {
                            _summary.AppendLine($"  (travelling: Escape on '{Game1.GameState}', switching to '{Game1.StateToSwitchTo}', in room {Me?.Room != null}, in structure {Me?.Structure?.Type})");
                        }
                    }
                    if (_frames > 6000)
                    {
                        _summary.AppendLine($"STUCK travelling, state {Game1.GameState}");
                        Finish(game);
                    }
                    return;

                case Phase.Script:
                    // LIGHTREALM_DET_LINGER=<frames>
                    if (int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_DET_LINGER"), out int linger))
                    {
                        if (_lingered == 0)
                        {
                            var bl = Me.District.DistrictMap.Where(b => b != null && b.Structures.Count > 0).OrderByDescending(b => b.Structures.Max(s => s.Rooms.Count)).FirstOrDefault();
                            if (bl != null && bl != Me.Block)
                            {
                                Me.Block.Architects.Remove(Me);
                                bl.Architects.Add(Me);
                                Me.Block = bl;
                            }
                            var st = Me.Block.Structures.OrderByDescending(s => s.Rooms.Count).FirstOrDefault();
                            if (st != null && Environment.GetEnvironmentVariable("LIGHTREALM_DET_OUTSIDE") != "1")
                            {
                                Run("enter", st);
                            }
                            _summary.AppendLine($"  (lingering in {st?.Type} {st?.Name}, {st?.Rooms.Count} rooms, at {Me.Location?.Type} {Me.Location?.Name})");
                        }
                        if (Game1.GameState == "exposition" && _lingered % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Space);
                        }
                        if (_lingered == linger / 2 && Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") != null)
                        {
                            UIPreview.ExitAfterShot = false;
                            UIPreview.ReadyToShoot = true;
                            _summary.AppendLine($"  (state {Game1.GameState}, room {Me.Room?.ID})");
                        }
                        if (++_lingered > linger)
                        {
                            File.WriteAllText(Out + ".txt", _summary.ToString());
                            game.Exit();
                        }
                        return;
                    }
                    // per-frame trace
                    {
                        string t = $"{_step} {Game1.GameState} {W.rnd?.UsageCount} {Game1.CommandBuilderStage} cd={Me?.CooldownCycles}";
                        if (Game1.GameState == "partyturn" && Me != null && Me.CooldownCycles > 0)
                        {
                            _cdNote = $"step {_step} cd {Me.CooldownCycles} issued {_issued} wait {_wait}";
                        }
                        if (t != _lastTrace)
                        {
                            _trace.AppendLine(t);
                            _lastTrace = t;
                        }
                    }
                    // Prompts the game raises mid-turn get the same answer in every run (after the same jitter).
                    if (Game1.GameState == "reaction")
                    {
                        if (_wait-- <= 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.S);
                            _wait = NextWait() + 2;
                        }
                        return;
                    }
                    // someone messaged the player (a demand, a question): refuse, the same way every run
                    if (Game1.GameState == "messagereply")
                    {
                        if (_wait-- <= 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.M);
                            _wait = NextWait() + 2;
                        }
                        return;
                    }
                    // saving runs on its own
                    if (Game1.GameState == "savinggame" || Game1.GameState == "loadinggame")
                    {
                        return;
                    }
                    // walked off the edge of town onto the world map
                    if (Game1.GameState == "travelmenu" || Game1.GameState == "exposition")
                    {
                        if (_issued)
                        {
                            _issued = false;
                            Checkpoint(_stepName + " (left town)");
                            _step++;
                        }
                        var next = W.AllLocations.Where(l => (l.Type == "town" || l.Type == "city" || l.Type == "village") && l.Region != null && l.Districts.Count > 0 && l != _town)
                                                 .OrderBy(l => l.ID).FirstOrDefault();
                        if (next == null || _travels >= 2)
                        {
                            _summary.AppendLine($"(left town at step {_step}; nowhere else to go, script ends here)");
                            Finish(game);
                            return;
                        }
                        _town = next; _travels++; _frames = 0;
                        _phase = Phase.Travel;
                        return;
                    }
                    if (Game1.GameState == "otherturn")
                    {
                        return; // the turn engine is working; never interrupt it
                    }
                    if (Game1.GameState != "partyturn")
                    {
                        // Any other screen
                        if (Game1.GameState != _stuckState)
                        {
                            _stuckState = Game1.GameState;
                            _stuckFrames = 0;
                        }
                        if (++_stuckFrames == 20 && Game1.GameState != "optionsmenu")
                        {
                            UIPreview.InjectKeys.Add(Keys.Escape);
                        }
                        if (_stuckFrames > 600)
                        {
                            _summary.AppendLine($"STUCK on screen '{Game1.GameState}' during step {_step} ('{_stepName}'); script ends here");
                            Finish(game);
                        }
                        return;
                    }
                    _stuckState = null;
                    if (Game1.CommandBuilderStage != "none" || !string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        return;
                    }
                    if (_wait-- > 0)
                    {
                        return;
                    }
                    if (_issued)
                    {
                        // the action and everyone else's turns are done: it's the player's turn again
                        _issued = false;
                        Checkpoint(_stepName);
                        _step++;
                        _wait = NextWait();
                        WatchOffStep();
                        return;
                    }
                    var steps = Script();
                    if (_step >= steps.Count)
                    {
                        Finish(game);
                        return;
                    }
                    SerializableRandom.Watch = null;          // rolls while the game resolves the action are expected
                    var (name, act) = steps[_step];
                    _stepName = name;
                    try { act(); }
                    catch (Exception ex)
                    {
                        _stepName += " threw " + ex.GetType().Name + ": " + ex.Message;
                        _summary.AppendLine("      ! " + string.Join("\n      ! ", (ex.StackTrace ?? "").Split('\n').Take(6).Select(l => l.Trim())));
                    }
                    _issued = true;
                    _wait = 1;                                // let at least one update run the game's turn engine
                    return;
            }
        }

        static string SaveAndReload()
        {
            var w = W;
            string name = (w.GamePlayerAssociation?.ActiveParty != null)
                ? $"Legacy of {w.GamePlayerAssociation.ActiveParty.originalLeader.Name}, leader of {w.GamePlayerAssociation.ActiveParty.Name} in {char.ToLower(w.Name[0]) + w.Name.Substring(1)}"
                : w.Name;
            string dir = Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", name);
            if (Directory.Exists(dir))
            {
                return " (skipped: a save of this world already exists)";
            }
            try
            {
                Game1.SaveGame(w, false);
                Game1.GameWorld = null;
                Game1.LoadGame(dir);
                return "";
            }
            catch (Exception ex) { return " (reload FAILED: " + ex.GetType().Name + ": " + ex.Message + ")"; }
            finally
            {
                try
                {
                    if (Directory.Exists(dir))
                    {
                        Directory.Delete(dir, true);
                    }
                    if (Directory.Exists(dir + "_backup"))
                    {
                        Directory.Delete(dir + "_backup", true);
                    }
                }
                catch { }
            }
        }

        static int NextWait() => Jitter > 0 ? _jitter.Next(0, Jitter + 1) : 0;

        static void BecomeAdventurer()
        {
            var chosen = W.AllHistoricalArchitects.Where(a => a.IsAlive && a.Location != null && W.HumanoidRaces.Contains(a.Race)).OrderBy(a => a.ID).First();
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

        // the script
        // Every choice is made by lowest ID, so two runs that agree so far make the same choices.
        static void Run(string cmd, params Entity[] subjects) => Game1.RunCommandWithSubjects(cmd, subjects.ToList());

        // A step on the movement pad, as the game does it
        static void Walk(string dir)
        {
            Me.Move(dir);
            if (Me.CooldownCycles > 0)
            {
                Game1.IncrementAndCycleWorld();
            }
        }

        static Architect _foe;

        static Architect SpawnFoe()
        {
            var foe = new Architect(null, "male", W.GetRace("luminarch"), 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 3, false);
            foe.Name = W.GenerateUniqueArchitectName(foe);
            foe.Block = Me.Block;
            Me.Block.Architects.Add(foe);
            foe.PopulateSelf(true);
            foe.TargetArchitect = Me;
            foe.CombatCycles = 5;                       // in a fight, so they stay and fight instead of wandering off
            Me.ModifyDistance(foe, 4 - Me.PeekDistance(foe));
            Game1.LoadedArchitects.Add(foe);
            // and something to fight back with
            var metal = W.Materials.Values.Where(m => m.Type == "metal").OrderBy(m => m.ID).FirstOrDefault() ?? W.Stones.OrderBy(m => m.ID).First();
            Me.MainHeldObject ??= new Object(null, "dagger", new EntityList<Material> { metal }, null);
            // a spell to cast and a healing vial to drink, so magic and healing are covered too
            var spell = W.AllSpells.OrderBy(x => x.ID).FirstOrDefault();
            if (spell != null && !Me.SpellsKnown.Contains(spell))
            {
                Me.SpellsKnown.Add(spell);
            }
            var glass = W.Materials.Values.Where(m => m.Type == "glass").OrderBy(m => m.ID).FirstOrDefault() ?? metal;
            Me.Inventory.Add(new Object(null, "vial", new EntityList<Material> { glass }, null));
            return foe;
        }

        static void Fight(string cmd)
        {
            if (_foe == null || !_foe.IsAlive)
            {
                _stepName += " (no opponent)";
                return;
            }
            bool here = (Me.Room?.Architects ?? Me.Block.Architects).Contains(_foe);
            _stepName += $" (distance {(here ? Me.PeekDistance(_foe).ToString() : "-, not here")})";
            if (here)
            {
                Run(cmd, _foe);
            }
        }

        static Architect Someone() => Me.Block.Architects.Where(a => a != Me && a.IsAlive && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a)).OrderBy(a => a.ID).FirstOrDefault();
        static Object Thing() => Me.Block.Objects.Where(o => !(o is Door) && o.Type != "exit door").OrderBy(o => o.ID).FirstOrDefault();
        static Object Exit() => (Me.Room?.Objects ?? Me.Block.Objects).Where(o => o.Type == "exit door").OrderBy(o => o.ID).FirstOrDefault();

        static List<(string, Action)> Script() => new()
        {
            // talking and looking around
            ("reposition", () => Run("reposition")),
            ("examine someone", () => { var a = Someone(); if (a != null) Run("examine", a); }),
            ("ask their name", () => { var a = Someone(); if (a != null) Run("ask_name", a); }),
            ("greet them", () => { var a = Someone(); if (a != null) Run("greet", a); }),
            ("walk east", () => Walk("east")),
            ("walk north", () => Walk("north")),
            ("examine a thing", () => { var o = Thing(); if (o != null) Run("examine", o); }),
            ("pick up a thing", () => { var o = Thing(); if (o != null) Run("pick_up_item", o); }),
            // a building: in, look around, out
            ("enter a building", () => { var b = Me.Block?.Structures.OrderBy(x => x.ID).FirstOrDefault(); if (b != null) Run("enter", b); }),
            ("examine someone inside", () => { var a = (Me.Room?.Architects ?? Me.Block.Architects).Where(x => x != Me && x.IsAlive).OrderBy(x => x.ID).FirstOrDefault(); if (a != null) Run("examine", a); }),
            ("pick up something inside", () => { var o = (Me.Room?.Objects ?? Me.Block.Objects).Where(x => !(x is Door) && x.Type != "exit door" && !Game1.FurnitureItems.Contains(x.Type)).OrderBy(x => x.ID).FirstOrDefault(); if (o != null) Run("pick_up_item", o); }),
            (Loc.En("game1.leave_the_building"), () => { if (Me.Room != null) Run("leave_structure"); }),
            // a fight: everyone else's turns, reactions (answered with Sustain) and wounds all play out
            ("a mercenary picks a fight", () => { _foe = SpawnFoe(); _stepName += $" ({_foe.Name}, distance {Me.PeekDistance(_foe)})"; }),
            ("approach them", () => Fight("approach_target")),
            ("approach them", () => Fight("approach_target")),
            ("approach them", () => Fight("approach_target")),
            ("attack them", () => Fight("basic_attack")),
            ("attack them", () => Fight("basic_attack")),
            ("attack them", () => Fight("basic_attack")),
            // hold still for a few turns
            ("reposition", () => Run("reposition")),
            ("reposition", () => Run("reposition")),
            ("reposition", () => Run("reposition")),
            ("attack them", () => Fight("basic_attack")),
            ("attack them", () => Fight("basic_attack")),
            ("reposition", () => Run("reposition")),
            ("cast a spell at them", () => { var sp = Me.SpellsKnown.OrderBy(x => x.ID).FirstOrDefault(); if (sp != null && _foe != null) { _stepName += $" ({sp.Name})"; Run("cast_spell_at_1", sp, _foe); } }),
            ("drink a vial", () => { var v = Me.Inventory.Where(o => o.Type == "vial").OrderBy(o => o.ID).FirstOrDefault(); if (v != null) Run("consume", v); }),
            ("shove them", () => Fight("shove")),           // last: a shove can knock them onto the next block
            ("walk west", () => Walk("west")),
            ("walk west", () => Walk("west")),
            // the world moving on
            ("a day passes", () => W.ProgressDays(1, true)),
            ("another day passes", () => W.ProgressDays(1, true)),
            ("a week passes", () => W.ProgressDays(7, true)),
            ("a month passes", () => W.ProgressDays(28, true)),
        };

        // rolls between steps
        // between steps nothing should touch the world's dice
        static readonly Dictionary<string, int> _offStep = new();

        static readonly Dictionary<string, int> _idleSwitch = new();
        static string _cdNote = "";
        static void WatchOffStep()
        {
            // the party screen handing over to the turn loop with no action: who does it
            Game1.StateWatch = (from, to) =>
            {
                if (from != "partyturn" || to != "otherturn" || SerializableRandom.Watch == null)
                {
                    return;
                }
                var frames = Environment.StackTrace.Split((char)10).Select(l => l.Trim()).Where(l => l.StartsWith("at Lightrealm.") && !l.Contains("set_GameState") && !l.Contains("DeterminismTest")).Take(3);
                var me = Game1.MostRecentPartyTurnArchitect;
                string key = $"cd {me?.CooldownCycles} hold {me?.HoldCycles} uncon {me?.UnconsciousCycles} pain {me?.Pain:0} moving '{me?.CurrentlyMovingPlace}' combat {me?.CombatCycles} lastcd-from {_cdNote}";
                _idleSwitch[key] = _idleSwitch.TryGetValue(key, out var c) ? c + 1 : 1;
            };
            SerializableRandom.Watch = trace =>
            {
                var frames = trace.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("at Lightrealm.") && !l.Contains("SerializableRandom") && !l.Contains("WorldRandom") && !l.Contains("DeterminismTest"))
                                  .Take(5).Select(l => l.Length > 160 ? l.Substring(0, 160) : l);
                string key = string.Join("\n      ", frames);
                _offStep[key] = _offStep.TryGetValue(key, out var c) ? c + 1 : 1;
            };
        }

        static void Finish(Game1 game)
        {
            _phase = Phase.Done;
            SerializableRandom.Watch = null;
            if (_idleSwitch.Count > 0)
            {
                _summary.AppendLine();
                _summary.AppendLine("PARTY SCREEN -> TURN LOOP WITH NO ACTION:");
                foreach (var kv in _idleSwitch.OrderByDescending(k => k.Value)) _summary.AppendLine($"  x{kv.Value} {kv.Key}");
            }
            if (_offStep.Count > 0)
            {
                _summary.AppendLine();
                _summary.AppendLine("ROLLS OUTSIDE ACTIONS (these break lockstep):");
                foreach (var kv in _offStep.OrderByDescending(k => k.Value))
                    _summary.AppendLine($"  x{kv.Value}\n      {kv.Key}");
            }
            File.WriteAllText(Out + ".txt", _summary.ToString());
            File.WriteAllText(Out + ".frames.txt", _trace.ToString());
            game.Exit();
        }

        // fingerprint
        static readonly Dictionary<Type, FieldInfo[]> _fields = new();

        // Prompt: what this copy's player is typing
        static readonly HashSet<string> PresentationOnly = new() { "_referredToNames", "LatestUpdateCycle", "Prompt", "PreviousPrompts", "PromptIndex", "<LastEntities>k__BackingField", "LastEntities",
            // combat feedback
            "KnownThreat", "ThreatConfirmed", "PlayNotes" };

        static FieldInfo[] FieldsOf(Type t)
        {
            if (_fields.TryGetValue(t, out var f))
            {
                return f;
            }
            var list = new List<FieldInfo>();
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                foreach (var fi in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!fi.IsNotSerialized && !typeof(Delegate).IsAssignableFrom(fi.FieldType) && !PresentationOnly.Contains(fi.Name))
                    {
                        list.Add(fi);
                    }
            f = list.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
            _fields[t] = f;
            return f;
        }

        static string Val(object v)
        {
            switch (v)
            {
                case null: return "~";
                case string s: return s.Length > 40 ? s.Substring(0, 40) + "#" + Hash(s) : s;
                case double d: return d.ToString("R");
                case float f: return f.ToString("R");
                case Entity e: return "#" + e.ID;
                case Enum en: return en.ToString();
                case IConvertible c: return c.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            var t = v.GetType();
            var ids = t.GetField("_entityIds");
            if (ids != null)
            {
                var raw = ids.GetValue(v);
                if (raw is IEnumerable<int> e2)
                {
                    var arr = e2.ToArray();
                    return "[" + arr.Length + ":" + Hash(string.Join(",", arr)) + "]";
                }
            }
            if (v is IEnumerable en2 && !(v is string))
            {
                var parts = new List<string>();
                foreach (var x in en2) parts.Add(x is Entity xe ? "#" + xe.ID : x is IConvertible || x == null ? Val(x) : x.GetType().Name);
                string joined = string.Join(",", parts);
                return joined.Length <= 120 ? "{" + joined.Replace(' ', '_') + "}" : "{" + parts.Count + ":" + Hash(joined) + "}";
            }
            return t.Name;
        }

        public static string EntityLine(Entity e) => Line(e);

        static string Line(Entity e)
        {
            var sb = new StringBuilder();
            sb.Append(e.ID).Append(' ').Append(e.GetType().Name);
            foreach (var fi in FieldsOf(e.GetType()))
            {
                object v;
                try { v = fi.GetValue(e); } catch { continue; }
                sb.Append(' ').Append(fi.Name.Replace("k__BackingField", "").Trim('<', '>')).Append('=').Append(Val(v));
            }
            return sb.ToString();
        }

        static ulong Hash(string s)
        {
            ulong h = 1469598103934665603UL;
            foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
            return h;
        }

        public static void Dump(World w, string path) =>
            File.WriteAllLines(path, new[] { "TEMP " + Game1.TemporaryEntityLedger.Count + " " + string.Join(",", Game1.TemporaryEntityLedger.Keys.Where(k => !w.EntityLedger.ContainsKey(k)).OrderBy(k => k)) }
                .Concat(w.EntityLedger.Values.OfType<District>().Select(d => "DA " + d.ID + " " + string.Join(",", d.DistrictArchitects._entityIds)))
                .Concat(w.EntityLedger.OrderBy(k => k.Key).Where(k => k.Value != null).Select(k => Line(k.Value))));

        public static string WorldHash(World w)
        {
            if (w == null)
            {
                return "none";
            }
            ulong h = Hash($"cycle={w.Cycle} nextid={w.NextUniqueID} rnd={w.rnd?.UsageCount} entities={w.EntityLedger.Count}");
            foreach (var kv in w.EntityLedger.OrderBy(k => k.Key))
                if (kv.Value != null)
                {
                    h ^= Hash(Line(kv.Value));
                    h *= 1099511628211UL;
                }
            return h.ToString("x16");
        }

        // A cheap fingerprint for checking after every multiplayer action
        public static string QuickPrint(World w) =>
            w == null ? "none" : $"{w.Cycle}/{w.NextUniqueID}/{w.rnd?.UsageCount}/{w.EntityLedger.Count}";

        static void Checkpoint(string name)
        {
            int n = _checkpoint++;
            var lines = new List<string>();
            var w = W;
            if (w == null)
            {
                _summary.AppendLine($"{n} {name}: no world");
                return;
            }
            // LIGHTREALM_DET_NOHASH=1
            if (Environment.GetEnvironmentVariable("LIGHTREALM_DET_NOHASH") == "1")
            {
                _summary.AppendLine($"{n} {name}: cycle={w.Cycle}");
                return;
            }
            lines.Add($"WORLD cycle={w.Cycle} nextid={w.NextUniqueID} rnd={w.rnd?.UsageCount} entities={w.EntityLedger.Count} state={Game1.GameState}");
            var shared = Game1.Announcements.Where(a => a != null && !a.Local).ToList();     // lines the screen wrote itself are per player
            lines.Add("SAID " + Hash(string.Join("\n", shared.Select(a => a.Data))) + " (" + shared.Count + ")");
            if (Me != null)
            {
                lines.Add("PLAYER " + Line(Me));
            }
            foreach (var kv in w.EntityLedger.OrderBy(k => k.Key))
                if (kv.Value != null)
                {
                    lines.Add(Line(kv.Value));
                }
            ulong total = Hash(string.Join("\n", lines));
            File.WriteAllLines($"{Out}.{n}.txt", lines);
            _summary.AppendLine($"{n} {name}: rnd={w.rnd?.UsageCount} entities={w.EntityLedger.Count} cycle={w.Cycle} hash={total:x16}");
            // what the game said since the last step
            var said = Game1.Announcements.Skip(Math.Min(_saidSoFar, Game1.Announcements.Count)).Select(t => t?.Data).Where(t => !string.IsNullOrEmpty(t)).Take(4).ToList();
            _saidSoFar = Game1.Announcements.Count;
            foreach (var t in said) _summary.AppendLine("      | " + (t.Length > 140 ? t.Substring(0, 140) : t));
            File.WriteAllText(Out + ".txt", _summary.ToString());
        }
    }
}
