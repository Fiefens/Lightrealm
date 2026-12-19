using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Blight : Entity
    {
        public bool Spawned { get; set; } = false;
        public int SpreadChance { get; set; } = Game1.TemporaryRand.Next(500, 1000);
        public int FoundingYear { get; set; }

        public static List<string> adjectives = new List<string>
        {
            Loc.En("blight.tainted"),
            Loc.En("blight.withered"),
            Loc.En("blight.bleak"),
            Loc.En("blight.ravaged"),
            Loc.En("blight.barren"),
            Loc.En("blight.desecrated"),
            Loc.En("blight.infested"),
            Loc.En("blight.corroded"),
            Loc.En("blight.deformed"),
            Loc.En("blight.defiled"),
            Loc.En("blight.desolate"),
            Loc.En("blight.necrotic")
        };
        public static List<string> nouns = new List<string>
        {
            "Void",
            Loc.En("blight.barrens"),
            "Abyss",
            Loc.En("blight.hellscape"),
            Loc.En("blight.blight"),
            Loc.En("blight.expanse"),
            Loc.En("blight.morass"),
            Loc.En("blight.crater")
        };

        public Blight(World w)
        {
            FoundingYear = Game1.TemporaryRand.Next(1, 245);
            Name = "kesuvumovostuseve";

            while (w.UniqueNameCatalogue.ContainsKey(Name) || Name == "kesuvumovostuseve")
            {
                Name = "The " + adjectives[Game1.TemporaryRand.Next(adjectives.Count())] + " " + nouns[Game1.TemporaryRand.Next(nouns.Count())];
            }

            this.ReferredToNames.Clear();

            AddReferredToName(this.Name);

            w.UniqueNameCatalogue.Add(Name, this);
        }

        public Blight()
        {

        }
    }
}
