using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class ExtraPlaces
    {
        static World W => Game1.GameWorld;

        // the new items
        public static readonly string[] CultKinds = { "elixir of fervor", "elixir of the unseen", "elixir of iron faith" };
        public const string GroveKind = "potion of the grove";
        public const string VineOutfit = "vine outfit";
        public const string ShrineName = "Cult shrine", GroveAltarName = "Grove altar";
        public static readonly string[] SoftGrenades = { "fire grenade", "vine grenade" };

        public static bool WearsVines(Architect a) => a?.Clothing != null && a.Clothing.Any(o => o != null && o.Type == VineOutfit);

        static Object Make(string type) => new Object(null, type, new EntityList<Material> { W.Glass }, null);

        public static Object MakeVineOutfit()
        {
            var fiber = W.Fibers.FirstOrDefault(m => m.Color == "green") ?? W.Fibers[0];
            return new Object(null, VineOutfit, new EntityList<Material> { fiber }, null) { DyedColor = "limegreen" };
        }

        // load
        // District.Load (end): stock this place by its kind
        public static void OnDistrictLoad(District d)
        {
            var l = d?.Location;
            if (l == null || W == null)
            {
                return;
            }
            // every druid wears the vines (any druid here, whatever the place)
            try { foreach (var a in Locals(d).Where(a => (a?.HomeLocation?.HomeCivilization?.Type == "druid") && W.HumanoidRaces.Contains(a.Race))) DressInVines(a); } catch { }
            try
            {
                switch (l.Type)
                {
                    case "monastery": Monastery(d); break;
                    case "preserve": Preserve(d); break;
                    case "hoard": Hoard(d); break;
                    case "commune": Commune(d); break;
                    case "cove": Pirates.Cove(d); break;
                }
            }
            catch (Exception ex) { Console.WriteLine("[extraplaces] " + l.Type + ": " + ex.Message); }
        }

        public static void OnDistrictUnload(District d)
        {
            if (d?.Location == null || (d.Location.Type != "hoard" && d.Location.Type != "commune"))
            {
                return;
            }
            foreach (var t in Blocks(d).SelectMany(b => b.Objects).Concat(Rooms(d).SelectMany(r => r.Objects)).Where(o => o != null && o.Fixture && Traps.IsTrap(o)))
                t.AwareArchitects.Clear();
        }

        public static bool KnowsTrap(Architect a, Object trap)
        {
            if (trap == null || !trap.Fixture || a?.Location == null)
            {
                return false;
            }
            var l = (trap.Room?.Structure?.Block ?? trap.Block)?.District?.Location;
            return l != null && (l.Type == "hoard" || l.Type == "commune") && a.Location == l && a.Location.HomeCivilization == l.HomeCivilization
                   && W.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) != true;
        }

        // the people of this place (its civilization's, loaded or living here)
        static List<Architect> Locals(District d) => d.DistrictArchitects.Concat(Game1.LoadedArchitects)
            .Where(a => a != null && a.IsAlive && a.District == d && a.Location?.HomeCivilization != null && a.Location.HomeCivilization == d.Location.HomeCivilization
                        && W.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) != true)
            .Distinct().OrderBy(a => a.ID).ToList();

        static IEnumerable<Block> Blocks(District d) => d.DistrictMap.Where(b => b != null);
        static IEnumerable<Room> Rooms(District d) => Blocks(d).SelectMany(b => b.Structures ?? new EntityList<Structure>()).SelectMany(s => s.Rooms);

        static void TopUp(EntityList<Object> into, string type, int want, Func<Object> make)
        {
            for (int i = into.Count(o => o != null && o.Type == type); i < want; i++) into.Add(make());
        }

        // monastery
        static void Monastery(District d)
        {
            string kind = CultKinds[Math.Abs(d.Location.HomeCivilization?.ID ?? 0) % CultKinds.Length];
            var near = Blocks(d).Where(b => b.Structures != null && b.Structures.Any(s => s.Type == "monastery")).ToList();
            var spots = Blocks(d).Where(b => !near.Contains(b) && near.Any(m => Math.Abs(m.X - b.X) <= 1 && Math.Abs(m.Z - b.Z) <= 1)).OrderBy(b => b.ID).Take(4).ToList();
            if (spots.Count == 0)
            {
                spots = Blocks(d).OrderBy(b => b.ID).Take(2).ToList();
            }
            foreach (var b in spots)
            {
                var shrine = b.Objects.FirstOrDefault(o => o != null && o.Type == "altar" && o.Name == ShrineName);
                if (shrine == null)
                {
                    shrine = new Object(ShrineName, "altar", new EntityList<Material> { W.Stones[0] }, null) { Fixture = true };
                    b.Objects.Add(shrine);
                }
                TopUp(shrine.ContainedObjects, kind, 3, () => Make(kind));
            }
            // cultists fight with their fists
            foreach (var c in Locals(d))
            {
                foreach (var h in new[] { c.MainHeldObject, c.OffHeldObject })
                    if (h != null && h.IsWeapon && !c.BodyParts.Contains(h))
                    {
                        c.Inventory.Add(h);
                    }
                if (c.MainHeldObject != null && c.MainHeldObject.IsWeapon && !c.BodyParts.Contains(c.MainHeldObject))
                {
                    c.MainHeldObject = null;
                }
                if (c.OffHeldObject != null && c.OffHeldObject.IsWeapon && !c.BodyParts.Contains(c.OffHeldObject))
                {
                    c.OffHeldObject = null;
                }
                c.Inventory.RemoveAll(o => o != null && o.IsWeapon);   // (kept off the floor: nothing to arm themselves with)
                c.IsThrower = false;
            }
        }

        public static void Took(Architect by, string commandId, List<Entity> subjects)
        {
            if (by == null || subjects == null || by.District?.Location?.Type != "monastery")
            {
                return;
            }
            var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || !party.Contains(by) || by.HideValue > 0)
            {
                return;
            }
            bool fromShrine = commandId == "take_item_from" && subjects.Count > 1 && subjects[1] is Object s && s.Name == ShrineName
                           || commandId == "pick_up_item" && subjects.Count > 0 && subjects[0] is Object o && CultKinds.Contains(o.Type) && (by.Room == null);
            if (!fromShrine)
            {
                return;
            }
            var cultists = Locals(by.District).Where(a => Game1.LoadedArchitects.Contains(a)).ToList();
            var witness = cultists.FirstOrDefault(a => a.Block == by.Block && a.UnconsciousCycles == 0 && a.BlindCycles == 0);
            if (witness == null)
            {
                return;
            }
            foreach (var c in cultists)
            {
                c.SetOpinion(by.ArchitectILookLike ?? by, -247, "anger");
                c.Task = "killtarget"; c.TargetArchitect = by; c.CyclesLeftInTask = 1000; c.CombatCycles = 100;
                c.Target = (by.Location, by.District, by.Block, by.Room);
            }
            witness.AnnounceToParty(Loc.S("extra_places.shrine_theft", ("witness", Game1.Capitalize(witness.ReferredToNames[0]))), Color.Red, new EntityList<Entity>() { witness, by });
        }

        // preserve
        static void Preserve(District d)
        {
            if (d.Location.Districts.IndexOf(d) == 0)
            {
                var centre = d.DistrictMap[24] ?? Blocks(d).First();
                var altar = centre.Objects.FirstOrDefault(o => o != null && o.Type == "altar" && o.Name == GroveAltarName);
                if (altar == null)
                {
                    altar = new Object(GroveAltarName, "altar", new EntityList<Material> { W.Stones[0] }, null) { Fixture = true };
                    centre.Objects.Add(altar);
                    altar.ContainedObjects.Add(MakeVineOutfit());   // one, the first time only
                }
                TopUp(altar.ContainedObjects, GroveKind, 3, () => Make(GroveKind));
            }
            // druids wear vines (nothing else over them)
            foreach (var a in Locals(d).Where(a => W.HumanoidRaces.Contains(a.Race) && !WearsVines(a)))
                DressInVines(a);
        }

        // hoard
        static void Hoard(District d)
        {
            var locals = Locals(d);
            int i = 0;
            foreach (var r in Rooms(d).OrderBy(r => r.ID))
            {
                Litter(r.Objects, 3, locals, ref i);
                // loot beneath it all (topped up, never past a handful)
                if (r.Objects.Count(o => o != null && (o.Type == "fragment" || Potion.Is(o) || o.IsWeapon)) < 3)
                {
                    r.Objects.Add(new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null));
                    r.Objects.Add(Potion.Make(W));
                    var metal = W.Metals[Math.Min(W.Metals.Count - 1, W.rnd.Next(4))];
                    r.Objects.Add(new Object(null, new[] { "dagger", "shortsword", "longsword", "mace" }[W.rnd.Next(4)], new EntityList<Material> { metal }, null));
                }
            }
            foreach (var b in Blocks(d).OrderBy(b => b.ID)) Litter(b.Objects, 2, locals, ref i);
        }

        // Traps up to
        static void Litter(EntityList<Object> objs, int want, List<Architect> aware, ref int i)
        {
            for (int n = objs.Count(Traps.IsTrap); n < want; n++, i++)
            {
                string kind = Traps.Kinds[(i + W.rnd.Next(Traps.Kinds.Length)) % Traps.Kinds.Length];
                objs.Add(new Object(null, kind, new EntityList<Material> { kind == "rope trap" ? W.Fibers[0] : W.Metals[0] }, null) { Fixture = true });
            }
        }

        // commune
        static void Commune(District d)
        {
            var locals = Locals(d);
            int i = 0;
            foreach (var r in Rooms(d).OrderBy(r => r.ID)) Litter(r.Objects, 2, locals, ref i);
            foreach (var b in Blocks(d).OrderBy(b => b.ID)) Litter(b.Objects, 1, locals, ref i);
            TieShafts(d);
            foreach (var s in Blocks(d).SelectMany(b => b.Structures ?? new EntityList<Structure>()).Where(s => s.Type == "commune" || s.Type == "tower" || s.Type == Shaft))
                foreach (var top in TopRooms(s))
                {
                    TopUp(top.Objects, "lightning grenade", 4, () => Make("lightning grenade"));
                    TopUp(top.Objects, "spatial grenade", 2, () => Make("spatial grenade"));
                    foreach (var g in SoftGrenades) TopUp(top.Objects, g, 4, () => Make(g));
                }
        }

        // the tethered towers
        public const string Shaft = "shaft", Bridge = "bridge";
        static readonly (int dx, int dz)[] ShaftDirs = { (2, 0), (-2, 0), (0, 2), (0, -2) };

        public static void BuildShafts(District d, int sx, int sz, Material m)
        {
            var w = W;
            int year = (int)Math.Round(w.Cycle / 290304000);
            var dirs = ShaftDirs.OrderBy(_ => w.rnd.Next()).Take(w.rnd.Next(2, 5)).ToList();
            foreach (var (dx, dz) in dirs)
            {
                int x = sx + dx, z = sz + dz;
                if (x < 0 || z < 0 || x > 6 || z > 6)
                {
                    continue;
                }
                var at = d.DistrictMap[x + z * 7];
                var mid = d.DistrictMap[(sx + dx / 2) + (sz + dz / 2) * 7];
                at.Structures.Add(new Structure(Shaft, new EntityList<Object>(), new EntityList<Room>(), at, new EntityList<Material> { m }, new List<string>(), new List<string> { "torches" }, 2, 2, year));
                mid.Structures.Add(new Structure(Bridge, new EntityList<Object>(), new EntityList<Room>(), mid, new EntityList<Material> { m }, new List<string>(), new List<string> { "torches" }, 4, 6, year));
            }
        }

        static string DirTo(Block from, Block to) => to.X > from.X ? "east" : to.X < from.X ? "west" : to.Z > from.Z ? "south" : "north";

        static void Tie(Room a, Room b)
        {
            string dir = DirTo(a.Structure.Block, b.Structure.Block);
            var m = new EntityList<Material> { W.Fibers[0] };
            a.Objects.Add(new Door(a, b, dir, null, "door", m, false, false, null, null, 255, false, a.NumberOfDoors(), a.Structure.Block, a.Structure, a) { Tether = true });
            b.Objects.Add(new Door(b, a, dir switch { "east" => "west", "west" => "east", "south" => "north", _ => "south" }, null, "door", m, false, false, null, null, 255, false, b.NumberOfDoors(), b.Structure.Block, b.Structure, b) { Tether = true });
        }

        public static void TieShafts(District d)
        {
            var all = Blocks(d).SelectMany(b => b.Structures ?? new EntityList<Structure>()).ToList();
            var commune = all.FirstOrDefault(s => s.Type == "commune");
            if (commune == null)
            {
                return;
            }
            foreach (var r in all.Where(s => s.Type == "commune" || s.Type == Shaft || s.Type == Bridge).SelectMany(s => s.Rooms))
                r.Objects.RemoveAll(o => o is Door t && t.Tether && (t.DestinationRoom?.Structure == null || !t.DestinationRoom.Structure.Rooms.Contains(t.DestinationRoom)));
            var top = TopRooms(commune).FirstOrDefault();
            if (top == null)
            {
                return;
            }
            foreach (var bridge in all.Where(s => s.Type == Bridge && s.Rooms.Count > 0).OrderBy(s => s.ID))
            {
                var cb = commune.Block; var bb = bridge.Block;
                int sx = bb.X * 2 - cb.X, sz = bb.Z * 2 - cb.Z;
                var shaft = all.FirstOrDefault(s => s.Type == Shaft && s.Block.X == sx && s.Block.Z == sz && s.Rooms.Count > 0);
                if (shaft == null)
                {
                    continue;
                }
                Room first = bridge.Rooms[0], last = bridge.Rooms[bridge.Rooms.Count - 1];
                if (!first.Objects.Any(o => o is Door t && t.Tether && t.DestinationRoom == top))
                {
                    Tie(top, first);
                }
                var shaftTop = TopRooms(shaft).FirstOrDefault();
                if (shaftTop != null && !last.Objects.Any(o => o is Door t && t.Tether && t.DestinationRoom == shaftTop))
                {
                    Tie(last, shaftTop);
                }
            }
        }

        // the highest rooms of a structure (levels from its up / down doors)
        public static List<Room> TopRooms(Structure s)
        {
            if (s?.Rooms == null || s.Rooms.Count == 0)
            {
                return new List<Room>();
            }
            var level = new Dictionary<Room, int>();
            var queue = new Queue<Room>();
            level[s.Rooms[0]] = 0; queue.Enqueue(s.Rooms[0]);
            while (queue.Count > 0)
            {
                var r = queue.Dequeue();
                foreach (var door in r.Objects.OfType<Door>())
                {
                    var to = door.DestinationRoom;
                    if (to == null || level.ContainsKey(to) || !s.Rooms.Contains(to))
                    {
                        continue;
                    }
                    level[to] = level[r] + (door.Direction == "up" ? 1 : door.Direction == "down" ? -1 : 0);
                    queue.Enqueue(to);
                }
            }
            int max = level.Values.Max();
            return level.Where(kv => kv.Value == max).Select(kv => kv.Key).OrderBy(r => r.ID).ToList();
        }

        // grenades from up top
        static readonly List<(int BlockId, string Type, double Lands)> _falling = new();
        public const int FallCycles = 100;   // ~10 s from "thrown" to landing

        public static void Tick()
        {
            var d = Game1.LastLoadedDistrict;
            if (W == null || d == null || !d.IsLoaded || d.Location?.Type != "commune")
            {
                _falling.Clear();
                return;
            }
            double now = W.Cycle;
            for (int k = _falling.Count - 1; k >= 0; k--)
            {
                if (_falling[k].Lands > now)
                {
                    continue;
                }
                var (bid, type, _) = _falling[k];
                _falling.RemoveAt(k);
                var b = Entity.EntityGetOrNull<Block>(bid);
                if (b == null || b.District != d)
                {
                    continue;
                }
                var g = Make(type);
                Game1.MakeObservation(Loc.S("extra_places.grenade_lands", ("type", type)), Color.Orange, new EntityList<Entity>());
                Game1.HandleGrenadeEffects(g, b.Architects, b.Objects);
            }
            if (((ulong)Math.Round(now)) % 50 != 0 || W.rnd.Next(100) >= 12)
            {
                return; // about one every 40 s
            }
            var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
            var occupied = Blocks(d).Where(b => b.Architects.Any(a => a != null && a.IsAlive)).OrderBy(b => b.ID).ToList();
            if (occupied.Count == 0)
            {
                return;
            }
            var partyBlock = party?.FirstOrDefault(a => a != null && a.IsAlive && a.District == d && a.Room == null)?.Block;
            var target = partyBlock != null && W.rnd.Next(2) == 0 ? partyBlock : occupied[W.rnd.Next(occupied.Count)];
            string kind = new[] { "lightning grenade", "fire grenade", "vine grenade" }[W.rnd.Next(3)];
            _falling.Add((target.ID, kind, now + FallCycles));
            if (party != null && party.Any(a => a != null && a.Block == target && a.Room == null))
            {
                Game1.MakeObservation(Loc.S("extra_places.grenade_thrown"), Color.Orange, new EntityList<Entity>());
            }
        }

        // Game1.HandleGrenadeEffects for the softer grenades
        public static bool SoftGrenade(Object o, EntityList<Architect> architects)
        {
            if (o.Type == "fire grenade")
            {
                Game1.MakeObservation(Loc.S("extra_places.fire_grenade"), Color.OrangeRed, new EntityList<Entity>());
                foreach (var a in architects.Where(a => a != null && a.IsAlive)) a.AddFire(12);
                return true;
            }
            if (o.Type == "vine grenade")
            {
                Game1.MakeObservation(Loc.S("extra_places.vine_grenade"), Color.LimeGreen, new EntityList<Entity>());
                foreach (var a in architects.Where(a => a != null && a.IsAlive)) a.HoldCycles = Math.Max(a.HoldCycles, 150);
                return true;
            }
            return false;
        }

        // potions (Potion.Apply)
        public static void ApplyPotion(Architect a, string kind)
        {
            switch (kind)
            {
                case "elixir of fervor": a.ExtraAttackPowerPercentage *= 1.5; a.PassiveRegen += 2; break;
                case "elixir of the unseen": a.ExtraStealth += 20; a.ExtraDodgeChancePercentage *= 1.4; break;
                case "elixir of iron faith":
                    a.ExtraBashingResistancePercentage *= 1.4; a.ExtraPiercingResistancePercentage *= 1.4;
                    a.ExtraSlashingResistancePercentage *= 1.4; a.ExtraThrashingResistancePercentage *= 1.4;
                    a.Pain = 0;
                    break;
                case GroveKind:
                    // every 4 s: emergent growth on someone here after them (free: no energy, no cooldown)
                    if (((ulong)Math.Round(W.Cycle)) % 40 != 0 || a.Block == null)
                    {
                        break;
                    }
                    var here = (a.Room != null ? a.Room.Architects : a.Block.Architects).ToList();
                    var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
                    bool mine(Architect x) => x == a || (party != null && party.Contains(a) && party.Contains(x));
                    var foe = here.Where(x => x != null && x.IsAlive && !mine(x) && (x.TargetArchitect == a || (party != null && party.Contains(x.TargetArchitect)) && (x.Task == "killtarget" || x.Task == "disabletarget")))
                                  .OrderBy(x => x.ID).FirstOrDefault();
                    if (foe == null)
                    {
                        break;
                    }
                    decimal e = a.Energy; int cd = a.CooldownCycles;
                    foreach (var t in a.CastSpell("emergent growth", new EntityList<Entity>() { foe }) ?? new List<TextStorage>())
                        a.AnnounceToParty(t.Data, t.Color, t.Entities);
                    a.Energy = e; a.CooldownCycles = cd;
                    break;
            }
        }

        // the vine outfit
        public static void DressInVines(Architect a)
        {
            if (a?.Clothing == null || WearsVines(a) || Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true)
            {
                return;
            }
            foreach (var o in a.Clothing.Where(o => o != null && !o.IsWeapon).ToList())
            {
                a.Clothing.Remove(o);
                if (o.Type == "undergarment" || o.Type == "brassiere")
                {
                    o.Delete();
                }
                else
                {
                    a.Inventory.Add(o);
                }
            }
            a.Clothing.Add(MakeVineOutfit());
        }

        public static bool RefuseWear(Architect a, List<Entity> subjects)
        {
            static bool Under(Object o) => o.Type == "undergarment" || o.Type == "brassiere";
            bool all = subjects.Count > 0 && subjects[0]?.Metadata == "all";
            var item = all ? null : subjects.FirstOrDefault() as Object;
            bool vineIn = all ? a.Inventory.Any(o => o?.Type == VineOutfit) : item?.Type == VineOutfit;
            if (vineIn && (all || a.Clothing.Any(o => o != null && !Under(o))))
            {
                Game1.MakeObservation(Loc.S("extra_places.vines_alone"), Color.Yellow, new EntityList<Entity>());
                return true;
            }
            if (!vineIn && WearsVines(a) && (all || item != null && item.IsWearable))
            {
                Game1.MakeObservation(Loc.S("extra_places.vines_alone"), Color.Yellow, new EntityList<Entity>());
                return true;
            }
            return false;
        }

        public static void VineTick(Architect a)
        {
            bool wears = WearsVines(a);
            if (wears && !a.VineAgilityGiven)
            {
                a.Agility += 2;
                a.VineAgilityGiven = true;
            }
            else if (!wears && a.VineAgilityGiven)
            {
                a.Agility -= 2;
                a.VineAgilityGiven = false;
            }
        }
    }
}
