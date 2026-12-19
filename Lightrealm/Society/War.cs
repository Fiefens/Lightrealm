using Lightrealm;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public class War : Entity
{
    public Civilization Civilization1 { get; set; } // First civilization involved in the war
    public Civilization Civilization2 { get; set; } // Second civilization involved in the war

    public List<Region> Frontline = new List<Region>();

    public Entity Causee { get; set; } = null;

    // the war's course (WarSim.cs)
    [System.Runtime.Serialization.OptionalField] public int StartYear;
    [System.Runtime.Serialization.OptionalField] public int LastBattleYear;
    [System.Runtime.Serialization.OptionalField] public int EndYear;
    [System.Runtime.Serialization.OptionalField] public int Battles;
    // Who fell on each side (named soldiers and the rest)
    [System.Runtime.Serialization.OptionalField] public int Dead1;
    [System.Runtime.Serialization.OptionalField] public int Dead2;
    [System.Runtime.Serialization.OptionalField] public int Score;
    [System.Runtime.Serialization.OptionalField] public bool Ended;
    [System.Runtime.Serialization.OptionalField] public Civilization Winner;
    [System.Runtime.Serialization.OptionalField] public int LandsTaken;
    [System.Runtime.Serialization.OptionalField] public int Tribute;
    [System.Runtime.Serialization.OptionalField] public int Chronicles;

    public War(Civilization civ1, Civilization civ2)
    {
        Civilization1 = civ1;
        Civilization2 = civ2;

        // where the two sides meet
        CalculateFrontline();
    }

    public void CalculateFrontline()
    {
        Frontline.Clear();
        var w = Game1.GameWorld;
        if (w?.WorldMap == null || Civilization1 == null || Civilization2 == null)
        {
            return;
        }
        foreach (var (a, b) in BorderPairs(w, Civilization1, Civilization2))
        {
            if (!Frontline.Contains(a))
            {
                Frontline.Add(a);
            }
            if (!Frontline.Contains(b))
            {
                Frontline.Add(b);
            }
        }
        if (Frontline.Count > 0)
        {
            return;
        }

        // no shared border: the middle of the gap between the two nearest tiles (or the capitals)
        var own1 = w.WorldMap.Where(r => r != null && r.Owner == Civilization1).ToList();
        var own2 = w.WorldMap.Where(r => r != null && r.Owner == Civilization2).ToList();
        if (own1.Count == 0 && Civilization1.Capitol?.Region != null)
        {
            own1.Add(Civilization1.Capitol.Region);
        }
        if (own2.Count == 0 && Civilization2.Capitol?.Region != null)
        {
            own2.Add(Civilization2.Capitol.Region);
        }
        if (own1.Count == 0 || own2.Count == 0)
        {
            return;
        }
        Region p = null, q = null; int best = int.MaxValue;
        foreach (var r1 in own1)
            foreach (var r2 in own2)
            {
                int d = Lightrealm.Realms.RealmValidator.HexDistance(r1.X, r1.Z, r2.X, r2.Z);
                if (d < best)
                {
                    best = d;
                    p = r1;
                    q = r2;
                } // (first nearest pair in map order)
            }
        // the middle third of the gap
        int steps = Math.Max(1, best);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            if (steps > 2 && (t < 0.34f || t > 0.66f))
            {
                continue;
            }
            int x = (int)Math.Round(p.X + (q.X - p.X) * t), z = (int)Math.Round(p.Z + (q.Z - p.Z) * t);
            if (x < 0 || z < 0 || x >= w.Width || z >= w.Length)
            {
                continue;
            }
            var r = w.WorldMap[x + z * w.Width];
            if (r != null && !Frontline.Contains(r))
            {
                Frontline.Add(r);
            }
        }
    }

    public static List<(Region A, Region B)> BorderPairs(World w, Civilization c1, Civilization c2)
    {
        var pairs = new List<(Region, Region)>();
        if (w?.WorldMap == null)
        {
            return pairs;
        }
        for (int z = 0; z < w.Length; z++)
            for (int x = 0; x < w.Width; x++)
            {
                var r = w.WorldMap[x + z * w.Width];
                if (r == null || r.Owner != c1)
                {
                    continue;
                }
                foreach (var (nx, nz) in Lightrealm.Realms.RealmValidator.HexNeighbours(x, z))
                {
                    if (nx < 0 || nz < 0 || nx >= w.Width || nz >= w.Length)
                    {
                        continue;
                    }
                    var n = w.WorldMap[nx + nz * w.Width];
                    if (n != null && n.Owner == c2)
                    {
                        pairs.Add((r, n));
                    }
                }
            }
        return pairs;
    }
}


