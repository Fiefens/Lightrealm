using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using NetAction = Lightrealm.MultiplayerGame.NetAction;

namespace Lightrealm
{
    public static class TurnActions
    {
        static readonly HashSet<string> ReplayStates = new HashSet<string> { "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "travelmenu", "gathering", "triggerrupture" };
        // screens where it is "someone's turn"
        static readonly HashSet<string> TurnStates = new HashSet<string> { "partyturn", "triggerrupture", "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "tradegui", "crafting", "gathering", "travelmenu", "otherturn" };
        static readonly HashSet<string> OwnTurnScreens = new HashSet<string> { "tradegui", "crafting", "charedit", "partymanagement", "imbuementmanage" };
        static readonly HashSet<string> WaitStates = new HashSet<string> { "partyturn", "triggerrupture", "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "travelmenu", "gathering" };
        static bool HostScreen(string st) => st == "travelmenu" || st == "gathering" || (st == "exposition" && DisturbanceChoice);
        static bool DisturbanceChoice => Game1.GameState == "exposition" && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.CurrentEvent != null;

        static readonly HashSet<Keys> MapMoveKeys = new HashSet<Keys> { Keys.R, Keys.T, Keys.D, Keys.G, Keys.C, Keys.V, Keys.NumPad7, Keys.NumPad9, Keys.NumPad4, Keys.NumPad6, Keys.NumPad1, Keys.NumPad3 };
        static bool _awaitingOwn;
        static long _printDue;
        static KeyboardState? _injectedKeys;
        public static bool Replaying;

        // Test hook: a line about each turn decision
        public static Action<string> Trace;
        static string _lastTrace;
        static void T(string s)
        {
            if (Trace != null && s != _lastTrace)
            {
                _lastTrace = s;
                Trace(s);
            }
        }

        public static void ForgetOwnInFlight() => _awaitingOwn = false;
        public static void Reset() { _awaitingOwn = false; _printDue = 0; _injectedKeys = null; Replaying = false; }

        static Architect Current => Game1.TurnHolderWhileDrawing ?? Game1.MostRecentPartyTurnArchitect;
        static bool InGame => Multiplayer.Active && Multiplayer.Phase == "game" && Game1.GameWorld?.GamePlayerAssociation != null;

        public static int TurnOwner
        {
            get
            {
                if (HostScreen(Game1.GameState))
                {
                    return 0;
                }
                if (Game1.GameState == "otherturn" || Current == null)
                {
                    return -1;
                }
                int o = MultiplayerGame.OwnerOf(Current);
                return o < 0 ? 0 : o;   // anything in the party nobody owns is the host's
            }
        }

        static bool AutoStepPending
        {
            get
            {
                var c = Current;
                if (c == null || Game1.GameState != "partyturn")
                {
                    return false;
                }
                // the same orders Game1's party turn carries out by itself, before the player gets control
                var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                return c.EscapingStructure
                    || (party.RoomsUnsearched.Count > 0 && c.SearchRoom == null && c.CooldownCycles == 0)
                    || c.HealTryCycles > 0
                    // the loot sweep's "go to the room" step, only when Game1 really takes it
                    || (c.SearchRoom != null && c.CooldownCycles == 0 && c.Room != c.SearchRoom
                        && (c.Room != null || c.SearchRoom.Structure?.Block == c.Block))
                    // ...and its "loot the room you're in" step
                    || (c.SearchRoom != null && c.Room != null && c.Room == c.SearchRoom && c.CooldownCycles == 0)
                    || (c.NextMoveOrder != ("", null) && c.CooldownCycles == 0)
                    || FollowerWaits(c)
                    || LeaderWaits(c);
            }
        }

        static readonly HashSet<string> TurnKinds = new HashSet<string> { "cmd", "move", "enter", "heal", "quickescape", "quickloot", "path", "craft", "trade", "items", "wait", "phase", "reforge", "lorepick" };

        public static bool Stale(NetAction a)
        {
            // a Timeline claim that no longer makes sense here
            if (a.Kind == "tlclaim")
            {
                return InGame && AtWaitPoint && !Timeline.ClaimFits(a.Player, a.Actor);
            }
            // Timeline
            if (Timeline.Active && InGame && AtWaitPoint && TurnKinds.Contains(a.Kind) && a.Actor != 0 && Current?.ID != a.Actor)
            {
                if (Timeline.ClaimFits(a.Player, a.Actor) && Timeline.WouldTake(a.Actor))
                {
                    Timeline.ApplyClaim(a.Player, a.Actor);
                    return false;
                }
                return true;
            }
            // a vote that reached the host after the question was already settled
            if ((a.Kind == "dvote" || a.Kind == "dresolve") && InGame && AtWaitPoint && !DisturbanceChoice
                && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.CurrentEvent == null)
            {
                return true;
            }
            // a gathering vote cast on a screen the party has since left
            if (a.Kind == "gvote" && InGame && AtWaitPoint && !GatherVote.Fits((bool)a.Data["Leave"]))
            {
                return true;
            }
            if (!InGame || !AtWaitPoint || !TurnKinds.Contains(a.Kind) || !GroupTravel.On)
            {
                return false;
            }
            if (Current?.ID == a.Actor)
            {
                return false;
            }
            var who = Entity.EntityGetOrNull<Architect>(a.Actor);
            return who != null && who.ID != GroupTravel.LeaderId && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(who);
        }

        // A stale action of ours was dropped: we may act again
        public static void Dropped(NetAction a)
        {
            if (a.Player == Multiplayer.LocalId)
            {
                _awaitingOwn = false;
            }
            T($"dropped {a}: {(a.Kind == "tlclaim" ? Loc.En("turn_actions.the_turn_can_t_be_taken") : Timeline.Active && TurnKinds.Contains(a.Kind) ? Loc.En("turn_actions.someone_else_took_the_turn_first") : a.Kind == "dvote" || a.Kind == "dresolve" ? Loc.En("turn_actions.the_question_was_already_settled") : Loc.En("turn_actions.its_character_follows_the_group_now"))}");
        }

        static bool LeaderWaits(Architect c) =>
            GroupTravel.On && c.ID == GroupTravel.LeaderId && c.CooldownCycles == 0 && c.IsAlive && c.HoldCycles == 0 && c.UnconsciousCycles == 0
            && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(x => x != c && x.IsAlive && x.PartyActive
                && x.HoldCycles == 0 && x.UnconsciousCycles == 0 && x.NextMoveOrder != ("", null) && Game1.LoadedArchitects.Contains(x));

        static bool FollowerWaits(Architect c) =>
            GroupTravel.On && c.ID != GroupTravel.LeaderId && c.NextMoveOrder == ("", null) && c.CooldownCycles == 0
            && c.IsAlive && c.HoldCycles == 0 && c.UnconsciousCycles == 0 && c.PartyActive
            && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(c);

        static bool StaleTurnHolder(Architect c)
        {
            if (Game1.TurnHolderWhileDrawing != null || c == null)
            {
                return false;
            }
            var loaded = Game1.LoadedArchitects;
            int i = Game1.ArchitectIndex;
            if (i < 0 || i >= loaded.Count)
            {
                return false;
            }
            var due = loaded[i];
            if (Timeline.IsHeld(due))
            {
                return false; // frozen in its own past (Timeline): never the one due
            }
            return due != null && due != c && due.PartyActive && due.IsAlive && due.CooldownCycles == 0
                && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(due);
        }

        static bool TrulyWaiting
        {
            get
            {
                string st = Game1.GameState;
                if (!string.IsNullOrEmpty(Game1.StateToSwitchTo))
                {
                    return false;
                }
                bool own = OwnTurnScreens.Contains(st);
                if (st == "exposition")
                {
                    return DisturbanceChoice;
                }
                // a reaction whose defender is held or unconscious answers itself next frame
                if (st == "reaction")
                {
                    var def = Game1.Defender(Game1.StoredAttack);
                    if (Game1.StoredAttack == null || def == null || def.HoldCycles > 0 || def.UnconsciousCycles > 0)
                    {
                        return false;
                    }
                }
                if (st == "messagereply")
                {
                    var r = Current;
                    if (r == null || r.MessagesNotRespondedTo.Count() == 0 || r.HoldCycles > 0 || r.UnconsciousCycles > 0)
                    {
                        return false;
                    }
                }
                if (!WaitStates.Contains(st) && !own)
                {
                    return false;
                }
                if (st != "partyturn" && !own)
                {
                    return true;
                }
                var c = Current;
                if (StaleTurnHolder(c))
                {
                    return false;
                }
                return c != null && c.CooldownCycles == 0 && c.IsAlive && c.HoldCycles == 0 && c.UnconsciousCycles == 0 && c.PartyActive
                    && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(c) && !AutoStepPending;
            }
        }

        public static bool AtWaitPointNow => TrulyWaiting;
        public static bool AtWaitPoint => _printDue == 0 && TrulyWaiting;

        public static void PrintAtNextWait(long seq) => _printDue = seq;

        public static bool LocalCanActNow => LocalCanAct;
        public static bool LocalCanAct =>
            !InGame || (CanActIgnoringCap && Timeline.MayAct(Current));
        static bool CanActIgnoringCap =>
            Multiplayer.EveryoneConnected && MultiplayerGame.CaughtUp && TurnOwner == Multiplayer.LocalId && !_awaitingOwn && MultiplayerGame.PendingCount == 0 && TrulyWaiting;

        static bool OnlyCapped => InGame && Timeline.Free && Game1.GameState == "partyturn" && CanActIgnoringCap && !Timeline.MayAct(Current);
        static bool ButtonLocked(Button b)
        {
            // the disturbance question is everyone's
            if (DisturbanceChoice && (b == Game1.ApproachCautiously || b == Game1.AvoidTheEncounter))
            {
                return DisturbanceVote.Voted(Multiplayer.LocalId);
            }
            if (b == Game1.PickupConfirm)
            {
                return false; // the new-item card is this screen's own
            }
            if (b.GameStates.Contains("optionsmenu"))
            {
                return false;
            }
            if (b == Game1.StopAndGather)
            {
                return false; // a vote: every player answers it, the follower too
            }
            if (FreeButton(b) && FreeScreens.On)
            {
                return false; // no time at all: any time (FreeScreens)
            }
            return !(FreeButton(b) && OnlyCapped) && ((Locked && !Timeline.Free) || _waiting);
        }

        public static string CapDebug => Loc.En("turn_actions.free_st_connected_caught_owner_awaiting", ("free", Timeline.Free), ("gameState", Game1.GameState), ("everyoneConnected", Multiplayer.EveryoneConnected), ("caughtUp", MultiplayerGame.CaughtUp), ("turnOwner", TurnOwner), ("awaitingOwn", _awaitingOwn), ("pendingCount", MultiplayerGame.PendingCount), ("trulyWaiting", TrulyWaiting), ("mayAct", Timeline.MayAct(Current)), ("locked", Locked), ("waiting", _waiting), ("visible", Game1.ManageImbuements.Visible), ("inactive", Game1.ManageImbuements.Inactive));
        static bool FreeButton(Button b) => b == Game1.Inventory || b == Game1.ManageImbuements || b == Game1.PartyManagement || b == Game1.EditCharacter || b == Game1.ToggleShowImbuements || b == Game1.ShowBurdens;
        static bool FreeClick(Game1 g)
        {
            bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            if (!click)
            {
                return false;
            }
            var vm = VirtualMouse();
            return new[] { Game1.Inventory, Game1.ManageImbuements, Game1.PartyManagement, Game1.EditCharacter, Game1.ToggleShowImbuements, Game1.ShowBurdens }.Any(b => b.Visible && b.Hitbox.Contains(vm));
        }

        public static bool Locked => InGame && !Replaying && (TurnStates.Contains(Game1.GameState) || DisturbanceChoice) && Game1.GameState != "otherturn" && !LocalCanAct;   // a replayed input always goes through

        // "not your turn", steadied for the screen
        // the raw state flickers
        static bool _waitingRaw, _waiting;
        static DateTime _rawSince = DateTime.UtcNow, _lastFrame = DateTime.UtcNow;
        static float _dim;
        // 0..1: how dark the "not your turn" dim is now (it fades in and out)
        public static float Dim => _dim;
        // Not your turn (steadied): commands and buttons are shown greyed out
        public static bool ShowWaiting => _waiting;

        static bool Following => GroupTravel.On && MultiplayerGame.OwnerOf(Entity.EntityGetOrNull<Architect>(GroupTravel.LeaderId)) != Multiplayer.LocalId;

        static void UpdateWaiting()
        {
            var now = DateTime.UtcNow;
            float dt = (float)Math.Min(0.1, (now - _lastFrame).TotalSeconds);
            _lastFrame = now;
            string st = Game1.GameState;
            // only on the screens where turns are taken
            bool raw = InGame && Multiplayer.Phase == "game" && st != "travelmenu" && st != "gathering" && (TurnStates.Contains(st) || (DisturbanceChoice && DisturbanceVote.Voted(Multiplayer.LocalId)))
                       && (Following || (!LocalCanAct && (OthersTurn || st == "otherturn")));
            // Timeline exploring
            if (InGame && Timeline.Free && (st == "partyturn" || st == "otherturn"))
            {
                raw = Timeline.LocalAtCap;
            }
            if (raw != _waitingRaw)
            {
                _waitingRaw = raw;
                _rawSince = now;
            }
            // darken after it has held a short moment; brighten as soon as it's really your move
            double hold = raw ? 0.18 : (LocalCanAct ? 0.0 : 0.12);
            if ((now - _rawSince).TotalSeconds >= hold)
            {
                _waiting = raw;
            }
            if (!InGame)
            {
                _waiting = false;
                _dim = 0;
                return;
            }
            _dim = Math.Clamp(_dim + (_waiting ? 1 : -1) * dt / 0.3f, 0f, 1f);   // a 0.3 s fade
        }

        public static bool OthersTurn => InGame && (TurnOwner != Multiplayer.LocalId || !Multiplayer.EveryoneConnected);

        public static KeyboardState Keyboard => _injectedKeys ?? (MultiplayerFuzz.On ? new KeyboardState(UIPreview.HeldKeys.ToArray()) : UIPreview.HeldKeys.Count == 0 ? Microsoft.Xna.Framework.Input.Keyboard.GetState()
            : new KeyboardState(Microsoft.Xna.Framework.Input.Keyboard.GetState().GetPressedKeys().Concat(UIPreview.HeldKeys).ToArray()));

        // every frame
        static DateTime _inFlightSince = DateTime.MaxValue;
        static void UnstickOwnInFlight()
        {
            bool stuck = _awaitingOwn && MultiplayerGame.PendingCount == 0 && MultiplayerGame.CaughtUp && Multiplayer.EveryoneConnected
                         && TurnOwner == Multiplayer.LocalId && string.IsNullOrEmpty(Game1.StateToSwitchTo);
            if (!stuck)
            {
                _inFlightSince = DateTime.MaxValue;
                return;
            }
            if (_inFlightSince == DateTime.MaxValue)
            {
                _inFlightSince = DateTime.UtcNow;
                return;
            }
            if ((DateTime.UtcNow - _inFlightSince).TotalSeconds < 6)
            {
                return;
            }
            T(Loc.En("turn_actions.unstuck_own_action_marked_in_flight", ("capDebug", CapDebug)));
            _awaitingOwn = false;
            _inFlightSince = DateTime.MaxValue;
        }

        public static void Gate(Game1 g)
        {
            Replaying = false;      // a replayed input lasts exactly one frame
            UpdateWaiting();
            if (_swallowedRaw is MouseState raw)
            {
                Game1.previousMouseState = raw;
                _swallowedRaw = null;
            }
            Crumbs.Mark("gate");
            // a replayed input always reaches the buttons
            Button.TurnLocked = Multiplayer.Active ? (b => !Replaying && ButtonLocked(b)) : null;
            if (!InGame)
            {
                return;
            }
            UnstickOwnInFlight();

            MultiplayerGame.Pump(g);   // may inject a replayed input for this frame
            if (Replaying)
            {
                return;
            }

            ClearLocalBlockers(g);
            if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Current != null && FollowerWaits(Current))
            {
                Current.CooldownCycles = 5;   // a short wait, like repositioning
                Game1.IncrementAndCycleWorld();
                return;
            }
            if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Current != null && LeaderWaits(Current))
            {
                Current.CooldownCycles = 1;   // until the followers have taken the last step
                Game1.IncrementAndCycleWorld();
                // back to the turn loop
                if (Game1.GameState == "partyturn")
                {
                    Game1.GameState = "otherturn";
                }
                return;
            }
            FlushPrint();
            if (Game1.CloseItemCard(g))
            {
                Swallow(g);
                return;
            }
            if (Game1.ClickUsed)
            {
                Swallow(g);
                return;
            }
            // stopping to gather / leaving the gathering
            if ((Game1.GameState == "travelmenu" || Game1.GameState == "gathering") && string.IsNullOrEmpty(Game1.StateToSwitchTo) && !_awaitingOwn)
            {
                bool leave = Game1.GameState == "gathering";
                bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
                var vm = VirtualMouse();
                bool ctrl = Keyboard.IsKeyDown(Keys.LeftControl);
                bool ask = leave ? (g.KeysNewlyPressed.Contains(Keys.X) && !GatherScreen.Swinging) || (click && GatherScreen.LeaveHitbox.Contains(vm) && !GatherScreen.Swinging)
                                 : (g.KeysNewlyPressed.Contains(Keys.S) && !ctrl) || (click && Game1.StopAndGather.Visible && Game1.StopAndGather.Hitbox.Contains(vm));
                if (ask && GatherVote.Fits(leave))
                {
                    Send("gvote", Game1.GameState, new { Leave = leave });
                    Swallow(g);
                    return;
                }
            }
            if (Game1.GameState == "travelmenu" && !Multiplayer.IsHost)
            {
                PingFromMap(g);
                Swallow(g);
                return;
            }
            // a disturbance found on the map
            if (DisturbanceChoice && !Replaying)
            {
                bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
                var vm = VirtualMouse();
                bool yes = g.KeysNewlyPressed.Contains(Keys.Y) || (click && Game1.ApproachCautiously.Hitbox.Contains(vm));
                bool no = g.KeysNewlyPressed.Contains(Keys.N) || (click && Game1.AvoidTheEncounter.Hitbox.Contains(vm));
                if ((yes || no) && string.IsNullOrEmpty(Game1.StateToSwitchTo) && !DisturbanceVote.Voted(Multiplayer.LocalId) && !_awaitingOwn)
                {
                    Send("dvote", "exposition", new { Yes = yes });
                }
                Swallow(g);   // the screen itself only ever acts on the vote's outcome
                return;
            }
            // gathering
            if (Game1.GameState == "gathering")
            {
                return;
            }
            // the no-time screens
            bool freeClick = FreeScreens.On && FreeClick(g);
            if (Locked && freeClick)
            {
                g.KeysNewlyPressed.Clear(); // only the click on the free button goes through
            }
            if (Locked && !freeClick && !(OnlyCapped && FreeClick(g)))
            {
                TryTimelineClaim(g);
                Swallow(g);
                return;
            }
            // Timeline: the keys of the press that took the turn, now that it's ours
            if (Timeline.Active && Game1.GameState == "partyturn" && LocalCanAct)
            {
                if (Timeline.TakeKeys() is List<Keys> back)
                {
                    foreach (var k in back)
                    {
                        if (!g.KeysNewlyPressed.Contains(k))
                        {
                            g.KeysNewlyPressed.Add(k);
                        }
                    }
                }
                // ...and the click, as a fresh press where it was made
                if (Timeline.TakeClick() is (int cx, int cy, bool rightClick))
                {
                    var c = Game1.currentMouseState;
                    var up = ButtonState.Released; var down = ButtonState.Pressed;
                    Game1.previousMouseState = new MouseState(cx, cy, c.ScrollWheelValue, up, up, up, up, up, c.HorizontalScrollWheelValue);
                    Game1.currentMouseState = new MouseState(cx, cy, c.ScrollWheelValue, rightClick ? up : down, up, rightClick ? down : up, up, up, c.HorizontalScrollWheelValue);
                }
            }

            // our turn on a replayed screen: send what was pressed instead of acting on it here
            if (ReplayStates.Contains(Game1.GameState) && string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
                var keys = g.KeysNewlyPressed.Where(k => k != Keys.OemTilde).ToList();   // Escape too: it cancels these screens
                if (Game1.GameState == "travelmenu")
                {
                    // the map's moves are their own action
                    var vm = VirtualMouse();
                    click = click && Game1.Buttons.Any(b => b.Visible && b.Hitbox.Contains(vm));
                    keys.RemoveAll(k => MapMoveKeys.Contains(k));
                }
                // a click on one of these screens' options travels as the option's own key
                if (click && OptionKey(Game1.GameState, VirtualMouse()) is Keys k)
                {
                    keys.Insert(0, k);
                    click = false;
                }
                // ...and a click elsewhere on such a prompt only counts on a real button
                if (click && IsOptionScreen(Game1.GameState) && !Game1.Buttons.Any(b => b.Visible && b.Hitbox.Contains(VirtualMouse())))
                {
                    click = false;
                }
                if (Game1.GameState == "reaction" && (click || keys.Count > 0))
                {
                    T(Loc.En("turn_actions.reaction_input_from_this_copy_keys", ("T", string.Join(",", keys)), ("click", click)));
                }
                if (click || keys.Count > 0)
                {
                    var m = VirtualMouse();
                    var kb = Microsoft.Xna.Framework.Input.Keyboard.GetState();
                    var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                    Send("input", Game1.GameState, new InputFrame
                    {
                        Keys = keys.Select(k => (int)k).ToList(), Click = click, X = m.X, Y = m.Y,
                        Held = kb.GetPressedKeys().Where(k => k == Keys.LeftShift || k == Keys.RightShift || k == Keys.LeftControl || k == Keys.RightControl || k == Keys.LeftAlt || k == Keys.RightAlt).Select(k => (int)k).ToList(),
                        CursorX = party.MapCursorX, CursorZ = party.MapCursorZ, CursorDistrict = party.MapCursorDistrict,
                    });
                    Swallow(g);
                    g.KeysNewlyPressed.Clear();
                }
                else if (IsOptionScreen(Game1.GameState))
                {
                    Swallow(g); // nothing sent: nothing acts here alone either
                }
            }
        }

        static void ClearLocalBlockers(Game1 g)
        {
            // trade, crafting and character edit are the turn-taker's own screens
            if (OwnTurnScreens.Contains(Game1.GameState) && !(FreeScreens.On && FreeScreens.Is(Game1.GameState)) && Game1.GameState != "charedit" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && (Current == null || !MultiplayerGame.IsMine(Current)))
            {
                if (Game1.GameState == "crafting" && Current != null)
                {
                    Current.Crafting = false;
                }
                Game1.GameState = "partyturn";
                Game1.IsInGui = false;
                return;
            }
            if (Game1.GameState != "partyturn")
            {
                return;
            }
            if (AutoStepPending)
            {
                if (Game1.CommandBuilderStage != "none")
                {
                    Game1.CommandBuilderStage = "none";
                    Game1.SelectedCommand = "";
                    Game1.SelectedEntities.Clear();
                    Game1.CurrentSubjectIndex = 0;
                }
                Game1.IsInGui = false;
                g.KeysNewlyPressed.Remove(Keys.Escape);
            }
            else if (Game1.IsInGui && OthersTurn)
            {
                Game1.IsInGui = false;
            }
        }

        static void TryTimelineClaim(Game1 g)
        {
            if (!Timeline.Active || _awaitingOwn || !Multiplayer.EveryoneConnected || !MultiplayerGame.CaughtUp || MultiplayerGame.PendingCount > 0)
            {
                return;
            }
            if (Game1.GameState != "partyturn" || !TrulyWaiting || TurnOwner == Multiplayer.LocalId || MultiplayerScreens.ChatOpen)
            {
                return;
            }
            var keys = Timeline.ClaimKeys(g.KeysNewlyPressed);
            var m = Game1.currentMouseState;
            bool left = Game1.previousMouseState.LeftButton == ButtonState.Released && m.LeftButton == ButtonState.Pressed;
            bool right = Game1.previousMouseState.RightButton == ButtonState.Released && m.RightButton == ButtonState.Pressed;
            if (keys.Count == 0 && !left && !right)
            {
                return;
            }
            var who = Timeline.ClaimCandidate(Multiplayer.LocalId);
            if (who == null || (!Timeline.IsHeld(who) && !Timeline.MayAct(who)))
            {
                return; // nothing to take (combat, or at the cap)
            }
            Timeline.KeepKeys(keys);
            if (left || right)
            {
                Timeline.KeepClick(m.X, m.Y, right);
            }
            OnSend?.Invoke("tlclaim", "partyturn", LocalCanAct);
            T(Loc.En("turn_actions.claim_from_this_copy_keys_left", ("T", string.Join(",", keys)), ("left", left), ("right", right), ("X", m.X), ("Y", m.Y), ("injectClick", UIPreview.InjectClick), ("injectRightClick", UIPreview.InjectRightClick)));
            _awaitingOwn = true;
            MultiplayerGame.Submit("tlclaim", who.ID, "partyturn", new { });
        }

        public static void SendAutoHeal(Architect who, bool on)
        {
            if (!InGame)
            {
                who.AutoHeal = on;
                return;
            }
            MultiplayerGame.Submit("autoheal", who.ID, Game1.GameState, new { Id = who.ID, On = on });
        }

        public static void TestClaim()
        {
            if (!Timeline.Active || _awaitingOwn || !Multiplayer.EveryoneConnected || !MultiplayerGame.CaughtUp || MultiplayerGame.PendingCount > 0)
            {
                return;
            }
            if (Game1.GameState != "partyturn" || !TrulyWaiting || TurnOwner == Multiplayer.LocalId)
            {
                return;
            }
            var who = Timeline.ClaimCandidate(Multiplayer.LocalId);
            if (who == null || (!Timeline.IsHeld(who) && !Timeline.MayAct(who)))
            {
                return;
            }
            _awaitingOwn = true;
            MultiplayerGame.Submit("tlclaim", who.ID, "partyturn", new { });
        }

        static void Swallow(Game1 g)
        {
            g.KeysNewlyPressed.RemoveAll(k => k != Keys.Escape);
            var c = Game1.currentMouseState;
            _swallowedRaw = c;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
        }
        static MouseState? _swallowedRaw;

        public static Action<string, string, bool> OnSend;

        static void Send(string kind, string state, object data)
        {
            OnSend?.Invoke(kind, state, LocalCanAct);
            _awaitingOwn = true;
            MultiplayerGame.Submit(kind, Current?.ID ?? 0, state, data);
        }

        public sealed class InputFrame
        {
            public List<int> Keys; public bool Click; public int X, Y; public List<int> Held;
            public int CursorX, CursorZ, CursorDistrict;
        }

        // interception (called from the game)
        static bool ShouldIntercept(Architect executor) => PlayerOrder(executor) && MultiplayerGame.IsMine(executor);   // a copy only ever sends its own player's characters' actions

        static bool PlayerOrder(Architect executor) =>
            InGame && !MultiplayerGame.Applying && !Replaying && executor != null && executor == Current
            && (Game1.GameState == "partyturn" || Game1.GameState == "tradegui" || Game1.GameState == "charedit")
            && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(executor);

        static bool OthersOrder(Architect executor, string what)
        {
            if (!PlayerOrder(executor) || MultiplayerGame.IsMine(executor))
            {
                return false;
            }
            T(Loc.En("turn_actions.dropped_for_another_player_s_character", ("what", what), ("executor", executor.Name)));
            return true;
        }

        public static bool InterceptCommand(Architect executor, string commandId, List<Entity> subjects, string original)
        {
            if (InGame && !MultiplayerGame.Applying && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(executor))
            {
                T(Loc.En("turn_actions.command_by_turn_cycle_caught", ("commandId", commandId), ("executor", executor?.Name), ("current", Current?.Name), ("gameState", Game1.GameState), ("cycle", Game1.GameWorld.Cycle), ("shouldIntercept", ShouldIntercept(executor))));
            }
            if (OthersOrder(executor, commandId))
            {
                return true;
            }
            if (!ShouldIntercept(executor))
            {
                return false;
            }
            if (commandId == "ascend" || commandId.StartsWith("ascend"))
            {
                Game1.MakeLocalObservation(Loc.S("turn_actions.ascension_is_not_available_in_multiplayer"), UITheme.Notice, new EntityList<Entity>());
                return true;
            }
            if (!LocalCanAct)
            {
                T(Loc.En("turn_actions.dropped_not_allowed_to_act_now", ("commandId", commandId)));
                return true;
            } // our own action is still on its way, or it isn't our turn yet
            var subs = subjects ?? new List<Entity>();
            // helper entities that exist only on this screen travel as their name
            Send("cmd", Game1.GameState, new { Cmd = commandId, Ids = subs.Select(e => e?.ID ?? 0).ToList(), Metas = subs.Select(e => e != null && e.ID < 0 ? e.Metadata : null).ToList(), Text = original ?? "" });
            return true;
        }

        public static bool InterceptMove(Architect a, string direction)
        {
            Crumbs.Mark($"move {a?.Name} {direction} intercept={ShouldIntercept(a)}");
            if (OthersOrder(a, "move " + direction))
            {
                return true;
            }
            if (!ShouldIntercept(a))
            {
                return false;
            }
            if (!LocalCanAct)
            {
                return true; // not allowed to act now: nothing is sent
            }
            Send("move", Game1.GameState, new { Dir = direction });
            return true;
        }

        public static bool InterceptEnter(Architect a, Entity subject, bool orderedTo)
        {
            if (subject != null && OthersOrder(a, "enter"))
            {
                return true;
            }
            if (!ShouldIntercept(a) || subject == null)
            {
                return false;
            }
            if (!LocalCanAct)
            {
                return true; // not allowed to act now: nothing is sent
            }
            Send("enter", Game1.GameState, new { Id = subject.ID, Ordered = orderedTo });
            return true;
        }

        public static bool InterceptOp(string op, object data = null)
        {
            if (!InGame || MultiplayerGame.Applying)
            {
                return false;
            }
            // sweeping a building is the party's call (SweepVote): the button asks for it
            if (op == "quickloot")
            {
                if (SweepVote.Ask(Current) && !_awaitingOwn)
                {
                    Send("svote", Game1.GameState, new { });
                }
                return true;
            }
            // imbuement / party toggles take no time
            if (op == "imbue" || op == "party" || op == "dropunused")
            {
                var who = FreeScreens.Owner ?? MultiplayerGame.OwnCharacter();
                if (who != null && MultiplayerGame.IsMine(who))
                {
                    MultiplayerGame.Submit(op, who.ID, Game1.GameState, data ?? new { });
                }
                return true;
            }
            if (!LocalCanAct)
            {
                return true;
            }
            Send(op, Game1.GameState, data ?? new { });
            return true;
        }

        public static void TestClick(Point at)
        {
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
            Send("input", Game1.GameState, new InputFrame { Keys = new List<int>(), Held = new List<int>(), Click = true, X = at.X, Y = at.Y, CursorX = party.MapCursorX, CursorZ = party.MapCursorZ, CursorDistrict = party.MapCursorDistrict });
        }

        public static void SendMapStep(int dx, int dz)
        {
            if (!InGame || !LocalCanAct)
            {
                return;
            }
            Send("mapstep", "travelmenu", new { X = dx, Z = dz });
        }

        public static void SendPersuade(int byId, bool won)
        {
            if (InGame)
            {
                MultiplayerGame.Submit("persuade", byId, Game1.GameState, new { By = byId, Won = won });
            }
        }
        public static void SendConfront(int byId, string choice)
        {
            if (InGame)
            {
                MultiplayerGame.Submit("confront", byId, Game1.GameState, new { By = byId, Choice = choice });
            }
        }
        public static void SendDrift(int byId, string op, int index, string key)
        {
            if (InGame)
            {
                MultiplayerGame.Submit("drift", byId, Game1.GameState, new { By = byId, Op = op, Index = index, Key = key });
            }
        }

        public static void SendGather(int key, float mult, bool missed)
        {
            if (!InGame)
            {
                return;
            }
            Send("gather", "gathering", new { Key = key, Mult = mult, Missed = missed });
        }

        public static bool InterceptCharEdit(Object clothing, string kind, string color)
        {
            if (!InGame || MultiplayerGame.Applying)
            {
                return false;
            }
            // the editor's own character
            var who = MultiplayerGame.ViewCharacter() ?? Current;
            if (who == null || !MultiplayerGame.IsMine(who))
            {
                return true;
            }
            MultiplayerGame.Submit("charedit", who.ID, "charedit", new { Id = clothing.ID, Kind = kind, Color = color });
            return true;
        }

        public static bool InterceptItems(string kind, int count, Architect actor)
        {
            if (!InGame || MultiplayerGame.Applying || Replaying || actor == null)
            {
                return false;
            }
            if (OthersOrder(actor, "items " + kind))
            {
                return true;
            }
            if (!ShouldIntercept(actor))
            {
                return false;
            }
            if (!LocalCanAct)
            {
                return true;
            }
            string type = kind == "pickup" ? actor.TryPickUpItemType : kind == "drop" ? actor.TryDropItemType : actor.TryTakeItemType;
            var mats = kind == "pickup" ? actor.TryPickUpMaterials : kind == "drop" ? actor.TryDropMaterials : actor.TryTakeMaterials;
            Send("items", Game1.GameState, new { Kind = kind, Count = count, Type = type ?? "", Mats = mats.Select(m => m.ID).ToList(), Container = actor.SelectedContainer?.ID ?? 0 });
            return true;
        }

        // the trade screen moving items: true = caught
        public static bool InterceptTrade(Object obj, bool fromInventory, int amount)
        {
            if (!InGame || MultiplayerGame.Applying)
            {
                return false;
            }
            if (!LocalCanAct)
            {
                return true; // not our turn: nothing is sent (like every other action)
            }
            Send("trade", "tradegui", new { Id = obj.ID, FromInventory = fromInventory, Amount = amount });
            return true;
        }

        // applying
        public static bool CanApply(NetAction a)
        {
            if (_printDue != 0)
            {
                return false;
            }
            // a no-time screen open over the shared one
            if (FreeScreens.On && FreeScreens.Is(Game1.GameState) && FreeScreens.Under != null)
            {
                return false;
            }
            if (a.Kind != "gather" && !TrulyWaiting)
            {
                return false;
            }
            string st = Game1.GameState;
            switch (a.Kind)
            {
                case "input":
                    if (st != a.State)
                    {
                        return false;
                    }
                    return HostScreen(a.State) || Current?.ID == a.Actor;
                case "gather":
                    return st == "gathering";
                case "mapstep":
                    return st == "travelmenu" && TrulyWaiting;
                case "craft":
                    return (st == "partyturn" || st == "crafting") && Current?.ID == a.Actor;
                case "trade":
                    return (st == "partyturn" || st == "tradegui") && Current?.ID == a.Actor;
                case "heal": case "quickescape": case "quickloot": case "path": case "lorepick": case "autoturn": case "wait":
                    return (st == "partyturn" || st == a.State) && Current?.ID == a.Actor;
                case "tlclaim":
                    return Timeline.PartyScreen(st);   // any party turn, or the turn-holder's own screen over it
                case "grouptravel":
                    return WaitStates.Contains(st) || DisturbanceChoice;   // not anyone's move
                case "dvote": case "dresolve":
                    return DisturbanceChoice;
                case "gvote":
                    return st == "travelmenu" || st == "gathering";
                case "charedit":   // cosmetic, anyone's, any time: wherever every copy is waiting
                case "imbue": case "party": case "dropunused":   // take no time at all
                case "wvote":
                case "svote":
                case "autoheal":
                case "persuade":
                case "confront":
                case "drift":
                    return WaitStates.Contains(st) || OwnTurnScreens.Contains(st);
                case "test":
                    return MpScenarios.On && (WaitStates.Contains(st) || OwnTurnScreens.Contains(st));   // test setup (MpScenarios): wherever every copy waits
                case "carryon": case "giveback":
                    return WaitStates.Contains(st) || OwnTurnScreens.Contains(st) || DisturbanceChoice;   // not anyone's move: wherever every copy is waiting
                default:
                    // the actor's turn, on the screen where turns are taken
                    return (st == "partyturn" || st == a.State) && Current?.ID == a.Actor;
            }
        }

        public static string WhyNot(NetAction a)
        {
            var c = Current;
            return (Loc.En("turn_actions.screen_turn_cooldown", ("gameState", Game1.GameState), ("T", (string.IsNullOrEmpty(Game1.StateToSwitchTo) ? "" : " -> " + Game1.StateToSwitchTo)), ("c", c?.Name), ("cooldownCycles", c?.CooldownCycles)) + " ") +
                   (Loc.En("turn_actions.needs_s_turn_on_automatic_step", ("T", (a.Actor == 0 ? "any" : Entity.EntityGet<Architect>(a.Actor)?.Name)), ("state", a.State), ("autoStepPending", AutoStepPending)) + " ") +
                   (Loc.En("turn_actions.fingerprint_due_popup_builder_waiting", ("printDue", _printDue), ("isInGui", Game1.IsInGui), ("commandBuilderStage", Game1.CommandBuilderStage), ("trulyWaiting", TrulyWaiting)) + " ") +
                   Loc.En("turn_actions.alive_hold_uncon_active_inparty_receiving", ("isAlive", c?.IsAlive), ("holdCycles", c?.HoldCycles), ("unconsciousCycles", c?.UnconsciousCycles), ("partyActive", c?.PartyActive), ("contains", c != null && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(c)), ("receiving", MultiplayerGame.Receiving));
        }

        public static void Apply(NetAction a)
        {
            var g = MultiplayerGame.G;
            var w = Game1.GameWorld;
            var actor = Current;
            if (a.Player == Multiplayer.LocalId && a.Kind != "grouptravel")
            {
                _awaitingOwn = false;
            }
            GroupTravel.BeforeAction(a, actor);
            if (TurnKinds.Contains(a.Kind))
            {
                Timeline.Acting(actor); // acting in the present: the world moves for you now
            }
            // anything but another step means they're not pushing out of the district any more
            if (actor != null && a.Kind != "move" && TurnKinds.Contains(a.Kind))
            {
                actor.TryingToTravel = false;
            }
            switch (a.Kind)
            {
                case "cmd":
                {
                    string cmd = (string)a.Data["Cmd"];
                    var ids = a.Data["Ids"].ToObject<List<int>>();
                    var metas = a.Data["Metas"]?.ToObject<List<string>>() ?? new List<string>();
                    var subjects = ids.Select((id, k) => id < 0 && k < metas.Count && metas[k] != null ? Entity.Transient(metas[k]) : id == 0 ? null : Entity.EntityGetOrNull<Entity>(id)).ToList();
                    if (subjects.Any(s => s == null))
                    {
                        Multiplayer.Notice(Loc.S("turn_actions.couldn_t_find_something_used_the", ("actor", actor.Name)));
                        break;
                    }
                    Timeline.BeforeCommand(actor, cmd, subjects);   // touching something physical from the past
                    actor.LastCommand = cmd;
                    actor.LastEntities = new List<Entity>(subjects);
                    int cdBefore = actor.CooldownCycles;
                    bool ran = CommandProcessor.RunCommand(actor, cmd, subjects, Game1.LoadedArchitects, w, Game1.r, (string)a.Data["Text"] ?? "");
                    T(Loc.En("turn_actions.cmd_by_returned_cd_energy_catchup", ("seq", a.Seq), ("cmd", cmd), ("actor", actor.Name), ("ran", ran), ("cdBefore", cdBefore), ("cooldownCycles", actor.CooldownCycles), ("energy", $"{actor.Energy:0.#}"), ("catchUp", Timeline.CatchUp), ("isHeld", Timeline.IsHeld(actor)), ("gameState", Game1.GameState), ("blindCycles", actor.BlindCycles), ("applying", MultiplayerGame.Applying)));
                    if (actor.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    break;
                }
                case "move":
                    actor.Move((string)a.Data["Dir"]);
                    GroupTravel.AfterMove(actor, (string)a.Data["Dir"]);
                    if (actor.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    break;
                case "enter":
                {
                    var target = Entity.EntityGetOrNull<Entity>((int)a.Data["Id"]);
                    if (target == null)
                    {
                        break;
                    }
                    actor.Enter(target, (bool)a.Data["Ordered"]);
                    if (actor.CooldownCycles > 0)
                    {
                        Game1.IncrementAndCycleWorld();
                    }
                    break;
                }
                case "charedit":   // the sender's own character
                    Game1.CharEditApply(Entity.EntityGetOrNull<Architect>(a.Actor), Entity.EntityGetOrNull<Object>((int)a.Data["Id"]), (string)a.Data["Kind"], (string)a.Data["Color"]);
                    break;
                case "trade":
                {
                    var obj = Entity.EntityGetOrNull<Object>((int)a.Data["Id"]);
                    if (obj == null || actor.Room == null)
                    {
                        break;
                    }
                    bool fromInv = (bool)a.Data["FromInventory"];
                    g.TradeSendItem(obj, fromInv ? actor.Inventory : actor.Room.Objects, fromInv ? actor.Room.Objects : actor.Inventory, (int)a.Data["Amount"]);
                    break;
                }
                case "input":
                {
                    var f = a.Data.ToObject<InputFrame>();
                    var party = w.GamePlayerAssociation.ActiveParty;
                    if (a.State == "travelmenu")
                    {
                        party.MapCursorX = f.CursorX;
                        party.MapCursorZ = f.CursorZ;
                        party.MapCursorDistrict = f.CursorDistrict;
                    }
                    g.KeysNewlyPressed.Clear();
                    g.KeysNewlyPressed.AddRange(f.Keys.Select(k => (Keys)k));
                    _injectedKeys = new KeyboardState(f.Held.Select(k => (Keys)k).ToArray());
                    int vx = f.X;
                    int vy = f.Y;
                    float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
                    int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
                    var real = new Point((int)Math.Round(vx * sx + ox), (int)Math.Round(vy * sy + oy));
                    var c = Game1.currentMouseState;
                    Game1.previousMouseState = new MouseState(real.X, real.Y, c.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
                    Game1.currentMouseState = new MouseState(real.X, real.Y, c.ScrollWheelValue, f.Click ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
                    Replaying = true;   // the screen's own code runs on it this frame
                    break;
                }
                case "grouptravel":
                    GroupTravel.Apply(a);
                    break;
                case "gvote":
                    GatherVote.Cast(g, a.Player, (bool)a.Data["Leave"]);
                    break;
                case "svote":
                    SweepVote.Cast(a.Player);
                    break;
                case "wvote":
                    WaitControl.ApplyVote(a.Player, a.Actor, (string)a.Data["Op"], (int)a.Data["Cycles"]);
                    break;
                case "wait":
                    WaitControl.Apply(actor, (int)a.Data["Cycles"]);
                    break;
                case "test":
                    MpScenarios.ApplySetup(a);
                    break;
                case "dresolve":
                    DisturbanceVote.Resolved();
                    g.KeysNewlyPressed.Clear();
                    g.KeysNewlyPressed.Add((bool)a.Data["Yes"] ? Keys.Y : Keys.N);
                    Replaying = true;
                    break;
                case "tlclaim": Timeline.ApplyClaim(a.Player, a.Actor); break;
                case "items":
                {
                    string kind = (string)a.Data["Kind"], type = (string)a.Data["Type"];
                    var mats = new EntityList<Material>();
                    foreach (var id in a.Data["Mats"].ToObject<List<int>>())
                    {
                        var m = Entity.EntityGetOrNull<Material>(id);
                        if (m != null)
                        {
                            mats.Add(m);
                        }
                    }
                    int count = (int)a.Data["Count"];
                    if (kind == "pickup")
                    {
                        actor.TryPickUpItemType = type;
                        actor.TryPickUpMaterials = mats;
                        g.PickUpItems(count);
                        actor.TryPickUpItemType = "";
                        actor.TryPickUpMaterials = new EntityList<Material>();
                    }
                    else if (kind == "drop")
                    {
                        actor.TryDropItemType = type;
                        actor.TryDropMaterials = mats;
                        g.DropItems(count);
                        actor.TryDropItemType = "";
                        actor.TryDropMaterials = new EntityList<Material>();
                    }
                    else if (kind == "take")
                    {
                        var box = Entity.EntityGetOrNull<Object>((int)a.Data["Container"]);
                        if (box == null)
                        {
                            break;
                        }
                        actor.SelectedContainer = box; actor.TryTakeItemType = type; actor.TryTakeMaterials = mats;
                        g.TakeItems(count);
                    }
                    break;
                }
                case "carryon": MultiplayerGame.ApplyCarryOn(a, false); break;
                case "giveback": MultiplayerGame.ApplyCarryOn(a, true); break;
                case "persuade":
                    if (Persuasion.Waiting.TryGetValue((int)a.Data["By"], out var pp) && MultiplayerGame.OwnerOf(Entity.EntityGetOrNull<Architect>(pp.By)) == a.Player)
                    {
                        Persuasion.Resolve((int)a.Data["By"], (bool)a.Data["Won"]);
                    }
                    break;
                case "confront":
                    if (Persuasion.Waiting.TryGetValue((int)a.Data["By"], out var cp) && MultiplayerGame.OwnerOf(Entity.EntityGetOrNull<Architect>(cp.By)) == a.Player)
                    {
                        Persuasion.ResolveConfront((int)a.Data["By"], (string)a.Data["Choice"]);
                    }
                    break;
                case "drift":
                    DriftDirector.ApplyNet(a.Player, (int)a.Data["By"], (string)a.Data["Op"], (int)a.Data["Index"], (string)a.Data["Key"]);
                    break;
                case "autoheal":
                {
                    var who = Entity.EntityGetOrNull<Architect>((int)a.Data["Id"]);
                    if (who != null && MultiplayerGame.OwnerOf(who) == a.Player)
                    {
                        who.AutoHeal = (bool)a.Data["On"];
                    }
                    break;
                }
                case "autoturn":
                    Game1.AutoTurnOn = (bool)a.Data["On"];
                    Game1.ToggleAutoTurnOn.Text = Game1.AutoTurnOn ? Loc.EnLabel("button.auto_enable_x") : Loc.EnLabel("button.auto_enable");
                    break;
                case "dvote":
                {
                    var outcome = DisturbanceVote.Cast(a.Player, (bool)a.Data["Yes"]);
                    if (outcome != null)
                    {
                        // every copy answers the screen the same way, this frame
                        g.KeysNewlyPressed.Clear();
                        g.KeysNewlyPressed.Add(outcome.Value ? Keys.Y : Keys.N);
                        Replaying = true;
                    }
                    break;
                }
                case "mapstep":
                    g.TravelStep((int)a.Data["X"], (int)a.Data["Z"]);
                    break;
                case "gather":
                    // the gathering screen's own code harvests it this frame (GatherScreen.Update hands it over)
                    GatherScreen.Injected.Enqueue(((int)a.Data["Key"], (float)a.Data["Mult"], (bool)a.Data["Missed"], a.Player));
                    break;
                case "craft":
                {
                    var picked = a.Data["Ids"].ToObject<List<int>>().Select(id => Entity.EntityGetOrNull<Object>(id)).Where(o => o != null && actor.Inventory.Contains(o)).ToList();
                    var made = g.CraftShared(actor, (int)a.Data["Recipe"], picked);
                    if (made == null)
                    {
                        break;
                    }
                    // as in single-player
                    if (Game1.LocalUi(actor) && (made.Imbuements.Count > 0 || made.IsWeapon || made.Name != null))
                    {
                        Game1.IsInGui = true;
                        Game1.ItemPickupGuiLines.Add(made.Name != null ? Game1.Capitalize(made.Name) + ", " + Game1.Capitalize(made.Materials[0].Name) + " " + Game1.Capitalize(made.Type) : Game1.Capitalize(made.Materials[0].Name) + " " + Game1.Capitalize(made.Type));
                        if (made.Imbuements.Count() == 0)
                        {
                            Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_object_has_no_imbuements"));
                        }
                        else
                        {
                            Game1.ItemPickupGuiLines.Add(Loc.En("game1.this_object_has_some_intriguing_properties"));
                            foreach (var i in made.Imbuements) Game1.ItemPickupGuiLines.Add(i.GetDescription());
                        }
                        if (PathForge.BlessLine(made) is string blessCard)
                        {
                            Game1.ItemPickupGuiLines.Add(blessCard);
                        }
                        Game1.ShowItemCard(actor);
                    }
                    Game1.GameState = "otherturn";
                    actor.CooldownCycles += 600;
                    Game1.IncrementAndCycleWorld();
                    break;
                }
                case "heal":
                    if (actor.CombatCycles == 0)
                    {
                        actor.HealTryCycles = 1000;
                        actor.EnergyWhenStarted = actor.Energy - 1;
                    }
                    break;
                case "quickescape":
                    // only your own characters
                    if (actor.Structure != null)
                    {
                        foreach (var x in w.GamePlayerAssociation.ActiveParty.Architects.Where(x => x == actor || MultiplayerGame.OwnerOf(x) == MultiplayerGame.OwnerOf(actor))) x.EscapingStructure = true;
                    }
                    break;
                case "quickloot":
                    if (actor.Structure != null)
                    {
                        w.GamePlayerAssociation.ActiveParty.SweepScouted?.Clear();
                        w.GamePlayerAssociation.ActiveParty.RoomsUnsearched.AddRange(actor.Structure.Rooms);
                    }
                    break;
                case "phase":   // Ethereality: where the phaser steps out (PhaseScreen.cs)
                    PathEthereality.ApplyPhase(actor, (int)a.Data["Index"]);
                    break;
                case "reforge":   // Path of Forge
                    PathForge.ApplyOp(actor, (string)a.Data["Op"], (int)a.Data["From"], (int)a.Data["Index"], (int)a.Data["To"]);
                    break;
                case "path":
                {
                    var path = PathScreen.Paths.FirstOrDefault(p => p.Name == (string)a.Data["Name"]);
                    if (path != null)
                    {
                        PathScreen.Channel(actor, path);
                    }
                    break;
                }
                case "lorepick":   // Path of Lore
                    PathLore.Pick(actor, (int)a.Data["Id"]);
                    break;
                case "dropunused":   // free, like imbue: the sender's own bag
                {
                    var dropper = Entity.EntityGetOrNull<Architect>(a.Actor);
                    if (dropper != null && MultiplayerGame.OwnerOf(dropper) == a.Player)
                    {
                        UnusedItems.Drop(dropper, (int)a.Data["Id"]);
                    }
                    break;
                }
                case "imbue":   // free: any time, the sender's own character
                {
                    var who = Entity.EntityGetOrNull<Architect>(a.Actor);
                    if (who == null || MultiplayerGame.OwnerOf(who) != a.Player)
                    {
                        break;
                    }
                    int i = (int)a.Data["Index"];
                    if (i < 0 || i >= who.AllImbuements.Count)
                    {
                        break;
                    }
                    var imb = who.AllImbuements[i];
                    who.ImbueEdits++;   // a change by hand
                    if (imb.IsActive)
                    {
                        imb.IsActive = false;
                    }
                    else if (who.AllImbuements.Count(x => x.IsActive) < who.ImbuementCapNow)
                    {
                        imb.IsActive = true;
                    }
                    break;
                }
                case "party":
                    ApplyPartyToggle(a, w);
                    break;
                case "console":
                    ConsoleCommands.Run(actor, (string)a.Data["Text"]);   // silent, and not a turn (ConsoleCommands.cs)
                    break;
            }
            // anything that joined the party during this action and has no player yet
            foreach (var x in w.GamePlayerAssociation.ActiveParty.Architects)
                if (MultiplayerGame.OwnerOf(x) < 0)
                {
                    MultiplayerGame.Adopt(x, x.UndeadCreator ?? (x.SummonerId != 0 ? Entity.EntityGetOrNull<Architect>(x.SummonerId) : null));
                    if (MultiplayerGame.OwnerOf(x) < 0)
                    {
                        MultiplayerGame.SetOwner(x, a.Player);
                    }
                }
            _printDue = a.Seq;
        }

        // End of Game1.Update: the replayed keyboard is spent
        public static void EndOfUpdate()
        {
            Crumbs.Mark((Loc.En("turn_actions.end_update") + " ") + Game1.GameState);
            HangWatch.FrameDone();
            MpLocalCheck.End();
            _injectedKeys = null;
            // a replayed Escape must not also open the settings next frame
            if (Replaying)
            {
                MultiplayerGame.G?.KeysNewlyPressed.Clear();
            }
        }

        public static IDisposable Automatic() => new AutoScope();
        sealed class AutoScope : IDisposable
        {
            readonly bool _was = MultiplayerGame.Applying;
            public AutoScope() { MultiplayerGame.Applying = true; }
            public void Dispose() { MultiplayerGame.Applying = _was; }
        }

        static void FlushPrint()
        {
            if (_printDue != 0)
            {
                T(Loc.En("turn_actions.print_due_turn_cd_cycle_waiting", ("printDue", _printDue), ("gameState", Game1.GameState), ("current", Current?.Name), ("cooldownCycles", Current?.CooldownCycles), ("cycle", Game1.GameWorld.Cycle), ("trulyWaiting", TrulyWaiting), ("stateToSwitchTo", Game1.StateToSwitchTo)));
            }
            if (_printDue == 0 || !TrulyWaiting)
            {
                return;
            }
            MultiplayerGame.ReportPrint(_printDue);
            _printDue = 0;
        }


        static void ApplyPartyToggle(NetAction a, World w)
        {
            var who = Entity.EntityGetOrNull<Architect>((int)a.Data["Id"]);
            var party = w.GamePlayerAssociation.ActiveParty;
            if (who == null || !party.Architects.Contains(who))
            {
                return;
            }
            int owner = MultiplayerGame.OwnerOf(who);
            bool someonesMain = Multiplayer.Players.Any(p => p.ArchitectId == who.ID);
            if (owner != a.Player || (someonesMain && who.ID != a.Actor))
            {
                if (a.Player == Multiplayer.LocalId)
                {
                    Game1.MakeLocalObservation(Loc.S("turn_actions.is_controlled_by_another_player", ("who", who.Name)), UITheme.Notice, new EntityList<Entity>());
                }
                return;
            }
            if ((bool)a.Data["Expunge"])
            {
                if (someonesMain || party.Architects.Count <= 1)
                {
                    return;
                }
                if (w.HumanoidRaces.Contains(who.Race))
                {
                    who.AnnounceToParty(Loc.S("turn_actions.see_you_around", ("split", who.Name.Split()[0])), Color.LimeGreen, new EntityList<Entity>() { who });
                }
                party.Architects.Remove(who);
                Timeline.Forget(who);   // (not waited for any more)
                w.GamePlayerAssociation.Associates.Remove(who);
            }
            else
            {
                int activeCount = party.Architects.Count(x => x.PartyActive);
                // a player's own character can't be benched
                if (someonesMain && who.PartyActive)
                {
                    if (a.Player == Multiplayer.LocalId)
                    {
                        Game1.MakeLocalObservation(Loc.S("turn_actions.is_your_character_in_this_game", ("who", who.Name)), UITheme.Notice, new EntityList<Entity>());
                    }
                    return;
                }
                if (who.PartyActive && activeCount > 1)
                {
                    who.PartyActive = false;
                    Timeline.Forget(who);
                } // (benched: not waited for)
                else if (!who.PartyActive)
                {
                    who.PartyActive = true;
                }
            }
        }

        // map pings (non-hosts on the world map)
        static bool _pingHeld;
        static void PingFromMap(Game1 g)
        {
            // one ping per press
            bool down = Microsoft.Xna.Framework.Input.Mouse.GetState().LeftButton == ButtonState.Pressed;
            bool click = down && !_pingHeld;
            _pingHeld = down;
            if (!click)
            {
                return;
            }
            if (MapPing.TileAt(VirtualMouse(), out int x, out int z))
            {
                Multiplayer.ToHost(NetMsg.Make("ping", new { X = x, Z = z }));
            }
        }

        // banner
        public static string BannerOverride;

        public static bool PromptForSomeoneElse() =>
            InGame && !Replaying && ReplayStates.Contains(Game1.GameState) && Game1.GameState != "travelmenu" && Game1.GameState != "gathering"
            && TurnOwner != Multiplayer.LocalId && TurnOwner >= 0;

        public static string Banner()
        {
            if (BannerOverride != null)
            {
                return BannerOverride;
            }
            if (!InGame)
            {
                return null;
            }
            if (!Multiplayer.EveryoneConnected)
            {
                return null; // the pause screen says it
            }
            if (Game1.GameState == "gathering")
            {
                return null; // everyone gathers on their own
            }
            if (Game1.GameState == "travelmenu")
            {
                return Multiplayer.IsHost ? Loc.En("turn_actions.world_map_you_lead_the_travel") : Loc.En("turn_actions.controls_the_world_map_click_to", ("player", Multiplayer.Player(0)?.Name ?? Loc.En("turn_actions.the_host")));
            }
            int owner = TurnOwner;
            if (owner < 0)
            {
                return null;
            }
            if (Timeline.Free && (Game1.GameState == "partyturn" || OwnTurnScreens.Contains(Game1.GameState)))
            {
                return null; // exploring
            }
            var who = Multiplayer.Player(owner);
            string ch = Current?.Name ?? "";
            if (owner == Multiplayer.LocalId)
            {
                return _awaitingOwn || MultiplayerGame.PendingCount > 0 ? "..." : Loc.En("turn_actions.your_turn", ("ch", ch));
            }
            string what = Game1.GameState switch
            {
                "reaction" => (" " + Loc.En("turn_actions.to_react")),
                "messagereply" => (" " + Loc.En("turn_actions.to_reply")),
                "trypickup" or "trydrop" or "trytake" or "tryplace" => (" " + Loc.En("turn_actions.to_choose_how_many")),
                "triggerrupture" => (" " + Loc.En("turn_actions.to_aim_the_rupture")),
                "tradegui" => (" " + Loc.En("turn_actions.trading")),
                _ => "",
            };
            return $"{who?.Name ?? "?"}'s turn ({ch}){(what.Length > 0 ? (" " + Loc.En("turn_actions.waiting_for_them")) + what : "")}";
        }

        public static Color BannerColor()
        {
            int owner = TurnOwner;
            return owner >= 0 ? Multiplayer.PlayerColor(owner) : UITheme.Accent;
        }

        // group travel
        public static void GroupTravelHost(NetMsg m, MpPlayer from) => GroupTravel.HostHandle(m, from);
        public static void GroupTravelClient(NetMsg m) => GroupTravel.ClientHandle(m);

        // bits
        static bool IsOptionScreen(string st) => st == "reaction" || st == "messagereply" || st == "trypickup" || st == "trydrop" || st == "trytake" || st == "tryplace";

        static Keys? OptionKey(string st, Point m)
        {
            (Rectangle r, Keys k)[] opts = st switch
            {
                "reaction" => new[] { (Game1.SustainR, Keys.S), (Game1.DuckR, Keys.D), (Game1.JumpR, Keys.J), (Game1.RollR, Keys.R), (Game1.DisarmR, Keys.N), (Game1.RedirectR, Keys.C), (Game1.ParryR, Keys.P), (Game1.BlockR, Keys.B), (Game1.DisplaceR, Keys.I) },
                "messagereply" => new[] { (Game1.Truthful, Keys.T), (Game1.DirectRefusal, Keys.M), (Game1.Ignorant, Keys.I), (Game1.Derailing, Keys.D), (Game1.Flattering, Keys.F), (Game1.None, Keys.X) },
                "trypickup" => new[] { (Game1.PickUpOneR, Keys.D1), (Game1.PickUpHalfR, Keys.D2), (Game1.PickUpAllR, Keys.D3) },
                "trydrop" => new[] { (Game1.DropOneR, Keys.D1), (Game1.DropHalfR, Keys.D2), (Game1.DropAllR, Keys.D3) },
                "trytake" => new[] { (Game1.TakeOneR, Keys.D1), (Game1.TakeHalfR, Keys.D2), (Game1.TakeAllR, Keys.D3) },
                "tryplace" => new[] { (Game1.PlaceOneR, Keys.D1), (Game1.PlaceHalfR, Keys.D2), (Game1.PlaceAllR, Keys.D3) },
                _ => null,
            };
            if (opts == null)
            {
                return null;
            }
            foreach (var (r, k) in opts)
            {
                if (r.Width > 0 && r.Contains(m))
                {
                    return k;
                }
            }
            return null;
        }

        static Point VirtualMouse()
        {
            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            return new Point((int)((Game1.currentMouseState.X - ox) / sx), (int)((Game1.currentMouseState.Y - oy) / sy));
        }
    }
}
