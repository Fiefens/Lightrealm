using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class SweepOrder
    {
        public static Dictionary<Room, int> Depths(Structure s)
        {
            var depth = new Dictionary<Room, int>();
            if (s?.Rooms == null || s.Rooms.Count == 0)
            {
                return depth;
            }
            var q = new Queue<Room>();
            depth[s.Rooms[0]] = 0; q.Enqueue(s.Rooms[0]);
            while (q.Count > 0)
            {
                var r = q.Dequeue();
                foreach (var o in r.Objects)
                    if (o is Door d && d.DestinationRoom != null && d.DestinationRoom.Structure == s && !depth.ContainsKey(d.DestinationRoom))
                    {
                        depth[d.DestinationRoom] = depth[r] + 1;
                        q.Enqueue(d.DestinationRoom);
                    }
            }
            foreach (var r in s.Rooms)
            {
                if (!depth.ContainsKey(r))
                {
                    depth[r] = 999;
                }
            }
            return depth;
        }

        public static Room Next(Architect a, EntityList<Room> unsearched)
        {
            if (unsearched == null || unsearched.Count == 0)
            {
                return null;
            }
            var s = unsearched[0].Structure;
            var depth = Depths(s);
            var fromHere = a.Room != null && a.Room.Structure == s ? Depths(s, a.Room) : null;
            return unsearched.OrderBy(r => depth.TryGetValue(r, out int d) ? d : 999)
                             .ThenBy(r => fromHere != null && fromHere.TryGetValue(r, out int h) ? h : 999)
                             .ThenBy(r => r.ID).First();
        }

        // Doors from a given room
        static Dictionary<Room, int> Depths(Structure s, Room from)
        {
            var depth = new Dictionary<Room, int> { [from] = 0 };
            var q = new Queue<Room>(); q.Enqueue(from);
            while (q.Count > 0)
            {
                var r = q.Dequeue();
                foreach (var o in r.Objects)
                    if (o is Door d && d.DestinationRoom != null && d.DestinationRoom.Structure == s && !depth.ContainsKey(d.DestinationRoom))
                    {
                        depth[d.DestinationRoom] = depth[r] + 1;
                        q.Enqueue(d.DestinationRoom);
                    }
            }
            return depth;
        }

        public static Architect Danger(Architect searcher, Room next)
        {
            if (next == null)
            {
                return null;
            }
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
            bool dungeon = searcher.Location != null && Architect.ScaryTypes.Contains(searcher.Location.Type);
            return next.Architects.Where(x => x != null && x.IsAlive && !party.Contains(x) && !x.Bound && x.UnconsciousCycles <= 0 && x.Race?.Name != "debtshiba"
                                              && (dungeon || x.IsCalamity || x.OppositionTags.Contains("intruders")
                                                  || ((x.Task == "killtarget" || x.Task == "disabletarget") && x.TargetArchitect != null && party.Contains(x.TargetArchitect))))
                                  .OrderBy(x => x.ID).FirstOrDefault();
        }

        // Called before the searcher steps through
        public static bool StopBefore(Architect searcher, Door door)
        {
            var foe = Danger(searcher, door?.DestinationRoom);
            if (foe == null)
            {
                return false;
            }
            searcher.AnnounceToParty(Loc.S("sweep_order.hears_someone_beyond_the_the_sweep", ("searcher", searcher.Name), ("type", door.Type), ("foe", foe.ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity>() { searcher, foe });
            searcher.CancelSearch();
            return true;
        }

        public static double HaulLimit(Architect a) => 15000 + a.Strength * 2500;
    }
}
