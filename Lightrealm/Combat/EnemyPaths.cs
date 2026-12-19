using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    // which path an enemy walks and how far; settled by who they are, so a place can hint at it before it's entered
    public static class EnemyPaths
    {
        // a test (12-12): enemies may walk further than their own level allows. false = the old rule (one below their level)
        public static bool Free = true;

        // tuning
        public const int CalamityChance = 75, HostileChance = 45, WeakHostileChance = 35;
        public const int FreeCap = 6, MasterLevel = 9, MasterPath = 8;   // the level 8 abilities stay with the strongest

        // PathScreen.Paths' order. Start: the level where it first does something in a fight. Gentle: fine on a level 1-2 enemy
        static readonly (int Start, bool Gentle, int Weight, string Omen)[] Kinds =
        {
            (6, false, 2, "omen.shadow"), (2, true, 2, "omen.life"), (4, true, 2, "omen.death"), (6, false, 2, "omen.stars"),
            (2, true, 2, "omen.heat"), (4, true, 2, "omen.body"), (2, true, 2, "omen.reality"), (2, true, 2, "omen.light"),
            (4, false, 2, "omen.time"), (2, true, 1, "omen.illusions"), (4, false, 1, "omen.ethereality"), (2, false, 1, "omen.void"),
            (2, true, 1, "omen.storms"), (2, true, 1, "omen.forge"), (2, false, 1, "omen.lore"), (4, false, 1, "omen.soul"),
        };
        public const int Body = 5, Lore = 14;

        static World W => Game1.GameWorld;
        static bool InParty(Architect a) => W?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;

        static int Roll(Architect a, int salt, int n)
        {
            ulong x = (ulong)(uint)a.ID * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)(W?.Seed ?? 0) * 0xC2B2AE3D27D4EB4FUL ^ (ulong)(uint)salt * 0x165667B19E3779F9UL;
            x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 27; x *= 0x94D049BB133111EBUL; x ^= x >> 31;
            return (int)(x % (ulong)Math.Max(1, n));
        }

        public static bool Hostile(Architect a) => Surrender.CalamitySworn(a) || a.OppositionTags?.Count > 0;

        static int Chance(Architect a)
        {
            if (Free && Surrender.CalamitySworn(a))
            {
                return CalamityChance;
            }
            if (Free && Hostile(a))
            {
                return a.Level < 3 ? WeakHostileChance : HostileChance;
            }
            return EnemyAI.Tuning.PathChance(a.Level);
        }

        // the path they're furthest along (-1: none)
        public static (int Path, int Level) Walking(Architect a)
        {
            int best = -1, lv = 0;
            for (int i = 0; i < PathScreen.Paths.Length; i++)
            {
                int l = PathScreen.Paths[i].Get(a);
                if (l > lv)
                {
                    best = i;
                    lv = l;
                }
            }
            return (best, lv);
        }

        // the one they walk, or will once their kit is rolled
        public static (int Path, int Level) For(Architect a)
        {
            if (a == null)
            {
                return (-1, 0);
            }
            var now = Walking(a);
            if (now.Path >= 0 || a.KitRolled || a.Transient || InParty(a) || W == null || !(W.HumanoidRaces.Contains(a.Race) || W.ExtraRaces.Contains(a.Race)))
            {
                return now;
            }
            if (Roll(a, 1, 100) >= Chance(a))
            {
                return (-1, 0);
            }

            bool free = Free && Hostile(a), sworn = Surrender.CalamitySworn(a);
            bool gentleOnly = free && !sworn && a.Level < 3;
            int total = 0;
            foreach (var k in Kinds)
            {
                total += gentleOnly && !k.Gentle ? 0 : k.Weight;
            }
            int pick = Roll(a, 2, total), path = 0;
            for (int i = 0; i < Kinds.Length; i++)
            {
                int w = gentleOnly && !Kinds[i].Gentle ? 0 : Kinds[i].Weight;
                if (pick < w)
                {
                    path = i;
                    break;
                }
                pick -= w;
            }

            int start = Kinds[path].Start;
            if (!free)
            {
                int max = Math.Clamp(a.Level - 1, 1, 8);
                return (path, Math.Max(1, max / 2) + Roll(a, 3, max - Math.Max(1, max / 2) + 1));
            }
            if (a.Level >= MasterLevel)
            {
                return (path, MasterPath);
            }
            if (gentleOnly)
            {
                return (path, start);
            }
            int top = sworn ? FreeCap : Math.Min(FreeCap, Math.Max(2, a.Level));
            return (path, Math.Max(start, 2 + Roll(a, 3, top - 1)));
        }

        // at their kit roll
        public static void Give(Architect a)
        {
            var (path, level) = For(a);
            if (path < 0 || Walking(a).Path >= 0)
            {
                return;
            }
            PathScreen.Paths[path].Set(a, level);
            if (path == Lore)
            {
                a.LoreConstellations ??= new List<int>();
                for (int i = 0; i < level / 2 * PathLore.PicksPerDraw; i++)
                {
                    int id = 1 + Roll(a, 10 + i, PathLore.Count);
                    if (!a.LoreConstellations.Contains(id))
                    {
                        a.LoreConstellations.Add(id);
                    }
                }
            }
            if (Unarmed(a))
            {
                StowWeapons(a);
            }
        }

        // bodypathers fight with their hands and feet
        public static bool Unarmed(Architect a)
        {
            if (a == null || a.PathOfBodyLevel < 4 || InParty(a))
            {
                return false;
            }
            return Walking(a).Path == Body;
        }

        static void StowWeapons(Architect a)
        {
            if (a.MainHeldObject is Object m && m.IsWeapon && !m.IsBodyPart)
            {
                a.MainHeldObject = null;
                a.Inventory.Add(m);
            }
            if (a.OffHeldObject is Object o && o.IsWeapon && !o.IsBodyPart)
            {
                a.OffHeldObject = null;
                a.Inventory.Add(o);
            }
        }

        // what a place gives away about the pathers inside, strongest first
        static readonly Dictionary<int, (long At, List<string> Lines)> _omens = new();
        public static List<string> Omens(Location l, int max = 2)
        {
            if (l == null)
            {
                return new List<string>();
            }
            long now = (long)(W?.Cycle ?? 0);
            if (_omens.TryGetValue(l.ID, out var c) && Math.Abs(now - c.At) < 600)   // drawn every frame
            {
                return c.Lines;
            }
            var lines = Threat.Hostiles(l).Select(For).Where(p => p.Path >= 0)
                .GroupBy(p => p.Path).OrderByDescending(g => g.Max(p => p.Level)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Take(max).Select(g => Loc.T(Kinds[g.Key].Omen, ("place", l.Type))).ToList();
            _omens[l.ID] = (now, lines);
            return lines;
        }
        public static void Forget()
        {
            _omens.Clear();
        }
    }
}