namespace Lightrealm
{
    public static class WarSim
    {
        // A war's score past this (either way) ends it in victory
        public const int VictoryScore = 20;
        // A war with no battle for this many years ends in exhaustion
        public const int QuietYears = 5;

        static World W => Game1.GameWorld;
        // audit only (HistoryAudit): why a battle roll found no fight
        public static readonly Dictionary<string, int> Skipped = new();
        static void Skip(string why)
        {
            if (HistoryAudit.On)
            {
                Skipped[why] = Skipped.GetValueOrDefault(why) + 1;
            }
        }

        static int Year => (int)Math.Round((decimal)(W.Cycle / 290304000), MidpointRounding.ToZero);

        public static bool AtWar(Civilization a, Civilization b) => a != null && b != null && W.Wars.Any(w => !w.Ended && ((w.Civilization1 == a && w.Civilization2 == b) || (w.Civilization1 == b && w.Civilization2 == a)));
        public static IEnumerable<War> WarsOf(Civilization c) => W.Wars.Where(w => !w.Ended && (w.Civilization1 == c || w.Civilization2 == c));
        public static Civilization EnemyIn(War w, Civilization c) => w.Civilization1 == c ? w.Civilization2 : w.Civilization1;

        public static bool CanDeclare(Civilization a, Civilization b) => a != null && b != null && a != b && !AtWar(a, b) && WarsOf(a).Count() < 2 && WarsOf(b).Count() < 2
                                                                           && Rested(a) && Rested(b) && !(a.PeaceWith != null && a.PeaceWith.TryGetValue(b.ID, out int y) && Year - y < PeaceYears);

        public const int RestYears = 5, PeaceYears = 20;
        static bool Rested(Civilization c) => c.LastWarEndYear == 0 || Year - c.LastWarEndYear >= RestYears;

        public static War Declare(Civilization a, Civilization b, Entity causee, string date, string why = null)
        {
            var war = new War(a, b) { Causee = causee };
            war.Name = NameFor(a, b, why ?? (causee != null ? "incited" : null), war);
            Setup(war);
            W.Wars.Add(war);
            W.SubjectsToWriteAbout.Add(war);
            Muster(war, a); Muster(war, b);
            return war;
        }

        // what each kind of society fights the kind it hates over
        static readonly Dictionary<string, string[]> Epithets = new()
        {
            ["archaix"] = new[] { Loc.En("war_sim.ember_and_ooze"), Loc.En("war_sim.smothered_flame"), Loc.En("war_sim.ashen_tide") },
            ["shade"] = new[] { Loc.En("war_sim.rootrot"), Loc.En("blight.blight"), Loc.En("war_sim.withering") },                          // the shade's rot vs the druids' growing things
            ["druid"] = new[] { Loc.En("war_sim.stripped_grove"), Loc.En("war_sim.bramble"), Loc.En("war_sim.gleaning") },                   // druids vs scavengers who pick the wilds bare
            ["scavenger"] = new[] { Loc.En("war_sim.salvage"), Loc.En("war_sim.shattered_lens"), Loc.En("war_sim.scrap") },                  // scavengers covet the photonexus' perfect works
            ["photonexus"] = new[] { Loc.En("war_sim.lattice"), Loc.En("war_sim.ordering"), Loc.En("war_sim.unruly") },                      // perfect order vs anarchy
            ["anarchist"] = new[] { Loc.En("war_sim.toppled_altar"), Loc.En("naming.unbowed"), Loc.En("war_sim.heretic") },                 // no masters, least of all gods
            ["cultist"] = new[] { Loc.En("war_sim.fractured_rite"), "Mirror", Loc.En("war_sim.profaned_sign") },             // the cults vs the isofractal geometry they call blasphemy
            ["isofractal"] = new[] { Loc.En("war_sim.splintered_tide"), Loc.En("war_sim.shoal"), Loc.En("war_sim.broken_wake") },            // isofractals vs pirates who raid their shores
            ["pirate"] = new[] { Loc.En("war_sim.corsair"), Loc.En("war_sim.black_sail"), Loc.En("war_sim.harbor") },                        // pirates vs the civilized ports they prey on
            ["revenge"] = new[] { Loc.En("war_sim.vengeance"), Loc.En("war_sim.reckoning"), Loc.En("war_sim.grudge") },
            ["border"] = new[] { "Border", Loc.En("war_sim.frontier"), Loc.En("war_sim.marches") },
            ["incited"] = new[] { Loc.En("war_sim.kindled"), Loc.En("war_sim.sown_discord"), Loc.En("war_sim.firebrand") },
        };

