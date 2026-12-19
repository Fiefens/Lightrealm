using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    // books that teach a spell: on shelves here and there, and carried by those who cast
    public static class Tomes
    {
        // tuning
        public const int LibraryPct = 45, ShelfPct = 20;     // a room with bookcases holds one
        public const int NewShelfPct = 20;                   // a lived-in room without a bookcase gets one
        public const int CarriedPct = 40;                    // a caster has one of their spells on them
        static readonly HashSet<string> LivedIn = new() { "house", "big house", "shrine", "tavern", "keep", "monastery", "commune", "fortress", "outpost", "bastion", "fort", "watchtower" };
        static readonly HashSet<string> Scarce = new() { "immortalize", "revive", "resurrect" };   // a third as common

        static World W => Game1.GameWorld;

        static Entity Pick()
        {
            var pool = W.AllSpells.SelectMany(s => Enumerable.Repeat(s, Scarce.Contains(s.Metadata) ? 1 : 3)).ToList();
            return pool[W.rnd.Next(pool.Count)];
        }

        // District.Load, after a room's own furniture
        public static void Shelve(Room r)
        {
            if (r?.Structure == null)
            {
                return;
            }
            string type = r.Structure.Type;
            var shelves = r.Objects.Where(o => o != null && o.Type == "bookcase").ToList();
            if (shelves.Count == 0 && LivedIn.Contains(type) && W.rnd.Next(100) < NewShelfPct)
            {
                var wood = r.Structure.Block?.District?.Location?.HomeCivilization?.CulturalWood ?? W.Woods[0];
                var o = new Object(null, "bookcase", new EntityList<Material> { wood }, null) { Room = r, Block = r.Structure.Block };
                r.Objects.Add(o);
                shelves.Add(o);
            }
            if (shelves.Count > 0 && W.rnd.Next(100) < (type == "library" ? LibraryPct : ShelfPct))
            {
                shelves[W.rnd.Next(shelves.Count)].ContainedObjects.Add(Make(Pick()));
            }
        }

        // EnemyAI.RollKit: theirs to drop
        public static void Carry(Architect a)
        {
            var known = a.SpellsKnown.Where(W.AllSpells.Contains).ToList();
            if (known.Count > 0 && W.rnd.Next(100) < CarriedPct)
            {
                a.Inventory.Add(Make(known[W.rnd.Next(known.Count)]));
            }
        }

        public static Object Make(Entity spell)
        {
            var o = new Object(spell.Metadata + " " + Loc.En("game1.tome"), "book", new EntityList<Material>() { W.Enchromalite }, null)
            {
                SpecialKnowledge = spell,
                CompositionContent = new Composition(spell, spell.Metadata),
            };
            // a named object is written down as an artifact: these aren't
            W.AllArtifacts.Remove(o);
            W.SubjectsToWriteAbout.Remove(o);
            return o;
        }

        public static bool Is(Object o) => o != null && o.Type == "book" && o.SpecialKnowledge != null && W.AllSpells.Contains(o.SpecialKnowledge);
    }
}
