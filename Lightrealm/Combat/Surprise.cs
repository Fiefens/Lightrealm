using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    // Surprise: step into a room (or out of a building) on someone who turns on you at first sight and they're caught
    // off guard for a moment. Not block to block: out in the open they see you coming.
    public static class Surprise
    {
        // average cycles to step through a door (Enter: 20-25 / speed), x1.5
        const double Base = 22 * 1.5;

        static readonly Dictionary<int, (int By, double Until)> _pending = new();

        public static void Clear() => _pending.Clear();

        // the arrival (Architect.EvenFootingOnArrival): who here hasn't met them yet
        public static void Arrived(Architect a, Room fromRoom, Block fromBlock, IEnumerable<Architect> here)
        {
            bool throughDoor = (a.Room != null && a.Room != fromRoom) || (fromRoom != null && a.Room == null);
            if (!throughDoor || !Traps.IsPlayer(a) || Game1.GameWorld == null)
            {
                return;
            }
            var seen = a.ArchitectILookLike ?? a;
            double until = Game1.GameWorld.Cycle + Math.Max(0, a.CooldownCycles) + 15;
            foreach (var o in here)
            {
                if (o == null || o == a || !o.IsAlive || Traps.IsPlayer(o) || o.ArchitectsForOpinions.Contains(seen) || o.GetOpinion(seen) < -50 || o.TargetArchitect == a)
                {
                    continue;
                }
                _pending[o.ID] = (a.ID, until);
            }
        }

        // cycles of surprise: long for the dull (charisma 1), short for the sharp (7+), less the higher their level
        public static int Cycles(Architect o)
        {
            double sharp = Math.Clamp((o.Charisma - 1) / 6.0, 0, 1);
            double cha = 1 - 0.4 * sharp;                                    // 1.0 .. 0.6
            double lvl = Math.Clamp(1 - 0.1 * (o.Level - 1), 0.3, 1);       // level 1 full, level 8 0.3
            return (int)Math.Round(Base * cha * lvl);
        }

        // the moment they turn hostile (Architect opinions): were they caught off guard?
        public static void TurnedHostile(Architect o, Architect target)
        {
            if (Tutorial.Active == true || o == null || target == null || !_pending.TryGetValue(o.ID, out var p))
            {
                return;
            }
            _pending.Remove(o.ID);
            if (p.By != target.ID || Game1.GameWorld == null || Game1.GameWorld.Cycle > p.Until)
            {
                return;
            }
            int c = Cycles(o);
            if (c <= 0)
            {
                return;
            }
            o.CooldownCycles += c;
            target.AnnounceToParty(Loc.S("surprise.caught_off_guard", ("who", Game1.Capitalize(o.ReferredToNames[0]))), Color.LightGreen, new EntityList<Entity>() { o });
        }
    }
}
