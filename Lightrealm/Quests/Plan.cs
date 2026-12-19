using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Plan : Entity
    {
        private int _planLocationID;
        public Location PlanLocation
        {
            get => EntityGet<Location>(_planLocationID);
            set => _planLocationID = value?.ID ?? 0;
        }

        public int Effectiveness = 0;

        public bool AnnouncedTraveling = false;

        public double CycleForPlanInitiation;
        public EntityList<Architect> PlanInitiators;

        public bool Complete = false;

        public double AllArrivedCycle = -6048000;

        public Group StoredGroup = null;

        public List<string> ObjectiveTypes = new List<string>();
        public List<List<Entity>> ObjectiveEntities = new List<List<Entity>>(); // Changed to List<List<Entity>>

        public static List<string> PlanNames = new List<string>() { Loc.En("plan.operation"), Loc.En("plan.initiative"), "Project", "Plan", Loc.En("plan.procedure") };

        public string CreditedName = "";

        public int SabotagedById;
        public string SabotageReason;
        public int DevisedById;

        public void Sabotage(Entity by, string how)
        {
            SabotagedById = by?.ID ?? -1;
            SabotageReason = string.IsNullOrEmpty(how) ? "sabotage." : how;
        }

        public static bool Able(Architect a) => a != null && a.IsAlive && !a.Bound && (a.ArchitectsWhoISurrenderedTo == null || a.ArchitectsWhoISurrenderedTo.Count == 0);

        // Updated constructor to accept List<List<Entity>> for objectiveEntities
        public Plan(Location planLocation, double cycleForPlanInitiation, EntityList<Architect> planInitiators, List<string> objectiveTypes, List<List<Entity>> objectiveEntities, string creditedName)
        {
            PlanLocation = planLocation;
            CycleForPlanInitiation = cycleForPlanInitiation;
            PlanInitiators = planInitiators;
            ObjectiveTypes = objectiveTypes;
            ObjectiveEntities = objectiveEntities;

            CreditedName = creditedName;

            Name = Naming.Unique(Game1.GameWorld, Naming.Kind.Plan, this, Game1.GameWorld.rnd);

            Effectiveness = Game1.GameWorld.rnd.Next(30, 60);
        }

        public (bool, string) Foiled()
        {
            if (ObjectiveTypes.Count != ObjectiveEntities.Count)
            {
                return (true, Loc.En("plan.incompetent_planning_procedures"));
            }


            if (SabotagedById != 0)
            {
                return (true, SabotageReason ?? "sabotage.");
            }

            // One executor dying or being taken doesn't sink the plan
            bool anyDied = PlanInitiators.Any(a => a.IsAlive == false), anyHeld = PlanInitiators.Any(a => a.Bound == true);
            bool anyYielded = PlanInitiators.Any(a => a.IsAlive && !a.Bound && !Able(a));
            foreach (var gone in PlanInitiators.Where(a => !Able(a)).ToList()) PlanInitiators.Remove(gone);
            if (PlanInitiators.Count == 0 && anyDied)
            {
                return (true, Loc.En("plan.the_deaths_of_its_executors"));
            }
            else if (PlanInitiators.Count == 0 && anyHeld)
            {
                return (true, Loc.En("plan.the_imprisonment_of_its_executors"));
            }
            else if (PlanInitiators.Count == 0 && anyYielded)
            {
                return (true, Loc.En("plan.the_surrender_of_its_executors"));
            }
            // the one who devised it died, and one executor alone won't see it through
            if (DevisedById != 0 && Entity.EntityGetOrNull<Architect>(DevisedById) is Architect head && !head.IsAlive && PlanInitiators.Count < 2)
            {
                return (true, Loc.En("plan.the_death_of_who_devised_it", ("head", head.Name)));
            }
            else if (PlanInitiators.Count == 0)
            {
                return (true, Loc.En("plan.the_plan_executor_s_mysterious_disappearance"));
            }

            for (int i = 0; i < ObjectiveTypes.Count; i++)
            {
                string objectiveType = ObjectiveTypes[i];
                List<Entity> entities = ObjectiveEntities[i];

                if (PlanLocation == null)
                {
                    return (true, Loc.En("plan.incompetent_navigational_procedures"));
                }

                switch (objectiveType)
                {
                    case "GI":
                        // If PlanLocation is unloaded and population is 0, it's foiled
                        if (!PlanLocation.Districts.Any(d => d.IsLoaded) && PlanLocation.TruePopulation() == 0)
                        {
                            return (true, Loc.En("plan.the_target_location_being_deserted"));
                        }

                        if (PlanLocation.Districts.Any(d => d.IsLoaded) && Game1.LoadedArchitects.All(a => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a)))
                        {
                            return (true, Loc.En("plan.the_target_location_being_deserted"));
                        }
                        break;

                    case "CI":
                        // the second entity should be an Architect
                        if (entities.Count >= 2 && entities[0] is Location location && entities[1] is Architect architect)
                        {
                            if (!architect.IsAlive)
                            {
                                return (true, Loc.En("plan.the_death_of_its_target"));
                            }
                            if (architect.Bound)
                            {
                                return (true, Loc.En("plan.its_target_being_held_by_others"));
                            }
                            if (architect.Location != location)
                            {
                                return (true, Loc.En("plan.the_target_moving_to_a_new"));
                            }
                        }
                        break;

                    case "SVT":
                        // Check if the location is loaded
                        if (entities.Count >= 3 && entities[0] is Location targetLocation && entities[2] is Structure targetStructure)
                        {
                            if (!targetLocation.Districts.Any(d => d.IsLoaded))
                            {
                                // If not loaded, check if the historical objects list no longer contains the target object
                                var historicalObjects = targetStructure.HistoricalObjects.Where(o => o.Name != null).ToList();
                                if (!historicalObjects.Any())
                                {
                                    return (true, Loc.En("plan.the_object_not_being_in_its"));
                                }
                            }
                            else
                            {
                                // If loaded, check if the object is in any room, including contained objects
                                bool objectExists = targetStructure.Rooms.Any(room =>
                                    room.Objects.Any(o => o.ContainedObjects.Any(oo => oo.Name != null)));

                                if (!objectExists)
                                {
                                    return (true, Loc.En("plan.the_object_not_being_in_its"));
                                }
                            }
                        }
                        break;

                    case "RB":
                        // **Corrected**: The structure *being* reinforced means the plan is foiled.
                        if (entities.Count >= 2 && entities[1] is Structure reinforcedStructure)
                        {
                            if (reinforcedStructure.Burned)
                            {
                                return (true, Loc.En("plan.the_building_already_lying_in_ashes"));
                            }
                            if (reinforcedStructure.Reinforced)
                            {
                                return (true, Loc.En("plan.the_structure_s_reinforcement"));
                            }
                        }
                        break;

                    case "GT":
                    case "ESP":
                        // **Corrected**: If the structure is reinforced, they can't access it, so the plan fails.
                        if (entities.Count >= 1 && entities[0] is Location targetMarketLocation)
                        {
                            if (targetMarketLocation.Market != null)
                            {
                                if (targetMarketLocation.Market.Reinforced)
                                {
                                    return (true, Loc.En("plan.the_market_being_reinforced"));
                                }
                            }
                            else
                            {
                                if (targetMarketLocation.AllStructures.Count > 0)
                                {
                                    if (targetMarketLocation.AllStructures[0].Reinforced)
                                    {
                                        return (true, Loc.En("plan.the_core_structure_being_reinforced"));
                                    }
                                }
                                else
                                {
                                    return (true, Loc.En("plan.no_structure_existing"));
                                }
                            }
                        }
                        break;

                    default:
                        return (true, Loc.En("plan.the_objective_type_being_unknown", ("objectiveType", objectiveType)));
                }
            }

            return (false, Loc.En("plan.plan_has_no_obstacles"));
        }

    }
}
