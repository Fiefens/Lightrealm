using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class Tutorial
    {
        // the camp is up and the steps are running
        public static bool Active;
        public static bool Testing;
        public static bool Pending;

        // what to say and point at right now: worked out from where things stand, so it fits whatever they've done
        public class Beat
        {
            public string Id, Text;
            public (string Key, Entity E) Pulse;
            public string HintId;
            public bool GotIt;
            public Beat(string id, string text, (string, Entity) pulse = default, string hint = null) { Id = id; Text = text; Pulse = pulse; HintId = hint; }
        }

        // one of the things to do here, in any order
        public class Goal
        {
            public string Id;
            public Func<Structure> At;              // being there means they're on it
            public Func<Architect, bool> Done;
            public Func<Architect, Beat> Now;
            public Func<string> Learned;            // said once it's done
        }
        public const double HintAfter = 12;

        static World W => Game1.GameWorld;
        public static TutorialWorld.Camp Camp;
        public static Architect Me => Game1.MostRecentPartyTurnArchitect;
        public static Architect Head => Camp?.Head;
        public static Architect Bandit => Camp?.Bandit;

        public static readonly HashSet<string> Finished = new();
        static string _picked;                      // the goal they clicked in the list
        static string _focus;
        static bool _metDone;                       // past the opening (the camp head's job, or off on their own)

        public static Goal Focus => Goals.FirstOrDefault(g => g.Id == _focus);
        public static bool AllDone => Finished.Count >= Goals.Count;
        public static Beat Current { get; private set; }

        static double _clock, _beatSince, _idle, _hintSince = -1, _changedAt;
        static string _fingerprint, _shownText;
        static bool _leaving, _leaveAsked;
        static bool _gotIt, _jobTaken, _yielded, _cast, _petted, _hit, _floored;
        static int _lastBlock = -1;
        static string _scent = "tutorial.shiba.start";
        public static bool Faltered { get; private set; }
        // things worth knowing, one after another; they wait while a fight needs the panel
        static readonly List<string> _infos = new();
        static double _infoSince = -1;
        // the last line, shown over the role screen as Drift starts
        static double _endUntil = -1;
        static string _endText;
        public static DriftJob Job;

        // names from the world
        static string N(Entity e) => e == null ? "" : Game1.Capitalize(e.ReferredToNames.FirstOrDefault() ?? e.Name ?? "");
        static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "";
        static string WeaponName(Architect me) => (me?.MainHeldObject?.IsWeapon == true ? me.MainHeldObject : CompanionDirector.CarriedWeapon(me))?.Type ?? Loc.T("tutorial.weapon_fallback");

        static string Dir(Architect me, Block to)
        {
            if (me?.Block == null || to == null)
            {
                return "e";
            }
            int dx = to.X - me.Block.X, dz = to.Z - me.Block.Z;
            if (Math.Abs(dx) >= Math.Abs(dz) && dx != 0)
            {
                return dx > 0 ? "e" : "w";
            }
            return dz > 0 ? "s" : "n";
        }

        static bool InCamp(Architect me) => me?.Location != null && me.Location == Camp?.Location;

        // walk there, out of wherever you are
        static Beat Go(Architect me, Structure to, string id, string text)
        {
            if (me.Structure != null && me.Structure != to)
            {
                return new Beat("exit", Loc.T("tutorial.step.exit"), ("pathexit", null), "tutorial.hint.exit");
            }
            return me.Block != to.Block
                ? new Beat(id, text, (Loc.En("companion_director.pad") + Dir(me, to.Block), null), "tutorial.hint.shrine")
                : new Beat(id + ".in", Loc.T("tutorial.go_in", ("place", N(to))), (null, to), "tutorial.hint.go_in");
        }

        static string Where(Architect me, Structure to) => Loc.T("companion.where.blocks", ("n", Math.Max(Math.Abs(to.Block.X - me.Block.X), Math.Abs(to.Block.Z - me.Block.Z))),
            ("dir", CompanionDirector.Dir(to.Block.X - me.Block.X, to.Block.Z - me.Block.Z)));
        static bool Has(Architect me, Object o) => me.Inventory.Contains(o) || me.MainHeldObject == o || me.OffHeldObject == o || me.Clothing.Contains(o);
        static Object Bought(Architect me) => Camp.Stock.FirstOrDefault(o => Has(me, o));

        // the six things
        public static readonly List<Goal> Goals = new()
        {
            new Goal { Id = "arm", At = () => Camp.Storehouse, Done = CompanionDirector.HoldsWeapon, Learned = () => Loc.T("tutorial.learned.arm"),
                Now = me => CompanionDirector.CarriedWeapon(me) is Object w
                        ? new Beat("hold", Loc.T("tutorial.step.hold", ("weapon", WeaponName(me))), !Game1.InInventory ? ("menu", null) : (null, w), "tutorial.hint.hold")
                    : me.Structure == Camp.Storehouse
                        ? new Beat("take", Loc.T("tutorial.step.take"), (null, Camp.Rack.FirstOrDefault(o => me.Room?.Objects.Contains(o) == true)), "tutorial.hint.take")
                    : Go(me, Camp.Storehouse, "storehouse", Loc.T("tutorial.go.storehouse", ("where", Where(me, Camp.Storehouse)))) },
            new Goal { Id = "trade", At = () => Camp.Stall, Done = me => Bought(me) != null && Camp.Stall.MarketDebtOf(me) >= 0, Learned = () => Loc.T("tutorial.learned.trade"),
                Now = me => me.Structure != Camp.Stall ? Go(me, Camp.Stall, "stall", Loc.T("tutorial.go.stall", ("where", Where(me, Camp.Stall))))
                    : Bought(me) != null ? new Beat("pay", Loc.T("companion.market.debt", ("debt", CompanionDirector.InFragments(me, CompanionDirector.Debt(me)))), ("trade", null))
                    : Game1.GameState == "tradegui" ? new Beat("pick", Loc.T("companion.trade.idle"))
                    : new Beat("trade", Loc.T("tutorial.trade.open"), ("trade", null)) },
            new Goal { Id = "path", Done = me => me.SpendableLevels <= 0, Learned = () => Loc.T("tutorial.learned.path"),
                Now = me => !Game1.InInventory ? new Beat("menu", Loc.T("tutorial.path.menu"), ("menu", null))
                    : !PathScreen.Open ? new Beat("paths", Loc.T("tutorial.path.paths"), ("paths", null))
                    : new Beat("channel", Loc.T("tutorial.path.channel")) },
            new Goal { Id = "spell", At = () => Camp.Library, Done = me => _cast, Learned = () => Loc.T("tutorial.learned.spell"),
                Now = me => me.SpellsKnown.Contains(Camp.Tome.SpecialKnowledge) ? new Beat("cast", Loc.T("tutorial.spell.cast", ("bandit", First(Bandit))), ("spell", null), "tutorial.hint.cast")
                    : Has(me, Camp.Tome) ? new Beat("read", Loc.T("tutorial.spell.read"), !Game1.InInventory ? ("menu", null) : (null, Camp.Tome), "tutorial.hint.read")
                    : me.Structure == Camp.Library ? new Beat("tome", Loc.T("tutorial.spell.tome"), (null, Camp.Tome), "tutorial.hint.tome")
                    : Go(me, Camp.Library, "library", Loc.T("tutorial.go.library", ("where", Where(me, Camp.Library)))) },
            new Goal { Id = "shiba", At = () => Camp.Den, Done = me => _petted || Camp.Shiba == null, Learned = () => Loc.T("tutorial.learned.shiba", ("shiba", First(Camp.Shiba))),
                Now = me => Camp.Shiba.Room == me.Room && Camp.Shiba.Block == me.Block
                        ? new Beat("pet", Loc.T("tutorial.shiba.pet", ("shiba", First(Camp.Shiba))), InteractionWheel.IsOpen ? ("wheel:pet", null) : (null, Camp.Shiba), "tutorial.hint.wheel")
                    : me.Structure != null ? new Beat("exit", Loc.T("tutorial.step.exit"), ("pathexit", null), "tutorial.hint.exit")
                    : me.Block == Camp.Den.Block ? new Beat("den", Loc.T("tutorial.shiba.den"), (null, Camp.Den), "tutorial.hint.go_in")
                    : new Beat("search", Loc.T(_scent, ("shiba", First(Camp.Shiba))), default, "tutorial.hint.shiba") },
            new Goal { Id = "bandit", At = () => Camp.Shrine, Done = me => FightOver(),
                Learned = () => _yielded ? Loc.T("companion.first.captive", ("enemy", First(Bandit))) : Loc.T("tutorial.learned.bandit"),
                Now = me => me.Structure == Camp.Shrine ? FightBeat(me)
                    : Go(me, Camp.Shrine, "shrine", Loc.T(CompanionDirector.HoldsWeapon(me) ? "tutorial.go.shrine" : "tutorial.go.shrine_bare", ("bandit", First(Bandit)), ("where", Where(me, Camp.Shrine)))) },
        };

        // the opening: who's who, then the camp head's list
        static Beat Meet(Architect me)
        {
            if (!_gotIt && me.Block == Camp.Start && _clock < 30)
            {
                return new Beat("intro", Loc.T("tutorial.step.intro", ("camp", Camp.Location.Name), ("head", First(Head))), _clock < 4 ? (null, me) : (null, Head)) { GotIt = true };
            }
            if (me.Structure != null)
            {
                return new Beat("exit", Loc.T("tutorial.step.exit"), ("pathexit", null), "tutorial.hint.exit");
            }
            if (me.Block != Head.Block)
            {
                return new Beat("move", Loc.T("tutorial.step.move", ("head", First(Head))), (Loc.En("companion_director.pad") + Dir(me, Head.Block), null), "tutorial.hint.move");
            }
            if (DriftScreen.Open)
            {
                return new Beat("ask", Loc.T("tutorial.step.ask"), default, "tutorial.hint.ask");
            }
            return InteractionWheel.DebugTarget == Head
                ? new Beat("ask", Loc.T("tutorial.step.ask"), ("wheel:ask_for_work", null))
                : new Beat("wheel", Loc.T("tutorial.step.wheel", ("head", First(Head))), (null, Head), "tutorial.hint.wheel");
        }

        // the fight goes on until each part of it has come up
        public enum Lesson { React, Strike, Reposition, Aim, Retract, Finish }
        public static Lesson At { get; private set; }
        static int _reacts, _strikes, _strikesAtLesson;
        static bool _reset, _aimed;
        const int SkipAfter = 5;                    // strikes with a lesson ignored before the fight moves on without it
        // how far down the bandit can be brought so far (share of their energy)
        static double Floor => At switch { Lesson.React or Lesson.Strike => 0.8, Lesson.Reposition => 0.7, Lesson.Aim => 0.6, Lesson.Retract => 0.5, _ => 0.3 };

        static Object MostOpen(Architect a) => a?.BodyParts.Where(p => p != null && p.Integrity > 0).OrderByDescending(p => p.Exposure).ThenBy(p => p.ID).FirstOrDefault();

        // made open enough to talk about
        static void Nudge(Architect a, int to)
        {
            var p = MostOpen(a);
            if (p != null && p.Exposure < to)
            {
                p.Exposure = to;
            }
        }

        static void Advance(Architect me)
        {
            bool skip = _strikes - _strikesAtLesson >= SkipAfter;
            bool next = At switch
            {
                Lesson.React => _reacts > 0 || _strikes >= 2,
                Lesson.Strike => _strikes >= 2,
                Lesson.Reposition or Lesson.Retract => _reset || skip,
                Lesson.Aim => _aimed || skip,
                _ => false,
            };
            if (!next)
            {
                return;
            }
            At++;
            _strikesAtLesson = _strikes; _reset = false; _aimed = false;
            if (At is Lesson.Reposition or Lesson.Retract)
            {
                Nudge(me, At == Lesson.Reposition ? 65 : 90);
            }
            if (At == Lesson.Aim)
            {
                Nudge(Bandit, 80);
            }
            string bark = At switch { Lesson.Aim => "tutorial.bandit.1", Lesson.Finish => "tutorial.bandit.2", _ => null };
            if (bark != null)
            {
                Bandit.AnnounceToParty(Loc.S("drift.says", ("who", First(Bandit)), ("line", Loc.S(bark))), Color.Orange, new EntityList<Entity>() { Bandit });
            }
        }

        static Beat FightBeat(Architect me)
        {
            string bandit = First(Bandit);
            if (Game1.GameState == "reaction")
            {
                return _reacts == 0 ? new Beat("react", Loc.T("tutorial.fight.react", ("bandit", bandit)), ("reactions", null), "tutorial.hint.react_how")
                    : new Beat("react2", Loc.T(_reacts % 2 == 1 ? "tutorial.fight.react_dodge" : "tutorial.fight.react_guard"));
            }
            if (Faltered)
            {
                return new Beat("falter", Loc.T("companion.fight.surrender.1", ("enemy", bandit)), InteractionWheel.IsOpen ? ("wheel:demand_surrender", null) : (null, Bandit), "tutorial.hint.falter");
            }
            if (ActionBar.ButtonRect("strike").IsEmpty && !ActionBar.ButtonRect("approach").IsEmpty)
            {
                return new Beat("approach", Loc.T("companion.fight.approach.1", ("enemy", bandit)), ("approach", null));
            }
            string mine = MostOpen(me)?.Type;
            switch (At)
            {
                case Lesson.Reposition:
                    return new Beat("reposition", Loc.T("tutorial.fight.reposition", ("part", mine)), ("reposition", null), "tutorial.hint.reposition");
                case Lesson.Aim:
                    return new Beat("aim", Loc.T("tutorial.fight.aim", ("bandit", bandit), ("part", MostOpen(Bandit)?.Type)), ("strike", null), "tutorial.hint.strike");
                case Lesson.Retract:
                    return new Beat("retract", Loc.T("tutorial.fight.retract", ("part", mine)), ("retract", null), "tutorial.hint.retract");
                case Lesson.Finish:
                    return MostOpen(me)?.Exposure >= 80 ? new Beat("cover", Loc.T("tutorial.fight.cover", ("part", mine)), ("reposition", null))
                        : new Beat("finish", Loc.T("tutorial.fight.finish", ("bandit", bandit)), ("strike", null));
            }
            return _strikes == 0 ? new Beat("strike", Loc.T("tutorial.step.strike", ("weapon", WeaponName(me)), ("bandit", bandit)), ("strike", null), "tutorial.hint.strike")
                : new Beat("again", Loc.T("tutorial.step.keep_going", ("bandit", bandit)), ("strike", null));
        }

        static bool FightOver()
        {
            var b = Bandit;
            return b == null || !b.IsAlive || b.Bound || b.UnconsciousCycles > 0 || (Me != null && b.ArchitectsWhoISurrenderedTo.Contains(Me));
        }

        // starting, ending
        public static void Begin()
        {
            Game1.TutorialDone = true;
            Game1.PrepareNewGame();
            Pending = true;
            Game1.Announcements.Clear();
            Game1.SwitchState("generatingworld", false);
        }

        public static void Start()
        {
            Pending = false;
            Camp = TutorialWorld.Build(W);
            Active = true;
            Finished.Clear(); _infos.Clear();
            _infoSince = -1; _picked = _focus = null; Current = null;
            _clock = 0; _beatSince = 0; _idle = 0; _hintSince = -1; _changedAt = 0; _lastBlock = -1; _scent = "tutorial.shiba.start";
            _metDone = _leaveAsked = _gotIt = _jobTaken = _yielded = _cast = _petted = _hit = _floored = _reset = _aimed = false;
            At = Lesson.React; _reacts = _strikes = _strikesAtLesson = 0;
            Faltered = false; _fingerprint = null; _shownText = null;
            Job = new DriftJob
            {
                Kind = "tutorial",
                Title = Loc.T("tutorial.jobs.title"),
                Lines = new[]
                {
                    Loc.T("tutorial.jobs.1", ("bandit", First(Bandit)), ("shiba", First(Camp.Shiba))),
                    Loc.T("tutorial.jobs.2", ("bandit", First(Bandit)), ("shiba", First(Camp.Shiba))),
                    Loc.T("tutorial.jobs.3", ("bandit", First(Bandit)), ("shiba", First(Camp.Shiba))),
                },
            };
            Companion.Clear();
            StepLog.Begin();
        }

        public static bool TryLeave(Architect a)
        {
            if (!Active || a != Me)
            {
                return false;
            }
            // never locked in: with things left to do it asks once, then lets you go
            if (!AllDone && !_leaveAsked)
            {
                _leaveAsked = true;
                _infos.Insert(0, Loc.T("tutorial.leave_early"));
                _infoSince = -1;
                return true;
            }
            _leaving = true;
            return true;
        }

        public static void Finish()
        {
            StepLog.End(Loc.En("tutorial.quit_at") + $" {Finished.Count}/{Goals.Count}", _clock);
            Active = false;
            if (!Testing)
            {
                Game1.TutorialDone = true;
            }
            _endText = Loc.T("tutorial.end");
            _endUntil = _clock + 4;
            TutorialWorld.Clear(W, Camp);
            Camp = null; Job = null;
            DriftScreen.Close();
            InteractionWheel.Close();
            Companion.Clear();
            Game1.InInventory = false;
            W.GameMode = "chronicle";
            // straight there (a fade would run the field screens a few frames with nobody in them)
            Game1.StateToSwitchTo = "";
            Game1.GameStateSwitchTicks = 250;

            if (!Game1.beta && !Testing && !Game1.ModePicked)
            {
                Game1.ModePicked = true; // the tutorial leads into Drift: no more "start here" after it
            }
            if (!Game1.beta && DriftSetup.Prepare(W))
            {
                Game1.GameState = "driftrole";
            }
            else
            {
                Game1.PrepareNewGame();
                Game1.GameState = "worldgenscreen";
            }
        }

        // Back to the title (or a new game) mid-tutorial
        public static void Reset()
        {
            if (Active)
            {
                StepLog.End((Loc.En("tutorial.quit_at") + " ") + (Current?.Id ?? "?"), _clock);
            }
            Active = false; Pending = false; Camp = null; Job = null; _leaving = false;
        }

        // hooks from the game
        public static bool IsHead(Entity e) => Active && e != null && e == Head;
        public static bool IsBandit(Entity e) => Active && e != null && e == Bandit;
        public static bool IsCamp(Architect a) => Active && Camp != null && a != null && (a == Camp.Head || a == Camp.Bandit || a == Camp.Shiba);

        public static Architect HeadHere(Architect me) => Active && Head != null && me != null && Head.IsAlive && Head.Block == me.Block && Head.Room == me.Room ? Head : null;

        public static bool Talked(Architect by, Entity target, string how)
        {
            if (!Active || how != DriftDirector.AskForWork)
            {
                return false;
            }
            if (!IsHead(target))
            {
                return false;
            }
            if (_jobTaken)
            {
                by.AnnounceToParty(Loc.S("drift.says", ("who", First(Head)), ("line", Loc.S("tutorial.head.again"))), Color.Magenta, new EntityList<Entity>() { Head });
                return true;
            }
            DriftScreen.OpenJob(Job, false, by);
            return true;
        }

        public static void JobTaken()
        {
            if (_jobTaken)
            {
                return;
            }
            _jobTaken = _metDone = true;
            Me?.AnnounceToParty(Loc.S("drift.says", ("who", First(Head)), ("line", Loc.S("tutorial.head.gear"))), Color.Magenta, new EntityList<Entity>() { Head });
        }

        internal static void TestFalter(bool on) => Faltered = on;
        internal static void TestLesson(Lesson l) { At = l; _strikesAtLesson = _strikes; _reset = _aimed = false; }
        internal static void TestJob(bool taken) => _jobTaken = taken;
        internal static bool TestJobTaken => _jobTaken;
        internal static string TestFocus => _focus;
        internal static void TestPick(string id) { _picked = id; _metDone = true; }

        public static void Reacted()
        {
            if (Active)
            {
                _reacts++;
            }
        }
        public static void Struck(Architect a, Object part = null)
        {
            if (!Active || a == null || a != Me)
            {
                return;
            }
            _strikes++;
            if (At == Lesson.Aim && part?.Owner == Bandit && part.Exposure >= CompanionDirector.OpenFrom)
            {
                _aimed = true;
            }
        }
        public static void Cast(Architect a)
        {
            if (Active && a == Me)
            {
                _cast = true;
            }
        }
        public static void Acted(Architect a, string cmd, List<Entity> on)
        {
            if (!Active || a == null || a != Me)
            {
                return;
            }
            if (cmd is "reposition" or "retract")
            {
                _reset = true;
            }
            if (cmd == "pet" && Camp?.Shiba != null && on != null && on.Contains(Camp.Shiba) && Camp.Shiba.Room == a.Room && Camp.Shiba.Block == a.Block)
            {
                _petted = true;
            }
        }

        public static bool LetsThrough(string id) => false;

        public static void Protect(Object part, ref int pain, ref int integrity, ref int bleeding, ref int energy)
        {
            if (!Active || !(part?.Owner is Architect a))
            {
                return;
            }
            if (a == Me)
            {
                double share = part.Exposure >= CompanionDirector.OpenFrom ? 0.6 : 0.35;   // (a hit on an open part is felt)
                pain = (int)(pain * share); integrity = (int)(integrity * share); bleeding = 0; energy = (int)Math.Ceiling(energy * share);
                integrity = Math.Min(integrity, Math.Max(0, part.Integrity - 40));
                int floor = (int)Math.Ceiling(a.MaxEnergy * 0.3);
                if (!_floored && a.Energy - energy <= floor)
                {
                    _floored = true;
                    _infos.Add(Loc.T("tutorial.info.floor"));
                }
                energy = Math.Max(0, Math.Min(energy, (int)Math.Floor(a.Energy) - floor));
                if (!_hit)
                {
                    _hit = true;
                    _infos.Add(Loc.T("tutorial.info.orb"));
                }
            }
            else if (a == Bandit && !Faltered)
            {
                integrity = Math.Min(integrity, Math.Max(0, part.Integrity - 15));
                energy = Math.Min(energy, (int)Math.Ceiling(a.MaxEnergy * 0.07));   // (no one swing ends it)
                bleeding = 0;
                int floor = (int)Math.Ceiling(a.MaxEnergy * Floor);
                energy = Math.Max(0, Math.Min(energy, (int)Math.Floor(a.Energy) - floor));
            }
        }

        // every frame
        public static void Update(float dt, Point mouse)
        {
            if (!Active)
            {
                _clock += dt;
                return;
            }
            if (_leaving)
            {
                _leaving = false;
                Finish();
                return;
            }
            var me = Me;
            if (me == null || Camp == null || W == null)
            {
                return;
            }
            bool running = Game1.GameState is "partyturn" or "otherturn" or "reaction" || DriftScreen.Open;
            _clock += dt;

            // safe: whatever got through Protect (fire, a fall...) is undone
            decimal floorE = me.MaxEnergy * 0.3m;
            if (me.Energy < floorE)
            {
                me.Energy = floorE;
            }
            me.Bleeding = 0; me.BlindCycles = 0;
            if (me.Pain > 25)
            {
                me.Pain = 25;
            }

            // the bandit: only fights while you're in there, and falters once the fight has run its course
            var b = Bandit;
            if (b != null)
            {
                bool over = FightOver(), inShrine = me.Structure == Camp.Shrine;
                b.TutorialSickness = over || !inShrine;
                if (inShrine && !over)
                {
                    Advance(me);
                }
                if (!Faltered && At == Lesson.Finish && b.IsAlive && b.MaxEnergy > 0 && b.Energy < b.MaxEnergy * 0.35m)
                {
                    Faltered = true;
                }
                if (over || !inShrine)
                {
                    me.CombatCycles = 0;   // (else the exit door's escape roll can fail with no message)
                    if (b.IsAlive)
                    {
                        b.CombatCycles = 0;
                    }
                }
                _yielded |= b.IsAlive && b.ArchitectsWhoISurrenderedTo.Contains(me);
            }

            // warmer, colder
            if (Camp.Shiba != null && me.Block != null && me.Block.ID != _lastBlock)
            {
                int Far(Block x) => Math.Abs(x.X - Camp.Den.Block.X) + Math.Abs(x.Z - Camp.Den.Block.Z);
                var was = Camp.District.DistrictMap.FirstOrDefault(x => x.ID == _lastBlock);
                if (was != null)
                {
                    _scent = _focus != "shiba" ? "tutorial.shiba.start" : Far(me.Block) > Far(was) ? "tutorial.shiba.colder" : Far(me.Block) <= 2 ? "tutorial.shiba.hot" : "tutorial.shiba.warmer";
                }
                _lastBlock = me.Block.ID;
            }

            // what's done, whatever order it was done in
            foreach (var g in Goals)
            {
                bool done; try { done = !Finished.Contains(g.Id) && g.Done(me); } catch { done = false; }
                if (!done)
                {
                    continue;
                }
                Finished.Add(g.Id);
                _metDone = true;
                _infos.Add(g.Learned());
                StepLog.Step("done " + g.Id, _clock, false);
                if (AllDone)
                {
                    _infos.Add(Loc.T("tutorial.all_done"));
                }
            }

            // which one they're on: where they stand, then what they clicked, then the next
            bool Left(Goal g) => g != null && !Finished.Contains(g.Id);
            var here = me.Structure == null ? null : Goals.FirstOrDefault(g => Left(g) && g.At?.Invoke() == me.Structure);
            _metDone |= here != null;
            bool click = Game1.currentMouseState.LeftButton == ButtonState.Pressed && Game1.previousMouseState.LeftButton == ButtonState.Released;
            if (click && ListShown)
            {
                foreach (var (r, id) in _rows)
                {
                    if (r.Contains(mouse))
                    {
                        _picked = id;
                        Swallow();
                        break;
                    }
                }
            }
            var picked = Goals.FirstOrDefault(g => g.Id == _picked);
            var focus = here ?? (Left(picked) ? picked : Goals.FirstOrDefault(Left));
            _focus = _metDone ? focus?.Id : null;

            Beat beat;
            try
            {
                beat = !_metDone ? Meet(me) : focus != null ? focus.Now(me)
                    : new Beat("leave", Loc.T("tutorial.step.leave"), me.Structure != null ? ("pathexit", null) : (Loc.En("companion_director.pad") + CompanionDirector.NearestEdge(me), null), "tutorial.hint.leave");
            }
            catch { beat = Current; }
            if (beat == null)
            {
                return;
            }
            if (beat.Id != Current?.Id)
            {
                if (Current != null)
                {
                    StepLog.Step(Current.Id, _clock - _beatSince, _hintSince >= 0);
                }
                _beatSince = _clock; _idle = 0; _hintSince = -1; _changedAt = _clock;
            }
            Current = beat;

            // the things worth knowing: read, or long enough to have been
            string info = InfoNow;
            _infoSince = info == null ? -1 : _infoSince < 0 ? _clock : _infoSince;
            bool got = click && (info != null || beat.GotIt) && CompanionPanel.GotIt(_panelRect).Contains(mouse);
            if (info != null && (got || _clock - _infoSince > Math.Max(15, info.Split(' ').Length * 0.7)))
            {
                _infos.RemoveAt(0);
                _infoSince = -1;
            }
            else if (got)
            {
                _gotIt = true;
            }
            if (got)
            {
                Swallow();
            }
            StepLog.Click(beat.Id);

            // the stuck clock: real seconds while play is on screen; anything the player does resets it
            string fp = string.Join("|", me.Block?.ID, me.Room?.ID, me.Inventory?.Count, me.MainHeldObject?.ID, Game1.GameState, Game1.InInventory, InteractionWheel.IsOpen, DriftScreen.Mode, Game1.CommandBuilderStage);
            if (fp != _fingerprint)
            {
                _fingerprint = fp;
                _idle = 0;
            }
            else if (running && InfoNow == null)
            {
                _idle += dt;
            }
            if (_hintSince < 0 && beat.HintId != null && _idle >= HintAfter)
            {
                _hintSince = _clock;
                _changedAt = _clock;
                StepLog.Hint(beat.Id);
            }
        }

        // the click was ours
        static void Swallow()
        {
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
        }

        // (a fight's own lines come first)
        static bool Fighting => Active && Camp != null && Me?.Structure == Camp.Shrine && !FightOver();
        static string InfoNow => _infos.Count > 0 && !Fighting && Game1.GameState is not ("reaction" or "tradegui") && !Game1.InInventory && !DriftScreen.Open ? _infos[0] : null;

        public static string Text(Architect me) => InfoNow ?? (_hintSince >= 0 && Current?.HintId != null ? Loc.T(Current.HintId, ("part", MostOpen(Me)?.Type), ("bandit", First(Bandit))) : Current?.Text);

        // the list of things to do, at the side while nothing else has the screen
        static readonly List<(Rectangle R, string Id)> _rows = new();
        static bool ListShown => Active && _metDone && Game1.GameState is "partyturn" or "otherturn" && !Game1.InInventory && !Game1.IsInGui && !InteractionWheel.IsOpen && !DriftScreen.Open && !Fighting;
        static Rectangle ListBox => new Rectangle(1930, 1150 - 62 - Goals.Count * 34, 580, 62 + Goals.Count * 34);   // (the foot of the Objects panel)

        static void DrawList(SpriteBatch sb, Color flameColor)
        {
            _rows.Clear();
            if (!ListShown)
            {
                return;
            }
            UITheme.Panel(sb, ListBox, Loc.T("tutorial.list.title"), false, flameColor * 0.8f, new Color(12, 10, 20, 235));
            foreach (var g in Goals)
            {
                bool done = Finished.Contains(g.Id), on = g.Id == _focus;
                var r = new Rectangle(ListBox.X + 12, ListBox.Y + 52 + _rows.Count * 34, ListBox.Width - 24, 32);
                _rows.Add((r, g.Id));
                if (on)
                {
                    UITheme.Fill(sb, r, flameColor * 0.25f);
                }
                UITheme.Fill(sb, new Rectangle(r.X + 6, r.Y + 8, 16, 16), done ? UITheme.Divine : new Color(60, 55, 80));
                sb.DrawString(Game1.BabyShibafont, Loc.T("tutorial.goal." + g.Id, ("bandit", First(Bandit)), ("shiba", First(Camp.Shiba))), new Vector2(r.X + 34, r.Y + 5), done ? UITheme.TextFaint : on ? Color.White : UITheme.Text);
            }
        }

        // drawing (near the end of Game1.Draw, over the wheel and dialogs)
        static Rectangle _panelRect;

        static Rectangle PulseRect((string Key, Entity E) p)
        {
            if (p.E != null)
            {
                return CompanionDirector.RectOf(p.E);
            }
            switch (p.Key)
            {
                case null: return Rectangle.Empty;
                case "pathexit": return Game1.QuickEscape.Visible && !Game1.InInventory ? Game1.QuickEscape.Hitbox : Rectangle.Empty;
                case "reactions":
                {
                    var rs = new[] { Game1.SustainR, Game1.ParryR, Game1.BlockR, Game1.DuckR, Game1.JumpR, Game1.RollR, Game1.DisarmR, Game1.RedirectR }.Where(r => !r.IsEmpty).ToList();
                    if (rs.Count == 0 || Game1.GameState != "reaction")
                    {
                        return Rectangle.Empty;
                    }
                    var u = rs[0]; foreach (var r in rs) u = Rectangle.Union(u, r);
                    return u;
                }
            }
            if (p.Key.StartsWith("wheel:"))
            {
                if (!InteractionWheel.IsOpen)
                {
                    return Rectangle.Empty;
                }
                string id = p.Key.Substring(6);
                foreach (var a in InteractionWheel.DebugActs)
                {
                    if (a.Id == id)
                    {
                        return a.Hit;
                    }
                }
                return Rectangle.Empty;
            }
            if (InteractionWheel.IsOpen || DriftScreen.Open)
            {
                return Rectangle.Empty;
            }
            return CompanionDirector.RectOf(p.Key);
        }

        public static void Draw(SpriteBatch sb, Texture2D flame, Color flameColor)
        {
            float t = (float)_clock;
            if (!Active)
            {
                // the last line, over the role cards
                if (_endText != null && _clock < _endUntil)
                {
                    float f = (float)Math.Clamp(_endUntil - _clock, 0, 1);
                    var box = CompanionPanel.Box(_endText, 60);
                    CompanionPanel.Draw(sb, box, _endText, flame, flameColor, f, false, -1);
                }
                return;
            }
            var me = Me;
            var st = Current;
            if (me == null || st == null || Game1.GameState is "optionsmenu" or "savinggame" or "loadinggamemenu")
            {
                return;
            }

            var pulse = InfoNow != null && InfoNow == Loc.T("tutorial.info.orb") ? ("orb", null) : st.Pulse;
            if (Game1.GameState != "exposition")
            {
                CompanionPanel.DrawPulse(sb, PulseRect(pulse), flameColor, t);
            }
            DrawList(sb, flameColor);

            string text = Text(me);
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (text != _shownText)
            {
                _shownText = text;
                _changedAt = _clock;
            }
            // out of the way of the wheel and the job dialog: at the top
            int top = Game1.InInventory ? 1310 : Game1.IsInGui || InteractionWheel.IsOpen || DriftScreen.Open || Game1.GameState == "reaction" ? 40 : Companion.Top;
            _panelRect = CompanionPanel.Box(text, top);
            float fade = (float)Math.Clamp((_clock - _changedAt) / 0.25, 0, 1);
            float flash = (float)Math.Clamp(1 - (_clock - _changedAt) / 0.6, 0, 1);
            bool info = InfoNow != null;
            CompanionPanel.Draw(sb, _panelRect, text, flame, flameColor, 0.35f + 0.65f * fade, info || st.GotIt, -1, flash, info ? _infos.Count - 1 : 0);
            // what to do stays in sight below it
            if (info && !string.IsNullOrEmpty(st.Text) && Game1.GameState != "exposition")
            {
                CompanionPanel.Draw(sb, CompanionPanel.Box(st.Text, _panelRect.Bottom + 10), st.Text, null, flameColor, 0.8f, false, -1);
            }
        }

        // the step log (local only: nothing is sent anywhere)
        public static class StepLog
        {
            static readonly List<string> _lines = new();
            static readonly Dictionary<string, (int L, int R)> _clicks = new();
            static readonly HashSet<string> _hints = new();
            public static Action<string> Echo;   // (tests)

            static string PathOf => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), ".LightrealmData", "tutorial_log.txt");

            public static void Begin() { _lines.Clear(); _clicks.Clear(); _hints.Clear(); _lines.Add($"tutorial run {DateTime.Now:yyyy-MM-dd HH:mm}"); }
            public static void Hint(string id) { _hints.Add(id); Echo?.Invoke("hint " + id); }

            public static void Click(string id)
            {
                bool l = Game1.currentMouseState.LeftButton == ButtonState.Pressed && Game1.previousMouseState.LeftButton == ButtonState.Released;
                bool r = Game1.currentMouseState.RightButton == ButtonState.Pressed && Game1.previousMouseState.RightButton == ButtonState.Released;
                if (!l && !r)
                {
                    return;
                }
                _clicks.TryGetValue(id, out var c);
                _clicks[id] = (c.L + (l ? 1 : 0), c.R + (r ? 1 : 0));
            }

            public static void Step(string id, double seconds, bool hinted)
            {
                _clicks.TryGetValue(id, out var c);
                string line = $"{id,-12} {seconds,6:0.0}s  hint:{(hinted ? "yes" : "no ")}  left:{c.L} right:{c.R}";
                _lines.Add(line);
                Echo?.Invoke(line);
            }

            public static void End(string how, double total)
            {
                if (_lines.Count == 0 || Testing)
                {
                    _lines.Clear();
                    return;
                }
                _lines.Add($"end: {how}, {total:0.0}s in all");
                Echo?.Invoke(_lines[^1]);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(PathOf));
                    File.AppendAllLines(PathOf, _lines.Concat(new[] { "" }));
                }
                catch { }
                _lines.Clear();
            }
        }
    }
}