        // One line on why: the declarer's old enmity for the other's kind
        public static readonly Dictionary<string, string> Grievance = new()
        {
            ["archaix"] = Loc.En("war_sim.the_shade_s_sludge_smothers_every"),
            ["shade"] = Loc.En("war_sim.the_druids_groves_stand_against_the"),
            ["druid"] = Loc.En("war_sim.scavengers_pick_the_wild_places_bare"),
            ["scavenger"] = Loc.En("war_sim.the_photonexus_hoard_perfect_works_the"),
            ["photonexus"] = Loc.En("war_sim.the_anarchists_disorder_offends_the_photonexus"),
            ["anarchist"] = Loc.En("war_sim.the_cults_would_bow_every_head"),
            ["cultist"] = Loc.En("war_sim.the_cults_call_the_isofractals_endless"),
            ["isofractal"] = Loc.En("war_sim.pirates_raid_the_isofractals_shores"),
            ["pirate"] = Loc.En("war_sim.the_civilized_ports_are_rich_and"),
        };

        static readonly string[] Ordinals = { "First", "Second", "Third", "Fourth", "Fifth", Loc.En("war_sim.sixth"), Loc.En("naming.seventh"), Loc.En("war_sim.eighth"), Loc.En("naming.ninth"), Loc.En("war_sim.tenth") };

        public static string NameFor(Civilization a, Civilization b, string why, War self = null)
        {
            if (why == null)
            {
                why = a != null && b != null && W.GenericHatredDictionary.TryGetValue(a.WarType ?? "", out var hated) && hated == b.WarType ? "hatred" : "border";
            }
            string key = why == "hatred" ? a?.WarType ?? "border" : why;
            if (!Epithets.TryGetValue(key, out var list))
            {
                list = Epithets["border"];
            }
            string epithet = list[W.rnd.Next(list.Length)];
            int before = W.EntityLedger.Values.OfType<War>().Count(x => x != self && ((x.Civilization1 == a && x.Civilization2 == b) || (x.Civilization1 == b && x.Civilization2 == a)));
            string ord = before < Ordinals.Length ? Ordinals[before] : (before + 1) + Loc.En("war_sim.th");
            return Loc.En("war_sim.the_war_of_and", ("ord", ord), ("epithet", epithet), ("a", a?.Name), ("b", b?.Name));
        }

        // Wars from before this system get their name and start on first sight
        static void Setup(War war)
        {
            if (string.IsNullOrEmpty(war.Name))
            {
                war.Name = NameFor(war.Civilization1, war.Civilization2, war.Causee != null ? "incited" : null, war);
            }
            if (war.StartYear == 0)
            {
                war.StartYear = Math.Max(1, Year);
            }
            if (war.LastBattleYear == 0)
            {
                war.LastBattleYear = Math.Max(1, Year);
            }
            war.Significance = Math.Max(war.Significance, 9);
        }

