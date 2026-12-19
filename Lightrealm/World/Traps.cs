using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class Traps
    {
        public static readonly string[] Kinds = { "rope trap", "caltrops", "flash trap", "snare pit", "noise trap", "gas trap", "spark trap" };
        static readonly HashSet<string> _kinds = new HashSet<string>(Kinds);
        public static bool IsTrap(Object o) => o != null && _kinds.Contains(o.Type);
        public static bool IsTrap(string type) => type != null && _kinds.Contains(type);
        public static bool IsPlayer(Architect a) => a != null && Game1.GameWorld?.GamePlayerAssociation?.Parties?.Any(p => p != null && p.Architects.Contains(a)) == true;

        public static IEnumerable<string> ForLevel(int level)
        {
            yield return "rope trap"; yield return "caltrops"; yield return "noise trap";
            if (level >= 3)
            {
                yield return "flash trap";
                yield return "snare pit";
            }
            if (level >= 5)
            {
                yield return "gas trap";
                yield return "spark trap";
            }
        }

        // descriptions (Object's type switch calls this for the new kinds)
        public static string Describe(string type) => type switch
        {
            "caltrops" => Loc.En("traps.spiked_caltrops_scattered_where_nobody_would"),
            "flash trap" => Loc.En("traps.a_disc_of_light_primed_to"),
            "snare pit" => Loc.En("traps.a_pit_hidden_under_a_thin"),
            "noise trap" => Loc.En("traps.a_tripwire_strung_with_bells"),
            "gas trap" => Loc.En("traps.a_canister_set_to_vent_a"),
            "spark trap" => Loc.En("traps.a_plate_that_throws_sparks_at"),
            _ => Loc.En("traps.a_trap"),
        };

        public static void Update(Object trap)
        {
            if (trap.Type == "rope trap")
            {
                return; // (the rope trap keeps its own code in Object)
            }
            if (trap.Room == null && trap.Block == null)
            {
                return;
            }
            var here = trap.Room != null ? trap.Room.Architects : trap.Block.Architects;
            var objects = trap.Room != null ? trap.Room.Objects : trap.Block.Objects;
            if (!objects.Contains(trap))
            {
                return; // picked up or moved: not lying here
            }
            var unaware = here.Where(a => a != null && a.IsAlive && !trap.AwareArchitects.Contains(a) && a.ImmuneToRopeTrapCycles == 0 && !ExtraPlaces.KnowsTrap(a, trap)
                                          && (!trap.ForPlayers || IsPlayer(a))).ToList();
            if (unaware.Count == 0)
            {
                return;
            }
            Spring(trap, unaware, here);
        }

        static void Say(Architect a, LocString s, EntityList<Architect> here) => a.AnnounceToParty(s, Color.Red, new EntityList<Entity>(here));

        static void Spring(Object trap, List<Architect> unaware, EntityList<Architect> here)
        {
            var w = Game1.GameWorld;
            var first = unaware[0];
            string Who(Architect a) => Game1.Capitalize(a.ReferredToNames[0]);
            bool consumed = true;
            switch (trap.Type)
            {
                case "caltrops":
                    Say(first, Loc.S("traps.steps_on_caltrops", ("who", Who(first))), here);
                    foreach (var a in unaware)
                    {
                        a.Bleeding += 8; a.Pain += 15; a.DestabilizedCycles += 120;
                        trap.AwareArchitects.Add(a);   // they know where these are now
                    }
                    consumed = false;
                    break;
                case "flash trap":
                    Say(first, Loc.S("traps.a_flash_trap_bursts_in_s", ("first", first.ReferredToNames[0])), here);
                    foreach (var a in unaware) { a.InflictBlind(180, Loc.En("traps.a_flash_trap"), atLeast: true); Say(a, Loc.S("traps.is_blinded", ("who", Who(a))), here); }
                    break;
                case "snare pit":
                    Say(first, Loc.S("traps.drops_into_a_snare_pit", ("who", Who(first))), here);
                    first.HoldCycles = Math.Max(first.HoldCycles, 150);
                    first.Energy -= Math.Max(1, first.MaxEnergy / 10);
                    first.Pain += 20;
                    unaware = new List<Architect> { first };   // only one falls in
                    break;
                case "noise trap":
                    Say(first, Loc.S("traps.trips_a_wire_bells_clatter_all", ("who", Who(first))), here);
                    // everyone who knows about this trap comes for whoever tripped it
                    foreach (var k in trap.AwareArchitects.Where(k => k != null && k.IsAlive && k.UnconsciousCycles == 0 && Game1.LoadedArchitects.Contains(k) && k.District == first.District).ToList())
                    {
                        if (w.GamePlayerAssociation?.ActiveParty?.Architects.Contains(k) == true)
                        {
                            continue;
                        }
                        k.Task = "killtarget"; k.TargetArchitect = first; k.CyclesLeftInTask = 3000;
                        k.Target = (first.Location, first.District, first.Block, first.Room);
                    }
                    break;
                case "gas trap":
                    Say(first, Loc.S("traps.a_canister_hisses_a_choking_gas"), here);
                    foreach (var a in unaware) { a.Pain += 35; a.DestabilizedCycles += 200; Say(a, Loc.S("traps.reels_choking", ("who", Who(a))), here); }
                    break;
                case "spark trap":
                    Say(first, Loc.S("traps.sparks_leap_from_a_plate_under", ("first", first.ReferredToNames[0])), here);
                    first.FireSeconds = Math.Max(first.FireSeconds, 40);
                    unaware = new List<Architect> { first };
                    break;
            }
            foreach (var a in unaware) a.ImmuneToRopeTrapCycles += 30;
            if (consumed)
            {
                if (trap.Room != null)
                {
                    trap.Room.ObjectsToRemove.Add(trap);
                }
                else
                {
                    trap.Block.ObjectsToRemove.Add(trap);
                }
            }
        }

        public static void ForgetTransients(District d)
        {
            if (d?.DistrictMap == null)
            {
                return;
            }
            foreach (var b in d.DistrictMap)
            {
                if (b == null)
                {
                    continue;
                }
                foreach (var t in b.Objects.Where(IsTrap)) t.AwareArchitects._entityIds.RemoveAll(id => !(Entity.EntityGetOrNull<Architect>(id) is Architect a) || a.Transient);
                foreach (var s in b.Structures)
                    foreach (var r in s.Rooms)
                        foreach (var t in r.Objects.Where(IsTrap)) t.AwareArchitects._entityIds.RemoveAll(id => !(Entity.EntityGetOrNull<Architect>(id) is Architect a) || a.Transient);
            }
        }

        public static int DisarmAll(Architect by, EntityList<Object> here, EntityList<Object> toRemove, EntityList<Object> toAdd)
        {
            int n = 0;
            foreach (var t in here.Where(IsTrap).ToList())
            {
                toRemove.Add(t);
                if (t.Type == "rope trap")
                {
                    var rope = new Object(null, "bunch", new EntityList<Material>() { t.Materials[0] }, by) { Block = by.Block, Room = by.Room };
                    toAdd.Add(rope);
                }
                n++;
            }
            return n;
        }
    }
}
