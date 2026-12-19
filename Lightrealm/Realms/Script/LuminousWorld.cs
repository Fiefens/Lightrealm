using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm.Realms.Script
{
    static class LuminousWorld
    {
        static World W => Game1.GameWorld;

        static Entity Ent(LumenValue v) => v.Type == LumenType.Entity && W.EntityLedger.TryGetValue((int)v.Num, out var e) ? e : null;
        static int N(LumenValue v) => (int)Math.Clamp(v.Type == LumenType.Int || v.Type == LumenType.Bool ? v.Num : long.TryParse(v.Str, out var n) ? n : 0, -1000000, 1000000);
        static string S(LumenValue v) => v.ToString();
        static LumenValue E(Entity e) => LumenValue.Entity(e?.ID ?? 0);

        public static string TypeOf(Entity e) => e switch { Architect => "person", Object => "item", Location => "location", Structure => "structure", District => "district", _ => "" };

        // where things are
        public static Location PlaceOf(Entity e) => e switch
        {
            Architect a => a.Location,
            Object o => QuestLocate.Item(o).At,
            Location l => l,
            Structure s => s.Block?.District?.Location,
            District d => d.Location,
            _ => null,
        };

        static IEnumerable<Architect> PeopleIn(Entity place)
        {
            if (place is Location l)
            {
                return (l.Districts ?? new EntityList<District>()).SelectMany(d => d.DistrictArchitects)
                    .Concat(Game1.LoadedArchitects.Where(a => a?.Location == l))
                    .Where(a => a != null && a.IsAlive).Distinct().OrderBy(a => a.ID);
            }
            if (place is Structure s)
            {
                return PeopleIn(PlaceOf(s)).Where(a => a.Room?.Structure == s).OrderBy(a => a.ID);
            }
            if (place is District d)
            {
                return PeopleIn(d.Location).Where(a => a.District == d);
            }
            return Enumerable.Empty<Architect>();
        }

        static IEnumerable<Object> ItemsIn(Entity place)
        {
            IEnumerable<Object> found = place switch
            {
                Architect a => a.Inventory.Concat(new[] { a.MainHeldObject, a.OffHeldObject }),
                Structure s => s.HistoricalObjects.Concat(s.Rooms.SelectMany(r => r.Objects)),
                Location l => (l.AllStructures ?? new EntityList<Structure>()).SelectMany(s => ItemsIn(s))
                              .Concat((l.Districts ?? new EntityList<District>()).SelectMany(d => d.DistrictMap).Where(b => b != null).SelectMany(b => b.Objects)),
                _ => Enumerable.Empty<Object>(),
            };
            return found.Where(o => o != null).Distinct().OrderBy(o => o.ID);
        }

        // fields
        static readonly Dictionary<string, string[]> Fields = new()
        {
            ["person"] = new[] { "name", "energy", "maxenergy", "level", "alive", "conscious", "hostile", "race", "role", "sex", "age", "pain", "bleeding", "unconscious", "held", "location", "structure" },
            ["item"] = new[] { "name", "type", "weight", "integrity", "dye", "description", "holder", "location" },
            ["location"] = new[] { "name", "type", "population", "wealth" },
            ["structure"] = new[] { "name", "type", "location" },
            ["district"] = new[] { "name", "location" },
        };
        static readonly HashSet<string> Writable = new() { "name", "energy", "hostile", "role", "pain", "bleeding", "unconscious", "weight", "integrity", "dye", "description", "wealth" };

        public static string FieldList(Entity e) => Fields.TryGetValue(TypeOf(e), out var f) ? string.Join(", ", f.Select(x => Writable.Contains(x) ? x : x + (" " + Loc.En("luminous_world.read_only")))) : "";

        public static LumenValue Get(Entity e, string field)
        {
            switch (e)
            {
                case Architect a:
                    return field switch
                    {
                        "name" => LumenValue.String(a.Name),
                        "energy" => LumenValue.Int((long)a.Energy),
                        "maxenergy" => LumenValue.Int((long)a.MaxEnergy),
                        "level" => LumenValue.Int(a.Level),
                        "alive" => LumenValue.Bool(a.IsAlive),
                        "conscious" => LumenValue.Bool(a.IsAlive && a.UnconsciousCycles == 0),
                        "hostile" => LumenValue.Bool(a.OppositionTags.Contains("alllife")),
                        "race" => LumenValue.String(a.Race?.Name ?? ""),
                        "role" => LumenValue.String(a.Profession ?? ""),
                        "sex" => LumenValue.String(a.Sex ?? ""),
                        "age" => LumenValue.Int(a.Age),
                        "pain" => LumenValue.Int((long)a.Pain),
                        "bleeding" => LumenValue.Int((long)a.Bleeding),
                        "unconscious" => LumenValue.Int(a.UnconsciousCycles),
                        "held" => E(a.MainHeldObject),
                        "location" => E(a.Location),
                        "structure" => E(a.Room?.Structure),
                        _ => LumenValue.Null,
                    };
                case Object o:
                    return field switch
                    {
                        "name" => LumenValue.String(o.Name ?? o.Type),
                        "type" => LumenValue.String(o.Type ?? ""),
                        "weight" => LumenValue.Int((long)o.Weight),
                        "integrity" => LumenValue.Int(o.Integrity),
                        "dye" => LumenValue.String(o.DyedColor ?? "none"),
                        "description" => LumenValue.String(o.Description ?? ""),
                        "holder" => E(QuestLocate.Holder(o)),
                        "location" => E(PlaceOf(o)),
                        _ => LumenValue.Null,
                    };
                case Location l:
                    return field switch
                    {
                        "name" => LumenValue.String(l.Name),
                        "type" => LumenValue.String(l.Type ?? ""),
                        "population" => LumenValue.Int(l.TruePopulation()),
                        "wealth" => LumenValue.Int(l.Wealth),
                        _ => LumenValue.Null,
                    };
                case Structure s:
                    return field switch { "name" => LumenValue.String(s.Name), "type" => LumenValue.String(s.Type ?? ""), "location" => E(PlaceOf(s)), _ => LumenValue.Null };
                case District d:
                    return field switch { "name" => LumenValue.String(d.Name), "location" => E(d.Location), _ => LumenValue.Null };
            }
            return LumenValue.Null;
        }

        // True when the field was changed
        public static bool Set(Entity e, string field, LumenValue v)
        {
            if (!Writable.Contains(field))
            {
                return field == "name" && e != null && SetName(e, S(v));
            }
            switch (e)
            {
                case Architect a:
                    switch (field)
                    {
                        case "name": a.Name = S(v); return true;
                        case "energy":
                            if (!a.IsAlive)
                            {
                                return false;
                            }
                            a.Energy = Math.Clamp(N(v), -1000, (int)a.MaxEnergy);
                            return true;
                        case "hostile":
                            if (v.Truthy)
                            {
                                if (!a.OppositionTags.Contains("alllife"))
                                {
                                    a.OppositionTags.Add("alllife");
                                }
                            }
                            else
                            {
                                a.OppositionTags.Remove("alllife");
                                a.TargetArchitect = null;
                                a.CombatCycles = 0;
                            }
                            return true;
                        case "role": a.Profession = S(v); return true;
                        case "pain": a.Pain = Math.Max(0, N(v)); return true;
                        case "bleeding": a.Bleeding = Math.Max(0, N(v)); return true;
                        case "unconscious": a.UnconsciousCycles = Math.Clamp(N(v), 0, 5000); return true;
                    }
                    return false;
                case Object o:
                    switch (field)
                    {
                        case "name": o.Name = S(v); return true;
                        case "weight": o.Weight = Math.Clamp(N(v), 0, 100000); return true;
                        case "integrity": o.Integrity = Math.Clamp(N(v), 1, 100); return true;
                        case "dye": o.DyedColor = S(v) == "none" || Game1.Colors.Contains(S(v)) ? S(v) : o.DyedColor; return true;
                        case "description": o.Description = S(v); return true;
                    }
                    return false;
                case Location l:
                    if (field == "name")
                    {
                        l.Name = S(v);
                        return true;
                    }
                    if (field == "wealth")
                    {
                        l.Wealth = Math.Max(0, N(v));
                        return true;
                    }
                    return false;
                case Structure s when field == "name": s.Name = S(v); return true;
                case District d when field == "name": d.Name = S(v); return true;
            }
            return false;
        }
        static bool SetName(Entity e, string name) { e.Name = name; return true; }

        // lookups
        public static Entity Find(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            return W.EntityLedger.Values.Where(e => (e is Architect || e is Object || e is Location || e is Structure) && e.Name == name)
                .OrderBy(e => e.ID).FirstOrDefault();
        }

        public static List<Location> Locations() => W.AllLocations.Where(l => l != null).OrderBy(l => l.ID).ToList();
        public static Architect PersonAt(Entity place, int i) => i < 0 ? null : PeopleIn(place).ElementAtOrDefault(i);
        public static Object ItemAt(Entity place, int i) => i < 0 ? null : ItemsIn(place).ElementAtOrDefault(i);

        // creating, moving, removing
        static District FirstDistrict(Location l) => l?.Districts?.FirstOrDefault();

        public static Architect Spawn(string race, Entity where, string role, int level)
        {
            var r = W.GetRace(race);
            if (r == null || r.Name != race)
            {
                r = W.Races.Concat(W.WildRaces).FirstOrDefault(x => x.Name == race);
            }
            if (r == null)
            {
                return null;
            }
            var loc = PlaceOf(where);
            var d = where is District wd ? wd : FirstDistrict(loc);
            if (loc == null || d == null)
            {
                return null;
            }
            var block = d.DistrictMap[W.rnd.Next(d.DistrictMap.Count)];
            var a = new Architect(null, Game1.Sexes[W.rnd.Next(2)], r, W.rnd.Next(18, 60), string.IsNullOrEmpty(role) ? "peasant" : role,
                                  new EntityList<Object>(), loc, d, block, "", Math.Clamp(level, 1, 30), false);
            a.Name = W.GenerateUniqueArchitectName(a);
            a.PopulateSelf(W.HumanoidRaces.Contains(r));
            d.DistrictArchitects.Add(a);
            W.AddHistorical(a);
            if (where is Structure s && s.Rooms.Count > 0)
            {
                a.Room = s.Rooms[0];
            }
            if (d.IsLoaded)
            {
                // the party is here: they appear now
                if (a.Room != null)
                {
                    a.Room.Architects.Add(a);
                }
                else
                {
                    block.Architects.Add(a);
                }
                Game1.LoadedArchitects.Add(a);
            }
            return a;
        }

        public static bool Put(Object o, Entity where)
        {
            switch (where)
            {
                case Architect a: a.Inventory.Add(o); return true;
                case Structure s:
                    if (s.Block?.District?.IsLoaded == true && s.Rooms.Count > 0)
                    {
                        s.Rooms[0].Objects.Add(o);
                    }
                    else
                    {
                        s.HistoricalObjects.Add(o);
                    }
                    return true;
                case Location or District:
                {
                    var d = where as District ?? FirstDistrict((Location)where);
                    if (d == null || d.DistrictMap.Count == 0)
                    {
                        return false;
                    }
                    d.DistrictMap[W.rnd.Next(d.DistrictMap.Count)].Objects.Add(o);
                    return true;
                }
            }
            return false;
        }

        public static void Lift(Object o)
        {
            var h = QuestLocate.Holder(o);
            if (h != null)
            {
                if (h.MainHeldObject == o)
                {
                    h.MainHeldObject = null;
                }
                if (h.OffHeldObject == o)
                {
                    h.OffHeldObject = null;
                }
                h.Inventory.Remove(o); h.Clothing.Remove(o);
            }
            var (_, s, l) = QuestLocate.Item(o);
            s?.HistoricalObjects.Remove(o);
            if (s != null)
            {
                foreach (var r in s.Rooms) r.Objects.Remove(o);
            }
            if (l?.Districts != null)
            {
                foreach (var d in l.Districts)
                    foreach (var b in d.DistrictMap)
                        if (b != null)
                        {
                            b.Objects.Remove(o);
                            b.BuriedObjects.Remove(o);
                        }
            }
        }

        static bool InParty(Architect a) => W.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;

        public static bool Move(Entity what, Entity where)
        {
            if (what is Object o)
            {
                Lift(o);
                return Put(o, where);
            }
            if (what is Architect a)
            {
                // people already on screen (or in the party) walk for themselves
                if (InParty(a) || Game1.LoadedArchitects.Contains(a))
                {
                    return false;
                }
                var loc = PlaceOf(where);
                var d = where as District ?? FirstDistrict(loc);
                if (loc == null || d == null || d.IsLoaded)
                {
                    return false;
                }
                a.District?.DistrictArchitects.Remove(a);
                a.Location = loc; a.District = d; a.Block = d.DistrictMap[W.rnd.Next(d.DistrictMap.Count)];
                a.Room = where is Structure s && s.Rooms.Count > 0 ? s.Rooms[0] : null;
                d.DistrictArchitects.Add(a);
                return true;
            }
            return false;
        }

        public static bool Destroy(Entity e)
        {
            if (e is Object o)
            {
                Lift(o);
                o.Delete();
                return true;
            }
            if (e is Architect a)
            {
                if (InParty(a))
                {
                    return false;
                }
                a.District?.DistrictArchitects.Remove(a);
                if (Game1.LoadedArchitects.Contains(a))
                {
                    a.Block?.Architects.Remove(a);
                    a.Room?.Architects.Remove(a);
                    if (!Game1.LoadedArchitectsToRemove.Contains(a))
                    {
                        Game1.LoadedArchitectsToRemove.Add(a);
                    }
                }
                a.IsAlive = false;
                return true;
            }
            return false;
        }

        // the CRUD builtins (null: not one of them)
        public static LumenValue? Call(string name, LumenValue[] a, Func<string, Object> makeItem)
        {
            switch (name)
            {
                case "type": return LumenValue.String(TypeOf(Ent(a[0])));
                case "get": { var e = Ent(a[0]); return e == null ? LumenValue.Null : Get(e, S(a[1])); }
                case "fields": return LumenValue.String(FieldList(Ent(a[0])));
                case "find": return E(Find(S(a[0])));
                case "place": return E(PlaceOf(Ent(a[0])));
                case "locations": return LumenValue.Int(Locations().Count);
                case "locationat": { int i = N(a[0]); var ls = Locations(); return i >= 0 && i < ls.Count ? E(ls[i]) : LumenValue.Null; }
                case "people": return LumenValue.Int(PeopleIn(Ent(a[0])).Count());
                case "person": return E(PersonAt(Ent(a[0]), N(a[1])));
                case "items": return LumenValue.Int(ItemsIn(Ent(a[0])).Count());
                case "item": return E(ItemAt(Ent(a[0]), N(a[1])));
                case "spawn": return E(Spawn(S(a[0]), Ent(a[1]), a.Length > 2 ? S(a[2]) : "peasant", a.Length > 3 ? N(a[3]) : 1));
                case "create":
                {
                    var where = Ent(a[1]);
                    if (where == null || !RealmValidator.KnownObjectTypes.Contains(S(a[0])))
                    {
                        return LumenValue.Null;
                    }
                    var o = makeItem(S(a[0]) + "|" + (a.Length > 2 ? S(a[2]) : ""));
                    return Put(o, where) ? E(o) : LumenValue.Null;
                }
                case "set": { var e = Ent(a[0]); return LumenValue.Bool(e != null && Set(e, S(a[1]), a[2])); }
                case "move": { var w = Ent(a[0]); var t = Ent(a[1]); return LumenValue.Bool(w != null && t != null && Move(w, t)); }
                case "destroy": { var e = Ent(a[0]); return LumenValue.Bool(e != null && Destroy(e)); }
            }
            return null;
        }
    }
}
