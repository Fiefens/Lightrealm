using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class TutorialWorld
    {
        public class Camp
        {
            public Region Region;
            public Location Location;
            public District District;
            public Architect Player, Head, Shiba, Bandit;
            public Structure Storehouse, Shrine, Stall, Library, Den;
            public Object Tome;
            public Block Start;
            public List<Object> Rack = new List<Object>(), Stock = new List<Object>();
            public HashSet<Entity> All = new HashSet<Entity>();
        }

        public const int PlayerX = 1, HeadX = 2, ShrineX = 5, Row = 3;
        public static readonly (int X, int Z) StallAt = (2, 5), LibraryAt = (3, 1), DenAt = (5, 6);

        static Block At(District d, int x, int z) => d.DistrictMap[x + z * 7];

        static Material Pick(World w, EntityList<Material> list, int maxIndex = int.MaxValue) => list.Count == 0 ? null : list[w.rnd.Next(Math.Min(list.Count, maxIndex))];

        public static Camp Build(World w)
        {
            var c = new Camp();
            var humanoids = w.HumanoidRaces.Where(r => r != null && r.Name != "shiba" && r.Name != "debtshiba").ToList();
            var race = humanoids.Count > 0 ? humanoids[w.rnd.Next(humanoids.Count)] : w.GetRace("archaix");
            var stone = Pick(w, w.Stones) ?? w.Stones[0];
            var wood = Pick(w, w.Woods) ?? stone;
            var metal = Pick(w, w.Metals, 8) ?? stone;
            w.GameMode = "chronicle";

            c.Region = new Region("plains", 100, 0, 0, 0, w);
            c.Location = new Location("camp", race, 0, 0, 0, 0, 0, w.Civilizations.FirstOrDefault(), c.Region, "");
            c.District = c.Location.Districts[0];
            c.All.Add(c.Location); c.All.Add(c.District);

            // you: no weapon yet (it's in the storehouse)
            var me = new Architect("", w.rnd.Next(2) == 0 ? "male" : "female", race, 20, "adventurer", new EntityList<Object>(), c.Location, c.District, null, "", 1, false);
            me.PlayingTutorial = true;
            me.PopulateSelf(true);
            me.Name = w.GenerateUniqueArchitectName(me);
            me.UpdateNames();
            if (me.MainHeldObject != null && me.MainHeldObject.IsWeapon && !me.BodyParts.Contains(me.MainHeldObject))
            {
                me.MainHeldObject = null;
            }
            if (me.OffHeldObject != null && me.OffHeldObject.IsWeapon && !me.BodyParts.Contains(me.OffHeldObject))
            {
                me.OffHeldObject = null;
            }
            me.Inventory.RemoveAll(o => o != null && o.IsWeapon);
            me.CompanionColor = Game1.Colors[w.rnd.Next(Game1.Colors.Count)];
            w.GamePlayerAssociation = new Association(new EntityList<Architect>() { me }, "adventurer", me, c.Location, true);
            me.Group = w.GamePlayerAssociation.ActiveParty;
            Game1.MostRecentPartyTurnArchitect = me;
            Game1.TheChosenOne = me;
            c.Player = me;

            c.District.Load();
            Game1.LoadedArchitects.Add(me);
            Place(me, At(c.District, PlayerX, Row), null);
            c.Start = me.Block;
            me.SpendableLevels = 1;   // (a soul to spend)

            // the camp head's block
            var headBlock = At(c.District, HeadX, Row);
            for (int i = 0; i < 3; i++) { var log = new Object(null, "log", new EntityList<Material> { wood }, null) { Block = headBlock }; headBlock.Objects.Add(log); c.All.Add(log); }

            c.Storehouse = new Structure("house", new EntityList<Object>(), new EntityList<Room>(), headBlock, new EntityList<Material>() { wood }, new List<string>(), new List<string>() { "candles" }, 3, 0, 0);
            headBlock.Structures.Add(c.Storehouse);
            var store = new Room(c.Storehouse, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>());
            c.Storehouse.Rooms.Add(store);
            store.Objects.Add(new Object(null, "exit door", new EntityList<Material>() { wood }, null));
            foreach (var type in new[] { "shortsword", "spear", "mace" })
            {
                var o = new Object(null, type, new EntityList<Material>() { metal }, null);
                store.Objects.Add(o); c.Rack.Add(o); c.All.Add(o);
            }
            Rename(w, c.Storehouse, Loc.T("tutorial.name.storehouse"));
            c.All.Add(c.Storehouse); c.All.Add(store);

            c.Head = new Architect(null, w.rnd.Next(2) == 0 ? "male" : "female", race, 40, "leader", new EntityList<Object>(), c.Location, c.District, headBlock, "", 3, false);
            c.Head.Name = w.GenerateUniqueArchitectName(c.Head);
            c.Head.TutorialSickness = true;
            c.Head.PopulateSelf(true);
            c.Head.UpdateNames();
            Place(c.Head, headBlock, null);

            var shibaRace = w.GetRace("shiba");
            if (shibaRace != null)
            {
                var denBlock = At(c.District, DenAt.X, DenAt.Z);
                c.Den = OneRoom(c, "cave", denBlock, stone, Loc.T("tutorial.name.den"));
                c.Den.Rooms[0].Objects.Add(new Object(null, "potion of mending", new EntityList<Material>() { w.Glass }, null));
                c.Shiba = new Architect(null, "female", shibaRace, 6, "shiba", new EntityList<Object>(), c.Location, c.District, denBlock, "", 1, false);
                c.Shiba.Name = w.GenerateUniqueArchitectName(c.Shiba);
                c.Shiba.TutorialSickness = true;
                c.Shiba.PopulateSelf(false);
                c.Shiba.UpdateNames();
                Place(c.Shiba, denBlock, c.Den.Rooms[0]);   // (she's wandered off)
            }

            // a stall, and a purse that covers any one thing on it
            c.Stall = OneRoom(c, "market", At(c.District, StallAt.X, StallAt.Z), wood, Loc.T("tutorial.name.stall"));
            foreach (var type in new[] { "potion of might", "potion of stoneskin", "potion of swiftness", "hood" })
            {
                var o = new Object(null, type, new EntityList<Material>() { type.StartsWith("potion") ? w.Glass : w.Cloths.OrderBy(m => m.Rarity).ThenBy(m => m.ID).First() }, null);
                c.Stall.Rooms[0].Objects.Add(o); c.Stock.Add(o); c.All.Add(o);
            }
            Object Fragment() => new Object(null, "fragment", new EntityList<Material>() { w.Vitalium }, null) { Owner = me };
            int purse = Math.Clamp((int)Math.Ceiling(c.Stock.Max(o => o.Value()) / (double)Math.Max(1, Fragment().Value())) + 2, 6, 120);
            for (int i = 0; i < purse; i++)
            {
                me.Inventory.Add(Fragment());
            }

            // the reading room, and a spell worth having
            c.Library = OneRoom(c, "library", At(c.District, LibraryAt.X, LibraryAt.Z), wood, Loc.T("tutorial.name.library"));
            c.Tome = Tomes.Make(w.AllSpells.First(e => e.Metadata == "water bolt"));
            c.Library.Rooms[0].Objects.Add(new Object(null, "table", new EntityList<Material>() { wood }, null));
            c.Library.Rooms[0].Objects.Add(c.Tome);
            c.All.Add(c.Tome);

            // the old shrine further east, and the bandit in it
            var shrineBlock = At(c.District, ShrineX, Row);
            c.Shrine = new Structure("shrine", new EntityList<Object>(), new EntityList<Room>(), shrineBlock, new EntityList<Material>() { stone }, new List<string>(), new List<string>() { "candles" }, 3, 0, 0);
            shrineBlock.Structures.Add(c.Shrine);
            var hall = new Room(c.Shrine, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>());
            c.Shrine.Rooms.Add(hall);
            hall.Objects.Add(new Object(null, "exit door", new EntityList<Material>() { stone }, null));
            c.All.Add(c.Shrine); c.All.Add(hall);

            c.Bandit = new Architect(null, w.rnd.Next(2) == 0 ? "male" : "female", race, 30, "mercenary", new EntityList<Object>(), c.Location, c.District, shrineBlock, "", 1, false);
            c.Bandit.Name = w.GenerateUniqueArchitectName(c.Bandit);
            c.Bandit.OppositionTags.Add("alllife");
            c.Bandit.KitRolled = true;          // (a plain fighter: no path, no tricks)
            c.Bandit.TutorialSickness = true;   // (held still until you walk in: Tutorial.Update)
            c.Bandit.PopulateSelf(true);
            c.Bandit.UpdateNames();
            if (c.Bandit.MainHeldObject == null || !c.Bandit.MainHeldObject.IsWeapon)
            {
                var club = new Object(null, "shortsword", new EntityList<Material>() { Pick(w, w.Metals, 4) ?? metal }, null);
                c.Bandit.MainHeldObject = club; club.Owner = c.Bandit;
            }
            c.Bandit.Energy = c.Bandit.MaxEnergy;
            Place(c.Bandit, shrineBlock, hall);
            c.Bandit.PinDistance(me);   // (distance 0 once you share the room)

            foreach (var a in new[] { c.Head, c.Shiba, c.Bandit })
            {
                if (a != null)
                {
                    Game1.LoadedArchitects.Add(a);
                    c.All.Add(a);
                    me.KnownArchitects.Add(a);   // (the companion calls them by name)
                    a.UpdateNames();
                }
            }
            c.All.Add(me);
            return c;
        }

        static Structure OneRoom(Camp c, string type, Block b, Material m, string name)
        {
            var s = new Structure(type, new EntityList<Object>(), new EntityList<Room>(), b, new EntityList<Material>() { m }, new List<string>(), new List<string>() { "candles" }, 3, 0, 0);
            b.Structures.Add(s);
            var r = new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>());
            s.Rooms.Add(r);
            r.Objects.Add(new Object(null, "exit door", new EntityList<Material>() { m }, null));
            Rename(Game1.GameWorld, s, name);
            c.All.Add(s); c.All.Add(r);
            return s;
        }

        static void Place(Architect a, Block b, Room r)
        {
            a.Block = b; a.Room = r;
            if (r != null)
            {
                r.Architects.Add(a);
            }
            else
            {
                b.Architects.Add(a);
            }
        }

        static void Rename(World w, Structure s, string name)
        {
            foreach (var key in w.UniqueNameCatalogue.Where(p => p.Value == s).Select(p => p.Key).ToList()) w.UniqueNameCatalogue.Remove(key);
            s.Name = name;
            s._referredToNames.Clear();
            s.AddReferredToName(name);
        }

        public static void Clear(World w, Camp c)
        {
            if (w == null || c == null)
            {
                return;
            }
            foreach (var room in c.District.DistrictMap.SelectMany(b => b.Structures).SelectMany(s => s.Rooms))
            {
                c.All.Add(room);
                foreach (var o in room.Objects) c.All.Add(o);
            }
            foreach (var b in c.District.DistrictMap) { c.All.Add(b); foreach (var s in b.Structures) c.All.Add(s); foreach (var a in b.Architects) c.All.Add(a); }
            foreach (var a in c.All.OfType<Architect>().ToList())
            {
                c.All.Add(a);
                foreach (var o in a.Inventory)
                {
                    if (o != null)
                    {
                        c.All.Add(o);
                    }
                }
                foreach (var o in a.BodyParts)
                {
                    if (o != null)
                    {
                        c.All.Add(o);
                    }
                }
            }

            foreach (var key in w.UniqueNameCatalogue.Where(p => p.Value != null && c.All.Contains(p.Value)).Select(p => p.Key).ToList()) w.UniqueNameCatalogue.Remove(key);
            w.HistoricalEvents.RemoveAll(e => e != null && (e.Region == c.Region || (e.Entities?.Any(x => x != null && c.All.Contains(x)) ?? false)));
            foreach (var a in c.All.OfType<Architect>()) { w.AllHistoricalArchitects.Remove(a); w.Legends.Remove(a); }
            w.AllLocations.Remove(c.Location);
            w.SubjectsToWriteAbout.Remove(c.Location);
            foreach (var e in c.All) w.SubjectsToWriteAbout.Remove(e);

            Game1.LoadedArchitects = new List<Architect>();
            c.District.IsLoaded = false;
            if (Game1.LastLoadedDistrict == c.District)
            {
                Game1.LastLoadedDistrict = null;
            }
            w.GamePlayerAssociation = null;
            Game1.MostRecentPartyTurnArchitect = null;
            Game1.TheChosenOne = null;
            Game1.Announcements.Clear();
            w.Drift = null;
        }

        public static List<string> Leftovers(World w, Camp c)
        {
            var bad = new List<string>();
            foreach (var p in w.UniqueNameCatalogue)
            {
                if (p.Value != null && c.All.Contains(p.Value))
                {
                    bad.Add("name: " + p.Key);
                }
            }
            foreach (var e in w.HistoricalEvents)
            {
                if (e != null && (e.Region == c.Region || (e.Entities?.Any(x => x != null && c.All.Contains(x)) ?? false)))
                {
                    bad.Add("history: " + e.EventData);
                }
            }
            foreach (var a in w.AllHistoricalArchitects)
            {
                if (c.All.Contains(a))
                {
                    bad.Add("historical: " + a.Name);
                }
            }
            if (w.AllLocations.Contains(c.Location))
            {
                bad.Add("location listed");
            }
            foreach (var a in Game1.LoadedArchitects)
            {
                if (c.All.Contains(a))
                {
                    bad.Add("loaded: " + a.Name);
                }
            }
            return bad;
        }
    }
}
