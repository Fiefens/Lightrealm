using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Lightrealm.Net;

namespace Lightrealm
{
    public static class MultiplayerFuzz
    {
        public static bool On => Environment.GetEnvironmentVariable("LIGHTREALM_MP_FUZZ") is { Length: > 0 };
        static int Turns => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_MP_FUZZ"), out var n) ? n : 200;
        static bool Drops => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_DROPS") == "1";
        static int Seed => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_SEED"), out var s) ? s : 1;
        static int _reactLogs;
        static bool _scaleLogged;
        static int _enemyLogs;
        static int HostQuitAt => int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_HOSTQUIT"), out var n) ? n : 0;
        static DateTime _hostGoneAt;
        static int _titleFrames;
        static bool Disturb => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_DISTURB") == "1" || (Journey && !JourneyHome);
        static bool JourneyHome => Journey && _mapSteps > 150;
        static int _mapSteps;
        static bool Journey => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_JOURNEY") == "1";
        static int _journeyCrashes;
        static DateTime _journeyNext;
        // chaos: niche timings and screens (LIGHTREALM_FUZZ_CHAOS=1)
        static bool ChaosOn => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_CHAOS") == "1";
        static DateTime _menuUntil, _holdUntil, _chatUntil, _escapeCooldown;
        static int _wheelFollow;
        static string _subScreen;

        static bool Chaos(string st, bool host, bool mine)
        {
            var now = DateTime.UtcNow;
            // a held Tab ends
            if (UIPreview.HeldKeys.Count > 0 && now > _holdUntil)
            {
                UIPreview.HeldKeys.Clear();
                Count("chaos release held keys");
            }
            // the options menu: linger, poke its buttons, leave
            if (st == "optionsmenu")
            {
                if (now < _menuUntil)
                {
                    if (_frames % 20 == 0)
                    {
                        var b = new[] { Game1.FlashEffects, Game1.MaxAutosaveAgeButton, Game1.MusicSlider, Game1.SoundSlider }[_r.Next(4)];
                        if (b != null)
                        {
                            UIPreview.InjectClick = b.Hitbox.Center;
                            Count("chaos options button");
                        }
                    }
                    return true;
                }
                if (_frames % 15 == 0)
                {
                    UIPreview.InjectKeys.Add(_r.Next(2) == 0 ? Keys.Escape : Keys.Escape);
                    Count("chaos leave options");
                }
                return true;
            }
            if (!PlayScreens.Contains(st))
            {
                return false;
            }
            // chat typing in progress
            if (MultiplayerScreens.ChatOpen)
            {
                if (now > _chatUntil)
                {
                    UIPreview.InjectKeys.Add(_r.Next(2) == 0 ? Keys.Enter : Keys.Escape);
                    Count("chaos chat close");
                    return true;
                }
                if (_frames % 4 == 0)
                {
                    UIPreview.InjectKeys.Add(new[] { Keys.A, Keys.S, Keys.D, Keys.T, Keys.Space, Keys.Back, Keys.Y, Keys.N, Keys.D1 }[_r.Next(9)]);
                }
                return true;
            }
            // a follow-up click after opening the interaction wheel
            if (_wheelFollow > 0 && --_wheelFollow == 0)
            {
                UIPreview.InjectClick = SafePoint("partyturn");
                Count("chaos wheel click");
                return true;
            }

            // Escape exactly while something is landing or switching
            if ((MultiplayerGame.PendingCount > 0 || !string.IsNullOrEmpty(Game1.StateToSwitchTo)) && _r.Next(25) == 0 && now > _escapeCooldown)
            {
                _escapeCooldown = now.AddSeconds(10);
                UIPreview.InjectKeys.Add(Keys.Escape); _menuUntil = now.AddSeconds(0.3 + _r.NextDouble() * 3); Count("chaos escape at transition"); return true;
            }
            if (_frames % 11 != 0)
            {
                return false;
            }
            switch (_r.Next(40))
            {
                case 0: UIPreview.InjectKeys.Add(Keys.Escape); _menuUntil = now.AddSeconds(0.5 + _r.NextDouble() * 5.5); Count("chaos options linger"); return true;
                case 1: UIPreview.HeldKeys.Add(Keys.Tab); _holdUntil = now.AddSeconds(0.3 + _r.NextDouble() * 4); Count("chaos hold tab"); return true;
                case 2: UIPreview.InjectClick = Game1.Inventory.Hitbox.Center; Count("chaos inventory toggle"); return true;
                case 3:
                    if ((Multiplayer.Active && Multiplayer.Phase == "game"))
                    {
                        UIPreview.InjectKeys.Add(Keys.OemTilde);
                        _chatUntil = now.AddSeconds(0.5 + _r.NextDouble() * 3);
                        Count("chaos chat open");
                        return true;
                    }
                    break;
                case 4: UIPreview.InjectRightClick = new Point(_r.Next(800, 1800), _r.Next(400, 1100)); _wheelFollow = 3 + _r.Next(20); Count("chaos wheel open"); return true;
                case 5:
                    if (Multiplayer.Phase == "game")
                    {
                        GroupTravel.ToggleRequest();
                        Count("chaos group travel toggle on " + st);
                        return true;
                    }
                    break;
                case 6:
                    // key and click in one frame on a prompt
                    if (st == "reaction" || st == "messagereply" || st.StartsWith("try"))
                    {
                        UIPreview.InjectKeys.Add(new[] { Keys.S, Keys.D1, Keys.T, Keys.Escape }[_r.Next(4)]);
                        UIPreview.InjectClick = SafePoint(st);
                        Count("chaos key+click on " + st);
                        return true;
                    }
                    break;
                case 7: case 8:
                    // the owner's own sub-screens, on our own turn
                    if (mine && st == "partyturn")
                    {
                        var b = new[] { Game1.ManageImbuements, Game1.PartyManagement, Game1.EditCharacter, Game1.TradeButton, Game1.ToggleAutoTurnOn }[_r.Next(5)];
                        UIPreview.HeldKeys.Add(Keys.Tab); _holdUntil = now.AddSeconds(0.4);   // these sit on the character sheet
                        UIPreview.InjectClick = b.Hitbox.Center; Count("chaos sub-screen " + b.Text); return true;
                    }
                    break;
                case 9:
                    if (mine && (st == "partymanagement" || st == "imbuementmanage" || st == "tradegui" || st == "charedit" || st == "crafting"))
                    {
                        if (_r.Next(3) == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Escape);
                        }
                        else
                        {
                            UIPreview.InjectClick = SafePoint(st);
                        }
                        Count("chaos in " + st);
                        return true;
                    }
                    break;
            }
            return false;
        }

        // a joiner's game "crashes"
        static bool _crashRejoining, _crashDone;
        static DateTime _crashRejoinAt;
        static string _crashCode;

        static bool CrashRejoin(bool host)
        {
            if (host && LeaveMode && MultiplayerScreens.CanCarryOn && _frames % 30 == 0)
            {
                _log("FUZZ host: carrying on without the missing player"); Count("host carry on");
                UIPreview.InjectClick = MultiplayerScreens.CarryOnBtn.Center;
                return false;
            }
            if (host || !((ChaosOn && Drops) || LeaveMode || Stranger || Journey))
            {
                return false;
            }
            if (_crashRejoining)
            {
                // a stranger
                if (Stranger && _strangerStep == 0 && Game1.GameState == "mainscreen" && !Multiplayer.Active && DateTime.UtcNow > _crashRejoinAt)
                {
                    _strangerStep = 1; _realName = Multiplayer.LocalName; Multiplayer.LocalName = "Stranger" + _r.Next(1000);
                    _log($"FUZZ stranger: '{Multiplayer.LocalName}' tries to join the running game");
                    Game1.PrepareNewGame(); MultiplayerScreens.OpenJoin(); Game1.SwitchState("joingame", true);
                    Multiplayer.JoinSession(_crashCode);
                    _strangerUntil = DateTime.UtcNow.AddSeconds(15);
                    return true;
                }
                if (_strangerStep == 1)
                {
                    bool refused = !Multiplayer.Active && Multiplayer.StatusIsError;
                    if (Multiplayer.Active && Multiplayer.Phase == "game" && Game1.GameWorld != null)
                    {
                        Fail("a stranger got into a running game", Multiplayer.LocalName);
                    }
                    if (refused || DateTime.UtcNow > _strangerUntil)
                    {
                        _log($"FUZZ stranger: {(refused ? "turned away: " + Multiplayer.Status : "no answer in 15 s")}");
                        if (!refused)
                        {
                            Fail("a stranger wasn't turned away", Multiplayer.Status);
                        }
                        Multiplayer.Leave(); Multiplayer.LocalName = _realName; _strangerStep = 2;
                        Game1.LeaveToTitle();
                        _crashRejoinAt = DateTime.UtcNow.AddSeconds(1);
                    }
                    return true;
                }
                if (Game1.GameState == "mainscreen" && !Multiplayer.Active && DateTime.UtcNow > _crashRejoinAt)
                {
                    _log("FUZZ crash-rejoin: joining again with code " + _crashCode);
                    Game1.PrepareNewGame();
                    MultiplayerScreens.OpenJoin();
                    Game1.SwitchState("joingame", true);
                    Multiplayer.JoinSession(_crashCode);
                    _crashRejoinAt = DateTime.UtcNow.AddSeconds(180);
                    return true;
                }
                if (Multiplayer.Active && Multiplayer.Phase == "game" && Game1.GameWorld != null && MultiplayerGame.CaughtUp)
                {
                    _crashRejoining = false;
                    _journeyNext = DateTime.UtcNow.AddSeconds(30);
                    _log($"FUZZ crash-rejoin: back in the game (applied {MultiplayerGame.LastApplied}, screen {Game1.GameState})");
                    Count("crash rejoin done");
                    return false;
                }
                if (Multiplayer.Active && DateTime.UtcNow > _crashRejoinAt && _crashRejoinAt != default)
                {
                    Fail("a crashed joiner couldn't get back in", $"screen {Game1.GameState}, phase {Multiplayer.Phase}, status '{Multiplayer.Status}'");
                    _crashRejoinAt = DateTime.UtcNow.AddSeconds(180);
                }
                return true;
            }
            bool journeyCrash = Journey && Multiplayer.LocalId == 1 && _journeyCrashes < 2 && !_done && Multiplayer.Phase == "game" && MultiplayerGame.CaughtUp
                && ((_journeyCrashes == 0 && _mine >= 5) || (_journeyCrashes == 1 && Game1.GameState == "travelmenu" && DateTime.UtcNow > _journeyNext));
            if (journeyCrash)
            {
                _journeyCrashes++;
                _crashDone = false;
            }
            if (journeyCrash || (!Journey && !_crashDone && !_done && Multiplayer.Phase == "game" && _mine > (LeaveMode || Stranger ? 10 : 20) && _r.Next(LeaveMode || Stranger ? 600 : 60 * 120) == 0))
            {
                _crashDone = true; _crashRejoining = true;
                _crashCode = Multiplayer.LastJoinCode;
                _log($"FUZZ crash-rejoin: this copy's game 'crashes' (applied {MultiplayerGame.LastApplied}, screen {Game1.GameState})");
                Count("crash rejoin");
                Multiplayer.Leave();
                Game1.LeaveToTitle();
                _crashRejoinAt = DateTime.UtcNow.AddSeconds(LeaveMode ? 60 : 3);   // leave mode: gone a minute (the host carries on)
                return true;
            }
            return false;
        }

        static bool Stranger => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_STRANGER") == "1";
        static int _strangerStep;
        static string _realName;
        static DateTime _strangerUntil;
        static bool LeaveMode => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_LEAVE") == "1";