        static void Tension(string date, int perMonth)
        {
            foreach (var c in W.Civilizations.Where(c => c?.Capitol?.Region != null && WarsOf(c).Count() == 0).OrderBy(c => c.ID).ToList())
            {
                if (W.rnd.Next(600 * perMonth) != 0)
                {
                    continue;
                }
                var grudge = c.HatredPoints.Where(kv => kv.Value >= 600).Select(kv => kv.Key).ToList();
                var foe = W.Civilizations.Where(o => o != c && o?.Capitol?.Region != null && CanDeclare(c, o) && Dist(o.Capitol.Region, c.Capitol.Region) <= 18
                                                     && (o.Capitol.PrimaryRace != c.Capitol.PrimaryRace || grudge.Contains(o.Type)))
                                         .OrderBy(o => grudge.Contains(o.Type) ? 0 : 1).ThenBy(o => Dist(o.Capitol.Region, c.Capitol.Region)).ThenBy(o => o.ID).FirstOrDefault();
                if (foe == null)
                {
                    continue;
                }
                bool revenge = grudge.Contains(foe.Type);
                if (revenge)
                {
                    c.HatredPoints[foe.Type] = 0;
                }
                var war = Declare(c, foe, null, date, revenge ? "revenge" : "border");
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.declared_war_on", ("date", date), ("c", c.Name), ("foe", foe.Name), ("T", (revenge ? Loc.En("war.to_avenge_its_last_defeat") : Loc.En("war.over_the_lands_between_them"))), ("war", war.Name)), c.Capitol.Region,
                                                 new EntityList<Entity>() { c, foe, war }).Typed("war", c));
            }
        }

        public static void Step(string date, int perMonth)
        {
            Tension(date, perMonth);
            foreach (var war in W.Wars.ToList())
            {
                if (war.Civilization1 == null || war.Civilization2 == null)
                {
                    W.Wars.Remove(war);
                    continue;
                }
                Setup(war);
                if (war.Ended)
                {
                    W.Wars.Remove(war);
                    continue;
                }
                Recruit(war, war.Civilization1, perMonth, date);
                Recruit(war, war.Civilization2, perMonth, date);
                if (W.rnd.Next(5 * perMonth) == 0)
                {
                    Battle(war, date); // two or three battles a year
                }
                Ravage(war, perMonth);
                CheckEnd(war, date, perMonth);
            }
        }

        static List<Location> TownsOf(Civilization c) => W.AllLocations.Where(l => l != null && l.HomeCivilization == c && l.Districts.Count > 0 && l.TruePopulation() > 0).OrderBy(l => l.ID).ToList();

        public const int MinSquad = 4;

        static int Fit(Division d) => d.OtherSoldiers + d.Architects.Count(x => x != null && x.IsAlive && !x.Bound);

        static void Recruit(War war, Civilization c, int perMonth, string date)
        {
            foreach (var l in TownsOf(c))
            {
                foreach (var d in l.Divisions.ToList())
                {
                    if (Fit(d) < MinSquad)
                    {
                        StandDown(l, d, date);
                        continue;
                    }
                    int raised = Math.Max(d.Raised, MinSquad * 2);
                    if (Fit(d) < raised * 2 / 3 && W.rnd.Next(3 * perMonth) == 0)
                    {
                        int add = raised - Fit(d);
                        d.OtherSoldiers += add;
                        W.HistoricalEvents.Add(new Event(Loc.En("war_sim.fresh_soldiers_from_filled_the_ranks", ("date", date), ("add", add), ("l", l.Name), ("d", d.Name)), l.Region, new EntityList<Entity>() { d, war, l }));
                    }
                }
                int want = Math.Min(3, 1 + l.TruePopulation() / 250);
                if (l.Divisions.Count >= want || W.rnd.Next(3 * perMonth) != 0)
                {
                    continue;
                }
                W.SummonNewDivision(l);
            }
        }

        static void StandDown(Location l, Division d, string date)
        {
            l.Divisions.Remove(d);
            foreach (var a in d.Architects)
            {
                if (a != null && a.Division == d)
                {
                    a.Division = null;
                }
            }
            if (Fit(d) > 0)
            {
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.what_was_left_of_went_home", ("date", date), ("d", d.Name), ("l", l.Name)), l.Region, new EntityList<Entity>() { d, l }));
            }
        }

        static void Muster(War war, Civilization c)
        {
            var foe = EnemyIn(war, c);
            var at = foe?.Capitol?.Region;
            var towns = TownsOf(c);
            if (towns.Count == 0)
            {
                return;
            }
            if (towns.Any(l => l.Divisions.Any(d => Fit(d) >= MinSquad)))
            {
                return;
            }
            var near = towns.OrderBy(l => Dist(l.Region, at)).ThenBy(l => l.ID).First();
            W.SummonNewDivision(near);
            if (near.Divisions.Count == 0 && c.Capitol != null && c.Capitol != near && towns.Contains(c.Capitol))
            {
                W.SummonNewDivision(c.Capitol);
            }
        }

        static EntityList<Entity> Ents(params Entity[] e) => new EntityList<Entity>(e.Where(x => x != null));

        static int Dist(Region a, Region b) => a == null || b == null ? 999 : Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);

        // A side's division nearest the fighting
        static (Location Home, Division D) Nearest(Civilization c, Region at)
        {
            // a division with no one left
            static bool Leadable(Division d) => d != null && Fit(d) >= MinSquad;
            var best = TownsOf(c).Where(l => l.Divisions.Any(Leadable)).OrderBy(l => Dist(l.Region, at)).ThenBy(l => l.ID).FirstOrDefault();
            if (best == null)
            {
                return (null, null);
            }
            var ready = best.Divisions.Where(Leadable).ToList();
            return (best, ready[W.rnd.Next(ready.Count)]);
        }

        // A battle's name: the nearest place anyone has heard of
        static (string Name, Location Near) NameOf(Region r)
        {
            var near = W.AllLocations.Where(l => l?.Region != null).OrderBy(l => Dist(l.Region, r)).ThenBy(l => l.ID).FirstOrDefault();
            if (near == null)
            {
                return ((Loc.En("war_sim.the_battle_of_the") + " ") + (r?.Biome ?? "field"), null);
            }
            return (Dist(near.Region, r) <= 1 ? Loc.En("war_sim.the_battle_of", ("near", near.Name)) : Loc.En("war_sim.the_battle_of_the_near", ("biome", r.Biome), ("near", near.Name)), near);
        }

        static void Battle(War war, string date)
        {
            war.CalculateFrontline();   // borders move: fight where the two sides meet now
            var at = W.SelectFrontlineRegion(war.Frontline) ?? war.Civilization1.Capitol?.Region;
            if (at == null)
            {
                Skip(Loc.En("war_sim.no_frontline_or_capital"));
                return;
            }
            var (h1, d1) = Nearest(war.Civilization1, at);
            var (h2, d2) = Nearest(war.Civilization2, at);
            if (d1 == null)
            {
                Muster(war, war.Civilization1);
                (h1, d1) = Nearest(war.Civilization1, at);
            }
            if (d2 == null)
            {
                Muster(war, war.Civilization2);
                (h2, d2) = Nearest(war.Civilization2, at);
            }
            if (d1 == null || d2 == null)
            {
                Skip(TownsOf(d1 == null ? war.Civilization1 : war.Civilization2).Count == 0 ? Loc.En("war_sim.a_side_has_no_towns") : Loc.En("war_sim.a_side_has_no_division"));
                return;
            }
            // a squad is led into battle by someone alive and free
            static void Relead(Division d)
            {
                if (d.Leader != null && d.Leader.IsAlive && !d.Leader.Bound)
                {
                    return;
                }
                var next = d.Architects.Where(x => x != null && x.IsAlive && !x.Bound).OrderBy(x => x.ID).FirstOrDefault();
                if (next != null)
                {
                    d.Leader = next;
                }
            }
            Relead(d1); Relead(d2);
            var (name, near) = NameOf(at);
            war.Battles++;
            war.LastBattleYear = Math.Max(1, Year);
            var lines = d1.Fight(d2, at);
            // the outcome, read back from the fight
            int s1 = d1.LastStrength, s2 = d2.LastStrength;
            var winner = s1 > s2 ? d1 : s2 > s1 ? d2 : null;
            var loser = winner == null ? null : winner == d1 ? d2 : d1;
            var who = new EntityList<Entity>(new Entity[] { war, d1.Leader, d2.Leader, war.Civilization1, war.Civilization2 }.Where(x => x != null));
            W.HistoricalEvents.Add(new Event($"{date} {Game1.Capitalize(name)}, in {war.Name}: {string.Join(" ", lines)}", at, who).Typed("battle", winner?.Leader));
            int margin = Math.Abs(s1 - s2);
            if (winner != null)
            {
                war.Score += (winner == d1 ? 1 : -1) * (margin > 20 ? 3 : margin > 10 ? 2 : 1);
            }
            // the fallen are real people
            Bury(d1, d2, name, date, at, war, ref war.Dead1);
            Bury(d2, d1, name, date, at, war, ref war.Dead2);
            // word of it reaches both capitals (where people will tell you about it)
            string news = winner == null ? Loc.En("war_sim.ended_with_no_winner_both_sides", ("T", Game1.Capitalize(name))) : Loc.En("war_sim.beat_at", ("winner", winner.Name), ("loser", loser.Name), ("name", name));
            foreach (var cap in new[] { war.Civilization1.Capitol, war.Civilization2.Capitol }.Where(c => c?.Region != null).Distinct())
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.news_reached_from", ("date", date), ("cap", cap.Name), ("war", war.Name), ("news", news)), cap.Region, new EntityList<Entity>() { war, cap }));
            if (winner == null)
            {
                return;
            }
            // a beaten division loses its standard to the winner
            if (margin > 10 && loser.Standard is Object std && loser.Leader != null && loser.Leader.Inventory.Contains(std) && winner.Leader != null && winner.Leader.IsAlive)
            {
                loser.Leader.Inventory.Remove(std);
                winner.Leader.Inventory.Add(std);
                std.AddProvenance(Loc.En("war_sim.taken_by_from_at_year", ("leader", winner.Leader.Name), ("loser", loser.Name), ("name", name), ("year", Year)));
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.took_the_from_at", ("date", date), ("leader", winner.Leader.Name), ("std", std.Name), ("loser", loser.Name), ("name", name)), at, new EntityList<Entity>() { winner.Leader, std, war }).Typed("battle", winner.Leader));
            }
            // a rout: the winner falls on the loser's nearest town
            if (margin > 20)
            {
                Aftermath(war, winner, loser == d1 ? h1 : h2, name, date);
            }
            foreach (var d in new[] { (h1, d1), (h2, d2) })
                if (Fit(d.Item2) <= 0)
                {
                    d.Item1.Divisions.Remove(d.Item2);
                    W.HistoricalEvents.Add(new Event(Loc.En("war_sim.was_destroyed_at", ("date", date), ("item", d.Item2.Name), ("name", name)), at, new EntityList<Entity>() { war }));
                }
        }

        static void Bury(Division lost, Division foe, string battle, string date, Region at, War war, ref int tally)
        {
            foreach (var a in lost.Fallen.ToList())
            {
                lost.Fallen.Remove(a);
                tally++;
                if (a == null || !a.IsAlive)
                {
                    continue;
                }
                a.IsAlive = false;
                a.Division = null;
                a.DeathCause = Loc.En("war_sim.fell_at", ("battle", battle));
                W.NoteSovereignDeath(a);
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.of_fell_at_in", ("date", date), ("a", a.Name), ("lost", lost.Name), ("battle", battle), ("war", war.Name)), at, Ents(a, foe.Leader, war)).Typed("battle", foe.Leader));
                foe.Leader?.KilledPeopleWhoActuallyMatter.Add(a);
                foreach (var kin in new[] { a.Spouse, a.Mother, a.Father }.Concat(W.AllHistoricalArchitects.Where(x => x != null && (x.Mother == a || x.Father == a))))
                    if (kin != null && kin.IsAlive && foe.Leader != null && kin != foe.Leader)
                    {
                        kin.Grievances.Add((foe.Leader.ID, (" " + Loc.En("war_sim.led_the_division_that_killed_at", ("a", a.Name), ("battle", battle)))));
                    }
            }
            tally += lost.FallenOthers;
            lost.FallenOthers = 0;
            // a leader who fell is replaced by the next of the named, or the division breaks up
            if (lost.Leader == null || !lost.Leader.IsAlive)
            {
                var next = lost.Architects.FirstOrDefault(x => x != null && x.IsAlive && !x.Bound);
                if (next != null)
                {
                    var old = lost.Leader;
                    if (old?.Inventory != null && lost.Standard is Object s && old.Inventory.Contains(s))
                    {
                        old.Inventory.Remove(s);
                        next.Inventory.Add(s);
                    }
                    lost.Leader = next;
                    W.HistoricalEvents.Add(new Event(Loc.En("war_sim.took_command_of", ("date", date), ("next", next.Name), ("lost", lost.Name)), at, new EntityList<Entity>() { next, war }));
                }
            }
        }

        static void Aftermath(War war, Division winner, Location town, string battle, string date)
        {
            if (town == null || winner.Leader == null || !winner.Leader.IsAlive)
            {
                return;
            }
            var lead = winner.Leader;
            int roll = W.rnd.Next(3);
            if (roll == 0)
            {
                var s = town.AllStructures.Where(x => x != null && !x.Burned && x.Type != "prism" && x.Type != "sanctum").OrderBy(x => x.ID).ToList();
                if (s.Count == 0)
                {
                    return;
                }
                var burn = s[W.rnd.Next(s.Count)];
                burn.Burned = true;
                if (burn.Rooms.Count > 0)
                {
                    burn.BurnInterior();
                }
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.after_under_burned_in", ("date", date), ("battle", battle), ("winner", winner.Name), ("lead", lead.Name), ("burn", burn.Name ?? ("a " + burn.Type)), ("town", town.Name)), town.Region, new EntityList<Entity>() { lead, burn, town, war }).Typed("razebuilding", lead));
                foreach (var a in W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.HomeStructure == burn).OrderBy(a => a.ID).Take(4))
                    a.Grievances.Add((lead.ID, (" " + Loc.En("war_sim.burned_in_after", ("burn", burn.Name ?? Loc.En("war.my_home")), ("town", town.Name), ("battle", battle)))));
            }
            else if (roll == 1)
            {
                var loot = town.AllStructures.SelectMany(x => x.HistoricalObjects).Where(o => o != null && o.Name != null && o.Weight <= 6000 && o.LetterContent == null && !W.PlotUsed.Contains(o.ID))
                               .OrderByDescending(o => o.Value()).ThenBy(o => o.ID).FirstOrDefault();
                if (loot == null)
                {
                    return;
                }
                foreach (var x in town.AllStructures) x.HistoricalObjects.Remove(loot);
                lead.Inventory.Add(loot);
                loot.AddProvenance(Loc.En("war_sim.taken_by_from_after_year", ("lead", lead.Name), ("town", town.Name), ("battle", battle), ("year", Year)));
                var owner = W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.HomeLocation == town).OrderByDescending(a => a.Significance).ThenBy(a => a.ID).FirstOrDefault();
                owner?.Grievances.Add((lead.ID, (" " + Loc.En("war_sim.carried_off_from_after", ("loot", loot.Name), ("town", town.Name), ("battle", battle)))));
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.after_plundered_from", ("date", date), ("battle", battle), ("lead", lead.Name), ("loot", loot.Name), ("town", town.Name)), town.Region, new EntityList<Entity>() { lead, loot, town, war }).Typed("theft", lead));
            }
            else
            {
                var taken = W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && !a.Bound && a.Location == town && !a.IsCalamity && a.Division == null && a.District != null
                                                              && W.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) != true)
                             .OrderByDescending(a => a.Significance).ThenBy(a => a.ID).FirstOrDefault();
                var hold = lead.HomeLocation ?? lead.Location;
                if (taken == null || hold?.Districts == null || hold.Districts.Count == 0)
                {
                    return;
                }
                taken.Bound = true;
                taken.Master = lead;
                lead.KidnappedPeopleWhoActuallyMatter.Add(taken);
                taken.District?.DistrictArchitects.Remove(taken);
                taken.Location = hold; taken.District = hold.Districts[0]; taken.District.DistrictArchitects.Add(taken);
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.after_took_from_as_a_prisoner", ("date", date), ("battle", battle), ("lead", lead.Name), ("taken", taken.Name), ("town", town.Name), ("hold", hold.Name)), town.Region, new EntityList<Entity>() { lead, taken, town, war }).Typed("kidnaptarget", lead));
            }
        }

        // A war its causer keeps stoking: the people it hurts remember who
        static void Ravage(War war, int perMonth)
        {
            if (war.Causee == null || !W.Calamity.Contains(war.Causee) || W.rnd.Next(10 * perMonth) != 0)
            {
                return;
            }
            foreach (var a in W.AllHistoricalArchitects.Where(a => a?.HomeLocation?.HomeCivilization != null && (a.HomeLocation.HomeCivilization == war.Civilization1 || a.HomeLocation.HomeCivilization == war.Civilization2))
                                                       .OrderBy(_ => W.rnd.Next()).Take(W.rnd.Next(5, 11)).ToList())
                a.Grievances.Add((W.Calamity[0].ID, (Loc.En("war_sim.s_war_continued_to_ravage_the") + " ") + a.PossessivePronoun + "."));
        }

        public const int WearyYears = 10;

        static void CheckEnd(War war, string date, int perMonth = 1)
        {
            Civilization winner = null, loser = null;
            if (war.Score >= VictoryScore)
            {
                winner = war.Civilization1;
                loser = war.Civilization2;
            }
            else if (war.Score <= -VictoryScore)
            {
                winner = war.Civilization2;
                loser = war.Civilization1;
            }
            else if (TownsOf(war.Civilization1).Count == 0)
            {
                winner = war.Civilization2;
                loser = war.Civilization1;
            }
            else if (TownsOf(war.Civilization2).Count == 0)
            {
                winner = war.Civilization1;
                loser = war.Civilization2;
            }
            bool exhausted = winner == null && ((Year - war.LastBattleYear >= QuietYears && Year - war.StartYear >= QuietYears)
                                                || (Year - war.StartYear >= WearyYears && W.rnd.Next(24 * perMonth) == 0));
            if (winner == null && !exhausted)
            {
                return;
            }
            End(war, winner, loser, date);
        }

        public static void End(War war, Civilization winner, Civilization loser, string date)
        {
            war.Ended = true;
            war.Winner = winner;
            war.EndYear = Math.Max(1, Year);
            foreach (var (c, o) in new[] { (war.Civilization1, war.Civilization2), (war.Civilization2, war.Civilization1) })
            {
                if (c == null || o == null)
                {
                    continue;
                }
                c.LastWarEndYear = war.EndYear;
                (c.PeaceWith ??= new Dictionary<int, int>())[o.ID] = war.EndYear;
            }
            string terms;
            var where = (winner ?? war.Civilization1).Capitol?.Region;
            if (winner != null)
            {
                int tribute = 0;
                if (loser.Capitol != null && winner.Capitol != null)
                {
                    tribute = loser.Capitol.Wealth / 5;
                    loser.Capitol.Wealth -= tribute;
                    winner.Capitol.Wealth += tribute;
                }
                // the loser won't forget
                loser.HatredPoints[winner.Type] = (loser.HatredPoints.TryGetValue(winner.Type, out int h) ? h : 0) + 600;
                war.Tribute = tribute;
                terms = Loc.En("war_sim.won_paid_in_tribute", ("winner", winner.Name), ("loser", loser.Name), ("tribute", tribute));
            }
            else
            {
                terms = Loc.En("war_sim.exhausted_both_sides_laid_down_their");
            }
            int dead = war.Dead1 + war.Dead2;
            W.HistoricalEvents.Add(new Event(Loc.En("war_sim.ended_after_years_battles_and_dead", ("date", date), ("T", Game1.Capitalize(war.Name)), ("max", Math.Max(1, war.EndYear - war.StartYear)), ("battles", war.Battles), ("dead", dead), ("terms", terms)), where,
                                             new EntityList<Entity>(new Entity[] { war, war.Civilization1, war.Civilization2 })).Typed("peace", winner));
            // the divisions of both sides stand down (the named soldiers go home)
            foreach (var l in W.AllLocations.Where(l => l != null && (l.HomeCivilization == war.Civilization1 || l.HomeCivilization == war.Civilization2) && !WarsOf(l.HomeCivilization).Any(x => x != war)))
            {
                foreach (var d in l.Divisions.ToList())
                {
                    foreach (var a in d.Architects)
                    {
                        if (a != null)
                        {
                            a.Division = null;
                        }
                    }
                }
                l.Divisions.Clear();
            }
            Chronicle(war, winner ?? war.Civilization1, date);
        }

        static void Chronicle(War war, Civilization side, string date)
        {
            var cap = side?.Capitol;
            if (cap == null || cap.AllStructures.Count == 0)
            {
                return;
            }
            var writer = W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.Location == cap && a.Age >= 16 && !a.Bound && W.HumanoidRaces.Contains(a.Race))
                                                 .OrderBy(a => a.Profession is "sage" or "bard" or "scholar" or "historian" ? 0 : 1).ThenBy(a => a.ID).FirstOrDefault();
            if (writer == null)
            {
                return;
            }
            try
            {
                var work = new Composition("book", writer, war);
                var shelf = cap.AllStructures.FirstOrDefault(s => s.Type == "library") ?? cap.AllStructures.OrderBy(s => s.ID).First();
                var book = new Object(work.Name, "book", new EntityList<Material>() { cap.HomeCivilization?.CulturalCloth ?? W.Cloths[0] }, writer) { CompositionContent = work };
                shelf.HistoricalObjects.Add(book);
                war.Chronicles++;
                W.HistoricalEvents.Add(new Event(Loc.En("war_sim.wrote_a_history_of_kept_at", ("date", date), ("writer", writer.Name), ("work", work.Name), ("war", war.Name), ("shelf", shelf.Name ?? ("the " + shelf.Type)), ("cap", cap.Name)), cap.Region, new EntityList<Entity>() { writer, war, cap }));
            }
            catch (Exception ex) { Console.WriteLine("[war] chronicle failed: " + ex.Message); }
        }
    }
}
