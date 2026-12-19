using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NetAction = Lightrealm.MultiplayerGame.NetAction;

namespace Lightrealm
{
    public static class MpScenarios
    {
        public static bool On => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIGHTREALM_SCEN"));
        static readonly string[] All = { "reaction", "message", "cap", "pickup", "itemcard", "sweep", "party", "trade", "craft", "charedit", "settings", "gather", "rupture", "quest", "persuade", "raze", "gate", "fightstop" };
        static List<string> List
        {
            get
            {
                var v = Environment.GetEnvironmentVariable("LIGHTREALM_SCEN") ?? "";
                return v == "all" ? All.ToList() : v.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            }
        }

        static Action<string> _log = _ => { };
        static Random _r = new Random(5);
        static string _cur = "";            // the scenario every copy is in (set by the applied "begin")
        static int _index = -1;             // host: the last scenario begun
        static int _step, _wait, _frames, _stepFrames;
        static bool _finishedSent, _allDone;
        static readonly Dictionary<string, (int Pass, int Fail)> _results = new();
        static readonly List<string> _failLines = new();
        static World W => Game1.GameWorld;
        static Architect Me => MultiplayerGame.OwnCharacter();
        static int Local => Multiplayer.LocalId;
        static List<Architect> Party => W?.GamePlayerAssociation?.ActiveParty?.Architects?.ToList() ?? new List<Architect>();
        static Architect CharOf(int player) => Party.Where(a => MultiplayerGame.OwnerOf(a) == player && Multiplayer.Players.Any(p => p.ArchitectId == a.ID)).FirstOrDefault()
                                                ?? Party.FirstOrDefault(a => MultiplayerGame.OwnerOf(a) == player);
        static int Owner(Architect a) => Math.Max(0, MultiplayerGame.OwnerOf(a));

        static void Check(bool ok, string what)
        {
            var k = _cur.Length > 0 ? _cur : "general";
            var r = _results.TryGetValue(k, out var x) ? x : (0, 0);
            _results[k] = ok ? (r.Item1 + 1, r.Item2) : (r.Item1, r.Item2 + 1);
            string line = $"CHECK {k} {(ok ? "PASS" : "FAIL")}: {what}";
            _log(line);
            if (!ok)
            {
                _failLines.Add(line);
            }
        }
        static void Note(string s) => _log($"SCEN {_cur}: {s}");

        // input helpers (the real interface)
        static void Click(Point p) => UIPreview.InjectClick = p;
        static void RightClick(Point p) => UIPreview.InjectRightClick = p;
        static void Key(Keys k) => UIPreview.InjectKeys.Add(k);
        static bool CanAct => TurnActions.LocalCanAct;
        static List<(Rectangle Rect, Entity E)> Scene => InteractionWheel.LastSceneHitboxes.Where(e => e.Entity != null).Select(e => (e.Rect, e.Entity)).ToList();

        static bool GetTurn()
        {
            // what a player closes first: an item card (OK), the menu
            if (Game1.ItemPickupGuiLines.Count > 0 && Game1.PickupConfirm.Visible && _frames % 15 == 0)
            {
                Click(Game1.PickupConfirm.Hitbox.Center);
                return false;
            }
            if (CanAct && Game1.GameState == "partyturn")
            {
                if (InteractionWheel.IsOpen)
                {
                    Key(Keys.Escape);
                    return false;
                }
                return true;
            }
            if (!Timeline.Active)
            {
                if (!CanAct && Game1.GameState == "partyturn" && TurnActions.TurnOwner != Local)
                {
                    Mash();
                }
                return false;
            } // (turns: someone else's - mash: none of it may count)
            if (Game1.GameState != "partyturn" || _frames - _lastClaim < 20 || _frames - _anyClaim < 90)
            {
                return false;
            }
            _lastClaim = _frames;
            TurnActions.TestClaim();
            return false;
        }

        static void MenuClick(Button b)
        {
            if (!b.Visible)
            {
                if (Game1.Inventory.Visible)
                {
                    Click(Game1.Inventory.Hitbox.Center);
                }
                return;
            }
            Click(b.Hitbox.Center);
        }

        static void Setup(object data) => MultiplayerGame.Submit("test", 0, Game1.GameState, data);

        static void WaitCmd(string howLong)
        {
            if (Me != null && Me.OnGround)
            {
                Game1.RunCommandWithSubjects("stand_up", new List<Entity>());
                return;
            }
            Game1.RunCommandWithSubjects("wait", new List<Entity> { Entity.Transient(howLong) });
        }

        // what every copy watches, all scenarios
        static string _lastState = "";
        static double _leadBefore;
        static readonly HashSet<string> TurnKinds = new() { "cmd", "move", "enter", "heal", "quickescape", "quickloot", "path", "craft", "trade", "items" };
        static readonly HashSet<string> FreeKinds = new() { "imbue", "party", "charedit" };

        public static void Hook()
        {
            Architect.TestTrace = s => _log("SCEN trace: " + s);
            MultiplayerGame.BeforeApply += a =>
            {
                if (!On || W == null)
                {
                    return;
                }
                _leadBefore = Timeline.Lead;
                var actor = Entity.EntityGetOrNull<Architect>(a.Actor);
                // nobody acts on a prompt that isn't theirs
                if (a.Kind == "input" && (a.State == "reaction" || a.State == "messagereply" || a.State == "triggerrupture" || a.State.StartsWith("try")))
                {
                    var holder = Game1.MostRecentPartyTurnArchitect;
                    if (a.State == "reaction" && Game1.StoredAttack != null)
                    {
                        holder = Game1.Defender(Game1.StoredAttack) ?? holder;
                    }
                    Check(holder != null && Owner(holder) == a.Player, $"{a.State} input from player {a.Player} belongs to them (prompt is {holder?.Name}'s, player {Owner(holder)})");
                }
                // path rework P8
                if (actor != null && TurnKinds.Contains(a.Kind) && Party.Contains(actor) && (TimeFreeze.IsFrozen(actor) || Fractal.IsFractal(actor)))
                {
                    Check(false, $"{actor.Name} took a {a.Kind} action while {(TimeFreeze.IsFrozen(actor) ? "frozen in time" : "in the fractal realm")}");
                }
                // the cap: no new time-taking action from the present once someone is a cap behind
                if (Timeline.Active && Timeline.Free && TurnKinds.Contains(a.Kind) && actor != null && !Timeline.IsHeld(actor) && actor.ID != Timeline.CatchUp
                    && _leadBefore >= Timeline.CapCycles && a.Kind != "items")
                {
                    Check(false, $"{actor.Name} took a {a.Kind} action at the cap (lead {_leadBefore:0}, cap {Timeline.CapCycles})");
                }
            };
            MultiplayerGame.AfterApply += a =>
            {
                if (!On || W == null)
                {
                    return;
                }
                if (a.Kind == "test")
                {
                    return;
                }
                if (a.Kind == "tlclaim")
                {
                    _anyClaim = _frames;
                }
                // the lead never runs far past the cap
                if (Timeline.Active && Timeline.Lead > Timeline.CapCycles + 700)
                {
                    Check(false, $"lead {Timeline.Lead:0} ran far past the cap after {a}");
                }
            };
        }

        public static bool Tick(bool host, Action<string> log)
        {
            _log = log;
            _frames++;
            if (W == null || Multiplayer.Phase != "game")
            {
                return false;
            }
            string st = Game1.GameState;
            // a menu an earlier scenario left open
            var leftOpen = new Dictionary<string, string> { ["partymanagement"] = "party", ["imbuementmanage"] = "cap", ["crafting"] = "craft", ["charedit"] = "charedit", ["tradegui"] = "trade" };
            if (leftOpen.TryGetValue(st, out var owns) && _cur != owns && !(_cur == "cap" && st == "partymanagement") && _frames % 20 == 0)
            {
                Key(Keys.Escape);
            }

            // prompts: whoever they belong to sees them
            if (st != _lastState)
            {
                _log($"SCEN screen {_lastState} -> {st} (turn {Game1.MostRecentPartyTurnArchitect?.Name}[{Owner(Game1.MostRecentPartyTurnArchitect)}], lead {Timeline.Lead:0}, mode {Timeline.Mode})");
                _lastState = st;
                _promptChecked = false;
            }
            if (!_promptChecked && string.IsNullOrEmpty(Game1.StateToSwitchTo) && (st == "reaction" || st == "messagereply" || st == "triggerrupture" || st.StartsWith("try")) && TurnActions.AtWaitPointNow)
            {
                _promptChecked = true;
                var holder = st == "reaction" && Game1.StoredAttack != null ? Game1.Defender(Game1.StoredAttack) : Game1.MostRecentPartyTurnArchitect;
                bool mine = holder != null && Owner(holder) == Local;
                Check(TurnActions.PromptForSomeoneElse() == !mine, $"{st} for {holder?.Name} (player {Owner(holder)}): {(mine ? "shown here, its owner" : "covered here")}");
                if (!mine)
                {
                    Check((TurnActions.Banner() ?? "").Contains("waiting for them"), $"{st}: the banner here says who it waits for ('{TurnActions.Banner()}')");
                }
            }

            // diagnostic: a party member's blindness leaping up (seen: +100,000 a second in a fight)
            foreach (var pa in Party)
            {
                int b0 = _blind.TryGetValue(pa.ID, out var v) ? v : 0;
                if (pa.BlindCycles - b0 > 1000)
                {
                    var foe = Game1.LoadedArchitects.Where(x => x != null && x.TargetArchitect == pa).Select(x => $"{x.Name} (focus {x.Focus}, level {x.Level}, last '{x.LastCommand}', task {x.Task})");
                    _log($"SCEN BLIND {pa.Name} {b0} -> {pa.BlindCycles} at cycle {W.Cycle}; targeting them: {string.Join("; ", foe)}; said: {string.Join(" | ", Game1.Announcements.Skip(Math.Max(0, Game1.Announcements.Count - 4)).Select(t => t.Data))}");
                }
                _blind[pa.ID] = pa.BlindCycles;
            }

            // the scenario sequence
            if (host && (_index < 0 || (Finished(_cur) && !_allDone)))
            {
                if (_index + 1 >= List.Count)
                {
                    if (!_allDone && Finished(_cur))
                    {
                        _allDone = true;
                        Summary();
                        Multiplayer.SendChat("SCENALLDONE");
                    }
                }
                else if (_frames % 60 == 0 && (_index < 0 ? Party.Count >= Multiplayer.Players.Count && st == "partyturn" : true))
                {
                    Setup(new { Op = "begin", Name = List[_index + 1] });
                }
            }
            if (!host && !_allDone && Multiplayer.Chat.Any(c => c.Text == "SCENALLDONE"))
            {
                _allDone = true;
                Summary();
            }
            if (_allDone)
            {
                return true;
            }
            if (_cur.Length == 0 || _finishedSent)
            {
                return false;
            }

            _stepFrames++;
            if (_wait > 0)
            {
                _wait--;
                return false;
            }
            // a prompt of ours that the scenario isn't about
            if ((st == "messagereply" || st == "reaction" || st.StartsWith("try")) && TurnActions.AtWaitPointNow && _frames % 60 == 30)
            {
                var holder = st == "reaction" && Game1.StoredAttack != null ? Game1.Defender(Game1.StoredAttack) : Game1.MostRecentPartyTurnArchitect;
                if (holder != null && Owner(holder) == Local)
                {
                    Key(st.StartsWith("try") ? Keys.D3 : st == "messagereply" ? Keys.T : Keys.S);
                    Note($"answered {st} for {holder.Name}");
                }
            }
            if (MultiplayerScreens.ChatOpen)
            {
                Key(Keys.Escape);
                return false;
            }
            if (st == "optionsmenu" && _cur != "settings" && _frames % 30 == 0)
            {
                Key(Keys.Escape);
                Note("closing the settings");
                return false;
            }
            // turns (Timeline off)
            if (!Timeline.Active && st == "partyturn" && CanAct)
            {
                if (++_idleTurn > 150)
                {
                    _idleTurn = 0;
                    WaitCmd(Loc.En("command_processor.a_second"));
                    Note("passed an idle turn");
                    return false;
                }
            }
            else
            {
                _idleTurn = 0;
            }
            bool done;
            try { done = Run(_cur, host); }
            catch (Exception ex) { Check(false, "the scenario script threw: " + ex.Message); done = true; }
            if (!done && _stepFrames > 60 * 240)
            {
                Check(false, $"timed out at step {_step} on {st}");
                done = true;
            }
            if (done)
            {
                _finishedSent = true;
                Multiplayer.SendChat($"SCENDONE {_cur} {Multiplayer.LocalName}");
                Note("finished");
            }
            return false;
        }
        public static void DeathScreen(Action<string> log)
        {
            _log = log;
            if (_cur == "fractal")
            {
                var b = B;
                Check(Fractal.PartyLost() && Fractal.LostToFractal(), $"the party is lost to the fractal realm on this copy (B {Fractal.State(b)})");
                Check(Game1.Exposition.Concat(Game1.Announcements).Any(t => t?.Data == Fractal.LostText), "the loss names the fractal realm");
            }
            Summary();
        }
        static bool _promptChecked;
        static int _lastClaim, _idleTurn, _anyClaim = -1000;
        static readonly Dictionary<int, int> _blind = new();

        static bool Finished(string name)
        {
            if (name.Length == 0)
            {
                return true;
            }
            int n = Multiplayer.Chat.Where(c => c.Text != null && c.Text.StartsWith($"SCENDONE {name} ")).Select(c => c.Text).Distinct().Count();
            return n >= Multiplayer.Players.Count;
        }

        static void Next(int frames = 0) { _step++; _stepFrames = 0; _wait = frames; Note($"step {_step}"); }

        static void Summary()
        {
            _log("SCEN results: " + string.Join(", ", _results.Select(k => $"{k.Key} {k.Value.Pass} pass / {k.Value.Fail} fail")));
            foreach (var l in _failLines.Distinct().Take(40)) _log("SCEN failed: " + l);
        }

        // the scenarios
        static readonly Dictionary<string, object> _s = new();   // per-scenario scratch
        static T Get<T>(string k, T d = default) => _s.TryGetValue(k, out var v) ? (T)v : d;
        static void Put(string k, object v) => _s[k] = v;

        static bool Run(string name, bool host)
        {
            switch (name)
            {
                case "reaction": return Reaction(host);
                case "message": return Message(host);
                case "cap": return Cap(host);
                case "pickup": return Pickup(host);
                case "party": return PartyMgmt(host);
                case "trade": return Trade(host);
                case "craft": return Craft(host);
                case "rupture": return Rupture(host);
                case "charedit": return CharEdit(host);
                case "gather": return Gather(host);
                case "settings": return Settings(host);
                case "itemcard": return ItemCard(host);
                case "nested": return Nested(host);
                case "heal": return Heal(host);
                case "sweep": return Sweep(host);
                case "fightstop": return FightStop(host);
                case "quest": return QuestFlow(host);
                case "persuade": return PersuadeFlow(host);
                case "raze": return RazeFlow(host);
                case "gate": return GateFlow(host);
                case "lorepick": return LorePickFlow(host);
                case "reforge": return ReforgeFlow(host);
                case "timestop": return TimeStopFlow(host);
                case "displace": return DisplaceFlow(host);
                case "phase": return PhaseFlow(host);
                case "voidlink": return VoidLinkFlow(host);
                case "crossing": return CrossingFlow(host);
                case "fractal": return FractalFlow(host);
                case "b1": return B1HeldKnockedOut(host);
                case "b2": return B2BenchedWhileHeld(host);
                case "b3": return B3DriverCantAct(host);
                case "b4": return B4LateJoinOwner(host);
                case "b7": return B7PhaseChoice(host);
                case "b8": return B8ReviveInCatchUp(host);
                case "b10": return B10ManyCharacters(host);
                default: Check(false, "no such scenario " + name); return true;
            }
        }

        static bool IsA => Local == 1;
        // Fragments a character carries, loose or in a bag
        static int Frags(Architect a) => a.Inventory.Count(o => o.Type == "fragment") + a.Inventory.Where(o => o.ContainedObjects != null).Sum(o => o.ContainedObjects.Count(c => c.Type == "fragment"))
                                          + 50 * a.Inventory.Count(o => o.Type == "prism" && o.Name == null);   // (every 50 over 50 become a prism)
        static Architect A => CharOf(1);
        static Architect B => CharOf(0);

        static void Mash()
        {
            if (_frames % 5 != 0)
            {
                return;
            }
            Key(new[] { Keys.D1, Keys.D2, Keys.D3, Keys.Enter, Keys.Space, Keys.S, Keys.D, Keys.R, Keys.T }[_r.Next(9)]);
            if (_r.Next(2) == 0)
            {
                Click(new Point(_r.Next(100, 2460), _r.Next(100, 1340)));
            }
        }

