using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Realms
{
    // One clothing item in the character creator: worn or not, and its dye
    [Serializable]
    public sealed class ClothingChoice
    {
        public string Type = "";
        public bool Enabled = true;
        // A colour name the game knows, or "none"
        public string Dye = "none";
    }

    [Serializable]
    public sealed class CharacterSpec
    {
        public string Name = "";
        public string Race = "luminarch";
        public string Sex = "male";
        public int HairId = -1;              // -1: the game picks
        public string Brand = "";            // "": the game picks
        public string BrandColor = "";
        public List<ClothingChoice> Clothing = new();   // up to 10; empty: the game's default outfit
        // "tin" or "copper"
        public string WeaponMetal = "copper";
        public string WeaponType = "dagger";
        public List<string> Inspirations = new();
        public string BestStat = "", WorstStat = "";
        public int[] StatValues;
        public bool ExactOutfit;
        // Main hand: right (false) or left (true)
        public bool LeftHanded;
        // Multiplayer: who plays them ("" for the host / single player)
        public string Player = "";
    }

    public static class CharacterCreator
    {
        public const int MaxClothing = 10;
        public const int MaxInspirations = 1;
        public static readonly string[] Stats = { "Strength", "Dexterity", "Agility", "Endurance", "Charisma", "Focus", "Creativity" };
        public static readonly string[] OutfitTypes =
        {
            "hood", "small hat", "large hat", "helmet", "cape", "robe", "longsleeve shirt", "shortsleeve shirt", "uppershirt",
            "chestplate", "undergarment", "brassiere", "straps", "wraps", "pants", "shorts", "skirt", "kilt", "leggings",
            "left glove", "right glove", "left gauntlet", "right gauntlet", "left wristwrap", "right wristwrap",
            "left boot", "right boot", "left shoe", "right shoe", "amulet", "flair",
        };
        static readonly HashSet<string> MetalClothing = new() { "chestplate", "helmet", "left gauntlet", "right gauntlet" };
        public static readonly HashSet<string> Underwear = new() { "undergarment", "brassiere" };
        public static readonly string[] ChoosableClothing = OutfitTypes.Where(t => !Underwear.Contains(t) && !MetalClothing.Contains(t)).ToArray();
        public static int[] DefaultStatValues => new[] { 7, 6, 5, 4, 3, 2, 1 };
        public static readonly string[] StartingMetals = { "tin", "copper" };
        public static readonly string[] StartingWeapons = { "dagger", "shortsword", "mace", "spear", "rapier", "knife", "staff" };

        public static List<string> Validate(CharacterSpec s)
        {
            var problems = new List<string>();
            if (!RealmValidator.PlayerRaces.Contains(s.Race))
            {
                problems.Add(Loc.En("character_creator.race_must_be_luminarch_nightfell_or"));
            }
            if (s.Sex != "male" && s.Sex != "female")
            {
                problems.Add(Loc.En("character_creator.sex_must_be_male_or_female"));
            }
            if (!StartingMetals.Contains(s.WeaponMetal))
            {
                problems.Add(Loc.En("character_creator.the_starting_weapon_must_be_tin"));
            }
            if (!StartingWeapons.Contains(s.WeaponType))
            {
                problems.Add(Loc.En("character_creator.is_not_a_starting_weapon", ("weaponType", s.WeaponType)));
            }
            if (s.Clothing.Count > MaxClothing)
            {
                problems.Add(Loc.En("character_creator.at_most_clothing_items", ("maxClothing", MaxClothing)));
            }
            foreach (var i in s.Inspirations)
                if (!Game1.InspirationsAvailable.Contains(i))
                {
                    problems.Add(Loc.En("character_creator.unknown_inspiration", ("i", i)));
                }
            if (s.Inspirations.Count > MaxInspirations)
            {
                problems.Add(Loc.En("character_creator.pick_one_inspiration"));
            }
            s.BestStat ??= ""; s.WorstStat ??= "";
            if (s.BestStat != "" && !Stats.Contains(s.BestStat))
            {
                problems.Add(Loc.En("character_creator.is_not_a_stat", ("bestStat", s.BestStat)));
            }
            if (s.WorstStat != "" && !Stats.Contains(s.WorstStat))
            {
                problems.Add(Loc.En("character_creator.is_not_a_stat_2", ("worstStat", s.WorstStat)));
            }
            if (s.BestStat != "" && s.BestStat == s.WorstStat)
            {
                problems.Add(Loc.En("character_creator.the_best_and_worst_stat_must"));
            }
            foreach (var c in s.Clothing)
            {
                if (!OutfitTypes.Contains(c.Type))
                {
                    problems.Add(Loc.En("character_creator.is_not_clothing", ("type", c.Type)));
                }
                else if (c.Enabled && MetalClothing.Contains(c.Type))
                {
                    problems.Add(Loc.En("character_creator.is_armor_characters_start_without_it", ("type", c.Type)));
                }
            }
            if (s.StatValues != null)
            {
                if (s.StatValues.Length != Stats.Length || !s.StatValues.OrderBy(v => v).SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }))
                {
                    problems.Add(Loc.En("character_creator.stats_must_be_the_numbers_1"));
                }
                else if ((s.BestStat != "" && s.StatValues[Array.IndexOf(Stats, s.BestStat)] != 7) || (s.WorstStat != "" && s.StatValues[Array.IndexOf(Stats, s.WorstStat)] != 1))
                {
                    problems.Add(Loc.En("character_creator.the_stats_don_t_match_the"));
                }
            }
            if (s.Name != null && s.Name.Length > 40)
            {
                problems.Add(Loc.En("character_creator.name_is_too_long"));
            }
            return problems;
        }

        public static Architect Create(World w, CharacterSpec s, Location at, District district, Block block)
        {
            var problems = Validate(s);
            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", problems));
            }

            var a = new Architect(null, s.Sex, w.GetRace(s.Race), 20, "adventurer", new EntityList<Object>(), at, district, block, "", 1, true);
            a.Name = string.IsNullOrWhiteSpace(s.Name) ? w.GenerateUniqueArchitectName(a) : s.Name.Trim();
            a.PopulateSelf(true);
            if (s.StatValues != null)
            {
                for (int i = 0; i < Stats.Length; i++) SetStat(a, Stats[i], s.StatValues[i]);
            }
            else
            {
                AssignStats(w, a, s.BestStat, s.WorstStat);
            }
            a.Level = 1;
            a.Control = ControlMode.Free;

            if (s.HairId >= 0)
            {
                a.HairID = s.HairId;
            }
            if (!string.IsNullOrEmpty(s.Brand))
            {
                a.Brand = s.Brand;
            }
            if (!string.IsNullOrEmpty(s.BrandColor))
            {
                a.BrandColor = s.BrandColor;
            }

            // clothing
            a.Clothing.Clear();
            foreach (var c in s.Clothing) SetClothing(w, a, c.Type, c.Enabled, c.Dye);
            // main hand, as the Uncharted start lets you choose
            var right = a.FindBodyPart("right hand"); var left = a.FindBodyPart("left hand");
            if (right != null && left != null)
            {
                a.MainInteractionAppendage = s.LeftHanded ? left : right;
                a.OffInteractionAppendage = s.LeftHanded ? right : left;
            }

            // starting weapon (replaces anything generated)
            var metal = w.Metals.FirstOrDefault(m => m.Name == s.WeaponMetal) ?? w.Metals.OrderBy(m => m.Toughness).First();
            a.MainHeldObject = new Object(null, s.WeaponType, new EntityList<Material> { metal }, a);

            // the vanilla starting kit (as an Uncharted adventurer gets), rolled with the world's dice
            switch (w.rnd.Next(1, 4))
            {
                case 1: a.Inventory.Add(new Object(null, "salve", new EntityList<Material> { at.Region.HarvestableFiber ?? w.Cloths[0] }, null)); break;
                case 2: a.Inventory.Add(new Object(null, "bandage", new EntityList<Material> { at.HomeCivilization?.CulturalCloth ?? w.Cloths[0] }, null)); break;
                default: a.Inventory.Add(new Object(null, "vial", new EntityList<Material> { w.Glass, w.Vitalium }, null)); break;
            }
            int fragments = w.rnd.Next(250, 351);
            for (int i = 0; i < fragments; i++) a.Inventory.Add(new Object(null, "fragment", new EntityList<Material> { w.Vitalium }, null));

            LastBaseStats = Stats.Select(st => GetStat(a, st)).ToArray();   // before inspirations change them
            foreach (var insp in s.Inspirations) ApplyInspiration(w, a, insp);
            a.Energy = a.MaxEnergy;
            return a;
        }

        public static void AssignStats(World w, Architect a, string best, string worst)
        {
            if (string.IsNullOrEmpty(best) && string.IsNullOrEmpty(worst))
            {
                return; // the vanilla roll stands
            }
            var names = Stats.ToList();
            var values = new List<int> { 1, 2, 3, 4, 5, 6, 7 };
            if (!string.IsNullOrEmpty(best))
            {
                SetStat(a, best, 7);
                names.Remove(best);
                values.Remove(7);
            }
            if (!string.IsNullOrEmpty(worst))
            {
                SetStat(a, worst, 1);
                names.Remove(worst);
                values.Remove(1);
            }
            for (int i = values.Count - 1; i > 0; i--) { int j = w.rnd.Next(i + 1); (values[i], values[j]) = (values[j], values[i]); }
            for (int i = 0; i < names.Count; i++) SetStat(a, names[i], values[i]);
        }

        public static int GetStat(Architect a, string stat) => stat switch
        {
            "Strength" => a.Strength, "Dexterity" => a.Dexterity, "Agility" => a.Agility, "Endurance" => a.Endurance,
            "Charisma" => a.Charisma, "Focus" => a.Focus, _ => a.Creativity,
        };

        static void SetStat(Architect a, string stat, int v)
        {
            switch (stat)
            {
                case "Strength": a.Strength = v; break;
                case "Dexterity": a.Dexterity = v; break;
                case "Agility": a.Agility = v; break;
                case "Endurance": a.Endurance = v; break;
                case "Charisma": a.Charisma = v; break;
                case "Focus": a.Focus = v; break;
                case "Creativity": a.Creativity = v; break;
            }
        }

        public static int[] LastBaseStats;

        // Pieces of the outfit worn (underwear doesn't count)
        public static int WornCount(Architect a) => a.Clothing.Count(o => o.ClothingVisible && !Underwear.Contains(o.Type));

        public static bool SetClothing(World w, Architect a, string type, bool wear, string dye)
        {
            if (!OutfitTypes.Contains(type))
            {
                return false;
            }
            dye = string.IsNullOrEmpty(dye) || dye == "none" || !Game1.Colors.Contains(dye) ? "none" : dye;
            var item = a.Clothing.FirstOrDefault(o => o.Type == type);
            if (!wear)
            {
                if (Underwear.Contains(type))
                {
                    return false; // always worn
                }
                if (item != null)
                {
                    a.Clothing.Remove(item);
                }
                return true;
            }
            if (item == null || !item.ClothingVisible)
            {
                if (WornCount(a) >= MaxClothing)
                {
                    return false;
                }
                if (item == null)
                {
                    var mat = MetalClothing.Contains(type)
                        ? w.Metals.Where(m => m.Name == "tin" || m.Name == "copper").OrderBy(m => m.Name).FirstOrDefault() ?? w.Metals.OrderBy(m => m.Toughness).First()
                        : (w.Cloths.FirstOrDefault(m => m.Name == "cotton") ?? w.Cloths.FirstOrDefault(m => m.Color == "white") ?? w.Cloths[0]);   // no colour of its own: undyed is the texture as drawn
                    item = new Object(null, type, new EntityList<Material> { mat }, null);
                    a.Clothing.Add(item);
                }
            }
            item.ClothingVisible = true;
            item.DyedColor = dye;
            return true;
        }

        public static void ApplyInspiration(World w, Architect a, string inspiration)
        {
            switch (inspiration)
            {
                case "Learn a random offensive spell.":
                {
                    var off = new[] { "expel", "water bolt", "chaos flare", "flash flame", "ice shock" };
                    var options = w.AllSpells.Where(sp => off.Contains(sp.Metadata) && !a.SpellsKnown.Contains(sp)).OrderBy(sp => sp.ID).ToList();
                    if (options.Count > 0)
                    {
                        a.SpellsKnown.Add(options[w.rnd.Next(options.Count)]);
                    }
                    break;
                }
                case "Learn a random skill.":
                {
                    var options = w.AllSkills.Where(sk => !a.SkillsKnown.Contains(sk)).OrderBy(sk => sk.ID).ToList();
                    if (options.Count > 0)
                    {
                        a.SkillsKnown.Add(options[w.rnd.Next(options.Count)]);
                    }
                    break;
                }
                case "Gain 2 random stat improvements.":
                {
                    var stats = new List<string> { "Strength", "Dexterity", "Agility", "Endurance", "Charisma", "Focus", "Creativity" };
                    for (int i = 0; i < 2; i++)
                    {
                        int k = w.rnd.Next(stats.Count);
                        switch (stats[k])
                        {
                            case "Strength": a.Strength++; break;
                            case "Dexterity": a.Dexterity++; break;
                            case "Agility": a.Agility++; break;
                            case "Endurance": a.Endurance++; break;
                            case "Charisma": a.Charisma++; break;
                            case "Focus": a.Focus++; break;
                            case "Creativity": a.Creativity++; break;
                        }
                        stats.RemoveAt(k);
                    }
                    break;
                }
                case "Gain +5 Max Energy.":
                    a.MaxEnergyInspiration = true;
                    break;
                case "Obtain some Magical Items.":
                {
                    int count = w.rnd.Next(2, 4);
                    for (int i = 0; i < count; i++) a.Inventory.Add(w.MagicalSuperLoot(8));
                    break;
                }
            }
        }
    }
}
