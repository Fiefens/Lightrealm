using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    // Debug-only extras for the LIGHTREALM_UIPREVIEW title-screen preview
    public static class UIPreview
    {
        // Set when a debug test wants the back buffer saved (see Game1.EndDraw)
        public static bool ReadyToShoot;
        public static string ShotName;                 // overrides LIGHTREALM_UISHOT for the next shot
        public static bool ExitAfterShot = true;
        public static readonly System.Collections.Generic.List<Microsoft.Xna.Framework.Input.Keys> InjectKeys = new System.Collections.Generic.List<Microsoft.Xna.Framework.Input.Keys>();
        public static Microsoft.Xna.Framework.Point? InjectClick;
        public static Microsoft.Xna.Framework.Point? HoverAt;
        public static readonly System.Collections.Generic.HashSet<Microsoft.Xna.Framework.Input.Keys> HeldKeys = new System.Collections.Generic.HashSet<Microsoft.Xna.Framework.Input.Keys>();
        // Test-only: a right click at this point this frame
        public static Microsoft.Xna.Framework.Point? InjectRightClick;
        static bool _started;
        static int _frames;
        static bool _saveTestDone;
        static int _phase;
        static string _asyncDir;
        static bool _asyncDirExisted, _sawSaveRunning, _sawLoadRunning;
        static System.Diagnostics.Stopwatch _asyncClock;

        static void BecomeAdventurer()
        {
            var w = Game1.GameWorld;
            Architect chosen = null;
            foreach (var a in w.AllHistoricalArchitects)
                if (a.IsAlive && a.Location != null && w.HumanoidRaces.Contains(a.Race))
                {
                    chosen = a;
                    break;
                }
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
            Game1.UpdateTravelButtons();
            Game1.SwitchState("travelmenu", false);
        }
        static string _lastState;

        static string SaveName(World w) =>
            (w.GamePlayerAssociation != null && w.GamePlayerAssociation.ActiveParty != null)
                ? $"Legacy of {w.GamePlayerAssociation.ActiveParty.originalLeader.Name}, leader of {w.GamePlayerAssociation.ActiveParty.Name} in {char.ToLower(w.Name[0]) + w.Name.Substring(1)}"
                : w.Name;

        static void RunSaveLoadTest()
        {
            var log = new System.Text.StringBuilder();
            void L(string m) { log.AppendLine(m); }
            string logPath = System.Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "saveload_test.txt";
            string dir = null;
            bool existedBefore = true;
            try
            {
                var w = Game1.GameWorld;
                dir = System.IO.Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", SaveName(w));
                existedBefore = System.IO.Directory.Exists(dir);
                int ledger = w.EntityLedger.Count, events = w.HistoricalEvents.Count, locs = w.AllLocations.Count, archs = w.AllHistoricalArchitects.Count;
                L($"world {w.Name}: ledger {ledger}, events {events}, locations {locs}, architects {archs}");

                var sw = System.Diagnostics.Stopwatch.StartNew();
                Game1.SaveGame(w, false);
                L($"save: {sw.ElapsedMilliseconds} ms, folder exists: {System.IO.Directory.Exists(dir)}");
                if (System.IO.Directory.Exists(dir))
                {
                    foreach (var f in System.IO.Directory.GetFiles(dir)) L($"  {System.IO.Path.GetFileName(f)}  {new System.IO.FileInfo(f).Length / 1024} KB");
                }

                Game1.GameWorld = null;
                sw.Restart();
                Game1.LoadGame(dir);
                L($"load: {sw.ElapsedMilliseconds} ms, state after load: {Game1.GameState}");
                var w2 = Game1.GameWorld;
                L($"loaded: ledger {w2.EntityLedger.Count}, events {w2.HistoricalEvents.Count}, locations {w2.AllLocations.Count}, architects {w2.AllHistoricalArchitects.Count}");
                L(w2.EntityLedger.Count == ledger && w2.HistoricalEvents.Count == events ? "counts match" : "COUNTS DIFFER");

                // Exercise the loaded world: a few months of simulation plus walking every location's lists.
                sw.Restart();
                for (int i = 0; i < 6; i++) w2.ProgressDays(28, true);
                L($"6 months of simulation on the loaded world: {sw.ElapsedMilliseconds} ms, OK");
                int checkedEntities = 0;
                foreach (var l in w2.AllLocations)
                    foreach (var d in l.Districts)
                        foreach (var a in d.DistrictArchitects) { checkedEntities++; _ = a.Name; }
                L($"walked {checkedEntities} district architects without missing entities");

                sw.Restart();
                Game1.SaveGame(w2, false);
                L($"re-save of loaded world: {sw.ElapsedMilliseconds} ms");
            }
            catch (System.Exception ex)
            {
                L("FAILED: " + ex.GetType().Name + ": " + ex.Message);
                L(ex.StackTrace);
            }
            finally
            {
                try
                {
                    if (!existedBefore && dir != null && System.IO.Directory.Exists(dir))
                    {
                        System.IO.Directory.Delete(dir, true);
                    }
                    if (!existedBefore && dir != null && System.IO.Directory.Exists(dir + "_backup"))
                    {
                        System.IO.Directory.Delete(dir + "_backup", true);
                    }
                }
                catch { }
                System.IO.File.WriteAllText(logPath, log.ToString());
            }
        }
        static System.Diagnostics.Stopwatch _watch;

        public static void AutoTest(Game1 game)
        {
            string test = System.Environment.GetEnvironmentVariable("LIGHTREALM_UITEST");
            if (string.IsNullOrEmpty(test))
            {
                return;
            }

            // LIGHTREALM_UITEST=langshot [LIGHTREALM_LANG=x] LIGHTREALM_UISHOT=out.png
            if (test == "langshot")
            {
                _frames++;
                if (Game1.GameState == "mainscreen" && !_started && _frames > 120)
                {
                    ShotName = System.IO.Path.ChangeExtension(System.Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT"), ".title.png");
                    ExitAfterShot = false;
                    ReadyToShoot = true;
                    _started = true;
                }
                else if (_started && Game1.GameState == "mainscreen" && !ReadyToShoot)
                {
                    ShotName = null;
                    LanguageScreen.Open();
                    Game1.SwitchState(LanguageScreen.State, false);
                    _frames = 0;
                }
                else if (Game1.GameState == LanguageScreen.State && _frames == 90)
                {
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }

            if (test == "worldgen")
            {
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                }
                if (Game1.GameState == "generatehistory")
                {
                    _watch ??= System.Diagnostics.Stopwatch.StartNew();
                    if (_watch.Elapsed.TotalSeconds > 40)
                    {
                        ReadyToShoot = true;
                    }
                }
                return;
            }

            // LIGHTREALM_UITEST=driftshot LIGHTREALM_SHOTDIR=dir
            if (test == "driftshot")
            {
                string dir = System.Environment.GetEnvironmentVariable("LIGHTREALM_SHOTDIR") ?? ".";
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.CurrentlySelectedWorldAge = int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out int age) ? age : 100;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    return;
                }
                if (ReadyToShoot)
                {
                    return;
                }
                if (_phase == 0 && Game1.GameState == "choosegamemode" && Game1.GameWorld != null && ++_frames == 60)
                {
                    ShotName = System.IO.Path.Combine(dir, "drift_modes.png");
                    ExitAfterShot = false;
                    ReadyToShoot = true;
                    _phase = 1;
                    _frames = 0;
                    return;
                }
                if (_phase == 1 && Game1.GameState == "choosegamemode")
                {
                    Game1.GameWorld.GameMode = "chronicle";
                    DriftSetup.Prepare(Game1.GameWorld);
                    Game1.SwitchState("driftrole", false);
                    _phase = 2;
                    return;
                }
                if (_phase == 2 && Game1.GameState == "driftrole" && ++_frames == 60)
                {
                    ShotName = System.IO.Path.Combine(dir, "drift_roles.png");
                    ExitAfterShot = false;
                    ReadyToShoot = true;
                    _phase = 3;
                    _frames = 0;
                    return;
                }
                if (_phase == 3 && Game1.GameState == "driftrole" && DriftSetup.Offered.Count > 0)
                {
                    if (DriftSetup.Begin(DriftSetup.Offered[0]))
                    {
                        Game1.SwitchState("exposition", false);
                    }
                    _phase = 4;
                    return;
                }
                if (_phase == 4 && Game1.GameState == "exposition" && ++_frames == 60)
                {
                    ShotName = System.IO.Path.Combine(dir, "drift_intro.png");
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }

            // LIGHTREALM_UITEST=feedbackshot LIGHTREALM_SHOTDIR=dir
            if (test == "feedbackshot")
            {
                string dir = System.Environment.GetEnvironmentVariable("LIGHTREALM_SHOTDIR") ?? ".";
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.CurrentlySelectedWorldAge = 60;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    return;
                }
                if (ReadyToShoot)
                {
                    return;
                }
                var me = Game1.MostRecentPartyTurnArchitect;
                if (_phase == 0 && Game1.GameState == "choosegamemode" && Game1.GameWorld != null)
                {
                    Game1.GameWorld.GameMode = "chronicle";
                    DriftSetup.Prepare(Game1.GameWorld);
                    Game1.SwitchState("driftrole", false);
                    _phase = 1;
                    return;
                }
                if (_phase == 1 && Game1.GameState == "driftrole" && DriftSetup.Offered.Count > 0)
                {
                    if (DriftSetup.Begin(DriftSetup.Offered[0]))
                    {
                        Game1.SwitchState("exposition", false);
                    }
                    _phase = 2;
                    _frames = 0;
                    return;
                }
                if (_phase == 2 && Game1.GameState == "exposition" && ++_frames == 60)
                {
                    Game1.SwitchState("partyturn", false);
                    _phase = 3;
                    _frames = 0;
                    return;
                }
                if (_phase == 3 && me != null && ++_frames == 60)
                {
                    for (int i = 0; i < 12; i++) PathSuggest.Cast(me, "water bolt");
                    me.SpendableLevels = 1; Game1.InInventory = true; PathScreen.Open = true;
                    _phase = 4; _frames = 0; return;
                }
                if (_phase == 4 && ++_frames == 30)
                {
                    ShotName = System.IO.Path.Combine(dir, "feedback_paths.png");
                    ExitAfterShot = false;
                    ReadyToShoot = true;
                    _phase = 5;
                    _frames = 0;
                    return;
                }
                if (_phase == 5)
                {
                    PathScreen.Open = false; Game1.InInventory = false;
                    foreach (var l in Game1.GameWorld.AllLocations)
                    {
                        if (l != null && System.Math.Abs(l.X - me.Location.X) <= 8 && System.Math.Abs(l.Z - me.Location.Z) <= 8)
                        {
                            l.Explored = true;
                        }
                    }
                    LocationTransfer.LeaveLocation(me.Location, true);
                    _phase = 6; _frames = 0; return;
                }
                if (_phase == 6 && Game1.GameState == "travelmenu" && ++_frames == 90)
                {
                    ShotName = System.IO.Path.Combine(dir, "feedback_map.png");
                    ExitAfterShot = false;
                    ReadyToShoot = true;
                    _phase = 7;
                    _frames = 0;
                    return;
                }
                if (_phase == 7)
                {
                    var log = new FightLog { Died = true, Over = true, MyLevel = me.Level, KillerId = me.ID, KillerLevel = 4, KillerName = "a bandit veteran", KillingBlowPart = "left leg", KillingBlowPartExposure = 40, ThreatTierAtStart = ThreatTier.Risky, PainReliefInReach = 14, KnockedOutByPain = 1, KoCyclesLost = 80 };
                    var rnd = new System.Random(3);
                    for (int i = 0; i < 40; i++)
                    {
                        log.EnergySamples.Add((float)System.Math.Max(0, 1 - i / 40.0 - rnd.NextDouble() * 0.05));
                        log.PainSamples.Add((float)System.Math.Min(1, i / 30.0)); log.KoSamples.Add(i >= 30 && i < 38); log.ReliefSamples.Add(true);
                        if (i % 4 == 1)
                        {
                            log.HitSeconds.Add(i);
                        }
                    }
                    log.Seconds = 40; log.End = Game1.GameWorld.Cycle;
                    FightLog.Logs[me.ID] = log;
                    Recap.Invalidate(); Recap.ShowFight = true;
                    Game1.SwitchState("dead", false);
                    _phase = 8; _frames = 0; return;
                }
                if (_phase == 8 && Game1.GameState == "dead" && ++_frames == 300)
                {
                    ShotName = System.IO.Path.Combine(dir, "feedback_dead.png");
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }

            if (test == "founder")
            {
                // Generate a world and open the Ascendant founder setup screen for a screenshot.
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.CurrentlySelectedWorldAge = 100;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    return;
                }
                if (_started && _phase == 0 && Game1.GameState == "choosegamemode" && Game1.GameWorld != null)
                {
                    _phase = 1;
                    Game1.GameWorld.GameMode = "ascendant";
                    Game1.SwitchState("choosefounderoptions", false);
                    return;
                }
                if (_phase == 1 && Game1.GameState == "choosefounderoptions" && ++_frames == 120)
                {
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }

            if (test == "saveplayer")
            {
                // realistic save
                if (Game1.GameState != _lastState)
                {
                    _lastState = Game1.GameState;
                    System.IO.File.AppendAllText((System.Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "saveload_test.txt") + ".states", Game1.GameState + System.Environment.NewLine);
                }
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.CurrentlySelectedWorldAge = 100;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    return;
                }
                if (_started && _phase == 0 && Game1.GameState == "choosegamemode" && Game1.GameWorld != null)
                {
                    _phase = 1;
                    BecomeAdventurer();
                    return;
                }
                if (_phase == 1 && Game1.GameState == "travelmenu" && ++_frames > 120)
                {
                    _phase = 2;
                    _frames = 0;
                    RunSaveLoadTest();
                    return;
                }
                string logp = System.Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "saveload_test.txt";
                if (_phase == 2 && ++_frames > 180)
                {
                    System.IO.File.AppendAllText(logp, $"loaded game ran 180 frames in state {Game1.GameState} without crashing{System.Environment.NewLine}");
                    // Now save through the real saving screen (background save), like the travel menu does.
                    _phase = 3; _frames = 0;
                    _asyncDir = System.IO.Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", SaveName(Game1.GameWorld));
                    _asyncDirExisted = System.IO.Directory.Exists(_asyncDir);
                    _asyncClock = System.Diagnostics.Stopwatch.StartNew();
                    Game1.StateToSwitchToAfterSave = "travelmenu";
                    Game1.SwitchState("savinggame", true);
                    return;
                }
                if (_phase == 3)
                {
                    if (Game1.GameState == "savinggame" && SaveLoadJob.Running)
                    {
                        _sawSaveRunning = true;
                    }
                    if (Game1.GameState == "savinggame" && SaveLoadJob.Running && SaveLoadJob.BytesDone > 8_000_000
                        && !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT")))
                    {
                        ReadyToShoot = true; // capture the saving screen mid-save
                    }
                    if (Game1.GameState == "travelmenu" && _asyncClock.Elapsed.TotalSeconds > 1)
                    {
                        System.IO.File.AppendAllText(logp, $"background save via saving screen: {_asyncClock.ElapsedMilliseconds} ms, ran in background: {_sawSaveRunning}, error: {Game1.LastSaveError ?? "none"}, folder exists: {System.IO.Directory.Exists(_asyncDir)}{System.Environment.NewLine}");
                        _phase = 4;
                        _asyncClock.Restart();
                        game.SelectedDirectory = _asyncDir;
                        Game1.SwitchState("loadinggame", true);
                    }
                    return;
                }
                if (_phase == 4)
                {
                    if (Game1.GameState == "loadinggame" && SaveLoadJob.Running)
                    {
                        _sawLoadRunning = true;
                    }
                    if ((Game1.GameState == "travelmenu" || Game1.GameState == "loadinggamemenu") && _asyncClock.Elapsed.TotalSeconds > 1)
                    {
                        System.IO.File.AppendAllText(logp, $"background load via loading screen: {_asyncClock.ElapsedMilliseconds} ms, ran in background: {_sawLoadRunning}, ended in {Game1.GameState}, error: {Game1.LoadErrorMessage ?? "none"}, world loaded: {Game1.GameWorld != null}{System.Environment.NewLine}");
                        try
                        {
                            if (!_asyncDirExisted && System.IO.Directory.Exists(_asyncDir))
                            {
                                System.IO.Directory.Delete(_asyncDir, true);
                            }
                        }
                        catch { }
                        game.Exit();
                    }
                    return;
                }
                return;
            }

            if (test == "saveparty")
            {
                // Same round trip
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.CombatSimActive = true;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    return;
                }
                if (_started && !_saveTestDone && Game1.GameState == "partyturn" && Game1.MostRecentPartyTurnArchitect != null && ++_frames > 60)
                {
                    _saveTestDone = true;
                    RunSaveLoadTest();
                    game.Exit();
                }
                return;
            }

            if (test == "saveload")
            {
                if (Game1.GameState != _lastState)
                {
                    _lastState = Game1.GameState;
                    System.IO.File.AppendAllText((System.Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "saveload_test.txt") + ".states", Game1.GameState + System.Environment.NewLine);
                }
                // generates a world
                if (Game1.GameState == "mainscreen" && !_started)
                {
                    _started = true;
                    Game1.CurrentlySelectedWorldAge = 100;
                    Game1.Announcements.Clear();
                    Game1.SwitchState("generatingworld", false);
                    return;
                }
                if (_started && !_saveTestDone && (Game1.GameState == "choosegamemode" || Game1.GameState == "choosepreferences") && Game1.GameWorld != null)
                {
                    _saveTestDone = true;
                    RunSaveLoadTest();
                    game.Exit();
                }
                return;
            }

            if (test == "titleshot")
            {
                // the title screen as it looks after a few seconds (LIGHTREALM_UISHOT names the file)
                if (Game1.GameState == "mainscreen" && ++_frames == 240)
                {
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }
            if (test == "newgameshot")
            {
                // the New Game screen (mode cards, the Custom world settings box)
                if (Game1.GameState == "mainscreen" && ++_frames == 60)
                {
                    Realms.RealmwalkerScreens.OpenNewGame();
                }
                if (Game1.GameState != "mainscreen" && ++_frames == 260)
                {
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }
            if (test == "genshot")
            {
                // the history screen while the world is made
                if (Game1.GameState == "mainscreen" && _frames == 0)
                {
                    _frames = 1;
                    Game1.SeedPrompt = System.Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") ?? "777";
                    Game1.CurrentlySelectedWorldAge = int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var ga) ? ga : 200;
                    Game1.SwitchState("generatingworld", false);
                }
                int shotYear = int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_GENSHOT_YEAR"), out var gy) ? gy : 150;
                if (Game1.GameState == "generatehistory" && Game1.GameWorld != null && Game1.GameWorld.Cycle / 290304000.0 >= shotYear && _frames < 2)
                {
                    _frames = 2;
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }
            if (test == "ascendant")
            {
                AscendantTest(game);
                return;
            }
            if (test == "ascendantstress")
            {
                AscendantStress.Tick(game);
                return;
            }
            if (test == "chroniclestress")
            {
                ChronicleStress.Tick(game);
                return;
            }
            if (test == "unittests" || test == "roundshots")
            {
                UnitTests.Tick(game);
                return;
            }
            if (test == "historyaudit")
            {
                HistoryAudit.Tick(game);
                return;
            }
            if (test == "boatplay")
            {
                BoatPlaytest.Tick(game);
                return;
            }
            if (test == "determinism")
            {
                DeterminismTest.Tick(game);
                return;
            }
            if (test == "questplay")
            {
                Quests.QuestPlayTest.Tick(game);
                return;
            }
            if (test == "companionrun")
            {
                CompanionRun.Tick(game);
                return;
            }
            if (test == "tutorialrun")
            {
                TutorialRun.Tick(game);
                return;
            }
            if (test == "realmcheck")
            {
                Realms.RealmTest.Tick(game);
                return;
            }
            if (test == "campaignrun")
            {
                Realms.CampaignTest.Tick(game);
                return;
            }
            if (test == "rwshots")
            {
                Realms.ScreenTour.Tick(game);
                return;
            }
            if (test == "creatorrun")
            {
                Realms.Creator.CreatorTest.Tick(game);
                return;
            }
            if (test == "servercheck")
            {
                Realms.Server.ServerTest.Tick(game);
                return;
            }
            if (test == "rwmphost" || test == "rwmpjoin")
            {
                Realms.RealmMpTest.Tick(game, test == "rwmphost");
                return;
            }
            if (test == "mphost" || test == "mpjoin")
            {
                MultiplayerTest.Tick(game, test == "mphost");
                return;
            }
            if (test == "structshots" || test == "biomeshots" || test == "roomshots" || test == "actionbarshots")
            {
                StructureShots.BiomeMode = test == "biomeshots";
                StructureShots.RoomMode = test == "roomshots";
                StructureShots.ActionMode = test == "actionbarshots";
                StructureShots.Tick(game);
                StructureShots.AfterTick();
                return;
            }

            if (test == "craft" && Game1.GameState != _lastState)
            {
                _lastState = Game1.GameState;
                System.IO.File.AppendAllText("craft_states.txt", Game1.GameState + " phase=" + Game1.CraftingPhase + System.Environment.NewLine);
            }
            if (test == "title")
            {
                if (Game1.GameState == "mainscreen" && ++_frames == 240)
                {
                    ReadyToShoot = true;
                }
                return;
            }

            if (Game1.GameState == "mainscreen" && !_started)
            {
                _started = true;
                Game1.CombatSimActive = true;
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                return;
            }

            bool shotState = Game1.GameState == "partyturn" || (test == "fight" && Game1.GameState == "dead") || ((test == "gather" || test == "gathermiss" || test == "gatherhit") && Game1.GameState == "gathering") || (test == "craft" && Game1.GameState == "crafting") || (test == "travel" && Game1.GameState == "travelmenu") || (test == "party" && Game1.GameState == "partymanagement") || (test == "summon" && Game1.GameState == "craftingarchitect") || (test == "richtext" && Game1.GameState == "exposition");
            if (!shotState || Game1.MostRecentPartyTurnArchitect == null)
            {
                return;
            }
            _frames++;

            if (_frames == 90)
            {
                var me = Game1.MostRecentPartyTurnArchitect;
                switch (test)
                {
                    case "wheel":
                        InteractionWheel.DebugOpen(me, Rectangle.Empty, new Point(1280, 900));
                        break;
                    case "wheelobj":
                        foreach (var (r, e) in InteractionWheel.SceneHitboxes)
                            if (e is Object)
                            {
                                InteractionWheel.DebugOpen(e, r, r.Center);
                                break;
                            }
                        break;
                    case "strike":
                        CombatView.OpenTargeting(me);
                        break;
                    case "exec":
                        foreach (var (r, e) in InteractionWheel.SceneHitboxes)
                            if (e is Object)
                            {
                                Game1.StartCommandWithSubject("examine", 0, e);
                                break;
                            }
                        break;
                    case "inventory":
                        Game1.InInventory = true;
                        break;
                    case "automation":
                        InjectClick = HudToggles.MenuButton.Center;   // the A button opens the menu
                        break;
                    case "lens":
                        // the Combat Lens with a spread of enemy-affecting abilities
                        me.PathOfStormsLevel = 8; me.PathOfTimeLevel = 6; me.PathOfLightLevel = 4; me.PathOfStarsLevel = 6; me.StormCharge = 40;
                        Game1.DebugForceCombatLens = true;
                        if (int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_LENSSCROLL"), out int lsc))
                        {
                            game.CombatLensScroll = lsc;
                        }
                        break;
                    case "gathermiss":
                    case "gatherhit":
                    case "gather":
                        {
                            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                            int idx = Array.FindIndex(Game1.GameWorld.WorldMap, t => t != null && t.Biome == "forest");
                            if (idx >= 0)
                            {
                                party.MapCursorX = idx % Game1.GameWorld.Length;
                                party.MapCursorZ = idx / Game1.GameWorld.Length;
                            }
                            me.Inventory.Add(new Object(null, "work axe", new EntityList<Material>() { Game1.GameWorld.Stones[0] }, null));
                            Game1.Exposition.Clear();
                            Game1.Exposition.Add(new TextStorage(me.Name + " harvested 3 log.", Color.LightBlue, new EntityList<Entity>()));
                            Game1.SwitchState("gathering", false);
                            GatherScreen.DebugSwing(1, 0.35f);
                            if (test != "gather")
                            {
                                // aim well off the target (miss) or dead on it (perfect), then swing
                                GatherScreen.DebugSwing(1, test == "gathermiss" ? (GatherScreen.DebugTargetCenter > 0.5f ? 0.02f : 0.98f) : GatherScreen.DebugTargetCenter);
                                GatherScreen.DebugStrikeNext = true;
                            }
                        }
                        break;
                    case "richtext":
                        {
                            // LIGHTREALM_UITEST=richtext
                            var no = new EntityList<Entity>();
                            Game1.Exposition.Clear();
                            Game1.Exposition.Add(new TextStorage(Loc.S("location_transfer.you_arrive_at_on_the_outskirts", ("new_location", "Varn"), ("new_district", "Old Wharf")), Color.LightBlue, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.enters_a", ("name", me.Name), ("name2", "the Gilded Spire"), ("type", "shrine")), Color.LightBlue, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_fresh_scent_of_fills_the", ("primary_smells", "pine")), Color.Yellow, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.an_altar_lies_in_the_grand"), Color.Yellow, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_room_is_completely_dark"), Color.Gray, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("game1.approach_the_disturbance_to_explore_further"), Color.Red, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("game1.watch_your_energy_and_bleeding_dictated"), Color.White, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("game1.good_luck"), Color.White, no));
                            Game1.Exposition.Add(new TextStorage(Loc.S("game1.all_members_of_your_party_have"), Color.White, no));
                            Game1.ExpositionParagraphs = false;
                            Game1.SwitchState("exposition", false);
                        }
                        break;
                    case "craft":
                        {
                            for (int k = 0; k < 4; k++) me.Inventory.Add(new Object(null, "bar", new EntityList<Material>() { Game1.GameWorld.Metals[0] }, null));
                            for (int k = 0; k < 2; k++) me.Inventory.Add(new Object(null, "log", new EntityList<Material>() { Game1.GameWorld.Woods[0] }, null));
                            Game1.SwitchState("crafting", false);
                            int ri = Game1.Recipes.FindIndex(r => r.Item2.Contains("metal"));
                            Game1.RecipeIndex = Math.Max(0, ri);
                            Game1.CraftingPhase = "selectingredients";
                            game.IndexesForResources = new System.Collections.Generic.List<int>();
                        }
                        break;
                    case "party":
                        {
                            // two companions, so the screen has people on it
                            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                            foreach (var c in Game1.GameWorld.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a != me && Game1.GameWorld.HumanoidRaces.Contains(a.Race) && !party.Architects.Contains(a)).Take(2).ToList())
                            { c.PopulateSelf(true); party.Architects.Add(c); }
                            Game1.SwitchState("partymanagement", false);
                        }
                        break;
                    case "travel":
                        Game1.UpdateTravelButtons();
                        Game1.SwitchState("travelmenu", false);
                        break;
                    case "paths":
                        Game1.InInventory = true;
                        me.SpendableLevels = 2; me.PathOfHeatLevel = 3; me.PathOfShadowLevel = 1;
                        PathScreen.DebugSelect(4); PathScreen.Open = true;
                        break;
                    case "lore":
                        // Path of Lore's star chart with a draw on offer
                        Game1.InInventory = true;
                        me.SpendableLevels = 1; me.PathOfLoreLevel = 4;
                        me.LoreConstellations.Clear(); me.LoreConstellations.AddRange(new[] { PathLore.Archancient, PathLore.Wyrm });
                        PathLore.Draw(me);
                        PathLore.DebugHover = me.PendingLoreDraw.FirstOrDefault();
                        PathScreen.DebugSelect(System.Array.FindIndex(PathScreen.Paths, p => p.Name == Loc.En("path_screen.lore"))); PathScreen.Open = true;
                        break;

                    case "main":
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_WIELD") is { Length: > 0 } wieldMain)
                        {
                            var ws = wieldMain.Split(',');
                            var mat = new EntityList<Material> { Game1.GameWorld.Metals.FirstOrDefault(m => m.Color is "white" or "lightgray" or "silver" or "yellow") ?? Game1.GameWorld.Metals[0] };
                            me.MainHeldObject = new Object(null, ws[0], mat, null);
                            if (ws.Length > 1)
                            {
                                me.OffHeldObject = new Object(null, ws[1], mat, null);
                            }
                            if (System.Environment.GetEnvironmentVariable("LIGHTREALM_LEFTHAND") == "1")
                            {
                                (me.MainInteractionAppendage, me.OffInteractionAppendage) = (me.OffInteractionAppendage, me.MainInteractionAppendage);
                            }
                        }
                        // LIGHTREALM_MOVE=<direction>,<frames to wait before the shot>
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_MOVE") is { Length: > 0 } mv)
                        {
                            me.Move(mv.Split(',')[0]);
                        }
                        break;
                    case "fight":
                        // Two hostiles at different distances, to check the distance-aware layout and ruler.
                        for (int k = 0; k < 2; k++)
                        {
                            // LIGHTREALM_FIGHTRACE=<part of a race name>
                            var fightRace = System.Environment.GetEnvironmentVariable("LIGHTREALM_FIGHTRACE") is { Length: > 0 } fr
                                ? Game1.GameWorld.Races.Concat(Game1.GameWorld.WildRaces).FirstOrDefault(r => r.Name != null && r.Name.Contains(fr)) : null;
                            var foe = new Architect(null, "male", fightRace ?? Game1.GameWorld.GetRace("luminarch"), 30, "mercenary", new EntityList<Object>(),
                                me.Location, me.District, me.Block, "", 3, false);
                            foe.Name = Game1.GameWorld.GenerateUniqueArchitectName(foe);
                            foe.Block = me.Block;
                            me.Block.Architects.Add(foe);
                            foe.PopulateSelf(true);
                            foe.TargetArchitect = me;
                            me.ModifyDistance(foe, k == 0 ? 6 : 0);
                            Game1.LoadedArchitects.Add(foe);
                        }
                        // LIGHTREALM_FIGHTALLY=<race>
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_FIGHTALLY") is { Length: > 0 } allyRace && Game1.GameWorld.GetRace(allyRace) is Race ar)
                        {
                            var ally = new Architect(null, "male", ar, 30, "mercenary", new EntityList<Object>(), me.Location, me.District, me.Block, "", 3, false);
                            ally.Name = Game1.GameWorld.GenerateUniqueArchitectName(ally);
                            ally.Block = me.Block;
                            if (!me.Block.Architects.Contains(ally))
                            {
                                me.Block.Architects.Add(ally);
                            }
                            ally.PopulateSelf(true);
                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Add(ally);
                            if (!Game1.LoadedArchitects.Contains(ally))
                            {
                                Game1.LoadedArchitects.Add(ally);
                            }
                            foreach (var f in me.Block.Architects.Where(f => f != me && f != ally && f.TargetArchitect == me).ToList()) { ally.PinnedDistance.Add(f); f.TargetArchitect = ally; }
                            me.CooldownCycles = 400; ally.CooldownCycles = 0;
                            Game1.MostRecentPartyTurnArchitect = ally;
                        }
                        // LIGHTREALM_BLIND=1: you're blind (field shows only markers, names are "unknown architect")
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_BLIND") == "1")
                        {
                            me.BlindCycles = 500;
                            me.BlindCause = "Vesperard's water bolt splashing into your eyes";
                        }
                        // LIGHTREALM_STALE=1: plant a stale faction id, to check WorldWatch reports it
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_STALE") == "1")
                        {
                            Game1.GameWorld.AllFactions._entityIds.Add(987654321);
                        }
                        // LIGHTREALM_FX=<effect>[,<frames before the shot>]
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_FX") is { Length: > 0 } fx)
                        {
                            var others = Game1.LoadedArchitects.Where(x => x != me && x.Block == me.Block).ToList();
                            // LIGHTREALM_FX_FROMFOE=1: the first opponent does it to you (a construct's power, say)
                            if (System.Environment.GetEnvironmentVariable("LIGHTREALM_FX_FROMFOE") == "1" && others.Count > 0)
                            {
                                Fx.DiamondFx.Test(fx.Split(',')[0], others[0], new System.Collections.Generic.List<Architect> { me });
                            }
                            else
                            {
                                Fx.DiamondFx.Test(fx.Split(',')[0], me, others);
                            }
                        }
                        // LIGHTREALM_BOUND=1: the opponents are tied up (the chains overlay)
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_BOUND") == "1")
                        {
                            foreach (var o in Game1.LoadedArchitects.Where(x => x != me && x.Block == me.Block).ToList()) o.Bound = true;
                        }
                        // LIGHTREALM_ANIM=<id>
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_ANIM") is { Length: > 0 } anim)
                        {
                            foreach (var o in Game1.LoadedArchitects.Where(x => x != me && x.Block == me.Block).ToList()) o.Animate(anim);
                        }
                        break;
                    case "pathhud":
                        // path rework P8
                        me.PathOfStormsLevel = 6; me.StormCharge = 110;
                        me.PathOfSoulLevel = 4; me.HarvestedSouls = 2;
                        me.PathOfTimeLevel = 4; me.TimeMarkCycle = Game1.GameWorld.Cycle;
                        me.PathOfVoidLevel = 2; PathVoid.Give(me);
                        me.PathOfIllusionsLevel = 4; me.Energy = me.MaxEnergy; PathIllusions.Mirror(me);
                        break;
                    case "fractalview":
                        // the "you are in the fractal realm" overlay (Fractal.cs), returning in 30 s
                        me.FractalCycles = 300;
                        break;
                    case "phasegui":
                        // ethereality "phase"
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_PHASE_INSIDE") == "1" && me.Room == null
                            && me.Block?.Structures?.SelectMany(s => s.Rooms).FirstOrDefault() is Room pr)
                        {
                            me.Enter(pr, true);
                        }
                        me.PathOfEtherealityLevel = 4; me.PhaseChoicePending = true;
                        break;
                    case "frozen":
                        // Time "stop" seen by someone it froze
                        if (me.Room != null)
                        {
                            me.Room.FrozenUntilCycle = Game1.GameWorld.Cycle + 10000;
                            me.Room.FreezeExemptId = -1;
                        }
                        else
                        {
                            me.Block.FrozenUntilCycle = Game1.GameWorld.Cycle + 10000;
                            me.Block.FreezeExemptId = -1;
                        }
                        break;
                    case "illusion":
                        // Path of Illusions "mirror"
                        me.PathOfIllusionsLevel = 4; me.Energy = me.MaxEnergy;
                        for (int k = 0; k < (int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_ILLUSION_N"), out int nIll) ? nIll : 1); k++) PathIllusions.Mirror(me);
                        break;
                    case "reforge":
                        {
                            // Path of Forge "reforge"
                            me.PathOfForgeLevel = 8; me.Energy = me.MaxEnergy;
                            var w = Game1.GameWorld;
                            var mat = new EntityList<Material> { w.Metals.FirstOrDefault(m => m.Color is "white" or "lightgray" or "silver") ?? w.Metals[0] };
                            Object Make(string type, params (bool trig, string cond, string buff, int p1, int p2)[] imbs)
                            {
                                var o = new Object(null, type, mat, me);
                                o.Imbuements.Clear();
                                foreach (var i in imbs) o.Imbuements.Add(new Imbuement(i.trig, i.cond, i.buff, i.p1, i.p2, o) { IsActive = true });
                                return o;
                            }
                            var sword = Make("longsword", (false, "always", "+attack", 0, 6), (true, "strike:burning", "ignite", 3, 0));
                            sword.ItemLevel = 3; sword.BlessedById = me.ID; sword.BlessedByName = me.Name;
                            me.MainHeldObject = sword;
                            me.Inventory.Add(Make("helmet", (false, "always", "+bashpierce", 0, 5), (true, "onparry", "barrier", 0, 0), (false, "always", "+regen", 0, 2)));
                            me.Inventory.Add(Make("mace", (true, "onattack", "projectile", 0, 0)));
                            me.Inventory.Add(Make("amulet", (false, "always", "+dodge", 0, 4), (false, "always", "+stealth", 0, 1), (true, "strike:bleeding", "+strike", 20, 0), (false, "always", "+shield", 0, 7), (true, "ondamage", "dismiss", 0, 0)));
                            me.Inventory.Add(Make("shortsword"));
                            for (int k = 0; k < 60; k++) me.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { w.Vitalium }, null));
                            ReforgeScreen.Open(me);
                        }
                        break;
                    case "creaturematrix":
                        // body plans x colours, beasts and constructs
                        CreatureMatrix.Draw(game, System.Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT"));
                        game.Exit();
                        break;
                    case "creatures":
                        // every non-humanoid race drawn by CreatureArt, on one sheet
                        CreatureArt.DumpSheet(game.GraphicsDevice, Game1.GameWorld, System.Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT"));
                        game.Exit();
                        break;
                    case "summon":
                        // the Summon Architect screen
                        Game1.CombatLocation ??= me.Location; Game1.CombatDistrict ??= me.District;
                        SummonScreen.Open();
                        if (int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_SUMMON_PAGE"), out int sp))
                        {
                            SummonScreen.DebugPage(sp);
                        }
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_SUMMON_RACEEND") == "1")
                        {
                            SummonScreen.DebugRacesToEnd();
                        }
                        break;
                    case "tutorial":
                        // the tutorial's camp in this world (LIGHTREALM_TUTGOAL = the thing being done)
                        Tutorial.Start();
                        Tutorial.TestPick(System.Environment.GetEnvironmentVariable("LIGHTREALM_TUTGOAL") ?? "arm");
                        break;
                    case "carry":
                        {
                            // the party member carries a knocked-out NPC (field draw: lying across their arms, eyes shut);
                            // LIGHTREALM_CARRYLIFT tunes the height
                            var held = new Architect("", "female", me.Race, 30, "mercenary", new EntityList<Object>(), me.Location, me.District, me.Block, "", 2, false);
                            held.Room?.Architects.Remove(held); held.Block?.Architects.Remove(held);
                            held.UnconsciousCycles = 99999; held.OnGround = true;
                            if (!Game1.LoadedArchitects.Contains(held))
                            {
                                Game1.LoadedArchitects.Add(held);
                            }
                            me.MainHeldObject = null; me.OffHeldObject = null;
                            me.CarryingEntity = held;
                        }
                        break;
                    case "engage":
                        CombatView.DebugForceEngaged = true;
                        // LIGHTREALM_WIELD=<main type>[,<off type>]
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_WIELD") is { Length: > 0 } wield)
                        {
                            var ws = wield.Split(',');
                            var mat = new EntityList<Material> { Game1.GameWorld.Metals.FirstOrDefault(m => m.Color is "white" or "lightgray" or "silver" or "yellow") ?? Game1.GameWorld.Metals[0] };
                            me.MainHeldObject = new Object(null, ws[0], mat, null);
                            if (ws.Length > 1)
                            {
                                me.OffHeldObject = new Object(null, ws[1], mat, null);
                            }
                            if (System.Environment.GetEnvironmentVariable("LIGHTREALM_LEFTHAND") == "1")
                            {
                                (me.MainInteractionAppendage, me.OffInteractionAppendage) = (me.OffInteractionAppendage, me.MainInteractionAppendage);
                            }
                        }
                        // LIGHTREALM_RIGANIM=<id>[,<frames to wait before the shot>]
                        if (System.Environment.GetEnvironmentVariable("LIGHTREALM_RIGANIM") is { Length: > 0 } rigAnim)
                        {
                            Rig.RigPlayer.Enqueue(me, rigAnim.Split(',')[0], 0);
                        }
                        break;
                }
            }
            if (test == "automation" && _frames == 100)
            {
                InjectClick = Game1.AutoHealBox.Center;   // tick auto heal
            }
            if (test == "fade")
            {
                // two shots of the same scene: one before a forced fade, one a few frames into it
                string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(System.Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT")));
                if (_frames == 150)
                {
                    ShotName = System.IO.Path.Combine(dir, "fade_before.png");
                    ExitAfterShot = false;
                    ReadyToShoot = true;
                }
                if (_frames == 160)
                {
                    SceneFade.DebugForceFade();
                }
                if (_frames == 172)
                {
                    ShotName = System.IO.Path.Combine(dir, "fade_mid.png");
                    ExitAfterShot = true;
                    ReadyToShoot = true;
                }
                return;
            }
            if (_frames == 199 && (test == "gathermiss" || test == "gatherhit"))
            {
                var me2 = Game1.MostRecentPartyTurnArchitect;
                var lines = Game1.Exposition.Select(t => t.Data).ToList();
                lines.Add("axes left: " + me2.Inventory.Count(o => o.Type == "work axe") + ", logs: " + me2.Inventory.Count(o => o.Type == "log"));
                System.IO.File.WriteAllLines(test + "_log.txt", lines);
            }
            // LIGHTREALM_DIE=1
            if (test == "fight" && System.Environment.GetEnvironmentVariable("LIGHTREALM_DIE") == "1" && _frames == 110)
            {
                var dead = Game1.MostRecentPartyTurnArchitect;
                dead.IsAlive = false;
                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(dead);
                Game1.GameState = "dead";
            }
            // LIGHTREALM_BUBBLES=1
            if (System.Environment.GetEnvironmentVariable("LIGHTREALM_BUBBLES") == "1" && Game1.MostRecentPartyTurnArchitect is Architect bme)
            {
                if (_frames == 150)
                {
                    Architect.CommentAlways = true;
                    if (bme.Personalities.Count == 0)
                    {
                        bme.Personalities.Add("optimist");
                    }
                    bme.TryComment("dodge", 100);
                    Architect.CommentAlways = false;
                }
                var others = InteractionWheel.LastSceneHitboxes.Select(t => t.Item2).OfType<Architect>().Where(a => a != bme).Distinct().Take(2).ToList();
                if (_frames == 165 && others.Count > 0)
                {
                    SpeechBubbles.Say(others[0], "Did you see that? They moved like the wind itself.");
                }
                if (_frames == 172)
                {
                    SpeechBubbles.Say(bme, "Just luck, honestly.");
                }
                if (_frames == 180 && others.Count > 1)
                {
                    SpeechBubbles.Say(others[1], "Luck runs out.");
                }
            }
            int shotFrame = 200;
            if (test == "fight" && System.Environment.GetEnvironmentVariable("LIGHTREALM_DIE") == "1")
            {
                shotFrame = 110 + (int.TryParse(System.Environment.GetEnvironmentVariable("LIGHTREALM_DIE_SHOT"), out int ds) ? ds : 30);
            }
            if (test == "engage" && System.Environment.GetEnvironmentVariable("LIGHTREALM_RIGANIM") is { Length: > 0 } ra && ra.Contains(',') && int.TryParse(ra.Split(',')[1], out int wait))
            {
                shotFrame = 90 + wait;
            }
            if (test == "fight" && System.Environment.GetEnvironmentVariable("LIGHTREALM_FX") is { Length: > 0 } fa && fa.Contains(',') && int.TryParse(fa.Split(',')[1], out int fwait))
            {
                shotFrame = 90 + fwait;
            }
            // reforge: a real copy just before the shot (the stream of motes and the stamp in the shot)
            if (test == "reforge" && _frames == 188 && ReforgeScreen.Columns() is var rc
                && rc.FirstOrDefault(o => o.Imbuements.Count < 3) is Object rdst && rc.FirstOrDefault(o => o != rdst && o.Imbuements.Count >= 2) is Object rsrc)
            {
                ReforgeScreen.DebugDrag(rsrc, 0, rdst, copy: true);
            }
            if (test == "main" && System.Environment.GetEnvironmentVariable("LIGHTREALM_MOVE") is { Length: > 0 } mva && mva.Contains(',') && int.TryParse(mva.Split(',')[1], out int mwait))
            {
                shotFrame = 90 + mwait;
            }
            if (_frames == shotFrame)
            {
                ReadyToShoot = true;
            }
        }

        // ascendant GUI test
        static void ALog(string s)
            => System.IO.File.AppendAllText(System.Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "ascendant_test.txt", s + System.Environment.NewLine);

        static void Shot(string suffix, bool exit)
        {
            string baseShot = System.Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT");
            if (string.IsNullOrEmpty(baseShot))
            {
                return;
            }
            ShotName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(baseShot), System.IO.Path.GetFileNameWithoutExtension(baseShot) + "_" + suffix + ".png");
            ExitAfterShot = exit;
            ReadyToShoot = true;
        }

        static Region _clickTarget;
        static void AscendantTest(Game1 game)
        {
            var w = Game1.GameWorld;
            if (Game1.GameState == "mainscreen" && !_started)
            {
                _started = true;
                Game1.CurrentlySelectedWorldAge = 60;
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                return;
            }
            if (_phase == 0 && Game1.GameState == "choosegamemode" && w != null)
            {
                _phase = 1;
                w.GameMode = "ascendant";
                var civ = w.Civilizations.FirstOrDefault(c => c.Alpha != null && w.HumanoidRaces.Contains(c.PrimaryInhabitantRace));
                Game1.CurrentlySelectingRace = civ != null ? w.Races.IndexOf(civ.PrimaryInhabitantRace) : 1;
                Game1.CurrentlySelectingStarterValue = 1;
                Game1.SwitchState("choosefounderoptions", false);
                ALog("world generated; starting ascendant as " + (civ?.Name ?? "?"));
                return;
            }
            if (_phase == 1)
            {
                if (Game1.GameState == "choosefounderoptions" && ++_frames % 20 == 0)
                {
                    InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.Enter);
                }
                if (Game1.GameState == "ascendant")
                {
                    _phase = 2;
                    _frames = 0;
                    ALog("entered ascendant; parties " + w.GamePlayerAssociation.Parties.Count + ", associates " + w.GamePlayerAssociation.Associates.Count);
                }
                if (Game1.GameState == "associationcollapse")
                {
                    ALog("collapsed immediately: " + Game1.AssocCollapseReason);
                    Shot("collapse", true);
                }
                return;
            }
            if (Game1.GameState != "ascendant")
            {
                if (_phase == 11 && Game1.GameState == "associationcollapse" && ++_frames > 0)
                {
                    ALog("ended: state " + Game1.GameState + ", reason " + Game1.AssocCollapseReason);
                    _phase = 12;
                    _frames = 0;
                    return;
                }
                if (_phase == 12 && ++_frames == 40)
                {
                    ALog("done");
                    Shot("ended", true);
                    return;
                }
                if (_phase >= 2 && _phase < 11 && ++_frames > 900)
                {
                    ALog("left ascendant: " + Game1.GameState);
                    Shot("left", true);
                }
                return;
            }
            if (_phase == 11 && ++_frames > 1000)
            {
                ALog("STILL IN ASCENDANT after everyone died");
                Shot("notended", true);
                return;
            }

            var a = w.GamePlayerAssociation;
            _frames++;
            if (_phase == 2 && _frames == 90)
            {
                Shot("start", false);
                _phase = 3;
                return;
            }
            if (_phase == 3 && _frames == 120)
            {
                try
                {
                    var p = a.Parties[0];
                    var home = p.Leader.Location ?? w.Civilizations.First().Capitol;
                    ALog($"squad {p.Name} at {home?.Name}; wealth {AscendantOps.Wealth()} ({AscendantOps.Fragments()} f, {AscendantOps.Prisms()} p), upkeep {AscendantOps.UpkeepPerDay()}/day");

                    Region spot = null; double best = double.MaxValue;
                    foreach (var r in w.WorldMap)
                        if (AscendantOps.CannotFound(p, r) == null)
                        {
                            double d = Math.Pow(r.X - home.Region.X, 2) + Math.Pow(r.Z - home.Region.Z, 2);
                            if (d < best && d > 4)
                            {
                                best = d;
                                spot = r;
                            }
                        }
                    var nl = AscendantOps.Found(p, spot);
                    ALog(nl != null ? $"FOUND ok: {nl.Name} at {spot.X},{spot.Z}; governed by {nl.Government?.Name}; controls={AscendantOps.Controls(nl)}; wealth now {AscendantOps.Wealth()}" : "FOUND failed");

                    int before = nl.AllStructures.Count;
                    var s = AscendantOps.Build(nl, nl.Districts[0], "tavern", 60);
                    var s2 = AscendantOps.Build(nl, nl.Districts[0], "house", 20);
                    ALog($"BUILD: {(s != null ? s.Name + " (" + s.Type + ")" : "null")}, {(s2 != null ? s2.Name : "null")}; structures {before} -> {nl.AllStructures.Count}; in capital: {AscendantOps.CannotBuild(home, home.Districts[0], 20) ?? "allowed"}");

                    int pc = a.Parties.Count;
                    var pick = p.Architects.Take(2).ToList();
                    var band = AscendantOps.Band(pick, null);
                    ALog($"BAND: {band?.Name} with {band?.Architects.Count}; parties {pc} -> {a.Parties.Count}; original now {p.Architects.Count}");
                    bool dis = AscendantOps.Disband(band, p);
                    ALog($"DISBAND: {dis}; parties now {a.Parties.Count}; original now {p.Architects.Count}");

                    var mine = AscendantOps.PlayerCivilization();
                    var foe = w.Civilizations.FirstOrDefault(c => c != mine && c.Capitol != null);
                    int wars = w.Wars.Count;
                    AscendantOps.DeclareWar(foe);
                    ALog($"WAR: on {foe?.Name}; atWar={AscendantOps.AtWarWith(foe)}; enemies {a.Enemies.Count}; world wars {wars} -> {w.Wars.Count}; capital is enemy location: {AscendantOps.IsEnemyLocation(foe?.Capitol)}");

                    int f0 = AscendantOps.Wealth();
                    AscendantOps.SkipDays(7);
                    ALog($"SKIP 7 days: wealth {f0} -> {AscendantOps.Wealth()}, debt {a.AscendantInstability}; new settlement still exists: {w.AllLocations.Contains(nl)}, structures {nl.AllStructures.Count}");
                    a.AscendantInstability += 30;
                    int pr0 = AscendantOps.Prisms();
                    a.Resources.Add(new Object(null, "prism", new EntityList<Material>() { w.Vitalium }, null));
                    int paid = AscendantOps.PayDebt();
                    ALog($"PAYDEBT: paid {paid}, debt now {a.AscendantInstability}, prisms {pr0}+1 -> {AscendantOps.Prisms()}, fragments {AscendantOps.Fragments()}");

                    foreach (var f in a.Resources.Where(o => o.Type == "fragment").ToList()) a.Resources.Remove(f);
                    foreach (var arch in a.Associates) foreach (var f in arch.Inventory.Where(o => o.Type == "fragment").ToList()) arch.Inventory.Remove(f);
                    a.Resources.Add(new Object(null, "prism", new EntityList<Material>() { w.Vitalium }, null));
                    a.AscendantInstability = 12;
                    int pp = AscendantOps.PayDebt();
                    ALog($"PRISM-ONLY PAY: paid {pp}, debt {a.AscendantInstability}, change fragments {AscendantOps.Fragments()}");
                    for (int i = 0; i < 300; i++) a.Resources.Add(AscendantOps.NewFragment());

                    // Recruiting and taking over in your own capital must never turn on your own people.
                    var cap = AscendantOps.PlayerCivilization()?.Capitol;
                    var alpha = AscendantOps.PlayerCivilization()?.Alpha;
                    if (cap != null)
                    {
                        int assocBefore = a.Associates.Count;
                        WorldActionInitiator.InitiateAction(w, "recruitment", p, new EntityList<Entity> { cap, cap.Districts[0] }, false);
                        WorldActionInitiator.InitiateAction(w, "takeover", p, new EntityList<Entity> { cap, cap.Districts[0] }, false);
                        AscendantOps.Tidy();
                        bool dupes = a.Parties.Any(pp => pp.Architects.Count != pp.Architects.Distinct().Count()) || a.Associates.Count != a.Associates.Distinct().Count();
                        ALog($"OWN CAPITAL: alpha alive={alpha?.IsAlive}; associates {assocBefore} -> {a.Associates.Count}; duplicates={dupes}; alpha recruited twice={a.Parties.Sum(pp => pp.Architects.Count(x => x == alpha)) > 1}");
                    }

                    AscendantView.DebugSelect(nl.Region, "Tile");
                }
                catch (Exception ex) { ALog("EXCEPTION " + ex); }
                return;
            }
            if (_phase == 3 && _frames == 200)
            {
                Shot("tile", false);
                _phase = 4;
                return;
            }
            if (_phase == 4 && _frames == 230)
            {
                AscendantView.DebugSelect(null, "Squads");
                return;
            }
            if (_phase == 4 && _frames == 290)
            {
                Shot("squads", false);
                _phase = 5;
                return;
            }
            if (_phase == 5 && _frames == 320)
            {
                AscendantView.DebugItems(a.Associates.FirstOrDefault());
                return;
            }
            if (_phase == 5 && _frames == 380)
            {
                Shot("treasury", false);
                _phase = 6;
                return;
            }
            if (_phase == 6 && _frames == 410)
            {
                AscendantView.DebugSelect(null, "Act");
                return;
            }
            if (_phase == 6 && _frames == 470)
            {
                Shot("act", false);
                _phase = 7;
                return;
            }
            if (_phase == 7 && _frames == 500)
            {
                AscendantView.DebugSelect(null, "War");
                return;
            }
            if (_phase == 7 && _frames == 560)
            {
                Shot("war", false);
                _phase = 8;
                return;
            }
            if (_phase == 8 && _frames == 590)
            {
                AscendantView.DebugClickTab("Squads");
                return;
            }
            if (_phase == 8 && _frames == 650)
            {
                ALog("clicked Squads tab -> tab is now " + AscendantView.DebugTab);
                _phase = 9;
                return;
            }
            if (_phase == 9 && _frames == 680)
            {
                game.ZoomOnMap = true;
                return;
            }
            if (_phase == 9 && _frames == 700)
            {
                var cap = AscendantOps.PlayerCivilization()?.Capitol;
                ALog($"capital {cap?.Name}: controls={AscendantOps.Controls(cap)}; build there: {AscendantOps.CannotBuild(cap, cap?.Districts[0], 20) ?? "allowed"}");
                if (cap != null)
                {
                    _clickTarget = cap.Region;
                    AscendantView.DebugClickTile(game, cap.Region);
                }
                return;
            }
            if (_phase == 9 && _frames == 730)
            {
                ALog($"map click on {_clickTarget?.X},{_clickTarget?.Z} -> selected {AscendantView.DebugSelected}");
                AscendantView.DebugSelect(null, "Tile");
                return;
            }
            if (_phase == 9 && _frames == 790)
            {
                Shot("wholemap", false);
                _phase = 10;
                return;
            }
            if (_phase == 10 && _frames == 820)
            {
                // A dead associate's items panel must not crash
                var victim = a.Associates.FirstOrDefault();
                AscendantView.DebugItems(victim);
                foreach (var x in a.Associates) x.IsAlive = false;
                ALog("killed every associate; waiting for the association to end");
                _phase = 11;
                return;
            }
        }


        public static void Draw(SpriteBatch sb, Game1 game)
        {
            var log = UILayouts.PanelRect(UILayouts.Main, "log", new Rectangle(0, 0, 2560, 1440));
            var samples = new (string, Color)[]
            {
                ("You put on the iron helmet.", Color.Green), ("That person is not nearby.", Color.Yellow),
                ("The attack is a swift leg sweep!", Color.Red), ("The rat is no longer reinforced!", Color.Orange),
                ("...but nothing happens.", Color.Purple), ("You hear something appear.", Color.Magenta),
                ("You arrive at Deempopywitness.", Color.LightBlue), ("A photonexus appears!", Color.Cyan),
                ("Your deity offers you a barrier!", Color.Goldenrod), ("Thank you. I appreciate this.", Color.Pink),
                ("You power off the device.", Color.Gray), ("Charisma increased by 1.", Color.White),
            };
            float y = log.Y + 60;
            foreach (var (t, c) in samples)
            {
                sb.DrawString(UITheme.Small, t, new Vector2(log.X + 24, y), UITheme.MapTextColor(c));
                y += 26;
            }
            var sentients = UILayouts.PanelRect(UILayouts.Main, "sentients", new Rectangle(0, 0, 2560, 1440));
            UITheme.EmptyNote(sb, sentients, "No one else is here.");
        }
    }
}
