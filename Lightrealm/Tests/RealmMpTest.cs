using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms
{
    public static class RealmMpTest
    {
        static bool _host;
        static int _frames, _stuck, _pass, _fail, _phase;
        static string _lastState;
        static readonly StringBuilder _log = new();
        static readonly DateTime _t0 = DateTime.UtcNow;
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "rwmp.txt";
        static string CodePath => Environment.GetEnvironmentVariable("LIGHTREALM_MP_CODE") ?? "rwmpcode.txt";
        static int Expected => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_MP_PLAYERS"), out var n) ? n : 2;
        static int Index => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_MP_INDEX"), out var n) ? n : 0;
        static bool DropTest => Environment.GetEnvironmentVariable("LIGHTREALM_MP_DROP") == "1";
        static bool BadVersion => Environment.GetEnvironmentVariable("LIGHTREALM_MP_BADVERSION") == "1";

        static World W => Game1.GameWorld;
        static Campaign C => W?.Campaign;
        static Architect Me => MultiplayerGame.OwnCharacter();

        static void Log(string s)
        {
            _log.AppendLine($"[{(DateTime.UtcNow - _t0).TotalSeconds,6:0.0}s] {s}");
            try { File.WriteAllText(LogPath, _log.ToString()); } catch { }
        }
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
            Log((ok ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : "  (" + detail + ")"));
        }

        static void Done(Game1 game, string why)
        {
            foreach (var c in Multiplayer.Chat) Log($"chat/notice: {(c.From < 0 ? "" : c.Name + ": ")}{c.Text}");
            if (MultiplayerGame.LastApplyError != null)
            {
                Log("APPLY ERROR: " + MultiplayerGame.LastApplyError);
            }
            Log("desync note: " + (MultiplayerGame.Desync ?? "none") + $"; resyncs sent: {MultiplayerGame.ResyncCount}");
            if (W != null)
            {
                Log($"final fingerprint {DeterminismTest.QuickPrint(W)} after #{MultiplayerGame.LastApplied}");
            }
            Log($"RESULT {_pass} passed, {_fail} failed");
            Log("END: " + why);
            Environment.ExitCode = _fail == 0 && why.StartsWith("finished") ? 0 : 1;
            Multiplayer.Leave();
            game.Exit();
        }

        // deterministic test-only changes
        static void RegisterOps()
        {
            RealmwalkerNet.TestOps["bring boss"] = a =>
            {
                var boss = (Architect)W.EntityLedger[W.Realm.Entities["boss"]];
                var leader = W.GamePlayerAssociation.ActiveParty.Architects.First(x => x.IsAlive && x.Block != null);
                boss.Room?.Architects.Remove(boss);
                boss.Block?.Architects.Remove(boss);
                boss.Room = null; boss.Block = leader.Block; boss.District = leader.District; boss.Location = leader.Location;
                leader.Block.Architects.Add(boss);
                if (!Game1.LoadedArchitects.Contains(boss))
                {
                    Game1.LoadedArchitects.Add(boss);
                }
                boss.TargetArchitect = leader;
                boss.CombatCycles = 5;
                foreach (var p in W.GamePlayerAssociation.ActiveParty.Architects) p.ModifyDistance(boss, -p.PeekDistance(boss));
            };
            RealmwalkerNet.TestOps["finish boss"] = a =>
            {
                var boss = (Architect)W.EntityLedger[W.Realm.Entities["boss"]];
                boss.Energy = -1;
                foreach (var p in W.GamePlayerAssociation.ActiveParty.Architects) p.Energy = p.MaxEnergy;
            };
            RealmwalkerNet.TestOps["knock out"] = a =>
            {
                var who = Entity.EntityGetOrNull<Architect>((int)a.Data["Id"]);
                // long enough for every other player to reach the gateway
                if (who != null)
                {
                    who.UnconsciousCycles = 5000;
                    who.Energy = Math.Max(who.Energy, 5);
                }
            };
            RealmwalkerNet.TestOps["kill"] = a =>
            {
                var who = Entity.EntityGetOrNull<Architect>((int)a.Data["Id"]);
                if (who != null)
                {
                    who.IsAlive = false;
                }
            };
        }

        static void TestOp(string what, int id = 0) => MultiplayerGame.Submit("rwtest", 0, Game1.GameState, new { What = what, Id = id });

        // main
        public static void Tick(Game1 game, bool host)
        {
            _host = host;
            _frames++;
            Crumbs.Frame++;
            if (Game1.GameState != _lastState)
            {
                Log("screen " + Game1.GameState + (Multiplayer.Active ? $" (phase {Multiplayer.Phase})" : ""));
                _lastState = Game1.GameState;
                _stuck = 0;
            }
            if (++_stuck > 60 * 60 * 4)
            {
                Check("progress", false, $"stuck on {Game1.GameState}, stage {_stage}, {Detail()}");
                Done(game, "STUCK on " + Game1.GameState);
                return;
            }
            if (Chaos())
            {
                return;
            }
            try { Step(game); }
            catch (Exception ex) { Check("no exceptions in the test", false, ex.ToString()); Done(game, "EXCEPTION"); }
        }

        // LIGHTREALM_RWMP_CHAOS=1
        static readonly Random _chaosR = new Random(Environment.ProcessId);
        static DateTime _chaosMenuUntil, _chaosHoldUntil, _chaosChatUntil;
        static int _chaosCount;
        static bool Chaos()
        {
            if (Environment.GetEnvironmentVariable("LIGHTREALM_RWMP_CHAOS") != "1" || !Multiplayer.Active)
            {
                return false;
            }
            var now = DateTime.UtcNow;
            string st = Game1.GameState;
            if (UIPreview.HeldKeys.Count > 0 && now > _chaosHoldUntil)
            {
                UIPreview.HeldKeys.Clear();
            }
            if (st == "optionsmenu")
            {
                if (now > _chaosMenuUntil && _frames % 15 == 0)
                {
                    UIPreview.InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.Escape);
                }
                return true;
            }
            if (MultiplayerScreens.ChatOpen)
            {
                if (now > _chaosChatUntil)
                {
                    UIPreview.InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.Escape);
                }
                else if (_frames % 5 == 0)
                {
                    UIPreview.InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.K);
                }
                return true;
            }
            bool acting = TurnActions.LocalCanAct && TurnActions.TurnOwner == Multiplayer.LocalId;
            if (acting || Multiplayer.Phase != "game" || _frames % 13 != 0)
            {
                return false;
            }
            bool transition = MultiplayerGame.PendingCount > 0 || !string.IsNullOrEmpty(Game1.StateToSwitchTo);
            int roll = _chaosR.Next(transition ? 6 : 30);
            switch (roll)
            {
                case 0: UIPreview.InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.Escape); _chaosMenuUntil = now.AddSeconds(0.3 + _chaosR.NextDouble() * 3); break;
                case 1: UIPreview.HeldKeys.Add(Microsoft.Xna.Framework.Input.Keys.Tab); _chaosHoldUntil = now.AddSeconds(0.3 + _chaosR.NextDouble() * 2); break;
                case 2: UIPreview.InjectClick = Game1.Inventory.Hitbox.Center; break;
                case 3: UIPreview.InjectKeys.Add(Microsoft.Xna.Framework.Input.Keys.OemTilde); _chaosChatUntil = now.AddSeconds(0.5 + _chaosR.NextDouble() * 2); break;
                default: return false;
            }
            if (_chaosCount++ % 20 == 0)
            {
                Log($"CHAOS #{_chaosCount} on {st} (roll {roll}{(transition ? ", mid-transition" : "")})");
            }
            return false;
        }

        static string Detail()
        {
            var c = Game1.MostRecentPartyTurnArchitect;
            return $"turn {c?.Name}[{MultiplayerGame.OwnerOf(c)}] cd {c?.CooldownCycles} uncon {c?.UnconsciousCycles} canAct {TurnActions.LocalCanAct} owner {TurnActions.TurnOwner} pending {MultiplayerGame.PendingCount} applied {MultiplayerGame.LastApplied} switch '{Game1.StateToSwitchTo}' builder {Game1.CommandBuilderStage} group {GroupTravel.On}" +
                $" status '{Multiplayer.Status}' connected {Multiplayer.EveryoneConnected} hostLost {Multiplayer.HostLost} caughtUp {MultiplayerGame.CaughtUp} players [{string.Join(",", Multiplayer.Players.Select(p => $"{p.Name}:{(p.Connected ? "c" : "-")}{(p.Dropped ? "d" : "")}"))}]" +
                (MultiplayerGame.PeekPending() is var h && h != null ? $" head {h}: {TurnActions.WhyNot(h)}" : "");
        }

        static void Step(Game1 game)
        {
            if (_phase == 0)
            {
                if (Game1.GameState != "mainscreen")
                {
                    return;
                }
                try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                StressCommon.InstallCrashLogger(LogPath + ".crash.txt", () => $"rwmp {(_host ? "host" : "join" + Index)} stage {_stage} state {Game1.GameState}");
                Crumbs.On = true;
                Realmwalker.SkipAutosaveForTests = false;
                MultiplayerGame.PrintReported = (seq, print) => Log($"PRINT {seq} {print}");
                Multiplayer.HostLostTrace = why => Log("HOST LOST: " + why);
                MultiplayerGame.AfterApply = a => { Log($"applied {a} on '{Game1.GameState}'"); if (a.Kind == "rwstepout") _sawStepOut = true; };
                RegisterOps();
                Multiplayer.LocalName = _host ? "Hosty" : "Joiner" + Index;
                if (_host)
                {
                    try { File.Delete(CodePath); } catch { }
                    var draft = new Campaign { Mode = CampaignMode.Prequeue, Multiplayer = true };
                    foreach (var id in new[] { "test-valley", "test-ridge", "test-valley" })
                    {
                        var e = RealmLibrary.Find(id);
                        if (e == null)
                        {
                            Check("test realm installed: " + id, false);
                            Done(game, "FAIL: no test realms");
                            return;
                        }
                        draft.Realms.Add(CampaignRealm.From(e.Load()));
                    }
                    RealmwalkerNet.HostCampaign(draft);
                    Check("host built realm 1 and opened a lobby", Multiplayer.Active && Multiplayer.IsHost && W?.Realm?.RealmId == "test-valley" && Multiplayer.Settings?.Realm != null,
                        $"realm {W?.Realm?.RealmId}, hash {Multiplayer.Settings?.Hash}");
                    File.WriteAllText(CodePath, Multiplayer.Net.JoinCode);
                    Log("lobby code " + Multiplayer.Net.JoinCode);
                }
                _phase = 1; _frames = 0;
                return;
            }
            if (_phase == 1)
            {
                if (_host)
                {
                    if (_frames % 300 == 0)
                    {
                        Log("lobby: " + string.Join(", ", Multiplayer.Players.Select(p => $"{p.Name}={(p.WorldReady ? "ready" : p.Status)}")));
                    }
                    if (Multiplayer.Players.Count >= Expected && Multiplayer.Players.All(p => p.WorldReady))
                    {
                        Check("every joiner built the same realm world", true, string.Join(", ", Multiplayer.Players.Select(p => p.Name)));
                        Multiplayer.StartGame();
                        _phase = 2; _frames = 0;
                    }
                    else if (_frames > 60 * 60 * 3)
                    {
                        Check("joiners arrive", false);
                        Done(game, "FAIL: lobby");
                    }
                }
                else
                {
                    JoinLobby(game);
                }
                return;
            }
            Play(game);
        }

        static void JoinLobby(Game1 game)
        {
            if (_frames == 1)
            {
                // wait for the code
            }
            if (!Multiplayer.Active && _stage == 0)
            {
                if (!File.Exists(CodePath))
                {
                    return;
                }
                string code;
                try { code = File.ReadAllText(CodePath).Trim(); } catch (IOException) { return; }   // the host is still writing it: next frame
                if (code.Length == 0)
                {
                    return;
                }
                if (BadVersion)
                {
                    Game1.Version = "alpha-old";
                }
                Log("joining " + code + (BadVersion ? " as game version " + Game1.Version : ""));
                Game1.PrepareNewGame();
                MultiplayerScreens.OpenJoin();
                Game1.SwitchState("joingame", true);
                Multiplayer.JoinSession(code);
                _stage = 1;
                return;
            }
            if (BadVersion)
            {
                if (!Multiplayer.Active && Multiplayer.StatusIsError)
                {
                    Check("a joiner on another game version is refused", Multiplayer.Status.Contains("Version mismatch"), Multiplayer.Status);
                    Done(game, "finished (refused as expected)");
                }
                else if (Multiplayer.Me?.WorldReady == true)
                {
                    Check("a joiner on another game version is refused", false, "it got in");
                    Done(game, "FAIL");
                }
                return;
            }
            if (!Multiplayer.Active && Multiplayer.StatusIsError)
            {
                Check("join", false, Multiplayer.Status);
                Done(game, (Lightrealm.Loc.En("companion_run.fail") + " ") + Multiplayer.Status);
                return;
            }
            if ((Game1.GameState == "mplobby" || Game1.GameState == RealmwalkerScreens.Creator) && Multiplayer.Me != null && Multiplayer.Me.WorldReady && _stage == 1)
            {
                Check("joiner built the host's realm from the blueprint it sent", W?.Realm?.RealmId == "test-valley" && DeterminismTest.WorldHash(W) == Multiplayer.Settings.Hash && C != null && C.Realms.Count == 3,
                    $"realm {W?.Realm?.RealmId}, hash {DeterminismTest.WorldHash(W)} vs host {Multiplayer.Settings.Hash}, campaign realms {C?.Realms.Count}");
                Check("joiner cached the received realm", Directory.Exists(Path.Combine(RealmLibrary.DataFolder, "cache", "received")) &&
                    Directory.GetFiles(Path.Combine(RealmLibrary.DataFolder, "cache", "received"), "test-valley-v*.json").Length > 0);
                _stage = 2;
                _phase = 2; _frames = 0;
            }
        }

        // playing
        static int _stage;            // see the stage names in Play
        static bool _locked, _triedDuplicate, _dressed, _readied, _entered, _steppedOut, _reentered, _sawStepOut;
        static string _offType;
        static bool _overChecked;
        static int _endWait;
        static bool _bossBrought, _finishSent, _groupAsked, _dropped, _reconnected, _koSent, _killSent;
        static int _attacks, _passes, _realmNo = 1;
        static DateTime _droppedAt;
        static long _lastApplied = -1; static int _idle;

        static bool MyTurn => TurnActions.LocalCanAct && TurnActions.TurnOwner == Multiplayer.LocalId && Game1.GameState == "partyturn"
                              && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Game1.CommandBuilderStage == "none";
        static void Run(string cmd, params Entity[] subjects) => Game1.RunCommandWithSubjects(cmd, subjects.ToList());
        static Location Gateway => (Location)W.EntityLedger[W.Realm.GatewayLocationId];
        static CampaignCharacter CC(Architect a) => C?.Character(a);
        static IEnumerable<CampaignCharacter> Joiners => C.Characters.Where(x => x.Player != "Hosty");
        static CampaignCharacter Joiner1 => C.Characters.FirstOrDefault(x => x.Player == "Joiner1");

        static CharacterSpec MySpec(bool duplicate) => _host
            ? new CharacterSpec { Name = "Hosty Hero", Race = "luminarch", Sex = "male", WeaponMetal = "copper", WeaponType = "shortsword", Inspirations = new() { "Gain +5 Max Energy." }, BestStat = "Strength", WorstStat = "Focus" }
            : new CharacterSpec
            {
                Name = duplicate ? "hosty hero" : $"Joiner{Index} Hero", Race = Index % 2 == 1 ? "archaix" : "nightfell", Sex = "female", HairId = 1,
                WeaponMetal = "tin", WeaponType = "dagger", Inspirations = new() { "Learn a random skill." },
            };

        static void AnswerPrompts()
        {
            if (GroupTravel.AskFrom >= 0)
            {
                Log("accepting group travel");
                GroupTravel.Answer(true);
            }
            if (!TurnActions.LocalCanAct || TurnActions.TurnOwner != Multiplayer.LocalId || !string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                return;
            }
            switch (Game1.GameState)
            {
                case "reaction":
                    if (_frames % 10 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.S);
                    }
                    break;
                case "messagereply":
                    if (_frames % 10 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.M);
                    }
                    break;
                case "trypickup": case "trydrop": case "trytake": case "tryplace":
                    if (_frames % 10 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    break;
            }
        }

        static void Pass(string why)
        {
            if (_frames % 8 != 0)
            {
                return;
            }
            _passes++;
            if (_passes % 20 == 1)
            {
                Log($"passing a turn ({why})");
            }
            Run("reposition");
        }

        static void TravelTo(Location to)
        {
            if (!_host || Game1.GameState != "travelmenu" || !TurnActions.LocalCanAct)
            {
                return;
            }
            var p = W.GamePlayerAssociation.ActiveParty;
            p.MapCursorX = to.X; p.MapCursorZ = to.Z; p.MapCursorDistrict = 0;
            if (_frames % 30 == 0)
            {
                UIPreview.InjectKeys.Add(Keys.Enter);
            }
        }

        static bool AtLocation(Location l) => Game1.GameState == "partyturn" && Me?.Block != null && Me.Room == null && Me.Location == l;

        static void Play(Game1 game)
        {
            Watch();
            string st = Game1.GameState;
            if (MultiplayerGame.LastApplied != _lastApplied)
            {
                _lastApplied = MultiplayerGame.LastApplied;
                _idle = 0;
            }
            else
            {
                _idle++;
            }
            if (_idle == 60 * 90)
            {
                Log("IDLE 90s: stage " + _stage + " " + Detail());
            }
            if (st == "exposition")
            {
                if (_frames % 15 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Space);
                }
                return;
            }

            // characters and outfit (screens of their own)
            if (st == RealmwalkerScreens.Creator)
            {
                if (_locked || _frames % 20 != 0)
                {
                    return;
                }
                if (!_host && Index == 1 && !_triedDuplicate)
                {
                    // wait until the host has locked in, then try to take its character's name
                    if (!Multiplayer.Players.Any(p => p.Id == 0 && p.PrefsLocked))
                    {
                        return;
                    }
                    _triedDuplicate = true;
                    RealmwalkerNet.LockSpec(MySpec(duplicate: true));
                    Log("tried a duplicate character name");
                    return;
                }
                if (!_host && Index == 1 && RealmwalkerNet.MyLocked && string.IsNullOrEmpty(RealmwalkerNet.LastRefusal))
                {
                    return; // waiting for the verdict
                }
                if (!_host && Index == 1 && _triedDuplicate && !_locked && !string.IsNullOrEmpty(RealmwalkerNet.LastRefusal))
                {
                    Check("a duplicate character name is refused", RealmwalkerNet.LastRefusal.Contains("already named"), RealmwalkerNet.LastRefusal);
                }
                RealmwalkerNet.LockSpec(MySpec(duplicate: false));
                _locked = RealmwalkerNet.MyLocked;
                Log("locked in: " + MySpec(false).Name + " " + RealmwalkerNet.LastRefusal);
                return;
            }
            if (st == RealmwalkerScreens.Outfit)
            {
                var me = Me;
                if (_stage < 3)
                {
                    _stage = 3;
                    var party = W.GamePlayerAssociation.ActiveParty.Architects;
                    Check("everyone's characters were made the same on every copy", party.Count == Expected && C.Characters.Count == Expected
                        && party.All(a => MultiplayerGame.OwnerOf(a) >= 0) && me != null && me.Name == MySpec(false).Name && me.Level == 1,
                        string.Join(", ", party.Select(a => $"{a.Name}->{MultiplayerGame.OwnerOf(a)} L{a.Level} {a.Race.Name}")));
                    Check("my character is mine and vanilla", me != null && me.Race.Name == MySpec(false).Race && me.MainHeldObject?.Type == MySpec(false).WeaponType
                        && (string.IsNullOrEmpty(MySpec(false).BestStat) || (CharacterCreator.GetStat(me, MySpec(false).BestStat) == 7 && CharacterCreator.GetStat(me, MySpec(false).WorstStat) == 1))
                        && me.MainHeldObject?.Materials.FirstOrDefault()?.Name == MySpec(false).WeaponMetal && CC(me)?.Player == Multiplayer.LocalName,
                        $"{me?.Race?.Name} {me?.MainHeldObject?.Materials.FirstOrDefault()?.Name} {me?.MainHeldObject?.Type}, player {CC(me)?.Player}");
                }
                if (me == null || _frames % 20 != 0)
                {
                    return;
                }
                string dye = Game1.Colors[2 + Multiplayer.LocalId];
                if (!_dressed)
                {
                    _dressed = true;
                    _offType = "hood";
                    RealmwalkerNet.Dress(me, "hood", true, "none");        // put something on
                    RealmwalkerNet.Dress(me, "cape", true, dye);           // and something dyed
                    RealmwalkerNet.Dress(me, "hood", false, "none");       // take one off again
                    Log($"dressing: hood on and off, a {dye} cape");
                    return;
                }
                var cape = me.Clothing.FirstOrDefault(o => o.Type == "cape" && o.ClothingVisible);
                if (!_readied && _dressed && cape?.DyedColor == dye && !me.Clothing.Any(o => o.Type == _offType) && me.Clothing.Any(o => o.Type == "undergarment"))
                {
                    Check("outfit changes went through as actions", CharacterCreator.WornCount(me) <= CharacterCreator.MaxClothing, $"{_offType} off, cape {cape.DyedColor}, wearing {CharacterCreator.WornCount(me)}");
                    _readied = true;
                    RealmwalkerNet.Ready();
                }
                return;
            }
            if (Multiplayer.Phase != "game" && st != Realmwalker.StateRealmEnd && st != Realmwalker.StateCampaignOver)
            {
                return;
            }

            if (st == Realmwalker.StateCampaignOver)
            {
                if (!_overChecked)
                {
                    _overChecked = true;
                    Check("the campaign ends on every copy when a character dies", C.Over && C.OverReason.Contains("Hosty Hero"), C.OverReason);
                }
                // the host leaves last
                if (_host && Multiplayer.Players.Any(p => p.Id != Multiplayer.LocalId && p.Connected) && ++_endWait < 60 * 90)
                {
                    return;
                }
                Done(game, "finished script");
                return;
            }

            if (st == Realmwalker.StateRealmEnd)
            {
                RealmEnd();
                return;
            }
            AnswerPrompts();
            if (_stage < 4 && Multiplayer.Phase == "game")
            {
                _stage = 4;
                Check("everyone entered realm 1 at its gateway", Me != null && Me.Location == Gateway && W.Realm.RealmId == "test-valley", $"{Me?.Location?.Name}");
            }
            switch (_realmNo)
            {
                case 1: Realm1(); break;
                case 2: Realm2(game); break;
                case 3: Realm3(); break;
            }
        }

        // realm 1: boss, out, back to the gateway, step in and out, realm ends
        static void Realm1()
        {
            var keep = (Location)W.EntityLedger[W.Realm.Entities["keep"]];
            switch (_stage)
            {
                case 4:   // to the keep
                    TravelTo(keep);
                    if (AtLocation(keep))
                    {
                        _stage = 5;
                        Log("at the keep");
                    }
                    return;
                case 5:   // the fight
                {
                    var boss = (Architect)W.EntityLedger[W.Realm.Entities["boss"]];
                    if (_host && !_bossBrought && TurnActions.AtWaitPoint && TurnActions.LocalCanAct)
                    {
                        _bossBrought = true;
                        TestOp("bring boss");
                        return;
                    }
                    if (!boss.IsAlive)
                    {
                        if (Me.Level == W.Realm.Level + 1 || _idle > 600)
                        {
                            var party = W.GamePlayerAssociation.ActiveParty.Architects;
                            Check("realm 1: the boss is dead and everyone levelled up to 2", party.All(a => a.Level == 2) && C.CurrentRealm.LevelledUp.Count == Expected,
                                string.Join(", ", party.Select(a => $"{a.Name} L{a.Level}")) + "; levelled: " + string.Join(", ", C.CurrentRealm.LevelledUp));
                            _stage = 6;
                        }
                        else if (MyTurn)
                        {
                            Pass("waiting for the level-up");
                        }
                        return;
                    }
                    if (!MyTurn)
                    {
                        return;
                    }
                    if (boss.Block == Me.Block && _attacks < 2 && _frames % 8 == 0)
                    {
                        _attacks++;
                        Log($"attacking the boss ({_attacks})");
                        Run("basic_attack", boss);
                        return;
                    }
                    if (_host && _attacks >= 2 && !_finishSent && _frames % 8 == 0)
                    {
                        _finishSent = true;
                        TestOp("finish boss");
                        return;
                    }
                    Pass("fight");
                    return;
                }
                case 6:   // out of the keep together
                    if (Game1.GameState == "travelmenu")
                    {
                        _stage = 7;
                        Log("on the map");
                        return;
                    }
                    if (AtLocation(Gateway))
                    {
                        _stage = 8;
                        Log("back at the gateway (the journey replayed while catching up)");
                        return;
                    }
                    if (_host && !_groupAsked && MyTurn)
                    {
                        _groupAsked = true;
                        GroupTravel.ToggleRequest();
                        Log("asked for group travel");
                        return;
                    }
                    if (!MyTurn || _frames % 8 != 0)
                    {
                        return;
                    }
                    if (_host && GroupTravel.On)
                    {
                        Me.Move("west");
                        return;
                    }
                    Pass("leaving");
                    return;
                case 7:   // to the gateway
                    TravelTo(Gateway);
                    if (AtLocation(Gateway))
                    {
                        _stage = 8;
                        Log("back at the gateway");
                    }
                    return;
                case 8:   // the gateway
                    Gate1();
                    return;
            }
        }

        static void Gate1()
        {
            if (_host && GroupTravel.On && MyTurn && _frames % 8 == 0)
            {
                GroupTravel.ToggleRequest();
                Log("ending group travel");
                return;
            }
            var mine = CC(Me);
            if (!_host)
            {
                if (!_entered)
                {
                    if (MyTurn && !GroupTravel.On && _frames % 8 == 0)
                    {
                        Check($"joiner {Index}: can enter the gateway", Realmwalker.CanEnterGateway(Me));
                        _entered = true;
                        Run("enter_gateway");
                    }
                    else if (MyTurn && GroupTravel.On)
                    {
                        Pass("group travel still on");
                    }
                    return;
                }
                if (Index == 1 && mine.InGateway && !_steppedOut && _frames % 30 == 0)
                {
                    _steppedOut = true;
                    Check("joiner 1: in the gateway, held (cooldown) and off the map", Me.CooldownCycles > 0 && !(Me.Block?.Architects.Contains(Me) ?? false));
                    RealmwalkerNet.StepOut(Me);
                    Log("stepping back out of the gateway");
                    return;
                }
                if (Index == 1 && _steppedOut && !_reentered && !mine.InGateway && MyTurn && _frames % 8 == 0)
                {
                    Check("joiner 1: stepped back out onto the gateway", Me.Block != null && Me.Block.Architects.Contains(Me));
                    _reentered = true;
                    Run("enter_gateway");
                    return;
                }
                if (MyTurn)
                {
                    Pass("waiting at the gateway");
                }
                return;
            }
            // host: waits until every joiner is in
            bool joinersIn = Joiners.All(x => x.InGateway) && (Expected < 2 || _sawStepOut);
            if (!MyTurn || _frames % 8 != 0)
            {
                return;
            }
            if (joinersIn && !_entered)
            {
                _entered = true;
                Log("host enters the gateway last");
                Run("enter_gateway");
                return;
            }
            Pass("waiting for the joiners to enter the gateway");
        }

        // between realms
        static int _endSeen;
        static bool _heldChecked;
        static void RealmEnd()
        {
            if (!C.BetweenRealms)
            {
                return; // the screen is about to switch to the next realm
            }
            var r = C.CurrentRealm;
            if (_endSeen < _realmNo)
            {
                _endSeen = _realmNo;
                if (_realmNo == 1)
                {
                    Check("realm 1 ended on every copy, completed by everyone", r.State == CampaignRealmState.Completed && C.RealmsCompleted == 1 && C.Characters.All(x => x.State == CampaignCharacterState.Active),
                        $"{r.State}, completed {C.RealmsCompleted}, states {string.Join(",", C.Characters.Select(x => x.State))}");
                }
                if (_realmNo == 2)
                {
                    var j1 = Joiner1;
                    Check("realm 2 ended early (no level-up) and the knocked-out joiner was abandoned", r.State == CampaignRealmState.LeftEarly && (j1 == null || j1.State == CampaignCharacterState.Abandoned),
                        $"{r.State}, joiner1 {j1?.State}");
                }
            }
            if (!_host || !string.IsNullOrEmpty(Game1.StateToSwitchTo) || MultiplayerGame.PendingCount > 0 || _frames % 30 != 0)
            {
                return;
            }
            if (_travelSent == _realmNo)
            {
                return;
            }
            _travelSent = _realmNo;
            var next = C.NextQueued;
            Log($"host continues to {next?.Name}");
            RealmwalkerNet.SubmitTravel(next);
        }
        static int _travelSent;

        static void Arrived(int realm)
        {
            _realmNo = realm;
            _entered = false; _passes = 0;
            var party = W.GamePlayerAssociation.ActiveParty.Architects;
            Check($"realm {realm}: every copy built it and carried the party over", W.Realm.RealmId == C.CurrentRealm.RealmId && C.Current == realm - 1 && Me != null && Me.Location == Gateway
                && MultiplayerGame.OwnerOf(Me) == Multiplayer.LocalId && CC(Me) != null,
                $"realm {W.Realm.RealmId}, current {C.Current}, me {Me?.Name} at {Me?.Location?.Name}, party {string.Join(", ", party.Select(a => $"{a.Name}->{MultiplayerGame.OwnerOf(a)} L{a.Level}"))}");
        }

        // realm 2: drop and rejoin, then abandonment
        static void Realm2(Game1 game)
        {
            switch (_stage)
            {
                case 20:
                    TravelTo(Gateway);
                    if (AtLocation(Gateway))
                    {
                        _stage = 21;
                        Log("in realm 2's gateway location");
                    }
                    else if (Game1.GameState == "partyturn" && Me?.Block != null)
                    {
                        _stage = 21;
                    }
                    return;
                case 21:   // drop test
                    if (!DropTest || Expected < 2)
                    {
                        _stage = 23;
                        return;
                    }
                    if (!_host && Index == 1)
                    {
                        if (!_dropped && Game1.GameState == "partyturn" && _frames % 30 == 0)
                        {
                            _dropped = true; _droppedAt = DateTime.UtcNow;
                            Log("TEST: dropping the connection");
                            Multiplayer.Net.Close();
                            return;
                        }
                        if (_dropped && !_reconnected && (DateTime.UtcNow - _droppedAt).TotalSeconds > 25)
                        {
                            _reconnected = true;
                            Log("TEST: reconnecting");
                            Multiplayer.Reconnect();
                            return;
                        }
                        if (_reconnected && MultiplayerGame.CaughtUp && MultiplayerGame.PendingCount == 0 && CC(Me) != null && !CC(Me).Frozen && Me.UnconsciousCycles == 0 && Multiplayer.Players.All(p => p.Connected))
                        {
                            Check("joiner 1: back in the game and awake after rejoining", true, $"energy {Me.Energy}");
                            _stage = 23;
                        }
                        return;
                    }
                    // the host (and other joiners): the game goes on while joiner 1 is away
                    {
                        var j1 = Joiner1; var a1 = j1 == null ? null : Realmwalker.Get(j1);
                        if (_stage == 21 && j1 != null && j1.Frozen && a1 != null)
                        {
                            // held at 10 every tick, right before the death check
                            if (_passes == 0 && !_heldChecked && (_heldChecked = true))
                            {
                                Check("a dropped player's character is held unconscious at 10 energy and can't die", a1.UnconsciousCycles > 0 && a1.Energy >= 10 && a1.Energy < 11 && a1.IsAlive && Multiplayer.EveryoneConnected,
                                    $"uncon {a1.UnconsciousCycles}, energy {a1.Energy}");
                            }
                            if (MyTurn && _passes < 6)
                            {
                                Pass("playing on while joiner 1 is away");
                                return;
                            }
                            if (_passes >= 6 && _frozenChecked == 0)
                            {
                                _frozenChecked = 1;
                                Check("the game went on without the dropped player (no pause)", MultiplayerGame.LastApplied > 0 && a1.IsAlive && a1.UnconsciousCycles > 0 && a1.Energy >= 10 && a1.Energy < 11,
                                    $"applied {MultiplayerGame.LastApplied}, energy {a1.Energy}");
                            }
                        }
                        if (_frozenChecked == 1 && j1 != null && !j1.Frozen)
                        {
                            Check("rejoining wakes the character", a1 != null && a1.UnconsciousCycles == 0);
                            _stage = 23;
                        }
                        if (MyTurn && _frozenChecked == 1)
                        {
                            Pass("waiting for joiner 1 to come back");
                        }
                    }
                    return;
                case 23:   // abandonment
                {
                    var j1 = Joiner1; var a1 = j1 == null ? null : Realmwalker.Get(j1);
                    if (j1 == null || Expected < 2)
                    {
                        _stage = 24;
                        return;
                    }
                    if (_host && !_koSent && TurnActions.AtWaitPoint && TurnActions.LocalCanAct && _frames % 20 == 0)
                    {
                        _koSent = true;
                        TestOp("knock out", a1.ID);
                        return;
                    }
                    if (a1.UnconsciousCycles > 0 && !j1.Frozen)
                    {
                        Check("an unconscious character can't enter the gateway", !Realmwalker.CanEnterGateway(a1));
                        _stage = 24;
                        return;
                    }
                    if (MyTurn)
                    {
                        Pass("waiting for the knock-out");
                    }
                    return;
                }
                case 24:
                {
                    if (_host)
                    {
                        bool othersIn = Joiners.Where(x => x != Joiner1).All(x => x.InGateway);
                        if (MyTurn && othersIn && !_entered && _frames % 8 == 0)
                        {
                            _entered = true;
                            Run("enter_gateway");
                            Log("host enters; joiner 1 stays behind");
                            return;
                        }
                        if (MyTurn)
                        {
                            Pass("waiting");
                        }
                        return;
                    }
                    if (Index != 1 && !_entered && MyTurn && _frames % 8 == 0)
                    {
                        _entered = true;
                        Run("enter_gateway");
                        return;
                    }
                    if (MyTurn)
                    {
                        Pass("waiting");
                    }
                    return;
                }
            }
        }
        static int _frozenChecked;

        // realm 3: the abandoned character is back; a death ends the campaign
        static void Realm3()
        {
            var j1 = Joiner1;
            if (_stage == 30)
            {
                _stage = 31;
                if (j1 != null)
                {
                    var a1 = Realmwalker.Get(j1);
                    Check("the abandoned character rejoined at the next realm", j1.State == CampaignCharacterState.Active && a1 != null && a1.Location == Gateway
                        && W.GamePlayerAssociation.ActiveParty.Architects.Contains(a1), $"{j1.State}, at {a1?.Location?.Name}");
                }
            }
            if (_host && !_killSent && TurnActions.LocalCanAct && TurnActions.AtWaitPoint && _frames % 30 == 0)
            {
                _killSent = true;
                var me = C.Characters.First(x => x.Player == "Hosty");
                Log("TEST: the host's character dies");
                TestOp("kill", me.EntityId);
            }
        }

        // notices a realm change (every copy, after the rwtravel action)
        public static void AfterTravel()
        {
            if (W?.Realm == null || C == null)
            {
                return;
            }
            int realm = C.Current + 1;
            if (realm <= _realmNo)
            {
                return;
            }
            Arrived(realm);
            _stage = realm == 2 ? 20 : 30;
        }

        public static void Watch()
        {
            if (_phase >= 2 && C != null && Multiplayer.Phase == "game" && C.Current + 1 > _realmNo && !C.BetweenRealms)
            {
                AfterTravel();
            }
        }
    }
}
