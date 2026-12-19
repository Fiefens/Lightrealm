using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    [Serializable]
    public class MultiObject : Object
    {
        public EntityList<Object> BoundObjects = new EntityList<Object>();

        public MultiObject(Architect creator, EntityList<Object> objectsToCombine)
        {
            BoundObjects = objectsToCombine;

            // Type: Create a portmanteau of all object types
            Type = string.Join("-", objectsToCombine.Select(o => o.Type).Distinct());

            // Materials: Union of all materials without duplicates
            Materials = new EntityList<Material>(objectsToCombine.SelectMany(o => o.Materials).Distinct().ToList());

            // Description: Combine descriptions
            Description = string.Join((Loc.En("multi_object.bound_with") + " "), objectsToCombine.Select(o => o.Description.TrimEnd('.')));

            // IsContainer: If any object is a container, the MultiObject is
            IsContainer = objectsToCombine.Any(o => o.IsContainer);

            // ContainedObjects: Union with no duplicates
            ContainedObjects = new EntityList<Object>(objectsToCombine.SelectMany(o => o.ContainedObjects).Distinct().ToList());

            // IfTrueUseInIfFalseUseOn: Prioritize \"on"
            IfTrueUseInIfFalseUseOn = objectsToCombine.All(o => o.IfTrueUseInIfFalseUseOn);

            // LatestUpdateCycle: Use the highest cycle value
            LatestUpdateCycle = objectsToCombine.Max(o => o.LatestUpdateCycle);

            // Tags: Union of all tags
            Tags = objectsToCombine.SelectMany(o => o.Tags).Distinct().ToList();

            // DyedColor: Logic for "none" and other colors
            DyedColor = objectsToCombine.Select(o => o.DyedColor).Distinct().Count() == 1 ? objectsToCombine.First().DyedColor : objectsToCombine.FirstOrDefault(o => o.DyedColor != "none")?.DyedColor ?? "none";

            // IsMagical: If any object is magical, this is magical
            IsMagical = objectsToCombine.Any(o => o.IsMagical);

            // YLevelInFeet and YVelocity
            YLevelInFeet = 0;
            YVelocity = 0;

            // Weight: Combined weight
            Weight = objectsToCombine.Sum(o => o.Weight);

            // WeaponMaximumRange: Largest range
            WeaponMaximumRange = objectsToCombine.Max(o => o.WeaponMaximumRange);

            // RealityAugmented: If all are false, it's false. Otherwise, it's true.
            RealityAugmented = objectsToCombine.Any(o => o.RealityAugmented);

            // TemporaryStructureStorage: Set to null
            TemporaryStructureStorage = null;

            // AwareArchitects: Set to a new empty list
            AwareArchitects = new EntityList<Architect>();

            // CarvedSymbols: Union of all carved symbols without duplicates
            CarvedSymbols = new EntityList<Entity>(objectsToCombine.SelectMany(o => o.CarvedSymbols).Distinct().ToList());

            UpdateCarvedSymbols();

            Block = null;
            Room = null;

            // Polished: Only polished if all objects are polished
            Polished = objectsToCombine.All(o => o.Polished);

            // Cleaned: Only cleaned if all objects are cleaned
            Cleaned = objectsToCombine.All(o => o.Cleaned);

            // HeatInCelsius: Average heat
            HeatInCelsius = (int)objectsToCombine.Average(o => o.HeatInCelsius);

            // IsConsumable: Only consumable if all objects are
            IsConsumable = objectsToCombine.All(o => o.IsConsumable);

            // Imbuements: Combine all imbuements
            Imbuements = new List<Imbuement>(objectsToCombine.SelectMany(o => o.Imbuements).ToList());

            // IsWearable: If any object is wearable, the MultiObject is wearable
            IsWearable = objectsToCombine.Any(o => o.IsWearable);

            // Rarity: Set to the highest rarity
            var nonNullRarityObjects = objectsToCombine.Where(o => o.Rarity != null).ToList();
            Rarity = nonNullRarityObjects.Any()
                ? nonNullRarityObjects.MaxBy(o => GetRarityRank(o.Rarity)).Rarity
                : "uncommon";

            // Exposure: Set to 0
            Exposure = 0;

            // IsBodyPart: Set to false
            IsBodyPart = false;

            // MajorArteryIsSevered: True if at least one object is true
            MajorArteryIsSevered = objectsToCombine.Any(o => o.MajorArteryIsSevered);

            // Airborne properties: Set to default
            AirborneTarget = null;
            AirbornePower = 0;
            AirborneCyclesToHitTarget = 0;

            // Thrower: Set to null
            Thrower = null;

            // Creator: Set to the passed Architect
            Creator = creator;

            // FireCycles, WetCycles, DestabilizedCycles: Combine values
            FireSeconds = objectsToCombine.Sum(o => o.FireSeconds);
            WetCycles = objectsToCombine.Sum(o => o.WetCycles);
            DestabilizedCycles = objectsToCombine.Sum(o => o.DestabilizedCycles);

            // FractalCycles: Set to 0
            FractalCycles = 0;

            RematerializeLocation = (null, null, null, null, null);

            // IsCoveredInPlants: True if any are
            PlantCycles = objectsToCombine.Sum(o => o.PlantCycles);

            // CoverageValues: Highest coverage values for each string
            CoverageValues = objectsToCombine
                .SelectMany(o => o.CoverageValues)
                .GroupBy(cv => cv.Item1)
                .Select(g => (g.Key, g.Max(cv => cv.Item2)))
                .ToList();

            // Coverage and CoverageName: Set to defaults
            Coverage = 0;
            CoverageName = "";

            // IsWeapon: If any object is a weapon, the MultiObject is
            IsWeapon = objectsToCombine.Any(o => o.IsWeapon);

            // DamageType: Pick the first damage type found in this order
            string[] damagePriority = { "piercing", "slashing", "thrashing", "bashing" };
            DamageType = objectsToCombine
                .Where(o => o.IsWeapon)
                .Select(o => o.DamageType)
                .FirstOrDefault(dt => damagePriority.Contains(dt)) ?? "bashing";

            // ProjectileAerodynamic: Only true if all objects are
            ProjectileAerodynamic = objectsToCombine.All(o => o.ProjectileAerodynamic);

            // Strength: Take the highest strength
            Strength = objectsToCombine.Max(o => o.Strength);

            // Dissipating: Set to false
            Dissipating = false;

            // Integrity: Average integrity of all objects
            Integrity = (int)objectsToCombine.Average(o => o.Integrity);

            // IsWritable: Set to false
            IsWritable = false;

            // CompositionContent and SpecialKnowledge: Set to null
            CompositionContent = null;
            SpecialKnowledge = null;

            // IsGeneralGood: Set to false
            IsGeneralGood = false;

            // Owner: Set to null
            Owner = null;

            // Additional MultiObject setup (after main property merging)

            // Always null
            ConsoleDropLocation = null;

            // Use first LetterContent that is not null
            LetterContent = objectsToCombine.FirstOrDefault(o => o.LetterContent != null)?.LetterContent;

            // Reset rotation and distance
            Rotation = Game1.GameWorld.rnd.NextDouble() * 2 * Math.PI;
            Distance = Game1.FurnitureItems.Contains(Type) ? Game1.GameWorld.rnd.Next(400, 500) : Game1.GameWorld.rnd.Next(200, 400);

            // Reset console state and stored invocation
            ConsoleOn = false;
            StoredInvocation = null;

            // CompositionContent from first non-null object
            CompositionContent = objectsToCombine.FirstOrDefault(o => o.CompositionContent != null)?.CompositionContent;

            // IsWritable if any object is writable
            IsWritable = objectsToCombine.Any(o => o.IsWritable);

            // SpecialKnowledge from first object that has it
            SpecialKnowledge = objectsToCombine.FirstOrDefault(o => o.SpecialKnowledge != null)?.SpecialKnowledge;

            ClothingVisible = true;
            // IsLight: Only true if all objects are light
            IsLight = objectsToCombine.All(o => o.IsLight);

            // IsTwoHanded: True if any object is two-handed
            IsTwoHanded = objectsToCombine.Any(o => o.IsTwoHanded);

            // playtest 11-29
            MapToLocationID = objectsToCombine.Select(o => o.MapToLocationID).FirstOrDefault(id => id != 0);
            AmuletGift = objectsToCombine.Select(o => o.AmuletGift).FirstOrDefault(g => !string.IsNullOrEmpty(g)) ?? "";
            Burnt = objectsToCombine.Any(o => o.Burnt);
            SpecialLooted = objectsToCombine.Any(o => o.SpecialLooted);
            CustomTexture = objectsToCombine.Select(o => o.CustomTexture).FirstOrDefault(t => t != null);
            Provenance = objectsToCombine.Where(o => o.Provenance != null).SelectMany(o => o.Provenance).Distinct().ToList();
            if (Provenance.Count == 0)
            {
                Provenance = null;
            }
            Symbols = string.Join("", objectsToCombine.Select(o => o.Symbols ?? ""));
            ItemLevel = objectsToCombine.Max(o => o.ItemLevel);
            var blessed = objectsToCombine.FirstOrDefault(o => o.BlessedById != 0);
            if (blessed != null)
            {
                BlessedById = blessed.BlessedById;
                BlessedByName = blessed.BlessedByName;
            }
            TemperUntilCycle = objectsToCombine.Max(o => o.TemperUntilCycle);
        }

        public IEnumerable<Object> ReadableParts()
            => BoundObjects.SelectMany(o => o is MultiObject m ? m.ReadableParts() : (HasWriting(o) ? new[] { o } : Array.Empty<Object>()));

        public static bool HasWriting(Object obj)
        {
            if (obj == null)
            {
                return false;
            }
            if (obj is MultiObject m)
            {
                return m.ReadableParts().Any();
            }
            return obj.CompositionContent != null || obj.SpecialKnowledge != null || obj.LetterContent != null || obj.Type == "skill scroll"
                || obj.Type == "map" || (Game1.LoadedHooks.Contains(obj) && obj.HookedObjective.RequiredInteraction == "read")
                || (obj.Type == "book" && obj.Name != null && obj.Name.StartsWith("Chapter"));
        }

        public static string SpriteType(Object obj)
        {
            if (obj == null)
            {
                return "";
            }
            string t = obj.Type ?? "";
            if (!(obj is MultiObject m) || Game1.ItemIndex.ContainsKey(t) || Game1.FurnitureRects.ContainsKey(t))
            {
                return t;
            }
            foreach (var part in m.BoundObjects)
            {
                string pt = SpriteType(part);
                if (Game1.ItemIndex.ContainsKey(pt) || Game1.FurnitureRects.ContainsKey(pt))
                {
                    return pt;
                }
            }
            return t;
        }

        // Override Value function to combine values of all objects
        public override int Value()
        {
            return BoundObjects.Sum(o => o.Value());
        }

        // Override FindObjectGenericStrength to use the highest strength
        public override int FindObjectGenericStrength()
        {
            return BoundObjects.Max(o => o.FindObjectGenericStrength());
        }

        // Helper function to rank rarity
        private int GetRarityRank(string rarity)
        {
            switch (rarity.ToLower())
            {
                case "common": return 1;
                case "uncommon": return 2;
                case "rare": return 3;
                case "epic": return 4;
                case "mythical": return 5;
                case "legendary": return 6;
                case "exalted": return 7;
                default: return 0;
            }
        }

        // Override TakeDamageFromObject to handle multi-object damage
        public override List<TextStorage> TakeDamageFromObject(Object o, double WielderProficiency, Architect MeleeAttacker, string DescriptiveVerb)
        {
            var announcements = new List<TextStorage>();

            foreach (var boundObject in BoundObjects.ToList()) // Use ToList to avoid modification during iteration
            {
                var damageResults = boundObject.TakeDamageFromObject(o, WielderProficiency, MeleeAttacker, DescriptiveVerb);
                announcements.AddRange(damageResults);

                if (boundObject.Integrity <= 0)
                {
                    BoundObjects.Remove(boundObject);
                }
            }

            return announcements;
        }

        // Override UpdateNames to handle multi-object names
        public void UpdateNames()
        {
            // Use the MultiObject type name
            string combinedName = string.Join("-", BoundObjects.Select(o => o.Type).Distinct());
            _referredToNames.Clear();
            AddReferredToName(combinedName);

            // Additional logic to handle named multiobjects if necessary
            base.UpdateNames(false, null, Game1.LoadedArchitects.Count > 0);
        }
    }
}