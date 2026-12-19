using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class LairSuccession
    {
        static readonly Dictionary<string, int> RankLevel = new() { { "keep", 2 }, { "tower", 4 }, { "fortress", 6 }, { "monument", 8 } };
        static readonly string[] MasterOf = { "keep", "tower", "fortress", "monument", "stronghold" };
        static readonly HashSet<string> Aspiring = new() { "bandit", "outlaw", "anarchist", "assassin", "rogue", "spy", "embezzler", "brute", "raider", "mercenary", "vagabond", "necromancer" };
        static readonly string[] Relations = { "vanguard", "disciple", "conspirator", "harbinger", "steward", Loc.En("world.guardian"), "herald" };

        // Called now and then during history (World's faction step)
        public static void Step(World w, string date)
        {
            if (w.Realm != null || w.Calamity == null || w.Calamity.Count == 0 || !w.Calamity[0].IsAlive)
            {
                return;
            }
            var vacant = w.AllLocations.Where(l => l != null && RankLevel.ContainsKey(l.Type) && l.Districts.Count > 0 && (!(l.Government is Architect g && g.IsAlive && !g.Incapacitated && !g.Bound))).OrderBy(l => l.ID).ToList();
            foreach (var lair in vacant)
            {
                // a lair that just fell stays purged for a while
                if (w.rnd.Next(3) != 0)
                {
                    continue;
                }
                var heir = Candidate(w, lair);
                if (heir == null)
                {
                    continue;
                }
                Install(w, lair, heir, date);
            }
        }

        static Architect Candidate(World w, Location lair)
        {
            var party = w.GamePlayerAssociation?.ActiveParty?.Architects;
            bool ok(Architect a) => a != null && a.IsAlive && !a.Bound && !a.Incapacitated && !a.Transient && !a.IsCalamity && !a.IsColossal
                && a.Age >= 18 && a.Age <= 65 && a.Division == null && a.Location != null && a.Race != null && w.HumanoidRaces.Contains(a.Race)
                && (party == null || !party.Contains(a)) && a.Profession != "trader" && a.Profession != "sovereign" && a.HookedObjective == null
                && !w.AllLocations.Any(l => l.Government == a);
            // the pool
            return w.AllHistoricalArchitects.Where(ok)
                    .Select(a => (a, score: (Aspiring.Contains(a.Profession ?? "") ? 0 : 1) + (a.Grievances.Count > 0 ? 0 : 1),
                                  dist: Math.Abs(a.Location.X - lair.X) + Math.Abs(a.Location.Z - lair.Z)))
                    .Where(x => x.score < 2 || x.dist <= 6)   // ordinary folk only answer if they live close by
                    .OrderBy(x => x.score).ThenBy(x => x.dist).ThenBy(x => x.a.ID)
                    .Select(x => x.a).FirstOrDefault();
        }

        public static void Rally(Architect dead)
        {
            var w = Game1.GameWorld;
            if (dead == null || !dead.IsCalamity || w == null || w.Realm != null || w.Calamity == null)
            {
                return;
            }
            var master = dead.Master;
            var lair = master?.HomeLocation;
            if (master == null || !master.IsAlive || lair == null || !RankLevel.ContainsKey(lair.Type) && lair.Type != "stronghold" || lair.Districts.Count == 0)
            {
                return;
            }
            var d = lair.Districts[0];
            if (d.IsLoaded)
            {
                return;
            }
            var home = lair.AllStructures?.FirstOrDefault(s => s != null && s.Type == lair.Type && s.Rooms.Count > 0);
            foreach (var s in w.Calamity.Where(a => a != null && a != dead && a.Master == master && a.IsAlive && !a.Bound && !a.Incapacitated
                                                     && a.Location != lair && a.District != null && !a.District.IsLoaded).OrderBy(a => a.ID).ToList())
            {
                s.District.DistrictArchitects.Remove(s);
                s.Room?.Architects.Remove(s); s.Block?.Architects.Remove(s);
                s.Room = null; s.Block = null;
                s.Location = lair; s.District = d; s.InteractionLocation = lair;
                if (home != null)
                {
                    s.HomeStructure = home;
                }
                s.Task = ""; s.CyclesLeftInTask = 0; s.NextMigrationLocation = null;
                if (!d.DistrictArchitects.Contains(s))
                {
                    d.DistrictArchitects.Add(s);
                }
            }
        }

        static void Install(World w, Location lair, Architect a, string date)
        {
            int level = RankLevel[lair.Type];
            var old = lair.Government as Architect;
            // the master: whoever holds the nearest lair one rank up, else the calamity itself
            int r = Array.IndexOf(MasterOf, lair.Type);
            var master = w.AllLocations.Where(l => l != null && r >= 0 && r + 1 < MasterOf.Length && l.Type == MasterOf[r + 1] && l.Government is Architect g && g.IsAlive && g.IsCalamity && !g.Incapacitated)
                          .OrderBy(l => Math.Abs(l.X - lair.X) + Math.Abs(l.Z - lair.Z)).ThenBy(l => l.ID).Select(l => (Architect)l.Government).FirstOrDefault()
                         ?? w.Calamity[0];

            var from = a.Location;
            a.District?.DistrictArchitects.Remove(a);
            a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);   // (left behind in the old block's list, it dangled)
            a.Room = null; a.Block = null;
            if (a.Group != null)
            {
                a.Group.Architects.Remove(a);
                a.Group = null;
            }
            var d = lair.Districts[0];
            a.Location = lair; a.District = d; a.HomeLocation = lair; a.HomeDistrict = d; a.InteractionLocation = lair;
            a.HomeStructure = lair.AllStructures?.FirstOrDefault(s => s != null && s.Type == lair.Type && s.Rooms.Count > 0);
            a.NextMigrationLocation = null; a.MigrationReason = Loc.En("lair_succession.i_have_nothing_to_say_to");
            if (!d.DistrictArchitects.Contains(a))
            {
                d.DistrictArchitects.Add(a);
            }

            // exactly the lair's rank
            a.Level = level;
            a.CalamitySpawnTime = 2140000000;
            a.UpdateProficienciesToCurrentLevel();
            a.Strength = Math.Max(a.Strength, a.Level - 1); a.Dexterity = Math.Max(a.Dexterity, a.Level - 1); a.Agility = Math.Max(a.Agility, a.Level - 1);
            a.Endurance = Math.Max(a.Endurance, a.Level - 1); a.Focus = Math.Max(a.Focus, a.Level - 1);
            a.Master = master; a.MasterRelation = Relations[w.rnd.Next(Relations.Length)];
            a.IsCalamity = true;
            if (!a.OppositionTags.Contains("intruders"))
            {
                a.OppositionTags.Add("intruders");
            }
            a.Inventory.AddRange(w.LootTableMachine(Loc.En("lair_succession.bosstreasure") + Math.Round((double)(a.Level / 2), MidpointRounding.ToPositiveInfinity), true, a));
            if (!w.Calamity.Contains(a))
            {
                w.Calamity.Add(a);
            }
            lair.Government = a;
            a.Contacts.Add(master); master.Contacts.Add(a);

            w.HistoricalEvents.Add(new Event(Loc.En("lair_succession.answered_the_call_of_and_took", ("date", date), ("a", a.Name), ("T", (from != null ? " of " + from.Name : "")), ("calamity", w.Calamity[0].Name), ("lair", lair.Name), ("type", lair.Type), ("TB", (old != null ? old.Name + (" " + Loc.En("lair_succession.had_lost")) : Loc.En("lair_succession.that_had_stood_empty"))), ("masterRelation", a.MasterRelation), ("master", master.Name)),
                lair.Region, new EntityList<Entity>() { a, lair, master }));
        }
    }
}
