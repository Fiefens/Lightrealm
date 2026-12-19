using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class MultiplayerTest
    {
        static int _logSeen;

        static List<string> _watchLines; static bool _watchedOnce, _dumpedAll;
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
            if (MultiplayerGame.LastApplyError != null)
            {
                Log("APPLY ERROR: " + MultiplayerGame.LastApplyError);
            }
            Log("END: " + why);
            Multiplayer.Leave();
            game.Exit();
        }

        static World W => Game1.GameWorld;
        static Architect Me => MultiplayerGame.OwnCharacter();

        static int _lobbyShot;
        // LIGHTREALM_LOBBY_CHAOS=1
        // the lobby and joins again
        static bool LobbyChaos => Environment.GetEnvironmentVariable("LIGHTREALM_LOBBY_CHAOS") == "1";
        static int _scaleToggles;
        static bool _lobbyRejoined, _creationDropped, _creationReconnected;
        static DateTime _creationDropAt;
        // True while this joiner is away (the screen waits)
        static bool CreationDrop(bool host, string st)
        {
            if (host)
            {
                return false;
            }
            if (!_creationDropped && _frames > 20 && (Multiplayer.LocalId == 1 ? st == "choosepreferences" : st == "pickstatpreferences"))
            {
                _creationDropped = true; _creationDropAt = DateTime.UtcNow;
                Log($"LOBBY CHAOS joiner drops during {st}");
                Multiplayer.Net.Close();
                return true;
            }
            if (_creationDropped && !_creationReconnected)
            {
                if ((DateTime.UtcNow - _creationDropAt).TotalSeconds < 5)
                {
                    return true;
                }
                _creationReconnected = true;
                Log("LOBBY CHAOS joiner reconnects");
                Multiplayer.Reconnect();
                return true;
            }
            return false;
        }
        static string _lastStatus = "";
        public static void Tick(Game1 game, bool host)
        {
            _frames++;
            Crumbs.Frame++;
            Crumbs.Mark("tick " + Game1.GameState);
            if (Game1.GameState != _lastState)
            {
                Log("screen " + Game1.GameState);
                _lastState = Game1.GameState;
                _stuck = 0;
            }
            if (Multiplayer.Status != _lastStatus)
            {
                _lastStatus = Multiplayer.Status;
                if (!string.IsNullOrEmpty(_lastStatus))
                {
                    Log("status: " + _lastStatus + (Multiplayer.StatusIsError ? " (error)" : ""));
                }
            }
            // LIGHTREALM_LOBBYSHOT
            if (Environment.GetEnvironmentVariable("LIGHTREALM_LOBBYSHOT") == "1" && Game1.GameState == "mplobby")
            {
                // LIGHTREALM_LOBBYSHOT_Y
                if (Environment.GetEnvironmentVariable("LIGHTREALM_CONSOLE") == "1")
                {
                    Multiplayer.ConsoleOn = true;
                }
                int hoverY = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_LOBBYSHOT_Y"), out int hy) ? hy : 770;
                if (++_lobbyShot > 60)
                {
                    UIPreview.InjectRightClick = new Microsoft.Xna.Framework.Point(160 + 60 + 300, 160 + hoverY + 20); // hover (a right press: no toggle)
                }
                if (_lobbyShot == 90)
                {
                    UIPreview.ExitAfterShot = true;
                    UIPreview.ReadyToShoot = true;
                }
                return;
            }
            if (++_stuck > 60 * 60 * 6)
            {
                Done(game, "STUCK on " + Game1.GameState);
                return;
            }
            if (!_hooked)
            {
                _hooked = true;
                MultiplayerGame.PrintReported = (seq, print) => Log($"PRINT {seq} {print}");
                MultiplayerGame.SearchTrace = t =>
                {
                    Log("SEARCH " + t);
                    if (Environment.GetEnvironmentVariable("LIGHTREALM_SEARCH_DUMPALL") == "1" && !_dumpedAll)
                    {
                        if (t.StartsWith("month "))
                        {
                            try { DeterminismTest.Dump(Game1.GameWorld, Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") + ".m" + t.Split(' ')[1] + ".txt"); } catch { }
                        }
                        if (t.StartsWith("month 23 "))
                        {
                            _dumpedAll = true;
                        }
                    }
                    // LIGHTREALM_SEARCH_WATCH=N
                    if (!int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_SEARCH_WATCH"), out int wm))
                    {
                        return;
                    }
                    if (!_watchedOnce && (t.StartsWith($"month {wm - 1} ") || (wm == 1 && t.StartsWith("start "))))
                    {
                        try { DeterminismTest.Dump(Game1.GameWorld, Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") + ".dump.txt"); } catch { }
                        var lines = new List<string>();
                        SerializableRandom.Watch = st => lines.Add(string.Join(" < ", st.Split('\n').Skip(3).Take(5).Select(x => x.Trim().Replace("at Lightrealm.", "")).Select(x => x.Contains(" in ") ? x.Substring(0, x.IndexOf(" in ")) + x.Substring(x.LastIndexOf(':')) : x)));
                        _watchLines = lines;
                    }
                    else if (t.StartsWith($"month {wm} ") && _watchLines != null)
                    {
                        SerializableRandom.Watch = null;
                        try { System.IO.File.WriteAllLines(Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") + ".watch.txt", _watchLines); } catch { }
                        _watchLines = null; _watchedOnce = true;
                    }
                };
                MultiplayerGame.AfterApply = a =>
                {
                    // "does it read right"
                    int n = Game1.Announcements.Count;
                    if (a.Player != Multiplayer.LocalId && n > _logSeen)
                    {
                        foreach (var t in Game1.Announcements.Skip(_logSeen))
                            if (t?.Data != null && (t.Data.StartsWith("You ") || t.Data.StartsWith("Your ")) && LogSight.Shows(t))
                            {
                                Log($"YOULINE from player {a.Player}'s {a.Kind}{(a.Kind == "cmd" ? " " + a.Data?["Cmd"] : "")}: {t.Data}");
                            }
                    }
                    // who saw what
                    if (n > _logSeen && Multiplayer.Phase == "game")
                    {
                        var actor = Game1.MostRecentPartyTurnArchitect;
                        string Place(Architect x) => x == null ? "?" : $"{x.Block?.ID}/{x.Room?.ID}";
                        string mine = string.Join(",", LogSight.Mine().Select(Place));
                        foreach (var t in Game1.Announcements.Skip(_logSeen))
                        {
                            if (t?.Data == null || t.Local)
                            {
                                continue;
                            }
                            if (a.Player == Multiplayer.LocalId && t.Unseen)
                            {
                                Log($"SIGHT hidden during my {a.Kind} (the world's step, or mine?): {t.Data} (mine at {mine})");
                            }
                            else if (t.Unseen)
                            {
                                Log($"SIGHT hidden from player {a.Player}'s {a.Kind}: {t.Data} (mine at {mine})");
                            }
                            else if (a.Player != Multiplayer.LocalId)
                            {
                                Log($"SIGHT shown from player {a.Player}'s {a.Kind} (actor at {Place(actor)}, mine at {mine}): {t.Data}");
                            }
                        }
                    }
                    _logSeen = n;
                };
                MultiplayerGame.AfterApply += a => Log($"applied {a} on '{Game1.GameState}'" + (a.Kind == "cmd" ? $" [{a.Data?["Cmd"]} {string.Join(",", a.Data?["Ids"] ?? new Newtonsoft.Json.Linq.JArray())}] cd {Game1.MostRecentPartyTurnArchitect?.CooldownCycles} state {Game1.GameState}/{Game1.CraftingPhase}/{Game1.InInventory}/{Game1.CommandBuilderStage}" : ""));
                TurnActions.Trace = s => Log("  trace: " + s);
                Timeline.Trace = s => Log("TIMELINE " + s);
            }

            if (_phase == 0)
            {
                if (Game1.GameState != "mainscreen")
                {
                    return;
                }
                try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"mp{(host ? "host" : "join")} phase {_phase} step {_step} state {Game1.GameState}");
                Crumbs.On = true;
                new System.Threading.Thread(() =>
                {
                    int last = -1, still = 0;
                    while (true)
                    {
                        System.Threading.Thread.Sleep(1000);
                        if (Crumbs.Frame == last)
                        {
                            if (++still == 8)
                            {
                                Log("FROZEN for 8s; last places: " + Crumbs.Dump());
                            }
                        }
                        else
                        {
                            still = 0;
                            last = Crumbs.Frame;
                        }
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

            if (_phase < 10)
            {
                if (host)
                {
                    HostLobby(game);
                }
                else
                {
                    JoinLobby(game);
                }
                return;
            }
            Play(game, host);
        }

        // lobby
        static void HostLobby(Game1 game)
        {
            switch (_phase)
            {
                case 1:
                    if (Game1.GameState == "choosegamemode" && W != null && string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        Log($"world built: seed {W.Seed}, cycle {W.Cycle}, entities {W.EntityLedger.Count}");
                        Log("ascendant disabled in multiplayer: " + Game1.AscendantButton.Disabled);
                        UIPreview.InjectKeys.Add(DriftTest ? Keys.D : Keys.C);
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
                    // LIGHTREALM_MP_LEAVETEST=1
                    if (Environment.GetEnvironmentVariable("LIGHTREALM_MP_LEAVETEST") == "1")
                    {
                        if (_frames == 30)
                        {
                            UIPreview.InjectClick = MultiplayerScreens.LeaveBtn.Center;
                            Log($"LEAVETEST click at {MultiplayerScreens.LeaveBtn.Center}");
                        }
                        if (_frames > 30 && _frames % 10 == 0)
                        {
                            Log($"LEAVETEST frame {_frames}: state {Game1.GameState}, switching to '{Game1.StateToSwitchTo}', active {Multiplayer.Active}, world {(W != null)}");
                        }
                        if (_frames > 150)
                        {
                            Log("LEAVETEST done");
                            Environment.Exit(0);
                        }
                        return;
                    }
                    if (LobbyChaos && _frames % 47 == 0 && _scaleToggles < 7)
                    {
                        Multiplayer.EnemyScaling = !Multiplayer.EnemyScaling;
                        Multiplayer.SendPlayers();
                        _scaleToggles++;
                        Log($"LOBBY CHAOS host toggles scaling -> {Multiplayer.EnemyScaling}");
                    }
                    if (_frames % 300 == 0)
                    {
                        Log("lobby: " + string.Join(", ", Multiplayer.Players.Select(p => $"{p.Name}={(p.WorldReady ? "ready" : p.Status)}")));
                    }
                    if (Multiplayer.Players.Count >= Expected && Multiplayer.Players.All(p => p.WorldReady))
                    {
                        Log("everyone's world matches: " + string.Join(", ", Multiplayer.Players.Select(p => p.Name)));
                        Multiplayer.SendChat("hello from the host");
                        _phase = 4; _frames = 0;
                    }
                    return;
                case 4:
                    if (Multiplayer.Chat.Where(c => c.From > 0).Select(c => c.From).Distinct().Count() >= Expected - 1 && Multiplayer.Players.Count >= Expected && Multiplayer.Players.All(p => p.WorldReady))
                    {
                        Log("chat from joiners: " + string.Join(" | ", Multiplayer.Chat.Where(c => c.From > 0).Select(c => c.Name + ": " + c.Text)));
                        Multiplayer.StartGame();
                        _phase = 10; _frames = 0;
                    }
                    else if (_frames > (LobbyChaos ? 3600 : 900))
                    {
                        Done(game, "FAIL: no chat from the joiners");
                    }
                    return;
            }
        }

        static void JoinLobby(Game1 game)
        {
            switch (_phase)
            {
                case 1:
                    if (!File.Exists(CodePath))
                    {
                        if (_frames > 60 * 60 * 8)
                        {
                            Done(game, "FAIL: host never wrote a code");
                        }
                        return;
                    }
                    string code;
                    try { code = File.ReadAllText(CodePath).Trim(); } catch (IOException) { return; }   // the host is still writing it: next frame
                    if (code.Length == 0)
                    {
                        return;
                    }
                    Log("joining " + code);
                    Game1.PrepareNewGame();
                    MultiplayerScreens.OpenJoin();
                    Game1.SwitchState("joingame", true);
                    Multiplayer.JoinSession(code);
                    _phase = 2; _frames = 0;
                    return;
                case 2:
                    if (!Multiplayer.Active && Multiplayer.StatusIsError)
                    {
                        Done(game, (Loc.En("companion_run.fail") + " ") + Multiplayer.Status);
                        return;
                    }
                    if (Game1.GameState == "mplobby" && Multiplayer.Me != null && Multiplayer.Me.WorldReady)
                    {
                        Log($"in lobby with matching world: hash {DeterminismTest.WorldHash(W)} (host's {Multiplayer.Settings.Hash})");
                        _phase = 3; _frames = 0;
                    }
                    return;
                case 3:
                    if (LobbyChaos && !_lobbyRejoined)
                    {
                        _lobbyRejoined = true;
                        Log("LOBBY CHAOS joiner leaves the lobby and joins again");
                        string again = Multiplayer.LastJoinCode;
                        Multiplayer.Leave();
                        Game1.PrepareNewGame();
                        MultiplayerScreens.OpenJoin();
                        Game1.SwitchState("joingame", true);
                        Multiplayer.JoinSession(again);
                        _phase = 2; _frames = 0;
                        return;
                    }
                    if (Multiplayer.Chat.Any(c => c.From == 0) || (_lobbyRejoined && _frames > 30))   // (back in after leaving: the host's hello came before)
                    {
                        Log("chat from host: " + (Multiplayer.Chat.FirstOrDefault(c => c.From == 0)?.Text ?? "(sent before we came back)"));
                        Multiplayer.SendChat("hello from " + Multiplayer.LocalName);
                        _phase = 10; _frames = 0;
                    }
                    return;
            }
        }

        // playing
        static bool DriftTest => Environment.GetEnvironmentVariable("LIGHTREALM_MP_DRIFT") == "1";
        static DriftState D => W?.Drift;
        static string DriftSummary()
        {
            var d = D;
            if (d == null)
            {
                return "drift: none";
            }
            return $"drift: faction {d.Faction?.Name}, giver {d.Giver?.Name}, jobs done {d.JobsDone}, active quest {d.ActiveQuestId} ({d.Active?.Kind}), board [{string.Join("; ", d.Board.Select(j => $"{j.Kind} asked {j.Asked}"))}], " +
                   $"marked {W.GamePlayerAssociation.ActiveParty.CurrentlyMarkedRegions.Count}, screen {DriftScreen.Mode}";
        }
        static int _driftMarked;
        static string _lastJourney;

        static List<(string, Action)> Script(bool host) => DriftTest ? DriftScript(host) : ChronicleScript(host);

        static List<(string, Action)> DriftScript(bool host) => new List<(string, Action)>
        {
            ("drift: where we woke", () =>
            {
                var d = D; var party = W.GamePlayerAssociation.ActiveParty.Architects;
                Log($"DRIFT start: {DriftSummary()}; party {string.Join(", ", party.Select(a => $"{a.Name}[{MultiplayerGame.OwnerOf(a)}] room {a.Room?.ID} lvl {a.Level}"))}; giver room {d?.Giver?.Room?.ID}; " +
                    $"floor items {Me.Room?.Objects.Count}");
                Log((party.All(a => a.Room != null && a.Room == party[0].Room) ? "PASS" : "FAIL") + " drift: everyone wakes in the same room");
                Log((party.All(a => FactionLife.FactionOf(d?.Giver)?.ID == d?.FactionId) && d?.Giver?.Room == Me.Room ? "PASS" : "FAIL") + " drift: the giver is in the room");
                Pass();
            }),
            ("drift: greet the giver (host)", () =>
            {
                if (!host)
                {
                    Pass();
                    return;
                }
                Game1.RunCommandWithSubjects("ask_for_work", new List<Entity> { D.Giver });
            }),
            ("drift: look at the board (host), pick, What?, take", () =>
            {
                if (!host)
                {
                    Pass();
                    return;
                }
                Log($"board on the host: screen {DriftScreen.Mode}; {DriftSummary()}");
                bool journey = D.Board.Count == 1 && D.Board[0].Kind == "journey";
                Log((DriftScreen.Mode == "board" || (journey && DriftScreen.Mode == "job") ? "PASS" : "FAIL") + $" drift: asking the giver opens the board (or the journey's charge) on the asker's screen (mode {DriftScreen.Mode}, journey {journey})");
                if (D.Board.Count > 0)
                {
                    _driftMarked = W.GamePlayerAssociation.ActiveParty.CurrentlyMarkedRegions.Count;
                    var j = D.Board[0];
                    DriftScreen.Pick(j);
                    DriftScreen.Choose("more");
                    DriftScreen.Choose("take");
                    Log($"host picked {j.Kind}: {j.Title}");
                }
                Game1.RunCommandWithSubjects("reposition", new List<Entity>());
            }),
            ("drift: joiner checks the screen stayed shut, then greets the giver", () =>
            {
                if (host)
                {
                    Log($"host after take: {DriftSummary()}");
                    Pass();
                    return;
                }
                Log((DriftScreen.Mode == "none" ? "PASS" : "FAIL") + $" drift: the host's board never opened on the joiner's screen (mode {DriftScreen.Mode})");
                Log($"joiner sees: {DriftSummary()}");
                Log((D.ActiveQuestId != 0 ? "PASS" : "FAIL") + " drift: the host's job reached the joiner's copy");
                Game1.RunCommandWithSubjects("ask_for_work", new List<Entity> { D.Giver });
            }),
            ("drift: joiner's reminder", () =>
            {
                if (host)
                {
                    Pass();
                    return;
                }
                Log((DriftScreen.Mode == "job" ? "PASS" : "FAIL") + $" drift: the joiner gets the job reminder (mode {DriftScreen.Mode})");
                if (DriftScreen.Mode == "job")
                {
                    DriftScreen.Choose("more");
                }
                DriftScreen.Close();
                Game1.RunCommandWithSubjects("reposition", new List<Entity>());
            }),
            ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>())),
            ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>())),
            ("drift: both copies agree", () =>
            {
                Log($"DRIFT end ({(host ? "host" : "joiner")}): {DriftSummary()}; active asked {D.Active?.Asked}");
                Log((D.ActiveQuestId != 0 && D.Active != null && D.Active.Asked == 2 && W.GamePlayerAssociation.ActiveParty.CurrentlyMarkedRegions.Count >= 1 ? "PASS" : "FAIL") + " drift: job taken, asked twice (host What?, joiner Huh?), map marked");
                Log("JOURNEY " + JourneySummary());
                Pass();
            }),
        }.Concat(JourneyWalk(host)).ToList();

        static string JourneySummary()
        {
            var j = D?.Journey;
            if (j == null)
            {
                return $"none (done {D?.JourneysDone}, trust {D?.Trust}, jobs {D?.JobsDone})";
            }
            var q = DriftDirector.ActiveQuest;
            return $"#{j.Number} planned {j.LegsPlanned} legs [{string.Join("; ", j.Legs.Select(l => $"{l.TemplateId}/{l.Role} q{l.QuestId} at {l.PlaceId} way {l.WayUsed} rewards {string.Join(",", l.Rewards)}{(l.Failed ? " FAILED" : "")}"))}] " +
                   $"quest {q?.ID} step {q?.Plan?.Current}/{q?.Plan?.Steps.Count} {q?.Plan?.Step?.Objective} state {q?.Plan?.State}; party levels {string.Join(",", W.GamePlayerAssociation.ActiveParty.Architects.Select(a => a.SpendableLevels))} items {string.Join(",", W.GamePlayerAssociation.ActiveParty.Architects.Select(a => a.Inventory.Count))}";
        }

        static IEnumerable<(string, Action)> JourneyWalk(bool host)
        {
            int n = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_MP_JOURNEY"), out int k) ? k : 16;
            for (int i = 0; i < 4; i++) yield return ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>()));   // (the joiner checks the taken job first)
            for (int i = 0; i < n; i++)
            {
                int at = i;
                yield return ("journey: finish the step (host)", () =>
                {
                    if (!host)
                    {
                        Pass();
                        return;
                    }
                    if (D?.Journey == null)
                    {
                        // home again: ask for the next journey and take it (two journeys in all)
                        if (D == null || D.JourneysDone >= 2)
                        {
                            Pass();
                            return;
                        }
                        if (DriftScreen.Mode == "job" && D.Board.Count == 1)
                        {
                            DriftScreen.Choose("take");
                            Log($"host took journey {D.JourneysDone + 1}: {D.Board[0].Title}");
                            DriftScreen.Close();
                            Game1.RunCommandWithSubjects("reposition", new List<Entity>());
                        }
                        else
                        {
                            Game1.RunCommandWithSubjects("ask_for_work", new List<Entity> { D.Giver });
                        }
                        return;
                    }
                    if (!TurnActions.InterceptOp("console", new { Text = "testleg" }))
                    {
                        Pass();
                    }
                });
                yield return ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>()));
                yield return ("journey: state", () => { Log($"JOURNEY after {at + 1}: " + JourneySummary()); Pass(); });
            }
            yield return ("journey: end", () =>
            {
                Log(((D?.JourneysDone ?? 0) >= 2 ? "PASS" : "FAIL") + $" journey: two journeys walked ({JourneySummary()})");
                var lv = W.GamePlayerAssociation.ActiveParty.Architects.Select(a => a.SpendableLevels).ToList();
                Log((lv.Count >= 2 && lv.Distinct().Count() == 1 && lv[0] > 0 ? "PASS" : "FAIL") + $" journey: every player got their own rewards (unspent levels {string.Join(",", lv)})");
                Pass();
            });
        }

        static List<(string, Action)> ChronicleScript(bool host) => new List<(string, Action)>
        {
            ("examine someone", () => { var a = Someone(); if (a != null) Game1.RunCommandWithSubjects("examine", new List<Entity> { a }); else Pass(); }),
            ("ask their name", () => { var a = Someone(); if (a != null) Game1.RunCommandWithSubjects("ask_name", new List<Entity> { a }); else Pass(); }),
            ("reposition", () => Game1.RunCommandWithSubjects("reposition", new List<Entity>())),
            ("ask for group travel (inside)", () => { if (host) { GroupTravel.ToggleRequest(); Log("group travel requested inside; together: " + GroupTravel.AllTogether()); } Pass(); }),
            ("path to exit (host) / leave (joiner)", () => { if (Me.Room == null) Pass(); else if (host) { TurnActions.InterceptOp("quickescape"); Log("pressed Path To Exit"); } else Game1.RunCommandWithSubjects("leave_structure", new List<Entity>()); }),
            ("walk east", () => Me.Move("east")),
            ("end group travel", () => { if (host) Log($"before ending: party at {string.Join(", ", W.GamePlayerAssociation.ActiveParty.Architects.Select(a => $"{a.Name} block {a.Block?.ID} room {a.Room?.ID}"))}; on {GroupTravel.On}"); if (host && GroupTravel.On) GroupTravel.ToggleRequest(); Pass(); }),
            (Loc.En("game1.leave_the_building"), () => { if (Me.Room != null) Game1.RunCommandWithSubjects("leave_structure", new List<Entity>()); else Pass(); }),
            ("walk east", () => Me.Move("east")),
            ("greet someone", () => { var a = Someone(); if (a != null) Game1.RunCommandWithSubjects("greet", new List<Entity> { a }); else Pass(); }),
            ("ask for group travel", () => { if (host) { GroupTravel.ToggleRequest(); Log("group travel requested; together: " + GroupTravel.AllTogether()); } Pass(); }),
            ("walk north", () => Me.Move("north")),
            ("walk north", () => Me.Move("north")),
            ("examine a thing", () => { var o = (Me.Room?.Objects ?? Me.Block.Objects).Where(o => !(o is Door) && o.Type != "exit door").OrderBy(o => o.ID).FirstOrDefault(); if (o != null) Game1.RunCommandWithSubjects("examine", new List<Entity> { o }); else Pass(); }),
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

        static void MapPhase(Game1 game, bool host)
        {
            var p = W.GamePlayerAssociation.ActiveParty;
            int revealed = W.WorldMap.Count(r => r.Explored);
            if (MultiplayerGame.LastApplied != _mapSeen)
            {
                _mapSeen = MultiplayerGame.LastApplied;
                _mapIdle = 0;
                Log($"map: party at ({p.MapCursorX},{p.MapCursorZ}), revealed {revealed} after #{_mapSeen}");
            }
            else
            {
                _mapIdle++;
            }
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
            if (_mapIdle > 60 * 8 && (!host || _mapSteps >= 7))
            {
                Finish(game);
            }
        }

        static bool _passed, _desynced;
        static readonly HashSet<string> _shots = new HashSet<string>();
        static long _doneAt = -1;
        static void Pass() => _passed = true;   // a step that sent nothing (the next one goes straight away)

        static Architect Someone() => (Me.Room?.Architects ?? Me.Block.Architects).Where(a => a != null && a.IsAlive && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a)).OrderBy(a => a.ID).FirstOrDefault();

        static void Play(Game1 game, bool host)
        {
            string st = Game1.GameState;
            switch (st)
            {
                case "choosepreferences":
                case "pickstatpreferences" when LobbyChaos && CreationDrop(host, st):
                    if (st == "choosepreferences" && LobbyChaos && CreationDrop(host, st))
                    {
                        return;
                    }
                    if (st != "choosepreferences")
                    {
                        return;
                    }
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
                case "driftrole":
                    if (DriftSetup.Chosen != null && _frames > 30 && _frames % 10 == 0 && string.IsNullOrEmpty(Game1.StateToSwitchTo))
                    {
                        var role = DriftSetup.Offered[Multiplayer.LocalId % DriftSetup.Offered.Count];
                        Log($"drift: {DriftSetup.Chosen.Name} offers {string.Join(", ", DriftSetup.Offered.Select(r => r.Id))}; I pick {role.Id}");
                        MultiplayerGame.DriftRolePicked(role);
                    }
                    return;
                case "exposition":
                    if (MultiplayerFuzz.On && Multiplayer.Phase == "game")
                    {
                        break; // the fuzzer answers it
                    }
                    if (_frames % 20 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Space);
                    }
                    return;
            }
            // LIGHTREALM_MP_FUZZ
            if (MultiplayerFuzz.On && (Multiplayer.Phase == "game" || !Multiplayer.Active || Multiplayer.HostLost || st == "dead" || st == "deadsave"))
            {
                if (MultiplayerFuzz.Tick(game, host, Log))
                {
                    Finish(game);
                }
                return;
            }
            if (Multiplayer.Phase != "game")
            {
                return;
            }
            if (Multiplayer.HostLost || !Multiplayer.Active)
            {
                Finish(game);
                return;
            }

            // answer anything asked of us
            if (GroupTravel.AskFrom >= 0)
            {
                Log("accepting group travel");
                GroupTravel.Answer(true);
            }
            if (st == "travelmenu")
            {
                MapPhase(game, host);
                return;
            }
            if (_mapSteps >= 7 || (_mapSeen > 0 && !host))
            {
                if (_backInTown++ == 0)
                {
                    Log($"back in town: {st}, me at block {Me?.Block?.ID} in {Me?.Location?.Name}");
                }
                if (_backInTown > 60 * 6)
                {
                    Finish(game);
                }
                return;
            }

            if (DriftTest && D?.Journey != null | _lastJourney != null)
            {
                var js = JourneySummary();
                if (js != _lastJourney)
                {
                    _lastJourney = js;
                    Log($"JOURNEY CHANGE after #{MultiplayerGame.LastApplied}: {js}");
                }
            }
            if (MultiplayerGame.LastApplied != _lastSeen)
            {
                _lastSeen = MultiplayerGame.LastApplied;
                _idle = 0;
            }
            else
            {
                _idle++;
            }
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
                if (_doneAt < 0)
                {
                    _doneAt = MultiplayerGame.LastApplied;
                }
                if (MultiplayerGame.LastApplied - _doneAt < 30 && mine && st == "partyturn" && _frames % 30 == 0 && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Game1.CommandBuilderStage == "none")
                {
                    Game1.RunCommandWithSubjects("reposition", new List<Entity>()); // done: just pass our turns
                }
                if (_idle > 60 * 25)
                {
                    Finish(game);
                }
                return;
            }
            if (!mine)
            {
                return;
            }
            if (!string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                return;
            }
            switch (st)
            {
                case "reaction":
                    if (_frames % 10 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.S);
                    }
                    return;
                case "messagereply":
                    if (_frames % 10 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.M);
                    }
                    return;
                case "trypickup": case "trydrop": case "trytake": case "tryplace":
                    if (_frames % 10 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    return;
                case "partyturn": break;
                default: return;
            }
            if (Game1.CommandBuilderStage != "none" || _frames % 8 != 0)
            {
                return;
            }
            if (_step == 1 && !host && Environment.GetEnvironmentVariable("LIGHTREALM_MP_DESYNC") == "1" && !_desynced)
            {
                _desynced = true;
                W.NextUniqueID += 3;   // pretend this copy drifted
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
            if (W?.GamePlayerAssociation?.ActiveParty == null)
            {
                Done(game, "finished script (the session closed)");
                return;
            }
            var party = W.GamePlayerAssociation.ActiveParty.Architects;
            Log("final: " + string.Join(", ", party.Select(a => $"{a.Name}[{MultiplayerGame.OwnerOf(a)}] block {a.Block?.ID} room {a.Room?.ID}")));
            if (DriftTest)
            {
                Log("final " + DriftSummary());
            }
            Log($"final fingerprint {DeterminismTest.QuickPrint(W)} full {DeterminismTest.WorldHash(W)} after #{MultiplayerGame.LastApplied}");
            // LIGHTREALM_MP_DUMP=1
            if (Environment.GetEnvironmentVariable("LIGHTREALM_MP_DUMP") == "1")
            {
                try { DeterminismTest.Dump(W, (Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "mp") + ".entities.txt"); } catch (Exception ex) { Log("dump failed: " + ex.Message); }
            }
            Done(game, "finished script");
        }
    }
}

namespace Lightrealm
{

    public static class Crumbs
    {
        static readonly string[] _ring = new string[40];
        static int _i;
        public static volatile int Frame;
        public static bool On;
        public static void Mark(string s)
        {
            if (!On)
            {
                return;
            }
            lock (_ring) { _ring[_i++ % _ring.Length] = s; }
        }
        public static string Dump()
        {
            lock (_ring)
            {
                var l = new System.Collections.Generic.List<string>();
                for (int k = 0; k < _ring.Length; k++)
                {
                    var s = _ring[(_i + k) % _ring.Length];
                    if (s != null)
                    {
                        l.Add(s);
                    }
                }
                return string.Join(" > ", l);
            }
        }
    }
}
