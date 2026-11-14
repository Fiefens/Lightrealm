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

        public int HouseIndex = 0;

        public string FakeIsofractalColor { get; set; }

        public EntityList<Room> Rooms { get; set; } = new EntityList<Room>();

        public int DrawIndex = -1;

        public int Variant;

        public bool Regenerate = true;

        /// <summary>
        /// Razed: the building stands as a burned-out shell. Whenever its rooms exist (now, or each time the
        /// district loads) everything in them but the doors and named heirlooms is gone, and the floor is littered
        /// with the blocks and timber it was built from.
        /// </summary>
        [System.Runtime.Serialization.OptionalField] public bool Burned;

        /// <summary>Strips the rooms down to rubble. Safe to call repeatedly.</summary>
        public void BurnInterior()
        {
            if (!Burned || Rooms == null) return;
            var w = Game1.GameWorld;
            Location loc = Block?.District?.Location;
            Material wood = loc?.HomeCivilization?.CulturalWood ?? (w.Woods.Count > 0 ? w.Woods[0] : null);
            var stones = Materials.Where(m => m != null && w.Stones.Contains(m)).ToList();
            Material stone = stones.FirstOrDefault() ?? loc?.HomeCivilization?.CulturalStone ?? (w.Stones.Count > 0 ? w.Stones[0] : null);

            foreach (Room room in Rooms)
            {
                if (room?.Objects == null) continue;
                // Rubble already there (burned on an earlier load)? Leave it.
                if (room.Objects.Any(o => o.Type == "block" || o.Type == "log") && room.Objects.All(o => o.Type == "block" || o.Type == "log" || o.Type.Contains("door") || o.Type == "staircase" || o.Name != null)) continue;
                foreach (Object o in room.Objects.Where(o => !o.Type.Contains("door") && o.Type != "staircase" && o.Name == null).ToList())
                    room.Objects.Remove(o);
                int n = w.rnd.Next(2, 6);
                for (int i = 0; i < n; i++)
                {
                    bool timber = wood != null && (stone == null || w.rnd.Next(2) == 0);
                    Material m = timber ? wood : stone;
                    if (m == null) continue;
                    room.Objects.Add(new Object(null, timber ? "log" : "block", new EntityList<Material> { m }, null));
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

            GUID = "structure-" + ID;      // unique and the same on every copy of the world (a random Guid broke determinism)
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
                Name = Game1.GameWorld.GenerateUniqueName("1S" + (Game1.GameWorld.rnd.Next(2, 4)) + "s 1S" + (Game1.GameWorld.rnd.Next(2, 4)) + "s", this, Game1.GameWorld.rnd);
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
            int maxLevel = 0, minLevel = 0; // Track highest and lowest levels for tower and basement detection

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

            string description = "The structure features ";

            // Determine if the structure has towers or basements
            if (maxLevel > 1) description += "one or more tall towers, ";
            if (minLevel < 0) description += "underground areas, ";


            int hallwayCount = 0;
            foreach (var room in Rooms)
            {
                int horizontalDoors = room.Objects.OfType<Door>().Count(door => Door.OrthogonalDoorDirections.Contains(door.Direction));

                if (horizontalDoors == 1)
                {
                    // Assuming a hallway if a room has exactly one horizontal door (leading to another room in a linear fashion)
                    hallwayCount++;
                }
            }

            // For simplicity, assuming every two rooms with one horizontal door each count as one hallway
            hallwayCount /= 2;

            if (hallwayCount > 1) description += "a series of long hallways, ";

            // Detect balconies or overhanging rooms
            // Simplified check: Any room with a single 'down' door could be considered as a balcony or overhang
            int balconyCount = Rooms.Count(room => room.Objects.OfType<Door>().Count(door => door.Direction == "down") == 1);
            if (balconyCount > 0) description += "a balcony or overhanging areas, ";

            description = description.TrimEnd(',', ' ') + ".";

            return description;
        }

        public string GetStructureDescription()
        {
            // Random introductory sentences
            List<string> introductions = new List<string>
    {
        $"You see a {Materials[0].Name} {Type} called {Name}.",
        $"The {Materials[0].Name} {Type} named {Name} stands before you.",
        $"In front of you is a {Materials[0].Name} {Type} known as {Name}.",
        $"You come across a {Type} made of {Materials[0].Name} known as {Name}."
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
                            directionalRoomsCount++;
                        else if (Door.VerticalDoorDirections.Contains(door.Direction))
                            verticalRoomsCount++;
                    }
                }
            }

            // Describe general size
            string sizeDescription = "";
            if (verticalRoomsCount > directionalRoomsCount)
            {
                if (Rooms.Count() < 5)
                    sizeDescription = "short";
                else if (Rooms.Count() < 10)
                    sizeDescription = "tall";
                else if (Rooms.Count() < 20)
                    sizeDescription = "towering";
                else
                    sizeDescription = "skyscraping";
            }
            else
            {
                if (Rooms.Count() < 3)
                    sizeDescription = "quite small";
                else if (Rooms.Count() < 5)
                    sizeDescription = "averagely sized";
                else if (Rooms.Count() < 10)
                    sizeDescription = "fairly large";
                else if (Rooms.Count() < 20)
                    sizeDescription = "very expansive";
                else
                    sizeDescription = "absolutely monumental";
            }

            // Describe lighting
            string lightingDescription = LightingMethods.Count() > 0 ? $"lit by {String.Join(", ", LightingMethods)}" : "";

            // Describe age
            string ageDescription;

            if (Age < 10)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? "It appears very recently made" : "It looks recently constructed";
            }
            else if (Age < 50)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? "The structure bears few signs of age" : "It shows minimal signs of wear";
            }
            else if (Age < 75)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? "It looks like it was built long ago" : "It must have been built quite some time ago";
            }
            else if (Age < 100)
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? "It must have been built very far in the past" : "The structure shows wear from a distant past";
            }
            else
            {
                ageDescription = Game1.GameWorld.rnd.Next(2) == 0 ? "It is ancient, bearing the marks of ages" : "It is extremely worn, from passage of countless years";
            }

            // Combine descriptions with a 50% chance to alter their order
            bool isLightingFirst = Game1.GameWorld.rnd.Next(2) == 0; // 50% chance
            if (isLightingFirst)
            {
                description += $"It is {lightingDescription} and it is {sizeDescription}. {ageDescription}.";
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
