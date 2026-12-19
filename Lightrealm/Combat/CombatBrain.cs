using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    [Serializable]
    public class CombatBrainState
    {
        // A1 threat: who hurt me, when, how much (a small ring, newest last)
        public List<int> HitFrom = new List<int>();
        public List<double> HitCycle = new List<double>();
        public List<double> HitAmount = new List<double>();
        // A1 hysteresis
        public double NextScoreCycle = -1;
        public double CurrentScore;
        public int ScoredTargetId;
        public bool Rescore;          // score now (thaw, fractal return, target gone)
        // A5 morale
        public string Morale = "hold";
        public bool Cornered;         // hit after yielding
        public int EnergyBand = 2;    // 2: >= 50%, 1: >= 30%, 0: below
        public int AlliesSeen = -1;
        public List<double> EnergyCycle = new List<double>();
        public List<double> EnergySample = new List<double>();
        // A6
        public int EatenById, EatenCount;          // Void: my attacks this target's void swallowed
        public List<int> AvoidIds = new List<int>();     // Storms: keep away from them until AvoidUntil
        public List<double> AvoidUntil = new List<double>();
        public int FrozenById;                    // Time stop: who froze me (0 = not frozen)
        public bool NoSlot;                       // A2: no melee slot on my target this turn
    }

    public static class CombatBrain
    {
        // tuning
        public const int ScoreEvery = 10;            // A1: re-score every 10 cycles
        public const double SwitchFactor = 1.3;      // A1: switch only if the new score beats the current by 30%
        public const int MeleeSlots = 2;             // A2: melee attackers per target
        public const int ThreatWindow = 50;          // A1: "the last ~5 s"
        public const int HitMemory = 16;             // ring size
        public const double StormNearFull = 0.8;     // A6: a charge bar this full is dangerous to stand next to
        public const int StormAvoidCycles = 50;
        public const int VoidSwitchAfter = 2;        // A6: after 2 eaten, melee or another target
        public const double ThawThreat = 60;         // A6: the time-stopper's threat on thaw
        public const int BackOffSkipPercent = 40;    // A5 "back off"
        public const double HoldAt = 0.9, BackOffAt = 0.45, FleeAt = 0.2;   // A5 breakpoints (planning doc: too many fled; was 0.55 / 0.3)
        public const double WildFleeBelow = 0.08;    // A3 Wild: flees only at death's door (was 0.15: they bolted too often)
        public const double WildFleeAt = 0.1;         // and its nerve breaks later than a person's
        public const double HeavyLossFrom = 0.15;
        // exposure: when to pull the limbs back in
        public const int StanceFrom = 20;            // openness (worst part and average, halved) below this: never
        public const int StanceCap = 60;             // the most likely it gets, %
        public const int LimbGap = 50;               // a part this far over the rest's average: retract it alone

        public enum Role { Bruiser, Skirmisher, Caster, Protector, Wild, Construct }

        static World W => Game1.GameWorld;
        static double Now => W?.Cycle ?? 0;
        static bool InParty(Architect a) => W?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;

        public static CombatBrainState Of(Architect a) => a.Brain ??= new CombatBrainState();

        static IEnumerable<Architect> Area(Architect a) =>
            (a.Room != null ? a.Room.Architects : a.Block?.Architects)?.Where(x => x != null) ?? Enumerable.Empty<Architect>();

        static bool Hunting(Architect x) => x.Task == "killtarget" || x.Task == "disabletarget";
        static double Frac(Architect a) => a.MaxEnergy > 0 ? Math.Clamp((double)(a.Energy / a.MaxEnergy), 0, 1) : 1;

        // A3 roles
        public static bool IsConstruct(Architect a) => a?.Race != null && W?.ConstructRaces?.Contains(a.Race) == true;
        public static bool IsWild(Architect a) => a?.Race != null && W?.WildRaces?.Contains(a.Race) == true;

        // Bosses and calamities ignore engagement slots and have no morale
        public static bool IsBoss(Architect a)
            => a != null && W != null && (Surrender.CalamitySworn(a) || W.Colossals.Contains(a) || a == W.Shadeheart || a == W.Hypernexus || a == W.Icosidodecahedron);

        static bool KnowsPath(Architect a) => a.PathOfShadowLevel + a.PathOfLifeLevel + a.PathOfDeathLevel + a.PathOfStarsLevel + a.PathOfHeatLevel + a.PathOfBodyLevel
            + a.PathOfRealityLevel + a.PathOfLightLevel + a.PathOfTimeLevel + a.PathOfIllusionsLevel + a.PathOfEtherealityLevel + a.PathOfVoidLevel
            + a.PathOfStormsLevel + a.PathOfForgeLevel + a.PathOfLoreLevel + a.PathOfSoulLevel > 0;

        public static Role RoleOf(Architect a)
        {
            if (IsConstruct(a))
            {
                return Role.Construct;
            }
            if (IsWild(a) && a.SummonerId == 0)
            {
                return Role.Wild;
            }
            string p = a.Profession ?? "";
            if (p == "guard" || p == "bodyguard" || a.SummonerId != 0)
            {
                return Role.Protector;
            }
            if (p == "sorcerer" || p == "warlock" || ((a.SpellsKnown.Count() > 0 || KnowsPath(a)) && a.Focus + a.Creativity >= a.Strength + a.Endurance))
            {
                return Role.Caster;
            }
            if (p == "mercenary" || a.Strength + a.Endurance >= a.Agility + a.Dexterity + 2)
            {
                return Role.Bruiser;
            }
            return Role.Skirmisher;
        }

        // A1 threat memory
        // records that
        public static void NoteDamage(Architect from, Architect to, double amount)
        {
            if (from == null || to == null || from == to || amount <= 0 || W == null || InParty(to))
            {
                return;
            }
            var b = Of(to);
            b.HitFrom.Add(from.ID); b.HitCycle.Add(Now); b.HitAmount.Add(amount);
            while (b.HitFrom.Count > HitMemory) { b.HitFrom.RemoveAt(0); b.HitCycle.RemoveAt(0); b.HitAmount.RemoveAt(0); }
        }

        // Damage
        public static double RecentFrom(Architect to, Architect from)
        {
            var b = to?.Brain;
            if (b == null || from == null)
            {
                return 0;
            }
            double sum = 0, since = Now - ThreatWindow;
            for (int i = 0; i < b.HitFrom.Count; i++)
            {
                if (b.HitFrom[i] == from.ID && b.HitCycle[i] >= since)
                {
                    sum += b.HitAmount[i];
                }
            }
            return sum;
        }

        static int MostRecentAttacker(Architect a)
        {
            var b = a.Brain;
            if (b == null || b.HitFrom.Count == 0 || b.HitCycle[b.HitCycle.Count - 1] < Now - ThreatWindow)
            {
                return 0;
            }
            return b.HitFrom[b.HitFrom.Count - 1];
        }

        // A6 hooks
        // PathVoid.TryEat: the target's void swallowed something
        public static void OnEaten(Architect source, Architect target)
        {
            if (source == null || target == null || InParty(source))
            {
                return;
            }
            var b = Of(source);
            if (b.EatenById == target.ID)
            {
                b.EatenCount++;
            }
            else
            {
                b.EatenById = target.ID;
                b.EatenCount = 1;
            }
            if (b.EatenCount >= VoidSwitchAfter)
            {
                b.Rescore = true;
            }
        }

        public static bool MeleeOnly(Architect self, Architect target)
            => self?.Brain != null && target != null && self.Brain.EatenById == target.ID && self.Brain.EatenCount >= VoidSwitchAfter;

        public static void OnFrozen(Architect a)
        {
            if (a == null || InParty(a))
            {
                return;
            }
            int by = a.Room != null ? a.Room.FreezeExemptId : a.Block?.FreezeExemptId ?? 0;
            if (by != 0)
            {
                Of(a).FrozenById = by;
            }
        }

        static bool Avoiding(CombatBrainState b, Architect t)
        {
            int i = b.AvoidIds.IndexOf(t.ID);
            return i >= 0 && b.AvoidUntil[i] > Now;
        }

        public static bool StormNearlyFull(Architect t) => t.PathOfStormsLevel > 0 && t.StormCharge >= PathStorms.MaxCharge(t) * (decimal)StormNearFull;

        // candidates
        public static bool Candidate(Architect self, Architect a, bool construct)
        {
            if (a == null || a == self || !a.IsAlive)
            {
                return false;
            }
            if (PathIllusions.Hidden(self, a))
            {
                return false;
            }
            if (Fractal.IsFractal(a))
            {
                return false;
            }
            if (a.InvisibleCheck && !construct)
            {
                return false;
            }
            if (self.ArchitectsWhoISurrenderedTo.Contains(a.ArchitectILookLike))
            {
                return false;
            }
            if (self.ArchitectsWhoSurrenderedToMe.Contains(a.ArchitectILookLike))
            {
                return false; // they yielded to me
            }
            return self.GetOpinion(a.ArchitectILookLike) < -50;
        }

        static bool StillValid(Architect self, Architect t, bool construct)
            => t != null && t.IsAlive && !PathIllusions.Hidden(self, t) && !Fractal.IsFractal(t) && !self.ArchitectsWhoISurrenderedTo.Contains(t.ArchitectILookLike) && !self.ArchitectsWhoSurrenderedToMe.Contains(t.ArchitectILookLike);

        // whether x is in melee on t (within its weapon's reach)
        static bool InMelee(Architect x, Architect t) => x.Block == t.Block && x.Room == t.Room && x.PeekDistance(t) <= Math.Max(1, x.MainHeldObject?.WeaponMaximumRange ?? 1);

        // Others here already in melee on
        public static int SlotHolders(Architect self, Architect t)
        {
            int n = 0;
            foreach (var x in Area(t))
                if (x != self && x != t && x.IsAlive && Hunting(x) && x.TargetArchitect == t && !IsBoss(x) && InMelee(x, t))
                {
                    n++;
                }
            return n;
        }

        // A2: may
        public static bool HasSlot(Architect self, Architect t)
        {
            if (self == null || t == null || IsBoss(self) || t.IsIllusion)
            {
                return true;
            }
            if (InMelee(self, t))
            {
                return true;
            }
            return SlotHolders(self, t) < MeleeSlots;
        }

        // A1 scoring
        public static double Score(Architect self, Architect t, Role role, IList<Architect> area, Architect ward)
        {
            if (t == null)
            {
                return 0;
            }
            var b = Of(self);
            int op = self.GetOpinion(t.ArchitectILookLike);
            double s = op < -100 ? 100 : op < -50 ? 60 : 0;                                    // hostility

            double threat = RecentFrom(self, t);                                                // threat: to me
            double allyThreat = 0;
            foreach (var x in area)
            {
                if (x != self && x != t && x.IsAlive && x.Brain != null && SameSide(self, x))
                {
                    allyThreat += RecentFrom(x, t);
                }
            }
            double wardThreat = ward != null && ward != self ? RecentFrom(ward, t) : 0;
            s += threat * 2 + allyThreat * 0.5;

            double f = Frac(t);                                                                 // opportunity
            s += (1 - f) * 30;
            if (t.OnGround)
            {
                s += 10;
            }
            if (t.UnconsciousCycles > 0)
            {
                s += 15;
            }
            if (t.MainHeldObject == null && t.OffHeldObject == null)
            {
                s += 5;
            }
            if (t.CooldownCycles > 10)
            {
                s += 5;
            }

            if (t.Block == self.Block && t.Room == self.Room)
            {
                s += 20; // same room
            }

            int attackers = 0;                                                                  // crowding (A2)
            foreach (var x in area)
            {
                if (x != self && x.IsAlive && Hunting(x) && x.TargetArchitect == t)
                {
                    attackers++;
                }
            }
            s -= attackers * 12;
            if (role != Role.Caster && !IsBoss(self) && !HasSlot(self, t))
            {
                s -= 40;
            }

            if (t.IsIllusion && role != Role.Construct) // suspicion: an ally saw through it
            {
                foreach (var x in area)
                {
                    if (x != self && SameSide(self, x) && t.SeenThroughBy.Contains(x.ID))
                    {
                        s -= 40;
                        break;
                    }
                }
            }

            switch (role)                                                                       // role bias (A3)
            {
                case Role.Bruiser:
                    if (self.TargetArchitect == t)
                    {
                        s += 25;
                    }
                    s += threat * 1.5;     // stays on whoever hits back
                    break;
                case Role.Skirmisher:
                    s += (1 - f) * 40;
                    if (t.OnGround || t.UnconsciousCycles > 0)
                    {
                        s += 15;
                    }
                    break;
                case Role.Caster:
                    if ((t.Profession == "sorcerer" || t.Profession == "warlock" || t.SpellsKnown.Count() > 0 || t.Invocations.Count > 0 || KnowsPath(t)))
                    {
                        s += 20;
                    }
                    s += Math.Min(3, attackers) * 8;   // clusters (undoing the crowding: casters don't need a slot)
                    break;
                case Role.Protector:
                    s += wardThreat * 3 + allyThreat * 1.0;
                    break;
                case Role.Wild:
                    if (MostRecentAttacker(self) == t.ID)
                    {
                        s += 30;
                    }
                    s -= self.PeekDistance(t) * 3;
                    break;
                case Role.Construct:
                    s += threat * 2 + allyThreat;  // cold logic: highest threat
                    break;
            }

            // A6
            if ((role == Role.Skirmisher || role == Role.Caster) && (StormNearlyFull(t) || Avoiding(b, t)))
            {
                if (StormNearlyFull(t))
                {
                    int i = b.AvoidIds.IndexOf(t.ID);
                    if (i >= 0)
                    {
                        b.AvoidUntil[i] = Now + StormAvoidCycles;
                    }
                    else
                    {
                        b.AvoidIds.Add(t.ID);
                        b.AvoidUntil.Add(Now + StormAvoidCycles);
                    }
                    for (int k = b.AvoidIds.Count - 1; k >= 0; k--)
                    {
                        if (b.AvoidUntil[k] <= Now)
                        {
                            b.AvoidIds.RemoveAt(k);
                            b.AvoidUntil.RemoveAt(k);
                        }
                    }
                }
                s -= 80;
            }
            if (b.EatenById == t.ID && b.EatenCount >= VoidSwitchAfter && role == Role.Caster)
            {
                s -= 50;
            }
            return s;
        }

        static bool SameSide(Architect self, Architect x) => x != null && !InParty(x) && EnemyAI.SameSide(self, x) && !(Hunting(self) && self.TargetArchitect == x);

        static Architect WardOf(Architect self, IList<Architect> area)
        {
            if (self.SummonerId != 0 && Entity.EntityGetOrNull<Architect>(self.SummonerId) is Architect m && m.IsAlive)
            {
                return m;
            }
            if (self.Group?.Leader != null && self.Group.Leader != self && self.Group.Leader.IsAlive)
            {
                return self.Group.Leader;
            }
            Architect best = null;
            foreach (var x in area)
                if (x != self && x.IsAlive && !x.IsIllusion && SameSide(self, x) && (best == null || x.Energy < best.Energy))
                {
                    best = x;
                }
            return best;
        }

        public static Architect Choose(Architect self)
        {
            if (self == null || W == null)
            {
                return null;
            }
            bool construct = IsConstruct(self);
            var area = Area(self).ToList();
            var cur = Hunting(self) ? self.TargetArchitect : null;
            // most people most of the time: no fight, no brain - don't make one
            if (self.Brain == null && cur == null && !area.Any(a => Candidate(self, a, construct)))
            {
                return null;
            }
            var b = Of(self);

            // A6 time stop: thawed -> re-score with the time-stopper's threat jumped up
            if (b.FrozenById != 0 && !TimeFreeze.IsFrozen(self))
            {
                if (Entity.EntityGetOrNull<Architect>(b.FrozenById) is Architect by && by != self)
                {
                    NoteDamage(by, self, ThawThreat);
                }
                b.FrozenById = 0;
                b.Rescore = true;
            }

            // the current target gone
            if (cur != null && !StillValid(self, cur, construct))
            {
                self.TargetArchitect = null;
                if (Hunting(self))
                {
                    self.Task = "";
                }
                cur = null;
                b.CurrentScore = 0; b.ScoredTargetId = 0;
                b.Rescore = true;
            }

            var cands = area.Where(a => Candidate(self, a, construct)).ToList();
            if (cands.Count == 0)
            {
                b.NoSlot = false;
                return null;
            }

            bool scoreNow = b.Rescore || cur == null || Now >= b.NextScoreCycle || b.NextScoreCycle < 0;
            if (!scoreNow)
            {
                b.NoSlot = !HasSlot(self, cur);
                return cur;
            }

            b.Rescore = false;
            b.NextScoreCycle = Now + ScoreEvery;
            var role = RoleOf(self);
            var ward = role == Role.Protector ? WardOf(self, area) : null;

            Architect best = null; double bestScore = double.MinValue;
            foreach (var c in cands.OrderBy(c => c.ID))   // fixed order: ties go to the lowest ID
            {
                double s = Score(self, c, role, area, ward);
                if (s > bestScore)
                {
                    best = c;
                    bestScore = s;
                }
            }

            Architect pick = best;
            if (cur != null && cur != best)
            {
                double curScore = cands.Contains(cur) ? Score(self, cur, role, area, ward) : b.CurrentScore;
                if (!ShouldSwitch(curScore, bestScore))
                {
                    pick = cur;
                    bestScore = curScore;
                }
            }
            b.CurrentScore = bestScore;
            b.ScoredTargetId = pick?.ID ?? 0;
            b.NoSlot = pick != null && !HasSlot(self, pick);
            return pick;
        }

        public static bool ShouldSwitch(double current, double candidate)
            => current <= 0 ? candidate > current + 1 : candidate > current * SwitchFactor;

        // A5 morale
        public static double Courage(Architect a)
        {
            double c = Math.Clamp(a.CourageValue, 0, 5) * 0.1 + Math.Min(0.3, Math.Max(0, a.Level) * 0.03);
            string p = a.Profession ?? "";
            if (p == "guard" || p == "mercenary" || p == "soldier" || p == "bodyguard" || p == "sentinel" || p == "knight")
            {
                c += 0.4;
            }
            if (Surrender.CalamitySworn(a))
            {
                c += 0.8;
            }
            if (IsWild(a))
            {
                c += 0.2;
            }
            return c;
        }

        public static double MoraleValue(double courage, int allies, int enemies, double energyFrac, double recentLossFrac)
        {
            double numbers = enemies <= 0 ? 2 : Math.Clamp((double)allies / enemies, 0, 2);
            // "heavy" hits
            double hits = Math.Clamp((recentLossFrac - HeavyLossFrom) * 1.5, 0, 1);
            return courage + numbers * 0.4 + Math.Clamp(energyFrac, 0, 1) - hits;
        }

        public static string Breakpoint(double morale, bool canSurrender, bool wild, double energyFrac)
        {
            if (wild && energyFrac < WildFleeBelow)
            {
                return "flee";
            }
            if (morale >= HoldAt)
            {
                return "hold";
            }
            // a beast fights on where a person would run
            if (wild && morale >= WildFleeAt)
            {
                return "backoff";
            }
            if (morale >= BackOffAt)
            {
                return "backoff";
            }
            if (morale >= FleeAt || wild || !canSurrender)
            {
                return "flee";
            }
            return "surrender";
        }

        public static void Tick(Architect a)
        {
            var b = a.Brain;
            if (b == null || W == null || ((long)Now) % 10 != 0)
            {
                return;
            }
            if (!Hunting(a) && a.CombatCycles == 0)
            {
                if (b.EnergyCycle.Count > 0)
                {
                    b.EnergyCycle.Clear();
                    b.EnergySample.Clear();
                }
                return;
            }
            AddSample(b.EnergyCycle, b.EnergySample, Now, (double)a.Energy);
        }

        public static void AddSample(List<double> cycles, List<double> energy, double now, double e)
        {
            cycles.Add(now); energy.Add(e);
            while (cycles.Count > 0 && cycles[0] < now - ThreatWindow) { cycles.RemoveAt(0); energy.RemoveAt(0); }
            while (cycles.Count > 8) { cycles.RemoveAt(0); energy.RemoveAt(0); }
        }

        public static double LossFrom(List<double> cycles, List<double> energy, double now, double e, double max)
        {
            double top = e;
            for (int i = 0; i < cycles.Count; i++)
            {
                if (cycles[i] >= now - ThreatWindow && energy[i] > top)
                {
                    top = energy[i];
                }
            }
            return Math.Max(0, top - e) / Math.Max(1, max);
        }

        public static bool Fleeing(Architect a) => a?.Brain != null && (a.Brain.Morale == "flee" || a.Brain.Morale == "surrender") && a.Task == "escape";

        public static string Morale(Architect self)
        {
            if (self == null || W == null)
            {
                return "hold";
            }
            if (self.Brain == null && !Hunting(self))
            {
                return "hold";
            }
            var b = Of(self);
            if ((IsConstruct(self) || self.IsUndead || IsBoss(self) || self.IsIllusion) || InParty(self) || b.Cornered)
            {
                b.Morale = "hold";
                return b.Morale;
            }
            var t = self.TargetArchitect;
            if (!Hunting(self) || t == null)
            {
                if (b.Morale != "flee" || self.Task != "escape")
                {
                    b.Morale = "hold";
                    b.AlliesSeen = -1;
                    b.EnergyBand = 2;
                }
                return b.Morale;
            }

            var area = Area(self).ToList();
            bool construct = IsConstruct(self);
            int enemies = area.Count(a => Candidate(self, a, construct));
            int allies = 1 + area.Count(x => x != self && x.IsAlive && !x.IsIllusion && Hunting(x) && x.TargetArchitect != null
                                             && (x.TargetArchitect == t || Candidate(self, x.TargetArchitect, construct)));
            double frac = Frac(self);
            double loss = LossFrom(b.EnergyCycle, b.EnergySample, Now, (double)self.Energy, (double)self.MaxEnergy);
            int band = frac >= 0.5 ? 2 : frac >= 0.3 ? 1 : 0;
            bool trigger = b.AlliesSeen < 0 || allies < b.AlliesSeen || band < b.EnergyBand;
            b.AlliesSeen = allies; b.EnergyBand = band;
            if (!trigger)
            {
                return b.Morale;
            }

            bool wild = IsWild(self) && self.SummonerId == 0;
            bool canTalk = !wild && (CommandProcessor.CanUnderstandEachOther(self, t) && CommandProcessor.CanUnderstandEachOther(t, self) || InParty(t));
            bool canSurrender = canTalk && !self.ArchitectsWhoIAttemptedToSurrenderTo.Contains(t.ArchitectILookLike);
            double m = MoraleValue(Courage(self), allies, Math.Max(1, enemies), frac, loss);
            string state = Breakpoint(m, canSurrender, wild, frac);
            b.Morale = state;
            if (state == "surrender")
            {
                self.ArchitectsWhoIAttemptedToSurrenderTo.Add(t.ArchitectILookLike);
                CommandProcessor.SendMessage("surrender", self, t, new EntityList<Entity>(), W);
            }
            else if (state == "flee")
            {
                self.AnnounceToParty(Game1.Capitalize(self.ReferredToNames[0]) + (wild ? (" " + Loc.En("combat_brain.turns_tail_and_bolts")) : Loc.En("combat_brain.s_nerve_breaks_they_flee")), Color.Khaki, new EntityList<Entity>() { self });
                self.Task = "escape"; self.CyclesLeftInTask = 1000; self.TargetArchitect = null;
            }
            return state;
        }

        public static bool GuardThisTurn(Architect self)
        {
            if (!(self?.Brain?.Morale == "backoff"))
            {
                return false;
            }
            if (W.rnd.Next(100) >= BackOffSkipPercent)
            {
                return false;
            }
            self.CooldownCycles += (int)Math.Round(5 / Math.Max(0.1, self.Speed));
            return true;
        }

        // how likely to reposition or retract this turn, %
        public static int StanceChance(IReadOnlyList<int> exposure)
        {
            if (exposure.Count == 0)
            {
                return 0;
            }
            double open = (exposure.Max() + exposure.Average()) / 2;
            return open < StanceFrom ? 0 : (int)Math.Min(StanceCap, open / 2);
        }

        // the one part to retract, or -1 to reposition everything
        public static int LimbToRetract(IReadOnlyList<int> exposure)
        {
            if (exposure.Count == 0)
            {
                return -1;
            }
            int worst = 0;
            for (int i = 1; i < exposure.Count; i++)
            {
                if (exposure[i] > exposure[worst])
                {
                    worst = i;
                }
            }
            double rest = exposure.Count == 1 ? 0 : (exposure.Sum() - exposure[worst]) / (double)(exposure.Count - 1);
            return exposure[worst] - rest >= LimbGap ? worst : -1;
        }

        // A4 "1 AI vs many": more hostiles here than fighters on my side
        public static bool Outnumbered(Architect self)
        {
            var area = Area(self).ToList();
            bool construct = IsConstruct(self);
            int enemies = area.Count(a => Candidate(self, a, construct));
            int allies = 1 + area.Count(x => x != self && x.IsAlive && !x.IsIllusion && Hunting(x) && x.TargetArchitect != null && Candidate(self, x.TargetArchitect, construct));
            return enemies > allies;
        }
    }
}
