using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public enum ThreatTier { Unknown = -1, Easy = 0, Even = 1, Risky = 2, Deadly = 3, Beyond = 4 }

    [Serializable]
    public class ThreatNote
    {
        public double HostilePower;
        public int Hostiles, Strongest, Guardians, Animals;
        public ulong Cycle;
        public bool Visited;
    }

    public static class Threat
    {
        // tuning (calibrated, see the summary)
        // 2026-12-05 calibration
        // returns (best weights 1.0; it would go higher), so a group's power is its plain sum. Offset 1 fits Easy..Risky;
        // Deadly lands near 11% wins against the 15-35% target with any constants
        public static double LevelOffset = 1.0;
        public static double SecondWeight = 1.0, RestWeight = 1.0;
        public static double PathPerLevel = 0.03;
        public static double WeaponMax = 0.15, ArmorMax = 0.15;
        public static readonly double[] TierBounds = { 0.6, 1.0, 1.5, 2.5 };
        public const int GuardianLevel = 5, AnimalLevel = 2;

        // power
        public static double PathLevels(Architect a) => a == null ? 0 : Math.Max(PathScreen.Paths.Sum(p => p.Get(a)), EnemyPaths.For(a).Level);

        public static double GearBonus(Architect a)
        {
            if (a == null)
            {
                return 0;
            }
            double w = 0;
            foreach (var o in new[] { a.MainHeldObject, a.OffHeldObject })
                if (o != null && o.IsWeapon && !o.IsBodyPart)
                {
                    w = Math.Max(w, WeaponMax * (0.35 + 0.65 * Math.Min(1.0, Tough(o) / 16.0)));
                }
            double cover = 0;
            if (a.Clothing != null)
            {
                foreach (var c in a.Clothing)
                    if (c?.CoverageValues != null)
                    {
                        cover += c.CoverageValues.Sum(v => v.Item2) * Tough(c);
                    }
            }
            return w + ArmorMax * Math.Min(1.0, cover / 1800.0);
        }
        static double Tough(Object o) => o?.Materials == null || o.Materials.Count == 0 ? 0 : o.Materials.Max(m => m?.Toughness ?? 0);

        public static double PowerOf(int level, double gear = 0, double path = 0) => (Math.Max(0, level) + LevelOffset) * (1 + gear + path);
        public static double Power(Architect a) => a == null ? 0 : PowerOf(a.Level, GearBonus(a), PathPerLevel * PathLevels(a));

        // Strongest + SecondWeight x second + RestWeight x each after
        public static double GroupPower(IEnumerable<double> powers)
        {
            double sum = 0; int i = 0;
            foreach (var p in powers.OrderByDescending(x => x))
                sum += p * (i++ == 0 ? 1 : i == 2 ? SecondWeight : RestWeight);
            return sum;
        }

        static EntityList<Architect> PartyMembers => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
        public static double PartyPower()
        {
            var party = PartyMembers;
            return party == null ? 0 : GroupPower(party.Where(a => a != null && a.IsAlive).Select(Power));
        }

        public static ThreatTier TierOf(double ratio)
        {
            for (int i = 0; i < TierBounds.Length; i++)
            {
                if (ratio < TierBounds[i])
                {
                    return (ThreatTier)i;
                }
            }
            return ThreatTier.Beyond;
        }
        static ThreatTier TierFor(double hostile) { double p = PartyPower(); return p <= 0 ? ThreatTier.Unknown : TierOf(hostile / p); }

        // a place, as it is now
        public static List<Architect> Hostiles(Location l)
        {
            var list = new List<Architect>();
            if (l == null)
            {
                return list;
            }
            var party = PartyMembers;
            bool thief = party != null && party.Any(a => a != null && a.IsofractalThief);
            foreach (var d in l.Districts)
                foreach (var a in d.DistrictArchitects)
                    if (a != null && a.IsAlive && !a.Bound && (thief || a.Race?.Name != "isofractal") && WouldFight(a, party))
                    {
                        list.Add(a);
                    }
            return list;
        }
        static bool GuardiansCount(Location l)
        {
            var party = PartyMembers;
            bool thief = party != null && party.Any(a => a != null && a.IsofractalThief);
            return l.GuardiansInNetwork > 0 && (thief || l.Type == "sanctum" || l.GuardianType?.Name != "isofractal");
        }

        // the full picture (what a visit shows)
        public static ThreatNote Survey(Location l)
        {
            var n = new ThreatNote { Visited = true, Cycle = (ulong)(Game1.GameWorld?.Cycle ?? 0) };
            if (l == null)
            {
                return n;
            }
            var hs = Hostiles(l);
            var powers = hs.Select(Power).ToList();
            n.Hostiles = hs.Count;
            n.Strongest = hs.Count == 0 ? 0 : hs.Max(a => a.Level);
            if (GuardiansCount(l))
            {
                n.Guardians = l.GuardiansInNetwork;
                for (int i = 0; i < l.GuardiansInNetwork; i++) powers.Add(PowerOf(GuardianLevel));
                n.Strongest = Math.Max(n.Strongest, GuardianLevel);
            }
            if (l.AnimalsInNetwork > 0)
            {
                n.Animals = l.AnimalsInNetwork;
                for (int i = 0; i < l.AnimalsInNetwork; i++) powers.Add(PowerOf(AnimalLevel));
                n.Strongest = Math.Max(n.Strongest, AnimalLevel);
            }
            n.HostilePower = GroupPower(powers);
            return n;
        }

        public static ThreatNote Hearsay(Location l)
        {
            var n = new ThreatNote { Visited = false, Cycle = (ulong)(Game1.GameWorld?.Cycle ?? 0) };
            if (l == null)
            {
                return n;
            }
            var powers = new List<double>();
            var hs = Hostiles(l);
            if (hs.Count > 0)
            {
                n.Strongest = hs.Max(a => a.Level);
                powers.Add(PowerOf(n.Strongest));
            }
            if (GuardiansCount(l))
            {
                n.Guardians = l.GuardiansInNetwork;
                for (int i = 0; i < l.GuardiansInNetwork; i++) powers.Add(PowerOf(GuardianLevel));
                n.Strongest = Math.Max(n.Strongest, GuardianLevel);
            }
            if (l.AnimalsInNetwork > 0)
            {
                n.Animals = l.AnimalsInNetwork;
                for (int i = 0; i < l.AnimalsInNetwork; i++) powers.Add(PowerOf(AnimalLevel));
                n.Strongest = Math.Max(n.Strongest, AnimalLevel);
            }
            n.HostilePower = GroupPower(powers);
            return n;
        }

        public static ThreatTier Assess(Location l) => l == null ? ThreatTier.Unknown : TierFor(Survey(l).HostilePower);

        // what the party knows
        static Dictionary<int, ThreatNote> Notes
        {
            get
            {
                var p = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty;
                if (p == null)
                {
                    return null;
                }
                return p.KnownThreat ??= new Dictionary<int, ThreatNote>();
            }
        }

        public static void Note(Location l)
        {
            var notes = Notes;
            if (l == null || notes == null)
            {
                return;
            }
            notes[l.ID] = Survey(l);
        }

        public static ThreatNote Known(Location l)
        {
            if (l == null)
            {
                return null;
            }
            var notes = Notes;
            if (notes != null && notes.TryGetValue(l.ID, out var n) && n != null)
            {
                return n;
            }
            return l.Explored ? Hearsay(l) : null;
        }

        // the tier the party knows of (against its current strength)
        public static ThreatTier KnownTier(Location l) { var n = Known(l); return n == null ? ThreatTier.Unknown : TierFor(n.HostilePower); }

        static readonly Dictionary<int, (long At, ThreatTier Tier)> _mapCache = new();
        public static ThreatTier KnownTierCached(Location l)
        {
            if (l == null)
            {
                return ThreatTier.Unknown;
            }
            long now = Environment.TickCount64;
            if (_mapCache.TryGetValue(l.ID, out var c) && now - c.At < 1000)
            {
                return c.Tier;
            }
            var t = KnownTier(l);
            _mapCache[l.ID] = (now, t);
            return t;
        }

        public static ThreatTier VersusOne(Architect enemy, Architect me)
        {
            double p = Power(me);
            return enemy == null || p <= 0 ? ThreatTier.Unknown : TierOf(Power(enemy) / p);
        }

        // text and colour
        public static Color ColorOf(ThreatTier t) => t switch
        {
            ThreatTier.Easy => new Color(150, 150, 150),
            ThreatTier.Even => new Color(98, 226, 88),
            ThreatTier.Risky => new Color(250, 212, 72),
            ThreatTier.Deadly => new Color(248, 140, 48),
            ThreatTier.Beyond => new Color(242, 62, 54),
            _ => new Color(146, 143, 162),
        };

        public static string Name(ThreatTier t) => t switch
        {
            ThreatTier.Easy => Loc.T("threat.tier.easy"),
            ThreatTier.Even => Loc.T("threat.tier.even"),
            ThreatTier.Risky => Loc.T("threat.tier.risky"),
            ThreatTier.Deadly => Loc.T("threat.tier.deadly"),
            ThreatTier.Beyond => Loc.T("threat.tier.beyond"),
            _ => Loc.T("threat.tier.unknown"),
        };

        static readonly HashSet<string> UsuallyDeadly = new() { "lair", "sanctum", "stronghold", "spire", "core", "heart", "hoard", "monument", "tomb" };
        static readonly HashSet<string> UsuallyRisky = new() { "keep", "camp", "fort", "fortress", "bastion", "garrison", "cove", "prison", "armory", "preserve" };
        public static string TypeHint(string type) =>
            type == null ? null : UsuallyDeadly.Contains(type) ? Loc.T("threat.hint", ("type", type), ("tier", Name(ThreatTier.Deadly)))
            : UsuallyRisky.Contains(type) ? Loc.T("threat.hint", ("type", type), ("tier", Name(ThreatTier.Risky))) : null;

        // "Threat: Deadly" (with the type hint when unknown)
        public static string Line(Location l)
        {
            var t = KnownTier(l);
            if (t == ThreatTier.Unknown)
            {
                return TypeHint(l?.Type) ?? Loc.T("threat.line", ("tier", Name(t)));
            }
            return Loc.T("threat.line", ("tier", Name(t)));
        }

        public static string Reasons(Location l)
        {
            var n = Known(l);
            if (n == null)
            {
                return "";
            }
            var parts = new List<string>();
            if (n.Visited && n.Hostiles > 0)
            {
                parts.Add(Loc.T("threat.reason.count", ("n", n.Hostiles)));
            }
            if (n.Strongest > 0)
            {
                parts.Add(Loc.T("threat.reason.strongest", ("lv", n.Strongest)));
            }
            if (n.Guardians > 0)
            {
                parts.Add(Loc.T("threat.reason.guardians"));
            }
            else if (n.Animals > 0)
            {
                parts.Add(Loc.T("threat.reason.beasts"));
            }
            if (!n.Visited)
            {
                parts.Add(Loc.T("threat.reason.hearsay"));
            }
            if (parts.Count == 0)
            {
                parts.Add(Loc.T("threat.reason.none"));
            }
            return string.Join(", ", parts.Take(3));
        }

        // entering never asks (playtest 12-09: "let me in on one try")
        public static bool ConfirmEnter(Location l) => true;
        public static int PendingConfirm = -1;

        // the warning: a place's hardest likely fight against the party as it is now. It never blocks
        public const int FightSize = 3;              // a place's people are spread over its rooms: this many at once
        public const double RiskyFrom = 1.5, DeadlyFrom = 2.5;

        static readonly Dictionary<int, (long At, double Power)> _fights = new();
        public static double FightPower(Location l)
        {
            if (l == null)
            {
                return 0;
            }
            long now = (long)(Game1.GameWorld?.Cycle ?? 0);
            if (_fights.TryGetValue(l.ID, out var c) && Math.Abs(now - c.At) < 600)   // drawn every frame: re-survey at most every 600 cycles
            {
                return c.Power;
            }
            var powers = Hostiles(l).Select(Power).ToList();
            for (int i = 0; i < FightSize && GuardiansCount(l) && i < l.GuardiansInNetwork; i++)
            {
                powers.Add(PowerOf(GuardianLevel));
            }
            for (int i = 0; i < FightSize && i < l.AnimalsInNetwork; i++)
            {
                powers.Add(PowerOf(AnimalLevel));
            }
            double p = GroupPower(powers.OrderByDescending(x => x).Take(FightSize));
            _fights[l.ID] = (now, p);
            return p;
        }

        // 0 fine, 1 risky, 2 likely death
        public static int Warning(Location l)
        {
            double party = PartyPower(), ratio = party <= 0 ? 0 : FightPower(l) / party;
            return ratio >= DeadlyFrom ? 2 : ratio >= RiskyFrom ? 1 : 0;
        }

        public static string WarningLine(Location l) => Warning(l) switch
        {
            2 => Loc.T("threat.warn.deadly"),
            1 => Loc.T("threat.warn.risky"),
            _ => null,
        };
        public static Color WarningColor(Location l) => ColorOf(Warning(l) == 2 ? ThreatTier.Beyond : ThreatTier.Risky);

        public static void Forget()
        {
            _fights.Clear();
            _mapCache.Clear();
            EnemyPaths.Forget();
        }

        // said once per place, on the first arrival (never blocks)
        public static List<(string Text, Color Color)> ArrivalLines(Location l)
        {
            var lines = new List<(string, Color)>();
            var p = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty;
            if (l == null || p == null)
            {
                return lines;
            }
            p.ThreatConfirmed ??= new HashSet<int>();
            if (!p.ThreatConfirmed.Add(l.ID))
            {
                return lines;
            }
            if (WarningLine(l) is string warn)
            {
                lines.Add((warn, WarningColor(l)));
            }
            foreach (var omen in EnemyPaths.Omens(l))
            {
                lines.Add((omen, OmenColor));
            }
            return lines;
        }
        public static readonly Color OmenColor = new Color(190, 160, 240);

        // older callers
        public static int LocationLevel(Location l) => l == null ? 0 : Survey(l).Strongest;

        public static bool WouldFight(Architect a, EntityList<Architect> party)
        {
            if (a == null || party == null || party.Count == 0 || party.Contains(a))
            {
                return false;
            }
            var tags = a.OppositionTags;
            if (tags != null && tags.Count > 0)
            {
                if (tags.Contains("intruders") || tags.Contains("alllife") || tags.Contains("allsentient") || tags.Contains("humanoids")
                    || tags.Contains("hostile") || tags.Contains("bandit") || tags.Contains("bandits"))
                {
                    return true;
                }
                if ((tags.Contains("allunalike") || tags.Contains("allunalikeignoreconstructs")) && party.Any(p => p != null && p.Race != a.Race))
                {
                    return true;
                }
                if (tags.Contains("allevil") && party.Any(p => p != null && ((p.Race?.Name ?? "").Contains("shade") || p.Reputation < -40 || (p.Group != null && p.Group.Reputation < -40))))
                {
                    return true;
                }
            }
            return party.Any(p => p != null && a.GetOpinion(p) <= -200);
        }

        public static int PartyLevel()
        {
            var party = PartyMembers;
            return party == null || party.Count == 0 ? 0 : party.Where(a => a != null && a.IsAlive).Select(a => a.Level).DefaultIfEmpty(0).Max();
        }

        // Deadly or worse right now
        public static bool Dangerous(Location l) => Assess(l) >= ThreatTier.Deadly;
    }
}
