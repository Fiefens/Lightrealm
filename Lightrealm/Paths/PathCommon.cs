using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class PathCosts
    {
        public static decimal Adjusted(Architect a, decimal cost) => a != null && a.HasLore(18) ? cost * 0.75m : cost;

        public static bool Spend(Architect a, decimal cost)
        {
            if (a == null)
            {
                return false;
            }
            cost = Adjusted(a, cost);
            if (a.Energy < cost)
            {
                a.AnnounceToParty(Loc.S("path_common.not_enough_energy"), Color.Orange, new EntityList<Entity>() { a });
                return false;
            }
            a.Energy -= cost;
            return true;
        }
    }

    public static class PathDaily
    {
        public const double DayCycles = 864000.0;

        // the character's own clock (what every timed ability is measured on)
        public static double Now(Architect a) => Timeline.ClockOf(a);

        // True if the ability was used less than a day ago (own clock)
        public static bool Used(Architect a, string id) => !Ready(a, id, DayCycles);

        // True if
        public static bool Ready(Architect a, string id, double cooldown = DayCycles)
            => a?.PathDailyUses == null || !a.PathDailyUses.TryGetValue(id, out var last) || Now(a) - last >= cooldown;

        // Cycles left before
        public static double Left(Architect a, string id, double cooldown = DayCycles)
            => a?.PathDailyUses != null && a.PathDailyUses.TryGetValue(id, out var last) ? Math.Max(0, cooldown - (Now(a) - last)) : 0;

        // records a use now (own clock)
        public static void Mark(Architect a, string id)
        {
            if (a == null)
            {
                return;
            }
            a.PathDailyUses ??= new Dictionary<string, double>();
            a.PathDailyUses[id] = Now(a);
        }
    }

    // Small helpers shared by the P3 path abilities
    static class PathUtil
    {
        public static void Say(LocString text, Color c) => CommandProcessor.MakeObservation(text, c, new EntityList<Entity>());
        public static void Tell(Architect a, LocString text, Color c, params Entity[] about)
            => a.AnnounceToParty(text, c, new EntityList<Entity>(about.Where(e => e != null)));
        public static string N(Entity e) => e?.ReferredToNames?.FirstOrDefault() ?? e?.Name ?? "someone";
        public static IEnumerable<Architect> Area(Architect a) =>
            (a.Room != null ? a.Room.Architects : a.Block?.Architects)?.Where(x => x != null) ?? Enumerable.Empty<Architect>();
        public static bool Near(Architect a, Entity e) => e is Architect t ? t.Room == a.Room && t.Block == a.Block
            : e is Object o && ((a.Room != null ? a.Room.Objects : a.Block?.Objects)?.Contains(o) == true
                || a.MainHeldObject == o || a.OffHeldObject == o || a.Inventory.Contains(o));
        public static bool InParty(Architect a) => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;
        public static void Cooldown(Architect a, double cycles) => a.CooldownCycles += (int)Math.Round(cycles / Math.Max(0.1, a.Speed));
        public static bool Unknown(Architect a, int level, int need)
        {
            if (level >= need)
            {
                return false;
            }
            Say(Loc.S("path_common.you_don_t_know_how_to"), Color.Red);
            return true;
        }
    }

    public static class PathAvoid
    {
        public const int ShiftPercent = 8, ThinPercent = 10;

        public static bool Check(Architect attacker, Architect target, bool physical)
        {
            // P4 illusions (PathIllusions.cs): a strike on an illusion lands and does nothing (revealing it to the striker);
            // an illusion's own strike does nothing. No dice.
            if (attacker != target && PathIllusions.Intercept(attacker, target))
            {
                return true;
            }
            if (target == null || attacker == target || !target.IsAlive || Game1.GameWorld?.rnd == null)
            {
                return false;
            }
            var rnd = Game1.GameWorld.rnd;
            if (target.PathOfIllusionsLevel >= 4 && rnd.Next(100) < ShiftPercent)
            {
                PathUtil.Tell(target, Loc.S("path_common.s_body_shifts_and_the_blow", ("value", Game1.Capitalize(PathUtil.N(target)))), Color.Plum, target, attacker);
                Fx.DiamondFx.Passive("avoidshift", target, attacker);
                return true;
            }
            if (physical && target.PathOfEtherealityLevel >= 2 && rnd.Next(100) < ThinPercent)
            {
                PathUtil.Tell(target, Loc.S("path_common.the_strike_passes_through", ("value", PathUtil.N(target))), Color.MediumPurple, target, attacker);
                Fx.DiamondFx.Passive("avoidthin", target, attacker);
                return true;
            }
            return false;
        }
    }

    public static class TimeFreeze
    {
        static double Now => Game1.GameWorld?.Cycle ?? 0;

        public static bool IsFrozen(Architect a)
        {
            if (a == null || Game1.GameWorld == null)
            {
                return false;
            }
            if (a.Room != null)
            {
                return a.Room.FrozenUntilCycle > Now && a.ID != a.Room.FreezeExemptId;
            }
            var b = a.Block;
            return b != null && b.FrozenUntilCycle > Now && a.ID != b.FreezeExemptId;
        }

        public static bool SceneFrozen(Architect viewer)
        {
            if (viewer == null || Game1.GameWorld == null)
            {
                return false;
            }
            if (viewer.Room != null)
            {
                return viewer.Room.FrozenUntilCycle > Now;
            }
            var b = viewer.Block;
            return b != null && b.FrozenUntilCycle > Now;
        }

        public static void Freeze(Architect by, int cycles)
        {
            if (by.Room != null)
            {
                by.Room.FrozenUntilCycle = Now + cycles;
                by.Room.FreezeExemptId = by.ID;
            }
            else if (by.Block != null)
            {
                by.Block.FrozenUntilCycle = Now + cycles;
                by.Block.FreezeExemptId = by.ID;
            }
        }
    }

    public static class PathTime
    {
        public const int MarkCycles = 120, StallCooldown = 150, StopCycles = 60;   // stop 6 s (was 3 s: playtest 11-29)
        public const int StallBase = 15;   // stall adds 1.5 s + Focus / 10 (was 1 s: playtest 11-29)
        public const decimal MarkCost = 5, RewindCost = 10, StallCost = 8, StopCost = 25;
        static Color TimeColor => new Color(120, 210, 200);

        public static void ClearMark(Architect a) { a.TimeMarkCycle = -1; a.TimeMark = default; a.TimeMarkPartyIds = null; }

        public static void Tick(Architect a)
        {
            if (a.TimeMarkCycle < 0 || PathDaily.Now(a) - a.TimeMarkCycle <= MarkCycles)
            {
                return;
            }
            ClearMark(a);
            if (PathUtil.InParty(a))
            {
                PathUtil.Tell(a, Loc.S("path_common.mark_lapses", ("name", Game1.Capitalize(PathUtil.N(a)))), TimeColor, a);
            }
        }

        public static bool Mark(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfTimeLevel, 4) || !PathCosts.Spend(a, MarkCost))
            {
                return false;
            }
            a.TimeMark = (a.Location, a.District, a.Block, a.Structure, a.Room);
            a.TimeMarkCycle = PathDaily.Now(a);   // the 12 s window runs on the marker's own clock
            var party = Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects;
            a.TimeMarkPartyIds = party != null && party.Contains(a) ? party.Where(x => x.IsAlive).Select(x => x.ID).ToList() : new List<int>();
            PathUtil.Cooldown(a, 5);
            PathUtil.Say(Loc.S("path_common.you_fix_this_moment_in_your"), TimeColor);
            Fx.DiamondFx.Passive("timemark", a);
            return true;
        }

        public static bool Rewind(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfTimeLevel, 4))
            {
                return false;
            }
            if (a.TimeMarkCycle < 0 || a.TimeMark.Item3 == null)
            {
                PathUtil.Say(Loc.S("path_common.you_have_no_mark_to_return"), Color.Yellow);
                return false;
            }
            if (PathDaily.Now(a) - a.TimeMarkCycle > MarkCycles)
            {
                PathUtil.Say(Loc.S("path_common.the_mark_has_faded"), Color.Yellow);
                ClearMark(a);
                return false;
            }
            if ((a.TimeMarkPartyIds?.Any(id => !(Entity.EntityGetOrNull<Architect>(id) is Architect x && x.IsAlive)) == true))
            {
                PathUtil.Say(Loc.S("path_common.the_thread_snaps"), Color.Orange);
                ClearMark(a);
                return false;
            }
            if (a.TimeMark.Item2 != a.District)
            {
                PathUtil.Say(Loc.S("path_common.the_mark_is_too_far_away"), Color.Yellow);
                return false;
            }
            if (PathDaily.Used(a, "rewind"))
            {
                PathUtil.Say(Loc.S("path_common.you_have_already_rewound_once_today"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, RewindCost))
            {
                return false;
            }
            PathDaily.Mark(a, "rewind");
            MoveTo(a, a.TimeMark.Item3, a.TimeMark.Item5);   // position only (ruling): no energy, health or status restore
            ClearMark(a);
            PathUtil.Cooldown(a, 10);
            PathUtil.Tell(a, Loc.S("path_common.time_folds_back_stands_where_the", ("value", PathUtil.N(a))), TimeColor, a);
            Fx.DiamondFx.Passive("rewind", a);
            return true;
        }

        public static void MoveTo(Architect a, Block block, Room room) => Relocation.MoveWithin(a, block, room?.Structure, room);

        public static bool Stall(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfTimeLevel, 6))
            {
                return false;
            }
            if (!(subject is Architect t) || t == a || !t.IsAlive || !PathUtil.Near(a, t))
            {
                PathUtil.Say(Loc.S("path_common.there_s_no_one_like_that"), Color.Yellow);
                return false;
            }
            if (!PathDaily.Ready(a, "stall", StallCooldown))
            {
                PathUtil.Say(Loc.S("path_common.time_won_t_bend_for_you", ("value", string.Format("{0:0}", PathDaily.Left(a, "stall", StallCooldown) / 10))), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, StallCost))
            {
                return false;
            }
            PathDaily.Mark(a, "stall");
            t.CooldownCycles += StallBase + Math.Max(0, a.Focus);
            if (!PathUtil.InParty(t))
            {
                t.ChangeOpinion(a, -75, "shock");
            }
            PathUtil.Cooldown(a, 10);
            PathUtil.Tell(a, Loc.S("path_common.s_moment_stretches_they_slow", ("value", Game1.Capitalize(PathUtil.N(t)))), TimeColor, t);
            Fx.DiamondFx.Passive("stall", a, t);
            return true;
        }

        public static bool Stop(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfTimeLevel, 8))
            {
                return false;
            }
            if (PathDaily.Used(a, "stop"))
            {
                PathUtil.Say(Loc.S("path_common.you_have_already_stopped_time_once"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, StopCost))
            {
                return false;
            }
            PathDaily.Mark(a, "stop");
            TimeFreeze.Freeze(a, StopCycles);
            PathUtil.Cooldown(a, 3);
            PathUtil.Tell(a, Loc.S("path_common.time_stops_everything_but_holds_perfectly", ("value", PathUtil.N(a))), TimeColor, a);
            Fx.DiamondFx.Passive("timestop", a);
            return true;
        }
    }

    public static class PathStorms
    {
        public const decimal ThunderCharge = 25, ThunderCost = 15, ChannelMinCharge = 20, ChannelCost = 12, StormformCost = 30;
        public const int StormformLength = 150;
        public const double IdleRegenPerCycle = 0.05;
        static Color StormColor => new Color(170, 210, 255);

        public static decimal MaxCharge(Architect a) => a.PathOfStormsLevel >= 6 ? 150 : 100;

        static bool Hostile(Architect caller, Architect x) => x.GetOpinion(caller) < -50 || x.TargetArchitect == caller;

        public static void Tick(Architect a)
        {
            if (a.PathOfStormsLevel < 1)
            {
                return;
            }
            bool second = ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0;
            decimal max = MaxCharge(a);
            if (a.StormformCycles > 0)
            {
                a.OnGround = false;   // stormform: immune to prone
                a.StormformCycles--;
                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 20 == 0)
                {
                    var foes = PathUtil.Area(a).Where(x => x != a && x.IsAlive && Hostile(a, x)).OrderBy(x => x.ID).ToList();
                    if (foes.Count > 0)
                    {
                        Strike(a, foes[Game1.GameWorld.rnd.Next(foes.Count)], true);
                    }
                }
                if (a.StormformCycles == 0)
                {
                    a.StormCharge = 0;
                    a.Energy = Math.Max(1, a.Energy - a.MaxEnergy * 0.2m);
                    PathUtil.Tell(a, Loc.S("path_common.s_storm_gutters_out_leaving_them", ("value", Game1.Capitalize(PathUtil.N(a)))), StormColor, a);
                }
                else if (second)
                {
                    a.StormCharge = Math.Min(max, a.StormCharge + Gain(a)); // no overflow while in stormform
                }
                return;
            }
            // resting to heal
            if (a.HealTryCycles > 0)
            {
                if (second)
                {
                    a.StormCharge = Math.Max(0, a.StormCharge - 2);
                }
                return;
            }
            if (second)
            {
                a.StormCharge = Math.Min(max, a.StormCharge + Gain(a));
            }
            if (a.StormCharge >= max)
            {
                Discharge(a);
            }
        }

        static decimal Gain(Architect a) => (a.CombatCycles > 0 ? 3m : 1m) * (a.PathOfStormsLevel >= 6 ? 1.5m : 1m);

        // CalculateAttackCore: a storms target that takes a hit gains charge
        public static void OnHit(Architect a)
        {
            if (a == null || a.PathOfStormsLevel < 1 || !a.IsAlive)
            {
                return;
            }
            a.StormCharge = Math.Min(MaxCharge(a), a.StormCharge + 5);
        }

        public static void Discharge(Architect a)
        {
            var rnd = Game1.GameWorld.rnd;
            var people = PathUtil.Area(a).Where(x => x != a && x.IsAlive).OrderBy(x => x.ID).ToList();
            int n = a.PathOfStormsLevel >= 6 ? 2 : 1;
            var hit = new List<Architect>();
            for (int i = 0; i < n && people.Count > 0; i++)
            {
                int total = people.Sum(x => Hostile(a, x) ? 3 : 1), roll = rnd.Next(total);
                Architect pick = people[people.Count - 1];
                foreach (var x in people)
                {
                    roll -= Hostile(a, x) ? 3 : 1;
                    if (roll < 0)
                    {
                        pick = x;
                        break;
                    }
                }
                people.Remove(pick); hit.Add(pick);
            }
            PathUtil.Tell(a, Loc.S("path_common.s_storm_charge_breaks_loose", ("value", Game1.Capitalize(PathUtil.N(a)))), StormColor, a);
            if (hit.Count == 0)
            {
                Fx.DiamondFx.Passive("stormdischarge", a);
            }
            foreach (var t in hit) Strike(a, t, false);

            // the storm bites its caller too
            decimal self = 4 + a.PathOfStormsLevel;
            if (a.CombatCycles == 0)
            {
                self = Math.Min(self, (decimal)(Math.Max(0, PathDaily.Now(a) - a.LastStormDischargeCycle) * IdleRegenPerCycle * 0.5));
            }
            if (self > 0)
            {
                a.Energy -= self;
                a.MostRecentHPLossReason = Loc.En("path_common.storm_discharge");
            }
            a.StormCharge = 0;
            a.LastStormDischargeCycle = PathDaily.Now(a);
        }

        static void Strike(Architect a, Architect t, bool fromStormform)
        {
            Fx.DiamondFx.Passive(fromStormform ? "stormarc" : "stormdischarge", a, t);
            if (PathAvoid.Check(a, t, false))
            {
                return;
            }
            decimal dmg = 10 + a.Strength;
            if (a.PathOfStormsLevel >= 6)
            {
                dmg *= 1.25m; // Overcharge strikes harder
            }
            t.Energy -= dmg;
            t.MostRecentHPLossReason = "lightning";
            CombatBrain.NoteDamage(a, t, (double)dmg);   // P1: threat memory
            if (t.StormformCycles == 0)
            {
                t.UnconsciousCycles = Math.Max(t.UnconsciousCycles, 15); // stunned (stormform is immune)
            }
            if (fromStormform && !PathUtil.InParty(t))
            {
                t.ChangeOpinion(a, -75, "shock");
            }
            PathUtil.Tell(a, Loc.S("path_common.lightning_arcs_into", ("value", PathUtil.N(t))), StormColor, t);
        }

        public static bool Thunderstrike(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfStormsLevel, 2))
            {
                return false;
            }
            if (!(subject is Architect t) || t == a || !t.IsAlive || !PathUtil.Near(a, t))
            {
                PathUtil.Say(Loc.S("path_common.you_couldn_t_find_an_architect"), Color.Yellow);
                return false;
            }
            if (a.StormCharge < ThunderCharge)
            {
                PathUtil.Say(Loc.S("path_common.your_storm_charge_is_too_low", ("storm_charge", string.Format("{0:0}", a.StormCharge)), ("thunder_charge", string.Format("{0:0}", ThunderCharge))), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, ThunderCost))
            {
                return false;
            }
            a.StormCharge -= ThunderCharge;
            a.RuinInvisibility();
            PathUtil.Cooldown(a, 15);
            PathUtil.Say(Loc.S("path_common.you_call_the_storm_down"), StormColor);
            Fx.DiamondFx.Passive("thunderstrike", a, t);
            t.CombatCycles = Math.Max(t.CombatCycles, 100);
            if (!PathUtil.InParty(t))
            {
                t.ChangeOpinion(a, -1900, "shock");
            }
            if (PathAvoid.Check(a, t, false))
            {
                return true;
            }
            if (PathVoid.TryEat(t, "ability", "thunderstrike", a, null))
            {
                return true;
            }
            Strike(a, t);
            return true;
        }

        public static void Strike(Architect a, Architect t)
        {
            decimal dmg = 12 + a.Strength * 1.5m;
            if (a.PathOfStormsLevel >= 6)
            {
                dmg *= 1.25m;
            }
            if (a.SoulburnCycles > 0)
            {
                dmg *= 1.1m;
            }
            t.Energy -= dmg;
            t.MostRecentHPLossReason = "lightning";
            CombatBrain.NoteDamage(a, t, (double)dmg);   // P1: threat memory
            PathUtil.Tell(a, Loc.S("path_common.lightning_strikes", ("value", PathUtil.N(t))), StormColor, t);
            OnHit(t);
        }

        public static bool Channel(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfStormsLevel, 4))
            {
                return false;
            }
            if (subject == a)
            {
                PathUtil.Say(Loc.S("path_common.you_can_t_channel_the_storm"), Color.Yellow);
                return false;
            }
            if (subject == null || !PathUtil.Near(a, subject) || (subject is Architect dead && !dead.IsAlive))
            {
                PathUtil.Say(Loc.S("path_common.there_s_nothing_like_that_nearby"), Color.Yellow);
                return false;
            }
            if (a.StormCharge < ChannelMinCharge)
            {
                PathUtil.Say(Loc.S("path_common.your_storm_charge_is_too_low_2", ("storm_charge", string.Format("{0:0}", a.StormCharge)), ("channel_min_charge", string.Format("{0:0}", ChannelMinCharge))), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, ChannelCost))
            {
                return false;
            }
            decimal charge = a.StormCharge;
            a.StormCharge = 0;
            PathUtil.Cooldown(a, 15);
            Fx.DiamondFx.Passive("channel", a, subject);
            if (subject is Architect t)
            {
                decimal heal = Math.Min(charge * 0.6m, Math.Max(0, t.MaxEnergy - t.Energy));
                t.Energy += heal;
                PathUtil.Tell(a, Loc.S("path_common.pours_the_storm_into_restoring_energy", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(t)), ("heal", string.Format("{0:0}", heal))), StormColor, a, t);
            }
            else if (subject is Object o)
            {
                o.FireSeconds += 3 + (int)(charge / 20);
                PathUtil.Tell(a, Loc.S("path_common.lightning_pours_into_and_sets_it", ("value", PathUtil.N(o))), StormColor, o);
            }
            return true;
        }

        public static bool Stormform(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfStormsLevel, 8))
            {
                return false;
            }
            if (a.StormformCycles > 0)
            {
                PathUtil.Say(Loc.S("path_common.you_are_already_the_storm"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, StormformCost))
            {
                return false;
            }
            a.StormformCycles = StormformLength;
            a.OnGround = false;
            PathUtil.Cooldown(a, 5);
            PathUtil.Tell(a, Loc.S("path_common.becomes_the_storm", ("value", Game1.Capitalize(PathUtil.N(a)))), StormColor, a);
            Fx.DiamondFx.Passive("stormform", a);
            return true;
        }
    }

    // Path of Soul (LVL 2/4/8): Inner light, harvest + soulburn, phylactery
    public static class PathSoul
    {
        public const int MaxSouls = 3, SoulburnLength = 80;
        public const int SustainDrainEvery = 2;
        public const decimal SoulburnCost = 5, PhylacteryCost = 20;
        static Color SoulColor => new Color(110, 230, 240);

        // per architect, per cycle (alive)
        public static void Tick(Architect a)
        {
            if (a.PathOfSoulLevel >= 2 && !a.ReceivedSoulStatIncrease)
            {
                a.ReceivedSoulStatIncrease = true;
                a.Focus++; a.Creativity++; a.Charisma++;
                a.NoteLevelStat("FOC"); a.NoteLevelStat("CRE"); a.NoteLevelStat("CHA");
                PathUtil.Tell(a, Loc.S("path_common.s_inner_light_kindles_1_focus", ("name", a.Name)), SoulColor, a);
                Fx.DiamondFx.Passive("innerlight", a);
            }
            if (a.SoulburnCycles > 0)
            {
                a.SoulburnCycles--;
            }
            // at 0 energy or below the phylactery holds the soul
            if (a.PhylacterySustaining && a.PhylacteryId != 0 && Phylactery(a) is Object held && held.Integrity > 0)
            {
                if (a.Energy > 0)
                {
                    a.PhylacterySustaining = false;
                    PathUtil.Tell(a, Loc.S("path_common.phylactery_released", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(held))), SoulColor, a, held);
                }
                else if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % SustainDrainEvery == 0)
                {
                    held.Integrity--;
                }
            }
            if (a.PhylacteryId != 0 && Phylactery(a) is Object o && o.Integrity <= 0)
            {
                // the phylactery broke while you lived: your soul goes with it
                BreakBond(a, o);
                PathUtil.Tell(a, Loc.S("path_common.s_phylactery_breaks_and_their_soul", ("value", Game1.Capitalize(PathUtil.N(a)))), Color.DarkRed, a);
                Fx.DiamondFx.Passive("phylacterybreak", a, o);
                a.DeathCause = Loc.En("path_common.soul_lost_with_a_broken_phylactery");
                a.Energy = Math.Min(a.Energy, 0) - 999;
            }
        }

        public static Object Phylactery(Architect a)
        {
            if (a.PhylacteryId == 0)
            {
                return null;
            }
            if (a.PhylacteryObject == null || a.PhylacteryObject.ID != a.PhylacteryId)
            {
                a.PhylacteryObject = Entity.EntityGetOrNull<Object>(a.PhylacteryId);
            }
            return a.PhylacteryObject;
        }

        internal static void BreakBond(Architect a, Object o)
        {
            if (o != null && o.PhylacteryOf == a.ID)
            {
                o.PhylacteryOf = 0;
            }
            a.PhylacteryId = 0; a.PhylacteryObject = null;
        }

        public static void Harvest(Architect dead)
        {
            foreach (var a in PathUtil.Area(dead).ToList())
            {
                if (a == dead || !a.IsAlive || a.PathOfSoulLevel < 4 || a.HarvestedSouls >= MaxSouls)
                {
                    continue;
                }
                a.HarvestedSouls = Math.Min(MaxSouls, a.HarvestedSouls + 1);
                PathUtil.Tell(a, Loc.S("path_common.harvests_a_soul", ("name", a.Name), ("harvested_souls", a.HarvestedSouls), ("max_souls", MaxSouls)), SoulColor, a);
                Fx.DiamondFx.Passive("soulharvest", a, dead);
            }
        }

        public static bool Soulburn(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfSoulLevel, 4))
            {
                return false;
            }
            if (a.HarvestedSouls <= 0)
            {
                PathUtil.Say(Loc.S("path_common.you_hold_no_souls_to_burn"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, SoulburnCost))
            {
                return false;
            }
            a.HarvestedSouls--;
            a.SoulburnCycles = SoulburnLength;
            PathUtil.Cooldown(a, 5);
            PathUtil.Tell(a, Loc.S("path_common.burns_a_soul_and_surges_with", ("value", Game1.Capitalize(PathUtil.N(a)))), SoulColor, a);
            Fx.DiamondFx.Passive("soulburn", a);
            return true;
        }

        public static bool Bind(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfSoulLevel, 8))
            {
                return false;
            }
            if (!(subject is Object o) || o.IsBodyPart || (a.MainHeldObject != o && a.OffHeldObject != o && !a.Inventory.Contains(o)))
            {
                PathUtil.Say(Loc.S("path_common.you_must_be_carrying_the_object"), Color.Yellow);
                return false;
            }
            var current = Phylactery(a);
            if (current == o)
            {
                PathUtil.Say(Loc.S("path_common.your_soul_is_already_bound_to", ("value", PathUtil.N(o))), Color.Yellow);
                return false;
            }
            if (current != null && current.Integrity > 0)
            {
                PathUtil.Say(Loc.S("path_common.your_soul_is_already_bound_to", ("value", PathUtil.N(current))), Color.Yellow);
                return false;
            }
            if (a.PhylacteryMade)
            {
                PathUtil.Say(Loc.S("path_common.only_one_phylactery"), Color.Yellow);
                return false;
            } // one, for eternity
            if (o.PhylacteryOf != 0)
            {
                PathUtil.Say(Loc.S("path_common.already_holds_a_soul", ("value", Game1.Capitalize(PathUtil.N(o)))), Color.Yellow);
                return false;
            }
            if (o.Integrity <= 0)
            {
                PathUtil.Say(Loc.S("path_common.is_too_broken_to_hold_a", ("value", Game1.Capitalize(PathUtil.N(o)))), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, PhylacteryCost))
            {
                return false;
            }
            BreakBond(a, current);
            o.PhylacteryOf = a.ID;
            a.PhylacteryId = o.ID; a.PhylacteryObject = o;
            a.PhylacteryMade = true;
            PathUtil.Cooldown(a, 20);
            PathUtil.Tell(a, Loc.S("path_common.binds_their_soul_to_it_will", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(o))), SoulColor, a, o);
            Fx.DiamondFx.Passive("phylactery", a, o);
            return true;
        }

        public static bool Sustains(Architect a)
        {
            if (a.PhylacteryId == 0)
            {
                return false;
            }
            var o = Phylactery(a);
            bool inWorld = o != null && Entity.EntityGetOrNull<Object>(o.ID) == o && o.Integrity > 0 && o.PhylacteryOf == a.ID;
            if (!inWorld)
            {
                BreakBond(a, o);
                return false;
            }
            a.Energy = Math.Max(a.Energy, -a.MaxEnergy);
            if (!a.PhylacterySustaining)
            {
                a.PhylacterySustaining = true;
                PathUtil.Tell(a, Loc.S("path_common.phylactery_sustains", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(o))), SoulColor, a, o);
                Fx.DiamondFx.Passive("phylacteryrevive", a, o);
            }
            return true;
        }

        static bool Holds(Architect a, Object o) => a != null && (a.MainHeldObject == o || a.OffHeldObject == o || a.Inventory.Contains(o)
            || a.VoidItems?.Contains(o) == true || a.Inventory.Any(c => c != null && c.ContainedObjects?.Contains(o) == true) || a.CarryingEntity == o);

        // A party member's phylactery left lying in the district
        public static Object LeftBehind(Architect leaving)
        {
            var d = leaving?.District;
            if (d == null || Game1.GameWorld == null)
            {
                return null;
            }
            var party = Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects;
            var group = party != null && party.Contains(leaving) ? party.Where(x => x != null).ToList() : new List<Architect> { leaving };
            foreach (var a in group)
            {
                var o = Phylactery(a);
                if (o == null || o.Integrity <= 0 || o.PhylacteryOf != a.ID || Entity.EntityGetOrNull<Object>(o.ID) != o)
                {
                    continue;
                }
                if (group.Any(g => Holds(g, o)))
                {
                    continue;
                }
                if (WhereIs(o, d))
                {
                    return o;
                }
            }
            return null;
        }

        // whether
        static bool WhereIs(Object o, District d)
        {
            if ((o.Room?.Structure?.Block?.District ?? o.Block?.District) == d)
            {
                return true;
            }
            bool In(IEnumerable<Object> objs) => objs != null && objs.Any(c => c != null && (c == o || c.ContainedObjects?.Contains(o) == true));
            foreach (var b in d.DistrictMap)
            {
                if (b == null)
                {
                    continue;
                }
                if (In(b.Objects))
                {
                    return true;
                }
                if (b.Structures != null)
                {
                    foreach (var st in b.Structures)
                    {
                        foreach (var r in st.Rooms)
                        {
                            if (In(r.Objects))
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            return d.DistrictArchitects.Any(x => x != null && Holds(x, o)) || Game1.LoadedArchitects.Any(x => x != null && x.District == d && Holds(x, o));
        }

        public static bool BlockLeaving(Architect leaving)
        {
            var o = LeftBehind(leaving);
            if (o == null)
            {
                return false;
            }
            leaving.AnnounceToParty(Loc.S("path_common.forgetting_something", ("value", PathUtil.N(o))), Color.Orange, new EntityList<Entity>() { o });
            return true;
        }
    }
}