        // reaction
        static bool Reaction(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "attack", Victim = A.ID });
                    }
                    Put("seen", 0); Next(30); return false;
                case 1:
                case 2:
                {
                    var victim = _step == 1 ? A : B;
                    if (st == "reaction" && Game1.StoredAttack != null && TurnActions.AtWaitPointNow)
                    {
                        var d = Game1.Defender(Game1.StoredAttack);
                        if (d != null && Owner(d) == Local)
                        {
                            if (_stepFrames % 40 == 20)
                            {
                                Key(new[] { Keys.S, Keys.D, Keys.J, Keys.R, Keys.P, Keys.B }[_r.Next(6)]);
                            }
                        } // react (any of the reactions)
                        else
                        {
                            Mash();
                        }
                        if (d == victim)
                        {
                            Put("seen" + _step, Get<int>("seen" + _step) + 1);
                        }
                    }
                    else if (Get<int>("seen" + _step) > 0 && st == "partyturn" && _stepFrames > 600)
                    {
                        Check(true, $"{victim.Name} was attacked and reacted ({Get<int>("seen" + _step)} reaction frames)");
                        if (host)
                        {
                            Setup(new { Op = "calm" });
                        }
                        if (_step == 1 && host)
                        {
                            Setup(new { Op = "attack", Victim = B.ID });
                        }
                        Next(60);
                    }
                    else if (_stepFrames > 60 * 120)
                    {
                        Check(false, $"no reaction for {victim.Name} in 2 minutes (screen {st}, mode {Timeline.Mode})");
                        if (host)
                        {
                            Setup(new { Op = "calm" });
                        }
                        Next(60);
                    }
                    else if (st == "partyturn" && !Timeline.Free && CanAct && _stepFrames % 30 == 0)
                    {
                        // our turn in the fight: hold the ground (reposition) so the fight goes on
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    else if (st == "partyturn" && Timeline.Free && _frames % 40 == (IsA ? 0 : 20) && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second")); // time passes: the attacker closes in
                    }
                    return false;
                }
                default:
                    // the fight is called off: turns go on (a second at a time) until it's calm again
                    if (st == "partyturn" && CanAct && _frames % 20 == 0)
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    else if (st == "partyturn" && Timeline.Free && _frames % 40 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (Timeline.Mode == Timeline.Phase.Explore)
                    {
                        Check(true, "the fight ended and exploring resumed");
                        return true;
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"still {Timeline.Mode} 90 s after the fight was called off");
                        return true;
                    }
                    return false;
            }
        }

        // message: an NPC says something to A
        static bool Message(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "message", To = A.ID });
                    }
                    Next(30); return false;
                case 1:
                    if (st == "messagereply" && TurnActions.AtWaitPointNow)
                    {
                        var who = Game1.MostRecentPartyTurnArchitect;
                        Check(who == A, $"the reply screen is for {who?.Name} (the message was to {A.Name})");
                        if (Owner(who) == Local)
                        {
                            if (_stepFrames % 40 == 20)
                            {
                                Key(Keys.T);
                            }
                        }
                        else
                        {
                            Mash();
                        }
                        Put("answered", true);
                    }
                    else if (Get<bool>("answered") && st == "partyturn")
                    {
                        Check(true, "A answered the message");
                        Next(30);
                    }
                    else if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"the message never came up for {A.Name} (pending {A.MessagesNotRespondedTo.Count}, screen {st})");
                        Next(30);
                    }
                    else if (st == "partyturn" && IsA)
                    {
                        GetTurn();
                    }
                    return false;
                case 2:
                    // B walks ahead (A stays put) until A is well behind
                    if (!Timeline.Active)
                    {
                        Note("Timeline off: skipping the time part");
                        return true;
                    }
                    if (Timeline.IsHeld(A) && Timeline.Lead >= 60)
                    {
                        if (host)
                        {
                            Setup(new { Op = "message", To = A.ID });
                        }
                        Put("sent", W.Cycle);
                        Put("aclock", Timeline.PlayerClock(1));
                        Next(30);
                        return false;
                    }
                    if (!IsA && st == "partyturn" && _frames % 20 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.two_seconds"));
                    }
                    if (_stepFrames > 60 * 120)
                    {
                        Check(false, $"couldn't put A behind (lead {Timeline.Lead}, A held {Timeline.IsHeld(A)})");
                        return true;
                    }
                    return false;
                case 3:
                {
                    // A acts a second at a time; the message must not come up before A's own clock reaches it
                    double sent = Get<double>("sent");
                    if (st == "messagereply" && Game1.MostRecentPartyTurnArchitect == A && TurnActions.AtWaitPointNow)
                    {
                        double clock = Timeline.IsHeld(A) ? Timeline.PlayerClock(1) : W.Cycle;
                        Check(clock >= sent - 1, $"A heard the message at their clock {clock:0} (said at {sent:0}, A was at {Get<double>("aclock"):0})");
                        if (IsA && _stepFrames % 40 == 20)
                        {
                            Key(Keys.T);
                        }
                        else if (!IsA)
                        {
                            Mash();
                        }
                        Put("heard", true);
                    }
                    else if (Get<bool>("heard") && st == "partyturn")
                    {
                        Next(30);
                    }
                    else if (IsA && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"A never heard the message (A held {Timeline.IsHeld(A)}, clock {Timeline.PlayerClock(1):0}, said at {sent:0})");
                        return true;
                    }
                    return false;
                }
                default: return true;
            }
        }

        // the cap
        static bool Cap(bool host)
        {
            string st = Game1.GameState;
            if (!Timeline.Active)
            {
                Note("Timeline off: skipped");
                return true;
            }
            switch (_step)
            {
                case 0:
                    if (Timeline.Lead >= Timeline.CapCycles)
                    {
                        Note($"at the cap (lead {Timeline.Lead:0})");
                        Next(30);
                        return false;
                    }
                    if (!IsA && st == "partyturn" && _frames % 15 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.three_seconds"));
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"never reached the cap (lead {Timeline.Lead})");
                        return true;
                    }
                    return false;
                case 1:
                    // B mashes everything for a while (the cap must hold); A does nothing
                    if (!IsA)
                    {
                        Mash();
                    }
                    if (_stepFrames > 60 * 8)
                    {
                        Check(Timeline.Lead < Timeline.CapCycles + 700, $"the cap held while B mashed (lead {Timeline.Lead:0})");
                        Next(20);
                    }
                    return false;
                case 2:
                    // B opens the screens that take no time
                    if (IsA)
                    {
                        if (_stepFrames > 60 * 20)
                        {
                            Next();
                        }
                        return false;
                    }
                    if (InteractionWheel.IsOpen)
                    {
                        Key(Keys.Escape);
                        return false;
                    }
                    if (st == "partyturn" && _stepFrames % 40 == 10 && TurnActions.TurnOwner == Local)
                    {
                        MenuClick(Game1.ManageImbuements);
                        if (_stepFrames % 200 == 10)
                        {
                            Note("clicking Manage Imbuements: " + TurnActions.CapDebug);
                        }
                    }
                    if (st == "imbuementmanage")
                    {
                        Check(true, "Manage Imbuements opens at the cap");
                        Key(Keys.Escape);
                        Next(30);
                    }
                    else if (_stepFrames > 60 * 15)
                    {
                        Check(false, $"Manage Imbuements didn't open at the cap (screen {st}, turn {Game1.MostRecentPartyTurnArchitect?.Name}, owner {TurnActions.TurnOwner}, lead {Timeline.Lead:0}; {TurnActions.CapDebug})");
                        Next(30);
                    }
                    return false;
                case 3:
                    if (IsA)
                    {
                        Next();
                        return false;
                    }
                    if (st == "partyturn" && _stepFrames % 40 == 10 && TurnActions.TurnOwner == Local)
                    {
                        MenuClick(Game1.PartyManagement);
                    }
                    if (st == "partymanagement")
                    {
                        Check(true, "Manage Party opens at the cap");
                        Key(Keys.Escape);
                        Next(30);
                    }
                    else if (_stepFrames > 60 * 15)
                    {
                        Check(false, $"Manage Party didn't open at the cap (screen {st}, owner {TurnActions.TurnOwner})");
                        Next(30);
                    }
                    return false;
                case 4:
                    // A catches up with waits; then B may act again
                    if (Timeline.Lead < Timeline.CapCycles)
                    {
                        Check(true, $"A caught up with waits (lead {Timeline.Lead:0})");
                        Next(30);
                        return false;
                    }
                    if (IsA && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.five_seconds"));
                    }
                    if (_stepFrames > 60 * 120)
                    {
                        Check(false, $"A couldn't catch up (lead {Timeline.Lead:0}, A held {Timeline.IsHeld(A)})");
                        return true;
                    }
                    return false;
                case 5:
                    if (IsA)
                    {
                        return true;
                    }
                    if (st == "partyturn" && _frames % 20 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                        Put("moved", true);
                    }
                    if (Get<bool>("moved") && _stepFrames > 120)
                    {
                        Check(true, "B acts again after the catch-up");
                        return true;
                    }
                    if (_stepFrames > 60 * 30)
                    {
                        Check(false, $"B still can't act (lead {Timeline.Lead:0}, at cap {Timeline.LocalAtCap})");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // picking up a big stack
        static bool Pickup(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "stack", Who = A.ID, N = 80 });
                    }
                    Next(40); return false;
                case 1:
                {
                    var g = A.Room != null ? A.Room.Objects : A.Block.Objects;
                    string tally = $"loose {A.Inventory.Count(o => o.Type == "fragment")} in bags {Frags(A) - A.Inventory.Count(o => o.Type == "fragment")} ground {g.Count(o => o.Type == "fragment")} inv items {A.Inventory.Count}";
                    if (tally != Get<string>("tally", ""))
                    {
                        Note($"{st}: {tally}");
                        Put("tally", tally);
                    }
                }
                    if (!IsA)
                    {
                        if (st.StartsWith("try"))
                        {
                            Mash();
                        }
                        return Multiplayer.Chat.Any(c => c.Text == "SCENPICKDONE") || _stepFrames > 60 * 60;
                    }
                    if (InteractionWheel.IsOpen)
                    {
                        var pick = InteractionWheel.DebugActs.FirstOrDefault(x => x.Label != null && x.Label.StartsWith(Loc.En("interaction_wheel.pick_up")));
                        if (pick.Label == null)
                        {
                            Note($"wheel on {InteractionWheel.DebugTarget?.GetType().Name} {(InteractionWheel.DebugTarget as Object)?.Type}: {string.Join(", ", InteractionWheel.DebugActs.Select(x => x.Label))}");
                        }
                        if (pick.Label != null)
                        {
                            Click(pick.Hit.Center);
                            Put("before", Frags(A));
                            Put("cycle", W.Cycle);
                            Put("clock", Timeline.Active ? Timeline.PlayerClock(1) : W.Cycle);
                        }
                        else
                        {
                            Key(Keys.Escape);
                        }
                        _wait = 10; return false;
                    }
                    if (st == "trypickup" && TurnActions.AtWaitPointNow)
                    {
                        Key(Keys.D3);
                        _wait = 20;
                        Put("chose", true);
                        return false;
                    }
                    if (Get<bool>("chose") && st == "partyturn" && CanAct)
                    {
                        int got = Frags(A) - Get<int>("before");
                        double spent = (Timeline.Active ? Timeline.PlayerClock(1) : W.Cycle) - Get<double>("clock");
                        if (Timeline.Active && !Timeline.IsHeld(A))
                        {
                            spent = W.Cycle - Get<double>("cycle");
                        }
                        var hereNow = A.Room != null ? A.Room.Objects : A.Block.Objects;
                        Note($"fragments: carried {Get<int>("before")} -> {Frags(A)}, on the ground now {hereNow.Count(o => o.Type == "fragment")}, room {A.Room?.ID}, clicked {Get<string>("what")}");
                        Check(got >= 80, $"picked up {got} fragments at once");
                        Check(spent <= 30, $"picking up the stack took {spent:0} cycles (a stack is capped at a moment)");
                        Multiplayer.SendChat("SCENPICKDONE");
                        return true;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        // the stack where it can be clicked
                        var row = Game1.EntityHitboxes.Where(h => h.Item2 is Object o && o.Type == "fragment" && !Scene.Any(sc => sc.Rect == h.Item1)).Select(h => h.Item1).FirstOrDefault();
                        var frag = Scene.FirstOrDefault(s => s.E is Object o && o.Type == "fragment");
                        Point? at = row.Width > 0 ? row.Center : (Point?)null;
                        if (at == null && frag.E != null)
                        {
                            var people = Scene.Where(sc => sc.E is Architect).Select(sc => sc.Rect).ToList();
                            for (int yy = frag.Rect.Top + 2; yy < frag.Rect.Bottom && at == null; yy += 6)
                                for (int xx = frag.Rect.Left + 2; xx < frag.Rect.Right && at == null; xx += 6)
                                    if (!people.Any(r => r.Contains(xx, yy)))
                                    {
                                        at = new Point(xx, yy);
                                    }
                        }
                        if (at != null)
                        {
                            RightClick(at.Value);
                            Put("what", row.Width > 0 ? "Objects-list row" : "the pile");
                        }
                        else if (_stepFrames > 60 * 20)
                        {
                            Check(false, "no fragment to click (scene or Objects list)");
                            return true;
                        }
                    }
                    return false;
            }
            return true;
        }

        // party management
        static bool PartyMgmt(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "companion", Owner = 0 });
                    }
                    Next(40); return false;
                case 1:
                {
                    var comp = Party.FirstOrDefault(a => Owner(a) == 0 && a != B);
                    if (comp == null)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, "no companion joined");
                            return true;
                        }
                        return false;
                    }
                    Put("comp", comp.ID);
                    Put("snap", string.Join(",", Party.Select(a => a.ID + ":" + a.PartyActive)));
                    Next(); return false;
                }
                case 2:
                {
                    // A clicks every row, with and without Shift+Ctrl (dismiss)
                    if (!IsA)
                    {
                        if (_stepFrames > 60 * 40)
                        {
                            Next();
                        }
                        return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        MenuClick(Game1.PartyManagement);
                    }
                    if (st == "partymanagement")
                    {
                        var rows = Game1.ArchitectRects.ToList();
                        int i = Get<int>("row");
                        if (i >= rows.Count * 2)
                        {
                            Key(Keys.Escape);
                            Next();
                            return false;
                        }
                        bool dismiss = i >= rows.Count;
                        UIPreview.HeldKeys.Clear();
                        if (dismiss)
                        {
                            UIPreview.HeldKeys.Add(Keys.LeftShift);
                            UIPreview.HeldKeys.Add(Keys.LeftControl);
                        }
                        Click(rows[i % rows.Count].Item1.Center);
                        Put("row", i + 1); _wait = 15;
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        Check(false, $"A never got into party management (screen {st})");
                        Next();
                    }
                    return false;
                }
                case 3:
                {
                    UIPreview.HeldKeys.Clear();
                    if (_stepFrames < 60)
                    {
                        return false;
                    }
                    var comp = Entity.EntityGetOrNull<Architect>(Get<int>("comp"));
                    Check(Party.Contains(B) && B.PartyActive, "B is still in the party and active after A's clicks");
                    Check(comp != null && Party.Contains(comp) && comp.PartyActive, "B's companion is untouched by A");
                    Next(); return false;
                }
                case 4:
                {
                    // B rests their companion, brings them back, and tries to rest themself
                    if (IsA)
                    {
                        if (_stepFrames > 60 * 40)
                        {
                            return true;
                        }
                        return false;
                    }
                    var comp = Entity.EntityGetOrNull<Architect>(Get<int>("comp"));
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        MenuClick(Game1.PartyManagement);
                    }
                    if (st == "partymanagement")
                    {
                        var rows = Game1.ArchitectRects.ToList();
                        int k = Get<int>("b");
                        var row = rows.FirstOrDefault(r => r.Item2 == (k == 2 ? B : comp));
                        if (k == 1)
                        {
                            Check(comp != null && !comp.PartyActive, "B rested their own companion");
                        }
                        if (k == 2)
                        {
                            Check(comp != null && comp.PartyActive, "B brought their companion back");
                        }
                        if (k == 3)
                        {
                            Check(B.PartyActive, "B can't bench their own character");
                            Key(Keys.Escape);
                            return true;
                        }
                        if (row.Item2 != null)
                        {
                            Click(row.Item1.Center);
                        }
                        Put("b", k + 1); _wait = 30;
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        Check(false, $"B never got through party management (screen {st})");
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }

        // trading: A in a building trades items both ways
        static bool Trade(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "intoroom", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                    if (!IsA)
                    {
                        if (st == "partyturn" && _frames % 10 == 0)
                        {
                            Mash();
                        }
                        return _stepFrames > 60 * 45;
                    }
                    if (A.Room == null)
                    {
                        if (_stepFrames > 300)
                        {
                            Check(false, "A isn't inside a building to trade");
                            return true;
                        }
                        return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        if (Game1.InInventory)
                        {
                            Click(Game1.Inventory.Hitbox.Center);
                        }
                        else
                        {
                            Click(Game1.TradeButton.Hitbox.Center);
                        }
                    }
                    if (st == "tradegui")
                    {
                        Put("lead", Timeline.Lead);
                        Put("inv", A.Inventory.Count);
                        Put("cyc", W.Cycle);
                        Next(20);
                    }
                    if (_stepFrames > 60 * 30)
                    {
                        Check(false, $"the trade screen never opened (button visible {Game1.TradeButton.Visible}, screen {st})");
                        return true;
                    }
                    return false;
                case 2:
                {
                    if (!IsA)
                    {
                        return false;
                    }
                    int n = Get<int>("n");
                    if (n == 0)
                    {
                        Check(Timeline.DrawnOn == "tradegui" || !Timeline.Active, $"the timeline bar is drawn on the trade screen (last drawn on '{Timeline.DrawnOn}')");
                    }
                    if (n < 12)
                    {
                        Click((n % 2 == 0 ? Game1.TradeRight : Game1.TradeLeft).Hitbox.Center);
                        Put("n", n + 1);
                        _wait = 12;
                        return false;
                    }
                    Check(W.Cycle - Get<double>("cyc") <= 5, $"twelve trades took {W.Cycle - Get<double>("cyc"):0} cycles");
                    Key(Keys.Escape); Next(30); return false;
                }
                case 3:
                    if (!IsA)
                    {
                        return true;
                    }
                    Check(Game1.GameState != "tradegui", "left the trade screen");
                    return true;
            }
            return true;
        }

        // crafting
        static bool Craft(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "craftkit", Who = B.ID });
                    }
                    Next(40); return false;
                case 1:
                    if (IsA)
                    {
                        if (_stepFrames > 60 * 60)
                        {
                            Next();
                        }
                        return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        Put("items", B.Inventory.Count);
                        Put("cyc", W.Cycle);
                        if (Game1.InInventory)
                        {
                            Click(Game1.Inventory.Hitbox.Center);
                        }
                        else
                        {
                            Click(Game1.CraftButton.Hitbox.Center);
                        }
                    }
                    if (st == "crafting")
                    {
                        int k = Get<int>("k");
                        // recipe: the kit's (index from the setup), Enter; pick every item (Right, Down); Enter
                        if (k == 0)
                        {
                            Game1.RecipeIndex = 0; // (the list's cursor is this screen's own; start from the top)
                        }
                        Keys[] seq = BuildCraftKeys();
                        if (k < seq.Length)
                        {
                            Key(seq[k]);
                            Put("k", k + 1);
                            _wait = 6;
                            return false;
                        }
                        if (_stepFrames > 60 * 20)
                        {
                            Check(false, $"crafting didn't finish (phase {Game1.CraftingPhase})");
                            Key(Keys.Escape);
                            Key(Keys.Escape);
                            Next();
                        }
                    }
                    else if (Get<int>("k") > 0 && st != "crafting")
                    {
                        bool made = B.Inventory.Count > 0 && B.Inventory.Any(o => o.Name != null && o.Type == Game1.Recipes[RecipeForTest].Item1);
                        Check(made, $"B crafted a {Game1.Recipes[RecipeForTest].Item1}");
                        Next(30);
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"never got into crafting (button visible {Game1.CraftButton.Visible}, screen {st})");
                        Next();
                    }
                    return false;
                case 2:
                    if (Timeline.Active)
                    {
                        Check(Timeline.Lead >= 500 || !Timeline.IsHeld(A), $"crafting put B a minute ahead (lead {Timeline.Lead:0})");
                    }
                    Next(); return false;
                case 3:
                    if (!Timeline.Active || Timeline.Lead < Timeline.CapCycles)
                    {
                        Check(true, $"A caught up after the craft (lead {Timeline.Lead:0})");
                        return true;
                    }
                    if (IsA && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"A couldn't catch up after the craft (lead {Timeline.Lead:0})");
                        return true;
                    }
                    return false;
            }
            return true;
        }
        static string Cursor()
        {
            var p = W.GamePlayerAssociation.ActiveParty;
            int i = p.MapCursorX + p.MapCursorZ * W.Width;
            var here = Entity.EntityGetOrNull<Architect>(_ruptureCaster)?.Location?.Region;
            return $"cursor {p.MapCursorX},{p.MapCursorZ} biome {(i >= 0 && i < W.WorldMap.Count() ? W.WorldMap[i].Biome : "?")}; A's region {here?.X},{here?.Z} biome {here?.Biome}; ethereal regions {W.WorldMap.Count(r => r.Biome == "ethereal")}";
        }
        static Keys[] BuildCraftKeys()
        {
            var keys = new List<Keys>();
            for (int i = 0; i < RecipeForTest; i++) keys.Add(Keys.Down);
            keys.Add(Keys.Enter);
            for (int i = 0; i < 12; i++) { keys.Add(Keys.Right); keys.Add(Keys.Down); }
            keys.Add(Keys.Enter);
            return keys.ToArray();
        }

        // the ethereal rupture
        // and lets it go
        static bool Rupture(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "rupturekit", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                case 4:
                {
                    if (!IsA)
                    {
                        if (st == "triggerrupture")
                        {
                            Mash();
                        }
                        if (Multiplayer.Chat.Any(c => c.Text == $"SCENRUPTURE {_step}"))
                        {
                            Next(30);
                        }
                        return false;
                    }
                    string flow = Get<string>("flow", "");
                    if (st == "triggerrupture" && TurnActions.AtWaitPointNow)
                    {
                        if (!Get<bool>("onmap" + _step))
                        {
                            Put("onmap" + _step, true);
                            Put("ether", W.WorldMap.Count(r => r.Biome == "ethereal"));
                            Put("moves", 0);
                            Put("events", W.HistoricalEvents.Count);
                            Note($"rupture map open: {Cursor()}");
                        }
                        int m = Get<int>("moves");
                        int far = _step == 1 ? 14 : 0;
                        if (m < far)
                        {
                            Key(Keys.G);
                            Put("moves", m + 1);
                            _wait = 4;
                            return false;
                        } // (G: east on the hex map)
                        Key(Keys.Enter); Put("fired" + _step, true); _wait = 30; return false;
                    }
                    if (Get<bool>("fired" + _step) && st != "triggerrupture")
                    {
                        Multiplayer.SendChat($"SCENRUPTURE {_step}");
                        Next(30);
                        return false;
                    }
                    if (flow == "pick")
                    {
                        var node = ActionBar.DebugWheel.FirstOrDefault(n => n.Label != null && n.Label.ToLowerInvariant().Contains("rupture"));
                        if (node.Label == null)
                        {
                            if (_stepFrames % 120 == 0)
                            {
                                Note("spell wheel: " + string.Join(", ", ActionBar.DebugWheel.Select(n => n.Label)));
                            }
                            Key(Keys.Escape);
                            Put("flow", "");
                            return false;
                        }
                        Click(new Point((int)node.Pos.X, (int)node.Pos.Y)); Put("flow", "target"); _wait = 8; return false;
                    }
                    if (flow == "target")
                    {
                        var t = Scene.FirstOrDefault(s => s.E != A && (s.E is Architect || s.E is Object));
                        if (t.E == null)
                        {
                            Key(Keys.Escape);
                            Put("flow", "");
                            return false;
                        }
                        Click(t.Rect.Center); Put("flow", "cast"); _wait = 8; return false;
                    }
                    if (flow == "cast")
                    {
                        var cb = ActionBar.PlayCastButton; Put("flow", "");
                        if (cb.Width > 0)
                        {
                            Click(cb.Center);
                        }
                        else
                        {
                            Key(Keys.Escape);
                        }
                        _wait = 20; return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        var sp = ActionBar.PlayButtons.FirstOrDefault(b => b.Kind == "spell");
                        if (sp.Kind != null)
                        {
                            Click(sp.Center);
                            Put("flow", "pick");
                            _wait = 8;
                        }
                        else if (_stepFrames > 600)
                        {
                            Check(false, "no spell button on the action bar");
                            return true;
                        }
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"the rupture never got cast (screen {st}, rupture mode {A?.RuptureMode})");
                        return true;
                    }
                    return false;
                }
                case 2:
                case 5:
                {
                    Note($"after the rupture: {Cursor()}; history +{W.HistoricalEvents.Count - Get<int>("events")}: {string.Join(" | ", W.HistoricalEvents.Skip(Get<int>("events")).Take(3).Select(e => e.EventData))}");
                    int before = Get<int>("ether");
                    int after = W.WorldMap.Count(r => r.Biome == "ethereal");
                    if (_step == 2)
                    {
                        Check(after > before, $"the rupture turned {after - before} regions ethereal");
                    }
                    var cst = Entity.EntityGetOrNull<Architect>(_ruptureCaster); Check(cst == null || !cst.RuptureMode, "the caster's rupture is spent");
                    Check(Game1.GameState != "triggerrupture", $"the game went on after the rupture (screen {Game1.GameState})");
                    if (_step == 5)
                    {
                        var standing = Party.Where(x => x.IsAlive && x.Location?.Region?.Biome == "ethereal").ToList();
                        Check(standing.Count == 0, $"nobody in the party is left standing in the rupture ({string.Join(", ", standing.Select(x => x.Name))})");
                        Note($"after a rupture at their own feet: party {string.Join(", ", Party.Select(x => x.Name))}, screen {Game1.GameState}");
                        return true;
                    }
                    if (host)
                    {
                        Setup(new { Op = "rupturekit", Who = A.ID, Mortal = true });
                    }
                    Next(60); return false;
                }
                case 3: Next(); return false;
            }
            return true;
        }

        // the new-item card
        // whenever A presses it
        static bool ItemCard(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pike", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                    if (!IsA)
                    {
                        // B: never a card, never an OK button
                        if (Game1.IsInGui || Game1.ItemPickupGuiLines.Count > 0 || Game1.PickupConfirm.Visible)
                        {
                            if (!Get<bool>("bsaw"))
                            {
                                Check(false, $"B's screen shows the item card / OK ({Game1.ItemPickupGuiLines.Count} lines, OK visible {Game1.PickupConfirm.Visible})");
                            }
                            Put("bsaw", true);
                        }
                        if (Multiplayer.Chat.Any(c => c.Text == "SCENCARD done"))
                        {
                            if (!Get<bool>("bsaw"))
                            {
                                Check(true, "B never saw A's item card");
                            }
                            return true;
                        }
                        return _stepFrames > 60 * 60;
                    }
                    if (Get<bool>("picked"))
                    {
                        if (Game1.IsInGui && Game1.ItemPickupGuiLines.Count > 0)
                        {
                            if (!Get<bool>("seen"))
                            {
                                Check(true, $"A's item card shows: {string.Join(" / ", Game1.ItemPickupGuiLines.Take(2))}");
                                Put("seen", true);
                                Put("at", _stepFrames);
                            }
                            // OK, a moment later (the turn has moved on by then)
                            if (_stepFrames - Get<int>("at") > 90)
                            {
                                Click(Game1.PickupConfirm.Hitbox.Center);
                                _wait = 20;
                                Put("okd", true);
                            }
                            return false;
                        }
                        if (Get<bool>("okd"))
                        {
                            Check(true, "OK closed the card");
                            Multiplayer.SendChat("SCENCARD done");
                            return true;
                        }
                        if (_stepFrames > 60 * 20)
                        {
                            Check(false, "the item card never showed for A");
                            Multiplayer.SendChat("SCENCARD done");
                            return true;
                        }
                        return false;
                    }
                    if (InteractionWheel.IsOpen)
                    {
                        var pick = InteractionWheel.DebugActs.FirstOrDefault(x => x.Label != null && x.Label.StartsWith(Loc.En("interaction_wheel.pick_up")));
                        if (pick.Label != null)
                        {
                            Click(pick.Hit.Center);
                            Put("picked", true);
                            _stepFrames = 0;
                        }
                        else
                        {
                            Key(Keys.Escape);
                        }
                        _wait = 10; return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        var row = Game1.EntityHitboxes.Where(h => h.Item2 is Object o && o.Type == "pike").Select(h => h.Item1).FirstOrDefault();
                        if (row.Width > 0)
                        {
                            RightClick(row.Center);
                        }
                        else if (_stepFrames > 60 * 20)
                        {
                            Check(false, "no pike to click");
                            Multiplayer.SendChat("SCENCARD done");
                            return true;
                        }
                    }
                    return false;
            }
            return true;
        }

        // an item on a pedestal
        static bool Nested(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pedestal", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                {
                    if (!IsA)
                    {
                        return Multiplayer.Chat.Any(c => c.Text == "SCENNEST done") || _stepFrames > 60 * 60;
                    }
                    var vial = PedestalVial();
                    if (vial == null)
                    {
                        Check(false, "no vial on the pedestal");
                        Multiplayer.SendChat("SCENNEST done");
                        return true;
                    }
                    var row = Game1.EntityHitboxes.Where(h => h.Item2 == vial).Select(h => h.Item1).FirstOrDefault();
                    if (InteractionWheel.IsOpen)
                    {
                        var acts = InteractionWheel.DebugActs.Select(x => x.Label).ToList();
                        Check(acts.Any(l => l == Loc.En("interaction_wheel.pick_up") || l == Loc.En("interaction_wheel.take_from")), $"right-clicking the vial on the pedestal offers to take it ({string.Join(", ", acts)})");
                        Key(Keys.Escape); Next(20); return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        if (row.Width > 0 && !Get<bool>("shot") && Environment.GetEnvironmentVariable("LIGHTREALM_PLAY_SHOTS") is string sd)
                        {
                            UIPreview.ShotName = System.IO.Path.Combine(sd, "pedestal.png");
                            UIPreview.ExitAfterShot = false;
                            UIPreview.ReadyToShoot = true;
                            Put("shot", true);
                            return false;
                        }
                        if (row.Width > 0)
                        {
                            Check(true, "the vial is listed (nested under the pedestal)");
                            RightClick(row.Center);
                        }
                        else if (_stepFrames > 60 * 15)
                        {
                            Check(false, "the vial isn't in the Objects list");
                            Next();
                        }
                    }
                    return false;
                }
                case 2:
                {
                    if (!IsA)
                    {
                        return true;
                    }
                    var vial = PedestalVial();
                    if (vial == null && A.Inventory.Any(o => o.Type == "vial"))
                    {
                        Check(true, "left-clicking the listed vial took it");
                        Next(30);
                        return false;
                    }
                    var row = Game1.EntityHitboxes.Where(h => h.Item2 == vial).Select(h => h.Item1).FirstOrDefault();
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn() && row.Width > 0)
                    {
                        Click(row.Center);
                    }
                    if (_stepFrames > 60 * 20)
                    {
                        Check(false, $"the vial wasn't taken (still on the pedestal {vial != null}, said: {string.Join(" | ", Game1.Announcements.Skip(System.Math.Max(0, Game1.Announcements.Count - 3)).Select(t => t.Data))})");
                        Next();
                    }
                    return false;
                }
                case 3:
                {
                    if (!IsA)
                    {
                        return true;
                    }
                    bool listed = Game1.EntityHitboxes.Any(h => h.Item2 is Object o && o.Type == "vial" && Game1.ContainerOf(o, A.Room != null ? A.Room.Objects : A.Block.Objects) != null);
                    Check(!listed, "the pedestal's list no longer shows the vial");
                    Multiplayer.SendChat("SCENNEST done");
                    return true;
                }
            }
            return true;
        }
        static Object PedestalVial()
        {
            var here = A.Room != null ? A.Room.Objects : A.Block.Objects;
            return here.Where(o => o.Type == "pedestal").SelectMany(o => o.ContainedObjects).FirstOrDefault(o => o.Type == "vial");
        }

        // resting: the orb's hover controls
        // other player plays on
        static Quest _theQuest;
        static bool QuestFlow(bool host)
        {
            string st = Game1.GameState;
            var q = _theQuest = W.AllQuests.ToList().FirstOrDefault(q => q?.Plan?.Seed == "mp scenario") ?? _theQuest;
            var hook = q != null ? Quests.QuestLocate.Live(q.Plan.HookId) as Architect : null;
            var item = q != null && q.Plan.Steps[0].Ents.TryGetValue("item", out int iid) ? Quests.QuestLocate.Live(iid) as Object : null;
            if (IsA && st.StartsWith("try") && TurnActions.AtWaitPointNow && _frames % 20 == 0)
            {
                Key(Keys.D3);
                return false;
            }
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "questhook", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                    if (q == null || hook == null)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, "the quest setup never arrived");
                            return true;
                        }
                        return false;
                    }
                    if (q.Plan.State == "active")
                    {
                        Check(true, $"greeting {hook.Name} started the quest on this copy");
                        Check(W.GamePlayerAssociation.ActiveParty.Intrigue.Any(t => t.AttachedQuest == q), "this copy's journal has the step");
                        Next(20); return false;
                    }
                    if (IsA && st == "partyturn" && (CanAct || _frames % 30 == 0) && GetTurn())
                    {
                        Game1.RunCommandWithSubjects("greet", new List<Entity> { hook });
                    }
                    if (!IsA && st == "partyturn" && _frames % 40 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"the greet never started the quest (state {q.Plan.State})");
                        return true;
                    }
                    return false;
                case 2:
                {
                    var guards = q.Plan.Steps[0].Obstacles.FirstOrDefault(o => o.Module == "knowingguards");
                    if (!Get<bool>("guardsnoted"))
                    {
                        Put("guardsnoted", true);
                        Check(guards != null && guards.Live.Count + guards.Downed > 0, $"guards who know are there ({guards?.Live.Count} up)");
                    }
                    if (q.Plan.Current >= 1 || q.Plan.State != "active")
                    {
                        Check(q.Plan.Current == 1, $"picking it up finished step 1 on this copy (state {q.Plan.State}, step {q.Plan.Current + 1})");
                        Next(20); return false;
                    }
                    bool holds = item != null && Quests.QuestLocate.Holds(A, item);
                    if (IsA && st == "partyturn" && (CanAct || _frames % 30 == 0) && GetTurn())
                    {
                        if (!holds)
                        {
                            Game1.RunCommandWithSubjects("pick_up_item", new List<Entity> { item });
                        }
                        else
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (!IsA && st == "partyturn" && _frames % 40 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"step 1 never completed (A holds it: {holds})");
                        return true;
                    }
                    return false;
                }
                case 3:
                {
                    if (q.Plan.State == "done")
                    {
                        var crystal = Quests.QuestLocate.Live(q.Plan.CrystalId) as Object;
                        Check(crystal != null && Quests.QuestLocate.Holds(A, crystal), "the crystal manifested in A's hands on this copy");
                        Check(!W.GamePlayerAssociation.ActiveParty.Intrigue.Any(t => t.AttachedQuest == q), "this copy's journal let go of the quest");
                        return true;
                    }
                    bool holds = item != null && Quests.QuestLocate.Holds(A, item);
                    if (IsA && st == "partyturn" && (CanAct || _frames % 30 == 0) && GetTurn())
                    {
                        if (holds && hook != null)
                        {
                            Game1.RunCommandWithSubjects("give_item", new List<Entity> { item, hook });
                        }
                        else
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (!IsA && st == "partyturn" && _frames % 40 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"returning it never finished the quest (state {q.Plan.State}, step {q.Plan.Current + 1}, hook beside A: {hook?.Block == A.Block && hook?.Room == A.Room})");
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }
        static Quest _thePersuasion;
        static bool PersuadeFlow(bool host)
        {
            string st = Game1.GameState;
            var q = _thePersuasion = W.AllQuests.ToList().FirstOrDefault(q => q?.Plan?.Seed == "mp persuade") ?? _thePersuasion;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "persuadequest", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                {
                    if (q == null)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, "the persuasion setup never arrived");
                            return true;
                        }
                        return false;
                    }
                    var t = Quests.QuestLocate.Live(q.Plan.Steps[0].Ents["target"]) as Architect;
                    if (q.Plan.State == "done")
                    {
                        Check(true, "the persuasion finished the quest on this copy");
                        var crystal = Quests.QuestLocate.Live(q.Plan.CrystalId) as Object;
                        Check(crystal != null && Quests.QuestLocate.Holds(A, crystal), "the crystal manifested in A's hands on this copy");
                        Check(!Persuasion.Waiting.Any(), "nothing is left pending on this copy");
                        PersuadeScreen.AutoWin = null;
                        return true;
                    }
                    if (IsA)
                    {
                        PersuadeScreen.AutoWin = true;   // (A's screen plays the minigame and wins)
                        if (st == "partyturn" && _frames % 30 == 0 && !Persuasion.Waiting.ContainsKey(A.ID) && !Get<bool>("asked") && GetTurn())
                        {
                            Game1.RunCommandWithSubjects("persuade", new List<Entity> { t });
                            Put("asked", true);
                        }
                    }
                    else
                    {
                        // B's screen never shows A's minigame
                        if (Persuasion.Waiting.ContainsKey(A.ID) && !Get<bool>("seenPending"))
                        {
                            Put("seenPending", true);
                            Check(Persuasion.Mine() == null, "B's screen doesn't get A's minigame");
                        }
                        if (st == "partyturn" && _frames % 40 == 0 && GetTurn())
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (IsA && st == "partyturn" && _frames % 30 == 15 && Get<bool>("asked") && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"the persuasion never finished the quest (state {q.Plan.State}, pending {Persuasion.Waiting.Count})");
                        PersuadeScreen.AutoWin = null;
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }
        static Quest _theRaze;
        static bool RazeFlow(bool host)
        {
            string st = Game1.GameState;
            var q = _theRaze = W.AllQuests.ToList().FirstOrDefault(q => q?.Plan?.Seed == "mp raze") ?? _theRaze;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "razequest", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                {
                    if (q == null)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, "the raze setup never arrived");
                            return true;
                        }
                        return false;
                    }
                    var s = Quests.QuestLocate.Live(q.Plan.Steps[0].Ents["structure"]) as Structure;
                    if (q.Plan.State == "done")
                    {
                        Check(s != null && s.Burned, "the building is razed on this copy");
                        var crystal = Quests.QuestLocate.Live(q.Plan.CrystalId) as Object;
                        Check(crystal != null && Quests.QuestLocate.Holds(A, crystal), "the crystal manifested in A's hands on this copy");
                        return true;
                    }
                    if (IsA && st == "partyturn" && (CanAct || _frames % 30 == 0) && GetTurn())
                    {
                        if (A.Room != null && !Fire.Burning(A.Room) && !Fire.BurntOut(A.Room))
                        {
                            Game1.RunCommandWithSubjects("raze", new List<Entity>());
                        }
                        else
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (!IsA && st == "partyturn" && _frames % 40 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (s != null && Fire.Burning(s.Rooms.FirstOrDefault()) && !Get<bool>("lit"))
                    {
                        Put("lit", true);
                        Check(true, "the room is alight on this copy");
                    }
                    if (_stepFrames > 60 * 420)
                    {
                        Check(false, $"the building never burnt down (state {q.Plan.State}, burning {s?.RoomFire?.Count}, burnt {s?.BurntRooms?.Count} of {s?.Rooms.Count})");
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }
        static Quest _theGate;
        static bool GateFlow(bool host)
        {
            string st = Game1.GameState;
            var q = _theGate = W.AllQuests.ToList().FirstOrDefault(q => q?.Plan?.Seed == "mp gate") ?? _theGate;
            if (IsA && st.StartsWith("try") && TurnActions.AtWaitPointNow && _frames % 20 == 0)
            {
                Key(Keys.D3);
                return false;
            }
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "gatequest", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                {
                    if (q == null)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, "the gate setup never arrived");
                            return true;
                        }
                        return false;
                    }
                    var o = q.Plan.Steps[0].Obstacles[0];
                    var blade = Quests.QuestLocate.Live(int.Parse(q.Plan.Steps[0].V("blade"))) as Object;
                    if (o.V("passed") == "1")
                    {
                        Check(blade != null && !Quests.QuestLocate.Holds(A, blade), "the keeper holds A's weapon on this copy");
                        PersuadeScreen.AutoChoice = null;
                        Next(20); return false;
                    }
                    if (IsA)
                    {
                        if (Persuasion.Mine()?.Mode == "gate")
                        {
                            PersuadeScreen.AutoChoice = "demand";
                        }
                        else if (st == "partyturn" && _frames % 40 == 0 && GetTurn())
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    else
                    {
                        if (Persuasion.Waiting.TryGetValue(A.ID, out var pg) && pg.Mode == "gate" && !Get<bool>("seen"))
                        {
                            Put("seen", true);
                            Check(Persuasion.Mine() == null, "B's screen doesn't get A's keeper menu");
                        }
                        if (st == "partyturn" && _frames % 40 == 0 && GetTurn())
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, "the keeper's price was never paid");
                        PersuadeScreen.AutoChoice = null;
                        return true;
                    }
                    return false;
                }
                case 2:
                {
                    var s = Quests.QuestLocate.Live(q.Plan.Steps[0].Ents["home"]) as Structure;
                    var prize = Quests.QuestLocate.Live(q.Plan.Steps[0].Ents["item"]) as Object;
                    var blade = Quests.QuestLocate.Live(int.Parse(q.Plan.Steps[0].V("blade"))) as Object;
                    if (q.Plan.State == "done")
                    {
                        Check(blade != null && Quests.QuestLocate.Holds(A, blade), "the keeper handed A's weapon back on this copy");
                        var crystal = Quests.QuestLocate.Live(q.Plan.CrystalId) as Object;
                        Check(crystal != null && Quests.QuestLocate.Holds(A, crystal), "the crystal manifested in A's hands on this copy");
                        return true;
                    }
                    if (IsA && st == "partyturn" && (CanAct || _frames % 30 == 0) && GetTurn())
                    {
                        if (A.Room?.Structure != s)
                        {
                            Game1.RunCommandWithSubjects("enter", new List<Entity> { s });
                        }
                        else if (!Quests.QuestLocate.Holds(A, prize))
                        {
                            Game1.RunCommandWithSubjects("pick_up_item", new List<Entity> { prize });
                        }
                        else
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (!IsA && st == "partyturn" && _frames % 40 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"never got the prize past the keeper (inside {A.Room?.Structure == s}, holds it {Quests.QuestLocate.Holds(A, prize)})");
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }

        static bool Heal(bool host)
        {
            string st = Game1.GameState;
            Point orb = Game1.HealRect.Center;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "hurt", Who = B.ID, Also = A.ID });
                    }
                    Next(40); return false;
                case 1:
                    // A ticks "Auto heal after fights" (hover the orb, then the box)
                    if (IsA)
                    {
                        if (!Get<bool>("ticked"))
                        {
                            UIPreview.HoverAt = orb;
                            Put("hov", Get<int>("hov") + 1);
                            if (Get<int>("hov") == 10)
                            {
                                Click(HudToggles.MenuButton.Center);   // open the automation menu
                            }
                            if (Get<int>("hov") > 20)
                            {
                                UIPreview.HoverAt = Game1.AutoHealBox.Center;
                                Click(Game1.AutoHealBox.Center);
                                Put("ticked", true);
                            }
                            return false;
                        }
                    }
                    if (A.AutoHeal)
                    {
                        Check(true, "A's auto-heal box reached this copy");
                        UIPreview.HoverAt = null;
                        Next(20);
                    }
                    else if (_stepFrames > 60 * 15)
                    {
                        Check(false, "the auto-heal box never took");
                        Next();
                    }
                    return false;
                case 2:
                    // B presses "Wait until healed"; while B rests, A keeps acting, nobody far ahead
                    if (!IsA && !Get<bool>("pressed") && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        UIPreview.HoverAt = orb;
                        Put("hovering", _stepFrames);
                        Put("pressed", true);
                    }
                    if (!IsA && Get<bool>("pressed") && !Get<bool>("clicked") && _stepFrames - Get<int>("hovering") > 15 && st == "partyturn" && CanAct)
                    {
                        UIPreview.HoverAt = Game1.WaitHealButton.Center;
                        Click(Game1.WaitHealButton.Center);
                        Put("clicked", true);
                    }
                    if (B.HealTryCycles > 0 && !Get<bool>("resting"))
                    {
                        Check(true, "B is resting until healed");
                        Put("resting", true);
                        Put("since", _stepFrames);
                        UIPreview.HoverAt = null;
                    }
                    if (Get<bool>("resting"))
                    {
                        Put("maxlead", System.Math.Max(Get<double>("maxlead"), Timeline.Lead));
                        if (IsA && st == "partyturn" && CanAct && _frames % 20 == 0)
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                            Put("aacts", Get<int>("aacts") + 1);
                        }
                        if (B.HealTryCycles == 0 || _stepFrames - Get<int>("since") > 60 * 40)
                        {
                            Check(Get<double>("maxlead") <= Timeline.CapCycles, $"nobody ran ahead while B rested (most {Get<double>("maxlead"):0} cycles)");
                            if (IsA)
                            {
                                Check(Get<int>("aacts") >= 3, $"A played on while B rested ({Get<int>("aacts")} actions)");
                            }
                            Note($"B: energy {B.Energy}/{B.MaxEnergy}, still resting {B.HealTryCycles > 0}");
                            Next(30);
                        }
                    }
                    if (_stepFrames > 60 * 60 && !Get<bool>("resting"))
                    {
                        Check(false, $"B never started resting (screen {st}, combat {B.CombatCycles})");
                        Next();
                    }
                    return false;
                case 3:
                    // a fight for A, then calm
                    if (host && !Get<bool>("fight"))
                    {
                        Setup(new { Op = "fightover", Who = A.ID });
                        Put("fight", true);
                    }
                    if (_stepFrames % 600 == 300)
                    {
                        Note($"A: combat {A.CombatCycles}, was in combat {A.WasInCombat}, energy {A.Energy}/{A.MaxEnergy}, mode {Timeline.Mode}");
                    }
                    if (st == "partyturn" && _frames % 20 == (IsA ? 0 : 10) && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (A.HealTryCycles > 0)
                    {
                        Check(true, "after the fight, auto-heal started A resting");
                        return true;
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"auto-heal never started (A combat {A.CombatCycles}, was in combat {A.WasInCombat}, energy {A.Energy}/{A.MaxEnergy})");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // a fight stops group travel and sweeping at once
        static bool FightStop(bool host)
        {
            string st = Game1.GameState;
            bool myTurn = st == "partyturn" && CanAct;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "intoroom", Who = A.ID });
                        Setup(new { Op = "intoroom", Who = B.ID, Same = A.ID });
                    }
                    Next(60); return false;
                case 1:
                    // B plays on alone for a bit, so A falls behind in time
                    if (!IsA && _frames % 30 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                        Put("n", Get<int>("n") + 1);
                    }
                    if (Timeline.Lead >= 20 || Get<int>("n") >= 8 || (IsA && _stepFrames > 400))
                    {
                        Note($"A is {Timeline.Lead:0} cycles behind");
                        Put("behind", Timeline.Lead);
                        Next(30);
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        Check(false, "B never got to play ahead");
                        Next();
                    }
                    return false;
                case 2:
                    // group travel, asked by B, accepted by A: everyone into the present at once
                    if (host && !GroupTravel.On && _frames % 120 == 0)
                    {
                        GroupTravel.ToggleRequest();
                    }
                    if (IsA && GroupTravel.AskFrom >= 0)
                    {
                        GroupTravel.Answer(true);
                    }
                    if (GroupTravel.On)
                    {
                        Check(Timeline.Lead < 1, $"group travel started: nobody left behind in time (lead {Timeline.Lead:0}, was {Get<double>("behind"):0})");
                        Next(30);
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        Check(false, "group travel never started");
                        Next();
                    }
                    return false;
                case 3:
                    if (host)
                    {
                        Setup(new { Op = "attack", Who = A.ID });
                    }
                    Put("cyc", W.Cycle);
                    Next(); return false;
                case 4:
                    // the fight ends group travel straight away
                    if (myTurn && _frames % 20 == 0)
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (!GroupTravel.On)
                    {
                        Check(W.Cycle - Get<double>("cyc") <= 3, $"a fight ended group travel at once ({W.Cycle - Get<double>("cyc"):0} cycles after the attack began)");
                        Next();
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        Check(false, $"group travel didn't end in a fight (mode {Timeline.Mode}, in combat {Timeline.InCombat})");
                        Next();
                    }
                    return false;
                case 5:
                    // sweeping and group travel can't start in a fight
                    if (myTurn && _frames % 30 == 0)
                    {
                        if (!Get<bool>("clicked"))
                        {
                            Click(Game1.QuickLoot.Hitbox.Center);
                            Put("clicked", true);
                            Note("pressed Sweep in the fight");
                        }
                        else
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (host && _stepFrames == 120)
                    {
                        GroupTravel.ToggleRequest();
                    }
                    if (SweepVote.On)
                    {
                        Put("swept", true);
                    }
                    if (GroupTravel.On)
                    {
                        Put("grouped", true);
                    }
                    if (_stepFrames > 600)
                    {
                        Check(!Get<bool>("swept") && !SweepVote.Any, $"no sweep in a fight (wants recorded {SweepVote.Any})");
                        Check(!Get<bool>("grouped"), "no group travel in a fight");
                        Check(Get<bool>("clicked") || !Timeline.InCombat, "pressed Sweep on our turn in the fight");
                        if (host)
                        {
                            Setup(new { Op = "calm" });
                        }
                        Next(60);
                    }
                    return false;
            }
            return true;
        }

        // sweeping a building
        // gets ahead of anyone; afterwards everyone is in the present
        static bool Sweep(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    // first only B inside: B's ask is refused (everyone has to be in the room)
                    if (host)
                    {
                        Setup(new { Op = "intoroom", Who = B.ID });
                    }
                    Next(40); return false;
                case 1:
                    if (!IsA && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        Click(Game1.QuickLoot.Hitbox.Center);
                        Put("tried", true);
                    }
                    if ((Get<bool>("tried") && _stepFrames > 120) || (IsA && _stepFrames > 200))
                    {
                        Check(!SweepVote.On && !SweepVote.Any, $"with A outside, B's ask didn't start or record a sweep (sweeping {SweepVote.On})");
                        if (host)
                        {
                            Setup(new { Op = "intoroom", Who = A.ID, Same = B.ID });
                        }
                        Next(40);
                    }
                    if (_stepFrames > 60 * 30)
                    {
                        Check(false, "B never got to press Sweep");
                        Next();
                    }
                    return false;
                case 2:
                {
                    // both inside: B asks (no sweep yet), then A asks (the sweep starts)
                    if (_stepFrames == 1)
                    {
                        Note($"rooms: A {A.Room?.ID} B {B.Room?.ID}, shared {SweepVote.SharedRoom()?.ID}");
                    }
                    int k = Get<int>("k");
                    if (k == 0)
                    {
                        if (!IsA && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                        {
                            Click(Game1.QuickLoot.Hitbox.Center);
                        }
                        if (SweepVote.Wants(0))
                        {
                            Check(!SweepVote.On, "one player's ask doesn't start the sweep");
                            Put("k", 1);
                        }
                    }
                    else if (k == 1)
                    {
                        if (IsA && st == "partyturn" && _frames % 30 == 0 && GetTurn())
                        {
                            Click(Game1.QuickLoot.Hitbox.Center);
                        }
                        if (SweepVote.On)
                        {
                            Check(true, "everyone asked: the sweep starts");
                            Put("maxlead", 0.0);
                            Next();
                        }
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        Check(false, $"the sweep never started (k {k}, wants A {SweepVote.Wants(1)} B {SweepVote.Wants(0)}, shared room {SweepVote.SharedRoom()?.ID})");
                        return true;
                    }
                    return false;
                }
                case 3:
                    // during the sweep: nobody ahead of anybody
                    Put("maxlead", System.Math.Max(Get<double>("maxlead"), Timeline.Lead));
                    if (st == "partyturn" && CanAct && _frames % 20 == 0)
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (!SweepVote.On && _stepFrames > 60)
                    {
                        Check(Get<double>("maxlead") < 20, $"nobody got ahead during the sweep (most {Get<double>("maxlead"):0} cycles)");
                        Check(Timeline.Lead < 1, $"after the sweep everyone is in the present (lead {Timeline.Lead:0})");
                        Check(Timeline.Free || !Timeline.Active, $"exploring again after the sweep (mode {Timeline.Mode})");
                        return true;
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"the sweep didn't finish ({W.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count} rooms left)");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // the settings menu doesn't stop the game
        static bool Settings(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (IsA)
                    {
                        if (Multiplayer.Chat.Any(c => c.Text == "SCENMENU open"))
                        {
                            Next();
                        }
                        return false;
                    }
                    if (st == "optionsmenu")
                    {
                        Put("applied", (int)MultiplayerGame.LastApplied);
                        Put("cyc", W.Cycle);
                        Multiplayer.SendChat("SCENMENU open");
                        Next();
                        return false;
                    }
                    if (st == "partyturn" && _frames % 40 == 0)
                    {
                        Key(Keys.Escape);
                    }
                    if (_stepFrames > 60 * 20)
                    {
                        Check(false, $"the settings never opened (screen {st})");
                        return true;
                    }
                    return false;
                case 1:
                    // A plays a while (waits); B stays in the menu
                    if (IsA)
                    {
                        if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                            Put("n", Get<int>("n") + 1);
                        }
                        if (Get<int>("n") >= 8)
                        {
                            Multiplayer.SendChat("SCENMENU done");
                            Next();
                        }
                        if (_stepFrames > 60 * 60)
                        {
                            Check(false, "A couldn't act while B was in the settings");
                            Multiplayer.SendChat("SCENMENU done");
                            Next();
                        }
                        return false;
                    }
                    if (Multiplayer.Chat.Any(c => c.Text == "SCENMENU done") && _stepFrames > 120)
                    {
                        Check(st == "optionsmenu", $"B is still in the settings (screen {st})");
                        Check(MultiplayerGame.LastApplied > Get<int>("applied") + 4, $"B's copy kept applying actions behind the menu (#{Get<int>("applied")} -> #{MultiplayerGame.LastApplied})");
                        Check(W.Cycle > Get<double>("cyc"), $"the world moved on behind the menu ({W.Cycle - Get<double>("cyc"):0} cycles)");
                        Key(Keys.Escape); Next(30);
                    }
                    if (_stepFrames > 60 * 70)
                    {
                        Check(false, "A never finished");
                        return true;
                    }
                    return false;
                case 2:
                    if (IsA)
                    {
                        return true;
                    }
                    Check(st != "optionsmenu", $"B left the settings back to the game (screen {st})");
                    return true;
            }
            return true;
        }

        // the appearance editor with dyes, fragments and clothes
        static bool CharEdit(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "dyekit" });
                    }
                    Next(40); return false;
                case 1:
                case 2:
                {
                    bool mineNow = (_step == 1) == IsA;
                    if (!mineNow)
                    {
                        if (_stepFrames > 60 * 50)
                        {
                            Next();
                        }
                        if (Multiplayer.Chat.Any(c => c.Text == $"SCENEDIT {_step}"))
                        {
                            Next();
                        }
                        return false;
                    }
                    if (st == "partyturn" && _frames % 30 == 0 && GetTurn())
                    {
                        MenuClick(Game1.EditCharacter);
                    }
                    if (st == "charedit")
                    {
                        int n = Get<int>("clicks" + _step);
                        if (n == 0)
                        {
                            Check(true, "the appearance editor opened");
                        }
                        if (n < 250)
                        {
                            Click(new Point(_r.Next(80, 2480), _r.Next(80, 1360)));
                            if (_r.Next(6) == 0)
                            {
                                Key(new[] { Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Enter }[_r.Next(5)]);
                            }
                            Put("clicks" + _step, n + 1);
                            _wait = 3;
                            return false;
                        }
                        if (_frames % 30 == 0)
                        {
                            Key(Keys.Escape); // (once at a time: a second Escape opens the settings)
                        }
                    }
                    if (Get<int>("clicks" + _step) >= 250 && st != "charedit")
                    {
                        Multiplayer.SendChat($"SCENEDIT {_step}");
                        Next(30);
                    }
                    if (_stepFrames > 60 * 50)
                    {
                        Check(false, $"the editor never opened (screen {st})");
                        Multiplayer.SendChat($"SCENEDIT {_step}");
                        Next();
                    }
                    return false;
                }
            }
            return true;
        }

        // gathering
        static bool Gather(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    // out of the district
                    if (host && !Get<bool>("autosave"))
                    {
                        Setup(new { Op = "autosavesoon" });
                        Put("autosave", true);
                    }
                    if (st == "travelmenu")
                    {
                        Note("on the world map");
                        if (host)
                        {
                            var dir = System.IO.Directory.GetDirectories(System.IO.Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData")).Where(d => !d.EndsWith("_backup")).OrderByDescending(System.IO.Directory.GetLastWriteTime).FirstOrDefault();
                            Check(dir != null && Game1.LastSaveError == null, $"the host autosaved leaving the location ({System.IO.Path.GetFileName(dir)}, error '{Game1.LastSaveError}')");
                            if (dir != null)
                            {
                                try
                                {
                                    var back = Game1.ReadSave(dir);
                                    int n = back.World?.GamePlayerAssociation?.ActiveParty?.Architects?.Count ?? -1;
                                    Check(n == Party.Count, $"the save reads back with the whole party ({n} of {Party.Count})");
                                    Game1.GameWorld = W;
                                }
                                catch (Exception ex) { Check(false, "the save didn't read back: " + ex.Message); }
                            }
                        }
                        Next(60); return false;
                    }
                    if (st == "partyturn" && _frames % 20 == 0 && GetTurn())
                    {
                        if (Me.Structure != null)
                        {
                            if (Game1.QuickEscape.Visible)
                            {
                                Click(Game1.QuickEscape.Hitbox.Center);
                            }
                            else
                            {
                                Game1.RunCommandWithSubjects("leave_structure", new List<Entity>());
                            }
                        }
                        else
                        {
                            Click(Game1.RectangleS.Center);
                        }
                    }
                    if (_stepFrames > 60 * 200)
                    {
                        Check(false, $"never reached the world map (screen {st})");
                        return true;
                    }
                    return false;
                case 1:
                {
                    // the host moves the cursor off the town onto open land
                    var p = W.GamePlayerAssociation.ActiveParty;
                    bool open = W.WorldMap[p.MapCursorX + p.MapCursorZ * W.Width].Location == null;
                    if (open && _stepFrames > 60)
                    {
                        UIPreview.HeldKeys.Clear();
                        Next(30);
                        return false;
                    }
                    // map moves come from a held direction
                    if (host && _frames % 30 == 0)
                    {
                        TurnActions.SendMapStep(1, 0);
                    }
                    if (_stepFrames > 60 * 30)
                    {
                        Check(false, "couldn't get the cursor onto open land");
                        return true;
                    }
                    return false;
                }
                case 2:
                {
                    // A asks first: recorded, but nothing happens yet (one ask isn't everyone's)
                    if (IsA && !Get<bool>("sent"))
                    {
                        Key(Keys.S);
                        Put("sent", true);
                    }
                    if (GatherVote.Wants(1) && _stepFrames > 90)
                    {
                        Check(st == "travelmenu", $"one player's ask doesn't gather (screen {st})");
                        Check(true, "A's ask is recorded");
                        Next(20);
                    }
                    else if (_stepFrames > 60 * 15)
                    {
                        Check(false, $"A's ask never arrived (screen {st})");
                        return true;
                    }
                    return false;
                }
                case 3:
                {
                    // A takes it back, asks again; then B asks: everyone has, the party gathers
                    int k = Get<int>("k");
                    if (k == 0)
                    {
                        if (IsA && !Get<bool>("s0"))
                        {
                            Key(Keys.S);
                            Put("s0", true);
                        }
                        if (!GatherVote.Wants(1))
                        {
                            Check(true, "asking again takes it back");
                            Put("k", 1);
                        }
                    }
                    else if (k == 1)
                    {
                        if (IsA && !Get<bool>("s1"))
                        {
                            Key(Keys.S);
                            Put("s1", true);
                        }
                        if (GatherVote.Wants(1))
                        {
                            Put("k", 2);
                        }
                    }
                    else if (k == 2)
                    {
                        if (!IsA && !Get<bool>("s2"))
                        {
                            Click(Game1.StopAndGather.Hitbox.Center);
                            Put("s2", true);
                        }
                    }
                    if (st == "gathering")
                    {
                        Check(true, "everyone said yes: the party is gathering");
                        Next(60);
                    }
                    else if (_stepFrames > 60 * 25)
                    {
                        Check(false, $"didn't gather (step {k}, screen {st}, wants A {GatherVote.Wants(1)} B {GatherVote.Wants(0)})");
                        return true;
                    }
                    return false;
                }
                case 4:
                {
                    // B wants to leave: still gathering; A agrees: back on the map
                    if (!IsA && !Get<bool>("x0"))
                    {
                        Key(Keys.X);
                        Put("x0", true);
                    }
                    if (GatherVote.Wants(0) && st == "gathering" && !Get<bool>("checked"))
                    {
                        Check(true, "one player can't end the gathering alone");
                        Put("checked", true);
                    }
                    if (Get<bool>("checked") && IsA && !Get<bool>("x1"))
                    {
                        Click(GatherScreen.LeaveHitbox.Center);
                        Put("x1", true);
                    }
                    if (st == "travelmenu" && Get<bool>("checked"))
                    {
                        Check(true, "everyone said yes: back on the world map");
                        return true;
                    }
                    if (st == "travelmenu" && !Get<bool>("checked") && _stepFrames > 30)
                    {
                        Check(false, "the gathering ended on one player's word");
                        return true;
                    }
                    if (_stepFrames > 60 * 25)
                    {
                        Check(false, $"didn't leave the gathering (screen {st}, wants A {GatherVote.Wants(1)} B {GatherVote.Wants(0)})");
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }

        // path rework P8: the path abilities in lockstep
        static void Cmd(string id, params Entity[] subjects) => Game1.RunCommandWithSubjects(id, subjects.ToList());
        static bool Turn(int every = 30) => Game1.GameState == "partyturn" && _frames % every == (IsA ? 0 : every / 2) && GetTurn();
        static void PassTime(int every = 40)
        {
            if (Turn(every))
            {
                WaitCmd(Loc.En("command_processor.a_second"));
            }
        }
        static string Spot(Architect x) => x == null ? "?" : $"{x.Location?.Name}/{x.District?.ID}/{x.Block?.ID}/{x.Room?.ID}";

        static Location CrossDest(Architect from) => W.AllLocations.Where(l => l != null && l != from.Location && l.Districts.Count > 0)
            .OrderBy(l => System.Math.Abs(l.X - from.Location.X) + System.Math.Abs(l.Z - from.Location.Z)).ThenBy(l => l.ID).FirstOrDefault();

        // lorepick
        static bool LorePickFlow(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = Loc.En("path_screen.lore"), Level = 2 });
                    }
                    Next(40); return false;
                case 1:
                    if (A.PendingLoreDraw == null || A.PendingLoreDraw.Count != 4)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, "no Lore draw was offered");
                            return true;
                        }
                        return false;
                    }
                    Note($"A is offered [{string.Join(",", A.PendingLoreDraw)}]");
                    Put("offer", A.PendingLoreDraw.ToList()); Next(); return false;
                case 2:
                    if (IsA && A.LorePicksLeft > 0)
                    {
                        // the chart's click (PathLore.UpdateChart): a "lorepick" turn action
                        if (Turn(40))
                        {
                            var offer = A.PendingLoreDraw.Where(id => !A.HasLore(id)).ToList();
                            if (offer.Count > 0)
                            {
                                TurnActions.InterceptOp("lorepick", new { Id = offer[0] });
                            }
                        }
                    }
                    else
                    {
                        PassTime();
                    }
                    if ((A.LoreConstellations?.Count ?? 0) >= 2)
                    {
                        var offered = Get<List<int>>("offer");
                        Note($"A owns [{string.Join(",", A.LoreConstellations)}]");
                        Check(A.LoreConstellations.All(offered.Contains) && A.LorePicksLeft == 0 && A.PendingLoreDraw.Count == 0, $"A claimed two offered constellations and the draw closed (owns {string.Join(",", A.LoreConstellations)})");
                        return true;
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"the picks never landed (owns {A.LoreConstellations?.Count ?? 0}, left {A.LorePicksLeft})");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // reforge: A moves an imbuement between two of A's own items on the Reforge screen
        static bool ReforgeFlow(bool host)
        {
            var src = A.Inventory.FirstOrDefault(o => o.Name == "Reforge Source"); var dst = A.Inventory.FirstOrDefault(o => o.Name == "Reforge Target");
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Forge", Level = 6 });
                        Setup(new { Op = "reforgekit", Who = A.ID });
                    }
                    Next(40); return false;
                case 1:
                    if (IsA && !ReforgeScreen.IsOpen && Turn(40))
                    {
                        Cmd("reforge");
                    }
                    else if (!IsA)
                    {
                        PassTime();
                    }
                    if (IsA && ReforgeScreen.IsOpen)
                    {
                        Check(true, "the Reforge screen opened for A");
                        Next(20);
                    }
                    if (!IsA && _stepFrames > 300)
                    {
                        Check(!ReforgeScreen.IsOpen, "the Reforge screen stays off B's copy");
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "the Reforge screen never opened");
                        return true;
                    }
                    return false;
                case 2:
                    if (src == null || dst == null)
                    {
                        Check(false, "the reforge items are missing");
                        return true;
                    }
                    if (IsA && ReforgeScreen.IsOpen && !Get<bool>("dragged") && Turn(20))
                    {
                        Put("dragged", ReforgeScreen.DebugDrag(src, 0, dst, false));
                        Note($"dragged: {Get<bool>("dragged")}");
                    }
                    else if (!IsA)
                    {
                        PassTime();
                    }
                    if (src.Imbuements.Count == 0 && dst.Imbuements.Count == 2)
                    {
                        Check(dst.Imbuements.Any(i => i.BuffOrResult == "+attack" && i.SecondPower == 7), "the imbuement moved to the target item on this copy");
                        if (IsA)
                        {
                            ReforgeScreen.Close();
                        }
                        return true;
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"the move never landed (source {src.Imbuements.Count}, target {dst.Imbuements.Count})");
                        if (IsA)
                        {
                            ReforgeScreen.Close();
                        }
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // timestop
        static bool TimeStopFlow(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Time", Level = 8 });
                        Setup(new { Op = "intoroom", Who = A.ID });
                        Setup(new { Op = "intoroom", Who = B.ID, Same = A.ID });
                    }
                    Next(60); return false;
                case 1:
                {
                    if (IsA && !Get<bool>("sent") && Turn(40))
                    {
                        Cmd("stop_time");
                        Put("sent", true);
                    }
                    else if (!IsA)
                    {
                        PassTime(60);
                    }
                    // the room, or the block outside
                    double until = A.Room != null ? A.Room.FrozenUntilCycle : A.Block?.FrozenUntilCycle ?? 0;
                    if (until > W.Cycle)
                    {
                        Check(TimeFreeze.IsFrozen(B) && !TimeFreeze.IsFrozen(A), $"the {(A.Room != null ? "room" : "block")} froze: B frozen, A free");
                        Put("until", until); Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"time never stopped (A in room {A.Room?.ID}, energy {A.Energy})");
                        return true;
                    }
                    return false;
                }
                case 2:
                    // A plays on (B's script keeps trying: none of it may count - the BeforeApply check)
                    if (IsA)
                    {
                        if (Turn(20))
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                            Put("aacts", Get<int>("aacts") + 1);
                        }
                    }
                    else if (_frames % 20 == 10)
                    {
                        GetTurn();
                        if (Game1.GameState == "partyturn" && CanAct && TimeFreeze.IsFrozen(B) && Game1.MostRecentPartyTurnArchitect == B)
                        {
                            Put("bfree", true);
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    if (W.Cycle >= Get<double>("until"))
                    {
                        if (IsA)
                        {
                            Check(Get<int>("aacts") >= 2, $"A acted while B was frozen ({Get<int>("aacts")} actions)");
                        }
                        if (!IsA)
                        {
                            Check(!Get<bool>("bfree"), "B never had a free turn while frozen");
                        }
                        Check(!TimeFreeze.IsFrozen(B), "the freeze ran out");
                        Next(20);
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"the freeze never ran out (cycle {W.Cycle:0}, until {Get<double>("until"):0}, lead {Timeline.Lead:0})");
                        return true;
                    }
                    return false;
                case 3:
                    if (!IsA && Turn(30))
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                        Put("bacts", Get<int>("bacts") + 1);
                    }
                    else if (IsA)
                    {
                        PassTime(60);
                    }
                    if (!IsA && Get<int>("bacts") >= 2)
                    {
                        Check(true, "B acts again after the freeze");
                        return true;
                    }
                    if (IsA && _stepFrames > 600)
                    {
                        return true;
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "B never acted again after the freeze");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // round 2 (Docs/mp-test-round-2.md): stuck characters
        static string HeldList => string.Join(",", (Timeline.Save().Held ?? new Dictionary<int, double>()).Select(kv => $"{Entity.EntityGetOrNull<Architect>(kv.Key)?.Name}@{kv.Value:0}"));
        static string Diag(Architect x) => $"{x?.Name}: uncon {x?.UnconsciousCycles} hold {x?.HoldCycles} cd {x?.CooldownCycles} active {x?.PartyActive} held {Timeline.IsHeld(x)} clock {Timeline.ClockOf(x):0}; world {W.Cycle:0}, lead {Timeline.Lead:0}, driver {Entity.EntityGetOrNull<Architect>(Timeline.Driver)?.Name}, catchup {Timeline.CatchUp}, held [{HeldList}], applied {MultiplayerGame.LastApplied}, screen {Game1.GameState}, turn {Game1.MostRecentPartyTurnArchitect?.Name}, mode {Timeline.Mode}";

        // B drives the world (waits) while A sits still, until
        static bool BDrives(Architect held, double lead, string why)
        {
            if (Timeline.IsHeld(held) && Timeline.Lead >= lead)
            {
                Note($"{held.Name} held at lead {Timeline.Lead:0}");
                return true;
            }
            if (!IsA && Game1.GameState == "partyturn" && _frames % 15 == 0 && GetTurn())
            {
                WaitCmd(Loc.En("command_processor.a_second"));
            }
            if (_stepFrames > 60 * 150)
            {
                Check(false, $"{why}: never got {held.Name} held ({Diag(held)})");
                Next();
            }
            return false;
        }

        static void APlays()
        {
            if (IsA && Game1.GameState == "partyturn" && _frames % 20 == 0 && GetTurn())
            {
                WaitCmd(Loc.En("command_processor.a_second"));
            }
        }

        // B1: A is held in the past and then knocked out / held by a spell
        static bool B1HeldKnockedOut(bool host)
        {
            string[] kinds = { "uncon", "hold" };
            int k = Get<int>("k");
            if (k >= kinds.Length)
            {
                return true;
            }
            switch (_step)
            {
                case 0:
                    if (BDrives(A, 60, "b1 " + kinds[k]))
                    {
                        Next(20);
                    }
                    return false;
                case 1:
                    if (host)
                    {
                        Setup(new { Op = "knockout", Who = A.ID, Kind = kinds[k], Cycles = 40 });
                    }
                    Put("woke", false); Next(30); return false;
                case 2:
                {
                    // both players keep trying to play, as players would
                    if (IsA)
                    {
                        APlays();
                    }
                    else
                    {
                        PassTime(40);
                    }
                    bool down = A.UnconsciousCycles > 0 || A.HoldCycles > 0;
                    if (!down && !Get<bool>("woke"))
                    {
                        Put("woke", true);
                        Put("wokeAt", MultiplayerGame.LastApplied);
                        Note($"A is up again: {Diag(A)}");
                    }
                    if (Get<bool>("woke") && MultiplayerGame.LastApplied >= Get<long>("wokeAt") + 3)
                    {
                        Check(true, $"{kinds[k]}: A came to and play went on (lead {Timeline.Lead:0})");
                        Put("k", k + 1);
                        _step = -1;
                        Next(30);
                        return false;
                    }
                    if (_stepFrames % (60 * 15) == 0)
                    {
                        Note($"{kinds[k]} waiting: {Diag(A)}");
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"{kinds[k]}: stuck - {Diag(A)}");
                        Put("k", k + 1);
                        _step = -1;
                        Next(30);
                    }
                    return false;
                }
            }
            return true;
        }

        // B2: A's companion is held, then A benches it
        static Architect Comp => Party.FirstOrDefault(x => x != A && x != B && Owner(x) == 1 && x.IsAlive);
        static bool B2BenchedWhileHeld(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "companion", Owner = 1 });
                    }
                    Next(60); return false;
                case 1:
                    if (Comp == null)
                    {
                        Check(false, "b2: no companion joined");
                        return true;
                    }
                    if (BDrives(Comp, 30, "b2"))
                    {
                        Next(20);
                    }
                    return false;
                case 2:
                    if (IsA && !Get<bool>("sent"))
                    {
                        TurnActions.InterceptOp("party", new { Id = Comp.ID, Expunge = false });
                        Put("sent", true);
                        Note("A benches the companion: " + Diag(Comp));
                    }
                    if (!Comp.PartyActive)
                    {
                        Next(120);
                    }
                    else if (_stepFrames > 60 * 20)
                    {
                        Check(false, $"b2: the bench never applied ({Diag(Comp)})");
                        return true;
                    }
                    return false;
                case 3:
                    Check(!Timeline.IsHeld(Comp), $"b2: the benched companion isn't held any more ({Diag(Comp)})");
                    Next(); return false;
                case 4:
                    // A plays up to the present
                    if (IsA)
                    {
                        APlays();
                    }
                    else
                    {
                        PassTime(40);
                    }
                    if (!_s.ContainsKey("a4"))
                    {
                        Put("a4", MultiplayerGame.LastApplied);
                    }
                    if (_stepFrames % (60 * 15) == 0)
                    {
                        Note("b2 playing: " + Diag(A) + " | comp " + Diag(Comp));
                    }
                    if (_stepFrames > 60 * 40)
                    {
                        long acted = MultiplayerGame.LastApplied - Get<long>("a4");
                        Check(acted >= 8 && Timeline.Lead < Timeline.CapCycles && !Timeline.IsHeld(Comp), $"b2: 40 s of play with the companion benched: {acted} actions, lead {Timeline.Lead:0} ({Diag(A)} | comp {Diag(Comp)})");
                        Next();
                    }
                    return false;
                case 5:
                    // cleanup: dismiss the companion
                    if (IsA && Comp != null && !Get<bool>("gone"))
                    {
                        TurnActions.InterceptOp("party", new { Id = Comp.ID, Expunge = true });
                        Put("gone", true);
                    }
                    return Comp == null || _stepFrames > 60 * 10;
            }
            return true;
        }

        // B3: B is the Driver
        static bool B3DriverCantAct(bool host)
        {
            string[] kinds = { "uncon", "outoftime" };
            int k = Get<int>("k");
            if (k >= kinds.Length)
            {
                return true;
            }
            switch (_step)
            {
                case 0:
                    // B acts last, A sits still
                    if (Timeline.Lead > 100 && Timeline.IsHeld(A))
                    {
                        APlays();
                    }
                    if (Timeline.Driver == B.ID && !Timeline.IsHeld(B) && Timeline.IsHeld(A) && Timeline.Lead >= 20)
                    {
                        Note("b3 ready: " + Diag(A));
                        Next(20);
                        return false;
                    }
                    if (!IsA && Game1.GameState == "partyturn" && _frames % 15 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"b3: B never drove with A held ({Diag(A)})");
                        return true;
                    }
                    return false;
                case 1:
                    if (host)
                    {
                        Setup(kinds[k] == "uncon" ? (object)new { Op = "knockout", Who = B.ID, Kind = "uncon", Cycles = 300 } : new { Op = "outoftime", Who = B.ID });
                    }
                    Put("c0", W.Cycle);
                    Next(30); return false;
                case 2:
                    // nobody presses anything for 15 s
                                        if (_stepFrames > 60 * 15)
                    {
                        double dw = W.Cycle - Get<double>("c0");
                        Check(dw <= Timeline.CapCycles, $"b3 {kinds[k]}: the world ran {dw:0} cycles in 15 s with nobody acting ({Diag(A)})");
                        _s.Remove("c0"); Next();
                    }
                    return false;
                case 3:
                    // A presses keys like a player: A must get to play
                    if (!_s.ContainsKey("a1"))
                    {
                        Put("a1", MultiplayerGame.LastApplied);
                    }
                    APlays();
                    if (MultiplayerGame.LastApplied >= Get<long>("a1") + 3)
                    {
                        Check(true, $"b3 {kinds[k]}: A plays ({Diag(A)})");
                        _s.Remove("a1");
                        Next();
                    }
                    else if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"b3 {kinds[k]}: A couldn't play ({Diag(A)})");
                        _s.Remove("a1");
                        Next();
                    }
                    return false;
                case 4:
                    if (host)
                    {
                        Setup(new { Op = "backintime", Who = B.ID });
                        Setup(new { Op = "knockout", Who = B.ID, Kind = "uncon", Cycles = 0 });
                    }
                    Put("k", k + 1); _step = -1; Next(120); return false;
            }
            return true;
        }

        // B4: a party member who joins outside an action
        static int _foeId;
        static Architect Foe => Entity.EntityGetOrNull<Architect>(_foeId);
        static bool B4LateJoinOwner(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Death", Level = 4 });
                        Setup(new { Op = "weakfoe", Who = A.ID });
                    }
                    Next(60); return false;
                case 1:
                    if (Foe == null)
                    {
                        Check(false, "b4: no foe to raise");
                        return true;
                    }
                    if (host && Foe.IsAlive && Foe.Energy > 5 && _frames % 120 == 0)
                    {
                        Setup(new { Op = "weakfoe", Who = A.ID, Same = _foeId });
                    }
                    if (IsA && Turn(30))
                    {
                        Cmd("fire_spectral_bolt", Foe);
                        Put("shots", Get<int>("shots") + 1);
                        Note($"A fires at {Foe.Name} (energy {Foe.Energy}, shot {Get<int>("shots")})");
                    }
                    else if (!IsA && Timeline.IsHeld(B) && Timeline.Lead > 60)
                    {
                        PassTime(30); // (B catches up when B is the one behind)
                    }
                    if (Party.Contains(Foe))
                    {
                        Put("joinedAt", MultiplayerGame.LastApplied);
                        Check(MultiplayerGame.OwnerOf(Foe) == 1, $"b4: {Foe.Name} is A's the moment it joins (owner {MultiplayerGame.OwnerOf(Foe)})");
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"b4: the foe never rose (alive {Foe.IsAlive}, energy {Foe.Energy}, in party {Party.Contains(Foe)}) - {Diag(A)}");
                        return true;
                    }
                    return false;
                case 2:
                    // play goes on; once two more actions have applied, the risen undead must be A's
                    if (IsA)
                    {
                        APlays();
                    }
                    else
                    {
                        PassTime(30);
                    }
                    if (MultiplayerGame.LastApplied >= Get<long>("joinedAt") + 2)
                    {
                        Check(MultiplayerGame.OwnerOf(Foe) == 1, $"b4: the undead A raised belongs to A (owner {MultiplayerGame.OwnerOf(Foe)})");
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"b4: no actions after the rise ({Diag(A)})");
                        Next();
                    }
                    return false;
                case 3:
                    if (host)
                    {
                        Setup(new { Op = "dropparty", Who = _foeId });
                    }
                    Next(60); return false;
            }
            return true;
        }

        // B7: A phases out, then is held while away
        static bool B7PhaseChoice(bool host)
        {
            string[] kinds = { "held", "knockedout" };
            int k = Get<int>("k");
            if (k >= kinds.Length)
            {
                return true;
            }
            switch (_step)
            {
                case 0:
                    if (host && k == 0)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Ethereality", Level = 4 });
                        Setup(new { Op = "intoroom", Who = A.ID });
                    }
                    if (host && k > 0)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Ethereality", Level = 4 }); // (energy back, daily uses cleared)
                    }
                    Next(60); return false;
                case 1:
                    if (IsA && !Get<bool>("sent") && Turn(30))
                    {
                        Cmd("phase");
                        Put("sent", true);
                    }
                    else if (!IsA)
                    {
                        PassTime(30);
                    }
                    if (Fractal.IsFractal(A))
                    {
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"b7 {kinds[k]}: A never phased ({Diag(A)})");
                        Put("k", k + 1);
                        _s.Remove("sent");
                        _step = -1;
                        Next(30);
                    }
                    return false;
                case 2:
                    // A away; B drives on. A comes back with the choice pending
                    if (!IsA)
                    {
                        PassTime(30);
                    }
                    if (!Fractal.IsFractal(A) && A.PhaseChoicePending)
                    {
                        Note($"b7 {kinds[k]}: A is back, choice pending: {Diag(A)}");
                        if (host && kinds[k] == "knockedout")
                        {
                            Setup(new { Op = "knockout", Who = A.ID, Kind = "uncon", Cycles = 40 });
                        }
                        Next(30);
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"b7 {kinds[k]}: A never came back to choose ({Diag(A)})");
                        Put("k", k + 1);
                        _s.Remove("sent");
                        _step = -1;
                        Next(30);
                    }
                    return false;
                case 3:
                    // both play on; A picks when it's A's turn
                    if (IsA && A.PhaseChoicePending && A.UnconsciousCycles == 0 && Turn(30))
                    {
                        PhaseScreen.Pick(A, 0);
                    }
                    else if (IsA)
                    {
                        APlays();
                    }
                    if (!IsA)
                    {
                        PassTime(30);
                    }
                    if (!A.PhaseChoicePending && !Fractal.IsFractal(A))
                    {
                        Check(true, $"b7 {kinds[k]}: A made the step-out choice ({Diag(A)})");
                        Put("k", k + 1);
                        _s.Remove("sent");
                        _step = -1;
                        Next(30);
                    }
                    else if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"b7 {kinds[k]}: the choice never landed ({Diag(A)}, pending {A.PhaseChoicePending})");
                        Put("k", k + 1);
                        _s.Remove("sent");
                        _step = -1;
                        Next(30);
                    }
                    return false;
            }
            return true;
        }

        // B8: A (Death 8, about to bleed out) is held in the past and attacked
        static bool B8ReviveInCatchUp(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Death", Level = 8 });
                    }
                    Next(60); return false;
                case 1:
                    if (BDrives(A, 80, "b8"))
                    {
                        Next(20);
                    }
                    return false;
                case 2:
                    if (host)
                    {
                        Setup(new { Op = "bleedout", Who = A.ID });
                        Setup(new { Op = "attack", Victim = A.ID });
                    }
                    Put("a0", MultiplayerGame.LastApplied); Next(30); return false;
                case 3:
                    if (IsA)
                    {
                        APlays();
                    }
                    else
                    {
                        PassTime(30);
                    }
                    int revives = A.RevitalizedDates?.Count ?? 0;
                    if (revives > 0 && A.IsAlive && MultiplayerGame.LastApplied >= Get<long>("a0") + 4)
                    {
                        Check(revives == 1, $"b8: A revived exactly once ({revives})");
                        Check(!MultiplayerGame.PlayerOut(1), "b8: A's player isn't out of the game after the revive");
                        Next();
                    }
                    else if (!A.IsAlive && _stepFrames > 60 * 10)
                    {
                        Check(false, $"b8: A died and stayed dead (revives {revives}, cause {A.DeathCause})");
                        Next();
                    }
                    if (_step == 3 && _stepFrames > 60 * 90)
                    {
                        Check(false, $"b8: no revive and play stalled? revives {revives}, alive {A.IsAlive} - {Diag(A)}");
                        Next();
                    }
                    return false;
                case 4:
                    if (host)
                    {
                        Setup(new { Op = "calm" });
                        Setup(new { Op = "mend", Who = A.ID });
                    }
                    Next(60); return false;
            }
            return true;
        }

        // B10: one player, several characters
        static List<Architect> AChars => Party.Where(x => x.IsAlive && Owner(x) == 1).ToList();
        static bool B10ManyCharacters(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "companion", Owner = 1 });
                        Setup(new { Op = "companion", Owner = 1 });
                    }
                    Next(60); return false;
                case 1:
                    if (AChars.Count < 3)
                    {
                        Check(false, $"b10: A has {AChars.Count} characters");
                        return true;
                    }
                    if (AChars.All(Timeline.IsHeld) && Timeline.Lead >= 40)
                    {
                        Note("b10: all of A's held: " + Diag(A));
                        Next(20);
                        return false;
                    }
                    if (!IsA && Game1.GameState == "partyturn" && _frames % 15 == 0 && GetTurn())
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"b10: never got all of A's characters held ({Diag(A)})");
                        Next(20);
                    }
                    return false;
                case 2:
                    if (!_s.ContainsKey("a0"))
                    {
                        Put("a0", MultiplayerGame.LastApplied);
                        foreach (var c in AChars) Put("c" + c.ID, Timeline.ClockOf(c));
                    }
                    if (IsA)
                    {
                        APlays();
                    }
                    else
                    {
                        PassTime(30);
                    }
                    if (_stepFrames > 60 * 45)
                    {
                        long acted = MultiplayerGame.LastApplied - Get<long>("a0");
                        Check(acted >= 10, $"b10: play went on ({acted} actions)");
                        foreach (var c in AChars)
                            Check(W.Cycle - Timeline.ClockOf(c) <= Timeline.CapCycles + 30, $"b10: {c.Name} kept up (clock {Timeline.ClockOf(c) - Get<double>("c" + c.ID):0} cycles on, {W.Cycle - Timeline.ClockOf(c):0} behind) - {Diag(c)}");
                        Next();
                    }
                    return false;
                case 3:
                    if (host)
                    {
                        foreach (var c in AChars.Where(c => c != A)) Setup(new { Op = "dropparty", Who = c.ID });
                    }
                    Next(60); return false;
            }
            return true;
        }

        // displace
        static bool DisplaceFlow(bool host)
        {
            string st = Game1.GameState;
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Illusions", Level = 8 });
                        Setup(new { Op = "intoroom", Who = A.ID });
                        Setup(new { Op = "intoroom", Who = B.ID, Same = A.ID });
                    }
                    Next(60); return false;
                case 1:
                    if (IsA && PathIllusions.Doubles(A).Count == 0 && Turn(40))
                    {
                        Cmd("mirror");
                    }
                    else if (!IsA)
                    {
                        PassTime();
                    }
                    if (PathIllusions.Doubles(A).Count > 0)
                    {
                        Check(true, "A's double stands in the room on this copy");
                        if (host)
                        {
                            Setup(new { Op = "attack", Victim = A.ID });
                        }
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "the double never appeared");
                        return true;
                    }
                    return false;
                case 2:
                    if (st == "reaction" && Game1.StoredAttack != null && TurnActions.AtWaitPointNow)
                    {
                        var d = Game1.Defender(Game1.StoredAttack);
                        if (d == A && IsA && _stepFrames % 40 == 20)
                        {
                            Key(PathIllusions.CanDisplace(A) ? Keys.I : Keys.S);
                        }
                        else if (d != null && d != A && Owner(d) == Local && _stepFrames % 40 == 20)
                        {
                            Key(Keys.S);
                        }
                    }
                    else if (st == "partyturn" && CanAct && _frames % 30 == (IsA ? 0 : 15))
                    {
                        if (IsA && PathIllusions.Doubles(A).Count == 0 && A.DisplaceUses == 0)
                        {
                            Cmd("mirror"); // the attacker saw through it first: another
                        }
                        else
                        {
                            WaitCmd(Loc.En("command_processor.a_second"));
                        }
                    }
                    else if (st == "partyturn" && Timeline.Free)
                    {
                        PassTime();
                    }
                    if (A.DisplaceUses > 0)
                    {
                        Check(true, $"A displaced a strike onto the double ({A.DisplaceUses} used, {PathIllusions.Doubles(A).Count} doubles left)");
                        if (host)
                        {
                            Setup(new { Op = "calm" });
                        }
                        Next(60);
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"no displacement in 150 s (doubles {PathIllusions.Doubles(A).Count}, energy {A.Energy})");
                        if (host)
                        {
                            Setup(new { Op = "calm" });
                        }
                        Next(60);
                    }
                    return false;
                default:
                    if (st == "partyturn" && CanAct && _frames % 20 == 0)
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                    }
                    else
                    {
                        PassTime();
                    }
                    if (Timeline.Mode == Timeline.Phase.Explore || _stepFrames > 60 * 60)
                    {
                        return true;
                    }
                    return false;
            }
        }

        // phase: A slips into the fractal realm for 5 s
        static bool PhaseFlow(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Ethereality", Level = 4 });
                        Setup(new { Op = "intoroom", Who = A.ID });
                    }
                    Next(60); return false;
                case 1:
                    if (IsA && !Get<bool>("sent") && Turn(40))
                    {
                        Cmd("phase");
                        Put("sent", true);
                    }
                    else if (!IsA)
                    {
                        PassTime();
                    }
                    if (Fractal.IsFractal(A))
                    {
                        Check(Fractal.State(A) == Fractal.States.Returning, "A phased into the fractal realm (returning)");
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "A never phased");
                        return true;
                    }
                    return false;
                case 2:
                    // B plays on (the world clock moves); A waits it out
                    if (!IsA)
                    {
                        PassTime(30);
                    }
                    if (!Fractal.IsFractal(A) && A.PhaseChoicePending)
                    {
                        var opts = PathEthereality.PhaseOptions(A);
                        Put("want", opts.Count > 0 ? $"{opts[0].B?.ID}/{opts[0].R?.ID}" : "");
                        Note($"A is back, choosing among {opts.Count}: {string.Join(" | ", opts.Select(o => o.Label))}");
                        Next();
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, $"A never came back to choose (fractal {A.FractalCycles}, pending {A.PhaseChoicePending})");
                        return true;
                    }
                    return false;
                case 3:
                    if (IsA && A.PhaseChoicePending && Turn(30))
                    {
                        if (!Get<bool>("seen"))
                        {
                            Check(PhaseScreen.Visible(A), "the phase choice is up on A's screen");
                            Put("seen", true);
                        }
                        PhaseScreen.Pick(A, 0);
                    }
                    if (!IsA)
                    {
                        if (_stepFrames == 60)
                        {
                            Check(!PhaseScreen.Visible(A), "the phase choice is not on B's screen");
                        }
                        PassTime();
                    }
                    if (!A.PhaseChoicePending)
                    {
                        Check($"{A.Block?.ID}/{A.Room?.ID}" == Get<string>("want"), $"A stepped out at the first choice on this copy ({Spot(A)})");
                        return true;
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "the phase choice never landed");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // voidlink
        // there, the old district unloaded
        static bool VoidLinkFlow(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Void", Level = 8 });
                        Setup(new { Op = "joinme", Who = B.ID, To = A.ID });
                        Setup(new { Op = "farvoid", Who = A.ID });
                    }
                    Next(60); return false;
                case 1:
                {
                    var far = PathVoid.Destinations(A).FirstOrDefault();
                    if (far == null)
                    {
                        if (_stepFrames > 600)
                        {
                            Check(false, $"A has no far void ({PathVoid.VoidsOf(A).Count} voids, here {PathVoid.VoidHere(A)?.ID})");
                            return true;
                        }
                        return false;
                    }
                    Put("far", far.ID); Put("oldDist", A.District.ID); Put("farLoc", PathVoid.BlockOf(far)?.District?.Location?.ID ?? 0);
                    Next(); return false;
                }
                case 2:
                    if (IsA && !Get<bool>("asked") && Turn(40))
                    {
                        Cmd("enter_void");
                        Put("asked", true);
                    }
                    else if (IsA && Get<bool>("asked") && VoidScreen.IsOpen && !Get<bool>("chose"))
                    {
                        Check(true, "the void list opened for A");
                        var far = Entity.EntityGetOrNull<Object>(Get<int>("far"));
                        VoidScreen.Close(); PathVoid.Choose(A, far); Put("chose", true);
                    }
                    else if (!IsA && !Get<bool>("agreed"))
                    {
                        PassTime(60);
                    }
                    if (!IsA && GroupTravel.AskFrom >= 0 && GroupTravel.AskVoidDest != 0 && !Get<bool>("agreed"))
                    {
                        Check(!VoidScreen.IsOpen, "the void list isn't on B's screen");
                        GroupTravel.Answer(true);
                        Put("agreed", true);
                    }
                    if (A.Location?.ID == Get<int>("farLoc") && B.Location?.ID == Get<int>("farLoc") && !LocationTransfer.Busy)
                    {
                        var far = Entity.EntityGetOrNull<Object>(Get<int>("far"));
                        var old = W.AllLocations.SelectMany(l => l.Districts).FirstOrDefault(x => x.ID == Get<int>("oldDist"));
                        Check(far != null && A.Block == PathVoid.BlockOf(far) && A.Room == far.Room, $"A arrived at the far void ({Spot(A)})");
                        Check(B.Block == A.Block && B.Room == A.Room, $"B arrived with A ({Spot(B)})");
                        Check(old != null && !old.IsLoaded && A.District.IsLoaded, $"the old district is unloaded, the new one loaded (old {old?.IsLoaded})");
                        return true;
                    }
                    if (_stepFrames > 60 * 120)
                    {
                        Check(false, $"the void travel never finished (A {Spot(A)}, B {Spot(B)}, asked {Get<bool>("asked")}, chose {Get<bool>("chose")})");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // crossing
        // directly (no fractal passage since playtest 11-29), the old location unloaded
        static bool CrossingFlow(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Ethereality", Level = 8 });
                        Setup(new { Op = "crossdest", Who = A.ID });
                    }
                    Next(60); return false;
                case 1:
                {
                    var dest = CrossDest(A);
                    if (dest == null)
                    {
                        Check(false, "nowhere to cross to");
                        return true;
                    }
                    Put("dest", dest.ID); Put("oldDist", A.District.ID); Note($"crossing to {dest.Name}");
                    Next(); return false;
                }
                case 2:
                    if (IsA && !Get<bool>("asked") && Turn(40))
                    {
                        Cmd("crossing");
                        Put("asked", true);
                    }
                    else if (IsA && Get<bool>("asked") && CrossingScreen.IsOpen && !Get<bool>("chose"))
                    {
                        Check(true, "the crossing list opened for A");
                        CrossingScreen.Close(); PathEthereality.Choose(A, Entity.EntityGetOrNull<Location>(Get<int>("dest"))); Put("chose", true);
                    }
                    else if (!IsA && !Get<bool>("agreed"))
                    {
                        PassTime(60);
                    }
                    if (!IsA && GroupTravel.AskFrom >= 0 && GroupTravel.AskCrossDest != 0 && !Get<bool>("agreed"))
                    {
                        Check(!CrossingScreen.IsOpen, "the crossing list isn't on B's screen");
                        GroupTravel.Answer(true);
                        Put("agreed", true);
                    }
                    if ((Fractal.IsFractal(A) || Fractal.IsFractal(B)) && !Get<bool>("inside"))
                    {
                        Check(false, "the crossing sent someone into the fractal realm");
                        Put("inside", true);
                    }
                    if (!Fractal.IsFractal(A) && !Fractal.IsFractal(B) && A.Location?.ID == Get<int>("dest") && B.Location?.ID == Get<int>("dest") && !LocationTransfer.Busy)
                    {
                        var old = W.AllLocations.SelectMany(l => l.Districts).FirstOrDefault(x => x.ID == Get<int>("oldDist"));
                        Check(old != null && !old.IsLoaded && A.District.IsLoaded && B.District == A.District, $"both arrived at the destination, the old district unloaded (A {Spot(A)}, B {Spot(B)})");
                        return true;
                    }
                    if (_stepFrames > 60 * 150)
                    {
                        Check(false, $"the crossing never finished (A {Spot(A)} fractal {A.FractalCycles}, B {Spot(B)} fractal {B.FractalCycles})");
                        return true;
                    }
                    return false;
            }
            return true;
        }

        // fractal: A veils B
        // B is stranded and the party is lost on every copy. (Run it last: the game ends.)
        static bool FractalFlow(bool host)
        {
            switch (_step)
            {
                case 0:
                    if (host)
                    {
                        Setup(new { Op = "pathkit", Who = A.ID, Path = "Ethereality", Level = 6 });
                        Setup(new { Op = "intoroom", Who = A.ID });
                        Setup(new { Op = "intoroom", Who = B.ID, Same = A.ID });
                    }
                    Next(60); return false;
                case 1:
                    if (IsA && !Get<bool>("sent") && Turn(40))
                    {
                        Cmd("veil", B);
                        Put("sent", true);
                    }
                    else if (!IsA && B.VeilRequestFrom != 0 && Turn(40))
                    {
                        Cmd("accept_veil"); // a veil is asked: B accepts
                    }
                    else if (!IsA)
                    {
                        PassTime(60);
                    }
                    if (Fractal.IsFractal(B))
                    {
                        Check(Fractal.State(B) == Fractal.States.Returning, "B (the host) is veiled and returning while A lives");
                        Next();
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "B was never veiled");
                        return true;
                    }
                    return false;
                case 2:
                    // A plays on
                    if (IsA && Get<int>("aacts") < 4 && Turn(20))
                    {
                        WaitCmd(Loc.En("command_processor.a_second"));
                        Put("aacts", Get<int>("aacts") + 1);
                        if (Get<int>("aacts") == 4)
                        {
                            Check(Fractal.IsFractal(B), "A played on while B stayed in the fractal realm");
                        }
                    }
                    else if (IsA && Get<int>("aacts") >= 4 && Fractal.IsFractal(B) && Turn(30))
                    {
                        Cmd("unveil", B);
                    }
                    if (!Fractal.IsFractal(B))
                    {
                        Check(B.Block == A.Block && B.Room == A.Room, $"B came back to A ({Spot(B)} / {Spot(A)})");
                        Next();
                    }
                    if (_stepFrames > 60 * 90)
                    {
                        Check(false, "B never came back");
                        return true;
                    }
                    return false;
                case 3:
                    // veiled again; then A falls (a setup on every copy): nobody can bring B back
                    if (IsA && !Fractal.IsFractal(B) && B.VeilRequestFrom == 0 && Turn(30))
                    {
                        Cmd("veil", B);
                    }
                    if (!IsA && B.VeilRequestFrom != 0 && Turn(30))
                    {
                        Cmd("accept_veil");
                    }
                    if (Fractal.IsFractal(B))
                    {
                        if (host)
                        {
                            Setup(new { Op = "slay", Who = A.ID });
                        }
                        Next(30);
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, "B wasn't veiled the second time");
                        return true;
                    }
                    return false;
                case 4:
                    Next(); return false;
                case 5:
                    if (A != null && A.IsAlive && Game1.GameState == "partyturn")
                    {
                        PassTime(30); // (the death lands when the world next moves)
                    }
                    if (A != null && !A.IsAlive && !Get<bool>("stranded"))
                    {
                        Check(Fractal.State(B) == Fractal.States.Stranded, "with A dead, B is stranded");
                        Put("stranded", true);
                    }
                    if (Game1.GameState == "dead" || Fractal.PartyLost())
                    {
                        Check(Fractal.PartyLost() && Fractal.LostToFractal(), "the party is lost to the fractal realm on this copy");
                        Next(120); return false;
                    }
                    if (_stepFrames > 60 * 60)
                    {
                        Check(false, $"no loss (A alive {A?.IsAlive}, B state {Fractal.State(B)}, screen {Game1.GameState})");
                        return true;
                    }
                    return false;
                default:
                    Check(Game1.GameState == "dead", $"the loss screen is up on this copy ({Game1.GameState})");
                    return true;
            }
        }

        // setup (a "test" action: every copy, same point)
        public static void ApplySetup(NetAction a)
        {
            var d = a.Data;
            string op = (string)d["Op"];
            var w = Game1.GameWorld;
            var party = w.GamePlayerAssociation.ActiveParty.Architects;
            Architect Who() => Entity.EntityGetOrNull<Architect>((int)(d["Who"] ?? d["Victim"] ?? d["To"] ?? 0));
            Architect NearestNpc(Architect to) => Game1.LoadedArchitects.Where(x => x != null && x.IsAlive && !party.Contains(x) && x.Block != null && x.Race?.Name != "debtshiba" && x.Focus < 200)
                .OrderBy(x => x.Block == to.Block ? 0 : 1).ThenBy(x => x.ID).FirstOrDefault();
            EntityList<Object> Here(Architect x) => x.Room != null ? x.Room.Objects : x.Block.Objects;
            switch (op)
            {
                case "begin":
                    _cur = (string)d["Name"]; _step = 0; _wait = 30; _stepFrames = 0; _finishedSent = false; _s.Clear(); _index = List.IndexOf(_cur);
                    _log($"SCEN begin {_cur}");
                    break;
                case "razequest":
                {
                    // the smallest building in A's district, to burn; A stands inside it
                    var x = Who();
                    var s = x.District.Location.AllStructures.Where(b => b?.Block?.District == x.District && b.Rooms.Count > 0 && !b.Burned).OrderBy(b => b.Rooms.Count).ThenBy(b => b.ID).FirstOrDefault();
                    if (s == null)
                    {
                        _log("SCEN setup: no building to burn");
                        break;
                    }
                    x.Room?.Architects.Remove(x); x.Block?.Architects.Remove(x);
                    x.Block = s.Block; x.Room = s.Rooms[0]; x.Room.Architects.Add(x);
                    var q = new Quest(w, plot: true);
                    q.Plan = new Quests.QuestPlan { HookId = x.ID, AskerId = x.ID, Seed = "mp raze", State = "active", Current = 0 };
                    q.Plan.Steps.Add(new Quests.QuestStep { Objective = "raze", Say = "Burn it.", Journal = "Burn " + (s.Name ?? s.Type) + ".", State = "active", DoneLine = "It's ash." }.Ent("structure", s));
                    w.AllQuests.Add(q);
                    _log($"SCEN setup: raze {s.Type} with {s.Rooms.Count} room(s) (quest {q.ID})");
                    break;
                }
                case "gatequest":
                {
                    // a prize inside a building; a keeper at its door who wants A's weapons
                    var x = Who();
                    var s = x.District.Location.AllStructures.Where(b => b?.Block?.District == x.District && b.Rooms.Count > 0 && !b.Burned && !b.Reinforced).OrderBy(b => b.ID).FirstOrDefault();
                    if (s == null)
                    {
                        _log("SCEN setup: no building for a keeper");
                        break;
                    }
                    x.Room?.Architects.Remove(x); x.Block?.Architects.Remove(x);
                    x.Block = s.Block; x.Room = null; x.Block.Architects.Add(x);
                    var blade = new Object(null, "dagger", new EntityList<Material>() { w.Metals.First() }, null);
                    blade.IsWeapon = true; x.Inventory.Add(blade);
                    var prize = new Object(null, "small chalice", new EntityList<Material>() { w.Metals.First() }, null) { Name = "The Keeper's Chalice" };
                    s.Rooms[0].Objects.Add(prize); prize.Room = s.Rooms[0]; prize.Block = s.Block;
                    var q = new Quest(w, plot: true);
                    q.Plan = new Quests.QuestPlan { HookId = x.ID, AskerId = x.ID, Seed = "mp gate", State = "active", Current = 0 };
                    var step = new Quests.QuestStep { Objective = "recover", Say = "Get it.", Journal = "Get the chalice.", State = "active", DoneLine = "Got it." }.Ent("item", prize).Ent("home", s).Val("blade", blade.ID);
                    step.Guard("gatekeeper", ("demand", "weapons"), ("plus", "2"));
                    q.Plan.Steps.Add(step);
                    w.AllQuests.Add(q);
                    Quests.QuestModules.Obstacle("gatekeeper").Spawn(Quests.StepCtx.For(q, step), step.Obstacles[0], s.Block.District);
                    _log($"SCEN setup: gate at {s.Type} (quest {q.ID}, keeper {Quests.Gatekeeper.Keeper(step.Obstacles[0])?.Name})");
                    break;
                }
                case "persuadequest":
                {
                    // someone on A's block is to be talked into making peace with their rival (who asked for it)
                    var x = Who();
                    var t = NearestNpc(x);
                    var asker = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && !party.Contains(a) && a != t).OrderBy(a => a.ID).FirstOrDefault() ?? t;
                    if (t == null)
                    {
                        _log("SCEN setup: no one to persuade");
                        break;
                    }
                    t.Room?.Architects.Remove(t); t.Block?.Architects.Remove(t);
                    t.Block = x.Block; t.Room = x.Room; (x.Room != null ? x.Room.Architects : x.Block.Architects).Add(t);
                    t.Task = ""; t.TargetArchitect = null; t.CombatCycles = 0;
                    var q = new Quest(w, plot: true);
                    q.Plan = new Quests.QuestPlan { HookId = asker.ID, AskerId = asker.ID, Seed = "mp persuade", State = "active", Current = 0 };
                    var s1 = new Quests.QuestStep { Objective = "persuade", Say = "Talk them round.", Journal = (Loc.En("interaction_wheel.persuade") + " ") + t.Name + " to make peace.", State = "active", DoneLine = "They agree." }
                        .Ent("target", t).Ent("other", asker).Val("ask", "make_peace");
                    q.Plan.Steps.Add(s1);
                    w.AllQuests.Add(q);
                    _log("SCEN setup: persuade " + t.Name + " (quest " + q.ID + ")");
                    break;
                }
                case "questhook":
                {
                    // a small quest from the modules
                    var x = Who();
                    var hook = NearestNpc(x);
                    if (hook == null)
                    {
                        _log("SCEN setup: no one to ask for help");
                        break;
                    }
                    hook.Room?.Architects.Remove(hook); hook.Block?.Architects.Remove(hook);
                    hook.Block = x.Block; hook.Room = x.Room; (x.Room != null ? x.Room.Architects : x.Block.Architects).Add(hook);
                    hook.Task = ""; hook.TargetArchitect = null;
                    var thing = new Object(null, "small chalice", new EntityList<Material> { w.Metals.First() }, hook);
                    thing.Name = "the Lockstep Chalice"; thing.UpdateNames(true, null, false);
                    thing.Block = x.Block; thing.Room = x.Room; Here(x).Add(thing);
                    var q = new Quest(w, plot: true);
                    q.Plan = new Quests.QuestPlan { HookId = hook.ID, AskerId = hook.ID, Seed = "mp scenario", SightLine = hook.Name + " keeps glancing at the chalice." };
                    var s1 = new Quests.QuestStep { Objective = "recover", SpeakerId = hook.ID, Say = "\"Get me " + thing.Name + " - it's right there, but they're watching it.\"", Journal = "Recover " + thing.Name + ".", DoneLine = "Got it." }
                        .Ent("item", thing).Guard("knowingguards", ("count", "2"));
                    var s2 = new Quests.QuestStep { Objective = "return", Say = "Give " + thing.Name + " to " + hook.Name + ".", Journal = "Give " + thing.Name + " to " + hook.Name + ".", DoneLine = "They take it.", Link = "belongs.return" }
                        .Ent("item", thing).Ent("to", hook);
                    q.Plan.Steps.Add(s1); q.Plan.Steps.Add(s2);
                    hook.AssociatedQuest = q;
                    w.AllQuests.Add(q);
                    _log("SCEN setup: " + hook.Name + " needs " + thing.Name + " (quest " + q.ID + ")");
                    break;
                }
                case "pike":
                {
                    var x = Who();
                    var pk = new Object(null, "pike", new EntityList<Material> { w.Metals.First() }, null);
                    pk.ApplyImbuements(0);
                    pk.Block = x.Block; pk.Room = x.Room; Here(x).Add(pk);
                    _log($"SCEN setup: a pike ({pk.Imbuements.Count} imbuements) by {x.Name}");
                    break;
                }
                case "pedestal":
                {
                    var x = Who();
                    var ped = new Object(null, "pedestal", new EntityList<Material> { w.Stones.First() }, null);
                    var vial = new Object(null, "vial", new EntityList<Material> { w.Sheets.FirstOrDefault() ?? w.Vitalium }, null);
                    ped.ContainedObjects.Add(vial);
                    ped.ContainedObjects.Add(new Object(null, "dagger", new EntityList<Material> { w.Metals.First() }, null));
                    ped.ContainedObjects.Add(new Object(null, "fragment", new EntityList<Material> { w.Vitalium }, null));
                    ped.Block = x.Block; ped.Room = x.Room; Here(x).Add(ped);
                    _log($"SCEN setup: a pedestal with a {vial.Type} on it by {x.Name}");
                    break;
                }
                case "hurt":
                {
                    _mortal = true;   // (the test keeps everyone at full energy otherwise)
                    foreach (var id in new[] { (int)d["Who"], (int)d["Also"] })
                    {
                        var x = Entity.EntityGetOrNull<Architect>(id);
                        if (x != null)
                        {
                            x.Energy = x.MaxEnergy / 3;
                        }
                    }
                    break;
                }
                case "fightover":
                {
                    var x = Who();
                    x.Energy = x.MaxEnergy / 3; x.CombatCycles = 5;
                    break;
                }
                case "pathkit":
                {
                    var x = Who(); var info = PathScreen.Paths.First(p => p.Name == (string)d["Path"]); int lv = (int)d["Level"];
                    info.Set(x, 0); x.SpendableLevels += lv;   // (souls to channel)
                    for (int i = 0; i < lv; i++) PathScreen.Channel(x, info);   // the real level-ups (stat raises, Lore draws)
                    x.Energy = x.MaxEnergy; x.CooldownCycles = 0;
                    x.PathDailyUses?.Clear();
                    _log($"SCEN setup: {x.Name} on the Path of {info.Name} LVL {info.Get(x)}");
                    break;
                }
                case "reforgekit":
                {
                    var x = Who();
                    var a1 = new Object(null, "dagger", new EntityList<Material> { w.Metals.First() }, null) { Name = "Reforge Source" };
                    var a2 = new Object(null, "dagger", new EntityList<Material> { w.Metals.First() }, null) { Name = "Reforge Target" };
                    a1.Imbuements.Clear(); a2.Imbuements.Clear();
                    a1.Imbuements.Add(new Imbuement(false, "always", "+attack", 0, 7, a1));
                    a2.Imbuements.Add(new Imbuement(false, "always", "+dodge", 0, 3, a2));   // (the screen's columns are imbued items only)
                    x.Inventory.Add(a1); x.Inventory.Add(a2);
                    _log($"SCEN setup: reforge kit for {x.Name}");
                    break;
                }
                case "farvoid":
                {
                    // A's home void here, and another in a room of the nearest other location (not loaded)
                    var x = Who();
                    PathVoid.Give(x);
                    var dest = w.AllLocations.Where(l => l != null && l != x.Location && l.Districts.Count > 0 && l.Districts[0].DistrictMap.Count > 0)
                        .OrderBy(l => System.Math.Abs(l.X - x.Location.X) + System.Math.Abs(l.Z - x.Location.Z)).ThenBy(l => l.ID).FirstOrDefault();
                    var map = dest?.Districts[0].DistrictMap;
                    var blk = map == null ? null : map[map.Count / 2];
                    if (blk == null)
                    {
                        _log("SCEN setup: no far block for a void");
                        break;
                    }
                    var v = new Object(null, "void", new EntityList<Material>() { w.Void }, x) { VoidOwnerId = x.ID, VoidExpiresCycle = 0 };
                    v.Block = blk; blk.Objects.Add(v);
                    x.Voids ??= new EntityList<Object>(); x.Voids.Add(v);
                    _log($"SCEN setup: far void {v.ID} in {dest.Name} block {blk.ID} (home void {PathVoid.VoidHere(x)?.ID})");
                    break;
                }
                case "crossdest":
                {
                    var x = Who(); var dest = CrossDest(x);
                    if (dest != null)
                    {
                        dest.Explored = true;
                    }
                    _log($"SCEN setup: {dest?.Name} explored for the crossing");
                    break;
                }
                case "joinme":
                {
                    var x = Who(); var to = Entity.EntityGetOrNull<Architect>((int)d["To"]);
                    if (x != null && to != null)
                    {
                        PathTime.MoveTo(x, to.Block, to.Room);
                    }
                    _log($"SCEN setup: {x?.Name} joins {to?.Name} at {to?.Block?.ID}/{to?.Room?.ID}");
                    break;
                }
                case "slay":
                {
                    _mortal = true;
                    var x = Who(); x.Energy = -1000; x.DeathCause = "a test";
                    break;
                }
                case "knockout":   // round 2: unconscious
                {
                    var x = Who(); int n = (int)d["Cycles"];
                    if ((string)d["Kind"] == "hold")
                    {
                        x.HoldCycles = n;
                    }
                    else
                    {
                        x.UnconsciousCycles = n;
                    }
                    _log($"SCEN setup: {x.Name} {(string)d["Kind"]} for {n} cycles (held {Timeline.IsHeld(x)}, clock {Timeline.ClockOf(x):0}, world {w.Cycle:0}, driver {Timeline.Driver})");
                    break;
                }
                case "outoftime":   // round 2: out in the fractal realm for good
                {
                    var x = Who(); x.Fractallize(Fractal.Permanent, keepInventory: true);
                    _log($"SCEN setup: {x.Name} out of time for good (driver {Timeline.Driver})");
                    break;
                }
                case "weakfoe":   // round 2 (b4)
                {
                    var x = Who(); var t = d["Same"] != null ? Entity.EntityGetOrNull<Architect>((int)d["Same"]) : NearestNpc(x);
                    if (t == null)
                    {
                        _log("SCEN setup: no foe");
                        break;
                    }
                    t.Room?.Architects.Remove(t); t.Block?.Architects.Remove(t);
                    t.Block = x.Block; t.Room = x.Room; (x.Room != null ? x.Room.Architects : x.Block.Architects).Add(t);
                    t.Task = ""; t.TargetArchitect = null; t.CombatCycles = 0; t.Energy = 1; t.Invincible = false;
                    _foeId = t.ID; _mortal = true;
                    _log($"SCEN setup: {t.Name} beside {x.Name} on 1 energy");
                    break;
                }
                case "dropparty":   // cleanup: out of the party (and not waited for)
                {
                    var x = Who();
                    if (x != null && party.Contains(x))
                    {
                        party.Remove(x);
                        w.GamePlayerAssociation.Associates.Remove(x);
                        Timeline.Forget(x);
                    }
                    break;
                }
                case "bleedout":   // round 2 (b8)
                {
                    var x = Who(); x.Energy = 3; x.Bleeding = 60; x.RevitalizedDates.Clear(); _mortal = true;
                    _log($"SCEN setup: {x.Name} bleeding out (energy {x.Energy}, bleeding {x.Bleeding}, held {Timeline.IsHeld(x)}, clock {Timeline.ClockOf(x):0}, world {w.Cycle:0})");
                    break;
                }
                case "mend":   // cleanup: whole again, the test's immortality back
                {
                    var x = Who(); x.Energy = x.MaxEnergy; x.Bleeding = 0; x.Pain = 0; _mortal = false;
                    break;
                }
                case "backintime":   // cleanup: the fractal counts down and they come back
                {
                    var x = Who();
                    if (x.FractalCycles > 0)
                    {
                        x.FractalCycles = 5;
                    }
                    break;
                }
                case "autosavesoon":
                    w.LocationsSinceAutosave = 99;
                    break;
                case "attack":
                {
                    var victim = Who(); var npc = victim == null ? null : NearestNpc(victim);
                    if (npc == null)
                    {
                        _log("SCEN setup: nobody to attack with");
                        break;
                    }
                    npc.Task = "killtarget"; npc.CyclesLeftInTask = 2000; npc.TargetArchitect = victim;
                    _log($"SCEN setup: {npc.Name} attacks {victim.Name}");
                    _attacker = npc.ID;
                    break;
                }
                case "calm":
                {
                    foreach (var x in Game1.LoadedArchitects.Where(x => x != null && !party.Contains(x) && x.Task == "killtarget" && x.TargetArchitect != null && party.Contains(x.TargetArchitect)))
                    { x.Task = ""; x.TargetArchitect = null; x.CyclesLeftInTask = 0; }
                    break;
                }
                case "message":
                {
                    var to = Who(); var from = to == null ? null : NearestNpc(to);
                    if (from == null)
                    {
                        _log("SCEN setup: nobody to send a message");
                        break;
                    }
                    int before = to.MessagesNotRespondedTo.Count();
                    foreach (var id in new[] { "ask_name", "ask_directions", "surrender" })
                    {
                        CommandProcessor.SendMessage(id, from, to, new EntityList<Entity>(), w);
                        if (to.MessagesNotRespondedTo.Count() > before)
                        {
                            break;
                        }
                    }
                    _log($"SCEN setup: {from.Name} -> {to.Name}: {to.MessagesNotRespondedTo.Count() - before} message(s) waiting, cycle {w.Cycle}");
                    break;
                }
                case "stack":
                {
                    var x = Who(); int n = (int)d["N"];
                    for (int i = 0; i < n; i++) { var o = new Object(null, "fragment", new EntityList<Material> { w.Vitalium }, null); o.Block = x.Block; o.Room = x.Room; Here(x).Add(o); }
                    break;
                }
                case "companion":
                {
                    var owner = CharOf((int)d["Owner"]);
                    var npc = NearestNpc(owner);
                    if (npc == null)
                    {
                        break;
                    }
                    npc.Task = ""; npc.TargetArchitect = null;
                    party.Add(npc); npc.PartyActive = true;
                    MultiplayerGame.SetOwner(npc, (int)d["Owner"]);
                    _log($"SCEN setup: {npc.Name} joins as player {(int)d["Owner"]}'s companion");
                    break;
                }
                case "intoroom":
                {
                    var x = Who();
                    var same = d["Same"] != null ? Entity.EntityGetOrNull<Architect>((int)d["Same"]) : null;
                    var room = same?.Room ?? x.Block?.Structures?.Where(s => s.Type != "market").SelectMany(s => s.Rooms).FirstOrDefault() ?? x.Block?.Structures?.SelectMany(s => s.Rooms).FirstOrDefault();
                    if (room == null)
                    {
                        _log("SCEN setup: no building on this block");
                        break;
                    }
                    x.Enter(room, true);
                    if (same != null && room.Structure != null && room.Structure.Type == "market")
                    {
                        room.Structure.Type = "house";
                    }
                    for (int i = 0; i < 4; i++) Here(x).Add(new Object(null, "fragment", new EntityList<Material> { w.Vitalium }, null));
                    _log($"SCEN setup: {x.Name} into {room.Structure?.Type} room {room.ID} (now in room {x.Room?.ID})");
                    break;
                }
                case "craftkit":
                {
                    var x = Who();
                    var map = new Dictionary<string, (string Type, Material M)>
                    {
                        { "cloth", ("roll", w.Cloths.FirstOrDefault()) }, { "wood", ("log", w.Woods.FirstOrDefault()) }, { "stone", ("stone", w.Stones.FirstOrDefault()) },
                        { "metal", ("bar", w.Metals.FirstOrDefault()) }, { "gemstone", ("cut gem", w.Gemstones.FirstOrDefault()) }, { "sand", ("pile", w.Sands.FirstOrDefault()) },
                    };
                    int idx = Game1.Recipes.FindIndex(r => r.Item2.All(m => map.ContainsKey(m) && map[m].M != null) && r.Item2.Count <= 6);
                    if (idx < 0)
                    {
                        _log("SCEN setup: no recipe to craft");
                        break;
                    }
                    RecipeForTest = idx;
                    foreach (var m in Game1.Recipes[idx].Item2) x.Inventory.Add(new Object(null, map[m].Type, new EntityList<Material> { map[m].M }, null));
                    // crafting happens inside a forge
                    var forgeRoom = x.Room ?? x.Block?.Structures?.SelectMany(st => st.Rooms).FirstOrDefault();
                    if (forgeRoom != null && x.Room != forgeRoom)
                    {
                        x.Enter(forgeRoom, true);
                    }
                    if (x.Structure != null)
                    {
                        x.Structure.Type = "forge";
                    }
                    if (!Here(x).Any(o => o.Type == "forge"))
                    {
                        Here(x).Add(new Object(null, "forge", new EntityList<Material> { w.Vitalium }, null));
                    }
                    _log($"SCEN setup: now in {x.Structure?.Type} room {x.Room?.ID}");
                    _log($"SCEN setup: craft kit for {Game1.Recipes[idx].Item1} ({string.Join("+", Game1.Recipes[idx].Item2)}), recipe {idx}");
                    break;
                }
                case "rupturekit":
                {
                    var x = Who();
                    // spells are cast from what teaches them (a tome or scroll carrying the knowledge)
                    _ruptureCaster = x.ID;
                    var sp = w.AllLegendarySpells.Concat(w.AllSpells).FirstOrDefault(s => s.Metadata == "ethereal rupture");
                    if (sp != null && !x.SpellsKnown.Contains(sp))
                    {
                        x.SpellsKnown.Add(sp);
                    }
                    if (sp != null && !x.Inventory.Any(o => o.SpecialKnowledge == sp))
                    {
                        x.Inventory.Add(new Object(sp.Metadata + (" " + Loc.En("game1.tome")), "book", new EntityList<Material> { w.Enchromalite }, null) { SpecialKnowledge = sp });
                    }
                    x.Energy = x.MaxEnergy;
                    _mortal = d["Mortal"] != null && (bool)d["Mortal"];
                    break;
                }
                case "dyekit":
                {
                    var colored = w.Materials.Values.Where(m => m.Color != null && Game1.ColorConverter.ContainsKey(m.Color)).GroupBy(m => m.Color).OrderBy(g => g.Key).Select(g => g.OrderBy(m => m.Name).First()).Take(8).ToList();
                    foreach (var x in party)
                    {
                        for (int i = 0; i < 30; i++) x.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { w.Vitalium }, null));
                        foreach (var m in colored) { x.Inventory.Add(new Object(null, "dye", new EntityList<Material> { m }, null)); x.Inventory.Add(new Object(null, "dye", new EntityList<Material> { m }, null)); }
                        foreach (var c in new[] { "robe", "cape", "helmet" }) x.Inventory.Add(new Object(null, c, new EntityList<Material> { w.Cloths.First() }, null));
                        if (!Here(x).Any(o => o.Type == "chromaweaver"))
                        {
                            Here(x).Add(new Object(null, "chromaweaver", new EntityList<Material> { w.Vitalium }, null));
                        }
                        x.UpdateNames();
                    }
                    break;
                }
            }
        }
        static int _attacker;
        static int RecipeForTest;
        static int _ruptureCaster;
        public static bool _mortal;
        public static bool KeepAlive => !_mortal;
    }
}
