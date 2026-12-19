using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class Timeline
    {
        public const int DefaultCapCycles = 150;   // 15 seconds (10 cycles = 1 s)
        const int CalmToExplore = 30;              // combat ends after this many cycles with nobody engaged

        public enum Phase { Explore, Transition, Combat }

        public static bool On;
        public static int CapCycles = DefaultCapCycles;
        public static Phase Mode = Phase.Explore;
        public static int Driver;
        // A held character taking a turn in the past (0: none)
        public static int CatchUp;

        // held party characters: id -> their own clock (a world cycle, never ahead of the world)
        static readonly SortedDictionary<int, double> _held = new SortedDictionary<int, double>();
        static int _stashIndex = -1;   // the turn order's place while a catch-up turn borrowed it
        static int _calm;

        // Test hook: mode changes and claims
        public static Action<string> Trace;
        static void Say(LocString notice, string trace = null)
        {
            if (notice != null)
            {
                Multiplayer.Notice(notice);
            }
            Trace?.Invoke($"cycle {(Game1.GameWorld?.Cycle ?? 0)} mode {Mode} held [{string.Join(",", _held.Select(kv => $"{kv.Key}@{kv.Value}"))}] catchup {CatchUp} driver {Driver}: {trace ?? notice?.English}");
        }

        public static void Reset()
        {
            _held.Clear(); _stashIndex = -1; _calm = 0;
            Mode = Phase.Explore; Driver = 0; CatchUp = 0;
            _pendingKeys = null; _pendingClick = null;
        }

        public static void Begin(bool on, int capCycles)
        {
            Reset();
            On = on;
            CapCycles = capCycles > 0 ? capCycles : DefaultCapCycles;
        }

        public static bool Active =>
            On && Multiplayer.Active && Multiplayer.Phase == "game" && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty != null && Game1.CombatDistrict == null
            && !OffDistrict(Game1.GameState) && !OffDistrict(Game1.StateToSwitchTo);
        static bool OffDistrict(string st) => st == "travelmenu" || st == "gathering";

        public static void Settle(string why)
        {
            if (!On || !Multiplayer.Active)
            {
                return;
            }
            if (CatchUp != 0)
            {
                EndCatchUp();
            }
            foreach (var id in _held.Keys.ToList())
            {
                var a = Get(id);
                if (a != null)
                {
                    a.CooldownCycles = 0;
                }
            }
            _held.Clear();
            bool changed = Mode != Phase.Explore || Driver != 0;
            Mode = Phase.Explore; Driver = 0; _calm = 0;
            _pendingKeys = null; _pendingClick = null;
            Trace?.Invoke($"settled ({why}): everyone in the present{(changed ? "" : "")}");
        }

        static double W => Game1.GameWorld.Cycle;
        static EntityList<Architect> Party => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
        static Architect Get(int id) => Entity.EntityGetOrNull<Architect>(id);

        public static bool IsHeld(Architect a) => Active && a != null && _held.ContainsKey(a.ID);
        public static double ClockOf(Architect a) => a != null && _held.TryGetValue(a.ID, out var h) ? h : W;
        public static double Lead => _held.Count == 0 ? 0 : W - _held.Values.Min();

        public static double AheadOfSlowest(Architect a) => ClockOf(a) - (_held.Count == 0 ? W : _held.Values.Min());

        // A player's place on the timeline: their character furthest behind
        public static double PlayerClock(int player)
        {
            var mine = Party.Where(a => a.IsAlive && MultiplayerGame.OwnerOf(a) == player).ToList();
            return mine.Count == 0 ? W : mine.Min(ClockOf);
        }

        // the turn loop (Game1 "otherturn")
        public static bool LoopTop()
        {
            if (!Active)
            {
                return false;
            }
            DropStale();
            DriftIncapacitated();
            if (Together && Mode == Phase.Explore)
            {
                // travelling together: strict turns, everyone in the present (the Timeline steps aside)
                if (_held.Count > 0 || CatchUp != 0)
                {
                    if (CatchUp != 0)
                    {
                        EndCatchUp();
                    }
                    foreach (var id in _held.Keys.ToList())
                    {
                        var h = Get(id);
                        if (h != null && h.IsAlive)
                        {
                            Snap(h);
                        }
                    }
                    _held.Clear();
                    Say(null, GroupTravel.On ? Loc.En("group_travel.group_travel_everyone_into_the_present") : Resting ? Loc.En("timeline.someone_rests_everyone_into_the_present") : Loc.En("timeline.sweeping_together_everyone_into_the_present"));
                }
                Driver = 0;
                return false;
            }
            if (Mode == Phase.Transition)
            {
                if (_held.Count == 0)
                {
                    Mode = Phase.Combat; _calm = 0;
                    Say(Loc.S("timeline.everyone_is_in_the_present_combat"));
                    return false;
                }
                return GiveCatchUpTurn(MostBehind());
            }
            // nobody left in the present to move the world
            if (Mode == Phase.Explore && _held.Count > 0 && !Party.Any(a => a.IsAlive && a.PartyActive && !_held.ContainsKey(a.ID) && !CantAct(a) && !OutOfTime(a)))
            {
                return GiveCatchUpTurn(MostBehind());
            }
            return false;
        }

        public static bool SkipInLoop(Architect a) => IsHeld(a);

        public static bool HoldInsteadOfStop(Architect a)
        {
            if (!Active || Mode != Phase.Explore || Together || Driver == 0 || a.ID == Driver)
            {
                return false;
            }
            var driver = Get(Driver);
            // a driver who isn't driving
            if (driver == null || !driver.IsAlive || !Party.Contains(driver) || !driver.PartyActive || CantAct(driver) || OutOfTime(driver)
                || !Game1.LoadedArchitects.Contains(driver))
            {
                Driver = 0;
                return false;
            }
            if (MultiplayerGame.OwnerOf(driver) == MultiplayerGame.OwnerOf(a))
            {
                return false; // the same player's other characters stop as usual
            }
            _held[a.ID] = W;
            return true;
        }

        public static bool InterceptCycle()
        {
            if (!Active || CatchUp == 0)
            {
                return false;
            }
            // group travel
            if (GroupTravel.On)
            {
                Unite(Loc.En("timeline.group_travel_catch_up_ended_everyone"));
                return false;
            }
            var a = Get(CatchUp);
            if (a == null || !_held.ContainsKey(a.ID))
            {
                EndCatchUp();
                return false;
            }
            double from = _held[a.ID], h = from + Math.Max(0, a.CooldownCycles);
            if (h >= W)
            {
                // caught up
                Live(a, W - from);
                _held.Remove(a.ID);
                if (a.CooldownCycles < 0)
                {
                    a.CooldownCycles = 0;
                }
                EndCatchUp();
                if (Mode == Phase.Explore)
                {
                    Driver = a.ID;
                }
                Game1.GameState = "otherturn";
            }
            else
            {
                Live(a, h - from);   // the action's time passes for them alone
                a.CooldownCycles = 0;
                if (!a.IsAlive)
                {
                    _held.Remove(a.ID);
                    EndCatchUp();
                    Game1.GameState = "otherturn";
                    return true;
                } // (it can kill them)
                _held[a.ID] = h;
                // knocked out / held by a spell on the way
                if (CantAct(a) && !LiveUntilAble(a))
                {
                    EndCatchUp();
                    if (Mode == Phase.Explore)
                    {
                        Driver = a.ID;
                    }
                    Game1.GameState = "otherturn";
                    return true;
                }
                BeginTurn(a);   // still behind: their next turn is right away
            }
            return true;
        }

        public static void AfterStep()
        {
            if (!Active || CatchUp != 0 || Game1.GameState != "partyturn")
            {
                return;
            }
            var list = Game1.LoadedArchitects;
            int i = Game1.ArchitectIndex;
            if (i < 0 || i >= list.Count)
            {
                return;
            }
            var next = list[i];
            if (next == null || !Party.Contains(next))
            {
                return;
            }
            bool drivenPast = Mode == Phase.Explore && !Together && Driver != 0 && next.ID != Driver
                              && Get(Driver) is Architect d && MultiplayerGame.OwnerOf(d) != MultiplayerGame.OwnerOf(next);
            if (_held.ContainsKey(next.ID) || drivenPast)
            {
                Game1.GameState = "otherturn";
            }
        }

        public static void OnWorldCycle()
        {
            StopTogetherForFight(null);
            if (!Active)
            {
                return;
            }
            bool engaged = Party.Any(Engaged);
            if (Mode == Phase.Explore && engaged)
            {
                EnterTransition(null);
            }
            else if (Mode == Phase.Combat)
            {
                if (engaged)
                {
                    _calm = 0;
                }
                else if (++_calm >= CalmToExplore)
                {
                    Mode = Phase.Explore; Driver = 0; _calm = 0;
                    Say(Loc.S("timeline.the_fight_is_over_everyone_can"));
                }
            }
        }

        // an attack on a party member is about to be reacted to
        public static void OnAttacked(Architect defender)
        {
            StopTogetherForFight(defender);
            if (!Active || defender == null)
            {
                return;
            }
            if (Mode == Phase.Explore)
            {
                EnterTransition(defender);
            }
            else if (_held.ContainsKey(defender.ID))
            {
                Snap(defender);
            }
        }

        static void EnterTransition(Architect attacked)
        {
            Mode = Phase.Transition; Driver = 0; _calm = 0;
            if (CatchUp != 0)
            {
                EndCatchUp();
            }
            foreach (var a in Party.Where(a => _held.ContainsKey(a.ID) && (a == attacked || Engaged(a))).ToList()) Snap(a);
            var who = attacked ?? Party.FirstOrDefault(Engaged);
            Say((_held.Count > 0 ? Loc.S("timeline.is_in_a_fight_everyone_behind", ("value", who?.Name ?? "Someone")) : Loc.S("timeline.is_in_a_fight_combat", ("value", who?.Name ?? "Someone"))));
        }

        static void StopTogetherForFight(Architect attacked)
        {
            if (!Multiplayer.Active || Game1.GameWorld?.GamePlayerAssociation?.ActiveParty == null)
            {
                return;
            }
            if (!GroupTravel.On && !SweepVote.On)
            {
                return;
            }
            var who = attacked != null && Party.Contains(attacked) ? attacked : Party.FirstOrDefault(Engaged);
            if (who == null)
            {
                return;
            }
            GroupTravel.End(Loc.S("timeline.is_in_a_fight_group_travel", ("who", who.Name)));
            SweepVote.Stop(Loc.S("timeline.is_in_a_fight_the_sweep", ("who", who.Name)));
        }

        public static bool PartyInFight => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty != null && Party.Any(Engaged);
        public static bool InCombat => PartyInFight || Game1.CombatDistrict != null || (Active && Mode != Phase.Explore);

        public static void Unite(string why)
        {
            if (!Active)
            {
                return;
            }
            if (CatchUp != 0)
            {
                EndCatchUp();
            }
            foreach (var id in _held.Keys.ToList())
            {
                var h = Get(id);
                if (h != null && h.IsAlive)
                {
                    Snap(h);
                }
            }
            _held.Clear();
            Driver = 0;
            Say(null, why);
        }

        // A hostile in the loaded area is after this character
        static bool Engaged(Architect a)
        {
            if (a == null || !a.IsAlive)
            {
                return false;
            }
            foreach (var e in Game1.LoadedArchitects)
                if (e != null && e.IsAlive && e.TargetArchitect == a && (e.Task == "killtarget" || e.Task == "disabletarget") && !Party.Contains(e))
                {
                    return true;
                }
            return false;
        }

        // straight to the present (the time they skipped is time they waited)
        static void Snap(Architect a)
        {
            if (_held.TryGetValue(a.ID, out var h))
            {
                Live(a, W - h); // the skipped time is time they stood there
            }
            _held.Remove(a.ID);
            a.CooldownCycles = 0;
            if (CatchUp == a.ID)
            {
                EndCatchUp();
            }
        }

        static void Live(Architect a, double cycles)
        {
            int n = (int)Math.Min(Math.Round(cycles), 3000);
            for (int i = 0; i < n && a.IsAlive; i++) a.UpdateSelfActionsAndSuch();
            if (n > 0)
            {
                Say(null, Loc.En("timeline.lives_cycles_of_their_own_time", ("a", a.Name), ("n", n)));
            }
        }

        static bool CantAct(Architect a) => a != null && a.IsAlive && (a.UnconsciousCycles > 0 || a.HoldCycles > 0);

        static bool LiveUntilAble(Architect a)
        {
            if (!_held.TryGetValue(a.ID, out var from))
            {
                return false;
            }
            int n = 0;
            while (CantAct(a) && from + n < W && n < 3000) { a.UpdateSelfActionsAndSuch(); n++; }
            if (n > 0)
            {
                Say(null, Loc.En("timeline.can_t_act_lives_cycles_of", ("a", a.Name), ("n", n)));
            }
            if (!a.IsAlive || from + n >= W)
            {
                _held.Remove(a.ID);
                if (CatchUp == a.ID)
                {
                    EndCatchUp();
                }
                return false;
            }
            _held[a.ID] = from + n;
            return true;
        }

        static void DriftIncapacitated()
        {
            if (_held.Count == 0)
            {
                return;
            }
            foreach (var id in _held.Keys.OrderBy(k => k).ToList())
            {
                var a = Get(id);
                if (CantAct(a))
                {
                    LiveUntilAble(a);
                }
            }
        }

        public static void Forget(Architect a)
        {
            if (!Active || a == null || !_held.ContainsKey(a.ID))
            {
                return;
            }
            _held.Remove(a.ID);
            if (CatchUp == a.ID)
            {
                EndCatchUp();
            }
            Say(null, Loc.En("timeline.left_the_turn_order_not_waited", ("a", a.Name)));
        }

        static int MostBehind() => _held.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;

        static void DropStale()
        {
            if (_held.Count == 0)
            {
                return;
            }
            foreach (var id in _held.Keys.ToList())
            {
                var a = Get(id);
                if (a == null || !a.IsAlive || !a.PartyActive || !Party.Contains(a) || !Game1.LoadedArchitects.Contains(a) || OutOfTime(a))
                {
                    _held.Remove(id);
                    if (CatchUp == id)
                    {
                        EndCatchUp();
                    }
                }
            }
        }

        static bool GiveCatchUpTurn(int id)
        {
            var a = Get(id);
            int i = a == null ? -1 : Game1.LoadedArchitects.IndexOf(a);
            if (i < 0)
            {
                _held.Remove(id);
                return false;
            }
            if (CantAct(a) && !LiveUntilAble(a))
            {
                return false;
            }
            if (_stashIndex < 0)
            {
                _stashIndex = Game1.ArchitectIndex;
            }
            CatchUp = id;
            a.CooldownCycles = 0;
            Game1.ArchitectIndex = i;   // the party screen takes its turn-holder from the turn order
            BeginTurn(a);
            return true;
        }

        static void EndCatchUp()
        {
            CatchUp = 0;
            if (_stashIndex >= 0)
            {
                Game1.ArchitectIndex = _stashIndex;
            }
            _stashIndex = -1;
        }

        static void BeginTurn(Architect a)
        {
            Game1.MostRecentPartyTurnArchitect = a;
            if (a.TryPickUpItemType != "")
            {
                Game1.GameState = "trypickup";
            }
            else if (a.TryDropItemType != "")
            {
                Game1.GameState = "trydrop";
            }
            else if (a.TryTakeItemType != "")
            {
                Game1.GameState = "trytake";
            }
            else if (a.TryPlaceItemType != "")
            {
                Game1.GameState = "tryplace";
            }
            else if (a.MessagesNotRespondedTo.Count() > 0 && MessageDue(a))
            {
                Game1.GameState = "messagereply";
            }
            else
            {
                Game1.GameState = "partyturn";
            }
            Game1.InInventory = false;
        }

        public static bool MessageDue(Architect a)
        {
            var m = a?.MessagesNotRespondedTo?.FirstOrDefault();
            if (m == null)
            {
                return false;
            }
            if (!Active || !_held.TryGetValue(a.ID, out var clock))
            {
                return true;
            }
            return m.SentCycle <= clock;
        }

        // claims ("tlclaim" actions)
        // the character this player would take the turn with (null: none can)
        public static Architect ClaimCandidate(int player)
        {
            if (!Active || Mode == Phase.Combat || Together)
            {
                return null;
            }
            var mine = Party.Where(a => a.IsAlive && a.PartyActive && MultiplayerGame.OwnerOf(a) == player && !OutOfTime(a)).OrderBy(a => a.ID).ToList();
            if (mine.Count == 0)
            {
                return null;
            }
            var held = mine.Where(a => _held.ContainsKey(a.ID)).OrderBy(a => _held[a.ID]).ToList();
            if (Mode == Phase.Transition)
            {
                return held.FirstOrDefault();
            }
            if (held.Count > 0)
            {
                return held[0];
            }
            var view = MultiplayerGame.ViewCharacter();
            return view != null && mine.Contains(view) ? view : mine[0];
        }

        public static bool ClaimFits(int player, int actorId)
        {
            if (!Active || Mode == Phase.Combat || Together || !PartyScreen(Game1.GameState))
            {
                return false;
            }
            var a = Get(actorId);
            if (a == null || !a.IsAlive || !a.PartyActive || !Party.Contains(a) || MultiplayerGame.OwnerOf(a) != player)
            {
                return false;
            }
            if (OutOfTime(a))
            {
                return false;
            }
            if (Mode == Phase.Transition && !_held.ContainsKey(a.ID))
            {
                return false;
            }
            return true;
        }

        static bool OutOfTime(Architect a) => TimeFreeze.IsFrozen(a) || Fractal.IsFractal(a);

        // the party screen, or one of the turn-holder's own screens over it
        public static bool PartyScreen(string st) => st == "partyturn" || st == "tradegui" || st == "crafting" || st == "charedit" || st == "partymanagement" || st == "imbuementmanage";

        public static void ApplyClaim(int player, int actorId)
        {
            if (!ClaimFits(player, actorId))
            {
                return;
            }
            var y = Get(actorId);
            var cur = Game1.MostRecentPartyTurnArchitect;
            if (y != cur && Game1.GameState != "partyturn")
            {
                // the turn-holder had one of their own screens open
                if (Game1.GameState == "crafting" && cur != null)
                {
                    cur.Crafting = false;
                }
                Game1.IsInGui = false;
                Game1.GameState = "partyturn";
            }
            Say(null, Loc.En("timeline.claim_by_player_for_turn_was", ("player", player), ("y", y.Name), ("cur", cur?.Name), ("T", (y == cur ? Loc.En("timeline.already_theirs") : ""))));
            if (y == cur)
            {
                return;
            }
            bool behind = _held.ContainsKey(y.ID);
            // too far ahead of whoever is slowest
            if (AheadOfSlowest(y) >= CapCycles)
            {
                Say(Loc.S("timeline.can_t_go_on_yet_someone", ("name", y.Name), ("value", string.Format("{0:0}", AheadOfSlowest(y) / 10))));
                return;
            }
            // whoever had the turn steps aside, frozen where they are
            if (CatchUp != 0)
            {
                CatchUp = 0;
            }
            else if (cur != null && Party.Contains(cur) && !_held.ContainsKey(cur.ID))
            {
                _held[cur.ID] = W;
            }
            if (behind && GiveCatchUpTurn(y.ID))
            {
                return;
            }
            // in the present, waiting on their last action: the world moves on until it's their turn
            if (_stashIndex >= 0)
            {
                Game1.ArchitectIndex = _stashIndex;
                _stashIndex = -1;
            }
            Driver = y.ID;
            Game1.GameState = "otherturn";
        }

        public static void Acting(Architect actor)
        {
            if (!Active || actor == null || actor.ID == CatchUp)
            {
                return;
            }
            // a held character acting outside a catch-up turn
            if (_held.ContainsKey(actor.ID))
            {
                _held.Remove(actor.ID);
                Say(null, Loc.En("timeline.acted_outside_a_catch_up_turn", ("actor", actor.Name)));
            }
            if (Mode == Phase.Explore && !Together && Party.Contains(actor))
            {
                Driver = actor.ID;
            }
        }

        public static bool WouldTake(int actorId) => Get(actorId) is Architect a && AheadOfSlowest(a) < CapCycles;

        public static bool MayAct(Architect a)
        {
            if (!Active || Mode != Phase.Explore || Together || a == null)
            {
                return true;
            }
            if (Game1.GameState != "partyturn")
            {
                return true;
            }
            return AheadOfSlowest(a) < CapCycles;
        }

        // acting from the past
        static readonly HashSet<string> TalkCommands = new HashSet<string>
        {
            "greet", "farewell", "thank", "apologize", "offer_assistance", "inform_quest", "tell_story_about", "compliment", "insult",
            "examine", "recall_information", "read_object", "write_composition", "write_about_topic", "perform_composition", "wait",
        };

        public static void BeforeCommand(Architect actor, string cmd, List<Entity> subjects)
        {
            if (!Active || actor == null || actor.ID != CatchUp || !_held.ContainsKey(actor.ID))
            {
                return;
            }
            if (cmd.StartsWith("ask_") || TalkCommands.Contains(cmd))
            {
                return;
            }
            if (subjects == null || !subjects.Any(s => Physical(actor, s)))
            {
                return;
            }
            Live(actor, W - _held[actor.ID]);
            _held[actor.ID] = W;
            Say(Loc.S("timeline.steps_into_the_present", ("actor", actor.Name)));
        }

        static bool Physical(Architect actor, Entity s)
        {
            if (s == null || s.ID < 0 || s == actor)
            {
                return false;
            }
            if (s is Architect)
            {
                return true;
            }
            if (s is Object o)
            {
                if (actor.BodyParts.Contains(o) || actor.Clothing.Contains(o) || actor.Inventory.Contains(o))
                {
                    return false;
                }
                if (actor.Inventory.Any(i => i.ContainedObjects != null && i.ContainedObjects.Contains(o)))
                {
                    return false;
                }
                return true;
            }
            return false;
        }

        // taking the turn from input (local)
        static List<Keys> _pendingKeys;
        static DateTime _pendingUntil;
        static readonly HashSet<Keys> NotAClaim = new HashSet<Keys>
        {
            Keys.Escape, Keys.Tab, Keys.OemTilde, Keys.LeftShift, Keys.RightShift, Keys.LeftControl, Keys.RightControl, Keys.LeftAlt, Keys.RightAlt,
            Keys.F1, Keys.F2, Keys.F3, Keys.F4, Keys.F5, Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10, Keys.F11, Keys.F12, Keys.Enter,
        };

        public static void KeepKeys(IEnumerable<Keys> keys) { _pendingKeys = keys.ToList(); _pendingUntil = DateTime.UtcNow.AddSeconds(4); }
        public static List<Keys> TakeKeys()
        {
            if (_pendingKeys == null)
            {
                return null;
            }
            var k = DateTime.UtcNow <= _pendingUntil ? _pendingKeys : null;
            _pendingKeys = null;
            return k;
        }
        static (int X, int Y, bool Right)? _pendingClick;
        public static void KeepClick(int x, int y, bool right) { _pendingClick = (x, y, right); _pendingUntil = DateTime.UtcNow.AddSeconds(4); }
        public static (int, int, bool)? TakeClick()
        {
            var c = _pendingClick;
            _pendingClick = null;
            return c != null && DateTime.UtcNow <= _pendingUntil ? c : null;
        }

        static bool Together => GroupTravel.On || SweepVote.On || Resting;
        static bool Resting => Party.Any(a => a.HealTryCycles > 0);

        public static bool Free => Active && Mode == Phase.Explore && !Together;

        public static bool LocalAtCap
        {
            get
            {
                if (!Free)
                {
                    return false;
                }
                var cur = Game1.TurnHolderWhileDrawing ?? Game1.MostRecentPartyTurnArchitect;
                var me = cur != null && MultiplayerGame.OwnerOf(cur) == Multiplayer.LocalId ? cur : ClaimCandidate(Multiplayer.LocalId);
                return me != null && !_held.ContainsKey(me.ID) && me.ID != CatchUp && Lead >= CapCycles;
            }
        }

        public static List<Keys> ClaimKeys(List<Keys> pressed) => pressed.Where(k => !NotAClaim.Contains(k)).ToList();

        // resume (rejoining copies)
        public sealed class State
        {
            public bool On; public int Cap; public int Mode; public int Driver, CatchUp, Stash, Calm;
            public Dictionary<int, double> Held;
        }
        public static State Save() => new State { On = On, Cap = CapCycles, Mode = (int)Mode, Driver = Driver, CatchUp = CatchUp, Stash = _stashIndex, Calm = _calm, Held = new Dictionary<int, double>(_held) };
        public static void Load(State s)
        {
            Reset();
            if (s == null)
            {
                return;
            }
            On = s.On; CapCycles = s.Cap > 0 ? s.Cap : DefaultCapCycles; Mode = (Phase)s.Mode; Driver = s.Driver; CatchUp = s.CatchUp; _stashIndex = s.Stash; _calm = s.Calm;
            if (s.Held != null)
            {
                foreach (var kv in s.Held) _held[kv.Key] = kv.Value;
            }
        }

        // the bar
        public static Action<Architect, int, int, double> DrawHead;
        public const int BarHeight = 64;
        public const int HeadRows = 21, HeadTop = 4;
        const double HeadScale = 0.13;
        // the strip at the bottom of the Nearby Sentients panel
        public static Rectangle BarRect
        {
            get
            {
                // the shop
                if (Game1.GameState == "tradegui")
                {
                    return new Rectangle(100, 1440 - BarHeight - 24, 1880, BarHeight);
                }
                var p = UILayouts.PanelRect(UILayouts.Main, "sentients", new Rectangle(0, 0, 2560, 1440));
                return new Rectangle(p.X + 14, p.Bottom - BarHeight - 10, p.Width - 28, BarHeight);
            }
        }

        // Test: the screen the bar was last drawn on
        public static string DrawnOn = "";
        public static void Draw(SpriteBatch sb)
        {
            if (!Active)
            {
                return;
            }
            DrawnOn = Game1.GameState;
            var font = Game1.BabyShibafont;
            var r = BarRect;
            UITheme.Fill(sb, r, Color.Black * 0.82f);
            UITheme.Outline(sb, r, UITheme.EdgeDim);

            // the mode, on the left
            string mode = (Mode == Phase.Explore ? Loc.T("timeline.explore") : (Mode == Phase.Transition ? Loc.T("timeline.catching_up") : Loc.T("timeline.combat")));
            Color modeColor = Mode == Phase.Explore ? UITheme.Lore : Mode == Phase.Transition ? UITheme.Notice : UITheme.Combat;
            sb.DrawString(font, Loc.Show(mode), new Vector2(r.X + 12, r.Y + 6), modeColor);
            sb.DrawString(font, Loc.Show(Hint()), new Vector2(r.X + 12, r.Y + 34), UITheme.TextMuted, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);

            // the track
            int x0 = r.X + 260, xNow = r.Right - 120, trackY = r.Y + r.Height - 14;
            double span = Math.Max(CapCycles, Lead) * 1.15;
            span = Math.Ceiling(span / 50) * 50;
            double ppc = (xNow - x0) / span;
            UITheme.Fill(sb, new Rectangle(x0, trackY, r.Right - 14 - x0, 2), UITheme.EdgeDim);
            for (int c = 0; c <= span; c += 10)
            {
                int x = xNow - (int)Math.Round(c * ppc);
                bool major = c % 50 == 0;
                UITheme.Fill(sb, new Rectangle(x, trackY - (major ? 12 : 6), 2, major ? 12 : 6), major ? UITheme.TextMuted : UITheme.TextFaint);
                if (major && c > 0)
                {
                    sb.DrawString(font, Loc.Show($"-{c / 10}s"), new Vector2(x + 4, trackY - 30), UITheme.TextFaint, 0f, Vector2.Zero, 0.65f, SpriteEffects.None, 0f);
                }
            }
            for (int c = 10; c <= 60; c += 10)   // the future: just for show
            {
                int x = xNow + (int)Math.Round(c * ppc);
                if (x > r.Right - 16)
                {
                    break;
                }
                UITheme.Fill(sb, new Rectangle(x, trackY - 6, 2, 6), UITheme.TextFaint * 0.5f);
            }
            // the cap
            if (Mode == Phase.Explore)
            {
                int xc = xNow - (int)Math.Round(CapCycles * ppc);
                for (int y = r.Y + 6; y < trackY; y += 8) UITheme.Fill(sb, new Rectangle(xc, y, 2, 4), UITheme.Danger * 0.7f);
            }
            // the present
            UITheme.Fill(sb, new Rectangle(xNow - 3, r.Y + 4, 6, r.Height - 8), Color.White);

            // the players: heads on the track
            var placed = new List<int>();
            foreach (var p in Multiplayer.Players.OrderBy(p => p.Id))
            {
                var ch = Party.Where(a => a.IsAlive && MultiplayerGame.OwnerOf(a) == p.Id).OrderBy(ClockOf).FirstOrDefault();
                if (ch == null)
                {
                    continue;
                }
                double behind = W - ClockOf(ch);
                int x = xNow - (int)Math.Round(behind * ppc);
                int lift = placed.Count(px => Math.Abs(px - x) < 30) * 10;   // heads on the same spot step aside a little
                placed.Add(x);
                x -= lift * 2;
                const double s = HeadScale;
                int hx = x - (int)(150 * s), hy = r.Y + 4 - (int)(1000 * s) * HeadTop / 50;
                bool drew = false;
                if (DrawHead != null)
                {
                    try { DrawHead(ch, hx, hy, s); drew = true; } catch { }
                }
                if (!drew)
                {
                    var d = new Rectangle(x - 14, r.Y + 8, 28, 28);
                    UITheme.Fill(sb, d, p.Color);
                    sb.DrawString(font, Loc.Show(p.Name.Substring(0, 1)), new Vector2(d.X + 7, d.Y + 1), Color.Black);
                }
                UITheme.Fill(sb, new Rectangle(x - 10, trackY - 3, 20, 4), p.Color);   // their colour under the head
            }
            sb.DrawString(font, Loc.T("timeline.present"), new Vector2(xNow + 10, trackY - 26), Color.White, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
        }

        static string Hint()
        {
            var me = Multiplayer.LocalId;
            if (Mode == Phase.Combat)
            {
                return Loc.T("timeline.strict_turns_until_the_fight_ends");
            }
            var cur = Game1.TurnHolderWhileDrawing ?? Game1.MostRecentPartyTurnArchitect;
            bool mine = cur != null && MultiplayerGame.OwnerOf(cur) == me;
            if (Mode == Phase.Transition)
            {
                return (ClaimCandidate(me) != null ? Loc.T("timeline.a_fight_act_to_catch_up") : Loc.T("timeline.waiting_for_the_others_to_catch"));
            }
            if (LocalAtCap || (mine && !MayAct(cur)))
            {
                var slow = _held.OrderBy(kv => kv.Value).Select(kv => Get(kv.Key)).FirstOrDefault();
                string who = slow == null ? "someone" : Multiplayer.Player(MultiplayerGame.OwnerOf(slow))?.Name ?? slow.Name;
                return Loc.T("timeline.waiting_for_s_behind", ("who", who), ("value", string.Format("{0:0}", Lead / 10)));
            }
            if (Free)
            {
                var mineNow = mine ? cur : ClaimCandidate(me);
                double behind = mineNow == null ? 0 : W - ClockOf(mineNow);
                return (behind >= 10 ? Loc.T("timeline.you_re_s_behind_act_to", ("value", string.Format("{0:0}", behind / 10))) : Loc.T("timeline.act_whenever_you_like"));
            }
            return Loc.T("timeline.group_travel_taking_turns");
        }
    }
}
