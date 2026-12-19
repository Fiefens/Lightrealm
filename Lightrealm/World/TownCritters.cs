using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class TownCritters
    {
        public static bool IsFelae(Architect a) => a?.Race?.Name == "felae";
        // can be worn / melded (wear item, the clothing subject list)
        public static bool Wearable(Architect a) => (a?.Race?.Name == "shiba") || IsFelae(a);

        public static void OnLoad(District d)
        {
            var w = Game1.GameWorld;
            var loc = d?.Location;
            if (w == null || loc == null || w.Realm != null || Tutorial.Active || !w.SettlementTypes.Contains(loc.Type) || d.DistrictMap.Count == 0)
            {
                return;
            }
            if (w.rnd.Next(14) == 0)
            {
                Spawn(d, "shiba", 1);
            }
            if (w.rnd.Next(70) == 0)
            {
                Spawn(d, "felae", w.rnd.Next(4, 7));
            }
        }

        static void Spawn(District d, string race, int count)
        {
            var w = Game1.GameWorld;
            var r = w.GetRace(race);
            if (r == null)
            {
                return;
            }
            Block home = d.DistrictMap[w.rnd.Next(d.DistrictMap.Count)];
            for (int i = 0; i < count; i++)
            {
                // a pack lies together, around one block
                Block b = home;
                if (i > 0)
                {
                    int x = Math.Clamp(home.X + w.rnd.Next(-1, 2), 0, 6), z = Math.Clamp(home.Z + w.rnd.Next(-1, 2), 0, 6);
                    b = d.DistrictMap.FirstOrDefault(k => k.X == x && k.Z == z) ?? home;
                }
                var a = new Architect("", Game1.Sexes[w.rnd.Next(2)], r, w.rnd.Next(1, 12), "shiba", new EntityList<Object>(), d.Location, d, b, "", 1, false);
                a.PopulateSelf(false);
                a.Name = w.GenerateUniqueArchitectName(a);
                a.Transient = true;   // District.Unload drops it: nobody's history
                a.TransientDrain = 0;  // (but it doesn't fade away like a conjured thing)
                a.HomeLocation = d.Location;
                a.Block = b; a.Room = null;
                if (!b.Architects.Contains(a))
                {
                    b.Architects.Add(a);
                }
                if (!Game1.LoadedArchitects.Contains(a))
                {
                    Game1.LoadedArchitects.Add(a);
                }
            }
        }

        // felae: notice, stretch, leave
        // per felae
        static readonly Dictionary<int, (double Since, int Stage)> _felae = new();
        const double Cycle = 1;   // one world cycle (a tenth of a second)

        static IEnumerable<Architect> Party => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects ?? Enumerable.Empty<Architect>();

        static int Dist(Block a, Block b) => a == null || b == null ? 99 : Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));

        static Architect Nearest(Architect cat) =>
            Party.Where(p => p != null && p.IsAlive && p.Location == cat.Location && p.District == cat.District)
                 .OrderBy(p => Dist(p.Block, cat.Block)).ThenBy(p => p.ID).FirstOrDefault();

        public static bool Think(Architect cat)
        {
            if (Wearable(cat) && cat.IsAlive && Nearest(cat) is Architect seer && seer.Block == cat.Block && seer.Room == cat.Room)
            {
                seer.CompanionMessage("wearcritter", ""); // first contact: the companion says you can wear it
            }
            if (!IsFelae(cat) || !cat.IsAlive)
            {
                return false;
            }
            var w = Game1.GameWorld;
            cat.TargetArchitect = null;
            var p = Nearest(cat);
            bool near = p != null && cat.Room == p.Room && Dist(p.Block, cat.Block) <= 1;
            _felae.TryGetValue(cat.ID, out var st);

            if (st.Stage == 0)
            {
                if (!near)
                {
                    cat.Task = "";
                    return true;
                }
                _felae[cat.ID] = st = (w.Cycle, 1);
                cat.AnnounceToParty(Loc.S("critters.felae_notices", ("name", Game1.Capitalize(cat.ReferredToNames[0]))), Color.Khaki, new EntityList<Entity>() { cat });
                cat.Task = "";
                return true;
            }

            // the stretch: a beat between each part, then it goes
            double t = w.Cycle - st.Since;
            if (st.Stage == 1 && t >= 12 * Cycle)
            {
                Say(cat, "critters.felae_stands");
                _felae[cat.ID] = (st.Since, 2);
            }
            else if (st.Stage == 2 && t >= 24 * Cycle)
            {
                Say(cat, "critters.felae_stretches_front");
                _felae[cat.ID] = (st.Since, 3);
            }
            else if (st.Stage == 3 && t >= 36 * Cycle)
            {
                Say(cat, "critters.felae_arches");
                _felae[cat.ID] = (st.Since, 4);
            }
            else if (st.Stage == 4 && t >= 46 * Cycle)
            {
                Say(cat, "critters.felae_leaves");
                _felae[cat.ID] = (st.Since, 5);
            }
            if (_felae[cat.ID].Stage < 5)
            {
                cat.Task = "";
                return true;
            }

            // awake: keep away from the party - to the block of the district furthest from them
            if (p == null)
            {
                cat.Task = "";
                return true;
            }
            if (Dist(p.Block, cat.Block) >= 3 && cat.Task == "")
            {
                return true;
            }
            Block far = cat.District.DistrictMap.OrderByDescending(b => Dist(b, p.Block)).ThenBy(b => Dist(b, cat.Block)).ThenBy(b => b.X * 7 + b.Z).FirstOrDefault();
            if (far == null || far == cat.Block)
            {
                cat.Task = "";
                return true;
            }
            cat.Task = "felaeflee";
            cat.CyclesLeftInTask = 0;
            cat.Target = (cat.Location, cat.District, far, null);
            cat.MovementMode = "sprinting";
            return true;
        }

        static void Say(Architect cat, string id) =>
            cat.AnnounceToParty(Loc.S(id, ("name", Game1.Capitalize(cat.ReferredToNames[0]))), Color.Khaki, new EntityList<Entity>() { cat });

        // Forget felae that are gone (district unloaded): called on unload
        public static void Forget(IEnumerable<Architect> gone)
        {
            foreach (var a in gone)
            {
                if (a != null)
                {
                    _felae.Remove(a.ID);
                }
            }
        }

    }
}