        static bool KillOne => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_KILLONE") == "1";
        static double _killOneCycle;
        static bool Pathers => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_PATHERS") == "1";
        static bool Weird => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_WEIRD") == "1";
        static PathScreen.PathInfo[] FuzzPaths => _fuzzPaths ??= (Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_PATH") ?? "") is var fp && fp.Length > 0
            ? PathScreen.Paths.Where(p => fp == "new" ? p.Ring == 1 : fp.Split(',').Contains(p.Name)).ToArray() : new PathScreen.PathInfo[0];
        static PathScreen.PathInfo[] _fuzzPaths;
        static readonly string[] AllInvocations = { "abjuration", "alacrity", "blight", "detection", "lightning", "mindreaving", "shadows", "siphoning", "slashing", "swiftness", "telepathy", "transformation", "wind" };
        static int _weirdCursor;
        static List<string> _weirdCmds;
        static bool Hostile => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_HOSTILE") == "1";
        static bool LoneWalk => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_LONEWALK") == "1";
        static string _tlShot = Environment.GetEnvironmentVariable("LIGHTREALM_TL_SHOT");
        static bool Immortal => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_IMMORTAL") == "1" || States || Travel || Play || MpScenarios.On;
        static bool Sweep => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_SWEEP") == "1";
        static readonly Keys[] SweepKeys =
        {
            Keys.A, Keys.B, Keys.C, Keys.D, Keys.E, Keys.F, Keys.G, Keys.H, Keys.I, Keys.J, Keys.K, Keys.L, Keys.M, Keys.N, Keys.O, Keys.P, Keys.Q,
            Keys.R, Keys.S, Keys.T, Keys.U, Keys.V, Keys.W, Keys.X, Keys.Y, Keys.Z,
            Keys.D0, Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9,
            Keys.NumPad0, Keys.NumPad1, Keys.NumPad2, Keys.NumPad3, Keys.NumPad4, Keys.NumPad5, Keys.NumPad6, Keys.NumPad7, Keys.NumPad8, Keys.NumPad9,
            Keys.Add, Keys.Subtract, Keys.Multiply, Keys.Divide, Keys.Decimal,
            Keys.F1, Keys.F2, Keys.F3, Keys.F4, Keys.F5, Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10, Keys.F12,
            Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown, Keys.Insert, Keys.Delete,
            Keys.Space, Keys.Back, Keys.Tab, Keys.Enter, Keys.OemTilde, Keys.OemMinus, Keys.OemPlus, Keys.OemComma, Keys.OemPeriod,
            Keys.OemQuestion, Keys.OemSemicolon, Keys.OemQuotes, Keys.OemOpenBrackets, Keys.OemCloseBrackets, Keys.OemPipe, Keys.Escape,
        };
        static readonly string[] SweepAvoid = { "exit", "quit", "title", Loc.En("game1.main_menu"), "leave", "delete", "ascend", Loc.En("multiplayer_game.apply"), "fullscreen", "resolution", "window", "abandon", "new game", "credits" };
        static readonly Dictionary<string, int> _sweepAt = new Dictionary<string, int>();
        static readonly Dictionary<string, int> _sweepTotal = new Dictionary<string, int>();
        static bool Avoid(Button b) => b.Text != null && SweepAvoid.Any(w => b.Text.ToLowerInvariant().Contains(w));

        // the next not-yet-tried input on this screen (true = one was given)
        static bool SweepStep(string st)
        {
            if (!Sweep)
            {
                return false;
            }
            // the inputs for this screen, in a fixed order
            var buttons = Game1.Buttons.Where(b => b.Visible && !Avoid(b)).OrderBy(b => b.Hitbox.Y).ThenBy(b => b.Hitbox.X).ToList();
            var ents = Game1.EntityHitboxes.Select(e => e.Item1).Concat(InteractionWheel.LastSceneHitboxes.Select(e => e.Rect)).Distinct().ToList();
            const int gx = 20, gy = 12;
            int grid = st == "optionsmenu" ? 0 : gx * gy;
            int total = SweepKeys.Length + buttons.Count + grid + ents.Count;
            _sweepAt.TryGetValue(st, out int i);
            if (!_sweepTotal.ContainsKey(st) || _sweepTotal[st] < total)
            {
                _sweepTotal[st] = total;
            }
            if (i >= total)
            {
                if (i == total)
                {
                    _log($"SWEEP done '{st}': {total} inputs");
                    _sweepAt[st] = i + 1;
                }
                return false;
            }
            _sweepAt[st] = i + 1;
            // clicks first, keys last
            if (i < grid)
            {
                var p = new Point(64 + (i % gx) * (2560 - 128) / (gx - 1), 48 + (i / gx) * (1440 - 96) / (gy - 1));
                if (Game1.Buttons.Any(b => b.Visible && b.Hitbox.Contains(p) && Avoid(b)))
                {
                    return false;
                }
                UIPreview.InjectClick = p; Count($"sweep {st} grid"); return true;
            }
            i -= grid;
            if (i < ents.Count)
            {
                UIPreview.InjectRightClick = ents[i].Center;
                Count($"sweep {st} right-click");
                return true;
            }
            i -= ents.Count;
            if (i < buttons.Count)
            {
                UIPreview.InjectClick = buttons[i].Hitbox.Center;
                Count($"sweep {st} button");
                _sweepButtons.Add($"{st}:{buttons[i].Text}");
                return true;
            }
            i -= buttons.Count;
            if (i < SweepKeys.Length)
            {
                var k = SweepKeys[i];
                UIPreview.InjectKeys.Add(k);
                Count($"sweep {st} key");
                if (k == Keys.Escape)
                {
                    Count("sweep escape");
                }
                return true;
            }
            return false;
        }
        static readonly HashSet<string> _sweepButtons = new HashSet<string>();
        static bool SweepDone(string st) => _sweepTotal.TryGetValue(st, out var t) && _sweepAt.TryGetValue(st, out var n) && n > t;

        static bool Play => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_PLAY") == "1";
        static string _playIntent = "", _playFlow = "";
        static bool _strikePartPicked;
        static int _playWait;
        static void P(string s) { _log("PLAY " + s); Count("play " + s.Split(' ')[0]); }

        // PLAY, our party turn: one step of whatever we're doing
        static void PlayTurn(Architect me)
        {
            if (_playWait > 0)
            {
                _playWait--;
                return;
            } // let the last click's UI open
            // what is drawn in the scene now
            var scene = InteractionWheel.LastSceneHitboxes.Where(e => e.Entity != null).Select(e => (e.Rect, e.Entity)).ToList();
            var people = scene.Where(e => e.Item2 is Architect a && a != me && a.IsAlive).ToList();
            var hostiles = people.Where(e => CombatView.IsHostile((Architect)e.Item2)).ToList();
            var things = scene.Where(e => e.Item2 is Object).ToList();

            // a strike diagram is open: pick a part, then Strike
            if (CombatView.TargetingOpen)
            {
                var rows = CombatView.DebugPartRows;
                if (!_strikePartPicked && rows.Count > 0)
                {
                    var row = rows[_r.Next(rows.Count)];
                    UIPreview.InjectClick = row.Rect.Center;
                    _strikePartPicked = true;
                    P($"strike: aim at {row.Part?.Type}");
                    _playWait = 2;
                    return;
                }
                UIPreview.InjectClick = CombatView.DebugStrikeButton.Center; _strikePartPicked = false; P("strike: Strike"); _mine++; _playWait = 3; return;
            }
            // the wheel is open: pick what we came for
            if (InteractionWheel.IsOpen)
            {
                var acts = InteractionWheel.DebugActs;
                string[] want = _playIntent switch
                {
                    "fight" => new[] { "Strike...", "Strike...", "Strike...", Loc.En("action_bar.approach"), Loc.En("interaction_wheel.cast_spell"), Loc.En("interaction_wheel.back_off"), Loc.En("interaction_wheel.shove") },
                    "talk" => new[] { Loc.En("interaction_wheel.greet"), Loc.En("interaction_wheel.ask_name"), Loc.En("interaction_wheel.ask_directions"), Loc.En("interaction_wheel.ask_about"), "Trade", "Examine", Loc.En("interaction_wheel.give_item") },
                    "thing" => new[] { Loc.En("interaction_wheel.pick_up"), "Examine", "Enter", Loc.En("interaction_wheel.take_from"), Loc.En("interaction_wheel.place_in"), Loc.En("interaction_wheel.wield"), "Consume" },
                    _ => new[] { "Examine" },
                };
                var pick = want.OrderBy(_ => _r.Next()).Select(w => acts.FirstOrDefault(a => a.Label == w)).FirstOrDefault(a => a.Label != null);
                if (pick.Label == null && acts.Count > 0)
                {
                    pick = acts[_r.Next(acts.Count)];
                }
                if (pick.Label == null)
                {
                    UIPreview.InjectKeys.Add(Keys.Escape);
                    _playIntent = "";
                    return;
                }
                UIPreview.InjectClick = pick.Hit.Center; _strikePartPicked = false;
                P($"{_playIntent}: '{pick.Label}' on {Who(InteractionWheel.DebugTarget)}");
                if (pick.Label != "Strike...")
                {
                    _mine++;
                }
                _playIntent = ""; _playWait = 3; return;
            }
            // a spell from the action bar: its wheel, a spell, a target, Cast
            if (_playFlow == "spell-pick")
            {
                var nodes = ActionBar.DebugWheel.ToList();
                if (nodes.Count == 0)
                {
                    _playFlow = "";
                    return;
                }
                var n = nodes[_r.Next(nodes.Count)]; UIPreview.InjectClick = new Point((int)n.Pos.X, (int)n.Pos.Y); P($"spell: '{n.Label}'"); _playFlow = "spell-target"; _playWait = 2; return;
            }
            if (_playFlow == "spell-target")
            {
                var t = hostiles.Count > 0 ? hostiles[_r.Next(hostiles.Count)] : people.Count > 0 ? people[_r.Next(people.Count)] : default;
                if (t.Item2 == null)
                {
                    _playFlow = "";
                    UIPreview.InjectKeys.Add(Keys.Escape);
                    return;
                }
                UIPreview.InjectClick = t.Item1.Center; P($"spell: at {Who(t.Item2)}"); _playFlow = "spell-cast"; _playWait = 2; return;
            }
            if (_playFlow == "spell-cast")
            {
                var cb = ActionBar.PlayCastButton; _playFlow = "";
                if (cb.Width > 0)
                {
                    UIPreview.InjectClick = cb.Center;
                    P("spell: Cast");
                    _mine++;
                    _playWait = 3;
                }
                else
                {
                    UIPreview.InjectKeys.Add(Keys.Escape);
                }
                return;
            }

            var bar = ActionBar.PlayButtons;
            int roll = _r.Next(100);
            if (hostiles.Count > 0 && roll < 90)
            {
                // fight: mostly through the wheel, now and then the action bar
                if (roll < 12 && bar.Any(b => b.Kind == "spell"))
                {
                    UIPreview.InjectClick = bar.First(b => b.Kind == "spell").Center;
                    P("spell: open the spell wheel");
                    _playFlow = "spell-pick";
                    _playWait = 3;
                    return;
                }
                if (roll < 18 && bar.Any(b => b.Kind == "reposition"))
                {
                    UIPreview.InjectClick = bar.First(b => b.Kind == "reposition").Center;
                    P("fight: Reposition (action bar)");
                    _mine++;
                    _playWait = 3;
                    return;
                }
                var h = hostiles[_r.Next(hostiles.Count)];
                _playIntent = "fight"; UIPreview.InjectRightClick = h.Item1.Center; P($"fight: right-click {Who(h.Item2)}"); _playWait = 3; return;
            }
            // leaving: after a while here, out of buildings and off the district edge
            if (_arrivedTurns++ >= _stayTurns)
            {
                if (me.Structure != null)
                {
                    if (Game1.QuickEscape.Visible)
                    {
                        UIPreview.InjectClick = Game1.QuickEscape.Hitbox.Center;
                        P("travel: Path To Exit");
                    }
                    else
                    {
                        Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                    }
                    _mine++;
                    _playWait = 3;
                    return;
                }
                UIPreview.InjectClick = Game1.RectangleS.Center; P("travel: pad south"); _mine++; _playWait = 2; return;
            }
            if (roll < 40 && me.Structure == null)
            {
                var pad = new[] { Game1.RectangleN, Game1.RectangleNE, Game1.RectangleE, Game1.RectangleSE, Game1.RectangleS, Game1.RectangleSW, Game1.RectangleW, Game1.RectangleNW };
                UIPreview.InjectClick = pad[_r.Next(pad.Length)].Center; P("walk: movement pad"); _mine++; _playWait = 2; return;
            }
            if (roll < 62 && people.Count > 0)
            {
                var p = people[_r.Next(people.Count)]; _playIntent = "talk"; UIPreview.InjectRightClick = p.Item1.Center; P($"talk: right-click {Who(p.Item2)}"); _playWait = 3; return;
            }
            if (roll < 78 && things.Count > 0)
            {
                var doors = things.Where(t => t.Item2 is Object o && (o.Type == "door" || o.Type == "exit door" || o.Type == "staircase")).ToList();
                if (doors.Count > 0 && _r.Next(2) == 0)
                {
                    var d = doors[_r.Next(doors.Count)];
                    UIPreview.InjectClick = d.Item1.Center;
                    P($"walk: through the {((Object)d.Item2).Type}");
                    _mine++;
                    _playWait = 3;
                    return;
                }
                var t = things[_r.Next(things.Count)]; _playIntent = "thing"; UIPreview.InjectRightClick = t.Item1.Center; P($"thing: right-click {Who(t.Item2)}"); _playWait = 3; return;
            }
            if (roll < 86 && me.Structure != null && Game1.QuickEscape.Visible)
            {
                UIPreview.InjectClick = Game1.QuickEscape.Hitbox.Center;
                P("walk: Path To Exit");
                _mine++;
                _playWait = 3;
                return;
            }
            if (roll < 92 && bar.Any(b => b.Kind == "reposition"))
            {
                UIPreview.InjectClick = bar.First(b => b.Kind == "reposition").Center;
                P("self: Reposition");
                _mine++;
                _playWait = 2;
                return;
            }
            // otherwise: right-click ourselves (the self wheel)
            var meRect = scene.FirstOrDefault(e => e.Item2 == me);
            if (meRect.Item2 != null)
            {
                _playIntent = "self";
                UIPreview.InjectRightClick = meRect.Item1.Center;
                P("self: right-click myself");
                _playWait = 3;
                return;
            }
            UIPreview.InjectClick = Game1.RectangleN.Center; P("walk: pad north"); _mine++; _playWait = 2;
        }

        static string Who(Entity e) => e == null ? "?" : e is Architect a ? $"{a.Name?.Split(' ')[0]}" : e is Object o ? o.Type : e.GetType().Name;

        // screenshots of the same moments on every copy
        static readonly string _shots = Environment.GetEnvironmentVariable("LIGHTREALM_PLAY_SHOTS");
        static int _shotCount; static long _lastShotSeq = -1; static string _shotLastState = ""; static bool _shotWasEngaged; static int _shotDistrict;
        static void PlayShots()
        {
            if (_shots == null || _shotCount >= 90 || UIPreview.ReadyToShoot || Game1.GameWorld == null)
            {
                return;
            }
            string st = Game1.GameState, tag = null;
            long seq = MultiplayerGame.LastApplied;
            if (st != _shotLastState && (st == "reaction" || st == "tradegui" || st == "crafting" || st == "messagereply" || st == "travelmenu" || st == "exposition"))
            {
                tag = st;
            }
            _shotLastState = st;
            bool eng = CombatView.Engaged;
            if (eng && !_shotWasEngaged)
            {
                tag = "fight";
            }
            _shotWasEngaged = eng;
            int d = Me?.District?.ID ?? 0;
            if (d != 0 && d != _shotDistrict && st == "partyturn")
            {
                if (_shotDistrict != 0)
                {
                    tag = "arrived";
                }
                _shotDistrict = d;
            }
            if (tag == null && seq / 30 != _lastShotSeq / 30 && st == "partyturn")
            {
                tag = "every";
            }
            if (tag == null)
            {
                return;
            }
            _lastShotSeq = seq; _shotCount++;
            UIPreview.ShotName = System.IO.Path.Combine(_shots, $"p{Multiplayer.LocalId}_{seq:00000}_{tag}.png");
            UIPreview.ExitAfterShot = false; UIPreview.ReadyToShoot = true;
            _log($"PLAY shot {tag} at #{seq} ({st})");
        }

        static bool States => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_STATES") == "1" || Sweep;
        static bool Travel => Environment.GetEnvironmentVariable("LIGHTREALM_FUZZ_TRAVEL") == "1";
        static int _arrivedTurns, _stayTurns = 4, _lastDistrictId, _travelGoal, _goalSteps, _districtClicks, _wantDistrictClicks = -1, _goalX = -1, _goalZ = -1;
        static readonly HashSet<string> _placesSeen = new HashSet<string>();
        static int _arrivals, _eventsEntered, _gathers, _avoided;
        static readonly string[] StateTour = { "tradegui", "crafting", "charedit", "trydrop", "tryplace", "trytake", "trypickup", "partymanagement", "imbuementmanage", "optionsmenu", "travel" };
        static int _tourStep;
        static bool _tourTravel, _gatheredThisTrip, _disturbedThisTrip; static int _tripSteps;
        static int _deadFrames;

        static Random _r;
        static Action<string> _log;
        static int _mine, _frames, _fails, _noiseSent, _unhandledFrames;
        static long _lastApplied = -1;
        static DateTime _lastProgress = DateTime.UtcNow, _droppedAt, _rejoinUntil;
        static bool _hooked, _done, _endSent, _dropped;
        static string _lastState = "", _unhandled = "";
        static readonly Dictionary<string, int> _counts = new();
        static readonly HashSet<string> _failSeen = new();

        static World W => Game1.GameWorld;
        static Architect Me => MultiplayerGame.OwnCharacter();
        static Architect Turn => Game1.MostRecentPartyTurnArchitect;
        static bool Free => string.IsNullOrEmpty(Game1.StateToSwitchTo);

        static void Count(string k) => _counts[k] = (_counts.TryGetValue(k, out var v) ? v : 0) + 1;
        static void Fail(string what, string detail)
        {
            _fails++;
            if (_failSeen.Add(what))
            {
                _log($"FAIL {what}: {detail}");
            }
            else if (_fails % 25 == 0)
            {
                _log($"FAIL (again) {what}: {detail}");
            }
        }

        public static bool Tick(Game1 game, bool host, Action<string> log)
        {
            _log = log;
            _frames++;
            if (!_hooked)
            {
                _hooked = true;
                _r = new Random(Seed * 7919 + Multiplayer.LocalId * 104729);
                TurnActions.OnSend = (kind, state, allowed) =>
                {
                    Count("sent " + kind);
                    if (kind == "dvote")
                    {
                        _log("FUZZ voted on the disturbance");
                    }
                    if (!allowed && kind != "grouptravel" && kind != "dvote" && kind != "tlclaim" && kind != "gvote")
                    {
                        Fail("sent while not allowed to act", $"{kind} on {state} (turn {Turn?.Name}, owner {TurnActions.TurnOwner}, pending {MultiplayerGame.PendingCount})");
                    }
                };
                MpLocalCheck.OnViolation = (what, detail) => Fail(what, detail);
                EnemyAI.OnAction = (who, cmd, result) =>
                {
                    Count("enemy " + cmd + (result == "ok" ? "" : " BROKE"));
                    if (_enemyLogs++ < 6)
                    {
                        _log($"FUZZ enemy {who.ReferredToNames.FirstOrDefault()} [{EnemyAI.PatherName(who)}, level {who.Level}, skills {string.Join("/", who.SkillsKnown.Select(k => k.Metadata))}, invocations {string.Join("/", who.Invocations)}] {cmd}: {result}");
                    }
                    if (result != "ok")
                    {
                        Fail("an enemy broke a rule", $"{who.Name} ({EnemyAI.PatherName(who)}) {cmd}: {result}");
                    }
                };
                if (Immortal || Hostile || Weird || States || Travel || Play)
                {
                    Architect.TestEveryCycle = a =>   // every world cycle, right before the death check
                    {
                        var party = W?.GamePlayerAssociation?.ActiveParty?.Architects;
                        if (party == null)
                        {
                            return;
                        }
                        // KILLONE: player 1's character dies at a fixed point in the world
                        if (KillOne && a.IsAlive && party.Contains(a) && MultiplayerGame.OwnerOf(a) == 1 && _killOneCycle > 0 && W.Cycle >= _killOneCycle)
                        {
                            a.Energy = -1000;
                            a.DeathCause = "was struck down (test)";
                            return;
                        }
                        if (Weird && a.IsAlive && party.Contains(a) && a.PathOfLightLevel < 8)
                        {
                            WeirdEmpower(a);
                        }
                        if (FuzzPaths.Length > 0 && a.IsAlive && party.Contains(a))
                        {
                            foreach (var fp in FuzzPaths) if (fp.Get(a) < 8) fp.Set(a, 8); // idempotent: a rejoined copy agrees
                        }
                        // corpses to use
                        if (Weird && a.IsAlive && !party.Contains(a) && ((long)W.Cycle + a.ID) % 2500 == 0 && party.Any(p => p.Block == a.Block && p.Room == a.Room))
                        {
                            a.Energy = -1000;
                            a.DeathCause = "dropped dead (test)";
                            return;
                        }
                        if (Weird && a.IsAlive && party.Contains(a) && ((long)W.Cycle + a.ID) % 1500 == 0)
                        {
                            var here = a.Room != null ? a.Room.Objects : a.Block?.Objects;
                            if (here != null && !here.Any(o => o.Type == "chromaweaver"))
                            {
                                here.Add(new Object(null, "chromaweaver", new EntityList<Material> { W.Vitalium }, null));
                            }
                        }
                        if (Immortal && a.IsAlive && party.Contains(a) && MpScenarios.KeepAlive)
                        {
                            a.Energy = Math.Max(a.Energy, a.MaxEnergy);
                            a.Bleeding = 0;
                            a.Pain = 0;
                        }
                        // hostile: now and then someone near the party picks a fight
                        if (States && a.IsAlive && party.Contains(a))
                        {
                            for (int i = a.Inventory.Count(o => o.Type == "fragment"); i < 6; i++) a.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null));
                            var here = a.Room != null ? a.Room.Objects : a.Block?.Objects;
                            if (here != null)
                            {
                                if (!here.Any(o => o.Type == "jar"))
                                {
                                    here.Add(new Object(null, "jar", new EntityList<Material> { W.Vitalium }, null));
                                }
                                if (!here.Any(o => o.Type == "chromaweaver"))
                                {
                                    here.Add(new Object(null, "chromaweaver", new EntityList<Material> { W.Vitalium }, null));
                                }
                                if (!here.Any(o => o.Type == "forge"))
                                {
                                    here.Add(new Object(null, "forge", new EntityList<Material> { W.Vitalium }, null));
                                }
                            }
                            if (((long)W.Cycle + a.ID) % 6000 == 0 && !a.RuptureMode)
                            {
                                a.RuptureMode = true;
                            }
                        }
                        if ((Hostile || Play || (States && !Sweep)) && a.IsAlive && !party.Contains(a) && a.Task != "killtarget" && ((long)W.Cycle + a.ID) % (States || Play ? 2500 : 400) == 0)
                        {
                            var victim = party.Where(p => p.IsAlive && p.Block == a.Block).OrderBy(p => p.ID).FirstOrDefault();
                            if (victim != null)
                            {
                                if (Pathers)
                                {
                                    EnemyAI.TestEmpower(a); // a full kit: every enemy ability gets exercised
                                }
                                a.Task = "killtarget"; a.CyclesLeftInTask = 1000; a.TargetArchitect = victim;
                            }
                        }
                    };
                }
                // fake wait points
                var prevPrint = MultiplayerGame.PrintReported;
                MultiplayerGame.PrintReported = (seq, print) =>
                {
                    prevPrint?.Invoke(seq, print);
                    if (W == null || !TurnActions.AtWaitPointNow)
                    {
                        _waitSeq = -1;
                        return;
                    }
                    _waitSeq = seq; _waitCycle = W.Cycle; _waitState = Game1.GameState; _waitTurn = Turn?.Name;
                    _waitWhy = $"{Turn?.Name} cd {Turn?.CooldownCycles} search {Turn?.SearchRoom?.ID} room {Turn?.Room?.ID} heal {Turn?.HealTryCycles} next '{Turn?.NextMoveOrder.Item1}' escaping {Turn?.EscapingStructure} group {GroupTravel.On} msgs {Turn?.MessagesNotRespondedTo.Count} hold {Turn?.HoldCycles} uncon {Turn?.UnconsciousCycles} index {Game1.ArchitectIndex}:{(Game1.ArchitectIndex >= 0 && Game1.ArchitectIndex < Game1.LoadedArchitects.Count ? Game1.LoadedArchitects[Game1.ArchitectIndex]?.Name : "-")}";
                };
                if (MpScenarios.On)
                {
                    MpScenarios.Hook();
                }
                _log($"FUZZ start: {Turns} turns each, seed {Seed}, drops {Drops}, immortal {Immortal}, hostile {Hostile}, me {Multiplayer.LocalName} ({Multiplayer.LocalId})");
            }
            string st = Game1.GameState;
            if (st != _lastState)
            {
                Count("screen " + st);
                _lastState = st;
                _unhandledFrames = 0;
            }
            if (!_scaleLogged && W?.GamePlayerAssociation?.ActiveParty?.Architects?.Count > 0 && st == "partyturn")
            {
                _scaleLogged = true;
                if (KillOne)
                {
                    _killOneCycle = Math.Floor(W.Cycle / 1000.0) * 1000 + 3000;
                    _log($"FUZZ killone: player 1's character dies at cycle {_killOneCycle}");
                }
                var npc = W.AllHistoricalArchitects.Where(a => a.IsAlive && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a)).OrderBy(a => a.ID).FirstOrDefault();
                _log($"FUZZ enemy scale {EnemyScaling.Current:0.00} (setting {Multiplayer.EnemyScaling}); e.g. {npc?.Name} energy {npc?.Energy:0.0}/{npc?.MaxEnergy}; my max {Me?.MaxEnergy}");
            }

            // the whole party died: everyone takes the way out the death screen offers in multiplayer
            if (st == "dead")
            {
                if (_deadFrames++ == 0)
                {
                    var party = W?.GamePlayerAssociation?.ActiveParty?.Architects?.ToList() ?? new List<Architect>();
                    _log($"FUZZ the death screen (after {_mine} of my turns); party of {party.Count}: " +
                         string.Join("; ", party.Select(a => $"{a.Name}[{MultiplayerGame.OwnerOf(a)}] alive {a.IsAlive} energy {a.Energy:0.0} bleeding {a.Bleeding} active {a.PartyActive} loc {a.Location?.Name}")) +
                         $"; associates {W?.GamePlayerAssociation?.Associates?.Count()}; last messages: " +
                         string.Join(" | ", Game1.Announcements.Where(t => t?.Data != null).Skip(Math.Max(0, Game1.Announcements.Count - 8)).Select(t => t.Data)));
                }
                if (_deadFrames == 30 && MpScenarios.On)
                {
                    MpScenarios.DeathScreen(_log); // (P8 "fractal": the loss is the scenario's last check)
                }
                if (_deadFrames == 60 * 4)
                {
                    if (!Game1.DeadTryAgain.InvisibleLock)
                    {
                        Fail("multiplayer death screen offers Resume the Cycle", "it would rebirth on this copy only");
                    }
                    _log("FUZZ pressing Return To Title on the death screen");
                    UIPreview.InjectClick = Game1.DeadReturn.Hitbox.Center;
                }
                if (_deadFrames > 60 * 20)
                {
                    _log("FUZZ end: still on the death screen");
                    Summary();
                    return true;
                }
                return false;
            }

            if (HostQuitAt > 0)
            {
                if (host && _mine >= HostQuitAt)
                {
                    _log("FUZZ the host's game dies now (process exit)");
                    Summary();
                    Environment.Exit(3);
                }
                if (!host && Game1.GameState == "mainscreen")
                {
                    if (_titleFrames++ == 0)
                    {
                        _log("FUZZ back at the title screen after the host left; world " + (W == null ? "cleared" : "STILL SET") + ", session " + (Multiplayer.Active ? "STILL ACTIVE" : "closed"));
                    }
                    if (_titleFrames > 180)
                    {
                        _log("FUZZ end: still running on the title 3 s later");
                        Summary();
                        return true;
                    }
                    return false;
                }
                if (!host && Multiplayer.HostLost)
                {
                    if (_hostGoneAt == default)
                    {
                        _hostGoneAt = DateTime.UtcNow;
                        _log("FUZZ the host is gone; screen " + st);
                    }
                    if ((DateTime.UtcNow - _hostGoneAt).TotalSeconds > 3 && _frames % 30 == 0)
                    {
                        // odd seeds poke the options menu first (open and close it over the pause screen), then quit
                        if (Seed % 2 == 1 && _frames % 90 == 0)
                        {
                            UIPreview.InjectKeys.Add(Keys.Escape);
                            Count("host gone: Escape");
                        }
                        else
                        {
                            UIPreview.InjectClick = MultiplayerScreens.QuitBtn.Center;
                            Count("host gone: Quit");
                        }
                    }
                    return false;
                }
            }
            if (CrashRejoin(host))
            {
                return false;
            }
            Invariants(host);
            if (Ending(host))
            {
                return true;
            }
            if (DropAndRejoin(host))
            {
                return false;
            }

            // anything asked of us, whoever's turn it is
            if (GroupTravel.AskFrom >= 0 && _frames % 7 == 0)
            {
                bool yes = States || _r.Next(3) != 0;
                Count("answer group travel " + yes);
                GroupTravel.Answer(yes);
            }
            if (_frames % 600 == 0 && _r.Next(3) == 0 && !MpScenarios.On)
            {
                Multiplayer.SendChat($"fuzz chat {_frames} from {Multiplayer.LocalName}");
                Count("chat");
            }
            // scenario tests (MpScenarios) drive the game themselves
            if (MpScenarios.On)
            {
                if (MpScenarios.Tick(host, _log))
                {
                    _mine = Math.Max(_mine, Turns);
                }
                return false;
            }
            // gathering is the party's call (GatherVote): once someone has asked, the others agree
            if ((st == "travelmenu" || st == "gathering") && GatherVote.Any && !GatherVote.Wants(Multiplayer.LocalId) && _frames % 40 == 0)
            {
                UIPreview.InjectKeys.Add(st == "gathering" ? Keys.X : Keys.S);
                Count("agree to " + (st == "gathering" ? "leave" : "gather"));
            }

            bool mine = TurnActions.LocalCanAct && TurnActions.TurnOwner == Multiplayer.LocalId;
            // test-only
            if (_tlShot != null && st == "partyturn" && _frames % 30 == 0 && (Timeline.Lead > 20 || _mine > 60))
            {
                UIPreview.ShotName = _tlShot.Replace(".png", $"_{Multiplayer.LocalId}.png");
                UIPreview.ExitAfterShot = false;
                UIPreview.ReadyToShoot = true;
                _log($"FUZZ timeline shot (lead {Timeline.Lead})");
                _tlShot = null;
            }
            if (ChaosOn && Chaos(st, host, mine))
            {
                return false;
            }
            if (!mine)
            {
                Noise(st, host);
                return false;
            }
            if (!Free || _frames % 6 != 0)
            {
                return false;
            }
            // a noise click can open the chat box, which takes all typing
            if (MultiplayerScreens.ChatOpen)
            {
                UIPreview.InjectKeys.Add(_r.Next(2) == 0 ? Keys.Escape : Keys.Enter);
                Count("close chat");
                return false;
            }
            MyScreen(st, host);
            return false;
        }

        // checks

        static double _lastCycle;
        static DateTime _doneSentAt;
        static long _waitSeq = -1; static double _waitCycle; static string _waitState, _waitTurn, _waitWhy;

        static string _invLastState = "";
        static readonly Dictionary<int, (int X, int Z, bool InRoom)> _lastSpot = new Dictionary<int, (int X, int Z, bool InRoom)>();
        static void Invariants(bool host)
        {
            // leaving a district
            string nowSt = Game1.GameState;
            if (Travel || Play)
            {
                TravelArrivals();
            }
            PlayShots();
            if (nowSt == "travelmenu" && _invLastState != "travelmenu" && _invLastState != "optionsmenu" && _invLastState != "gathering" && W?.GamePlayerAssociation?.ActiveParty != null)
            {
                bool Edge((int X, int Z, bool InRoom) p) => !p.InRoom && (p.X == 0 || p.X == 6 || p.Z == 0 || p.Z == 6);
                var stay = W.GamePlayerAssociation.ActiveParty.Architects.Where(a => a.IsAlive && a.PartyActive && a.FractalCycles == 0
                    && (!_lastSpot.TryGetValue(a.ID, out var p) || !Edge(p))).ToList();
                if (stay.Count > 0)
                {
                    Fail("the party left the district without everyone at the edge",
                    string.Join("; ", stay.Select(a => $"{a.Name} last at {(_lastSpot.TryGetValue(a.ID, out var p) ? $"{p.X},{p.Z}{(p.InRoom ? " in a building" : "")}" : "?")} trying {a.TryingToTravel}")) + $" (came from {_invLastState})");
                }
                else
                {
                    _log($"FUZZ the party left the district together (from {_invLastState})");
                }
            }
            _invLastState = nowSt;
            if (W?.GamePlayerAssociation?.ActiveParty != null && nowSt != "travelmenu" && nowSt != "gathering")
            {
                foreach (var a in W.GamePlayerAssociation.ActiveParty.Architects)
                    if (a.Block != null)
                    {
                        _lastSpot[a.ID] = (a.Block.X, a.Block.Z, a.Room != null);
                    }
            }

            if (MultiplayerGame.LastApplyError != null)
            {
                Fail("an action threw while applying", MultiplayerGame.LastApplyError);
                MultiplayerGame.LastApplyError = null;
            }
            // the disturbance question is everyone's
            if (Game1.GameState == "exposition" && W?.GamePlayerAssociation?.ActiveParty?.CurrentEvent != null && string.IsNullOrEmpty(Game1.StateToSwitchTo)
                && !DisturbanceVote.Voted(Multiplayer.LocalId) && Game1.ApproachCautiously.Visible && Game1.ApproachCautiously.Inactive && _frames % 60 == 0)
            {
                Fail("the disturbance's Approach button is greyed for a player who hasn't answered", $"player {Multiplayer.LocalId}");
            }
            if (Game1.GameState == "reaction" && Game1.StoredAttack == null && Free && _frames % 30 == 0)
            {
                Fail("reaction screen with nothing to react to", Turn?.Name);
            }
            if (W != null && Me != null && !Me.IsAlive && _frames % 600 == 0)
            {
                _log($"note: my character {Me.Name} is dead");
            }

            if (_waitSeq >= 0 && W != null && MultiplayerGame.LastApplied == _waitSeq && W.Cycle != _waitCycle)
            {
                Fail("the game moved on from a wait point by itself", $"after #{_waitSeq} it waited on {_waitState} for {_waitWhy}; now {Game1.GameState}, turn {Turn?.Name}, cycle +{W.Cycle - _waitCycle}");
                _waitSeq = -1;
            }
            if (MultiplayerGame.LastApplied != _waitSeq)
            {
                _waitSeq = -1;
            }
            double cyc = W?.Cycle ?? 0;
            if (MultiplayerGame.LastApplied != _lastApplied || cyc != _lastCycle)
            {
                _lastApplied = MultiplayerGame.LastApplied;
                _lastCycle = cyc;
                _lastProgress = DateTime.UtcNow;
                return;
            }
            if ((DateTime.UtcNow - _lastProgress).TotalSeconds < (Sweep ? 150 : 40) || _done)
            {
                return;
            }
            _lastProgress = DateTime.UtcNow;
            var head = MultiplayerGame.PeekPending();
            Fail("stall: nothing applied and the world stood still for 40 s", $"screen {Game1.GameState} switch '{Game1.StateToSwitchTo}', turn {Turn?.Name}[{MultiplayerGame.OwnerOf(Turn)}] cd {Turn?.CooldownCycles} uncon {Turn?.UnconsciousCycles}, " +
                $"canAct {TurnActions.LocalCanAct}, owner {TurnActions.TurnOwner}, pending {MultiplayerGame.PendingCount}, applied {MultiplayerGame.LastApplied}, caught up {MultiplayerGame.CaughtUp}, " +
                $"everyone connected {Multiplayer.EveryoneConnected}, builder {Game1.CommandBuilderStage}, gui {Game1.IsInGui}" +
                (head == null ? "" : $"; head {head}: {TurnActions.WhyNot(head)}"));
            var party = W?.GamePlayerAssociation?.ActiveParty;
            if (party != null)
            {
                _log("  party: " + string.Join("; ", party.Architects.Select(a => $"{a.Name}[{MultiplayerGame.OwnerOf(a)}] cd {a.CooldownCycles} heal {a.HealTryCycles} search {a.SearchRoom?.ID} " +
                    $"next '{a.NextMoveOrder.Item1}' escaping {a.EscapingStructure} hold {a.HoldCycles} uncon {a.UnconsciousCycles} fractal {a.FractalCycles} active {a.PartyActive} loaded {Game1.LoadedArchitects.Contains(a)}")) +
                    $" | index {Game1.ArchitectIndex}/{Game1.LoadedArchitects.Count}, cycle {W.Cycle}, unsearched {party.RoomsUnsearched.Count}, group {GroupTravel.LeaderId}, mass {Game1.MassTravelOrderMode}; crumbs: {Crumbs.Dump()}");
            }
        }

        // ending: host waits for everyone

        static bool Ending(bool host)
        {
            if (!_done && _mine >= Turns)
            {
                _done = true;
                _log($"FUZZ my {Turns} turns are done; counts: " + string.Join(", ", _counts.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
                Multiplayer.SendChat("FUZZDONE " + Multiplayer.LocalName);
                _doneSentAt = DateTime.UtcNow;
            }
            if (_done && !host && Multiplayer.Active && (DateTime.UtcNow - _doneSentAt).TotalSeconds > 30)
            {
                _doneSentAt = DateTime.UtcNow;
                Multiplayer.SendChat("FUZZDONE " + Multiplayer.LocalName);
            }
            if (!Multiplayer.Active || Multiplayer.HostLost)
            {
                if (_dropped || DateTime.UtcNow < _rejoinUntil)
                {
                    return false; // our own test drop: we reconnect
                }
                _log("FUZZ end: session over" + (_done ? "" : $" before my turns were done ({_mine}/{Turns})"));
                Summary();
                return true;
            }
            if (host && _done)
            {
                int doneCount = Multiplayer.Chat.Where(c => c.Text != null && c.Text.StartsWith("FUZZDONE")).Select(c => c.Text).Distinct().Count();
                // everyone said they're done
                bool all = doneCount >= Multiplayer.Players.Count || (DateTime.UtcNow - _doneSentAt).TotalMinutes > 5;
                if (all && !_endSent)
                {
                    _endSent = true;
                    Multiplayer.SendChat("FUZZEND");
                    _log($"FUZZ everyone done ({doneCount})");
                }
                if (_endSent && Multiplayer.Players.All(p => p.Id == 0 || !p.Connected))
                {
                    Summary();
                    return true;
                }
                if (_endSent && (DateTime.UtcNow - _lastProgress).TotalSeconds > 90)
                {
                    Summary();
                    return true;
                }
            }
            if (!host && Multiplayer.Chat.Any(c => c.Text == "FUZZEND"))
            {
                Summary();
                return true;
            }
            return false;
        }

        static void Summary()
        {
            if (Sweep)
            {
                _log("SWEEP coverage: " + string.Join(", ", _sweepTotal.OrderBy(k => k.Key).Select(k => $"{k.Key} {Math.Min(_sweepAt.TryGetValue(k.Key, out var n) ? n : 0, k.Value)}/{k.Value}")) + $"; buttons pressed {_sweepButtons.Count}: {string.Join(" | ", _sweepButtons.OrderBy(x => x))}; local-change checks {MpLocalCheck.Checked}, violations {MpLocalCheck.Violations}");
            }
            if (Travel)
            {
                _log($"FUZZ travel summary: {_arrivals} arrivals, {_placesSeen.Count} places ({string.Join(", ", _placesSeen.OrderBy(x => x))}), {_eventsEntered} disturbances entered, {_avoided} avoided, {_gathers} gathers, {_mapSteps} map steps");
            }
            if (States)
            {
                _log("FUZZ states reached: " + string.Join(", ", _counts.Keys.Where(k => k.StartsWith("screen ")).Select(k => k.Substring(7)).OrderBy(k => k)));
            }
            _log($"FUZZ summary: {_mine} turns, {_fails} failures ({_failSeen.Count} kinds), noise inputs {_noiseSent}; " +
                        string.Join(", ", _counts.OrderByDescending(k => k.Value).Take(60).Select(k => $"{k.Key} {k.Value}")));
        }

        // drops (joiners)

        static bool DropAndRejoin(bool host)
        {
            if (host || !Drops || _done)
            {
                return false;
            }
            bool ownPrompt = ChaosOn && TurnActions.TurnOwner == Multiplayer.LocalId && (Game1.GameState == "reaction" || Game1.GameState == "messagereply" || Game1.GameState.StartsWith("try") || Game1.GameState == "exposition");
            if (!_dropped && Game1.GameState != "travelmenu" && (_r.Next(60 * 90) == 0 || (ownPrompt && _r.Next(60 * 20) == 0)))
            {
                _dropped = true; _droppedAt = DateTime.UtcNow;
                _log($"FUZZ dropping the connection (turn {Turn?.Name}, screen {Game1.GameState}, applied {MultiplayerGame.LastApplied})");
                Count("drop");
                Multiplayer.Net.Close();
                return true;
            }
            if (_dropped)
            {
                if ((DateTime.UtcNow - _droppedAt).TotalSeconds < 4 + _r.Next(8))
                {
                    return true;
                }
                _dropped = false;
                _rejoinUntil = DateTime.UtcNow.AddSeconds(45);
                _log("FUZZ reconnecting");
                Multiplayer.Reconnect();
                return true;
            }
            return false;
        }

        // not our turn: noise that must change nothing

        static readonly Keys[] NoiseKeys =
        {
            Keys.Escape, Keys.Tab, Keys.Space, Keys.Enter, Keys.I, Keys.M, Keys.C, Keys.T, Keys.R, Keys.G, Keys.D, Keys.V, Keys.S, Keys.P,
            Keys.B, Keys.J, Keys.N, Keys.Y, Keys.Q, Keys.E, Keys.F, Keys.H, Keys.L, Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5,
            Keys.NumPad7, Keys.NumPad9, Keys.NumPad4, Keys.NumPad6, Keys.NumPad1, Keys.NumPad3, Keys.Back, Keys.OemTilde, Keys.F1,
        };

        static void Noise(string st, bool host)
        {
            if (_frames % 9 != 0)
            {
                return;
            }
            // menus that end the session (save and exit, leave) are not part of the noise
            if (!PlayScreens.Contains(st))
            {
                if (_frames % 45 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Escape);
                }
                return;
            }
            switch (_r.Next(6))
            {
                case 0: case 1: UIPreview.InjectKeys.Add(NoiseKeys[_r.Next(NoiseKeys.Length)]); _noiseSent++; break;
                case 2: UIPreview.InjectClick = SafePoint(st); _noiseSent++; break;
                case 3: UIPreview.InjectRightClick = SafePoint(st); _noiseSent++; break;
                case 4:
                    if (st == "travelmenu" && !host && MapPing.TileAt(new Point(_r.Next(500, 1800), _r.Next(200, 1300)), out _, out _))
                    {
                        UIPreview.InjectClick = new Point(_r.Next(500, 1800), _r.Next(200, 1300));
                        Count("ping attempt");
                    }
                    break;
                default: break;
            }
        }

        // screens of the game itself (not menus)
        static readonly HashSet<string> PlayScreens = new()
        {
            "partyturn", "otherturn", "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "travelmenu",
            "gathering", "tradegui", "crafting", "charedit", "exposition", "switchtotravelexposition",
        };

        static Point SafePoint(string st)
        {
            // never the pause screen's Quit to Title (a real choice to leave, not noise)
            for (int tries = 0; tries < 20; tries++)
            {
                var p = RawPoint(st);
                if (!MultiplayerScreens.QuitBtn.Contains(p) && !MultiplayerScreens.CarryOnBtn.Contains(p))
                {
                    return p;
                }
            }
            return new Point(1280, 300);
        }

        static Point RawPoint(string st)
        {
            if (st == "travelmenu")
            {
                return new Point(_r.Next(40, 1800), _r.Next(60, 1400));
            }
            return new Point(_r.Next(20, 2540), _r.Next(20, 1420));
        }

        // our turn

        static void MyScreen(string st, bool host)
        {
            if (SweepStep(st))
            {
                return;
            }
            switch (st)
            {
                case "partyturn":
                    if (Play && Turn != null && MultiplayerGame.IsMine(Turn))
                    {
                        if (Game1.CommandBuilderStage != "none" && !InteractionWheel.IsOpen && !CombatView.TargetingOpen && _playFlow == "")
                        {
                            Unstick();
                            return;
                        }
                        PlayTurn(Turn);
                        return;
                    }
                    if (Game1.CommandBuilderStage != "none" || Game1.IsInGui)
                    {
                        Unstick();
                        return;
                    }
                    MyTurn(host);
                    return;
                case "reaction":
                    if (_r.Next(2) == 0)
                    {
                        // click a reaction (replayed clicks are where copies used to split)
                        var rects = new[] { Game1.SustainR, Game1.DuckR, Game1.JumpR, Game1.RollR, Game1.DisarmR, Game1.RedirectR, Game1.ParryR, Game1.BlockR }.Where(r => r.Width > 0).ToList();
                        if (rects.Count > 0)
                        {
                            UIPreview.InjectClick = rects[_r.Next(rects.Count)].Center;
                            Count("reaction click");
                            return;
                        }
                    }
                    Key("reaction", Keys.S, Keys.D, Keys.J, Keys.R, Keys.N, Keys.C, Keys.P, Keys.B);
                    if (_reactLogs++ < 40)
                    {
                        _log($"FUZZ react key {UIPreview.InjectKeys.LastOrDefault()} (attack on {Game1.StoredAttack?.Target?.Owner?.Name}, turn {Turn?.Name})");
                    }
                    return;
                case "messagereply": Key("messagereply", Keys.T, Keys.M, Keys.I, Keys.D, Keys.F, Keys.X, Keys.X, Keys.Escape, Keys.Space); return;
                case "trypickup": case "trydrop": case "trytake": case "tryplace":
                    if (_r.Next(3) == 0)
                    {
                        UIPreview.InjectClick = new Point(_r.Next(800, 1760), _r.Next(300, 1100));
                        Count(st + " click");
                    }
                    else
                    {
                        Key(st, Keys.Escape, Keys.Enter, Keys.D1, Keys.D2, Keys.Space);
                    }
                    return;
                case "travelmenu": MapTurn(host); return;
                case "exposition":
                    if (Travel || Play)
                    {
                        if (_r.Next(5) == 0)
                        {
                            _avoided++;
                            Key("exposition", Keys.N);
                        }
                        else
                        {
                            Key("exposition", Keys.Y);
                        }
                        return;
                    }
                    Key("exposition", Keys.Y, Keys.N, Keys.Space); return;
                case "tradegui":
                {
                    int k = _r.Next(5);
                    var me = Turn;
                    var thing = me?.Room == null ? null : (_r.Next(2) == 0 ? me.Room.Objects.FirstOrDefault(o => !(o is Door)) : me.Inventory.FirstOrDefault());
                    if (k == 0)
                    {
                        UIPreview.InjectClick = Game1.ReturnTradeButton.Hitbox.Center;
                        Count("tradegui Return");
                    }
                    else if (k == 1 && thing != null)
                    {
                        TurnActions.InterceptTrade(thing, me.Inventory.Contains(thing), _r.Next(-1, 3));
                        Count("tradegui trade");
                    }
                    else if (k == 2)
                    {
                        UIPreview.InjectClick = SafePoint(st);
                        Count(st + " click");
                    }
                    else
                    {
                        Key(st, Keys.Escape, Keys.Enter, Keys.Space, Keys.Tab);
                    }
                    return;
                }
                case "charedit" when Weird && Game1.StoredClothingButtons.Count > 0 && _r.Next(4) != 0:
                {
                    var (_, hide, dyes) = Game1.StoredClothingButtons[_r.Next(Game1.StoredClothingButtons.Count)];
                    if (_r.Next(3) == 0 || dyes.Count == 0)
                    {
                        UIPreview.InjectClick = hide.Center;
                        Count("charedit see-through toggle");
                    }
                    else
                    {
                        UIPreview.InjectClick = dyes[_r.Next(dyes.Count)].Center;
                        Count("charedit dye");
                    }
                    return;
                }
                case "triggerrupture":
                    // the rupture map: move the cursor a little, then pick a spot
                    if (_r.Next(4) == 0)
                    {
                        Key(st, Keys.Enter);
                    }
                    else
                    {
                        Key(st, Keys.R, Keys.T, Keys.D, Keys.G, Keys.C, Keys.V);
                    }
                    return;
                case "partymanagement": case "imbuementmanage":
                    if (_r.Next(3) == 0)
                    {
                        UIPreview.InjectClick = SafePoint(st);
                        Count(st + " click");
                    }
                    else
                    {
                        Key(st, Keys.Escape, Keys.Enter, Keys.Space);
                    }
                    return;
                case "gathering" when (States || Travel) && _r.Next(6) == 0:
                    Key(st, Keys.X);   // leave the gathering
                    return;
                case "gathering": case "crafting": case "charedit":
                    if (_r.Next(4) == 0)
                    {
                        UIPreview.InjectClick = SafePoint(st);
                        Count(st + " click");
                    }
                    else
                    {
                        Key(st, Keys.Escape, Keys.Enter, Keys.Space, Keys.Tab);
                    }
                    return;
                default:
                    if (++_unhandledFrames > 60 && _unhandled != st)
                    {
                        _unhandled = st;
                        _log($"note: our turn on '{st}', pressing Escape");
                    }
                    UIPreview.InjectKeys.Add(Keys.Escape);
                    return;
            }
        }

        static bool _wasOnMap;

        static bool StatesTour(Architect me)
        {
            var here = me.Room != null ? me.Room.Objects : me.Block.Objects;
            if (_tourTravel)
            {
                if (_wasOnMap)
                {
                    _tourTravel = false;
                    _wasOnMap = false;
                    _tourStep++;
                    _log("FUZZ states: back from the world map");
                    return false;
                }
                // travel together
                if (!GroupTravel.On && GroupTravel.AskFrom < 0 && _r.Next(3) == 0)
                {
                    GroupTravel.ToggleRequest();
                    Count("states ask group travel");
                    return true;
                }
                if (me.Room != null)
                {
                    Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                }
                else
                {
                    me.Move("south");
                }
                Count("states walk out");
                return true;
            }
            string target = StateTour[_tourStep % StateTour.Length];
            if (Sweep)
            {
                // sweeping
                var open = StateTour.Where(t => t != "travel" && !SweepDone(t)).ToList();
                target = open.Count > 0 ? open[_tourStep % open.Count] : "travel";
            }
            _tourStep++;
            Count("states try " + target);
            var frag = me.Inventory.FirstOrDefault(o => o.Type == "fragment");
            var jar = here.FirstOrDefault(o => o.Type == "jar");
            switch (target)
            {
                case "trydrop":
                    if (frag == null)
                    {
                        return false;
                    }
                    Game1.RunCommandWithSubjects("drop_item", new List<Entity> { frag }); return true;
                case "tryplace":
                    if (frag == null || jar == null)
                    {
                        return false;
                    }
                    Game1.RunCommandWithSubjects("place_item_in", new List<Entity> { frag, jar }); return true;
                case "trytake":
                {
                    var inside = jar?.ContainedObjects?.FirstOrDefault(o => o.Type == "fragment");
                    if (inside == null)
                    {
                        return false;
                    }
                    Game1.RunCommandWithSubjects("take_item_from", new List<Entity> { inside }); return true;
                }
                case "trypickup":
                {
                    var floor = here.FirstOrDefault(o => o.Type == "fragment");
                    if (floor == null)
                    {
                        return false;
                    }
                    Game1.RunCommandWithSubjects("pick_up_item", new List<Entity> { floor }); return true;
                }
                case "tradegui":
                {
                    var people = me.Room != null ? me.Room.Architects : me.Block.Architects;
                    var other = people.FirstOrDefault(a => a.IsAlive && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a));
                    if (other == null)
                    {
                        return false;
                    }
                    Game1.RunCommandWithSubjects("ask_trade", new List<Entity> { other }); return true;
                }
                case "crafting": Game1.RunCommandWithSubjects("craft", new List<Entity>()); return true;
                case "charedit":
                    if (!here.Any(o => o.Type == "chromaweaver"))
                    {
                        return false;
                    }
                    Game1.InInventory = true;   // (the editor's button is on the inventory view)
                    UIPreview.InjectClick = Game1.EditCharacter.Hitbox.Center; return true;
                case "partymanagement": Game1.InInventory = true; UIPreview.InjectClick = Game1.PartyManagement.Hitbox.Center; return true;
                case "imbuementmanage": Game1.InInventory = true; UIPreview.InjectClick = Game1.ManageImbuements.Hitbox.Center; return true;
                case "optionsmenu": UIPreview.InjectKeys.Add(Keys.Escape); return true;
                case "travel": _tourTravel = true; _wasOnMap = false; _tourStep--; _log("FUZZ states: heading out to the world map"); return true;
            }
            return false;
        }

        static bool TravelTurn(Architect me)
        {
            if (_arrivedTurns++ < _stayTurns)
            {
                return false; // play here a little (the usual random turn)
            }
            if (me.Room != null)
            {
                Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
            }
            else
            {
                me.Move("south");
            }
            Count("travel walk out");
            return true;
        }

        static void TravelMap(Architect leader)
        {
            var p = W.GamePlayerAssociation.ActiveParty;
            var tile = W.WorldMap[p.MapCursorX + p.MapCursorZ * W.Width];
            var here = tile.Location;
            string goal = (_travelGoal % 3) switch { 0 => "town", 1 => "event", _ => "gather" };
            _goalSteps++;
            if (_goalSteps > 30)
            {
                _log($"FUZZ travel: gave up on the {goal} goal after 30 steps");
                NextGoal();
                return;
            }
            if (goal == "gather" && here == null && Game1.StopAndGather.Visible)
            {
                _gathers++; TurnActions.TestClick(Game1.StopAndGather.Hitbox.Center); Count("travel gather"); _log("FUZZ travel: stopping to gather"); NextGoal(); return;
            }
            if (goal == "event" && here == null && Game1.StoredEvent != null)
            {
                TurnActions.TestClick(Game1.ApproachDisturbance.Hitbox.Center); Count("travel approach disturbance"); _log($"FUZZ travel: approaching a disturbance at {p.MapCursorX},{p.MapCursorZ}"); NextGoal(); return;
            }
            if (goal == "town" && here != null && (p.MapCursorX == _goalX && p.MapCursorZ == _goalZ || _goalX < 0))
            {
                // pick one of its districts
                if (_wantDistrictClicks < 0)
                {
                    _wantDistrictClicks = _r.Next(Math.Max(1, here.Districts.Count));
                }
                if (_districtClicks < _wantDistrictClicks && Game1.DistrictSwitchD.Visible)
                {
                    _districtClicks++;
                    TurnActions.TestClick(Game1.DistrictSwitchD.Hitbox.Center);
                    Count("travel next district");
                    return;
                }
                if (Game1.VisitThisLocation.Visible)
                {
                    _log($"FUZZ travel: visiting {here.Name}, district {p.MapCursorDistrict + 1} of {here.Districts.Count}");
                    TurnActions.TestClick(Game1.VisitThisLocation.Hitbox.Center); Count("travel visit"); NextGoal(); return;
                }
            }
            // steer: the nearest town other than where we just were
            if (_goalX < 0 || goal != "town")
            {
                int best = int.MaxValue; _goalX = _goalZ = -1;
                for (int z = 0; z < W.Length; z++)
                    for (int x = 0; x < W.Width; x++)
                    {
                        var t = W.WorldMap[x + z * W.Width];
                        bool fits = goal == "town" ? t.Location != null && !_placesSeen.Contains(t.Location.Name) : goal == "event" ? t.Units != null && t.Units.Count > 0 && t.Location == null : t.Location == null;
                        if (!fits)
                        {
                            continue;
                        }
                        int d = Math.Max(Math.Abs(x - p.MapCursorX), Math.Abs(z - p.MapCursorZ));
                        if ((goal == "gather" ? d >= 1 : true) && d < best)
                        {
                            best = d;
                            _goalX = x;
                            _goalZ = z;
                        }
                    }
                if (goal == "town" && _goalX < 0) // every town nearby seen: any town
                {
                    for (int z = 0, best2 = int.MaxValue; z < W.Length; z++)
                        for (int x = 0; x < W.Width; x++)
                            if (W.WorldMap[x + z * W.Width].Location != null)
                            {
                                int d = Math.Max(Math.Abs(x - p.MapCursorX), Math.Abs(z - p.MapCursorZ));
                                if (d > 0 && d < best2)
                                {
                                    best2 = d;
                                    _goalX = x;
                                    _goalZ = z;
                                }
                            }
                }
            }
            // the map doesn't cross everything
            if (p.MapCursorX == _lastCurX && p.MapCursorZ == _lastCurZ)
            {
                _wander = 4;
            }
            _lastCurX = p.MapCursorX; _lastCurZ = p.MapCursorZ;
            bool wander = _goalX < 0 || _wander-- > 0;
            int dx = wander ? _r.Next(-1, 2) : Math.Sign(_goalX - p.MapCursorX), dz = wander ? _r.Next(-1, 2) : Math.Sign(_goalZ - p.MapCursorZ);
            if (dx == 0 && dz == 0)
            {
                dx = 1;
            }
            _mapSteps++;
            TurnActions.SendMapStep(dx, dz);
            Count("travel map step");
        }

        static int _lastCurX = -1, _lastCurZ = -1, _wander;
        static void NextGoal() { _travelGoal++; _goalSteps = 0; _districtClicks = 0; _wantDistrictClicks = -1; _goalX = _goalZ = -1; }

        static void TravelArrivals()
        {
            var me = Me;
            if (me?.District == null || Game1.GameState == "travelmenu" || Game1.GameState == "gathering")
            {
                return;
            }
            if (me.District.ID == _lastDistrictId)
            {
                return;
            }
            bool first = _lastDistrictId == 0;
            _lastDistrictId = me.District.ID;
            if (first)
            {
                return;
            }
            _arrivals++; _arrivedTurns = 0; _stayTurns = 2 + _r.Next(5);
            var party = W.GamePlayerAssociation.ActiveParty;
            bool ev = party.CurrentEvent != null;
            if (ev)
            {
                _eventsEntered++;
            }
            string place = $"{me.Location?.Name} / {me.District.Name}";
            _placesSeen.Add(me.Location?.Name ?? "?");
            _log($"FUZZ travel: arrived at {place}{(ev ? " (a disturbance)" : "")}; arrivals {_arrivals}, places {_placesSeen.Count}");
            var apart = party.Architects.Where(a => a.IsAlive && a.PartyActive && a.FractalCycles == 0 && a.District != me.District).ToList();
            if (apart.Count > 0)
            {
                Fail("the party arrived split up", string.Join("; ", apart.Select(a => $"{a.Name} in {a.Location?.Name} / {a.District?.Name}")) + $" (I'm in {place})");
            }
        }

        static void Key(string where, params Keys[] keys) { var k = keys[_r.Next(keys.Length)]; UIPreview.InjectKeys.Add(k); Count($"{where} {k}"); }

        static void Unstick()
        {
            if (_r.Next(3) == 0)
            {
                UIPreview.InjectKeys.Add(Keys.Escape);
                Count("unstick escape");
                return;
            }
            Game1.CommandBuilderStage = "none"; Game1.IsInGui = false; Game1.InInventory = false; Count("unstick reset");
        }

        static void MyTurn(bool host)
        {
            var me = Turn;
            if (me == null || !MultiplayerGame.IsMine(me))
            {
                return;
            }
            _mine++;
            if (_mine % 25 == 0)
            {
                _log($"FUZZ turn {_mine}/{Turns}: {me.Name} at {me.Location?.Name} block {me.Block?.ID} room {me.Room?.ID}, energy {me.Energy:0}, applied {MultiplayerGame.LastApplied}");
            }
            int roll = _r.Next(100);
            if (Travel && TravelTurn(me))
            {
                return;
            }
            if (States && (roll < 70 || _tourTravel) && StatesTour(me))
            {
                return;
            }
            if (Weird && roll >= 95 && (me.Room != null ? me.Room.Objects : me.Block.Objects).Any(o => o.Type == "chromaweaver"))
            {
                UIPreview.InjectClick = Game1.EditCharacter.Hitbox.Center; Count("weird open appearance editor"); return;
            }
            if (Weird && roll < 75)
            {
                try
                {
                    if (roll < 55)
                    {
                        WeirdCommand(me);
                    }
                    else
                    {
                        WeirdOp(me);
                    }
                }
                catch (Exception ex) { Fail("a weird fuzz action threw", ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); }
                return;
            }
            if (LoneWalk && host)
            {
                // only the host heads for the edge and keeps pushing out
                if (me.Room != null)
                {
                    Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                }
                else
                {
                    me.Move("south");
                }
                Count("lone walk");
                return;
            }
            if (Disturb && !LoneWalk)
            {
                // head out of the district
                if (me.Room != null)
                {
                    Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                }
                else
                {
                    me.Move("south");
                }
                Count("disturb walk");
                return;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Crumbs.Mark("fuzz turn roll " + roll);
            try
            {
                if (roll < 34)
                {
                    RandomCommand(me);
                }
                else if (roll < 50)
                {
                    Walk(me);
                }
                else if (roll < 62)
                {
                    RandomOp(me);
                }
                else if (roll < 67)
                {
                    GroupTravel.ToggleRequest();
                    Count("group travel toggle");
                }
                else if (roll < 80)
                {
                    int n = _r.Next(1, 4);
                    for (int i = 0; i < n; i++)
                    {
                        if (_r.Next(3) == 0)
                        {
                            UIPreview.InjectClick = SafePoint(Game1.GameState);
                        }
                        else
                        {
                            UIPreview.InjectKeys.Add(NoiseKeys[_r.Next(NoiseKeys.Length)]);
                        }
                    }
                    Count("gui fuzz on turn");
                }
                else if (roll < 83)
                {
                    Multiplayer.SendChat("turn chat " + _mine);
                    Count("chat on turn");
                }
                else
                {
                    Game1.RunCommandWithSubjects("reposition", new List<Entity>());
                    Count("cmd reposition");
                }
            }
            catch (Exception ex) { Fail("a fuzz action threw", ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); }
            if (sw.ElapsedMilliseconds > 1500)
            {
                _log($"FUZZ slow: roll {roll} took {sw.ElapsedMilliseconds} ms; {Crumbs.Dump()}");
            }
        }

        static void WeirdEmpower(Architect a)
        {
            a.Level = Math.Max(a.Level, 9);
            a.PathOfShadowLevel = a.PathOfLifeLevel = a.PathOfDeathLevel = a.PathOfStarsLevel = a.PathOfHeatLevel = a.PathOfBodyLevel = a.PathOfRealityLevel = a.PathOfLightLevel = 8;
            foreach (var sk in W.AllSkills)
            {
                if (!a.SkillsKnown.Contains(sk))
                {
                    a.SkillsKnown.Add(sk);
                }
            }
            foreach (var sp in W.AllSpells)
            {
                if (!a.SpellsKnown.Contains(sp))
                {
                    a.SpellsKnown.Add(sp);
                }
            }
            foreach (var inv in AllInvocations)
            {
                if (!a.Invocations.Contains(inv))
                {
                    a.Invocations.Add(inv);
                }
            }
            // the appearance editor's costs
            for (int i = 0; i < 25; i++) a.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null));
            var colored = W.Materials.Values.Where(m => m.Color != null && Game1.ColorConverter.ContainsKey(m.Color)).GroupBy(m => m.Color).OrderBy(g => g.Key).Select(g => g.OrderBy(m => m.Name).First()).Take(4).ToList();
            foreach (var m in colored) a.Inventory.Add(new Object(null, "dye", new EntityList<Material> { m }, null));
            a.UpdateNames();
        }

        static void WeirdCommand(Architect me)
        {
            _weirdCmds ??= Game1.RecognizedCommands.Keys.Where(k => k != "game_menu" && !k.StartsWith("ascend")).OrderBy(k => k).ToList();
            string cmd = _weirdCmds[_weirdCursor % _weirdCmds.Count];
            int style = (_weirdCursor / _weirdCmds.Count + _r.Next(3)) % 9;
            _weirdCursor++;
            var party = W.GamePlayerAssociation.ActiveParty.Architects.ToList();
            var subjects = new List<Entity>();
            var styles = new List<string>();
            foreach (var t in Game1.RecognizedCommands[cmd].Item2)
            {
                if (string.IsNullOrWhiteSpace(t))
                {
                    continue;
                }
                Crumbs.Mark($"weird cmd {cmd} subject '{t}' style {style}");
                Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
                Game1.RelevantEntities.Clear();
                Game1.SetUpRelevantEntities(t.Trim(), subjects.LastOrDefault());
                var cands = Game1.RelevantEntities.Where(e => e != null).Distinct().ToList();
                if (cands.Count == 0)
                {
                    Count("weird: no subject for " + cmd);
                    Walk(me);
                    return;
                }
                Entity prev = subjects.LastOrDefault();
                List<Entity> pool = style switch
                {
                    0 => cands.Where(e => e == me).ToList(),
                    1 => cands.Where(e => e is Architect x && x != me && party.Contains(x)).ToList(),
                    2 => cands.Where(e => (e is Architect x && (!x.IsAlive || x.UnconsciousCycles > 0)) || (e is Object o && o.Type == "corpse")).ToList(),
                    3 => cands.Where(e => e is Object o && o.IsBodyPart).OrderBy(e => e is Object o && me.BodyParts.Contains(o) ? 1 : 0).ToList(),
                    4 => cands.Where(e => e is Object o && (party.Any(x => x.Clothing.Contains(o) || x.MainHeldObject == o || x.OffHeldObject == o) || o.ContainedObjects.Count > 0)).ToList(),
                    5 => prev != null && cands.Contains(prev) ? new List<Entity> { prev } : new List<Entity>(),
                    6 => new List<Entity> { cands[cands.Count - 1] },
                    // a stale screen: the same kind of thing, but somewhere else by the time the action applies
                    7 => t.Contains("architect") || t.Contains("target") ? W.AllHistoricalArchitects.Where(x => x.IsAlive && x.Block != me.Block).Take(40).Cast<Entity>().ToList() : new List<Entity>(),
                    _ => new List<Entity>(),
                };
                var pick = pool.Count > 0 ? pool[_r.Next(pool.Count)] : cands[_r.Next(cands.Count)];
                styles.Add(pool.Count > 0 ? StyleName(style) : "random");
                subjects.Add(pick);
            }
            Count("weird cmd " + cmd);
            foreach (var st in styles.Distinct()) Count("weird subject " + st);
            if (_mine % 10 == 0)
            {
                _log($"FUZZ weird: {cmd} [{string.Join(", ", subjects.Select((e, i) => (e?.Name ?? e?.Metadata ?? "?") + "/" + styles[i]))}]");
            }
            Game1.RunCommandWithSubjects(cmd, subjects);
        }

        static string StyleName(int s) => s switch { 0 => "self", 1 => "other player's char", 2 => "dead/unconscious", 3 => "body part", 4 => "worn/held/container", 5 => "same twice", 6 => "end of list", 7 => "far away (stale)", _ => "random" };

        static void WeirdOp(Architect me)
        {
            var party = W.GamePlayerAssociation.ActiveParty.Architects.ToList();
            var others = party.Where(x => x != me).ToList();
            var otherItem = others.SelectMany(x => x.Inventory).FirstOrDefault();
            var nearby = (me.Room?.Architects ?? me.Block?.Architects)?.Where(x => !party.Contains(x)).FirstOrDefault();
            switch (_r.Next(10))
            {
                case 0: TurnActions.InterceptOp("imbue", new { Index = new[] { -1, int.MaxValue, me.AllImbuements.Count, int.MinValue }[_r.Next(4)] }); Count("weird op imbue out of range"); break;
                case 1:
                {
                    int id = new[] { 0, -5, nearby?.ID ?? 0, me.Inventory.FirstOrDefault()?.ID ?? 0, W.EntityLedger.Keys.Max() + 50 }[_r.Next(5)];
                    TurnActions.InterceptOp("party", new { Id = id, Expunge = _r.Next(2) == 0 }); Count("weird op party bad id"); break;
                }
                case 2: TurnActions.InterceptOp("party", new { Id = me.ID, Expunge = true }); Count("weird op expunge myself"); break;
                case 3:
                {
                    var ids = new List<int>();
                    if (otherItem != null)
                    {
                        ids.Add(otherItem.ID);
                    }
                    if (me.Inventory.Count > 0)
                    {
                        var x = me.Inventory[0].ID;
                        ids.AddRange(new[] { x, x, x, x });
                    }
                    ids.Add(me.BodyParts.FirstOrDefault()?.ID ?? 0);
                    TurnActions.InterceptOp("craft", new { Recipe = new[] { -1, 99999, int.MaxValue, 0 }[_r.Next(4)], Ids = ids }); Count("weird op craft odd items"); break;
                }
                case 4: TurnActions.InterceptOp("path", new { Name = new[] { "", "nonsense", null, "Shadow" }[_r.Next(4)] }); Count("weird op bad path"); break;
                case 5:
                {
                    var thing = new Object[] { otherItem, me.BodyParts.FirstOrDefault(), me.Clothing.FirstOrDefault(), (me.Room?.Objects ?? me.Block?.Objects)?.FirstOrDefault() }[_r.Next(4)];
                    if (thing != null)
                    {
                        TurnActions.InterceptTrade(thing, _r.Next(2) == 0, new[] { -1, 0, 1, 9999 }[_r.Next(4)]);
                        Count("weird op trade odd item");
                    }
                    break;
                }
                case 6: TurnActions.InterceptOp("heal"); Count("weird op heal (any time)"); break;
                case 7: TurnActions.InterceptOp("quickescape"); TurnActions.InterceptOp("quickloot"); Count("weird op escape+loot together"); break;
                case 8: TurnActions.InterceptOp("autoturn", new { On = _r.Next(2) == 0 }); Count("weird op autoturn"); break;
                default: TurnActions.InterceptOp("imbue", new { Index = 0 }); TurnActions.InterceptOp("imbue", new { Index = 0 }); Count("weird op imbue twice"); break;
            }
        }

        static void RandomCommand(Architect me)
        {
            var all = Game1.RecognizedCommands.Keys.Where(k => k != "game_menu" && !k.StartsWith("ascend")).ToList();
            string cmd = all[_r.Next(all.Count)];
            var subjects = new List<Entity>();
            foreach (var t in Game1.RecognizedCommands[cmd].Item2)
            {
                if (string.IsNullOrWhiteSpace(t))
                {
                    continue;
                }
                Crumbs.Mark($"fuzz cmd {cmd} subject '{t}'");
                Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
                Game1.RelevantEntities.Clear();
                Game1.SetUpRelevantEntities(t.Trim(), subjects.LastOrDefault());
                var cands = Game1.RelevantEntities.Where(e => e != null).Distinct().ToList();
                if (cands.Count == 0)
                {
                    Count("no subject " + cmd);
                    Game1.RunCommandWithSubjects("reposition", new List<Entity>());
                    return;
                }
                // other players' characters and their things are fair game: that's where multiplayer breaks
                var others = cands.Where(e => e is Architect a && W.GamePlayerAssociation.ActiveParty.Architects.Contains(a) && a != me).ToList();
                subjects.Add(others.Count > 0 && _r.Next(4) == 0 ? others[_r.Next(others.Count)] : cands[_r.Next(cands.Count)]);
            }
            Count("cmd " + cmd);
            Game1.RunCommandWithSubjects(cmd, subjects);
        }

        static void Walk(Architect me)
        {
            if (me.Room != null && _r.Next(3) == 0)
            {
                Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                Count("walk leave");
                return;
            }
            Game1.AllSubjects = Game1.CollectAllSubjects(me, "none");
            Game1.RelevantEntities.Clear();
            Game1.SetUpRelevantEntities("enterable", null);
            var doors = Game1.RelevantEntities.Where(e => e != null).ToList();
            if (doors.Count > 0 && _r.Next(3) == 0)
            {
                Game1.RunCommandWithSubjects("enter", new List<Entity> { doors[_r.Next(doors.Count)] });
                Count("walk enter");
                return;
            }
            string dir = new[] { "north", "south", "east", "west", "northeast", "northwest", "southeast", "southwest" }[_r.Next(8)];
            me.Move(dir);
            Count("walk " + dir);
        }

        static void RandomOp(Architect me)
        {
            var party = W.GamePlayerAssociation.ActiveParty.Architects.ToList();
            switch (_r.Next(8))
            {
                case 0: TurnActions.InterceptOp("heal"); Count("op heal"); break;
                case 1: TurnActions.InterceptOp("quickescape"); Count("op quickescape"); break;
                case 2: TurnActions.InterceptOp("quickloot"); Count("op quickloot"); break;
                case 3: TurnActions.InterceptOp("imbue", new { Index = _r.Next(-1, Math.Max(1, me.AllImbuements.Count) + 1) }); Count("op imbue"); break;
                case 4:
                {
                    var who = party[_r.Next(party.Count)];   // including other players' characters
                    TurnActions.InterceptOp("party", new { Id = who.ID, Expunge = _r.Next(4) == 0 });
                    Count(MultiplayerGame.IsMine(who) ? "op party own" : "op party OTHER's");
                    break;
                }
                case 5: TurnActions.InterceptOp("path", new { Name = PathScreen.Paths[_r.Next(PathScreen.Paths.Length)].Name }); Count("op path"); break;
                case 6:
                {
                    var items = me.Inventory.Take(6).ToList();
                    var ids = items.Count == 0 ? new List<int>() : Enumerable.Range(0, _r.Next(1, 4)).Select(_ => items[_r.Next(items.Count)].ID).ToList();
                    TurnActions.InterceptOp("craft", new { Recipe = _r.Next(-1, 40), Ids = ids });
                    Count("op craft");
                    break;
                }
                default:
                    var thing = (me.Room?.Objects ?? me.Block?.Objects)?.FirstOrDefault(o => !(o is Door));
                    if (thing != null)
                    {
                        TurnActions.InterceptTrade(thing, _r.Next(2) == 0, _r.Next(-1, 3));
                        Count("op trade");
                    }
                    else
                    {
                        Game1.RunCommandWithSubjects("reposition", new List<Entity>());
                    }
                    break;
            }
        }

        static void MapTurn(bool host)
        {
            _wasOnMap = true;
            if (!host)
            {
                _mapSteps++;
                return;
            }
            if (Travel || Play)
            {
                TravelMap(Me);
                return;
            }
            var p = W.GamePlayerAssociation.ActiveParty;
            var here = W.WorldMap[p.MapCursorX + p.MapCursorZ * W.Width].Location;
            if (States)
            {
                // one gathering, one disturbance, then into the nearest town
                _tripSteps++;
                if (!_gatheredThisTrip && here == null && Game1.StopAndGather.Visible)
                {
                    _gatheredThisTrip = true;
                    TurnActions.TestClick(Game1.StopAndGather.Hitbox.Center);
                    Count("states map gather");
                    return;
                }
                if (!_disturbedThisTrip && Game1.StoredEvent != null && here == null)
                {
                    _disturbedThisTrip = true;
                    TurnActions.TestClick(Game1.ApproachDisturbance.Hitbox.Center);
                    Count("states map disturbance");
                    return;
                }
                if (_tripSteps > 12 && here != null && Game1.VisitThisLocation.Visible)
                {
                    _tripSteps = 0;
                    _gatheredThisTrip = _disturbedThisTrip = false;
                    TurnActions.TestClick(Game1.VisitThisLocation.Hitbox.Center);
                    Count("states map visit town");
                    return;
                }
                int sbest = int.MaxValue, sx = -1, sz = -1;
                bool wantTown = _tripSteps > 12 || _disturbedThisTrip;
                for (int z = 0; z < W.Length; z++)
                    for (int x = 0; x < W.Width; x++)
                    {
                        var t = W.WorldMap[x + z * W.Width];
                        if (wantTown ? t.Location == null : (t.Units == null || t.Units.Count == 0 || t.Location != null))
                        {
                            continue;
                        }
                        int d = Math.Max(Math.Abs(x - p.MapCursorX), Math.Abs(z - p.MapCursorZ));
                        if ((wantTown || d > 0) && d < sbest)
                        {
                            sbest = d;
                            sx = x;
                            sz = z;
                        }
                    }
                int sdx = sx < 0 ? 1 : Math.Sign(sx - p.MapCursorX), sdz = sx < 0 ? 0 : Math.Sign(sz - p.MapCursorZ);
                if (sdx == 0 && sdz == 0)
                {
                    sdx = 1;
                }
                _mapSteps++;
                TurnActions.SendMapStep(sdx, sdz);
                Count("states map step");
                return;
            }
            if (Journey && here == null && Game1.StopAndGather.Visible && _r.Next(25) == 0)
            {
                TurnActions.TestClick(Game1.StopAndGather.Hitbox.Center);
                Count("map stop and gather");
                _log("FUZZ journey: stopping to gather");
                return;
            }
            if (JourneyHome && here != null && Game1.VisitThisLocation.Visible)
            {
                TurnActions.TestClick(Game1.VisitThisLocation.Hitbox.Center);
                Count("journey: into town");
                _log("FUZZ journey: heading into " + here.Name);
                return;
            }
            if (here != null && _r.Next(3) == 0 && Game1.VisitThisLocation.Visible)
            {
                TurnActions.TestClick(Game1.VisitThisLocation.Hitbox.Center);
                Count("map visit");
                return;
            }
            // a disturbance on this tile: approach it (every player then votes on the question)
            if (Game1.StoredEvent != null && here == null && (Disturb || _r.Next(2) == 0))
            {
                TurnActions.TestClick(Game1.ApproachDisturbance.Hitbox.Center);
                Count("map approach disturbance");
                _log("FUZZ approaching a disturbance");
                return;
            }
            int dx = _r.Next(-1, 2), dz = _r.Next(-1, 2);
            if (Disturb)
            {
                // head for the nearest tile with a disturbance on it
                int best = int.MaxValue, bx = -1, bz = -1;
                for (int z = 0; z < W.Length; z++)
                    for (int x = 0; x < W.Width; x++)
                    {
                        var t = W.WorldMap[x + z * W.Width];
                        if (t.Units == null || t.Units.Count == 0 || t.Location != null)
                        {
                            continue;
                        }
                        int d = Math.Max(Math.Abs(x - p.MapCursorX), Math.Abs(z - p.MapCursorZ));
                        if (d > 0 && d < best)
                        {
                            best = d;
                            bx = x;
                            bz = z;
                        }
                    }
                if (bx >= 0)
                {
                    dx = Math.Sign(bx - p.MapCursorX);
                    dz = Math.Sign(bz - p.MapCursorZ);
                    Count("map step toward disturbance");
                }
            }
            else if (JourneyHome)
            {
                int best = int.MaxValue, bx = -1, bz = -1;
                for (int z = 0; z < W.Length; z++)
                    for (int x = 0; x < W.Width; x++)
                    {
                        if (W.WorldMap[x + z * W.Width].Location == null)
                        {
                            continue;
                        }
                        int d = Math.Max(Math.Abs(x - p.MapCursorX), Math.Abs(z - p.MapCursorZ));
                        if (d < best)
                        {
                            best = d;
                            bx = x;
                            bz = z;
                        }
                    }
                if (bx >= 0 && best > 0)
                {
                    dx = Math.Sign(bx - p.MapCursorX);
                    dz = Math.Sign(bz - p.MapCursorZ);
                }
            }
            _mapSteps++;
            if (dx == 0 && dz == 0)
            {
                dx = 1;
            }
            TurnActions.SendMapStep(dx, dz);
            Count("map step");
        }
    }
}
