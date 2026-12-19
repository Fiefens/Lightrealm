using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Lightrealm.Realms
{
    public static partial class ObjectOptions
    {
        public sealed class Option
        {
            public string Name, Kind, Doc;   // Kind: bool, int, number, text, choice
            public string[] Choices;
            public int Min, Max;
        }

        static Option B(string n, string doc) => new() { Name = n, Kind = "bool", Doc = doc };
        static Option I(string n, int min, int max, string doc) => new() { Name = n, Kind = "int", Min = min, Max = max, Doc = doc };
        static Option N(string n, int min, int max, string doc) => new() { Name = n, Kind = "number", Min = min, Max = max, Doc = doc };
        static Option T(string n, string doc) => new() { Name = n, Kind = "text", Doc = doc };
        static Option C(string n, string doc, params string[] choices) => new() { Name = n, Kind = "choice", Doc = doc, Choices = choices };

        public static readonly List<Option> All = new()
        {
            // what it is
            T("Description", Loc.En("object_options.what_examining_it_says_replaces_the")),
            C(Loc.En("object_options.rarity"), Loc.En("object_options.how_rare_it_is_its_value"), "common", "uncommon", "rare", "epic", "legendary"),
            B("IsMagical", Loc.En("object_options.magical_detected_and_valued_as_magic")),
            T(Loc.En("object_options.symbols"), Loc.En("object_options.engraved_or_written_on_it_what")),
            T("AmuletGift", Loc.En("object_options.an_amulet_s_gift_what_wearing")),
            B("IsWritable", Loc.En("object_options.can_be_written_on")),
            B("IsGeneralGood", Loc.En("object_options.a_trade_good_merchants_value_it")),
            // body
            N("Weight", 0, 1000, Loc.En("object_options.how_heavy_it_is_carrying_throwing")),
            I(Loc.En("object_options.integrity"), 1, 100, Loc.En("object_options.its_condition_1_falling_apart_to")),
            B(Loc.En("object_options.polished"), "Polished."),
            B(Loc.En("object_options.cleaned"), "Cleaned."),
            T("DyedColor", Loc.En("object_options.dye_colour_a_colour_name_or")),
            B("ClothingVisible", Loc.En("object_options.clothing_shown_on_the_wearer_false")),
            I(Loc.En("object_options.coverage"), 0, 100, Loc.En("object_options.clothing_armour_how_much_of_its")),
            // as a weapon
            B("IsWeapon", Loc.En("object_options.counts_as_a_weapon")),
            C("DamageType", Loc.En("object_options.what_kind_of_wound_it_makes"), "bashing", "slashing", "piercing"),
            I("Strength", 1, 50, Loc.En("object_options.weapon_strength")),
            I("WeaponMaximumRange", 0, 20, Loc.En("object_options.reach_in_steps_0_melee")),
            B("IsTwoHanded", Loc.En("object_options.needs_both_hands")),
            B("IsLight", Loc.En("object_options.light_quick_to_swing_easy_to")),
            B("ProjectileAerodynamic", Loc.En("object_options.flies_true_when_thrown")),
            B("IsConsumable", Loc.En("object_options.used_up_when_used_food_potions")),
            // state
            I("HeatInCelsius", -100, 2000, "Temperature."),
            I("FireSeconds", 0, 10000, Loc.En("object_options.burning_for_this_long")),
            I("WetCycles", 0, 10000, Loc.En("object_options.wet_for_this_long")),
            B("RealityAugmented", Loc.En("object_options.reality_augmented_path_of_reality")),
            // devices
            B("ConsoleOn", Loc.En("object_options.a_device_switched_on")),
            B("ConsoleBroken", Loc.En("object_options.a_device_broken_needs_a_repair")),
            T("DevicePurpose", Loc.En("object_options.a_device_what_it_s_for")),
            T("RepairPart", Loc.En("object_options.a_device_the_part_that_fixes")),
        };

        // Why this value can't be used (null: it can)
        public static string Problem(string name, string value)
        {
            var o = All.FirstOrDefault(o => o.Name == name);
            if (o == null)
            {
                return Loc.En("object_options.isn_t_an_item_setting", ("name", name));
            }
            var inv = CultureInfo.InvariantCulture;
            switch (o.Kind)
            {
                case "bool": return value is "true" or "false" ? null : Loc.En("object_options.isn_t_true_or_false", ("name", name), ("value", value));
                case "int": return int.TryParse(value, NumberStyles.Integer, inv, out int n) && n >= o.Min && n <= o.Max ? null : Loc.En("object_options.isn_t_a_whole_number_from", ("name", name), ("value", value), ("min", o.Min), ("max", o.Max));
                case "number": return double.TryParse(value, NumberStyles.Float, inv, out double d) && d >= o.Min && d <= o.Max ? null : Loc.En("object_options.isn_t_a_number_from_to", ("name", name), ("value", value), ("min", o.Min), ("max", o.Max));
                case "choice": return o.Choices.Contains(value) ? null : Loc.En("object_options.isn_t_one_of", ("name", name), ("value", value), ("T", string.Join(", ", o.Choices.Take(8))));
                default: return value != null && value.Length <= 2000 ? null : Loc.En("object_options.too_long", ("name", name));
            }
        }

        static MemberInfo Member(string name) =>
            (MemberInfo)typeof(Object).GetProperty(name, BindingFlags.Public | BindingFlags.Instance) ?? typeof(Object).GetField(name, BindingFlags.Public | BindingFlags.Instance);

        public static void Apply(Object obj, Dictionary<string, string> values)
        {
            if (values == null)
            {
                return;
            }
            foreach (var (name, value) in values)
            {
                if (Problem(name, value) != null)
                {
                    continue;
                }
                var m = Member(name);
                if (m == null)
                {
                    continue;
                }
                Type t = m is PropertyInfo p ? p.PropertyType : ((FieldInfo)m).FieldType;
                object v = t == typeof(bool) ? value == "true"
                         : t == typeof(int) ? int.Parse(value, CultureInfo.InvariantCulture)
                         : t == typeof(double) ? double.Parse(value, CultureInfo.InvariantCulture)
                         : t == typeof(float) ? (object)float.Parse(value, CultureInfo.InvariantCulture)
                         : value;
                if (m is PropertyInfo pi)
                {
                    pi.SetValue(obj, v);
                }
                else
                {
                    ((FieldInfo)m).SetValue(obj, v);
                }
            }
        }
    }
}
