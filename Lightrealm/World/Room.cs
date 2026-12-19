using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Room : Entity
    {
        public EntityList<Object> Objects { get; set; } = new EntityList<Object>();

        public Structure Structure;

        public bool IsCrypt { get; set; }

        [NonSerialized] public double FrozenUntilCycle;
        [NonSerialized] public int FreezeExemptId;



        // Step 2: for each group, assign evenly spaced rotations between π/6 and 11π/6
        static void SpaceDoors(List<Object> group)
        {
            int count = group.Count;
            if (count == 0)
            {
                return;
            }

            double min = Math.PI / 6.0;              // start at 30°
            double max = (2 * Math.PI) - min;        // end at 330°
            double range = max - min;

            if (count == 1)
            {
                group[0].Rotation = Game1.GameWorld.rnd.NextDouble() * range + min;
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    double fraction = (i + 1.0) / (count + 1.0);
                    group[i].Rotation = min + fraction * range;
                }
            }
        }

        public void FixRotation()
        {
            // Step 1: group into 4 lists
            List<Object> north = new();
            List<Object> south = new();
            List<Object> east = new();
            List<Object> west = new();

            foreach (Object o in Objects)
            {
                if (o is Door d && d.Direction is not ("down" or "up"))
                {
                    switch (d.Direction.ToLower())
                    {
                        case "north": north.Add(o); break;
                        case "south": south.Add(o); break;
                        case "east": east.Add(o); break;
                        case "west": west.Add(o); break;
                    }
                }
                else if (o.Type == "exit door")
                {
                    int wall = o.ID % 4;
                    switch (wall)
                    {
                        case 0: north.Add(o); break;
                        case 1: east.Add(o); break;
                        case 2: south.Add(o); break;
                        case 3: west.Add(o); break;
                    }
                }
            }


            SpaceDoors(north);
            SpaceDoors(south);
            SpaceDoors(east);
            SpaceDoors(west);
        }




        public EntityList<Object> ObjectsToRemove { get; set; } = new EntityList<Object>();
        public EntityList<Object> ObjectsToAdd { get; set; } = new EntityList<Object>();

        public EntityList<Architect> Architects { get; set; } = new EntityList<Architect>();

        public EntityList<Architect> ArchitectsToRemove { get; set; } = new EntityList<Architect>();

        public bool TriedBreak = false;
        public int Integrity = 5;

        public Room(Structure structure, EntityList<Object> objects, EntityList<Architect> architects, EntityList<Architect> architectsToRemove)
        {
            Structure = structure;
            Objects = objects;
            Architects = architects;
            ArchitectsToRemove = architectsToRemove;
        }

        public int NumberOfDoors()
        {
            int Doors = 0;
            foreach(Object o in Objects)
            {
                if(o is Door)
                {
                    Doors++;
                }
            }
            return Doors;
        }

        public Door FindQuickestExitDoor()
        {
            if (Structure == null || Structure.Rooms == null || Structure.Rooms.Count() == 0)
            {
                return null;
            }

            Room exitRoom = Structure.Rooms[0];
            if (this == exitRoom)
            {
                return null; // Already in the exit room
            }

            // Use BFS to find the shortest path to the exit room
            Queue<Room> queue = new Queue<Room>();
            Dictionary<Room, Door> cameFrom = new Dictionary<Room, Door>();
            var visited = new HashSet<Room>();

            queue.Enqueue(this);
            visited.Add(this);

            while (queue.Count() > 0)
            {
                Room currentRoom = queue.Dequeue();

                foreach (Object obj in currentRoom.Objects)
                {
                    if (obj is Door door)
                    {
                        Room nextRoom = door.DestinationRoom;
                        if (!visited.Contains(nextRoom))
                        {
                            visited.Add(nextRoom);
                            queue.Enqueue(nextRoom);
                            cameFrom[nextRoom] = door;

                            if (nextRoom == exitRoom)
                            {
                                // Backtrack to find the first door in the path
                                Door quickestDoor = door;
                                while (cameFrom.ContainsKey(currentRoom) && cameFrom[currentRoom] != null)
                                {
                                    quickestDoor = cameFrom[currentRoom];
                                    currentRoom = quickestDoor.SourceRoom;
                                }
                                return quickestDoor;
                            }
                        }
                    }
                }
            }

            return null; // No path to exit room found
        }

        public Door FindQuickestDoorToRoom(Room targetRoom)
        {
            if (Structure == null || Structure.Rooms == null || Structure.Rooms.Count() == 0 || targetRoom == null)
            {
                return null;
            }

            if (this == targetRoom)
            {
                return null; // Already in the target room
            }

            // Use BFS to find the shortest path to the target room
            Queue<Room> queue = new Queue<Room>();
            Dictionary<Room, Door> cameFrom = new Dictionary<Room, Door>();
            var visited = new HashSet<Room>();

            queue.Enqueue(this);
            visited.Add(this);

            while (queue.Count() > 0)
            {
                Room currentRoom = queue.Dequeue();

                foreach (Object obj in currentRoom.Objects)
                {
                    if (obj is Door door)
                    {
                        Room nextRoom = door.DestinationRoom;
                        if (!visited.Contains(nextRoom))
                        {
                            visited.Add(nextRoom);
                            queue.Enqueue(nextRoom);
                            cameFrom[nextRoom] = door;

                            if (nextRoom == targetRoom)
                            {
                                // Backtrack to find the first door in the path
                                Door quickestDoor = door;
                                while (cameFrom.ContainsKey(currentRoom) && cameFrom[currentRoom] != null)
                                {
                                    quickestDoor = cameFrom[currentRoom];
                                    currentRoom = quickestDoor.SourceRoom;
                                }
                                return quickestDoor;
                            }
                        }
                    }
                }
            }

            return null; // No path to target room found
        }

        public Room()
        {

        }
        public void PopulateRoom()
        {
            Civilization RoomCiv = Structure.Block.District.Location.HomeCivilization;
            int VerticalDecider = Game1.GameWorld.rnd.Next(1, 5);

            // Helper function to create and add objects
            void AddObject(string type, Material material, bool isContainer = false)
            {
                Object o = new Object(null, type, new EntityList<Material> { material }, null);
                o.Room = this; o.Block = this.Structure.Block;
                Objects.Add(o);
            }

            if (Structure.Type == "spire")
            {
                Material m = Structure.Block.District.Location.PrimaryRace == Game1.GameWorld.GetRace("nightfell") ? Game1.GameWorld.Darkstone : Game1.GameWorld.Illuminite;
                int Position = Structure.Rooms.IndexOf(this);

                // Add exit door if it's the first room
                if (Position == 0)
                {
                    AddObject("exit door", m);
                }

                // Add random number of bookcases
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("bookcase", m);

                // Add random number of altars
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("altar", m);

                // Add random number of tables
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("table", m);

                // Add random number of chairs
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("chair", m);

                // Add doors to connect with other rooms, if applicable
                if (Position != 0)
                {
                    Door downStaircase = new Door(this, Structure.Rooms[Position - 1], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downStaircase);

                    Door upStaircase = new Door(Structure.Rooms[Position - 1], this, "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[Position - 1].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[Position - 1].Objects.Add(upStaircase);
                }

                if (Position == Structure.Rooms.Count() - 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure78", false, null));
                }

                if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("general",false, null));
                }
            }
            else if (Structure.Type == "tower" || Structure.Type == ExtraPlaces.Shaft)   // (a commune's shaft: a tower)
            {
                Material m = Game1.GameWorld.Stones[Game1.GameWorld.rnd.Next(Game1.GameWorld.Stones.Count())];
                int Position = Structure.Rooms.IndexOf(this);

                // Add exit door if it's the first room
                if (Position == 0)
                {
                    AddObject("exit door", m);
                }

                // Add random number of bookcases
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("bookcase", m);

                // Add random number of tables
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("table", m);

                // Add random number of chairs
                for (int i = Game1.GameWorld.rnd.Next(0, 2); i > 0; i--)
                    AddObject("chair", m);

                // Add doors to connect with other rooms, if applicable
                if (Position != 0)
                {
                    Door downStaircase = new Door(this, Structure.Rooms[Position - 1], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downStaircase);

                    Door upStaircase = new Door(Structure.Rooms[Position - 1], this, "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[Position - 1].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[Position - 1].Objects.Add(upStaircase);
                }

                if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                }
            }
            else if (Structure.Type == "sanctum")
            {
                int Position = Structure.Rooms.IndexOf(this);

                // Generate loot if applicable
                if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                }

                if (Position == 0)
                {
                    // First room specific setup
                    AddObject("exit door", Game1.GameWorld.Glass);  // Entrance door for the first room

                    // Door leading to the next room
                    string ForwardDirection = Door.OrthogonalDoorDirections[Game1.GameWorld.rnd.Next(Door.OrthogonalDoorDirections.Count())];
                    Door forwardDoor = new Door(this, Structure.Rooms[Position + 1], ForwardDirection, null, "door", new EntityList<Material> { Game1.GameWorld.Archaeon }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(forwardDoor);
                }
                else if (Position == Structure.Rooms.Count() - 1)
                {
                    // Last room specific setup Door leading back to the previous room
                    string BackwardDirection = Door.OrthogonalDoorDirections[Game1.GameWorld.rnd.Next(Door.OrthogonalDoorDirections.Count())];
                    Door backwardDoor = new Door(this, Structure.Rooms[Position - 1], BackwardDirection, null, "door", new EntityList<Material> { Game1.GameWorld.Archaeon }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(backwardDoor);

                    // Logic to find and place an artifact in the final room of the sanctum
                    Object Artifact = null;
                    foreach (Object o in Structure.HistoricalObjects)
                    {
                        if (Game1.GameWorld.AllLegendarySpells.Contains(o.SpecialKnowledge))
                        {
                            Structure.HistoricalObjects.Remove(o);
                            Artifact = o;
                            break;
                        }
                    }

                    if (Artifact != null)
                    {
                        Object pedestal = new Object(null, "pedestal", new EntityList<Material>() { Game1.GameWorld.Archaeon }, null);
                        pedestal.ContainedObjects.Add(Artifact);
                        Objects.Add(pedestal);
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure56", false, null));
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure910", false, null));
                    }
                }
                else
                {
                    // middle rooms setup Door leading back to the previous room
                    string BackwardDirection = Door.OrthogonalDoorDirections[Game1.GameWorld.rnd.Next(Door.OrthogonalDoorDirections.Count())];
                    Door backwardDoor = new Door(this, Structure.Rooms[Position - 1], BackwardDirection, null, "door", new EntityList<Material> { Game1.GameWorld.Archaeon }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(backwardDoor);

                    Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                    // Door leading to the next room
                    string ForwardDirection = Door.OrthogonalDoorDirections[Game1.GameWorld.rnd.Next(Door.OrthogonalDoorDirections.Count())];
                    Door forwardDoor = new Door(this, Structure.Rooms[Position + 1], ForwardDirection, null, "door", new EntityList<Material> { Game1.GameWorld.Archaeon }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(forwardDoor);
                }
            }
            else if (Structure.Block.District.Location.Layout == "archway")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);
                int TotalRooms = Structure.Rooms.Count();
                int ThirdRooms = TotalRooms / 3;

                string GetOppositeDirection(string direction)
                {
                    switch (direction.ToLower())
                    {
                        case "north": return "south";
                        case "south": return "north";
                        case "east": return "west";
                        case "west": return "east";
                        case "up": return "down";
                        case "down": return "up";
                        default: throw new ArgumentException(Loc.En("room.invalid_direction"), nameof(direction));
                    }
                }

                if (Position == 0)
                {
                    // Room X: Entrance door and door up to the next room
                    AddObject("exit door", m);
                    Door upStaircase = new Door(this, Structure.Rooms[Position + 1], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(upStaircase);
                }
                else if (Position < ThirdRooms - 1)
                {
                    // Left side O's: Up door to the next room and down door to the previous
                    Door upStaircase = new Door(this, Structure.Rooms[Position + 1], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(upStaircase);
                    Door downStaircase = new Door(this, Structure.Rooms[Position - 1], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downStaircase);
                }
                else if (Position == ThirdRooms - 1)
                {
                    // Room F: Door in Direction A to the next room and down door to the previous
                    string directionA = new List<string> { "north", "east", "south", "west" }[Game1.GameWorld.rnd.Next(4)];
                    Door directionADoor = new Door(this, Structure.Rooms[Position + 1], directionA, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(directionADoor);
                    Door downStaircase = new Door(this, Structure.Rooms[Position - 1], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downStaircase);
                }
                else if (Position < 2 * ThirdRooms - 1)
                {
                    // Top O's: Direction A door to the next room and Direction B door to the previous
                    Door previousDirectionADoor = Structure.Rooms[Position - 1].Objects.OfType<Door>().FirstOrDefault(d => d.Type == "door" && (d.Direction == "north" || d.Direction == "east" || d.Direction == "south" || d.Direction == "west"));
                    if (previousDirectionADoor == null)
                    {
                        throw new Exception(Loc.En("room.previous_direction_door_not_found"));
                    }
                    string directionA = previousDirectionADoor.Direction;
                    string directionB = GetOppositeDirection(directionA);

                    Door directionADoor = new Door(this, Structure.Rooms[Position + 1], directionA, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(directionADoor);
                    Door directionBDoor = new Door(this, Structure.Rooms[Position - 1], directionB, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(directionBDoor);
                }
                else if (Position == 2 * ThirdRooms - 1)
                {
                    // Room C: Direction B door to the previous and down door to the next set of O's
                    Door previousDirectionADoor = Structure.Rooms[Position - 1].Objects.OfType<Door>().FirstOrDefault(d => d.Type == "door" && (d.Direction == "north" || d.Direction == "east" || d.Direction == "south" || d.Direction == "west"));
                    if (previousDirectionADoor == null)
                    {
                        throw new Exception(Loc.En("room.previous_direction_door_not_found"));
                    }
                    string directionA = previousDirectionADoor.Direction;
                    string directionB = GetOppositeDirection(directionA);

                    Door directionBDoor = new Door(this, Structure.Rooms[Position - 1], directionB, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(directionBDoor);
                    Door downStaircase = new Door(this, Structure.Rooms[Position + 1], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downStaircase);
                }
                else if (Position < TotalRooms - 1)
                {
                    // Right side O's: Down door to the next room and up door to the previous
                    Door downStaircase = new Door(this, Structure.Rooms[Position + 1], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downStaircase);
                    Door upStaircase = new Door(this, Structure.Rooms[Position - 1], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(upStaircase);
                }
                else
                {
                    // Room D: Exit door and up door to the previous
                    AddObject("exit door", m);
                    Door upStaircase = new Door(this, Structure.Rooms[Position - 1], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(upStaircase);
                }
            }
            else if (Structure.Type == "core" || Structure.Type == "heart")
            {
                Material m = Structure.Type == "core" ? Structure.Block.District.Location.HomeCivilization.CulturalGemstone : Game1.GameWorld.ShadeSludge;
                int Position = Structure.Rooms.IndexOf(this);

                // Core room does not create doors
                if (Position == 0)
                {
                    // Add entrance door
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the existing rooms
                    int randomExistingRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to the random existing room
                    Door newDoor = new Door(this, Structure.Rooms[randomExistingRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from the random existing room to the current room in the opposite direction
                    string oppositeDirection = OppositeDirection(direction);
                    Door returnRoomDoor = new Door(Structure.Rooms[randomExistingRoomIndex], this, oppositeDirection, null, oppositeDirection == "up" || oppositeDirection == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomExistingRoomIndex].NumberOfDoors(), Structure.Block, Structure, Structure.Rooms[randomExistingRoomIndex]);
                    Structure.Rooms[randomExistingRoomIndex].Objects.Add(returnRoomDoor);
                }

                string OppositeDirection(string direction)
                {
                    switch (direction)
                    {
                        case "north": return "south";
                        case "east": return "west";
                        case "south": return "north";
                        case "west": return "east";
                        case "up": return "down";
                        case "down": return "up";
                        default: return "";
                    }
                }
            }
            else if (Structure.Type == "fortress" || Structure.Type == "monument" || Structure.Type == "stronghold")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                string GetOppositeDirection(string direction)
                {
                    switch (direction.ToLower())
                    {
                        case "north":
                            return "south";
                        case "south":
                            return "north";
                        case "east":
                            return "west";
                        case "west":
                            return "east";
                        case "up":
                            return "down";
                        case "down":
                            return "up";
                        default:
                            throw new ArgumentException(Loc.En("room.invalid_direction"), nameof(direction));
                    }
                }

                // First room (core room) setup
                if (Position == 0)
                {
                    // Add exit door
                    AddObject("exit door", m);
                }
                else // Attach to an existing room
                {
                    // Determine the range of rooms to bias towards
                    int lowerBound = Math.Max(0, Position - 3);
                    int randomIndex = Game1.GameWorld.rnd.Next(lowerBound, Position); // Ensure we only select rooms that have been processed

                    // Pick a random direction to connect to the selected room
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create a door in the current room, connecting to the selected room
                    Door newDoor = new Door(this, Structure.Rooms[randomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, this.NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Add opposite door in the connected room
                    string oppositeDirection = GetOppositeDirection(direction);
                    Door oppositeDoor = new Door(Structure.Rooms[randomIndex], this, oppositeDirection, null, oppositeDirection == "up" || oppositeDirection == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomIndex].NumberOfDoors(), Structure.Block, Structure, Structure.Rooms[randomIndex]);
                    Structure.Rooms[randomIndex].Objects.Add(oppositeDoor);
                }
            }
            else if (Structure.Block.District.Location.Layout == "hallway")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                string GetOppositeDirection(string direction)
                {
                    switch (direction.ToLower())
                    {
                        case "north":
                            return "south";
                        case "south":
                            return "north";
                        case "east":
                            return "west";
                        case "west":
                            return "east";
                        case "up":
                            return "down";
                        case "down":
                            return "up";
                        default:
                            throw new ArgumentException(Loc.En("room.invalid_direction"), nameof(direction));
                    }
                }

                // Generate the initial direction randomly for the first room
                string[] horizontalDirections = new string[] { "north", "east", "south", "west" };
                string direction = "";
                string oppositeDirection = "";

                if (Position == 0)
                {
                    // First room setup: Add exit door
                    AddObject("exit door", m);
                }
                else if (Position == 1)
                {
                    // For the second room, generate a random primary direction
                    direction = horizontalDirections[Game1.GameWorld.rnd.Next(horizontalDirections.Length)];
                    oppositeDirection = GetOppositeDirection(direction);

                    // Create door to the previous room
                    Door newDoor = new Door(this, Structure.Rooms[Position - 1], oppositeDirection, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door in the previous room connecting back to the current room
                    Door previousRoomDoor = new Door(Structure.Rooms[Position - 1], this, direction, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[Position - 1].NumberOfDoors(), Structure.Block, Structure, Structure.Rooms[Position - 1]);
                    Structure.Rooms[Position - 1].Objects.Add(previousRoomDoor);
                }
                else
                {
                    // For all subsequent rooms, scan the previous room for the primary direction
                    Room previousRoom = Structure.Rooms[Position - 1];
                    Door primaryDoor = previousRoom.Objects.OfType<Door>().FirstOrDefault();
                    if (primaryDoor != null)
                    {
                        direction = GetOppositeDirection(primaryDoor.Direction);
                        oppositeDirection = primaryDoor.Direction;

                        // Create door to the previous room
                        Door newDoor = new Door(this, previousRoom, oppositeDirection, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                        Objects.Add(newDoor);

                        // Create door in the previous room connecting back to the current room
                        Door previousRoomDoor = new Door(previousRoom, this, direction, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, previousRoom.NumberOfDoors(), Structure.Block, Structure, previousRoom);
                        previousRoom.Objects.Add(previousRoomDoor);
                    }
                }
            }
            else if (Structure.Type == "keep")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Type == "monastery")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Type == "dock")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Type == "hoard")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Block.District.Location.Layout == "pyramid" || Structure.Type == "commune")
            {
                string GetOppositeDirection(string direction)
                {
                    switch (direction.ToLower())
                    {
                        case "north": return "south";
                        case "south": return "north";
                        case "east": return "west";
                        case "west": return "east";
                        case "up": return "down";
                        case "down": return "up";
                        default: throw new ArgumentException(Loc.En("room.invalid_direction"), nameof(direction));
                    }
                }

                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);
                int TotalRooms = Structure.Rooms.Count();

                int firstFloorCount, secondFloorCount, thirdFloorCount;

                if (Structure.Type == "commune")
                {
                    firstFloorCount = TotalRooms / 6;
                    secondFloorCount = TotalRooms * 2 / 6;
                    thirdFloorCount = TotalRooms - firstFloorCount - secondFloorCount;
                }
                else
                {
                    firstFloorCount = TotalRooms / 2;
                    secondFloorCount = (TotalRooms - firstFloorCount) * 2 / 3;
                    thirdFloorCount = TotalRooms - firstFloorCount - secondFloorCount;
                }

                int firstStart = 0;
                int secondStart = firstStart + firstFloorCount;
                int thirdStart = secondStart + secondFloorCount;

                // Exit door in the first room
                if (Position == 0)
                {
                    AddObject("exit door", m);
                }

                // Horizontal floor connections
                if (
                    // Connect on 1st floor
                    (Position >= firstStart && Position < secondStart - 1) ||
                    // Connect on 2nd floor
                    (Position >= secondStart && Position < thirdStart - 1) ||
                    // Connect on 3rd floor
                    (Position >= thirdStart && Position < TotalRooms - 1)
                )
                {
                    int connectTo = Position + 1;
                    string direction = new List<string> { "north", "east", "south", "west" }[Game1.GameWorld.rnd.Next(4)];
                    string opposite = GetOppositeDirection(direction);

                    Door door = new Door(this, Structure.Rooms[connectTo], direction, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Door reverse = new Door(Structure.Rooms[connectTo], this, opposite, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[connectTo].NumberOfDoors(), Structure.Block, Structure, Structure.Rooms[connectTo]);

                    Objects.Add(door);
                    Structure.Rooms[connectTo].Objects.Add(reverse);
                }

                // Vertical floor connections
                if (Position == secondStart - 1) // Last room of 1st floor → 1st room of 2nd floor
                {
                    int next = Position + 1;
                    Door up = new Door(this, Structure.Rooms[next], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Door down = new Door(Structure.Rooms[next], this, "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[next].NumberOfDoors(), Structure.Block, Structure, Structure.Rooms[next]);

                    Objects.Add(up);
                    Structure.Rooms[next].Objects.Add(down);
                }
                else if (Position == thirdStart - 1) // Last room of 2nd floor → 1st room of 3rd floor
                {
                    int next = Position + 1;
                    Door up = new Door(this, Structure.Rooms[next], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Door down = new Door(Structure.Rooms[next], this, "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[next].NumberOfDoors(), Structure.Block, Structure, Structure.Rooms[next]);

                    Objects.Add(up);
                    Structure.Rooms[next].Objects.Add(down);
                }
            }
            else if (Structure.Type == "scaffold")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalGemstone;
                // Isofractal scaffolds are drawn in their own gem colour
                if (Structure.Block.District.Location.PrimaryRace?.Name == "isofractal" && !string.IsNullOrEmpty(Structure.FakeIsofractalColor))
                {
                    var matching = Game1.GameWorld.Gemstones.Where(g => g.Color == Structure.FakeIsofractalColor);
                    if (matching.Count() > 0)
                    {
                        m = matching[Math.Abs(Structure.ID) % matching.Count()]; // the same gem in every room of this scaffold
                    }
                }
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Type == "scum")
            {
                Material m = Game1.GameWorld.ShadeSludge;   // shade buildings are sludge through and through, never stone
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Type == "ship")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west", "up", "down" }[Game1.GameWorld.rnd.Next(6)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        case "up":
                            oppositeDirection = "down";
                            break;
                        case "down":
                            oppositeDirection = "up";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, direction == "up" || direction == "down" ? "staircase" : "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Block.District.Location.Layout == "toroid")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);
                int TotalRooms = Structure.Rooms.Count();

                // Horizontal directions
                string[] horizontalDirections = new string[] { "north", "east", "south", "west" };

                if(Position == 0)
                {
                    AddObject("exit door", m);
                }

                // Connect rooms in a linear path
                if (Position < TotalRooms - 1)
                {
                    // Determine the direction randomly for the first room
                    string direction = horizontalDirections[Game1.GameWorld.rnd.Next(horizontalDirections.Length)];

                    // Create door to the next room
                    Door nextRoomDoor = new Door(this, Structure.Rooms[Position + 1], direction, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(nextRoomDoor);

                    // Create door from the next room back to this room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[Position + 1], this, oppositeDirection, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[Position + 1].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[Position + 1].Objects.Add(previousRoomDoor);
                }
                else
                {
                    // Connect the last room back to the first room
                    string direction = horizontalDirections[Game1.GameWorld.rnd.Next(horizontalDirections.Length)];

                    // Create door to the first room
                    Door firstRoomDoor = new Door(this, Structure.Rooms[0], direction, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(firstRoomDoor);

                    // Create door from the first room back to the last room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[0], this, oppositeDirection, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[0].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[0].Objects.Add(previousRoomDoor);
                }
            }
            else if (Structure.Type == "tower")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                if(Position == 0)
                {
                    AddObject("exit door", m);
                }

                // Connect rooms in a linear upward progression
                if (Position < Structure.Rooms.Count() - 1)
                {
                    // Create an upward staircase to the next room
                    Door upDoor = new Door(this, Structure.Rooms[Position + 1], "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(upDoor);

                    // Create a downward staircase from the next room back to this room
                    Door downDoor = new Door(Structure.Rooms[Position + 1], this, "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[Position + 1].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[Position + 1].Objects.Add(downDoor);
                }
            }
            else if (Structure.Block.District.Location.Layout == "towers")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Core room
                if (Position == 0)
                {
                    // Core room setup, no doors needed for now
                    AddObject("exit door", m);
                }
                else
                {
                    // Attach the room linearly and vertically to a random room
                    List<int> availablePositions = new List<int>();
                    for (int i = 0; i < Position; i++)
                    {
                        availablePositions.Add(i);
                    }

                    int randomPreviousRoomIndex = availablePositions[Game1.GameWorld.rnd.Next(availablePositions.Count())];

                    // Create an upward staircase to the current room
                    Door upDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, "up", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(upDoor);

                    // Create a downward staircase from the current room back to the previous room
                    Door downDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], "down", null, "staircase", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(downDoor);
                }
            }
            else
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                if (Position == 0)
                {
                    // Add entrance door for the first room
                    AddObject("exit door", m);
                }
                else
                {
                    // Randomly attach this room to any of the previous rooms orthogonally
                    int randomPreviousRoomIndex = Game1.GameWorld.rnd.Next(Position);
                    string direction = new List<string> { "north", "east", "south", "west" }[Game1.GameWorld.rnd.Next(4)];

                    // Create door from current room to previous room
                    Door newDoor = new Door(this, Structure.Rooms[randomPreviousRoomIndex], direction, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, NumberOfDoors(), Structure.Block, Structure, this);
                    Objects.Add(newDoor);

                    // Create door from previous room to current room in the opposite direction
                    string oppositeDirection;
                    switch (direction)
                    {
                        case "north":
                            oppositeDirection = "south";
                            break;
                        case "east":
                            oppositeDirection = "west";
                            break;
                        case "south":
                            oppositeDirection = "north";
                            break;
                        case "west":
                            oppositeDirection = "east";
                            break;
                        default:
                            oppositeDirection = "north"; // default case, should not be hit
                            break;
                    }
                    Door previousRoomDoor = new Door(Structure.Rooms[randomPreviousRoomIndex], this, oppositeDirection, null, "door", new EntityList<Material> { m }, false, false, null, null, 255, false, Structure.Rooms[randomPreviousRoomIndex].NumberOfDoors(), Structure.Block, Structure, this);
                    Structure.Rooms[randomPreviousRoomIndex].Objects.Add(previousRoomDoor);
                }
            }




            //start populating items





            if (Structure.Type == "house")
            {
                // Adding beds
                for (int i = Game1.GameWorld.rnd.Next(1, 2); i > 0; i--)
                    AddObject("bed", RoomCiv.CulturalWood, true);

                // Adding tables
                for (int i = Game1.GameWorld.rnd.Next(0, 3); i > 0; i--)
                    AddObject("table", RoomCiv.CulturalWood, true);

                // Adding chairs
                for (int i = Game1.GameWorld.rnd.Next(0, 3); i > 0; i--)
                    AddObject("chair", RoomCiv.CulturalWood, true);
            }
            else if (Structure.Type == "shrine")
            {
                // Adding altars, each shrine might have one or more altars
                for (int i = Game1.GameWorld.rnd.Next(1, 4); i > 0; i--)
                    AddObject("altar", RoomCiv.CulturalMetal);

                // Shrines might also have tables for offerings or scriptures
                for (int i = Game1.GameWorld.rnd.Next(0, 3); i > 0; i--)
                    AddObject("table", RoomCiv.CulturalWood);

                // Adding chairs for devotees or visitors
                for (int i = Game1.GameWorld.rnd.Next(4, 8); i > 0; i--)
                    AddObject("chair", RoomCiv.CulturalWood);

                // Additional shrine-specific objects can be added here
            }
            else if (Structure.Type == "library")
            {
                // Adding bookcases filled with books
                for (int i = Game1.GameWorld.rnd.Next(2, 7); i > 0; i--)
                    AddObject("bookcase", RoomCiv.CulturalWood);

                // Libraries also need tables for reading and study
                for (int i = Game1.GameWorld.rnd.Next(0, 6); i > 0; i--)
                    AddObject("table", RoomCiv.CulturalWood);

                // Chairs for seating in the library
                for (int i = Game1.GameWorld.rnd.Next(0, 6); i > 0; i--)
                    AddObject("chair", RoomCiv.CulturalWood);

                // Add general loot to each room
                if(Structure.Block.District.Location.AllStructures.Count == 1)
                {
                    // Add general loot to each room
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                    // Add a small chance for magical loot in some rooms
                    if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                    {
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                    }
                }
                // Additional library-specific objects like lamps, globes, etc., can be added here
            }
            else if (Structure.Type == "tavern")
            {
                for (int i = Game1.GameWorld.rnd.Next(3, 7); i > 0; i--)
                    AddObject("keg", RoomCiv.CulturalWood, true);

                for (int i = Game1.GameWorld.rnd.Next(4, 6); i > 0; i--)
                    AddObject("table", RoomCiv.CulturalWood, true);

                for (int i = Game1.GameWorld.rnd.Next(4, 8); i > 0; i--)
                    AddObject("chair", RoomCiv.CulturalWood, true);
            }
            else if (Structure.Type == "forge")
            {
                for (int i = Game1.GameWorld.rnd.Next(1, 3); i > 0; i--)
                    AddObject("forge", RoomCiv.CulturalMetal, false);

                for (int i = Game1.GameWorld.rnd.Next(4, 8); i > 0; i--)
                    AddObject("weapon rack", RoomCiv.CulturalWood, true);

                // Continue with other objects specific to a forge, like tables, chairs, tool racks, etc.
            }
            else if (Structure.Type == "watchtower")
            {
                for (int i = Game1.GameWorld.rnd.Next(1, 3); i > 0; i--)
                    AddObject("weapon rack", RoomCiv.CulturalWood, true);

                for (int i = Game1.GameWorld.rnd.Next(0, 3); i > 0; i--)
                    AddObject("chest", RoomCiv.CulturalWood, true);

                // Continue with other objects specific to a watchtower, like tables, etc.
            }
            else if (Structure.Type == "market")
            {
                for (int i = Game1.GameWorld.rnd.Next(7, 12); i > 0; i--)
                    AddObject("chest", RoomCiv.CulturalWood, true);

                for (int i = Game1.GameWorld.rnd.Next(4, 6); i > 0; i--)
                    AddObject("table", RoomCiv.CulturalWood, true);

                // Continue with other objects specific to a market, like chairs, etc.
            }
            else if (Structure.Type == "sanctum")
            {
                // Adding pillars
                for (int i = Game1.GameWorld.rnd.Next(1, 4); i > 0; i--)
                    AddObject("pillar", Game1.GameWorld.Archaeon);

                // Adding pedestals
                for (int i = Game1.GameWorld.rnd.Next(0, 3); i > 0; i--)
                    AddObject("pedestal", Game1.GameWorld.Archaeon);
            }

            else if (Structure.Type == "big house")
            {
                for (int i = Game1.GameWorld.rnd.Next(1, 5); i > 0; i--)
                    AddObject("bed", RoomCiv.CulturalWood, true);

                // Continue with other objects specific to a big house, like tables, chairs, etc.
            }
            else if (Structure.Type == "outpost" || Structure.Type == "fort" || Structure.Type == "bastion")
            {
                // Add common loot to each room
                if (Game1.GameWorld.rnd.Next(1, 4) != 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                }

                // magical loot
                if (Structure.Type == "outpost")
                {
                    if (Game1.GameWorld.rnd.Next(1, 9) == 1)
                    {
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                    }
                }
                else
                {
                    if (Game1.GameWorld.rnd.Next(2) == 0)
                    {
                        Objects.AddRange(Game1.GameWorld.LootTableMachine(Game1.GameWorld.rnd.Next(3) == 0 ? "magictreasure56" : "magictreasure34", false, null));
                    }
                    if (Structure.Type == "bastion" && Game1.GameWorld.rnd.Next(3) == 0)
                    {
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure56", false, null));
                    }
                }

                List<string> Roomtypes = new List<string>()
{
    "armory",
    "foodstorage",
    "goodsstorage",
    "archery",
    "planning",
    "diningroom",
    "brewery",
    "quarters",
    "passageway",
    "forge",
    "garden",
    "vault"
};

                string Type = Roomtypes[Game1.GameWorld.rnd.Next(Roomtypes.Count())];
                switch (Type)
                {
                    case "armory":
                        for (int i = Game1.GameWorld.rnd.Next(4, 8); i > 0; i--)
                            AddObject("armor stand", RoomCiv.CulturalWood, true);
                        break;

                    case "foodstorage":
                        for (int i = Game1.GameWorld.rnd.Next(7, 12); i > 0; i--)
                            AddObject("barrel", RoomCiv.CulturalWood, true);
                        break;

                    case "goodsstorage":
                        for (int i = Game1.GameWorld.rnd.Next(7, 12); i > 0; i--)
                            AddObject("bin", RoomCiv.CulturalWood, true);
                        break;

                    case "archery":
                        for (int i = Game1.GameWorld.rnd.Next(1, 5); i > 0; i--)
                            AddObject("target board", RoomCiv.CulturalWood, false);
                        break;

                    case "planning":
                        AddObject("table", RoomCiv.CulturalWood, true);
                        // Map object can be added here
                        break;

                    case "diningroom":
                        for (int i = Game1.GameWorld.rnd.Next(5, 6); i > 0; i--)
                        {
                            AddObject("table", RoomCiv.CulturalWood, true);
                            AddObject("chair", RoomCiv.CulturalWood, true);
                        }
                        break;

                    case "brewery":
                        for (int i = Game1.GameWorld.rnd.Next(5, 25); i > 0; i--)
                            AddObject("keg", RoomCiv.CulturalWood, true);
                        break;

                    case "quarters":
                        for (int i = Game1.GameWorld.rnd.Next(1, 2); i > 0; i--)
                            AddObject("bed", RoomCiv.CulturalWood, true);
                        break;

                    case "passageway":
                        // Add objects suitable for a passageway
                        break;

                    case "forge":
                        for (int i = Game1.GameWorld.rnd.Next(1, 3); i > 0; i--)
                            AddObject("forge", RoomCiv.CulturalMetal, false);
                        break;

                    case "garden":
                        for (int i = Game1.GameWorld.rnd.Next(6, 10); i > 0; i--)
                            AddObject("plant", Game1.GameWorld.Membrane, false);
                        break;

                    case "vault":
                        AddObject("pedestal", RoomCiv.CulturalStone, true);
                        if (Structure.Type != "outpost") // a faction's vault is its treasury
                        {
                            Objects.AddRange(Game1.GameWorld.LootTableMachine(Structure.Type == "bastion" ? "magictreasure78" : "magictreasure56", false, null));
                        }
                        break;
                }
            }
            else if (Structure.Type == "commune" || Structure.Type == "keep")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add common loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 6) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add some specific useful items from the object constructor
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("bookcase", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chair", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    AddObject("altar", m);
                }
            }
            else if (Structure.Type == "monastery")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add common loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 6) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add some specific useful items from the object constructor
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("bookcase", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chair", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("altar", m);
                }
            }
            else if (Structure.Type == "dock" || Structure.Type == "ship")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalWood;
                int Position = Structure.Rooms.IndexOf(this);

                // Add common loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 6) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add some specific useful items from the object constructor
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chair", m);
                }

                // Add chests with contained items
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    Object chest = new Object(null, "chest", new EntityList<Material> { m }, null);

                    // Add some contained items to the chest
                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        chest.ContainedObjects.Add(new Object(null, "book", new EntityList<Material> { m }, null));
                    }

                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        chest.ContainedObjects.Add(new Object(null, "bottle", new EntityList<Material> { m }, null));
                    }

                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        chest.ContainedObjects.Add(new Object(null, "scroll", new EntityList<Material> { m }, null));
                    }

                    Objects.Add(chest);
                }
            }
            else if (Structure.Type == "fortress")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add common loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(0, 3) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add some specific useful items from the object constructor
                if (Game1.GameWorld.rnd.Next(0, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(0, 3) == 1)
                {
                    AddObject("chair", m);
                }

                if (Game1.GameWorld.rnd.Next(0, 2) == 1)
                {
                    AddObject("weapon rack", m);
                }

                if (Game1.GameWorld.rnd.Next(0, 2) == 1)
                {
                    AddObject("armor stand", m);
                }

                if (Game1.GameWorld.rnd.Next(0, 3) == 1)
                {
                    AddObject("bed", m);
                }

                // Add chests with contained items
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    Object chest = new Object(null, "chest", new EntityList<Material> { m }, null);

                    // Add some contained items to the chest
                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        chest.ContainedObjects.Add(new Object(null, "book", new EntityList<Material> { m }, null));
                    }

                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        chest.ContainedObjects.Add(new Object(null, "bottle", new EntityList<Material> { m }, null));
                    }

                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        chest.ContainedObjects.Add(new Object(null, "scroll", new EntityList<Material> { m }, null));
                    }

                    Objects.Add(chest);
                }
            }
            else if (Structure.Type == "core")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add high-level magic items to each room
                if(Game1.GameWorld.rnd.Next(1,4) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure78", false, null));
                }

                if(Position == 0)
                {
                    int Count = Game1.GameWorld.rnd.Next(2, 5);
                    for(int I = 0; I < Count; I++)
                    {
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure78", false, null));
                    }
                }
            }
            else if (Structure.Type == "scaffold")
            {
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                // scaffolds are the outskirts
                if (Game1.GameWorld.rnd.Next(1, 16) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }
            }
            else if (Structure.Type == "heart")
            {
                Material m = Game1.GameWorld.ShadeSludge;
                int Position = Structure.Rooms.IndexOf(this);

                // Add high-level magic items to each room
                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure78", false, null));
                }

                if (Position == 0)
                {
                    int Count = Game1.GameWorld.rnd.Next(2, 5);
                    for (int I = 0; I < Count; I++)
                    {
                        Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure78", false, null));
                    }
                }

                foreach(Object o in Objects)
                {
                    o.Materials.Clear();
                    o.Materials.Add(Game1.GameWorld.ShadeSludge);
                }
            }
            else if (Structure.Type == "monument")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add specific useful items for a monument
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("pedestal", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("pillar", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    AddObject("altar", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    AddObject("urn", m);
                }
            }

            else if (Structure.Block.District.Location.Type == "observatory")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add some specific useful items from the object constructor
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("bookcase", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chair", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("scroll", m);
                }

                // Add scientific instruments if available in the object constructor
                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    AddObject("jar", m); // Using "jar" as a proxy for scientific instruments
                }
            }
            else if (Structure.Block.District.Location.Type == "library")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add specific useful items for a library
                if (Game1.GameWorld.rnd.Next(1, 2) == 1)
                {
                    AddObject("bookcase", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chair", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("scroll", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("book", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    AddObject("wax tablet", m);
                }
            }
            else if (Structure.Block.District.Location.Type == "conservatory")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                Material plantMaterial = Game1.GameWorld.Membrane;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }
                // Add pottery items containing plant objects
                if (Game1.GameWorld.rnd.Next(1, 2) == 1)
                {
                    Object smallPot = new Object(null, "small pot", new EntityList<Material> { m }, null);
                    smallPot.ContainedObjects.Add(new Object(null, "plant", new EntityList<Material> { plantMaterial }, null));
                    Objects.Add(smallPot);
                }

                if (Game1.GameWorld.rnd.Next(1, 2) == 1)
                {
                    Object bigPot = new Object(null, "big pot", new EntityList<Material> { m }, null);
                    bigPot.ContainedObjects.Add(new Object(null, "plant", new EntityList<Material> { plantMaterial }, null));
                    Objects.Add(bigPot);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    Object smallUrn = new Object(null, "small urn", new EntityList<Material> { m }, null);
                    smallUrn.ContainedObjects.Add(new Object(null, "plant", new EntityList<Material> { plantMaterial }, null));
                    Objects.Add(smallUrn);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    Object bigUrn = new Object(null, "big urn", new EntityList<Material> { m }, null);
                    bigUrn.ContainedObjects.Add(new Object(null, "plant", new EntityList<Material> { plantMaterial }, null));
                    Objects.Add(bigUrn);
                }
            }
            else if (Structure.Block.District.Location.Type == "prison")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));
                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }
                // Add specific useful items for a prison
                if (Game1.GameWorld.rnd.Next(1, 2) == 1)
                {
                    AddObject("bed", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("table", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chair", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("chain", m); // Assuming "chain" represents chains or shackles
                }

                if (Game1.GameWorld.rnd.Next(1, 4) == 1)
                {
                    AddObject("barrel", m); // Assuming barrels are used for storage in a prison
                }
            }
            else if (Structure.Block.District.Location.Type == "tomb")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add specific useful items for a tomb
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("altar", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("pedestal", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("urn", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("book", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("scroll", m);
                }

                // Add pottery items
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("small pot", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("big pot", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("small urn", m);
                }

                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    AddObject("big urn", m);
                }
            }
            else if (Structure.Block.District.Location.Type == "gallery")
            {
                Material m = Structure.Block.District.Location.HomeCivilization.CulturalStone;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add up to 5 pedestals with 50% chance each
                for (int i = 0; i < 5; i++)
                {
                    if (Game1.GameWorld.rnd.Next(2) == 0 || i == 0)
                    {
                        AddObject("pedestal", m);
                    }
                }

                // 1 in 4 chance to add magical treasure to the first pedestal
                if (Game1.GameWorld.rnd.Next(4) == 0)
                {
                    var pedestal = Objects.FirstOrDefault(o => o.Type == "pedestal");
                    if (pedestal != null)
                    {
                        pedestal.ContainedObjects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                    }
                }
            }
            else if (Structure.Block.District.Location.Type == "armory")
            {
                Material m = this.Structure.Block.District.Location.HomeCivilization.CulturalMetal;
                int Position = Structure.Rooms.IndexOf(this);

                // Add general loot to each room
                Objects.AddRange(Game1.GameWorld.LootTableMachine("general", false, null));

                // Add a small chance for magical loot in some rooms
                if (Game1.GameWorld.rnd.Next(1, 8) == 1)
                {
                    Objects.AddRange(Game1.GameWorld.LootTableMachine("magictreasure34", false, null));
                }

                // Add military equipment
                string[] armorPieces = { "helmet", "chestplate", "leggings", "left gauntlet", "right gauntlet", "left boot", "right boot" };
                foreach (var piece in armorPieces)
                {
                    if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                    {
                        AddObject(piece, m);
                    }
                }

                // Weapon list
                var weapons = new List<string> {
        "shortsword", "knife", "longsword", "battle axe", "greataxe", "rapier",
        "spear", "pike", "mace", "war hammer", "shield", "whip", "scourge", "flail", "chain"
    };

                foreach (var weapon in weapons)
                {
                    if (Game1.GameWorld.rnd.Next(1, 10) == 1) // less frequent than armor
                    {
                        AddObject(weapon, m);
                    }
                }

                // Store some equipment on armor stands
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    Object armorStand = new Object(null, "armor stand", new EntityList<Material> { m }, null);
                    foreach (var piece in armorPieces)
                    {
                        if (Game1.GameWorld.rnd.Next(1, 2) == 1)
                        {
                            armorStand.ContainedObjects.Add(new Object(null, piece, new EntityList<Material> { m }, null));
                        }
                    }
                    Objects.Add(armorStand);
                }

                // Store some equipment in weapon racks
                if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                {
                    Object weaponRack = new Object(null, "weapon rack", new EntityList<Material> { m }, null);
                    foreach (var weapon in weapons)
                    {
                        if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                        {
                            weaponRack.ContainedObjects.Add(new Object(null, weapon, new EntityList<Material> { m }, null));
                        }
                    }
                    Objects.Add(weaponRack);
                }
            }




            //extra bars


            int Tier = 0;
            string LocationType = Structure.Block.District.Location.Type;

            if(LocationType == "fortress" || (LocationType == "core" && Structure.Block.District.Location.PrimaryRace.Name == "isofractal" && Structure.Type != "scaffold"))
            {
                Tier = 12;
            }
            else if (LocationType == "monument" || (LocationType == "core" && Structure.Type != "scaffold" && (Structure.Block.District.Location.PrimaryRace.Name == "shade" || Structure.Block.District.Location.PrimaryRace.Name == "photonexus")))
            {
                Tier = 14;
            }
            else if (LocationType == "sanctum" || LocationType == "stronghold")
            {
                Tier = 16;
            }

            if(Tier != 0 && Game1.GameWorld.rnd.Next(2) == 0)
            {
                EntityList<Material> mats = Game1.GameWorld.Metals.Where(m => m.Toughness == Tier);

                if(mats.Count >= 2)
                {
                    Material m = mats[Game1.GameWorld.rnd.Next(mats.Count)];

                    for (int i = Game1.GameWorld.rnd.Next(2, 6); i > 0; i--)
                    {
                        Objects.Add(new Object(null, "bar", new EntityList<Material>() { m }, null));
                    }
                }
            }
        }
    }
}
