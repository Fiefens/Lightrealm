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
    /// <summary>
    /// Multiplayer turns (version 1): when the character whose turn it is belongs to someone else, your screen is
    /// locked and darkened. When it's yours, what you do is caught at the few places the world is changed from
    /// input and sent as an action instead of happening straight away:
    ///   commands (every path ends in CommandProcessor.RunCommand), steps on the movement pad (Architect.Move),
    ///   going through doors and into buildings (Architect.Enter), trading, and the prompt screens (reacting to an
    ///   attack, answering a message, picking up / dropping / taking / placing a number of things), whose key or
    ///   click is replayed on every copy. The world map belongs to the host; everyone else can ping it.
    /// </summary>
    public static class TurnActions
    {
        /// <summary>Screens whose input is replayed as-is on every copy (their layout comes from the world, not from local UI).</summary>
        static readonly HashSet<string> ReplayStates = new HashSet<string> { "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "travelmenu", "gathering" };
        /// <summary>Screens where it is "someone's turn".</summary>
        static readonly HashSet<string> TurnStates = new HashSet<string> { "partyturn", "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "tradegui", "crafting", "gathering", "charedit", "travelmenu", "otherturn" };
        /// <summary>Screens where a copy is waiting for someone's input; a fingerprint taken here is comparable between copies.</summary>
        static readonly HashSet<string> WaitStates = new HashSet<string> { "partyturn", "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace", "travelmenu", "gathering" };
        /// <summary>Screens that belong to the host (the world map, what's reached from it, and the choice a disturbance on it offers).</summary>
        static bool HostScreen(string st) => st == "travelmenu" || st == "gathering" || (st == "exposition" && DisturbanceChoice);
        /// <summary>The exposition screen asking whether to approach a disturbance found on the map (a world-changing choice).</summary>
        static bool DisturbanceChoice => Game1.GameState == "exposition" && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.CurrentEvent != null;
        static bool IsReplayScreen(string st) => ReplayStates.Contains(st) || (st == "exposition" && DisturbanceChoice);

        static readonly HashSet<Keys> MapMoveKeys = new HashSet<Keys> { Keys.R, Keys.T, Keys.D, Keys.G, Keys.C, Keys.V, Keys.NumPad7, Keys.NumPad9, Keys.NumPad4, Keys.NumPad6, Keys.NumPad1, Keys.NumPad3 };
        static bool _awaitingOwn;
        static long _printDue;
        static KeyboardState? _injectedKeys;
        public static bool Replaying;

        /// <summary>Test hook: a line about each turn decision.</summary>
        public static Action<string> Trace;
        static string _lastTrace;
        static void T(string s) { if (Trace != null && s != _lastTrace) { _lastTrace = s; Trace(s); } }

        public static void Reset() { _awaitingOwn = false; _printDue = 0; _injectedKeys = null; Replaying = false; }

        /// <summary>Whose turn it really is (also while the screen is being drawn from our own character).</summary>
        static Architect Current => Game1.TurnHolderWhileDrawing ?? Game1.MostRecentPartyTurnArchitect;
        static bool InGame => Multiplayer.Active && Multiplayer.Phase == "game" && Game1.GameWorld?.GamePlayerAssociation != null;

        /// <summary>Whose turn it is, as a player id (-1 if nobody's: the world is moving).</summary>
        public static int TurnOwner
        {
            get
            {
                if (HostScreen(Game1.GameState)) return 0;
                if (Game1.GameState == "otherturn" || Current == null) return -1;
                int o = MultiplayerGame.OwnerOf(Current);
                return o < 0 ? 0 : o;   // anything in the party nobody owns is the host's
            }
        }

        /// <summary>The character whose turn it is still has a follow step queued (group travel): the game takes that
        /// step by itself on every copy before anyone may act, so it never races a player's action.</summary>
        static bool AutoStepPending
        {
            get
            {
                var c = Current;
                if (c == null || Game1.GameState != "partyturn") return false;
                // the same orders Game1's party turn carries out by itself, before the player gets control
                var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                return c.EscapingStructure
                    || (party.RoomsUnsearched.Count > 0 && c.SearchRoom == null && c.CooldownCycles == 0)
                    || c.HealTryCycles > 0
                    || (c.SearchRoom != null && c.CooldownCycles == 0)
                    || (c.NextMoveOrder != ("", null) && c.CooldownCycles == 0)
                    || FollowerWaits(c);
            }
        }

        /// <summary>
        /// Group travel: a follower with no step to copy waits out their turn instead of being asked to act
        /// (acting on their own would end the group travel). Every copy does this at the same turn.
        /// </summary>
        static bool FollowerWaits(Architect c) =>
            GroupTravel.On && c.ID != GroupTravel.LeaderId && c.NextMoveOrder == ("", null) && c.CooldownCycles == 0
            && c.IsAlive && c.HoldCycles == 0 && c.UnconsciousCycles == 0 && c.PartyActive
            && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(c);

        /// <summary>
        /// The copy is really stopped for someone's input: on a prompt screen, or a party turn the game's own check
        /// lets a player act on (alive, not held, not unconscious, active, no cooldown, no automatic order left).
        /// Passing party turns the game skips straight through don't count, so every copy reports at the same point.
        /// </summary>
        static bool TrulyWaiting
        {
            get
            {
                string st = Game1.GameState;
                if (!WaitStates.Contains(st) || !string.IsNullOrEmpty(Game1.StateToSwitchTo)) return false;
                if (st == "exposition") return DisturbanceChoice;
                if (st != "partyturn") return true;
                var c = Current;
                return c != null && c.CooldownCycles == 0 && c.IsAlive && c.HoldCycles == 0 && c.UnconsciousCycles == 0 && c.PartyActive
                    && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(c) && !AutoStepPending;
            }
        }

        /// <summary>This copy may act now.</summary>
        public static bool LocalCanAct =>
            !InGame || (Multiplayer.EveryoneConnected && TurnOwner == Multiplayer.LocalId && !_awaitingOwn && MultiplayerGame.PendingCount == 0 && TrulyWaiting);

        /// <summary>The screen is locked: someone else's turn, a pause, or our own action on its way.</summary>
        public static bool Locked => InGame && !Replaying && (TurnStates.Contains(Game1.GameState) || DisturbanceChoice) && Game1.GameState != "otherturn" && !LocalCanAct;   // a replayed input always goes through

        /// <summary>For the banner and the darkened HUD: someone else's turn (not just our own character passing a turn on cooldown).</summary>
        public static bool OthersTurn => InGame && (TurnOwner != Multiplayer.LocalId || !Multiplayer.EveryoneConnected);

        /// <summary>Keyboard state the game reads (Game1 calls this instead of Keyboard.GetState()), so a replayed input carries its held keys.</summary>
        public static KeyboardState Keyboard => _injectedKeys ?? Microsoft.Xna.Framework.Input.Keyboard.GetState();

        // ================================================================== every frame
        /// <summary>After input is read and before the game's screens run: replay, capture or swallow input.</summary>
        public static void Gate(Game1 g)
        {
            Replaying = false;      // a replayed input lasts exactly one frame
            Crumbs.Mark("gate");
            Button.TurnLocked = Multiplayer.Active ? (b => Locked) : null;
            if (!InGame) return;

            MultiplayerGame.Pump(g);   // may inject a replayed input for this frame
            if (Replaying) return;

            ClearLocalBlockers(g);
            if (Game1.GameState == "partyturn" && string.IsNullOrEmpty(Game1.StateToSwitchTo) && Current != null && FollowerWaits(Current))
            {
                Current.CooldownCycles = 5;   // a short wait, like repositioning
                Game1.IncrementAndCycleWorld();
                return;
            }
            FlushPrint();
            if (Game1.GameState == "travelmenu" && !Multiplayer.IsHost) { PingFromMap(g); Swallow(g); return; }
            if (Locked) { Swallow(g); return; }

            // our turn on a replayed screen: send what was pressed instead of acting on it here
            if (IsReplayScreen(Game1.GameState) && string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
                var keys = g.KeysNewlyPressed.Where(k => k != Keys.OemTilde).ToList();   // Escape too: it cancels these screens
                if (Game1.GameState == "travelmenu")
                {
                    // the map's moves are their own action (held directions repeat); replay only its buttons and other keys
                    var vm = VirtualMouse();
                    click = click && Game1.Buttons.Any(b => b.Visible && b.Hitbox.Contains(vm));
                    keys.RemoveAll(k => MapMoveKeys.Contains(k));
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
            }
        }

        /// <summary>
        /// Game1 only carries out a turn's automatic orders (following the leader, leaving a building, sweeping loot,
        /// healing) when this screen isn't busy: no half-built command, no item popup. Those are per-player screen
        /// state, so one copy could skip the step while every other copy waits for it forever. Before an automatic
        /// step, clear them; and a popup from someone else's pickup never stays up on our screen.
        /// </summary>
        static void ClearLocalBlockers(Game1 g)
        {
            if (Game1.GameState != "partyturn") return;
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
            else if (Game1.IsInGui && OthersTurn) Game1.IsInGui = false;
        }

        static void Swallow(Game1 g)
        {
            g.KeysNewlyPressed.RemoveAll(k => k != Keys.Escape);
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
        }

        static void Send(string kind, string state, object data)
        {
            _awaitingOwn = true;
            MultiplayerGame.Submit(kind, Current?.ID ?? 0, state, data);
        }

        public sealed class InputFrame
        {
            public List<int> Keys; public bool Click; public int X, Y; public List<int> Held;
            public int CursorX, CursorZ, CursorDistrict;
        }

        // ================================================================== interception (called from the game)
        static bool ShouldIntercept(Architect executor) =>
            InGame && !MultiplayerGame.Applying && !Replaying && executor != null && executor == Current
            && (Game1.GameState == "partyturn" || Game1.GameState == "tradegui" || Game1.GameState == "charedit")
            && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(executor)
            && MultiplayerGame.IsMine(executor);   // a copy only ever sends its own player's characters' actions

        /// <summary>CommandProcessor.RunCommand: a command from our turn becomes an action. True = caught (don't run it here).</summary>
        public static bool InterceptCommand(Architect executor, string commandId, List<Entity> subjects, string original)
        {
            if (InGame && !MultiplayerGame.Applying && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(executor))
                T($"command {commandId} by {executor?.Name} (turn {Current?.Name}, {Game1.GameState}, cycle {Game1.GameWorld.Cycle}) caught={ShouldIntercept(executor)}");
            if (!ShouldIntercept(executor)) return false;
            if (commandId == "ascend" || commandId.StartsWith("ascend"))
            {
                Game1.MakeLocalObservation("Ascension is not available in multiplayer.", UITheme.Notice, new EntityList<Entity>());
                return true;
            }
            var subs = subjects ?? new List<Entity>();
            // helper entities that exist only on this screen travel as their name; every copy makes its own
            Send("cmd", Game1.GameState, new { Cmd = commandId, Ids = subs.Select(e => e?.ID ?? 0).ToList(), Metas = subs.Select(e => e != null && e.ID < 0 ? e.Metadata : null).ToList(), Text = original ?? "" });
            return true;
        }

        public static bool InterceptMove(Architect a, string direction)
        {
            Crumbs.Mark($"move {a?.Name} {direction} intercept={ShouldIntercept(a)}");
            if (!ShouldIntercept(a)) return false;
            Send("move", Game1.GameState, new { Dir = direction });
            return true;
        }

        public static bool InterceptEnter(Architect a, Entity subject, bool orderedTo)
        {
            if (!ShouldIntercept(a) || subject == null) return false;
            Send("enter", Game1.GameState, new { Id = subject.ID, Ordered = orderedTo });
            return true;
        }

        /// <summary>
        /// Small things the game does straight from a click (heal, quick escape / loot, channelling a path, imbuement
        /// and party toggles). True = handled: sent as an action, or refused because it isn't our turn.
        /// </summary>
        public static bool InterceptOp(string op, object data = null)
        {
            if (!InGame || MultiplayerGame.Applying) return false;
            if (!LocalCanAct) return true;
            Send(op, Game1.GameState, data ?? new { });
            return true;
        }

        /// <summary>Test harness: a click at a screen point (virtual coordinates), exactly as a player's click on a replayed screen is sent.</summary>
        public static void TestClick(Point at)
        {
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
            Send("input", Game1.GameState, new InputFrame { Keys = new List<int>(), Held = new List<int>(), Click = true, X = at.X, Y = at.Y, CursorX = party.MapCursorX, CursorZ = party.MapCursorZ, CursorDistrict = party.MapCursorDistrict });
        }

        /// <summary>Host, world map: one step in a direction. Every copy takes it.</summary>
        public static void SendMapStep(int dx, int dz)
        {
            if (!InGame || !LocalCanAct) return;
            Send("mapstep", "travelmenu", new { X = dx, Z = dz });
        }

        /// <summary>Host, gathering: a swing landed. Its result goes to every copy.</summary>
        public static void SendGather(int key, float mult, bool missed)
        {
            if (!InGame) return;
            Send("gather", "gathering", new { Key = key, Mult = mult, Missed = missed });
        }

        /// <summary>The trade screen moving items: true = caught.</summary>
        public static bool InterceptTrade(Object obj, bool fromInventory, int amount)
        {
            if (!InGame || MultiplayerGame.Applying) return false;
            Send("trade", "tradegui", new { Id = obj.ID, FromInventory = fromInventory, Amount = amount });
            return true;
        }

        // ================================================================== applying
        public static bool CanApply(NetAction a)
        {
            if (_printDue != 0) return false;
            if (a.Kind != "gather" && !TrulyWaiting) return false;
            string st = Game1.GameState;
            switch (a.Kind)
            {
                case "input":
                    if (st != a.State) return false;
                    return HostScreen(a.State) || Current?.ID == a.Actor;
                case "gather":
                    return st == "gathering";
                case "mapstep":
                    return st == "travelmenu" && TrulyWaiting;
                case "craft":
                    return (st == "partyturn" || st == "crafting") && Current?.ID == a.Actor;
                case "trade":
                    return (st == "partyturn" || st == "tradegui") && Current?.ID == a.Actor;
                case "heal": case "quickescape": case "quickloot": case "path": case "imbue": case "party":
                    return (st == "partyturn" || st == a.State) && Current?.ID == a.Actor;
                case "grouptravel":
                    return WaitStates.Contains(st);   // not anyone's move: applies wherever every copy is waiting
                default:
                    // the actor's turn, on the screen where turns are taken (the sender may have been on a sub-screen)
                    return (st == "partyturn" || st == a.State) && Current?.ID == a.Actor;
            }
        }

        /// <summary>Why an action can't be applied on this copy yet (for the stall notice).</summary>
        public static string WhyNot(NetAction a)
        {
            var c = Current;
            return $"screen {Game1.GameState}{(string.IsNullOrEmpty(Game1.StateToSwitchTo) ? "" : " -> " + Game1.StateToSwitchTo)}, turn {c?.Name} (cooldown {c?.CooldownCycles}), " +
                   $"needs {(a.Actor == 0 ? "any" : Entity.EntityGet<Architect>(a.Actor)?.Name)}'s turn on {a.State}; automatic step pending {AutoStepPending}, " +
                   $"fingerprint due {_printDue}, popup {Game1.IsInGui}, builder {Game1.CommandBuilderStage}";
        }

        public static void Apply(NetAction a)
        {
            var g = MultiplayerGame.G;
            var w = Game1.GameWorld;
            var actor = Current;
            if (a.Player == Multiplayer.LocalId && a.Kind != "grouptravel") _awaitingOwn = false;
            GroupTravel.BeforeAction(a, actor);
            switch (a.Kind)
            {
                case "cmd":
                {
                    string cmd = (string)a.Data["Cmd"];
                    var ids = a.Data["Ids"].ToObject<List<int>>();
                    var metas = a.Data["Metas"]?.ToObject<List<string>>() ?? new List<string>();
                    var subjects = ids.Select((id, k) => id < 0 && k < metas.Count && metas[k] != null ? Entity.Transient(metas[k]) : id == 0 ? null : Entity.EntityGetOrNull<Entity>(id)).ToList();
                    if (subjects.Any(s => s == null)) { Multiplayer.Notice($"Couldn't find something {actor.Name} used; the action was skipped."); break; }
                    actor.LastCommand = cmd;
                    actor.LastEntities = new List<Entity>(subjects);
                    CommandProcessor.RunCommand(actor, cmd, subjects, Game1.LoadedArchitects, w, Game1.r, (string)a.Data["Text"] ?? "");
                    if (actor.CooldownCycles > 0) Game1.IncrementAndCycleWorld();
                    break;
                }
                case "move":
                    actor.Move((string)a.Data["Dir"]);
                    GroupTravel.AfterMove(actor, (string)a.Data["Dir"]);
                    if (actor.CooldownCycles > 0) Game1.IncrementAndCycleWorld();
                    break;
                case "enter":
                {
                    var target = Entity.EntityGetOrNull<Entity>((int)a.Data["Id"]);
                    if (target == null) break;
                    actor.Enter(target, (bool)a.Data["Ordered"]);
                    if (actor.CooldownCycles > 0) Game1.IncrementAndCycleWorld();
                    break;
                }
                case "trade":
                {
                    var obj = Entity.EntityGetOrNull<Object>((int)a.Data["Id"]);
                    if (obj == null || actor.Room == null) break;
                    bool fromInv = (bool)a.Data["FromInventory"];
                    g.TradeSendItem(obj, fromInv ? actor.Inventory : actor.Room.Objects, fromInv ? actor.Room.Objects : actor.Inventory, (int)a.Data["Amount"]);
                    break;
                }
                case "input":
                {
                    var f = a.Data.ToObject<InputFrame>();
                    var party = w.GamePlayerAssociation.ActiveParty;
                    if (a.State == "travelmenu") { party.MapCursorX = f.CursorX; party.MapCursorZ = f.CursorZ; party.MapCursorDistrict = f.CursorDistrict; }
                    g.KeysNewlyPressed.Clear();
                    g.KeysNewlyPressed.AddRange(f.Keys.Select(k => (Keys)k));
                    _injectedKeys = new KeyboardState(f.Held.Select(k => (Keys)k).ToArray());
                    var real = WindowPoint(f.X, f.Y);
                    var c = Game1.currentMouseState;
                    Game1.previousMouseState = new MouseState(real.X, real.Y, c.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
                    Game1.currentMouseState = new MouseState(real.X, real.Y, c.ScrollWheelValue, f.Click ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
                    Replaying = true;   // the screen's own code runs on it this frame; Gate() ends the replay next frame
                    break;
                }
                case "grouptravel":
                    ApplyGroupTravel(a);
                    break;
                case "mapstep":
                    g.TravelStep((int)a.Data["X"], (int)a.Data["Z"]);
                    break;
                case "gather":
                    // the gathering screen's own code harvests it this frame (GatherScreen.Update hands it over)
                    GatherScreen.Injected = ((int)a.Data["Key"], (float)a.Data["Mult"], (bool)a.Data["Missed"]);
                    break;
                case "craft":
                {
                    var picked = a.Data["Ids"].ToObject<List<int>>().Select(id => Entity.EntityGetOrNull<Object>(id)).Where(o => o != null && actor.Inventory.Contains(o)).ToList();
                    g.CraftShared(actor, (int)a.Data["Recipe"], picked);
                    break;
                }
                case "heal":
                    if (actor.CombatCycles == 0) { actor.HealTryCycles = 1000; actor.EnergyWhenStarted = actor.Energy - 1; }
                    break;
                case "quickescape":
                    if (actor.Structure != null) foreach (var x in w.GamePlayerAssociation.ActiveParty.Architects) x.EscapingStructure = true;
                    break;
                case "quickloot":
                    if (actor.Structure != null) w.GamePlayerAssociation.ActiveParty.RoomsUnsearched.AddRange(actor.Structure.Rooms);
                    break;
                case "path":
                {
                    var path = PathScreen.Paths.FirstOrDefault(p => p.Name == (string)a.Data["Name"]);
                    if (path != null) PathScreen.Channel(actor, path);
                    break;
                }
                case "imbue":
                {
                    int i = (int)a.Data["Index"];
                    if (i < 0 || i >= actor.AllImbuements.Count) break;
                    var imb = actor.AllImbuements[i];
                    if (imb.IsActive) imb.IsActive = false;
                    else if (actor.AllImbuements.Count(x => x.IsActive) < 3 + actor.Creativity) imb.IsActive = true;
                    break;
                }
                case "party":
                    ApplyPartyToggle(a, w);
                    break;
            }
            // anything that joined the party during this action and has no player yet is the acting player's
            foreach (var x in w.GamePlayerAssociation.ActiveParty.Architects)
                if (MultiplayerGame.OwnerOf(x) < 0) MultiplayerGame.SetOwner(x, a.Player);
            _printDue = a.Seq;
        }

        /// <summary>End of Game1.Update: the replayed keyboard is spent.</summary>
        public static void EndOfUpdate()
        {
            Crumbs.Mark("end update " + Game1.GameState);
            _injectedKeys = null;
            // a replayed Escape must not also open the settings next frame (that check reads last frame's keys)
            if (Replaying) MultiplayerGame.G?.KeysNewlyPressed.Clear();
        }

        /// <summary>Wrap moves the game makes by itself (party members following the leader) so they aren't caught as input.</summary>
        public static IDisposable Automatic() => new AutoScope();
        sealed class AutoScope : IDisposable
        {
            readonly bool _was = MultiplayerGame.Applying;
            public AutoScope() { MultiplayerGame.Applying = true; }
            public void Dispose() { MultiplayerGame.Applying = _was; }
        }

        /// <summary>Once this copy is waiting for input again, the fingerprint of the world after the last action.</summary>
        static void FlushPrint()
        {
            if (_printDue != 0) T($"print #{_printDue} due: {Game1.GameState} turn {Current?.Name} cd {Current?.CooldownCycles} cycle {Game1.GameWorld.Cycle} waiting {TrulyWaiting} switch '{Game1.StateToSwitchTo}'");
            if (_printDue == 0 || !TrulyWaiting) return;
            MultiplayerGame.ReportPrint(_printDue);
            _printDue = 0;
        }


        /// <summary>Party management: you may rest or dismiss your own followers, never another player's characters.</summary>
        static void ApplyPartyToggle(NetAction a, World w)
        {
            var who = Entity.EntityGetOrNull<Architect>((int)a.Data["Id"]);
            var party = w.GamePlayerAssociation.ActiveParty;
            if (who == null || !party.Architects.Contains(who)) return;
            int owner = MultiplayerGame.OwnerOf(who);
            bool someonesMain = Multiplayer.Players.Any(p => p.ArchitectId == who.ID);
            if (owner != a.Player || (someonesMain && who.ID != a.Actor))
            {
                if (a.Player == Multiplayer.LocalId) Game1.MakeLocalObservation($"{who.Name} is controlled by another player.", UITheme.Notice, new EntityList<Entity>());
                return;
            }
            if ((bool)a.Data["Expunge"])
            {
                if (someonesMain || party.Architects.Count <= 1) return;
                if (w.HumanoidRaces.Contains(who.Race)) who.AnnounceToParty(who.Name.Split()[0] + ": See you around.", Color.LimeGreen, new EntityList<Entity>() { who });
                party.Architects.Remove(who);
                w.GamePlayerAssociation.Associates.Remove(who);
            }
            else
            {
                int activeCount = party.Architects.Count(x => x.PartyActive);
                if (who.PartyActive && activeCount > 1) who.PartyActive = false;
                else if (!who.PartyActive) who.PartyActive = true;
            }
        }

        // ================================================================== map pings (non-hosts on the world map)
        static void PingFromMap(Game1 g)
        {
            bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            if (!click) return;
            if (MapPing.TileAt(VirtualMouse(), out int x, out int z))
                Multiplayer.ToHost(NetMsg.Make("ping", new { X = x, Z = z }));
        }

        // ================================================================== banner
        public static string Banner()
        {
            if (!InGame) return null;
            if (!Multiplayer.EveryoneConnected) return null;   // the pause screen says it
            if (Game1.GameState == "travelmenu")
                return Multiplayer.IsHost ? "World map: you lead the travel (others can ping)" : $"{Multiplayer.Player(0)?.Name ?? "The host"} controls the world map - click to ping where you'd like to go";
            int owner = TurnOwner;
            if (owner < 0) return null;
            var who = Multiplayer.Player(owner);
            string ch = Current?.Name ?? "";
            if (owner == Multiplayer.LocalId) return _awaitingOwn || MultiplayerGame.PendingCount > 0 ? "..." : $"Your turn ({ch})";
            string what = Game1.GameState switch
            {
                "reaction" => " to react",
                "messagereply" => " to reply",
                "tradegui" => " (trading)",
                _ => "",
            };
            return $"{who?.Name ?? "?"}'s turn ({ch}){(what.Length > 0 ? " - waiting for them" + what : "")}";
        }

        public static Color BannerColor()
        {
            int owner = TurnOwner;
            return owner >= 0 ? Multiplayer.PlayerColor(owner) : UITheme.Accent;
        }

        // ================================================================== group travel
        public static void GroupTravelHost(NetMsg m, MpPlayer from) => GroupTravel.HostHandle(m, from);
        public static void GroupTravelClient(NetMsg m) => GroupTravel.ClientHandle(m);
        static void ApplyGroupTravel(NetAction a) => GroupTravel.Apply(a);

        // ================================================================== bits
        static Point VirtualMouse()
        {
            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            return new Point((int)((Game1.currentMouseState.X - ox) / sx), (int)((Game1.currentMouseState.Y - oy) / sy));
        }

        static Point WindowPoint(int vx, int vy)
        {
            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            return new Point((int)Math.Round(vx * sx + ox), (int)Math.Round(vy * sy + oy));
        }
    }
}
