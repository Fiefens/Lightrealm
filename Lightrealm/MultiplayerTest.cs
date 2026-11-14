using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    /// <summary>
    /// LIGHTREALM_UITEST=mphost / mpjoin (test-only): two (or more) copies of the game on this PC play multiplayer
    /// together, off-screen. The host generates a world and opens a lobby, writing its join code to
    /// LIGHTREALM_MP_CODE; joiners read the code, join, build the world from the seed and check it matches. Then
    /// everyone locks in preferences, the shared search runs, everyone picks stats, and each player plays a short
    /// script on their own turns (looking around, talking, walking, group travel). Every copy logs the world's
    /// fingerprint after each action ("PRINT seq value"); Tools/mprun.sh compares them between copies.
    /// </summary>
    public static class MultiplayerTest
    {
        static int _phase, _frames, _stuck, _step, _idle;
        static long _lastSeen;
        static string _lastState;
        static readonly StringBuilder _log = new StringBuilder();
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "mptest.txt";
        static string CodePath => Environment.GetEnvironmentVariable("LIGHTREALM_MP_CODE") ?? "mpcode.txt";
        static int Expected => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_MP_PLAYERS"), out var n) ? n : 2;
        static readonly DateTime _t0 = DateTime.UtcNow;
        static bool _hooked;

        static void Log(string s)
        {
            _log.AppendLine($"[{(DateTime.UtcNow - _t0).TotalSeconds,6:0.0}s] {s}");
            try { File.WriteAllText(LogPath, _log.ToString()); } catch { }
        }

        static void Done(Game1 game, string why)
        {
            foreach (var c in Multiplayer.Chat) Log($"chat/notice: {(c.From < 0 ? "" : c.Name + ": ")}{c.Text}");
            foreach (var a in Game1.Announcements.Where(a => a?.Data != null && a.Data.StartsWith("Saving failed"))) Log("SAVE PROBLEM: " + a.Data);
            Log($"resyncs sent by this copy: {MultiplayerGame.ResyncCount}; chat lines in the log: {Game1.Announcements.Count(a => a != null && a.Local && a.Data != null && a.Data.Contains("hello from"))}");
            Log("desync note: " + (MultiplayerGame.Desync ?? "none"));
            Log("END: " + why);
            Multiplayer.Leave();
            game.Exit();
        }

        static World W => Game1.GameWorld;
        static Architect Me => MultiplayerGame.OwnCharacter();

        public static void Tick(Game1 game, bool host)
        {
            _frames++;
            Crumbs.Frame++;
            Crumbs.Mark("tick " + Game1.GameState);
            if (Game1.GameState != _lastState) { Log("screen " + Game1.GameState); _lastState = Game1.GameState; _stuck = 0; }
            if (++_stuck > 60 * 60 * 6) { Done(game, "STUCK on " + Game1.GameState); return; }
            if (!_hooked)
            {
                _hooked = true;
                MultiplayerGame.PrintReported = (seq, print) => Log($"PRINT {seq} {print}");
                MultiplayerGame.AfterApply = a => Log($"applied {a} on '{Game1.GameState}'");
                TurnActions.Trace = s => Log("  trace: " + s);
            }

            if (_phase == 0)
            {
                if (Game1.GameState != "mainscreen") return;
                try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"mp{(host ? "host" : "join")} phase {_phase} step {_step} state {Game1.GameState}");
                Crumbs.On = true;
                new System.Threading.Thread(() =>
                {
                    int last = -1, still = 0;
                    while (true)
                    {
                        System.Threading.Thread.Sleep(1000);
                        if (Crumbs.Frame == last) { if (++still == 8) Log("FROZEN for 8s; last places: " + Crumbs.Dump()); }
                        else { still = 0; last = Crumbs.Frame; }
                    }
                }) { IsBackground = true }.Start();
                Multiplayer.LocalName = host ? "Hosty" : "Joiner" + (Environment.GetEnvironmentVariable("LIGHTREALM_MP_INDEX") ?? "");
                if (host)
                {
                    try { File.Delete(CodePath); } catch { }
                    Game1.SeedPrompt = Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") ?? "777";
                    Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 30;
                    Multiplayer.ModeSelected = true;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                }
                _phase = 1;
                return;
            }

            if (_phase < 10) { if (host) HostLobby(game); else JoinLobby(game); return; }
            Play(game, host);
        }

        // ------------------------------------------------------------------ lobby
        static void HostLobby(Game1 game)
        {
            switch (_phase)
            {
                case 1:
                    if (Game1.GameState == "choosegamemode" && W != null && string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        Log($"world built: seed {W.Seed}, cycle {W.Cycle}, entities {W.EntityLedger.Count}");
                        Log("ascendant disabled in multiplayer: " + Game1.AscendantButton.Disabled);
                        UIPreview.InjectKeys.Add(Keys.C);
                        _phase = 2;
                    }
                    return;
                case 2:
                    if (Game1.GameState == "mplobby" && Multiplayer.Active)
                    {
                        Log($"lobby open, code {Multiplayer.Net.JoinCode}, world hash {Multiplayer.Settings.Hash}");
                        File.WriteAllText(CodePath, Multiplayer.Net.JoinCode);
                        _phase = 3; _frames = 0;
                    }
                    return;
                case 3:
                    if (_frames % 300 == 0) Log("lobby: " + string.Join(", ", Multiplayer.Players.Select(p => $"{p.Name}={(p.WorldReady ? "ready" : p.Status)}")));
                    if (Multiplayer.Players.Count >= Expected && Multiplayer.Players.All(p => p.WorldReady))
                    {
                        Log("everyone's world matches: " + string.Join(", ", Multiplayer.Players.Select(p => p.Name)));
                        Multiplayer.SendChat("hello from the host");
                        _phase = 4; _frames = 0;
                    }
                    return;
                case 4:
                    if (Multiplayer.Chat.Count(c => c.From > 0) >= Expected - 1)
                    {
                        Log("chat from joiners: " + string.Join(" | ", Multiplayer.Chat.Where(c => c.From > 0).Select(c => c.Name + ": " + c.Text)));
                        Multiplayer.StartGame();
                        _phase = 10; _frames = 0;
                    }
                    else if (_frames > 900) Done(game, "FAIL: no chat from the joiners");
                    return;
            }
        }

        static void JoinLobby(Game1 game)
        {
            switch (_phase)
            {
                case 1:
                    if (!File.Exists(CodePath)) { if (_frames > 60 * 60 * 8) Done(game, "FAIL: host never wrote a code"); return; }
                    string code = File.ReadAllText(CodePath).Trim();
                    if (code.Length == 0) return;
                    Log("joining " + code);
                    Game1.PrepareNewGame();
                    MultiplayerScreens.OpenJoin();
                    Game1.SwitchState("joingame", true);
                    Multiplayer.JoinSession(code);
                    _phase = 2; _frames = 0;
                    return;
                case 2:
                    if (!Multiplayer.Active && Multiplayer.StatusIsError) { Done(game, "FAIL: " + Multiplayer.Status); return; }
                    if (Game1.GameState == "mplobby" && Multiplayer.Me != null && Multiplayer.Me.WorldReady)
                    {
                        Log($"in lobby with matching world: hash {DeterminismTest.WorldHash(W)} (host's {Multiplayer.Settings.Hash})");
                        _phase = 3; _frames = 0;
                    }
                    return;
                case 3:
                    if (Multiplayer.Chat.Any(c => c.From == 0))
                    {
                        Log("chat from host: " + Multiplayer.Chat.First(c => c.From == 0).Text);
                        Multiplayer.SendChat("hello from " + Multiplayer.LocalName);
                        _phase = 10; _frames = 0;
                    }
                    return;
            }
        }

        // ------------------------------------------------------------------ playing
        static List<(string, Action)> Script(bool host) => new List<(string, Action)>
        {
            ("examine someone", () => { var a = Someone(); if (a != null) Game1.RunCommandWithSubjects("examine", new List<Entity> { a }); else Pass(); }),
            ("ask their name", () => { var a = Someone(); if (a != null) Game1.RunCommandWithSubjects("ask_name", new List<Entity> { a }); else Pass(); }),
            ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>())),
            ("ask for group travel (inside)", () => { if (host) { GroupTravel.ToggleRequest(); Log("group travel requested inside; together: " + GroupTravel.AllTogether()); } Pass(); }),
            ("path to exit (host) / leave (joiner)", () => { if (Me.Room == null) Pass(); else if (host) { TurnActions.InterceptOp("quickescape"); Log("pressed Path To Exit"); } else Game1.RunCommandWithSubjects("leave_structure", new List<Entity>()); }),
            ("walk east", () => Me.Move("east")),
            ("end group travel", () => { if (host) Log($"before ending: party at {string.Join(", ", W.GamePlayerAssociation.ActiveParty.Architects.Select(a => $"{a.Name} block {a.Block?.ID} room {a.Room?.ID}"))}; on {GroupTravel.On}"); if (host && GroupTravel.On) GroupTravel.ToggleRequest(); Pass(); }),
            ("leave the building", () => { if (Me.Room != null) Game1.RunCommandWithSubjects("leave_structure", new List<Entity>()); else Pass(); }),
            ("walk east", () => Me.Move("east")),
            ("greet someone", () => { var a = Someone(); if (a != null) Game1.RunCommandWithSubjects("greet", new List<Entity> { a }); else Pass(); }),
            ("ask for group travel", () => { if (host) { GroupTravel.ToggleRequest(); Log("group travel requested; together: " + GroupTravel.AllTogether()); } Pass(); }),
            ("walk north", () => Me.Move("north")),
            ("walk north", () => Me.Move("north")),
            ("examine a thing", () => { var o = Thing(); if (o != null) Game1.RunCommandWithSubjects("examine", new List<Entity> { o }); else Pass(); }),
            ("walk south", () => Me.Move("south")),
            ("try to ascend", () => { Game1.RunCommandWithSubjects("ascend", new List<Entity>()); Pass(); }),
            ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>())),
            // out of town together, onto the world map (the host leads; the joiner's character follows)
            ("group up to leave", () => { if (host && !GroupTravel.On) { GroupTravel.ToggleRequest(); Log("group travel requested to leave town"); } Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
            ("head west", () => { if (host) Me.Move("west"); else Pass(); }),
        };

        static int _mapSteps, _backInTown;
        static long _mapSeen = -1;
        static int _mapIdle;

        /// <summary>On the world map: the host takes a few steps; both copies log where the party is and how much is revealed.</summary>
        static void MapPhase(Game1 game, bool host)
        {
            var p = W.GamePlayerAssociation.ActiveParty;
            int revealed = W.WorldMap.Count(r => r.Explored);
            if (MultiplayerGame.LastApplied != _mapSeen) { _mapSeen = MultiplayerGame.LastApplied; _mapIdle = 0; Log($"map: party at ({p.MapCursorX},{p.MapCursorZ}), revealed {revealed} after #{_mapSeen}"); }
            else _mapIdle++;
            if (host && _mapSteps < 5 && TurnActions.LocalCanAct && _frames % 20 == 0 && string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                _mapSteps++;
                int dx = _mapSteps % 2 == 0 ? 1 : -1;   // wander: west, east, west...
                Log($"map step {_mapSteps} ({dx},0)");
                TurnActions.SendMapStep(dx, 0);
            }
            if (host && _mapSteps == 5 && TurnActions.LocalCanAct && _frames % 20 == 0 && string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                _mapSteps++;
                Log("map step 6 (1,0): back to the town tile");
                TurnActions.SendMapStep(1, 0);
            }
            else if (host && _mapSteps == 6 && TurnActions.LocalCanAct && _frames % 20 == 0 && string.IsNullOrEmpty(Game1.StateToSwitchTo)
                     && W.WorldMap[p.MapCursorX + p.MapCursorZ * W.Width].Location != null)
            {
                _mapSteps++;
                var visit = Game1.VisitThisLocation;
                Log($"visiting {W.WorldMap[p.MapCursorX + p.MapCursorZ * W.Width].Location.Name} (clicking '{visit.Text}', visible {visit.Visible})");
                TurnActions.TestClick(visit.Hitbox.Center);
            }
            if (_mapIdle > 60 * 8 && (!host || _mapSteps >= 7)) Finish(game);
        }

        static bool _passed, _desynced;
        static readonly HashSet<string> _shots = new HashSet<string>();
        static long _doneAt = -1;
        static void Pass() => _passed = true;   // a step that sent nothing (the next one goes straight away)

        static Architect Someone() => (Me.Room?.Architects ?? Me.Block.Architects).Where(a => a != null && a.IsAlive && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a)).OrderBy(a => a.ID).FirstOrDefault();
        static Object Thing() => (Me.Room?.Objects ?? Me.Block.Objects).Where(o => !(o is Door) && o.Type != "exit door").OrderBy(o => o.ID).FirstOrDefault();

        static void Play(Game1 game, bool host)
        {
            string st = Game1.GameState;
            switch (st)
            {
                case "choosepreferences":
                    if (!MultiplayerGame.MyPrefsLocked && string.IsNullOrEmpty(Game1.StateToSwitchTo) && _frames > 30)
                    {
                        Game1.CurrentlySelectingRace = 1;
                        Game1.CurrentlySelectingSex = Multiplayer.LocalId % 2;
                        Game1.CurrentlySelectingHandedness = Multiplayer.LocalId % 2 == 0;
                        Log($"locking in: race {W.HumanoidRaces[0].Name}, {Game1.Sexes[Game1.CurrentlySelectingSex]}");
                        MultiplayerGame.LockPrefs();
                    }
                    return;
                case "pickstatpreferences":
                    if (string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        var g = MultiplayerGame.G;
                        g.StoredStr = 7; g.StoredAgl = 6; g.StoredDex = 5; g.StoredEnd = 4; g.StoredCre = 3; g.StoredCha = 2; g.StoredFoc = 1;
                        Game1.InspirationSelected = host ? "Gain +5 Max Energy." : "Learn a random skill.";
                        Game1.DoCompanionThing = !host;
                        Log($"my character: {Game1.TheChosenOne?.Name} ({Game1.TheChosenOne?.ID}) in {Game1.TheChosenOne?.Location?.Name}; party: " +
                            string.Join(", ", W.GamePlayerAssociation.ActiveParty.Architects.Select(a => $"{a.Name}->{MultiplayerGame.OwnerOf(a)}")));
                        MultiplayerGame.CharDone();
                    }
                    return;
                case "exposition":
                    if (_frames % 20 == 0) UIPreview.InjectKeys.Add(Keys.Space);
                    return;
            }
            if (Multiplayer.Phase != "game") return;
            if (Multiplayer.HostLost || !Multiplayer.Active) { Finish(game); return; }

            // answer anything asked of us
            if (GroupTravel.AskFrom >= 0) { Log("accepting group travel"); GroupTravel.Answer(true); }
            if (st == "travelmenu") { MapPhase(game, host); return; }
            if (_mapSteps >= 7 || (_mapSeen > 0 && !host))
            {
                if (_backInTown++ == 0) Log($"back in town: {st}, me at block {Me?.Block?.ID} in {Me?.Location?.Name}");
                if (_backInTown > 60 * 6) Finish(game);
                return;
            }

            if (MultiplayerGame.LastApplied != _lastSeen) { _lastSeen = MultiplayerGame.LastApplied; _idle = 0; }
            else _idle++;
            if (_idle == 60 * 30 && _step < Script(host).Count)
            {
                var c = Game1.MostRecentPartyTurnArchitect;
                var party = W.GamePlayerAssociation.ActiveParty;
                Log($"STALLED: state {st}, turn {c?.Name}[{MultiplayerGame.OwnerOf(c)}] cd {c?.CooldownCycles} hold {c?.HoldCycles} uncon {c?.UnconsciousCycles} active {c?.PartyActive} " +
                    $"next '{c?.NextMoveOrder.Item1}' escaping {c?.EscapingStructure} heal {c?.HealTryCycles} search {c?.SearchRoom?.ID} unsearched {party.RoomsUnsearched.Count} " +
                    $"| IsInGui {Game1.IsInGui} builder {Game1.CommandBuilderStage} crafting {c?.Crafting} switch '{Game1.StateToSwitchTo}' canAct {TurnActions.LocalCanAct} owner {TurnActions.TurnOwner} " +
                    $"pending {MultiplayerGame.PendingCount} index {Game1.ArchitectIndex}/{Game1.LoadedArchitects.Count} loadedHas {Game1.LoadedArchitects.Contains(c)} " +
                    $"mass {Game1.MassTravelOrderMode} leader {GroupTravel.LeaderId}");
                Log("all party: " + string.Join("; ", party.Architects.Select(a => $"{a.Name} cd {a.CooldownCycles} next '{a.NextMoveOrder.Item1}' block {a.Block?.ID}")));
                Finish(game);
                return;
            }

            var steps = Script(host);
            bool mine = TurnActions.LocalCanAct && TurnActions.TurnOwner == Multiplayer.LocalId;

            // screenshots once everyone is outside: one on our turn, one on the other player's
            if (_step >= 8 && st == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && !UIPreview.ReadyToShoot && Me?.Room == null)
            {
                string tag = TurnActions.TurnOwner == Multiplayer.LocalId ? "myturn" : "theirturn";
                if (!_shots.Contains(tag) && (tag == "theirturn" || _frames % 20 == 0))
                {
                    _shots.Add(tag);
                    UIPreview.ShotName = Path.ChangeExtension(LogPath, null) + "." + tag + ".png";
                    UIPreview.ExitAfterShot = false;
                    UIPreview.ReadyToShoot = true;
                    Log($"screenshot {tag}: turn {Game1.MostRecentPartyTurnArchitect?.Name}, view {MultiplayerGame.ViewCharacter()?.Name ?? "(turn)"}; block: " +
                        string.Join(", ", (Me.Block.Architects).Where(a => a.IsAlive).Select(a => a.Name)));
                }
            }
            if (_step >= steps.Count)
            {
                if (_doneAt < 0) _doneAt = MultiplayerGame.LastApplied;
                if (MultiplayerGame.LastApplied - _doneAt < 30 && mine && st == "partyturn" && _frames % 30 == 0 && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Game1.CommandBuilderStage == "none")
                    Game1.RunCommandWithSubjects("reposition", new List<Entity>());   // done: just pass our turns
                if (_idle > 60 * 25) Finish(game);
                return;
            }
            if (!mine) return;
            if (!string.IsNullOrEmpty(Game1.StateToSwitchTo)) return;
            switch (st)
            {
                case "reaction": if (_frames % 10 == 0) UIPreview.InjectKeys.Add(Keys.S); return;
                case "messagereply": if (_frames % 10 == 0) UIPreview.InjectKeys.Add(Keys.M); return;
                case "trypickup": case "trydrop": case "trytake": case "tryplace": if (_frames % 10 == 0) UIPreview.InjectKeys.Add(Keys.Escape); return;
                case "partyturn": break;
                default: return;
            }
            if (Game1.CommandBuilderStage != "none" || _frames % 8 != 0) return;
            if (_step == 1 && !host && Environment.GetEnvironmentVariable("LIGHTREALM_MP_DESYNC") == "1" && !_desynced)
            {
                _desynced = true;
                W.NextUniqueID += 3;   // pretend this copy drifted: the host should notice and send its world
                Log("TEST: drifted this copy's world on purpose");
            }
            var (name, act) = steps[_step];
            _passed = false;
            Log($"step {_step}: {name} as {Me?.Name} (block {Me?.Block?.ID}, room {Me?.Room?.ID})");
            try { act(); } catch (Exception ex) { Log($"  step threw {ex.GetType().Name}: {ex.Message}"); }
            _step++;
        }

        static void Finish(Game1 game)
        {
            var party = W.GamePlayerAssociation.ActiveParty.Architects;
            Log("final: " + string.Join(", ", party.Select(a => $"{a.Name}[{MultiplayerGame.OwnerOf(a)}] block {a.Block?.ID} room {a.Room?.ID}")));
            Log($"final fingerprint {DeterminismTest.QuickPrint(W)} full {DeterminismTest.WorldHash(W)} after #{MultiplayerGame.LastApplied}");
            Done(game, "finished script");
        }
    }
}

namespace Lightrealm
{
    /// <summary>Test-only breadcrumbs: the last few places the game passed, dumped by the multiplayer test's
    /// watchdog if a copy stops updating (a freeze leaves no exception to report).</summary>
    public static class Crumbs
    {
        static readonly string[] _ring = new string[40];
        static int _i;
        public static volatile int Frame;
        public static bool On;
        public static void Mark(string s) { if (!On) return; lock (_ring) { _ring[_i++ % _ring.Length] = s; } }
        public static string Dump()
        {
            lock (_ring)
            {
                var l = new System.Collections.Generic.List<string>();
                for (int k = 0; k < _ring.Length; k++) { var s = _ring[(_i + k) % _ring.Length]; if (s != null) l.Add(s); }
                return string.Join(" > ", l);
            }
        }
    }
}
