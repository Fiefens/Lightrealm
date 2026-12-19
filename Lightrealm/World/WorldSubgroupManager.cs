using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Vector2 = Microsoft.Xna.Framework.Vector2;

namespace Lightrealm
{
    public static class WorldSubgroupManager
    {
        public static T EntityGet<T>(int entityId) where T : Entity
        {
            if (entityId < 0)
            {
                return Entity.EntityGetOrNull<T>(entityId); // a screen's helper entity (Entity.Transient)
            }
            if (Game1.GameWorld == null || Game1.GameWorld.EntityLedger == null)
            {
                return (T)Convert.ChangeType(Game1.TemporaryEntityLedger[entityId], typeof(T));
            }

            return (T)Convert.ChangeType(Game1.GameWorld.EntityLedger[entityId], typeof(T));
        }

        public static Dictionary<string, int> ConvertObjectiveToRequiredEntityCount = new Dictionary<string, int>()
                    {
                        { "GI", 1 },
                        { "SVT", 4 },
                        { "RB", 2 },
                        { "CI", 2 },
                        { "GT", 1 },
                        { "ESP", 1 }
                    };


        public static List<string> LegendTypes = new List<string>() { "hunter", "adventurer", "assassin", "rogue", "artisan", "diplomat", "enchanter" };

        public static List<string> AdventuringLocations = new List<string> { "archway", "hallway", "keep", "monument", "outpost", "sanctum", "stronghold", "spire", "tower"};
        public static List<string> VisitationLocations = new List<string> { "commune", "cove", "hoard", "monastery", "preserve"};

