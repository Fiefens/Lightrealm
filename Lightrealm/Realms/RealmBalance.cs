using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Realms
{
    public static partial class RealmValidator
    {
        public static readonly HashSet<string> HighTierMaterials = new() { "illuminite", "prismite", "shadesteel", "vitalium", "enchromalite", "archaeon", "diamond" };
        public const int HighTierFromLevel = 5;

        static readonly HashSet<string> Weapons = new() { "battle axe", "dagger", "flail", "greataxe", "knife", "longsword", "mace", "pike", "rapier", "scourge", "scythe", "shortsword", "spear", "staff", "war hammer", "whip" };
        static readonly HashSet<string> Armor = new() { "chestplate", "helmet", "left gauntlet", "right gauntlet", "left boot", "right boot", "leggings", "shield" };
        static readonly HashSet<string> Healing = new() { "vial", "bandage", "salve", "drink", "portion" };
        static readonly HashSet<string> Explosives = new() { "lightning grenade", "spatial grenade", "shock mine", "rope trap" };

        public static (int low, int high) ThreatBand(int realmLevel, int partySize) =>
            (Math.Max(1, realmLevel * partySize / 2), realmLevel * partySize * 4 + 4);

        public sealed class BalanceStats
        {
            public int Level, Hostiles, Threat, Bosses, BossLevel, Weapons, Armor, Healing, Explosives, HighTier;
            public List<string> HighTierWhere = new();
        }

        static IEnumerable<RealmArchitect> AllArchitects(RealmBlueprint r) =>
            r.Locations.SelectMany(l => l.Districts).SelectMany(d => d.Architects.Concat(d.Structures.SelectMany(st => st.Rooms.SelectMany(rm => rm.Architects))));

        static IEnumerable<(RealmObject, string)> LyingAround(RealmBlueprint r) =>
            r.Locations.SelectMany(l => l.Districts.SelectMany(d => d.Objects.Select(o => (o, l.Name))
                .Concat(d.Structures.SelectMany(st => st.Rooms.SelectMany(rm => rm.Objects.Select(o => (o, $"{l.Name} / {st.Id}")))))));

        public static BalanceStats Stats(RealmBlueprint r)
        {
            var s = new BalanceStats { Level = r.Level };
            foreach (var a in AllArchitects(r))
            {
                if (a.Boss)
                {
                    s.Bosses++;
                    s.BossLevel = Math.Max(s.BossLevel, a.Level);
                }
                if (a.Hostile || a.Boss)
                {
                    s.Hostiles++;
                    s.Threat += Math.Max(1, a.Level);
                }
            }
            // what the party can pick up
            IEnumerable<(RealmObject o, string where)> loot = LyingAround(r);
            loot = loot.Concat(r.Quests.SelectMany(q => q.Rewards.Select(rw => (rw, (Loc.En("realm_balance.reward_of") + " ") + q.Id))));
            foreach (var (o, where) in loot)
            {
                int n = Math.Max(1, o.Count);
                if (Weapons.Contains(o.Type))
                {
                    s.Weapons += n;
                }
                if (Armor.Contains(o.Type))
                {
                    s.Armor += n;
                }
                if (Healing.Contains(o.Type))
                {
                    s.Healing += n;
                }
                if (Explosives.Contains(o.Type))
                {
                    s.Explosives += n;
                }
                if (o.Materials.Any(HighTierMaterials.Contains) && (Weapons.Contains(o.Type) || Armor.Contains(o.Type)))
                {
                    s.HighTier += n;
                    s.HighTierWhere.Add($"{o.Id} ({where})");
                }
            }
            return s;
        }

        // One line per party size, for the creator
        public static string Summary(RealmBlueprint r)
        {
            var s = Stats(r);
            var parts = new List<string>();
            for (int p = 1; p <= 4; p++)
            {
                var (lo, hi) = ThreatBand(r.Level, p);
                string verdict = s.Threat < lo ? "easy" : s.Threat > hi ? "hard" : "fair";
                parts.Add($"{p} player{(p == 1 ? "" : "s")}: {verdict}");
            }
            return (Loc.En("realm_balance.level_hostile_threat_boss_level", ("level", r.Level), ("hostiles", s.Hostiles), ("T", (s.Hostiles == 1 ? "" : "s")), ("threat", s.Threat), ("TB", (s.Bosses == 0 ? "-" : s.BossLevel.ToString()))) + " ") +
                   (Loc.En("realm_balance.loot_weapons_armor_healing", ("weapons", s.Weapons), ("armor", s.Armor), ("healing", s.Healing)) + " ") + string.Join(", ", parts) + ".";
        }

        static void Balance(RealmBlueprint r, RealmReport rep)
        {
            var s = Stats(r);
            int L = r.Level;
            rep.Add(Severity.Info, "balance", "realm", (Loc.En("realm_balance.balance") + " ") + Summary(r));
            foreach (var a in AllArchitects(r))
            {
                if (a.Boss)
                {
                    continue;
                }
                if ((a.Hostile) && a.Level > L + 1)
                {
                    rep.Add(Severity.Warning, "balance", $"architect {a.Id}", Loc.En("realm_balance.a_level_enemy_in_a_level", ("level", a.Level), ("L", L), ("LB", L), ("LC", L + 1)));
                }
            }
            if (s.Bosses > 0 && s.BossLevel != L + 1)
            {
                rep.Add(s.BossLevel > L + 2 || s.BossLevel < L ? Severity.Warning : Severity.Info, "balance", "boss",
                    Loc.En("realm_balance.the_boss_is_level_for_a", ("bossLevel", s.BossLevel), ("L", L), ("LB", L + 1)));
            }
            var (lo1, _) = ThreatBand(L, 1);
            var (_, hi4) = ThreatBand(L, 4);
            if (s.Hostiles > 0 && s.Threat < lo1)
            {
                rep.Add(Severity.Info, "balance", "realm", Loc.En("realm_balance.very_little_danger_for_level_threat", ("L", L), ("threat", s.Threat)));
            }
            if (s.Threat > hi4)
            {
                rep.Add(Severity.Warning, "balance", "realm", Loc.En("realm_balance.more_danger_than_even_a_full", ("L", L), ("threat", s.Threat), ("hi", hi4)));
            }
            if (s.Hostiles > 0 && s.Healing == 0)
            {
                rep.Add(Severity.Info, "balance", "realm", Loc.En("realm_balance.there_are_enemies_but_nothing_to"));
            }
            int gearCap = 4 + 3 * L;
            if (s.Weapons + s.Armor > gearCap)
            {
                rep.Add(Severity.Warning, "balance", "realm", Loc.En("realm_balance.weapons_and_armor_to_pick_up", ("armor", s.Weapons + s.Armor), ("L", L), ("gearCap", gearCap)));
            }
            if (L < HighTierFromLevel && s.HighTier > 0)
            {
                rep.Add(Severity.Warning, "balance", "realm", Loc.En("realm_balance.top_tier_gear_in_a_level", ("L", L), ("T", string.Join(", ", s.HighTierWhere.Take(3))), ("highTierFromLevel", HighTierFromLevel)));
            }
            if (s.Explosives > 2 * L + 2)
            {
                rep.Add(Severity.Info, "balance", "realm", Loc.En("realm_balance.grenades_mines_and_traps_to_pick", ("explosives", s.Explosives), ("L", L)));
            }
        }
    }
}
