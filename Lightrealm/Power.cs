using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    /// <summary>
    /// How strong a person, a group or a settlement is when a world action is contested.
    ///
    /// It is modelled loosely on what wins fights in the combat system: a body (strength, agility, endurance,
    /// focus), a weapon, armour, and experience (level). A settlement's strength is the people who would actually
    /// fight for it: the named residents, the guardians, and the share of commoners who take up arms (more of them
    /// in a camp, where everyone fights; a real garrison in a fort), multiplied by its walls and the land around it.
    ///
    /// Both sides are measured on the same scale, so an action is decided by the ratio between them (see
    /// <see cref="Resolve"/>): one assassin against one guard and an army against a city use the same rule.
    /// </summary>
    public static class Power
    {
        static World W => Game1.GameWorld;

        /// <summary>A force: its total strength plus a head count for the reports.</summary>
        public class Force
        {
            public double Strength;
            public int People;        // named people taking part
            public int Armed;
            public int Armored;
            public int Militia;       // commoners / soldiers
            public bool CalamityPresent;
            public readonly List<Architect> Named = new List<Architect>();
            public override string ToString() => $"{Strength:0.#} ({People} named, {Armed} armed, {Armored} armoured, {Militia} militia{(CalamityPresent ? ", calamity" : "")})";
        }

        // ------------------------------------------------------------------ individuals

        public static int Tough(Object o) => o?.Materials != null && o.Materials.Count > 0 && o.Materials[0] != null ? o.Materials[0].Toughness : 0;

        public static Object BestWeapon(Architect a)
        {
            Object best = null;
            void Consider(Object o) { if (o != null && o.IsWeapon && (best == null || Tough(o) > Tough(best))) best = o; }
            Consider(a.MainHeldObject);
            Consider(a.OffHeldObject);
            if (a.Inventory != null) foreach (var o in a.Inventory) Consider(o);
            return best;
        }

        /// <summary>1 (nothing worth the name) to 2 (a full suit of hard armour).</summary>
        public static double ArmorFactor(Architect a)
        {
            int sum = 0;
            if (a.Clothing != null) foreach (var o in a.Clothing) sum += Tough(o);
            return 1 + Math.Min(sum / 40.0, 1.0);
        }

        public static bool IsArmored(Architect a) => ArmorFactor(a) >= 1.5;

        static bool Fighting(Architect a) => a != null && a.IsAlive && !a.Bound;

        /// <summary>
        /// Open-fight strength of one person. An average unarmed resident is about 2; the same person with a
        /// decent weapon and armour about 7; a level-10 calamity in its own gear well over 100.
        /// </summary>
        public static double Fighter(Architect a)
        {
            if (!Fighting(a)) return 0;
            double body = (a.Strength + a.Agility + a.Endurance + a.Focus) / 4.0;
            double v = 1 + body * 0.5;
            var w = BestWeapon(a);
            v *= w == null ? 0.6 : 1 + Tough(w) / 12.0;
            v *= ArmorFactor(a);
            v *= 1 + Math.Max(0, a.Level) * 0.3;
            if (a.Expertise) v *= 1.4;
            if (a.IsColossal) v *= 4;
            return v;
        }

        /// <summary>Strength at sneaking, persuading and slipping away: dexterity, charisma, creativity.</summary>
        public static double Operative(Architect a)
        {
            if (!Fighting(a)) return 0;
            double skill = (a.Dexterity + a.Charisma + a.Creativity) / 3.0;
            double v = 1 + skill * 0.7;
            var w = BestWeapon(a);
            if (w != null) v *= 1 + Tough(w) / 30.0;   // a blade helps, a little
            v *= 1 + Math.Max(0, a.Level) * 0.3;
            if (a.Expertise) v *= 1.4;
            if (a.IsColossal) v *= 0.5;                 // hard to hide a serpent
            return v;
        }

        /// <summary>How alert one resident is to intruders (focus and dexterity).</summary>
        static double Watcher(Architect a) => Fighting(a) ? 0.05 + (a.Focus + a.Dexterity) / 100.0 + Math.Max(0, a.Level) * 0.02 : 0;

        // ------------------------------------------------------------------ attackers

        /// <summary>The living, free members of an initiator; with <paramref name="presentOnly"/>, only those at the location.</summary>
        public static List<Architect> Members(Entity initiator, Location l, bool presentOnly)
        {
            IEnumerable<Architect> src = initiator is Group g ? g.Architects : initiator is Architect a ? new[] { a } : Enumerable.Empty<Architect>();
            return src.Where(m => Fighting(m) && (!presentOnly || l == null || m.Location == l)).Distinct().ToList();
        }

        /// <summary>
        /// Open-fight strength of a group: everyone's fighting strength added up (numbers matter in a brawl), with
        /// a small bonus for a charismatic leader. A civilization's division adds its rank-and-file soldiers.
        /// </summary>
        public static Force Attack(Entity initiator, Location l, bool presentOnly)
        {
            var f = new Force();
            foreach (var m in Members(initiator, l, presentOnly))
            {
                f.Strength += Fighter(m);
                f.Named.Add(m);
                if (BestWeapon(m) != null) f.Armed++;
                if (IsArmored(m)) f.Armored++;
            }
            f.People = f.Named.Count;
            if (initiator is Division dv && dv.OtherSoldiers > 0)
            {
                f.Militia = dv.OtherSoldiers;
                f.Strength += dv.OtherSoldiers * 2.5;   // drilled and equipped, but nameless
            }
            if (initiator is Group grp && grp.Leader != null && f.People >= 3)
                f.Strength *= 1 + Math.Min(grp.Leader.Charisma, 10) * 0.02;
            if (initiator is Group && initiator.Expertise) f.Strength *= 1.25;
            return f;
        }

        /// <summary>
        /// Stealth strength of a group: the best operative carries the job, the next three help a little, and every extra
        /// body past four makes the group easier to notice.
        /// </summary>
        public static Force Stealth(Entity initiator, Location l, bool presentOnly)
        {
            var f = new Force();
            var ms = Members(initiator, l, presentOnly);
            var ops = ms.Select(Operative).OrderByDescending(v => v).ToList();
            if (ops.Count > 0)
            {
                f.Strength = ops[0] + 0.2 * ops.Skip(1).Take(3).Sum();
                f.Strength /= 1 + 0.08 * Math.Max(0, ops.Count - 4);
            }
            f.Named.AddRange(ms);
            f.People = ms.Count;
            if (initiator is Group && initiator.Expertise) f.Strength *= 1.25;
            return f;
        }

        // ------------------------------------------------------------------ settlements

        /// <summary>The land's own advantage to defenders.</summary>
        public static double Terrain(Region r) => r?.Biome switch
        {
            "snowpeak" => 1.4,
            "mountain" => 1.35,
            "forest" => 1.2,
            "taiga" => 1.15,
            "lightforest" => 1.1,
            "ethereal" => 1.1,
            "tundra" => 1.05,
            "desert" => 1.0,
            "plains" => 1.0,
            _ => 1.0,
        };

        /// <summary>Walls, towers and the layout of the place.</summary>
        public static double Fortification(Location l)
        {
            double f = l.Type switch
            {
                "stronghold" => 1.7,
                "fortress" => 1.6,
                "keep" or "sanctum" or "fort" or "bastion" => 1.5,
                "tower" or "monument" or "spire" => 1.4,
                "city" => 1.3,
                "outpost" => 1.3,
                "monastery" or "hoard" => 1.2,
                "town" or "cove" or "preserve" => 1.15,
                "commune" => 1.1,
                "village" => 1.0,
                "camp" => 0.9,
                _ => 1.1,
            };
            int towers = l.AllStructures.Count(s => s.Type == "watchtower" && !s.Burned);
            return f + 0.05 * Math.Min(towers, 4);
        }

        /// <summary>The share of commoners who take up arms when the place is attacked.</summary>
        public static double Mobilization(Location l) => l.Type switch
        {
            "fort" or "bastion" or "outpost" => 0.30,   // a garrison
            "camp" => 0.15,                             // everyone fights
            "village" => 0.10,
            "town" => 0.08,
            "city" => 0.06,
            _ => 0.10,
        };

        /// <summary>How well armed the militia is: a forge means real weapons, a capital means a standing guard.</summary>
        public static double MilitiaQuality(Location l)
        {
            double q = 1.3;
            if (l.AllStructures.Any(s => s.Type == "forge" && !s.Burned)) q = 1.6;
            if (l.IsCapitol) q *= 1.2;
            return q;
        }

        /// <summary>Security against intruders: some places are simply guarded better.</summary>
        static double Security(Location l) => l.Type switch
        {
            "sanctum" => 1.6,
            "stronghold" or "fortress" or "keep" or "tower" or "monument" or "spire" => 1.4,
            "fort" or "bastion" or "outpost" => 1.3,
            "city" => 1.2,
            "town" => 1.1,
            _ => 1.0,
        };

        /// <summary>A calamity at its own seat is home and defends it (they rarely leave their lairs).</summary>
        static IEnumerable<Architect> CalamitiesAtSeat(Location l)
        {
            if (l.Government is Architect ga && ga.IsCalamity && Fighting(ga) && (ga.HomeLocation == l || ga.Location == l)) yield return ga;
            if (W?.Calamity != null)
                foreach (var c in W.Calamity)
                    if (c != null && c != l.Government && c.IsCalamity && Fighting(c) && c.HomeLocation == l) yield return c;
        }

        /// <summary>
        /// The defence a settlement musters.
        ///   battle   - the whole place rallies (a takeover, an army at the gates);
        ///   raid     - the struck district fights, the rest of the place partly comes to help;
        ///   personal - one target, with their companions and whoever is nearby.
        /// <paramref name="militiaLoyalty"/> scales the commoners (a conquered town defends its new rulers half-heartedly).
        /// </summary>
        public static Force Defense(Location l, District d, ICollection<Architect> exclude, string mode, Architect target = null, double militiaLoyalty = 1.0)
        {
            var f = new Force();
            if (l == null) return f;
            exclude ??= Array.Empty<Architect>();
            double others = mode == "battle" ? 0.8 : mode == "raid" ? 0.35 : 0.1;

            var counted = new HashSet<Architect>();
            void AddNamed(Architect a, double weight)
            {
                if (!Fighting(a) || weight <= 0 || exclude.Contains(a) || !counted.Add(a)) return;
                f.Strength += Fighter(a) * weight;
                if (weight >= 0.5)
                {
                    f.Named.Add(a);
                    if (BestWeapon(a) != null) f.Armed++;
                    if (IsArmored(a)) f.Armored++;
                }
            }

            if (mode == "personal" && target != null)
            {
                AddNamed(target, 1);
                if (target.Group != null)
                    foreach (var c in target.Group.Architects) if (c.Location == target.Location) AddNamed(c, 1);
                var near = target.District ?? d;
                if (near != null) foreach (var a in near.DistrictArchitects) AddNamed(a, 0.25);
            }
            else
            {
                foreach (var dd in l.Districts)
                    foreach (var a in dd.DistrictArchitects)
                        AddNamed(a, dd == d || d == null ? 1 : others);
            }

            foreach (var c in CalamitiesAtSeat(l))
            {
                // Home ground: its lair is built around it (traps, servants, the layout), so it fights twice as hard there.
                if (!counted.Contains(c) && !exclude.Contains(c)) { AddNamed(c, mode == "personal" ? 1 : 2); }
                f.CalamityPresent = true;
            }

            if (mode != "personal")
            {
                f.Strength += l.GuardiansInNetwork * 8 * (mode == "battle" ? 1 : 0.5);

                double rate = Mobilization(l) * militiaLoyalty;
                double militia = 0;
                foreach (var dd in l.Districts)
                    militia += dd.UnplacedPopulation * rate * (dd == d || d == null ? 1 : others);
                f.Militia = (int)Math.Round(militia);
                f.Strength += militia * MilitiaQuality(l);

                // Walls and terrain help a defended town; a raid on one quarter only partly meets them.
                double walls = Fortification(l) * Terrain(l.Region);
                f.Strength *= mode == "battle" ? walls : Math.Sqrt(walls);
            }
            else
            {
                f.Strength += 0.5 * Math.Sqrt(Math.Max(0, d?.UnplacedPopulation ?? 0)) * 0.2;   // passers-by who shout for the guard
            }

            f.People = f.Named.Count;
            return f;
        }

        /// <summary>
        /// Vigilance against stealth: how many eyes there are (commoners count, by the square root), how alert the
        /// named residents are, and how well the place is guarded.
        /// </summary>
        public static Force Vigilance(Location l, District d, ICollection<Architect> exclude, Architect target = null)
        {
            var f = new Force();
            if (l == null) return f;
            exclude ??= Array.Empty<Architect>();
            int pop = l.Districts.Sum(x => x.UnplacedPopulation);
            double v = 1 + Math.Sqrt(Math.Max(0, pop)) * 0.1;
            foreach (var dd in l.Districts)
                foreach (var a in dd.DistrictArchitects)
                    if (!exclude.Contains(a)) v += Watcher(a) * (dd == d || d == null ? 1 : 0.3);
            v += l.GuardiansInNetwork * 3;
            if (target != null && Fighting(target)) v += Operative(target) * 0.5 + (target.Group?.Architects.Count(c => c != target && c.Location == target.Location) ?? 0) * 0.5;
            foreach (var c in CalamitiesAtSeat(l)) { v += Operative(c); f.CalamityPresent = true; }
            f.Strength = v * Security(l);
            f.Militia = pop;
            return f;
        }

        // ------------------------------------------------------------------ outcome

        /// <summary>
        /// Decides a contest by the ratio of the two sides plus luck (a normal spread of 0.4 on the log scale):
        /// even sides win half the time; twice the strength wins almost always; half almost never.
        /// Returns MaV / MiV / MiD / MaD and the margin (log ratio + luck).
        /// </summary>
        public static string Resolve(double attack, double defense, out double margin)
        {
            double luck = Gaussian() * 0.4;
            margin = Math.Log((attack + 0.5) / (defense + 0.5)) + luck;
            return margin > 0.45 ? "MaV" : margin > 0 ? "MiV" : margin > -0.45 ? "MiD" : "MaD";
        }

        /// <summary>The chance the attacker wins (MiV or better), without rolling: for the UI.</summary>
        public static double WinChance(double attack, double defense)
        {
            double m = Math.Log((attack + 0.5) / (defense + 0.5));
            return Phi(m / 0.4);
        }

        public static string OddsLabel(double p) => p >= 0.9 ? "certain" : p >= 0.7 ? "favoured" : p >= 0.45 ? "even" : p >= 0.2 ? "risky" : p >= 0.05 ? "desperate" : "hopeless";

        static double Gaussian()
        {
            double u1 = 1.0 - W.rnd.NextDouble(), u2 = W.rnd.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }

        static double Phi(double x)
        {
            // Abramowitz-Stegun approximation of the normal CDF.
            double t = 1 / (1 + 0.2316419 * Math.Abs(x));
            double d = 0.3989423 * Math.Exp(-x * x / 2);
            double p = d * t * (0.3193815 + t * (-0.3565638 + t * (1.781478 + t * (-1.821256 + t * 1.330274))));
            return x > 0 ? 1 - p : p;
        }
    }
}
