using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class Rebuild
    {
        static World W => Game1.GameWorld;

        public static int Repaired;   // (audit)

        public static void Yearly(string date = null)
        {
            if (W?.AllLocations == null)
            {
                return;
            }
            date ??= Event.Stamp();

            // students of a burned library
            foreach (var a in W.AllHistoricalArchitects.Where(a => a != null && a.IsStudying && a.StudyBuilding != null && a.StudyBuilding.Burned).OrderBy(a => a.ID).ToList())
            {
                var lib = a.StudyBuilding;
                a.IsStudying = false;
                a.StudyBuilding = null;
                if (a.IsAlive)
                {
                    W.HistoricalEvents.Add(new Event(Loc.En("rebuild.s_studies_at_ended_when_it", ("date", date), ("a", a.Name), ("lib", lib.Name ?? Loc.En("rebuild.the_library"))), lib.Block?.District?.Location?.Region ?? a.Location?.Region,
                                                     new EntityList<Entity>() { a, lib }));
                }
            }

            foreach (var l in W.AllLocations.Where(l => l != null && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0).OrderBy(l => l.ID).ToList())
            {
                int pop = l.TruePopulation();
                if (pop < 20)
                {
                    continue;
                }
                var burned = l.AllStructures.Where(s => s != null && s.Burned && s.Block?.District?.IsLoaded != true).OrderBy(s => s.ID).ToList();
                if (burned.Count == 0)
                {
                    continue;
                }
                int odds = Math.Max(2, 8 - pop / 100 - l.Wealth / 2000);   // a year in 2-8
                foreach (var s in burned)
                {
                    if (W.rnd.Next(odds) != 0)
                    {
                        continue;
                    }
                    int cost = 50 + s.Rooms.Count * 25;
                    if (l.Wealth < cost)
                    {
                        break;
                    }
                    l.Wealth -= cost;
                    Restore(s);
                    Repaired++;
                    var builder = l.Districts.SelectMany(d => d.DistrictArchitects)
                                   .Where(a => a != null && a.IsAlive && !a.Bound && a.Age >= 16 && a.Location == l && W.HumanoidRaces.Contains(a.Race))
                                   .OrderBy(a => a.Profession is "builder" or "mason" or "carpenter" or "smith" or "blacksmith" ? 0 : 1).ThenBy(a => a.ID).FirstOrDefault();
                    string what = s.Name ?? ("the " + s.Type);
                    W.HistoricalEvents.Add(new Event(Loc.En("rebuild.the_people_of_rebuilt", ("date", date), ("l", l.Name), ("what", what), ("T", (builder != null ? Loc.En("rebuild.the_work_led_by", ("builder", builder.Name)) : ""))), l.Region,
                                                     new EntityList<Entity>(new Entity[] { builder, s, l }.Where(x => x != null))).Typed("repair", builder));
                }
            }
        }

        // Back in use: the debris cleared, the scorched things replaced
        public static void Restore(Structure s)
        {
            s.Burned = false;
            foreach (var room in s.Rooms.Where(r => r?.Objects != null))
            {
                room.Objects.RemoveAll(o => o != null && o.Burnt && (o.Type == "log" || o.Type == "block"));
                foreach (var o in room.Objects.Where(o => o != null && o.Burnt)) { o.Burnt = false; o.UpdateNames(true, null, false); }
            }
        }
    }
}
