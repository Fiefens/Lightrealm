using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Block : Entity
    {
        public EntityList<Structure> Structures { get; set; } = new EntityList<Structure>();
        [NonSerialized] public double FrozenUntilCycle;
        [NonSerialized] public int FreezeExemptId;
        public EntityList<Structure> StructuresToRemove { get; set; } = new EntityList<Structure>();
        public EntityList<Architect> Architects { get; set; } = new EntityList<Architect>();
        public EntityList<Architect> ArchitectsToRemove { get; set; } = new EntityList<Architect>();
        public EntityList<Object> Objects { get; set; } = new EntityList<Object>();
        public EntityList<Object> ObjectsToRemove { get; set; } = new EntityList<Object>();
        public EntityList<Object> ObjectsToAdd { get; set; } = new EntityList<Object>();

        public EntityList<Architect> BuriedArchitects { get; set; } = new EntityList<Architect>();
        public EntityList<Object> BuriedObjects { get; set; } = new EntityList<Object>();

        public Entity SocializationTopic;
        public Entity DiscussionTopic;

        public string Biome { get; set; } = "";

        public int X { get; set; }
        public int Z { get; set; }
        public District District;

        public static readonly Dictionary<(int, int), string> BlockDescriptions = new()
        {
            // Corners
            [(0, 0)] = Loc.En("block.the_northwesternmost_block"),
            [(6, 0)] = Loc.En("block.the_northeasternmost_block"),
            [(0, 6)] = Loc.En("block.the_southwesternmost_block"),
            [(6, 6)] = Loc.En("block.the_southeasternmost_block"),

            // Center
            [(3, 3)] = Loc.En("block.the_central_block"),

            // Edges
            [(0, 1)] = Loc.En("block.just_south_of_the_northwesternmost_block"),
            [(0, 5)] = Loc.En("block.just_north_of_the_southwesternmost_block"),
            [(6, 1)] = Loc.En("block.just_south_of_the_northeasternmost_block"),
            [(6, 5)] = Loc.En("block.just_north_of_the_southeasternmost_block"),

            [(1, 0)] = Loc.En("block.one_block_east_of_the_northwesternmost"),
            [(5, 0)] = Loc.En("block.one_block_west_of_the_northeasternmost"),
            [(1, 6)] = Loc.En("block.one_block_east_of_the_southwesternmost"),
            [(5, 6)] = Loc.En("block.one_block_west_of_the_southeasternmost"),

            [(0, 2)] = Loc.En("block.two_blocks_south_of_the_northwesternmost"),
            [(0, 4)] = Loc.En("block.two_blocks_north_of_the_southwesternmost"),
            [(6, 2)] = Loc.En("block.two_blocks_south_of_the_northeasternmost"),
            [(6, 4)] = Loc.En("block.two_blocks_north_of_the_southeasternmost"),

            [(2, 0)] = Loc.En("block.two_blocks_east_of_the_northwesternmost"),
            [(4, 0)] = Loc.En("block.two_blocks_west_of_the_northeasternmost"),
            [(2, 6)] = Loc.En("block.two_blocks_east_of_the_southwesternmost"),
            [(4, 6)] = Loc.En("block.two_blocks_west_of_the_southeasternmost"),

            [(3, 0)] = Loc.En("block.along_the_northern_edge_near_the"),
            [(3, 6)] = Loc.En("block.along_the_southern_edge_near_the"),
            [(0, 3)] = Loc.En("block.along_the_western_edge_near_the"),
            [(6, 3)] = Loc.En("block.along_the_eastern_edge_near_the"),

            // Near Center
            [(3, 2)] = Loc.En("block.one_block_north_of_the_central"),
            [(3, 4)] = Loc.En("block.one_block_south_of_the_central"),
            [(2, 3)] = Loc.En("block.one_block_west_of_the_central"),
            [(4, 3)] = Loc.En("block.one_block_east_of_the_central"),

            [(3, 1)] = Loc.En("block.two_blocks_north_of_the_central"),
            [(3, 5)] = Loc.En("block.two_blocks_south_of_the_central"),
            [(1, 3)] = Loc.En("block.two_blocks_west_of_the_central"),
            [(5, 3)] = Loc.En("block.two_blocks_east_of_the_central"),

            [(2, 2)] = Loc.En("block.one_block_northwest_of_the_central"),
            [(4, 2)] = Loc.En("block.one_block_northeast_of_the_central"),
            [(2, 4)] = Loc.En("block.one_block_southwest_of_the_central"),
            [(4, 4)] = Loc.En("block.one_block_southeast_of_the_central"),

            [(1, 1)] = Loc.En("block.two_blocks_northwest_of_the_central"),
            [(5, 1)] = Loc.En("block.two_blocks_northeast_of_the_central"),
            [(1, 5)] = Loc.En("block.two_blocks_southwest_of_the_central"),
            [(5, 5)] = Loc.En("block.two_blocks_southeast_of_the_central"),

            [(1, 2)] = Loc.En("block.one_block_north_and_two_blocks"),
            [(5, 2)] = Loc.En("block.one_block_north_and_two_blocks_2"),
            [(1, 4)] = Loc.En("block.one_block_south_and_two_blocks"),
            [(5, 4)] = Loc.En("block.one_block_south_and_two_blocks_2"),

            [(2, 1)] = Loc.En("block.two_blocks_north_and_one_block"),
            [(4, 1)] = Loc.En("block.two_blocks_north_and_one_block_2"),
            [(2, 5)] = Loc.En("block.two_blocks_south_and_one_block"),
            [(4, 5)] = Loc.En("block.two_blocks_south_and_one_block_2")
        };


        // Function to retrieve the description
        public string GetTextDescription()
        {
            return BlockDescriptions.TryGetValue((X, Z), out var description)
                ? description
                : Loc.En("block.exactly_at_in_an_undefined_zone", ("X", X), ("Z", Z));
        }

        public Block(int x, int z, District d)
        {
            X = x;
            Z = z;
            District = d;

            Biome = d.Location.Region.Biome;
        }

        public Block()
        {

        }

        public bool HasWell()
        {
            foreach (Object o in Objects)
            {
                if (o.Type == "well")
                {
                    return true;
                }
            }
            return false;
        }

        public (bool, string) HasStructure(string Type)
        {
            foreach (Structure s in Structures)
            {
                if (s.Type == Type)
                {
                    return (true, s.Name);
                }
            }
            return (false, "");
        }


        // Function to calculate the distance between blocks
        int CalculateDistance(Block block1, Block block2)
        {
            int Distance = 0;

            if (block2.District.Location != block1.District.Location)
            {
                Distance += 10 * (int)Math.Round(Vector2.Distance(
                    new Vector2(block2.District.Location.X, block2.District.Location.Z),
                    new Vector2(block1.District.Location.X, block1.District.Location.Z)));
            }
            if (block2.District != block1.District)
            {
                Distance += 7;
            }
            if (block2 != block1)
            {
                Distance += Math.Abs(block1.X - block2.X) + Math.Abs(block1.Z - block2.Z);
            }

            return Distance;
        }

        // Shared variables for distance and result
        (Location, District, Block, Room) DeterminedLocation = (null, null, null, null);
        int minDistance = int.MaxValue;

        // Helper function to search within a specific district
        void SearchDistrict(District district, string thing, Block origin)
        {
            foreach (Block block in district.DistrictMap)
            {
                if (thing == "well" && block.HasWell())
                {
                    int distance = CalculateDistance(origin, block);
                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        DeterminedLocation = (district.Location, district, block, null);
                    }
                }
                else if (thing == "structure")
                {
                    foreach (Structure s in block.Structures)
                    {
                        int distance = CalculateDistance(origin, block);
                        if (distance < minDistance)
                        {
                            if (s.Block.District.IsLoaded)
                            {
                                Room randomRoom = s.Rooms[Game1.GameWorld.rnd.Next(s.Rooms.Count)];
                                minDistance = distance;
                                DeterminedLocation = (district.Location, district, block, randomRoom);
                            }
                            else
                            {
                                minDistance = distance;
                                DeterminedLocation = (district.Location, district, block, null);
                            }
                        }
                    }
                }
                else if (Game1.GameWorld.StructureTypes.Any(e => e.Metadata == thing))
                {
                    foreach (Structure s in block.Structures)
                    {
                        if (s.Type == thing)
                        {
                            int distance = CalculateDistance(origin, block);
                            if (distance < minDistance)
                            {
                                if (s.Block.District.IsLoaded)
                                {
                                    Room randomRoom = s.Rooms[Game1.GameWorld.rnd.Next(s.Rooms.Count)];
                                    minDistance = distance;
                                    DeterminedLocation = (district.Location, district, block, randomRoom);
                                }
                                else
                                {
                                    minDistance = distance;
                                    DeterminedLocation = (district.Location, district, block, null);
                                }
                            }
                        }
                    }
                }
            }
        }

        // Main function
        public (Location, District, Block, Room) FindNearestThing(string thing)
        {
            DeterminedLocation = (null, null, null, null);
            minDistance = int.MaxValue;

            if (this.District != null)
            {
                SearchDistrict(this.District, thing, this);
            }

            if (this.District?.Location != null)
            {
                foreach (District otherDistrict in this.District.Location.Districts)
                {
                    if (otherDistrict != this.District)
                    {
                        SearchDistrict(otherDistrict, thing, this);
                    }
                }
            }

            foreach (Region region in Game1.GameWorld.WorldMap)
            {
                if (region.Location != null && region.Location != this.District?.Location)
                {
                    foreach (District district in region.Location.Districts)
                    {
                        SearchDistrict(district, thing, this);
                    }
                }
            }

            return DeterminedLocation;
        }

        public (Location, District, Block, Room) FindRandomThingInCurrentDistrict(string thing)
        {
            (Location, District, Block, Room) RandomLocation = (null, null, null, null);

            List<(Location, District, Block, Room)> potentialLocations = new List<(Location, District, Block, Room)>();

            // Get the current district
            District currentDistrict = this.District;

            foreach (Block block in currentDistrict.DistrictMap)
            {
                if (thing == "well" && block.HasWell())
                {
                    potentialLocations.Add((this.District.Location, currentDistrict, block, null));
                }
                else if (thing == "structure")
                {
                    foreach (Structure s in block.Structures)
                    {
                        if (s.Block.District.IsLoaded)
                        {
                            Room randomRoom = s.Rooms[Game1.GameWorld.rnd.Next(s.Rooms.Count())];
                            potentialLocations.Add((this.District.Location, currentDistrict, block, randomRoom));
                        }
                        else
                        {
                            potentialLocations.Add((this.District.Location, currentDistrict, block, null));
                        }
                    }
                }
                else if (Game1.GameWorld.StructureTypes.Any(e => e.Metadata == thing))
                {
                    foreach (Structure s in block.Structures)
                    {
                        if (s.Type == thing)
                        {
                            if (s.Block.District.IsLoaded)
                            {
                                Room randomRoom = s.Rooms[Game1.GameWorld.rnd.Next(s.Rooms.Count())];
                                potentialLocations.Add((this.District.Location, currentDistrict, block, randomRoom));
                            }
                            else
                            {
                                potentialLocations.Add((this.District.Location, currentDistrict, block, null));
                            }
                        }
                    }
                }
                else if (Game1.GameWorld.UniqueNameCatalogue.ContainsKey(thing))
                {
                    // Handle finding Object, Architect, or Group from SubjectCatalogue if necessary
                    var subject = Game1.GameWorld.UniqueNameCatalogue[thing];
                    if (subject is Object obj)
                    {
                        // Handle object-specific logic
                    }
                    else if (subject is Architect architect)
                    {
                        // Handle architect-specific logic
                    }
                    else if (subject is Group group)
                    {
                        // Handle group-specific logic
                    }
                }
            }

            if (potentialLocations.Count > 0)
            {
                RandomLocation = potentialLocations[Game1.GameWorld.rnd.Next(potentialLocations.Count)];
            }

            return RandomLocation;
        }
    }
}
