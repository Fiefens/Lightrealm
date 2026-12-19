using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class FactionGarrison
    {
        const double HalfYear = 290304000d / 2;

        // the faction whose fort or bastion this is, or null
        public static Faction Owner(Location l)
        {
            if (l == null || (l.Type != "fort" && l.Type != "bastion"))
            {
                return null;
            }
            var w = Game1.GameWorld;
            return w.AllFactions.FirstOrDefault(f => f != null && (f.Base == l || f.Outposts.Contains(l)))
                   ?? (l.Government as Group)?.HomeFaction;
        }

        public static int Wanted(Location l) => l.Type == "bastion" ? 10 : 7;   // fewer forts, each held by more (was 6 / 4)
        // playtest 12-09: forts (lesser faction holds) are for low levels, lightly armoured; bastions stay fierce
        public static int MinLevel(Location l) => l.Type == "bastion" ? 6 : 2;
        public static int TopLevel(Location l) => l.Type == "bastion" ? 10 : 5;

        public static void Ensure(District d)
        {
            var w = Game1.GameWorld;
            var l = d?.Location;
            var f = Owner(l);
            if (f == null || d != l.Districts.FirstOrDefault())
            {
                return;
            }
            if (l.GarrisonCycle != 0 && w.Cycle - l.GarrisonCycle < HalfYear)
            {
                return;
            }
            l.GarrisonCycle = Math.Max(1, w.Cycle);

            var members = new HashSet<Architect>(f.SatelliteGroups.Where(g => g != null).SelectMany(g => g.Architects));
            int have = d.DistrictArchitects.Count(a => a != null && a.IsAlive && !a.Bound && a.Level >= MinLevel(l) && (members.Contains(a) || a.HomeLocation == l));
            int need = Wanted(l) - have;
            if (need <= 0)
            {
                return;
            }

            var group = f.SatelliteGroups.FirstOrDefault(g => g != null && g.Base == l)
                        ?? f.SatelliteGroups.FirstOrDefault(g => g != null);

            // the garrison is real people, not conjured ones
            var home = l?.AllStructures?.Where(s => s != null && s.Rooms.Count > 0).OrderByDescending(s => s.Type == l.Type).ThenBy(s => s.ID).FirstOrDefault();
            int Month = ((int)Math.Round((decimal)(w.Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(w.Cycle / 290304000), MidpointRounding.ToZero);
            var names = new List<string>();
            foreach (var a in Recruits(f, l, d, members, need))
            {
                var from = a.Location;
                int level = Math.Max(a.Level, w.rnd.Next(MinLevel(l), TopLevel(l) + 1));
                // leave wherever they were
                a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);
                a.Room = null; a.Block = null;
                if (a.District != null && a.District != d)
                {
                    a.District.DistrictArchitects.Remove(a);
                }
                Game1.LoadedArchitects.Remove(a);
                if (a.Group != null && a.Group != group)
                {
                    a.Group.Architects.Remove(a);
                }
                a.Location = l; a.District = d; a.HomeLocation = l; a.HomeDistrict = d; a.HomeStructure = home;
                a.NextMigrationLocation = null; a.Task = ""; a.CyclesLeftInTask = 0;
                string was = string.IsNullOrEmpty(a.Profession) ? "" : a.Profession;
                a.Profession = "guard";
                a.Level = level;
                a.UpdateProficienciesToCurrentLevel();
                Kit(a, level, l.Type == "bastion");
                if (!a.OppositionTags.Contains("intruders"))
                {
                    a.OppositionTags.Add("intruders");
                }
                if (group != null && !group.Architects.Contains(a))
                {
                    group.Architects.Add(a);
                    a.Group = group;
                }
                if (!d.DistrictArchitects.Contains(a))
                {
                    d.DistrictArchitects.Add(a);
                }
                a.UpdateNames();
                names.Add(a.Name);
                string origin = from != null && from != l ? (" " + Loc.En("faction_garrison.left_and", ("from", from.Name), ("T", (was != "" && was != "guard" ? Loc.En("faction_garrison.where_they_were_a", ("was", was)) : "")))) : "";
                w.HistoricalEvents.Add(new Event($"({Month}/{Year}) {a.Name}{origin} took up arms in the garrison of {l.Name} for {f.Name}.", l.Region,
                    new EntityList<Entity>() { a, f, l }));
            }
            if (names.Count > 0)
            {
                w.HistoricalEvents.Add(new Event($"({Month}/{Year}) {f.Name} stationed {Game1.FormatAndList(names)} to hold {l.Name}.", l.Region,
                    new EntityList<Entity>() { f, l }));
            }
        }

        static List<Architect> Recruits(Faction f, Location l, District d, HashSet<Architect> members, int need)
        {
            var w = Game1.GameWorld;
            var party = w.GamePlayerAssociation?.ActiveParty?.Architects;
            var loaded = new HashSet<Architect>(Game1.LoadedArchitects.Where(a => a != null));
            var rulers = new HashSet<Entity>(w.AllLocations.Where(x => x?.Government != null).Select(x => x.Government));
            bool Able(Architect a) => a != null && a.IsAlive && !a.Bound && !a.Transient && !a.IsCalamity && !a.Incapacitated
                && (party == null || !party.Contains(a)) && !loaded.Contains(a) && a.Location != null && a.Location != l
                && a.Age >= 18 && a.Age <= 55 && a.Division == null && a.Profession != "trader" && !a.IsLoadedTrader
                && !rulers.Contains(a) && a.Race != null && w.HumanoidRaces.Contains(a.Race)
                && Quests.QuestGen.Free(a) && a.Group is not Party
                && a.Profession != "guard"   // already a guard
                // already posted to a fort or bastion
                && Owner(a.HomeLocation) == null;
            var picked = new List<Architect>();
            // faction members away from the fort (not on the current plan)
            var onPlan = new HashSet<Architect>(f.CurrentPlan?.PlanInitiators ?? Enumerable.Empty<Architect>());
            var own = members.Where(a => Able(a) && !onPlan.Contains(a)).OrderBy(a => a.ID).ToList();
            while (picked.Count < need && own.Count > 0) { int i = w.rnd.Next(own.Count); picked.Add(own[i]); own.RemoveAt(i); }
            if (picked.Count >= need)
            {
                return picked;
            }
            // folk of the land
            var civ = l.HomeCivilization;
            var towns = w.AllLocations.Where(x => x != null && x != l && w.SettlementTypes.Contains(x.Type) && x.Districts != null
                                                  && (civ == null || x.HomeCivilization == civ))
                         .OrderBy(x => Math.Abs(x.X - l.X) + Math.Abs(x.Z - l.Z)).ThenBy(x => x.ID).Take(6).ToList();
            foreach (var t in towns)
            {
                // the strongest few of each town are the ones who'd answer a call to arms
                var folk = t.Districts.SelectMany(x => x.DistrictArchitects).Where(a => Able(a) && !picked.Contains(a)).Distinct().OrderBy(a => a.ID).ToList();
                int take = Math.Min(need - picked.Count, Math.Max(0, folk.Count - 8) / 4);
                var best = folk.OrderByDescending(a => a.Strength + a.Agility + a.Endurance + a.Level * 2).ThenBy(a => a.ID).Take(Math.Max(take * 2, 0)).ToList();
                for (int k = 0; k < take && best.Count > 0; k++) { int i = w.rnd.Next(best.Count); picked.Add(best[i]); best.RemoveAt(i); }
                if (picked.Count >= need)
                {
                    break;
                }
            }
            return picked;
        }

        static readonly string[] Plate = { "helmet", "chestplate", "left gauntlet", "right gauntlet", "leggings", "left boot", "right boot" };
        static readonly HashSet<string> Armour = new() { "helmet", "chestplate", "left gauntlet", "right gauntlet", "leggings", "pauldrons", "left pauldron", "right pauldron", "greaves", "cuirass" };

        static void Kit(Architect a, int level, bool bastion)
        {
            var w = Game1.GameWorld;
            a.KitOutArchitect("generic" + Math.Min(10, level + (bastion ? 2 : 0)));
            // the generic kit adds armour without taking off what was worn
            for (int i = a.Clothing.Count - 1; i >= 0; i--)
            {
                var c = a.Clothing[i];
                if (c != null && a.Clothing.Skip(i + 1).Any(n => n != null && n.Type == c.Type))
                {
                    a.Clothing.RemoveAt(i);
                }
            }
            if (bastion)
            {
                // full plate in a strong metal
                var metal = w.GetRandomMaterialByStrength(w.Metals, Math.Min(16, level * 2 + 4));
                foreach (var piece in Plate)
                    if (!a.Clothing.Any(c => c?.Type == piece))
                    {
                        a.Clothing.Add(new Object(null, piece, new EntityList<Material>() { metal }, null));
                    }
            }
            else
            {
                // a fort guard keeps one piece of armour at most (the chestplate, else the helmet)
                string keep = a.Clothing.Any(c => c?.Type == "chestplate") ? "chestplate" : "helmet";
                a.Clothing.RemoveAll(c => c != null && Armour.Contains(c.Type) && c.Type != keep);
            }
            foreach (var weapon in new[] { a.MainHeldObject, a.OffHeldObject })
            {
                if (weapon == null)
                {
                    continue;
                }
                weapon.Rarity = !bastion ? "uncommon" : level >= 7 ? "epic" : "rare";
                weapon.ApplyImbuements(0);
            }
            a.Inventory.AddRange(w.LootTableMachine(!bastion ? "magictreasure12" : level >= 7 ? "magictreasure56" : "magictreasure34", true, a));
        }
    }
}
