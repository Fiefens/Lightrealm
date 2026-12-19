using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class Homes
    {
        static World W => Game1.GameWorld;

        static readonly HashSet<string> LegendTypes = new() { "hunter", "adventurer", "assassin", "rogue", "artisan", "diplomat", "enchanter" };

        // Someone a story could be about
        public static bool IsNotable(Architect a)
        {
            if (a == null || !a.IsAlive || a.Bound || a.Transient || a.IsCalamity || (W?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true) || !W.HumanoidRaces.Contains(a.Race))
            {
                return false;
            }
            bool leads = (a.Location != null && a.Location.Government == a) || (a.Group != null && a.Group.Leader == a);
            return leads || LegendTypes.Contains(a.Profession ?? "") || a.Level >= 5 || a.Reputation >= 60;
        }

        public static bool VeryNotable(Architect a)
        {
            if (a == null || a.Transient || a.IsCalamity || !W.HumanoidRaces.Contains(a.Race))
            {
                return false;
            }
            bool led = (a.Location != null && a.Location.Government == a) || (a.Group != null && a.Group.Leader == a) || a.HomeStructure != null;
            return led || LegendTypes.Contains(a.Profession ?? "") || a.Level >= 7 || a.Reputation >= 80;
        }

        static IEnumerable<Architect> Residents(Location l) =>
            l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.Location == l).Distinct().OrderBy(a => a.ID);

        public static void Assign(Location l)
        {
            if (l?.AllStructures == null || l.Districts == null || W == null)
            {
                return;
            }
            var houses = l.AllStructures.Where(s => s != null && s.Type == "big house").OrderBy(s => s.ID).ToList();
            if (houses.Count == 0)
            {
                return;
            }
            List<Architect> candidates = null;
            foreach (var h in houses)
            {
                if (h.Owner is Faction)
                {
                    continue; // (a faction's house: Drift/FactionLife.cs)
                }
                var owner = h.Owner as Architect;
                if (owner != null && owner.IsAlive && owner.HomeStructure == h)
                {
                    continue;
                }
                // an heir only when the owner has died (someone who just moved out passes nothing on)
                Architect heir = owner != null && !owner.IsAlive ? HeirOf(owner, l) : null;
                Architect next = heir;
                if (next == null)
                {
                    candidates ??= Residents(l).Where(a => IsNotable(a) && a.HomeStructure == null).ToList();
                    next = candidates.OrderByDescending(Standing).ThenBy(a => a.ID).FirstOrDefault();
                }
                if (next == null)
                {
                    if (owner != null && !owner.IsAlive)
                    {
                        h.Owner = null;
                        Rename(h, null);
                    }
                    continue;
                }
                candidates?.Remove(next);
                Give(h, next, heir != null ? owner : null, l);
            }
        }

        static int Standing(Architect a) =>
            ((a.Location?.Government == a) ? 1000 : 0) + ((a.Group?.Leader == a) ? 500 : 0) + (LegendTypes.Contains(a.Profession ?? "") ? 200 : 0) + a.Level * 20 + a.Reputation;

        static Architect HeirOf(Architect dead, Location l)
        {
            if (dead.Spouse != null && dead.Spouse.IsAlive && dead.Spouse.Location == l && dead.Spouse.HomeStructure == null)
            {
                return dead.Spouse;
            }
            return Residents(l).Where(a => a.IsAlive && a.HomeStructure == null && (a.Mother == dead || a.Father == dead)).OrderBy(a => a.ID).FirstOrDefault();
        }

        static void Give(Structure h, Architect to, Architect inheritedFrom, Location l)
        {
            var old = h.Owner as Architect;
            if (old != null && old.HomeStructure == h)
            {
                old.HomeStructure = null;
            }
            h.Owner = to;
            to.HomeStructure = h;
            Rename(h, to);
            int year = (int)Math.Round(W.Cycle / 290304000);
            string date = Event.Stamp();
            if (inheritedFrom != null)
            {
                W.HistoricalEvents.Add(new Event(Loc.En("homes.inherited_in_from", ("date", date), ("to", to.Name), ("base", Base(h)), ("l", l.Name), ("inheritedFrom", inheritedFrom.Name)), l.Region, new EntityList<Entity>() { to, h, inheritedFrom }));
            }
            else
            {
                W.HistoricalEvents.Add(new Event(Loc.En("homes.made_in_their_home", ("date", date), ("to", to.Name), ("base", Base(h)), ("l", l.Name)), l.Region, new EntityList<Entity>() { to, h }));
            }
            Keepsake(h, to, l);
        }

        public static List<Object> Plunder(Architect thief, int x, int z, int most)
        {
            var taken = new List<Object>();
            if (W == null || thief == null)
            {
                return taken;
            }
            int year = (int)Math.Round(W.Cycle / 290304000);
            var near = W.AllLocations.Where(l => l?.Region != null && l.Districts != null && Math.Abs(l.Region.X - x) + Math.Abs(l.Region.Z - z) <= 14)
                                     .OrderBy(l => Math.Abs(l.Region.X - x) + Math.Abs(l.Region.Z - z)).ThenBy(l => l.ID).ToList();
            foreach (var l in near)
            {
                if (taken.Count >= most)
                {
                    break;
                }
                // keepsakes in big houses first, then what notables carry, then the prism's pieces
                foreach (var h in l.AllStructures.Where(s => s?.Type == "big house" && s.Owner is Architect).OrderBy(s => s.ID))
                {
                    if (taken.Count >= most)
                    {
                        break;
                    }
                    var item = h.HistoricalObjects.Where(o => o != null && o.Name != null).OrderBy(o => o.ID).FirstOrDefault();
                    if (item == null)
                    {
                        continue;
                    }
                    h.HistoricalObjects.Remove(item);
                    Taken(item, thief, (Architect)h.Owner, Loc.En("homes.from_in", ("h", h.Name), ("l", l.Name)), l, year, taken);
                }
                if (taken.Count < most && l.Prism != null)
                {
                    var piece = l.Prism.HistoricalObjects.Where(o => o != null && o.Name != null).OrderBy(o => o.ID).FirstOrDefault();
                    if (piece != null)
                    {
                        l.Prism.HistoricalObjects.Remove(piece);
                        Taken(piece, thief, l.Government as Architect, Loc.En("homes.from_the_prism_of", ("l", l.Name)), l, year, taken);
                    }
                }
            }
            return taken;
        }

        static void Taken(Object item, Architect thief, Architect from, string where, Location l, int year, List<Object> taken)
        {
            item.AddProvenance(Loc.En("homes.taken_by_year_and_carried_off", ("where", where), ("thief", thief.Name), ("year", year)));
            if (from != null && from.IsAlive)
            {
                from.Grievances.Add((thief.ID, $"{thief.Name} stole {item.Name}, {(from.HomeStructure != null ? Loc.En("homes.a_treasure_of_my_house") : Loc.En("homes.what_was_mine"))}."));
            }
            W.HistoricalEvents.Add(new Event($"{Event.Stamp()} {thief.Name} plundered {item.Name} {where}.", l.Region, new EntityList<Entity>() { thief, item, l }).Typed("plunder", thief));
            taken.Add(item);
        }

        // the house's own name, without the owner
        public static string Base(Structure h) => string.IsNullOrEmpty(h.BaseName) ? h.Name : h.BaseName;

        static void Rename(Structure h, Architect owner)
        {
            if (string.IsNullOrEmpty(h.BaseName))
            {
                h.BaseName = h.Name;
            }
            h.Name = owner == null ? h.BaseName : $"{h.BaseName}, {owner.Name}'s house";
        }

        static void Keepsake(Structure h, Architect owner, Location l)
        {
            if (h.HistoricalObjects.Any(o => o.Owner == owner))
            {
                return;
            }
            var own = owner.Inventory.Where(o => o != null && o.Name != null && !o.IsBodyPart && o.Type != "fragment").OrderBy(o => o.ID).FirstOrDefault();
            int year = (int)Math.Round(W.Cycle / 290304000);
            if (own != null)
            {
                owner.Inventory.Remove(own);
                own.Owner ??= owner;
                own.AddProvenance(Loc.En("homes.kept_at_in_by_year", ("base", Base(h)), ("l", l.Name), ("owner", owner.Name), ("year", year)));
                h.HistoricalObjects.Add(own);
                return;
            }
            string surname = owner.Name.Contains(' ') ? owner.Name.Substring(owner.Name.LastIndexOf(' ') + 1) : owner.Name;
            var types = new[] { "small chalice", "big chalice", "urn", "amulet", "longsword", "shield", "jar", "chest" };
            var metal = W.Metals.Count > 0 ? W.Metals[W.rnd.Next(W.Metals.Count)] : W.Vitalium;
            var heirloom = new Object("", types[W.rnd.Next(types.Length)], new EntityList<Material>() { metal }, owner);
            heirloom.Name = Naming.Unique(W, Naming.Kind.Item, heirloom, W.rnd);
            heirloom.UpdateNames(true, null, false);
            heirloom.Owner = owner;
            heirloom.AddProvenance(Loc.En("homes.an_heirloom_of_the_family_kept", ("surname", surname), ("base", Base(h)), ("l", l.Name)));
            h.HistoricalObjects.Add(heirloom);
        }
    }

    public static class Tombs
    {
        public static bool IsTomb(Structure s) => s?.Block?.District?.Location?.Type == "tomb";

        public static List<Room> CryptRooms(Structure s)
        {
            if (!IsTomb(s))
            {
                return null;
            }
            var c = s.Rooms.Where(r => r != null && r.IsCrypt).ToList();
            return c.Count > 0 ? c : null;
        }

        public static void AddCrypts(Structure s)
        {
            if (!IsTomb(s) || s.Rooms.Count == 0 || s.Rooms.Any(r => r.IsCrypt))
            {
                return;
            }
            var civ = s.Block.District.Location.HomeCivilization;
            var stone = civ?.CulturalStone ?? Game1.GameWorld.Stones.First();
            var halls = s.Rooms.ToList();
            foreach (var hall in halls)
            {
                var crypt = new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>()) { IsCrypt = true };
                s.Rooms.Add(crypt);
                var down = new Door(hall, crypt, "down", null, "staircase", new EntityList<Material> { stone }, false, false, null, null, 255, false, hall.NumberOfDoors(), s.Block, s, hall);
                hall.Objects.Add(down);
                var up = new Door(crypt, hall, "up", null, "staircase", new EntityList<Material> { stone }, false, false, null, null, 255, false, crypt.NumberOfDoors(), s.Block, s, crypt);
                crypt.Objects.Add(up);
                // the furnishings of a burial vault
                void Add(string type) { var o = new Object(null, type, new EntityList<Material> { stone }, null) { Room = crypt, Block = s.Block }; crypt.Objects.Add(o); }
                Add("altar");
                for (int i = Game1.GameWorld.rnd.Next(1, 4); i > 0; i--) Add(Game1.GameWorld.rnd.Next(2) == 0 ? "urn" : "big urn");
                if (Game1.GameWorld.rnd.Next(3) == 0)
                {
                    Add("pedestal");
                }
            }
        }
    }
}
