using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Structure : Entity
    {
        public string Type { get; set; }
        public string GUID { get; set; }

        public string Called()
        {
            string type = (Type ?? "").Replace("_", " ");
            if (string.IsNullOrEmpty(Name))
            {
                return Loc.S("structure.called_unnamed", ("type", type)).ToString();
            }
            if (type.Length == 0 || Name.IndexOf(type, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Name;
            }
            return Loc.S("structure.called", ("type", type), ("name", Name)).ToString();
        }

        public int HouseIndex = 0;

        public string FakeIsofractalColor { get; set; }

        public EntityList<Room> Rooms { get; set; } = new EntityList<Room>();

        public int DrawIndex = -1;

        public int Variant;

        public bool Regenerate = true;

        [System.Runtime.Serialization.OptionalField] public bool Burned;
        [System.Runtime.Serialization.OptionalField] public Dictionary<int, double> RoomFire;
        [System.Runtime.Serialization.OptionalField] public List<int> BurntRooms;

        public void BurnInterior()
        {
            if (!Burned || Rooms == null)
            {
                return;
            }
            var w = Game1.GameWorld;
            Location loc = Block?.District?.Location;
            Material wood = loc?.HomeCivilization?.CulturalWood ?? (w.Woods.Count > 0 ? w.Woods[0] : null);
            var stones = Materials.Where(m => m != null && w.Stones.Contains(m)).ToList();
            Material stone = stones.FirstOrDefault() ?? loc?.HomeCivilization?.CulturalStone ?? (w.Stones.Count > 0 ? w.Stones[0] : null);

            foreach (Room room in Rooms)
            {
                if (room?.Objects == null)
                {
                    continue;
                }
                // Burned on an earlier load (or by a fire already)? Leave it.
                if (room.Objects.Any(o => o.Burnt))
                {
                    continue;
                }
                // what was here is scorched, not gone: "burnt X", still usable (doors and stairs untouched)
                foreach (Object o in room.Objects.Where(o => !(o is Door) && !o.Type.Contains("door") && o.Type != "staircase"))
                { o.Burnt = true; o.UpdateNames(true, null, false); }
                int n = w.rnd.Next(2, 6);
                for (int i = 0; i < n; i++)
                {
                    bool timber = wood != null && (stone == null || w.rnd.Next(2) == 0);
                    Material m = timber ? wood : stone;
                    if (m == null)
                    {
                        continue;
                    }
                    room.Objects.Add(new Object(null, timber ? "log" : "block", new EntityList<Material> { m }, null) { Burnt = true });
                }
            }
        }

        public EntityList<Object> HistoricalObjects { get; set; } = new EntityList<Object>();

        public EntityList<Material> Materials { get; set; } = new EntityList<Material>();

        public List<string> PrimarySmells { get; set; } = new List<string>();
        public List<string> LightingMethods { get; set; } = new List<string>();
        public int LightLevelOf5 { get; set; } = 0;
        public int Windows { get; set; }
        public int ConstructionYear { get; set; } = 0;

        public int DoorIntegrity { get; set; } = 100;
        public Entity Owner;
        [System.Runtime.Serialization.OptionalField] public string BaseName;
        public Deity PrayingDeity;
        public Block Block;

        public int Age
        {
            get
            {
                int currentYear = (int)Math.Round(Game1.GameWorld.Cycle / 290304000);
                return currentYear - ConstructionYear;
            }
        }

        public int MarketDebtToUs { get; set; } = 0;
        [System.Runtime.Serialization.OptionalField] Dictionary<int, int> _marketDebtBy;
        Dictionary<int, int> DebtBook()
        {
            _marketDebtBy ??= new Dictionary<int, int>();
            return _marketDebtBy;
        }
        void FoldLegacyDebt(Architect a)
        {
            if (MarketDebtToUs == 0 || a == null)
            {
                return;
            }
            var book = DebtBook(); book.TryGetValue(a.ID, out int v); book[a.ID] = v + MarketDebtToUs; MarketDebtToUs = 0;
        }
        // this customer's balance with the market (negative = they owe it)
        public int MarketDebtOf(Architect a)
        {
            if (a == null)
            {
                return 0;
            }
            FoldLegacyDebt(a);
            return DebtBook().TryGetValue(a.ID, out int v) ? v : 0;
        }
        public void AddMarketDebt(Architect a, int amount)
        {
            if (a == null || amount == 0)
            {
                return;
            }
            FoldLegacyDebt(a);
            var book = DebtBook(); book.TryGetValue(a.ID, out int v);
            if (v + amount == 0)
            {
                book.Remove(a.ID);
            }
            else
            {
                book[a.ID] = v + amount;
            }
        }
        // anyone owes this market (for the shopkeeper's mood)
        public bool AnyoneOwes => MarketDebtToUs < 0 || (_marketDebtBy != null && _marketDebtBy.Values.Any(v => v < 0));
        public void ClearMarketDebts() { MarketDebtToUs = 0; _marketDebtBy?.Clear(); }
        public bool KeepsBook => Type == "market" || (Type == "cave" && Block?.District?.Location?.Type == "cove");

        public int XInDistrict { get; set; }
        public int ZInDistrict { get; set; }

        public Structure(string type, EntityList<Object> Objects, EntityList<Room> rooms, Block block, EntityList<Material> materials, List<string> primarySmells, List<string> lightingMethods, int lightLevelOf5, int windows, int constructionYear)
        {
            Type = type;

            if(type != "core")
            {
                FakeIsofractalColor = Game1.Colors[Game1.GameWorld.rnd.Next(Game1.Colors.Count())];
            }
            else
            {
                FakeIsofractalColor = "white";
            }

            GUID = Loc.En("structure.structure") + ID;      // unique and the same on every copy of the world
            Rooms = rooms;
            Block = block;

            ConstructionYear = constructionYear;

            var takenIndices = Block.Structures.Select(s => s.DrawIndex).ToHashSet();



            List<int> available = Enumerable.Range(1, 6).Where(i => !takenIndices.Contains(i)).ToList();

            if (available.Any())
            {
                this.DrawIndex = available[Game1.GameWorld.rnd.Next(available.Count)];
            }

            Block.District.Location.AllStructures.Add(this);



            if (type == "sanctum" || type == "outpost" || type == "spire")
            {
                Name = Block.District.Location.Name;
            }
            else
            {
                Name = Naming.Unique(Game1.GameWorld, Naming.Kind.Building, this, Game1.GameWorld.rnd);
            }

            Variant = Game1.GameWorld.rnd.Next(1,4);

            if (type == "shrine")
            {
                if (block.District.Location.PrimaryRace == Game1.GameWorld.GetRace("nightfell"))
                {
                    PrayingDeity = Game1.GameWorld.LightDeity;
                }
                else if (block.District.Location.PrimaryRace == Game1.GameWorld.GetRace("luminarch"))
                {
                    PrayingDeity = Game1.GameWorld.DarkDeity;
                }
                else
                {
                    if(Game1.GameWorld.rnd.Next(1,3) == 1)
                    {
                        PrayingDeity = Game1.GameWorld.LightDeity;
                    }
                    else
                    {
                        PrayingDeity = Game1.GameWorld.DarkDeity;
                    }
                }
            }

            if(!Game1.GameWorld.StructureTypes.Any(e => e.Name == Type))
            {
                Game1.GameWorld.StructureTypes.Add(new Entity(Type));
            }

            Materials = materials;
            LightLevelOf5 = lightLevelOf5;
            LightingMethods = lightingMethods;
            Windows = windows;

            ReferredToNames = new List<string>() { Name, Name + ", " + type, ID.ToString() };

            if (Type == "house" || Type == "big house")
            {
                int count = Block.Structures.Count(s => s.Type == "house" || s.Type == "big house");
                Block.District.MaxPopulation += Game1.GameWorld.HousingValue;

                AddReferredToName("house " + (count + 1).ToString());

                HouseIndex = count + 1;
            }

            Game1.GameWorld.SubjectsToWriteAbout.Add(this);
        }

        public string GetRoomStructure()
        {
            var graph = new Dictionary<Room, EntityList<Room>>();
            foreach (Room room in Rooms)
            {
                // Initialize the adjacency list for each room
                graph[room] = new EntityList<Room>();
            }

            // Map door connections to room-to-room connections
            foreach (Room room in Rooms)
            {
                foreach (Object obj in room.Objects)
                {
                    if (obj is Door door)
                    {
                        // Assuming Door has a reference to both SourceRoom and DestinationRoom
                        if (!graph[door.SourceRoom].Contains(door.DestinationRoom))
                        {
                            graph[door.SourceRoom].Add(door.DestinationRoom);
                        }
                        if (!graph[door.DestinationRoom].Contains(door.SourceRoom))
                        {
                            graph[door.DestinationRoom].Add(door.SourceRoom);
                        }
                    }
                }
            }

            // Analyze the structure based on the graph
            var visited = new EntityList<Room>();
            var roomLevels = new Dictionary<Room, int>(); // Tracks the vertical level of rooms
            int maxLevel = 0, minLevel = 0;

            void DFS(Room room, int level)
            {
                visited.Add(room);
                roomLevels[room] = level;
                maxLevel = Math.Max(maxLevel, level);
                minLevel = Math.Min(minLevel, level);

                foreach (var adjacentRoom in graph[room])
                {
                    if (!visited.Contains(adjacentRoom))
                    {
                        // Determine if the connection is vertical or horizontal by door direction
                        var door = room.Objects.OfType<Door>().FirstOrDefault(d => d.DestinationRoom == adjacentRoom);
                        int nextLevel = level;
                        if (door != null && Door.VerticalDoorDirections.Contains(door.Direction))
                        {
                            nextLevel = door.Direction == "up" ? level + 1 : level - 1;
                        }

                        DFS(adjacentRoom, nextLevel);
                    }
                }
            }

            // Start DFS from the first room, assuming it's at ground level (level 0)
            DFS(Rooms[0], 0);

            string description = (Loc.En("structure.the_structure_features") + " ");

            // Determine if the structure has towers or basements
            if (maxLevel > 1)
            {
                description += (Loc.En("structure.one_or_more_tall_towers") + " ");
            }
            if (minLevel < 0)
            {
                description += (Loc.En("structure.underground_areas") + " ");
            }


            int hallwayCount = 0;
            foreach (var room in Rooms)
            {
                int horizontalDoors = room.Objects.OfType<Door>().Count(door => Door.OrthogonalDoorDirections.Contains(door.Direction));

                if (horizontalDoors == 1)
                {
                    // assuming a hallway if a room has exactly one horizontal door
                    hallwayCount++;
                }
            }

            // For simplicity
            hallwayCount /= 2;

            if (hallwayCount > 1)
            {
                description += (Loc.En("structure.a_series_of_long_hallways") + " ");
            }

            // detect balconies or overhanging rooms Simplified check
            int balconyCount = Rooms.Count(room => room.Objects.OfType<Door>().Count(door => door.Direction == "down") == 1);
            if (balconyCount > 0)
            {
                description += (Loc.En("structure.a_balcony_or_overhanging_areas") + " ");
            }

            description = description.TrimEnd(',', ' ') + ".";

            return description;
        }

        public string GetStructureDescription()
        {
            // Random introductory sentences
            List<string> introductions = new List<string>
    {
        Loc.En("structure.you_see_a_called", ("materials", Materials[0].Name), ("type", Type), ("T", Name)),
        Loc.En("structure.the_named_stands_before_you", ("materials", Materials[0].Name), ("type", Type), ("T", Name)),
        Loc.En("structure.in_front_of_you_is_a", ("materials", Materials[0].Name), ("type", Type), ("T", Name)),
        Loc.En("structure.you_come_across_a_made_of", ("type", Type), ("materials", Materials[0].Name), ("T", Name))
    };

            // Select a random introduction
            string introduction = introductions[Game1.GameWorld.rnd.Next(introductions.Count())];

            string description = introduction + " ";

            int directionalRoomsCount = 0;
            int verticalRoomsCount = 0;

            // Determine the count of directional and vertical rooms
            foreach (Room room in Rooms)
            {
                foreach (Object obj in room.Objects)
                {
                    if (obj is Door door)
                    {
                        if (Door.OrthogonalDoorDirections.Contains(door.Direction))
                        {
                            directionalRoomsCount++;
                        }
                        else if (Door.VerticalDoorDirections.Contains(door.Direction))
                        {
                            verticalRoomsCount++;
                        }
                    }
                }
            }

            // Describe general size
            string sizeDescription = "";
            if (verticalRoomsCount > directionalRoomsCount)
            {
                if (Rooms.Count() < 5)
                {
                    sizeDescription = "short";
                }
                else if (Rooms.Count() < 10)
                {
                    sizeDescription = "tall";
                }
                else if (Rooms.Count() < 20)
                {
                    sizeDescription = "towering";
                }
                else
                {
                    sizeDescription = "skyscraping";
                }
            }
            else
            {
                if (Rooms.Count() < 3)
                {
                    sizeDescription = Loc.En("structure.quite_small");
                }
                else if (Rooms.Count() < 5)
                {
                    sizeDescription = Loc.En("structure.averagely_sized");
                }
                else if (Rooms.Count() < 10)
                {
                    sizeDescription = Loc.En("structure.fairly_large");
                }
                else if (Rooms.Count() < 20)
                {
                    sizeDescription = Loc.En("structure.very_expansive");
                }
                else
                {
                    sizeDescription = Loc.En("structure.absolutely_monumental");
                }
            }

            // Describe lighting
            string lightingDescription = LightingMethods.Count() > 0 ? Loc.En("structure.lit_by", ("T", String.Join(", ", LightingMethods))) : "";

            // Describe age
            string ageDescription;

            if (Age < 10)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? Loc.En("structure.it_appears_very_recently_made") : Loc.En("structure.it_looks_recently_constructed");
            }
            else if (Age < 50)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? Loc.En("structure.the_structure_bears_few_signs_of") : Loc.En("structure.it_shows_minimal_signs_of_wear");
            }
            else if (Age < 75)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? Loc.En("structure.it_looks_like_it_was_built") : Loc.En("structure.it_must_have_been_built_quite");
            }
            else if (Age < 100)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? Loc.En("structure.it_must_have_been_built_very") : Loc.En("structure.the_structure_shows_wear_from_a");
            }
            else
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? Loc.En("structure.it_is_ancient_bearing_the_marks") : Loc.En("structure.it_is_extremely_worn_from_passage");
            }

            // Combine descriptions with a 50% chance to alter their order
            bool isLightingFirst = Game1.GameWorld.rnd.Next(2) == 0; // 50% chance
            if (isLightingFirst)
            {
                description += Loc.En("structure.it_is_and_it_is", ("lightingDescription", lightingDescription), ("sizeDescription", sizeDescription), ("ageDescription", ageDescription));
            }
            else
            {
                description += $"{Game1.Capitalize(ageDescription)}, {sizeDescription}, and {lightingDescription}.";
            }

            // Clean up the description
            return description.Replace("..", ".").Trim();
        }



        public Structure()
        {

        }
    }
}