        public static void ManageLegends(World World, decimal Days)
        {
            int Month = ((int)Math.Round((decimal)(World.Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(World.Cycle / 290304000), MidpointRounding.ToZero);

            string Date = "(" + Month + "/" + Year + ")";

            int MonthToDayConstant = Math.Max(1, (int)Math.Round(28 / Days));

            double CalculateDistance(int x1, int z1, int x2, int z2)
            {
                return Math.Sqrt(Math.Pow(x2 - x1, 2) + Math.Pow(z2 - z2, 2));
            }

            void LogEvent(string data, Region r, EntityList<Entity> e)
            {
                string eventText = $"{Date} {data}";
                World.HistoricalEvents.Add(new Event(eventText, r, e));
            }

            List<Architect> LegendsToRemove = new List<Architect>();
            foreach(Architect a in World.Legends)
            {
                if (!a.IsAlive)
                {
                    LegendsToRemove.Add(a);
                }
            }
            foreach(Architect a in LegendsToRemove)
            {
                World.Legends.Remove(a);
            }



            foreach (Architect a in World.Legends)
            {
                if (!a.IsAlive || a.Bound)
                {
                    continue; // a captive legend waits to be freed
                }


                if (!LegendTypes.Contains(a.Profession))
                {
                    a.Profession = LegendTypes[Game1.GameWorld.rnd.Next(7)];
                    LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.started_their_journey_as_a") + " ") + a.Profession + ".", a.Location.Region, new EntityList<Entity>(){a});
                }

                if (Game1.GameWorld.rnd.Next(500 * MonthToDayConstant) == 1 && a.Profession != "enchanter" && a.Profession != "artisan" && a.Profession != "adventurer")
                {
                    int currentX = a.Location.Region.X;
                    int currentZ = a.Location.Region.Z;

                    List<Location> nearbyLocations = World.AllLocations.Where(loc => CalculateDistance(currentX, currentZ, loc.Region.X, loc.Region.Z) < 10).ToList();

                    if (nearbyLocations.Any())
                    {
                        a.NextMigrationLocation = nearbyLocations[Game1.GameWorld.rnd.Next(nearbyLocations.Count())];
                        LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.migrated_to") + " ") + a.NextMigrationLocation.Name + ".", a.NextMigrationLocation.Region, new EntityList<Entity>(){a, a.NextMigrationLocation});
                        a.MigrationReason = (Loc.En("world_subgroup_manager.i_m_headed_to") + " ") + a.NextMigrationLocation.Name + Loc.En("world_subgroup_manager.i_don_t_stay_in_one");
                    }
                    else
                    {
                        a.NextMigrationLocation = null;
                    }
                }

                bool usePreferredTargets = Game1.GameWorld.rnd.Next(2) == 0; // 50% chance

                // Handling "hunter" profession
                if (a.Profession == "hunter")
                {
                    if (a.LegendaryTarget == null)
                    {
                        List<Architect> shuffledArchitects = Game1.ShuffleNew(World.AllHistoricalArchitects.ToList());

                        Architect targetArchitect = shuffledArchitects.FirstOrDefault(a =>
                            (a.Profession == "beast" || a.Profession == "animal" || a.Profession == "end") && !World.Calamity.Contains(a));

                        if (targetArchitect != null)
                        {
                            a.LegendaryTarget = targetArchitect;
                            LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.started_tracking") + " ") + targetArchitect.Name + ".", a.Location.Region, new EntityList<Entity>(){a, targetArchitect});
                        }
                    }
                    else
                    {
                        a.HuntingProgress += Game1.GameWorld.rnd.Next(5, 8) == 5 ? 5 : -3;

                        if (a.HuntingProgress > 100)
                        {
                            WorldActionInitiator.InitiateAction(World, "hunterfight", a, new EntityList<Entity> { a.Location, a.District, a.LegendaryTarget }, false);
                            a.LegendaryTarget = null;
                            a.HuntingProgress = 0;
                        }
                    }
                }
                // Handling "assassin" profession
                else if (a.Profession == "assassin")
                {
                    if (a.LegendaryTarget == null && Game1.GameWorld.rnd.Next(1, 25 * MonthToDayConstant) == 1)
                    {
                        EntityList<Architect> shuffledArchitects = new EntityList<Architect>(World.AllHistoricalArchitects);
                        Game1.ShuffleNew(shuffledArchitects);

                        Architect targetArchitect = null;

                        if (usePreferredTargets && a.Enemies.Any())
                        {
                            targetArchitect = shuffledArchitects.FirstOrDefault(target =>
                                a.Enemies.Contains(target) && World.HumanoidRaces.Contains(target.Race) && target.IsAlive);
                        }

                        if (targetArchitect == null)
                        {
                            targetArchitect = shuffledArchitects.FirstOrDefault(target =>
                                World.HumanoidRaces.Contains(target.Race) && target.Reputation < -20 && !World.Calamity.Contains(target) && target.IsAlive);
                        }

                        if (targetArchitect != null)
                        {
                            a.LegendaryTarget = targetArchitect;
                            LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.started_searching_for_information_on_their") + " ") + targetArchitect.Name + ".", a.Location.Region, new EntityList<Entity>(){a, targetArchitect});
                        }
                    }
                    else if (a.LegendaryTarget != null)
                    {
                        a.HuntingProgress += Game1.GameWorld.rnd.Next(5, 8) == 5 ? 5 : -3;

                        if (a.HuntingProgress > 100)
                        {
                            WorldActionInitiator.InitiateAction(World, "hunterfight", a, new EntityList<Entity> { a.Location, a.District, a.LegendaryTarget }, false);
                            a.LegendaryTarget = null;
                            a.HuntingProgress = 0;
                        }
                    }
                }
                // Handling "rogue" profession
                else if (a.Profession == "rogue")
                {
                    if (a.LegendaryTarget == null)
                    {
                        var allStructuresWithObjects = World.AllLocations
                            .SelectMany(location => location.AllStructures
                                .Where(structure => structure.HistoricalObjects.Count() > 0));

                        var preferredStructuresWithObjects = a.PreferredTargetLocations()
                            .SelectMany(location => location.AllStructures
                                .Where(structure => structure.HistoricalObjects.Count() > 0));

                        var targetStructure = preferredStructuresWithObjects.Any() && usePreferredTargets
                            ? preferredStructuresWithObjects.ElementAt(Game1.GameWorld.rnd.Next(preferredStructuresWithObjects.Count()))
                            : allStructuresWithObjects.ElementAtOrDefault(Game1.GameWorld.rnd.Next(allStructuresWithObjects.Count()));

                        if (targetStructure != null)
                        {
                            var targetObject = targetStructure.HistoricalObjects[Game1.GameWorld.rnd.Next(targetStructure.HistoricalObjects.Count())];
                            a.LegendaryTarget = targetObject;
                            a.LegendaryTargetStructure = targetStructure;
                            LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.started_searching_for_information_on_the") + " ") + targetObject.Name + ".", a.Location.Region, new EntityList<Entity>(){a, targetObject});
                        }
                    }
                    else
                    {
                        a.HuntingProgress += Game1.GameWorld.rnd.Next(5, 8) == 5 ? 5 : -3;

                        if (a.LegendaryTargetStructure == null || a.LegendaryTarget == null)
                        {
                            // The building or the treasure is gone; give up the hunt and pick a new one later.
                            a.LegendaryTarget = null;
                            a.LegendaryTargetStructure = null;
                            a.HuntingProgress = 0;
                        }
                        else if (a.HuntingProgress > 100)
                        {
                            WorldActionInitiator.InitiateAction(World, "artifacttheft", a, new EntityList<Entity> { a.Location, a.District, a.LegendaryTargetStructure, a.LegendaryTarget }, false);
                            a.LegendaryTarget = null;
                            a.LegendaryTargetStructure = null;
                            a.HuntingProgress = 0;
                        }
                    }
                }
                // Handling "artisan" profession
                else if (a.Profession == "artisan")
                {
                    if (Game1.GameWorld.rnd.Next(1, 1000 * MonthToDayConstant) == 1 && a.Location.AllStructures.Count() > 0)
                    {
                        Object o = World.MagicalSuperLoot(5);
                        Structure Storage = a.Location.AllStructures[Game1.GameWorld.rnd.Next(a.Location.AllStructures.Count())];
                        Storage.HistoricalObjects.Add(o);
                        o.Name = Naming.Unique(World, Naming.Kind.Item, o, Game1.GameWorld.rnd);

                        LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.created_a") + " ") + o.Type + " in " + a.Location.Name + (Loc.En("world_subgroup_manager.named_it") + " ") + o.Name + (Loc.En("world_subgroup_manager.and_stored_it_inside") + " ") + Storage.Name + ".", a.Location.Region, new EntityList<Entity>(){a, o, a.Location, Storage});
                    }
                }
                // Handling "enchanter" profession
                else if (a.Profession == "enchanter")
                {
                    if (Game1.GameWorld.rnd.Next(1, 200 * MonthToDayConstant) == 1 && a.District.GeneralItemsWeHave.Count() > 0)
                    {
                        List<string> availableItems = a.District.GeneralItemsWeHave
                            .Where(item => !item.Contains("&cont(")).ToList();

                        if (availableItems.Count() > 0)
                        {
                            string selectedItemString = availableItems[Game1.GameWorld.rnd.Next(availableItems.Count())];

                            string[] itemParts = selectedItemString.Split(new[] { ',' }, 3);
                            string itemType = itemParts[0];
                            int itemCount = int.Parse(itemParts[1]);
                            string itemMaterialsAndContained = itemParts[2];

                            if (itemCount > 1)
                            {
                                itemCount--;
                                string updatedItemString = $"{itemType},{itemCount},{itemMaterialsAndContained}";
                                a.District.GeneralItemsWeHave[a.District.GeneralItemsWeHave.IndexOf(selectedItemString)] = updatedItemString;
                            }
                            else
                            {
                                a.District.GeneralItemsWeHave.Remove(selectedItemString);
                            }

                            EntityList<Object> objects = Game1.ConvertStringToObjects(selectedItemString);
                            Object o = objects.First();

                            o.Name = Naming.Unique(World, Naming.Kind.Item, o, Game1.GameWorld.rnd);
                            o.Rarity = "legendary";

                            Structure Storage = a.Location.AllStructures[Game1.GameWorld.rnd.Next(a.Location.AllStructures.Count())];
                            Storage.HistoricalObjects.Add(o);

                            LogEvent(Loc.En("world_subgroup_manager.enchanted_a_in_named_it_and", ("a", a.Name), ("type", o.Type), ("location", a.Location.Name), ("o", o.Name), ("storage", Storage.Name)), a.Location.Region, new EntityList<Entity>(){a, o, Storage});
                        }
                    }
                }
                // Handling "diplomat" profession
                else if (a.Profession == "diplomat")
                {
                    if (a.DiplomacyCooldown > 0)
                    {
                        a.DiplomacyCooldown--;
                    }
                    else
                    {
                        if (Game1.GameWorld.rnd.Next(1, 100 * MonthToDayConstant) == 1)
                        {
                            WorldActionInitiator.InitiateAction(World, "negotiate", a, new EntityList<Entity> { a.Location }, false);
                            a.DiplomacyCooldown = 100;
                        }
                    }
                }
                // Handling "adventurer" profession
                else if (a.Profession == "adventurer")
                {
                    if (a.AdventureCooldown > 0)
                    {
                        a.AdventureCooldown = Math.Max(0, a.AdventureCooldown - 1.0 / MonthToDayConstant);   // was integer 1/28 = 0 on daily steps
                    }
                    else if (a.AdventureCooldown == 0)
                    {
                        // Initiate the adventure action
                        WorldActionInitiator.InitiateAction(World, "adventure", a, new EntityList<Entity> { a.Location }, false);

                        int currentX = a.Location.Region.X;
                        int currentZ = a.Location.Region.Z;

                        // Filter locations based on whether they have been explored and their type
                        List<Location> potentialLocations = World.AllLocations
                            .Where(loc => !a.ExploredLocations.Contains(loc)
                                          && (AdventuringLocations.Contains(loc.Type) || VisitationLocations.Contains(loc.Type))).ToList();

                        if (potentialLocations.Any())
                        {
                            var chosenLocation = potentialLocations[Game1.GameWorld.rnd.Next(potentialLocations.Count())];
                            a.NextMigrationLocation = chosenLocation;
                            a.MigrationReason = (Loc.En("world_subgroup_manager.i_am_traveling_to") + " ") + chosenLocation.Name + (" " + Loc.En("world_subgroup_manager.in_search_of_adventure"));

                            // Add the chosen location to the explored locations list
                            a.ExploredLocations.Add(chosenLocation);

                            LogEvent(a.Name + (" " + Loc.En("world_subgroup_manager.travelled_to") + " ") + a.NextMigrationLocation.Name + ".", a.NextMigrationLocation.Region, new EntityList<Entity>(){a, a.NextMigrationLocation});
                            a.AdventureCooldown = Game1.GameWorld.rnd.Next(50, 100 + a.Age);
                        }
                    }
                }
            }
        }

        public const int BranchMinMembers = 14;

        public static EntityList<LocationBuilderPacket> ManageFactions(World World, decimal Days)
        {
            int Month = ((int)Math.Round((decimal)(World.Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(World.Cycle / 290304000), MidpointRounding.ToZero);
            string Date = "(" + Month + "/" + Year + ")";

            void LogEvent(string data, Region r, EntityList<Entity> e)
            {
                string eventText = $"{Date} {data}";
                World.HistoricalEvents.Add(new Event(eventText, r, e));
            }

            int MonthToDayConstant = Math.Max(1, (int)Math.Round(28 / Days));
            EntityList<LocationBuilderPacket> LBPs = new EntityList<LocationBuilderPacket>();

            foreach (Faction f in World.AllFactions)
            {
                if (f.Dissolved)
                {
                    continue;
                }
                FactionLife.Tend(World, f, LogEvent);   // leaders, house, members home, recruiting floor, agenda
                if (f.Dissolved)
                {
                    continue;
                }

                // branch Off
                if (Game1.GameWorld.rnd.Next(100) == 1)
                {
                    var eligibleGroups = f.SatelliteGroups.Where(g => g.Architects.Count(a => a != null && a.IsAlive) >= BranchMinMembers).ToList();
                    if (eligibleGroups.Any())
                    {
                        Group selectedGroup = eligibleGroups[Game1.GameWorld.rnd.Next(eligibleGroups.Count)];
                        var nonLeaderMembers = selectedGroup.Architects.Where(a => a != selectedGroup.Leader && a != null && a.IsAlive).ToList();
                        if (nonLeaderMembers.Any())
                        {
                            var leaving = new EntityList<Architect>();
                            for (int n = Math.Max(1, nonLeaderMembers.Count / 3); n > 0 && nonLeaderMembers.Count > 0; n--)
                            {
                                Architect selectedArchitect = nonLeaderMembers[Game1.GameWorld.rnd.Next(nonLeaderMembers.Count)];
                                nonLeaderMembers.Remove(selectedArchitect);
                                selectedGroup.Architects.Remove(selectedArchitect);
                                leaving.Add(selectedArchitect);
                            }
                            Group newGroup = new Group(leaving, f.CoreValue, leaving[0], null);
                            f.SatelliteGroups.Add(newGroup);
                            newGroup.HomeFaction = f;
                        }
                    }
                }

                // Recruitment

                if (Game1.GameWorld.rnd.Next(25*MonthToDayConstant) == 1)
                {
                    List<Architect> EligibleArchitects = Game1.GameWorld.AllHistoricalArchitects
                        .Where(a => a.IsAlive && !a.Bound &&
                                    !a.IsCalamity &&
                                    a.Profession != "warlock" &&
                                    a.Profession != "sorcerer" &&
                                    Game1.GameWorld.HumanoidRaces.Contains(a.Race) &&
                                    !(Game1.GameWorld.GamePlayerAssociation?.Associates.Contains(a) ?? false) &&   // the player's people stay theirs
                                    !f.SatelliteGroups.Any(g => g.Architects.Contains(a))).ToList();

                    if (EligibleArchitects.Count > 0)
                    {
                        Architect a = EligibleArchitects[Game1.GameWorld.rnd.Next(EligibleArchitects.Count)];
                        Group GroupToAddTo = f.SatelliteGroups[Game1.GameWorld.rnd.Next(f.SatelliteGroups.Count)];

                        GroupToAddTo.Architects.Add(a);
                        a.NextMigrationLocation = GroupToAddTo.Base != null ? GroupToAddTo.Base : (GroupToAddTo.HomeFaction.Base != null ? GroupToAddTo.HomeFaction.Base : Game1.GameWorld.AllLocations[Game1.GameWorld.rnd.Next(Game1.GameWorld.AllLocations.Count)]);
                        a.MigrationReason = (Loc.En("world_subgroup_manager.i_am_headed_to") + " ") + a.NextMigrationLocation.Name + (" " + Loc.En("world_subgroup_manager.to_join") + " ") + f.Name + ".";

                        // Rewrite a.Contacts
                        a.Contacts.Clear(); // Clear previous contacts

                        // Collect all architects from the satellite groups
                        List<Architect> potentialContacts = f.SatelliteGroups
                            .SelectMany(g => g.Architects)
                            .Where(contact => contact != a) // Exclude the recruited architect
                            .ToList();

                        if (potentialContacts.Count > 0)
                        {
                            // Add 1-5 random contacts to a.Contacts
                            int contactCount = Game1.GameWorld.rnd.Next(1, Math.Min(5, potentialContacts.Count) + 1);
                            List<Architect> selectedContacts = potentialContacts
                                .OrderBy(_ => Game1.GameWorld.rnd.Next()) // Shuffle the list randomly
                                .Take(contactCount)
                                .ToList();

                            foreach (Architect contact in selectedContacts)
                            {
                                a.Contacts.Add(contact);
                            }
                        }

                        var region = f.Base?.Region ?? GroupToAddTo.HomeFaction?.Base?.Region
             ?? Game1.GameWorld.AllLocations[Game1.GameWorld.rnd.Next(Game1.GameWorld.AllLocations.Count)].Region;

                        a.Level = 4;

                        a.UpdateProficienciesToCurrentLevel();
                        a.KitOutArchitect("generic4");

                        LogEvent(Loc.En("world_subgroup_manager.was_recruited_to_of", ("a", a.Name), ("groupToAddTo", GroupToAddTo.Name), ("f", f.Name)),
                                 region,
                                 new EntityList<Entity>() { a, GroupToAddTo, f });

                    }
                }

                // Generate plans based on the faction's alignment and objectives
                if (Game1.GameWorld.rnd.Next(2 * MonthToDayConstant) == 1 && f.CurrentPlan == null) //for now only one plan per faction
                {
                    bool Positive = f.CoreValue == "order" || f.CoreValue == "resistance";
                    List<string> PossiblePlans = new List<string>();

                    // Determine possible plans based on the faction's core value
                    switch (f.CoreValue.ToLower())
                    {
                        case "order":
                            PossiblePlans.AddRange(new List<string> { "GI", "CI", "ESP" });
                            Positive = true;
                            break;

                        case "resistance":
                            PossiblePlans.AddRange(new List<string> { "GI", "SVT", "GT", "ESP", "RB" });
                            Positive = true;
                            break;

                        case "enlightenment":
                            PossiblePlans.AddRange(new List<string> { "GI", "SVT", "CI", "ESP" });
                            Positive = false;
                            break;

                        case "rogue":
                            PossiblePlans.AddRange(new List<string> { "GI", "SVT", "RB", "CI", "GT", "ESP" });
                            Positive = false;
                            break;

                        default:
                            break;
                    }

                    // razing is a rarer approach than the others (two plans in three leave it out)
                    if (PossiblePlans.Contains("RB") && Game1.GameWorld.rnd.Next(3) != 0)
                    {
                        PossiblePlans.Remove("RB");
                    }

                    int numObjectives = Game1.GameWorld.rnd.Next(1, 3); // Pick 1 to 2 objectives

                    // Initialize the master list with all possible locations
                    EntityList<Location> MasterLocationList = new EntityList<Location>(Game1.GameWorld.AllLocations);

                    MasterLocationList.Shuffle();



                    
                    List<(Location, List<Entity>, string)> PossibleLocationEntityObjectiveTriplets = new List<(Location, List<Entity>, string)>();




                    // Filter the master list based on the current objective
                    foreach (Location l in MasterLocationList)
                    {
                        bool isValidLocation = false;
                        List<Entity> objectiveEntitiesForCurrentObjective = new List<Entity>();

                        if (Positive)
                        {
                            if (new List<string> { "hoard", "keep", "fortress", "monastery", "monument", "outpost", "sanctum", "shadecore", "shadeoutpost", "spire", "cove", "tower", "bastion" }.Contains(l.Type))
                            {
                                if (l.Type == "fort" && l.Government != null)
                                {
                                    bool hasNegativeFaction = Game1.GameWorld.AllFactions.Any(
                                        f => (f.CoreValue == "enlightenment" || f.CoreValue == "rogue") &&
                                             f.SatelliteGroups.Contains(l.Government)
                                    );
                                    if (!hasNegativeFaction)
                                    {
                                        continue;
                                    }
                                }
                                isValidLocation = true;
                            }
                        }
                        else
                        {
                            if (new List<string> { "archway", "bastion", "fort", "hallway", "hoard", "isofractalcore", "isofractaloutpost", "camp", "city", "town", "village", "preserve", "sanctum", "pyramid", "spire", "toroid", "towers" }.Contains(l.Type))
                            {
                                if (l.Type == "fort" && l.Government != null)
                                {
                                    bool hasPositiveFaction = Game1.GameWorld.AllFactions.Any(
                                        f => (f.CoreValue == "order" || f.CoreValue == "resistance") &&
                                             f.SatelliteGroups.Contains(l.Government)
                                    );
                                    if (!hasPositiveFaction)
                                    {
                                        continue;
                                    }
                                }
                                isValidLocation = true;
                            }
                        }


                        if (isValidLocation)
                        {
                            foreach(string s in PossiblePlans)
                            {
                                switch (s)
                                {
                                    // Specific logic for each objective
                                    case "GI":
                                        objectiveEntitiesForCurrentObjective.Add(l);
                                        break;

                                    case "SVT":
                                        // Heirloom lists can hold objects deleted elsewhere; drop those before reading names.
                                        foreach (Structure st in l.AllStructures)
                                            st.HistoricalObjects.RemoveMissing();
                                        var structuresWithNamedObjects = l.AllStructures
                                            .Select(s => new
                                            {
                                                Structure = s,
                                                ValidObjects = s.HistoricalObjects.Where(o => o.Name != null).ToList()
                                            })
                                            .Where(x => x.ValidObjects.Count > 0)
                                            .ToList();

                                        if (structuresWithNamedObjects.Count > 0)
                                        {
                                            var rnd = Game1.GameWorld.rnd;
                                            var selected = structuresWithNamedObjects[rnd.Next(structuresWithNamedObjects.Count)];
                                            var targetStructure = selected.Structure;
                                            var targetObject = selected.ValidObjects[rnd.Next(selected.ValidObjects.Count)];
                                            var targetDistrict = targetStructure.Block.District;

                                            objectiveEntitiesForCurrentObjective.Add(l); // Location
                                            objectiveEntitiesForCurrentObjective.Add(targetDistrict); // District
                                            objectiveEntitiesForCurrentObjective.Add(targetStructure); // Structure
                                            objectiveEntitiesForCurrentObjective.Add(targetObject); // Artifact
                                        }
                                        break;


                                    case "RB":
                                        if (l.AllStructures.Count > 0)
                                        {
                                            var targetStructure = l.AllStructures[Game1.GameWorld.rnd.Next(l.AllStructures.Count)];
                                            objectiveEntitiesForCurrentObjective.Add(l); // Location
                                            objectiveEntitiesForCurrentObjective.Add(targetStructure); // Building
                                        }
                                        break;

                                    case "CI":
                                        var validArchitects = l.Districts
                                            .SelectMany(d => d.DistrictArchitects)
                                            .Where(a => a.IsAlive && !a.Bound)
                                            .ToList();

                                        if (validArchitects.Count > 0)
                                        {
                                            var targetArchitect = validArchitects[Game1.GameWorld.rnd.Next(validArchitects.Count)];
                                            objectiveEntitiesForCurrentObjective.Add(l); // Location
                                            objectiveEntitiesForCurrentObjective.Add(targetArchitect); // Architect
                                        }
                                        break;

                                    case "GT":
                                        objectiveEntitiesForCurrentObjective.Add(l); // Location
                                        break;

                                    case "ESP":
                                        bool isEnemyEspBase = Game1.GameWorld.AllFactions
                                            .Any(f => f.SatelliteGroups.Contains(l.Government) &&
                                                      (f.CoreValue == "enlightenment" || f.CoreValue == "rogue"));
                                        if (isEnemyEspBase)
                                        {
                                            objectiveEntitiesForCurrentObjective.Add(l); // Location
                                        }
                                        break;

                                    default:
                                        objectiveEntitiesForCurrentObjective.Add(null);
                                        break;
                                }

                                if (objectiveEntitiesForCurrentObjective.Count > 0)
                                {
                                    PossibleLocationEntityObjectiveTriplets.Add((l, new List<Entity>(objectiveEntitiesForCurrentObjective), s));
                                }
                                objectiveEntitiesForCurrentObjective.Clear();
                            }
                        }
                    }

                    // Phase 1.5

                    PossibleLocationEntityObjectiveTriplets = PossibleLocationEntityObjectiveTriplets
                        .Where(tuple => tuple.Item2.Count == ConvertObjectiveToRequiredEntityCount[tuple.Item3])
                        .ToList();



                    // so now we have a list of possible objectives, locations, and entities


                    // Phase 2: Final Location and Plan Creation
                    if (PossibleLocationEntityObjectiveTriplets.Count > 0)
                    {
                        // the agenda first: half the time, a plan goes after the rival (its base, outposts, people)
                        var agendaTargets = FactionLife.AgendaTargets(f);
                        if (agendaTargets.Count > 0 && Game1.GameWorld.rnd.NextDouble() < 0.5)
                        {
                            var onAgenda = PossibleLocationEntityObjectiveTriplets.Where(t => agendaTargets.Contains(t.Item1)).ToList();
                            if (onAgenda.Count > 0)
                            {
                                PossibleLocationEntityObjectiveTriplets = onAgenda;
                            }
                        }
                        else if (Game1.GameWorld.rnd.NextDouble() < 0.5)
                        {
                            var preferred = f.PreferredTargetLocations();
                            var filtered = PossibleLocationEntityObjectiveTriplets
                                .Where(t => preferred.Contains(t.Item1))
                                .ToList();
                            if (filtered.Count > 0)
                            {
                                PossibleLocationEntityObjectiveTriplets = filtered;
                            }
                        }

                        // Pick a required starting objective type from the list of available ones in the triplets
                        var availableObjectiveTypes = PossibleLocationEntityObjectiveTriplets.Select(t => t.Item3).Distinct().ToList();
                        string requiredObjective = availableObjectiveTypes[Game1.GameWorld.rnd.Next(availableObjectiveTypes.Count)];

                        // Only keep triplets matching the required first objective
                        var requiredObjectiveTriplets = PossibleLocationEntityObjectiveTriplets
                            .Where(t => t.Item3 == requiredObjective)
                            .ToList();

                        if (requiredObjectiveTriplets.Count > 0)
                        {
                            // Attempt to build a plan starting with that required objective
                            int maxObjectiveCount = Game1.GameWorld.rnd.Next(1, 3); // Try for 2, fallback to 1
                            List<(Location, List<Entity>, string)> selectedObjectives = null;
                            Location finalLocation = null;

                            while (maxObjectiveCount > 0)
                            {
                                var groupedByLocation = requiredObjectiveTriplets
                                    .GroupBy(t => t.Item1)
                                    .Where(g => g.Count() >= maxObjectiveCount)
                                    .ToList();

                                if (groupedByLocation.Count > 0)
                                {
                                    var selectedGroup = groupedByLocation[Game1.GameWorld.rnd.Next(groupedByLocation.Count)];
                                    finalLocation = selectedGroup.Key;
                                    selectedObjectives = selectedGroup.Take(maxObjectiveCount).ToList();
                                    break;
                                }

                                maxObjectiveCount--;
                            }

                            if (selectedObjectives != null)
                            {
                                var finalObjectiveEntities = selectedObjectives
                                    .Select(t => t.Item2)
                                    .ToList();

                                var objectiveTypes = selectedObjectives
                                    .Select(t => t.Item3)
                                    .ToList();

                                if (!finalObjectiveEntities.Any(o => o.Any(e => e == null)))
                                {
                                    double cycleForPlanInitiation = Game1.GameWorld.Cycle + Game1.GameWorld.rnd.Next(
                                        24192000 * 6, // 6 months
                                        290304000     // 1 year
                                    );

                                    Group g = f.SatelliteGroups[Game1.GameWorld.rnd.Next(f.SatelliteGroups.Count)];

                                    // only members who are alive and free can carry a plan out
                                    EntityList<Architect> planInitiators = new EntityList<Architect>(g.Architects.Where(m => m.IsAlive && !m.Bound));
                                    if (planInitiators.Count == 0)
                                    {
                                        goto NoPlan;
                                    }


                                    Plan newPlan = new Plan(
                                        finalLocation,
                                        (double)Math.Round(cycleForPlanInitiation),
                                        planInitiators,
                                        objectiveTypes,
                                        finalObjectiveEntities,
                                        g.Name
                                    );

                                    newPlan.StoredGroup = g;
                                    newPlan.DevisedById = g.Leader?.ID ?? 0;

                                    List<string> entityNames = finalObjectiveEntities.SelectMany(x => x).Where(x => x != null).Select(x => x.Name).Distinct().ToList();

                                    foreach (var participant in planInitiators)
                                    {
                                        if (participant != planInitiators.First())
                                        {
                                            double execCycle = cycleForPlanInitiation;
                                            int y = (int)(execCycle / 290304000); execCycle %= 290304000;
                                            int m = (int)(execCycle / 24192000); execCycle %= 24192000;
                                            int d = (int)(execCycle / 864000);

                                            string dateString = $"{m + 1}/{d + 1}/{y}";

                                            string[] letterVariants = new string[]
                                            {
                            Loc.En("world_subgroup_manager.meet_at_on_is_set_then", ("finalLocation", finalLocation.Name), ("dateString", dateString), ("newPlan", newPlan.Name), ("concat", string.Concat(planInitiators.First().Name.Split().Select(word => word[0])))),
                            Loc.En("world_subgroup_manager.plan_set_assemble_at_our_targets", ("newPlan", newPlan.Name), ("finalLocation", finalLocation.Name), ("dateString", dateString), ("formatAndList", Game1.FormatAndList(entityNames)), ("concat", string.Concat(planInitiators.First().Name.Split().Select(word => word[0])))),
                            Loc.En("world_subgroup_manager.attend_on_plan_targets", ("finalLocation", finalLocation.Name), ("dateString", dateString), ("newPlan", newPlan.Name), ("formatAndList", Game1.FormatAndList(entityNames)), ("concat", string.Concat(planInitiators.First().Name.Split().Select(word => word[0]))))
                                            };

                                            LocString letterContent = letterVariants[Game1.GameWorld.rnd.Next(letterVariants.Length)];
                                            Letter l = new Letter(planInitiators.First(), participant, new TextStorage(letterContent, Color.LightBlue, new EntityList<Entity>() { finalLocation, newPlan }), true);
                                        }
                                    }

                                    string planObjective = objectiveTypes.Count == 1
                                        ? objectiveTypes[0] switch
                                        {
                                            "GI" => Loc.En("world_subgroup_manager.gathering_intelligence"),
                                            "ESP" => "espionage",
                                            "CI" => "kidnapping",
                                            "SVT" => "stealing",
                                            "RB" => "razing",
                                            "GT" => "stealing",
                                            _ => Loc.En("world_subgroup_manager.unknown_objective")
                                        }
                                        : Loc.En("world_subgroup_manager.multiple_operations");

                                    string eventDetails = Loc.En("world_subgroup_manager.has_devised_a_plan_named_with", ("f", f.Name), ("newPlan", newPlan.Name), ("planObjective", planObjective), ("formatAndList", Game1.FormatAndList(entityNames)), ("T", Math.Round(cycleForPlanInitiation / 290304000)));

                                    EntityList<Entity> involvedEntities = new EntityList<Entity>
                {
                    finalLocation,
                    f,
                    finalObjectiveEntities[0].FirstOrDefault()
                };
                                    involvedEntities.AddRange(finalObjectiveEntities.SelectMany(x => x));

                                    World.HistoricalEvents.Add(new Event($"{Date} {eventDetails}", finalLocation.Region, involvedEntities).Typed("plan", g.Leader));
                                    f.CurrentPlan = newPlan;
                                    NoPlan:;
                                }
                            }
                        }
                    }

                }

                // Base Assignment Logic
                foreach (Group g in f.SatelliteGroups)
                {
                    if (g.Base == null)
                    {
                        if (f.Organized)
                        {
                            string type = f.SatelliteGroups[0] == g ? "bastion" : "fort";
                            List<(int, int)> possibleLocations = new List<(int, int)>();

                            foreach (Region r in World.WorldMap)
                            {
                                if (r.Location == null && r.Biome != "ocean" && r.Biome != "void" &&
                                    (type == "bastion" || Vector2.Distance(new Vector2(f.Outposts[0].Region.X, f.Outposts[0].Region.Z), new Vector2(r.X, r.Z)) < 15))
                                {
                                    possibleLocations.Add((r.X, r.Z));
                                }
                            }

                            if (possibleLocations.Count > 0)
                            {
                                (int, int) coords = possibleLocations[Game1.GameWorld.rnd.Next(possibleLocations.Count)];
                                LocationBuilderPacket l = new LocationBuilderPacket(g, coords.Item1, coords.Item2, type, Game1.GameWorld.GetRace(""), 0, 0, g.Leader.HomeLocation.HomeCivilization, new EntityList<Object>(), f.SatelliteGroups[0].Leader.HomeLocation, "");
                                LBPs.Add(l);
                            }
                        }
                        else
                        {
                            f.Base = f.SatelliteGroups[0].Leader.HomeLocation;
                        }
                    }


                    // Expel the dead

                    var architectsToRemove = new List<Architect>();

                    foreach (Architect a in g.Architects)
                    {
                        if (!a.IsAlive)
                        {
                            architectsToRemove.Add(a);
                        }
                    }

                    foreach (Architect a in architectsToRemove)
                    {
                        g.Architects.Remove(a);
                    }

                }

                if (f.CurrentPlan != null && f.CurrentPlan.Foiled().Item1)
                {
                    FactionLife.FoilNow(World, f);   // (logs it, typed plan_foiled, credits a saboteur)
                }

                if(f.CurrentPlan != null)
                {
                    if (f.CurrentPlan.CycleForPlanInitiation - 6048000d < Game1.GameWorld.Cycle)
                    {
                        //migrate

                        if (f.CurrentPlan.AnnouncedTraveling == false)
                        {
                            if (f.CurrentPlan.PlanInitiators.Count == 1)
                            {
                                LogEvent(f.CurrentPlan.PlanInitiators.First().Name + (" " + Loc.En("world_subgroup_manager.left_for") + " ") + f.CurrentPlan.PlanLocation.Name + (Loc.En("world_subgroup_manager.for_the_execution_of") + " ") + f.CurrentPlan.Name + (" " + Loc.En("world_subgroup_manager.created_by") + " ") + f.Name + ".", f.CurrentPlan.PlanLocation.Region, new EntityList<Entity>() { f.CurrentPlan.PlanInitiators.First(), f.CurrentPlan.PlanLocation, f.CurrentPlan });
                            }
                            else if (f.CurrentPlan.PlanInitiators[0].Group != null)
                            {
                                // led by whoever is actually going (the group's leader may be dead or held by now)
                                Architect lead = f.CurrentPlan.PlanInitiators.Contains(f.CurrentPlan.StoredGroup.Leader) ? f.CurrentPlan.StoredGroup.Leader : f.CurrentPlan.PlanInitiators.First();
                                LogEvent(f.CurrentPlan.StoredGroup.Name + (Loc.En("world_subgroup_manager.led_by") + " ") + lead.Name + (" " + Loc.En("world_subgroup_manager.left_for") + " ") + f.CurrentPlan.PlanLocation.Name + (Loc.En("world_subgroup_manager.for_the_execution_of") + " ") + f.CurrentPlan.Name + (" " + Loc.En("world_subgroup_manager.created_by") + " ") + f.Name + ".", f.CurrentPlan.PlanLocation.Region, new EntityList<Entity>() { f.CurrentPlan.StoredGroup, lead, f.CurrentPlan.PlanLocation, f.CurrentPlan });
                            }

                            f.CurrentPlan.AnnouncedTraveling = true;
                        }

                        foreach (Architect AA in f.CurrentPlan.PlanInitiators)
                        {
                            if (AA.Unit != null && AA.Unit.TargetLocation != f.CurrentPlan.PlanLocation)
                            {
                                AA.Unit.TargetLocation = f.CurrentPlan.PlanLocation;
                            }
                            else if (AA.Unit == null && (AA.Location != f.CurrentPlan.PlanLocation || AA.District != f.CurrentPlan.PlanLocation.Districts[0]))
                            {
                                AA.NextMigrationLocation = f.CurrentPlan.PlanLocation;
                                AA.MigrationReason = Loc.En("world_subgroup_manager.my_goals_are_beyond_your_understanding");
                            }
                        }
                    }

                    if (f.CurrentPlan.CycleForPlanInitiation < Game1.GameWorld.Cycle )
                    {
                        //execute with THOSE WHO HAVE ARRIVED.

                        //test lack of arrival, this runs if the time has run out for people to arrive.


                        //temporary condition to force everyone to be there

                        bool AreTheyAllArrived = f.CurrentPlan.PlanInitiators.All(a => a.Location == f.CurrentPlan.PlanLocation);

                        if (f.CurrentPlan.AllArrivedCycle <= 0 && AreTheyAllArrived)
                        {
                            f.CurrentPlan.AllArrivedCycle = Game1.GameWorld.Cycle;
                        }
                        else if (Game1.GameWorld.Cycle > f.CurrentPlan.AllArrivedCycle + 6048000) // execute plan one week after arrival
                        {
                            Architect leader = null;
                            LogEvent(f.CurrentPlan.Name + (Loc.En("world_subgroup_manager.s_execution_began_at") + " ") + f.CurrentPlan.PlanLocation.Name + ".", f.CurrentPlan.PlanLocation.Region, new EntityList<Entity>() { f.CurrentPlan, f.CurrentPlan.PlanLocation });

                            while (f.CurrentPlan.ObjectiveEntities.Count > 0)
                            {
                                string currentObjectiveType = f.CurrentPlan.ObjectiveTypes[0];
                                List<Entity> currentObjectiveEntities = f.CurrentPlan.ObjectiveEntities[0];

                                if (f.CurrentPlan.ObjectiveEntities.Count != f.CurrentPlan.ObjectiveTypes.Count)
                                {
                                    break; // Safety check to avoid mismatches
                                }

                                EntityList<Entity> planTargets = new EntityList<Entity>();


                                // Perform the action and get success rate
                                int successRate = 0;
                                switch (currentObjectiveType)
                                {
                                    case "GI":
                                        f.InsightedLocations.Add(f.CurrentPlan.PlanLocation);
                                        LogEvent(f.CurrentPlan.CreditedName + (Loc.En("world_subgroup_manager.and_thus") + " ") + f.Name + (Loc.En("world_subgroup_manager.gathered_an_increased_insight_unto") + " ") + f.CurrentPlan.PlanLocation.Name + (Loc.En("world_subgroup_manager.to_assist_the_execution_of") + " ") + f.CurrentPlan.Name + ".", f.CurrentPlan.PlanLocation.Region, new EntityList<Entity>() { f.CurrentPlan.StoredGroup, f, f.CurrentPlan.PlanLocation, f.CurrentPlan });
                                        successRate = Game1.GameWorld.rnd.Next(0, 100);
                                        break;

                                    case "ESP":
                                        f.InsightedLocations.Add(f.CurrentPlan.PlanLocation);
                                        LogEvent(f.CurrentPlan.CreditedName + (Loc.En("world_subgroup_manager.and_thus") + " ") + f.Name + (Loc.En("world_subgroup_manager.spied_around") + " ") + f.CurrentPlan.PlanLocation.Name + Loc.En("world_subgroup_manager.gaining_valuable_sources"), f.CurrentPlan.PlanLocation.Region, new EntityList<Entity>() { f.CurrentPlan.StoredGroup, f, f.CurrentPlan.PlanLocation });
                                        successRate = Game1.GameWorld.rnd.Next(0, 100);
                                        break;

                                    case "CI":
                                        if (currentObjectiveEntities.Count >= 2)
                                        {
                                            planTargets.Add(currentObjectiveEntities[0]);
                                            planTargets.Add(((Architect)currentObjectiveEntities[1]).District);
                                            planTargets.Add(currentObjectiveEntities[1]);
                                            successRate = WorldActionInitiator.InitiateAction(Game1.GameWorld, "kidnaptarget", f.CurrentPlan.StoredGroup, planTargets, true);
                                        }
                                        break;

                                    case "SVT":
                                        if (currentObjectiveEntities.Count >= 4)
                                        {
                                            planTargets.Add(currentObjectiveEntities[0]);
                                            planTargets.Add(currentObjectiveEntities[1]);
                                            planTargets.Add(currentObjectiveEntities[2]);
                                            planTargets.Add(currentObjectiveEntities[3]);
                                            successRate = WorldActionInitiator.InitiateAction(Game1.GameWorld, "artifacttheft", f.CurrentPlan.StoredGroup, planTargets, true);
                                        }
                                        break;

                                    case "RB":
                                        if (currentObjectiveEntities.Count >= 2)
                                        {
                                            planTargets.Add(currentObjectiveEntities[0]);
                                            planTargets.Add(currentObjectiveEntities[1]);
                                            successRate = WorldActionInitiator.InitiateAction(Game1.GameWorld, "razebuilding", f.CurrentPlan.StoredGroup, planTargets, true);
                                        }
                                        break;

                                    case "GT":
                                        if (currentObjectiveEntities.Count >= 1)
                                        {
                                            planTargets.Add(currentObjectiveEntities[0]);
                                            successRate = WorldActionInitiator.InitiateAction(Game1.GameWorld, "theft", f.CurrentPlan.StoredGroup, planTargets, true);
                                        }
                                        break;

                                    default:
                                        break;
                                }

                                // Compose the report letter
                                if (leader != null)
                                {
                                    // Select a random architect from the faction's satellite groups
                                    var allArchitects = f.SatelliteGroups.SelectMany(g => g.Architects).ToList();
                                    if (allArchitects.Any())
                                    {
                                        var recipient = allArchitects[Game1.GameWorld.rnd.Next(allArchitects.Count)];

                                        string objectiveDescription = "";
                                        string actionDetails = "";
                                        List<Entity> entities = f.CurrentPlan.ObjectiveEntities[0];

                                        switch (currentObjectiveType)
                                        {
                                            case "GI":
                                                objectiveDescription = Game1.GameWorld.rnd.Next(3) switch
                                                {
                                                    0 => Loc.En("world_subgroup_manager.gathering_critical_intelligence"),
                                                    1 => Loc.En("world_subgroup_manager.acquiring_important_information"),
                                                    2 => Loc.En("world_subgroup_manager.collecting_strategic_data"),
                                                    _ => ""
                                                };
                                                actionDetails = Loc.En("world_subgroup_manager.we_traveled_to_to_conduct_reconnaissance", ("entities", entities[0]?.Name));
                                                break;

                                            case "ESP":
                                                objectiveDescription = Game1.GameWorld.rnd.Next(3) switch
                                                {
                                                    0 => Loc.En("world_subgroup_manager.conducting_covert_espionage"),
                                                    1 => Loc.En("world_subgroup_manager.spying_on_operations"),
                                                    2 => Loc.En("world_subgroup_manager.performing_secret_reconnaissance"),
                                                    _ => ""
                                                };
                                                actionDetails = Loc.En("world_subgroup_manager.we_infiltrated_to_carry_out_espionage", ("entities", entities[0]?.Name));
                                                break;

                                            case "CI":
                                                objectiveDescription = Game1.GameWorld.rnd.Next(3) switch
                                                {
                                                    0 => Loc.En("world_subgroup_manager.kidnapping_a_high_value_target"),
                                                    1 => Loc.En("world_subgroup_manager.abducting_a_crucial_individual"),
                                                    2 => Loc.En("world_subgroup_manager.removing_a_key_figure"),
                                                    _ => ""
                                                };
                                                actionDetails = Loc.En("world_subgroup_manager.we_went_to_to_kidnap_who", ("entities", entities[0]?.Name), ("entitiesB", entities[1]?.Name), ("district", ((Architect)entities[1])?.District?.Name));
                                                break;

                                            case "SVT":
                                                objectiveDescription = Game1.GameWorld.rnd.Next(3) switch
                                                {
                                                    0 => Loc.En("world_subgroup_manager.stealing_a_priceless_artifact"),
                                                    1 => Loc.En("world_subgroup_manager.acquiring_a_rare_treasure"),
                                                    2 => Loc.En("world_subgroup_manager.seizing_a_valuable_relic"),
                                                    _ => ""
                                                };

                                                if (entities.Count < 2)
                                                {
                                                    actionDetails = Loc.En("world_subgroup_manager.our_plan_to_thieve_was_foiled");
                                                }
                                                else if (entities.Count == 2 || (entities.Count > 2 && entities[2]?.Name == entities[0]?.Name))
                                                {
                                                    actionDetails = Loc.En("world_subgroup_manager.we_aimed_to_steal_from", ("entities", entities[1]?.Name), ("entitiesB", entities[0]?.Name));
                                                }
                                                else if (entities.Count == 1)
                                                {
                                                    actionDetails = Loc.En("world_subgroup_manager.we_aimed_to_steal_from_2", ("entities", entities[0]?.Name));
                                                }
                                                else
                                                {
                                                    actionDetails = Loc.En("world_subgroup_manager.we_aimed_to_steal_from_in", ("entities", entities[3]?.Name), ("entitiesB", entities[2]?.Name), ("entitiesC", entities[0]?.Name));
                                                }
                                                break;

                                            case "RB":
                                                objectiveDescription = Game1.GameWorld.rnd.Next(3) switch
                                                {
                                                    0 => Loc.En("world_subgroup_manager.razing_an_important_structure"),
                                                    1 => Loc.En("world_subgroup_manager.destroying_a_key_building"),
                                                    2 => Loc.En("world_subgroup_manager.leveling_a_strategic_location"),
                                                    _ => ""
                                                };
                                                if (entities[1]?.Name == entities[0]?.Name)
                                                {
                                                    actionDetails = Loc.En("world_subgroup_manager.our_objective_was_to_raze", ("entities", entities[1]?.Name));
                                                }
                                                else
                                                {
                                                    actionDetails = Loc.En("world_subgroup_manager.our_objective_was_to_raze_located", ("entities", entities[1]?.Name), ("entitiesB", entities[0]?.Name));
                                                }
                                                break;

                                            case "GT":
                                                objectiveDescription = Game1.GameWorld.rnd.Next(3) switch
                                                {
                                                    0 => Loc.En("world_subgroup_manager.conducting_general_theft"),
                                                    1 => Loc.En("world_subgroup_manager.stealing_vital_resources"),
                                                    2 => Loc.En("world_subgroup_manager.plundering_supplies"),
                                                    _ => ""
                                                };
                                                actionDetails = Loc.En("world_subgroup_manager.we_executed_a_theft_operation_in", ("entities", entities[0]?.Name));
                                                break;

                                            default:
                                                objectiveDescription = Loc.En("world_subgroup_manager.an_unknown_action");
                                                actionDetails = Loc.En("world_subgroup_manager.details_of_the_operation_are_unavailable");
                                                break;
                                        }

                                        string successMessage = successRate >= 50 ? Game1.GameWorld.rnd.Next(3) switch
                                        {
                                            0 => Loc.En("world_subgroup_manager.considered_a_success"),
                                            1 => Loc.En("world_subgroup_manager.executed_successfully"),
                                            2 => Loc.En("world_subgroup_manager.a_positive_move_overall"),
                                            _ => ""
                                        } : Game1.GameWorld.rnd.Next(3) switch
                                        {
                                            0 => Loc.En("world_subgroup_manager.deemed_a_failure"),
                                            1 => Loc.En("world_subgroup_manager.unsuccessful_in_its_goals"),
                                            2 => Loc.En("world_subgroup_manager.a_disappointing_result"),
                                            _ => ""
                                        };

                                        string opinion = successRate >= 75
                                            ? Game1.GameWorld.rnd.Next(3) switch
                                            {
                                                0 => Loc.En("world_subgroup_manager.the_plan_exceeded_expectations_delivering_outstanding"),
                                                1 => Loc.En("world_subgroup_manager.the_operation_was_carried_out_flawlessly"),
                                                2 => Loc.En("world_subgroup_manager.the_mission_s_execution_was_exemplary"),
                                                _ => ""
                                            }
                                            : successRate >= 50
                                            ? Game1.GameWorld.rnd.Next(3) switch
                                            {
                                                0 => Loc.En("world_subgroup_manager.while_the_results_were_satisfactory_there"),
                                                1 => Loc.En("world_subgroup_manager.the_operation_achieved_its_goals_but"),
                                                2 => Loc.En("world_subgroup_manager.the_mission_met_expectations_though_future"),
                                                _ => ""
                                            }
                                            : Game1.GameWorld.rnd.Next(3) switch
                                            {
                                                0 => Loc.En("world_subgroup_manager.the_plan_encountered_setbacks_and_requires"),
                                                1 => Loc.En("world_subgroup_manager.the_operation_s_shortcomings_highlight_areas"),
                                                2 => Loc.En("world_subgroup_manager.the_mission_failed_to_meet_its"),
                                                _ => ""
                                            };

                                        LocString report = Loc.S("world_subgroup_manager.dear_the_plan_s_primary_objective", ("recipient", recipient.Name), ("value", Game1.GameWorld.rnd.Next(3) switch
                                                        {
                                                            0 => (Loc.En("world_subgroup_manager.i_write_to_inform_you_of", ("currentPlan", f.CurrentPlan.Name)) + " "),
                                                            1 => (Loc.En("world_subgroup_manager.regarding_our_recent_endeavor_i_am", ("currentPlan", f.CurrentPlan.Name)) + " "),
                                                            2 => (Loc.En("world_subgroup_manager.allow_me_to_update_you_on", ("currentPlan", f.CurrentPlan.Name)) + " "),
                                                            _ => ""
                                                        }), ("objective_description", objectiveDescription), ("action_details", actionDetails), ("success_message", successMessage), ("opinion", opinion), ("value2", Game1.GameWorld.rnd.Next(3) switch
                                                        {
                                                            0 => Loc.En("world_subgroup_manager.i_hope_to_see_you_soon", ("leader", leader.Name)),
                                                            1 => Loc.En("world_subgroup_manager.we_shall_meet_again_soon_with", ("leader", leader.Name)),
                                                            2 => Loc.En("world_subgroup_manager.soon_we_must_meet_to_discuss", ("leader", leader.Name)),
                                                            _ => ""
                                                        }));


                                        Letter reportLetter = new Letter(
                                            leader,
                                            recipient,
                                            new TextStorage(report, Color.White, new EntityList<Entity>() { f.CurrentPlan.PlanLocation, f.CurrentPlan }),
                                            true
                                        );
                                    }
                                    else
                                    {
                                        return new EntityList<LocationBuilderPacket>() { }; // Handle case where there are no architects
                                    }
                                }



                                f.CurrentPlan.ObjectiveEntities.RemoveAt(0);
                                f.CurrentPlan.ObjectiveTypes.RemoveAt(0);
                            }

                            f.PlansExecutedSuccessfully++;
                            f.CurrentPlan.Complete = true;

                            foreach (Architect AA in f.CurrentPlan.PlanInitiators)
                            {
                                AA.NextMigrationLocation = AA.HomeLocation;
                                AA.MigrationReason = Loc.En("world_subgroup_manager.i_d_prefer_not_discuss_it");

                                if (AA.Unit != null)
                                {
                                    AA.Unit.TargetLocation = AA.HomeLocation;
                                    AA.MigrationReason = Loc.En("world_subgroup_manager.i_d_prefer_not_discuss_it");
                                }
                            }

                            f.CurrentPlan = null;
                        }
                    }
                }

            }


            return LBPs;
        }
    }
}
