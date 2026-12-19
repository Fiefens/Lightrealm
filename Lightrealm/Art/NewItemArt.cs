using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class NewItemArt
    {
        public static readonly Point Flask = new(2, 15), Elixir = new(3, 15), Gourd = new(4, 15), FireGrenade = new(5, 15),
                                     VineGrenade = new(6, 15), Catalog = new(7, 15), VineOutfit = new(0, 16), Cannonball = new(1, 16);
        public static readonly Rectangle CartographyTable = new(768, 1152, 192, 192);

        public static void Register(Dictionary<string, Point> items, Dictionary<string, Rectangle> furniture)
        {
            foreach (var k in Potion.Kinds) items[k] = Flask;
            foreach (var k in ExtraPlaces.CultKinds) items[k] = Elixir;
            items[ExtraPlaces.GroveKind] = Gourd;
            items["fire grenade"] = FireGrenade;
            items["vine grenade"] = VineGrenade;
            items[ExtraPlaces.VineOutfit] = VineOutfit;
            items[Pirates.ShipCatalog] = Catalog;
            items[Pirates.Cannonball] = Cannonball;
            furniture[Pirates.CartographyTable] = CartographyTable;
        }

        static readonly Dictionary<string, Color> Tints = new()
        {
            ["potion of might"] = new Color(220, 50, 50),
            ["potion of stoneskin"] = new Color(150, 140, 125),
            ["potion of swiftness"] = new Color(60, 210, 230),
            ["potion of vigor"] = new Color(255, 205, 0),
            ["potion of shadows"] = new Color(120, 60, 200),
            ["potion of mending"] = new Color(90, 220, 90),
            ["potion of deflection"] = new Color(120, 170, 255),
            ["elixir of fervor"] = new Color(255, 120, 30),
            ["elixir of the unseen"] = new Color(200, 90, 230),
            ["elixir of iron faith"] = new Color(200, 205, 215),
            [ExtraPlaces.GroveKind] = new Color(80, 170, 60),
            ["fire grenade"] = new Color(255, 100, 30),
            ["vine grenade"] = new Color(70, 190, 60),
            [Pirates.ShipCatalog] = new Color(150, 90, 45),
            [Pirates.Cannonball] = new Color(90, 90, 95),
        };

        // this item's own colour, or null (use the material's / dye)
        public static Color? Tint(Object o) => o?.Type != null && o.DyedColor == "none" && Tints.TryGetValue(o.Type, out var c) ? c : null;
    }
}
