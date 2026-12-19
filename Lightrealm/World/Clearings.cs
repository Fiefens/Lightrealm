using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class Clearings
    {
        public const string Type = "clearing";
        const int FirstReach = 2, BigReach = 3;

        public static bool Is(Location l) => l != null && l.Type == Type && l.ClearingCamp != NotAClearing;
        public const int NotAClearing = -1;

        static int Dist(int x1, int z1, int x2, int z2) => Math.Max(Math.Abs(x1 - x2), Math.Abs(z1 - z2));

        public static int Place(World w)
        {
            if (w?.WorldMap == null)
            {
                return 0;
            }
            var clearings = w.AllLocations.Where(Is).ToList();
            int made = 0;
            // each civilization's first settlement (where it started), if it still stands
            var first = new List<Location>();
            foreach (var civ in w.Civilizations.OrderBy(c => c.ID))
            {
                int i = civ.StartX + civ.StartZ * w.Width;
                var l = i >= 0 && i < w.WorldMap.Length ? w.WorldMap[i]?.Location : null;
                if (l != null && w.SettlementTypes.Contains(l.Type) && !first.Contains(l))
                {
                    first.Add(l);
                }
            }
            foreach (var t in first)
                if (!clearings.Any(c => Dist(c.X, c.Z, t.X, t.Z) <= FirstReach) && Make(w, t, FirstReach) is Location c)
                {
                    clearings.Add(c);
                    made++;
                }
            // settlements that grew big
            foreach (var t in w.AllLocations.Where(l => l != null && (l.Type == "town" || l.Type == "city")).OrderBy(l => l.ID).ToList())
            {
                int want = t.Type == "city" ? 2 : 1;
                int have = clearings.Count(c => Dist(c.X, c.Z, t.X, t.Z) <= BigReach);
                for (; have < want; have++)
                {
                    if (Make(w, t, BigReach) is not Location c)
                    {
                        break;
                    }
                    clearings.Add(c); made++;
                }
            }
            return made;
        }

        static Location Make(World w, Location t, int reach)
        {
            var spots = new List<Region>();
            for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (dx == 0 && dz == 0)
                    {
                        continue;
                    }
                    int x = t.X + dx, z = t.Z + dz;
                    if (x < 0 || z < 0 || x >= w.Width || z >= w.Length)
                    {
                        continue;
                    }
                    var r = w.WorldMap[x + z * w.Width];
                    if (r == null || r.Location != null || r.Biome == "void" || r.Biome == "ocean" || r.Biome == "ethereal"
                        || !string.IsNullOrEmpty(r.PortName) || (r.Units != null && r.Units.Count > 0))
                    {
                        continue;
                    }
                    spots.Add(r);
                }
            if (spots.Count == 0)
            {
                return null;
            }
            var at = spots[w.rnd.Next(spots.Count)];
            var c = new Location(Type, w.GetRace(""), 0, 0, 0, at.X, at.Z, t.HomeCivilization, at, "none");
            int roll = w.rnd.Next(100);
            c.ClearingKind = roll < 45 ? 0 : roll < 80 ? 1 : 2;   // a beast, a mercenary, nobody
            c.ClearingCamp = w.rnd.Next(2, 5) + w.rnd.Next(2, 5) * 7;
            w.AllLocations.Add(c);
            at.Location = c;
            return c;
        }

        public static Block CampBlock(District d)
            => Is(d?.Location) && d.DistrictMap.Count == 49 ? d.DistrictMap[Math.Clamp(d.Location.ClearingCamp, 0, 48)] : null;

        public static void Ensure(District d)
        {
            var l = d?.Location;
            if (!Is(l) || l.ClearingState != 0 || d != l.Districts.FirstOrDefault())
            {
                return;
            }
            var camp = CampBlock(d);
            if (camp == null)
            {
                return;
            }
            l.ClearingState = 1;
            var w = Game1.GameWorld;

            var wood = w.Woods.Count > 0 ? w.Woods[w.rnd.Next(w.Woods.Count)] : w.Glass;
            var chest = new Object(null, "chest", new EntityList<Material> { wood }, true, true, null, null, 8000, false, camp, null, null, false);
            chest.ContainedObjects.Add(Potion.Make(w));
            chest.ContainedObjects.AddRange(w.LootTableMachine("magictreasure12", false, null));
            camp.Objects.Add(chest);
            camp.Objects.Add(new Object(null, "bed", new EntityList<Material> { w.Cloths.Count > 0 ? w.Cloths[w.rnd.Next(w.Cloths.Count)] : wood }, true, false, null, null, 3000, false, camp, null, null, false));
            for (int i = w.rnd.Next(2, 4); i > 0; i--)
                camp.Objects.Add(new Object(null, "log", new EntityList<Material> { wood }, null) { Block = camp });

            Architect a = null;
            string sex = Game1.Sexes[w.rnd.Next(2)];
            if (l.ClearingKind == 0 && w.WildRaces.Count > 0)
            {
                // one of the three smallest, least armoured wild creatures of this world
                var small = w.WildRaces.Where(r => r != null)
                    .OrderBy(r => Math.Max(0, Game1.AnimalSizes.IndexOf(r.Size))).ThenBy(r => r.NaturalArmor).ThenBy(r => r.ID).Take(3).ToList();
                a = new Architect("", sex, small[w.rnd.Next(small.Count)], w.rnd.Next(2, 9), "beast", new EntityList<Object>(), l, d, null, "", 1, false);
                a.Name = w.GenerateUniqueArchitectName(a);
                a.NaturalArmor = 0;   // (planning doc) a starter beast has no natural armour
            }
            else if (l.ClearingKind == 1)
            {
                var race = l.HomeCivilization?.PrimaryInhabitantRace ?? (w.HumanoidRaces.Count > 0 ? w.HumanoidRaces[w.rnd.Next(w.HumanoidRaces.Count)] : null);
                if (race != null)
                {
                    a = new Architect("", sex, race, w.rnd.Next(18, 40), "mercenary", new EntityList<Object>(), l, d, null, "", 1, false);
                    a.Name = w.GenerateUniqueArchitectName(a);
                    a.Location = l; a.District = d;
                    a.KitOutArchitect("generic1");
                    a.QuickYield = true;
                    a.CourageValue = 0;
                }
            }
            if (a != null)
            {
                a.Location = l; a.District = d; a.HomeLocation = l; a.HomeDistrict = d;
                if (!a.OppositionTags.Contains("intruders"))
                {
                    a.OppositionTags.Add("intruders");
                }
                a.MigrationReason = Loc.En("clearings.i_m_not_headed_anywhere_in");
                if (!d.DistrictArchitects.Contains(a))
                {
                    d.DistrictArchitects.Add(a);
                }
            }
        }

        public static IEnumerable<Architect> Holders(Location l, District d, IList<Architect> party)
            => d.DistrictArchitects.Concat(d.IsLoaded ? Game1.LoadedArchitects.Where(a => a != null && a.District == d) : Enumerable.Empty<Architect>()).Distinct()
                .Where(a => a != null && a.HomeLocation == l && a.IsAlive && !a.Bound
                && !party.Any(p => p != null && (p.ArchitectsWhoSurrenderedToMe.Contains(a) || a.ArchitectsWhoISurrenderedTo.Contains(p))));

        public static void Tick()
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || party.Count == 0)
            {
                return;
            }
            for (int i = 0; i < party.Count; i++)
            {
                var p = party[i];
                var l = p?.Location;
                if (!Is(l) || l.ClearingState != 1 || !p.IsAlive || p.District == null || !p.District.IsLoaded || p.Room != null)
                {
                    continue;
                }
                var camp = CampBlock(p.District);
                if (camp == null || p.Block != camp)
                {
                    continue;
                }
                if (Holders(l, p.District, party).Any())
                {
                    continue;
                }
                Claim(l, party);
                return;
            }
        }

        static void Claim(Location l, IList<Architect> party)
        {
            l.ClearingState = 2;
            var here = party.Where(p => p != null && p.IsAlive && p.Location == l).ToList();
            if (here.Count == 0)
            {
                return;
            }
            foreach (var p in here)
            {
                if (p.Level >= 1 || !Realms.RealmRules.MayLevelUp(p))
                {
                    continue;
                }
                p.Level++;
                p.SpendableLevels++;
                Fx.DiamondFx.LevelUp(p);
                Realms.Realmwalker.OnLevelUp(p);
                p.AnnounceToParty(Loc.S("clearings.first_level", ("name", p.Name)), Color.PaleGoldenrod, new EntityList<Entity>() { p });
            }
        }

        public static Color MapTint(Location l) => l.ClearingState == 2 ? new Color(130, 130, 130) : Color.White;
    }
}
