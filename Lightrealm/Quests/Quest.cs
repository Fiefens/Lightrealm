using Humanizer;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Quest : Entity
    {
        public static bool AtGreatBase(Object console)
        {
            var t = console?.ConsoleDropLocation?.Type;
            return t == "fortress" || t == "monument" || t == "stronghold";
        }

        public EntityList<Objective> Objectives = new EntityList<Objective>();
        public static Dictionary<string, int> QuestFailureReasons = new Dictionary<string, int>();


        public Block LocationOfFragmentReward;
        public Object FragmentReward;


        public static HashSet<string> specialRaces = new HashSet<string>
                    {
                        "shade", "shadeheart", "isofractal", "icosidodecahedron", "photonexus", "hypernexus"
                    };

        public bool Failed = false;

        static Object PickQuestArtifact(List<Object> pool)
        {
            var rnd = Game1.GameWorld.rnd;
            var nonLetters = pool.Where(o => o.LetterContent == null).ToList();
            if (nonLetters.Count > 0 && (nonLetters.Count == pool.Count || rnd.Next(100) >= 12))
            {
                return nonLetters[rnd.Next(nonLetters.Count)];
            }
            return pool[rnd.Next(pool.Count)];
        }


        [System.Runtime.Serialization.OptionalField] public bool IsPlot;
        public Quest(World w, bool plot) { IsPlot = plot; }

        [System.Runtime.Serialization.OptionalField] public Quests.QuestPlan Plan;


        public bool Dissolved = false;

        public void Dissolve(string Reason)
        {
            if (Plan != null)
            {
                Quests.QuestRuntime.Dissolve(this, Reason);
                return;
            } // new quests end their own way
            // both of a quest's objectives can be followed at once
            if (Dissolved)
            {
                return;
            }
            Dissolved = true;

            // Drop deleted pieces first, so walking the objectives below can't hit a missing entity.
            Objectives.RemoveMissing();

            void FancyAnnounce(string Message)
            {
                //how should we announce it to the player?

                if (Game1.GameState == "travelmenu")
                {
                    Game1.LargeTravelMessage = Message;
                }
                else
                {
                    Game1.Announcements.Add(new TextStorage(Loc.S("quest.o_o"), Color.Red, new EntityList<Entity>()));
                    Game1.Announcements.Add(new TextStorage(Message, Color.Red, new EntityList<Entity>()));
                    Game1.Announcements.Add(new TextStorage(Loc.S("quest.o_o"), Color.Red, new EntityList<Entity>()));
                }
            }

            //remove the reward from the earth

            LocationOfFragmentReward.BuriedObjects.Remove(FragmentReward);

            if(!LocationOfFragmentReward.District.IsLoaded)
            {
                Game1.GameWorld.AllArtifacts.Remove(FragmentReward);
                FragmentReward.Delete();
            }


            if (Game1.GameWorld.GamePlayerAssociation != null && Game1.GameWorld.GamePlayerAssociation.ActiveParty != null)
            {
                bool AlreadyDoneOne = false;
                List<TextStorage> intriguesToRemove = new List<TextStorage>();

                foreach (TextStorage T in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue)
                {
                    if (T.AttachedQuest == this)
                    {
                        if (!AlreadyDoneOne)
                        {
                            AlreadyDoneOne = true;
                            FancyAnnounce((Loc.En("quest.you_sense_a_lack_of_satisfaction") + " ") + Reason + ")");
                            Game1.Announcements.Add(new TextStorage(Loc.S("quest.intrigue_updated_map_updated"), Color.Red, new EntityList<Entity>()));
                        }

                        intriguesToRemove.Add(T);
                    }
                }

                foreach (TextStorage T in intriguesToRemove)
                {
                    Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Remove(T);
                }
            }



            foreach (Objective o in Objectives)
            {
                // nobody follows, places or points at this objective any more
                if (Game1.GameWorld.GamePlayerAssociation != null)
                {
                    foreach (Party p in Game1.GameWorld.GamePlayerAssociation.Parties)
                        p.ActiveObjectives.Remove(o);
                }
                o.ObjectiveLocation.Objectives.Remove(o);
                if (o.AppearingEntity != null)
                {
                    Game1.LoadedFinalPointers.Remove(o.AppearingEntity);
                    if (o.AppearingEntity.IAmAFinalPointerThatFollowsAfterThisObjective == o)
                    {
                        o.AppearingEntity.IAmAFinalPointerThatFollowsAfterThisObjective = null;
                    }
                }

                if (o.Hook == null || !Game1.GameWorld.EntityLedger.ContainsKey(o.Hook.ID))
                {
                    continue; // the hook itself is already gone
                }

                o.Hook.HookedObjective = null;
                o.Hook.AssociatedQuest = null;

                if (Game1.LoadedHooks.Contains(o.Hook))
                {
                    // It's in the loaded world right now: it simply stays where it is, as an ordinary thing.
                    Game1.LoadedHooks.Remove(o.Hook);
                }
                else
                {

                    if (o.Hook is Object O)
                    {
                        // Keep hook objects that history remembers
                        if (!o.ObjectiveLocation.Districts.Any(d => d.IsLoaded) && O.AssociatedEvents.Count == 0)
                        {
                            foreach (Structure st in o.ObjectiveLocation.AllStructures)
                            {
                                st.HistoricalObjects.Remove(O);
                                foreach (Room r in st.Rooms)
                                    r.Objects.Remove(O);
                            }
                            if (o.ObjectiveLocation.Prism != null)
                            {
                                o.ObjectiveLocation.Prism.HistoricalObjects.Remove(O);
                            }
                            foreach (District d in o.ObjectiveLocation.Districts)
                                foreach (Block b in d.DistrictMap)
                                    b.Objects.Remove(O);

                            Game1.GameWorld.AllArtifacts.Remove(O);
                            Game1.GameWorld.SubjectsToWriteAbout.Remove(O);
                            O.Delete();
                        }
                    }
                    else if (o.Hook is Architect A)
                    {
                        if (!o.ObjectiveLocation.Districts.Any(d => d.IsLoaded))
                        {
                            // REALLY clean out this architect.
                            foreach (Location l in Game1.GameWorld.AllLocations)
                            {
                                foreach (District d in l.Districts)
                                {
                                    d.DistrictArchitects.Remove(A);
                                }
                            }

                            foreach(Object XZ in A.Inventory)
                            {
                                if ((Game1.GameWorld.AllArtifacts.Contains(XZ) || XZ.Name != null) && o.ObjectiveLocation.AllStructures.Count > 0)
                                {
                                    o.ObjectiveLocation.AllStructures[0].HistoricalObjects.Add(XZ);
                                }
                                else
                                {
                                    XZ.Delete();
                                }
                            }
                            A.Inventory.Clear();
                            foreach(Object XZ in A.Clothing)
                            {
                                if ((Game1.GameWorld.AllArtifacts.Contains(XZ) || XZ.Name != null) && o.ObjectiveLocation.AllStructures.Count > 0)
                                {
                                    o.ObjectiveLocation.AllStructures[0].HistoricalObjects.Add(XZ);
                                }
                                else
                                {
                                    XZ.Delete();
                                }
                            }
                            A.Clothing.Clear();
                        }
                    }
                }
            }


            foreach(Object o in Game1.GameWorld.QuestConsoles)
            {
                if (o.QuestConsoleUsedFor == this)
                {
                    o.QuestConsoleUsedFor = null;
                }
            }

            List<Objective> ObjectivesToDelete = new List<Objective>();
            foreach(Objective o in Objectives)
            {
                ObjectivesToDelete.Add(o);    
            }
            foreach(Objective o in ObjectivesToDelete)
            {
                o.Delete();
            }
            Objectives.Clear();

            Game1.GameWorld.AllQuests.Remove(this);

        }

        public (bool, string) Obsolete()
        {
            if (Plan != null)
            {
                return Quests.QuestRuntime.Obsolete(this);
            }
            foreach (Objective objective in Objectives)
            {
                // Skip if completed by any active architect
                if (Game1.GameWorld.GamePlayerAssociation?.ActiveParty != null && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => objective.Completed(a)))
                {
                    continue;
                }

                if (objective.ObjectiveLocation.TruePopulation() == 0 && objective.ObjectiveLocation.Districts.All(a => !a.IsLoaded))
                {
                    return (true, Loc.En("quest.an_important_location_of_the_quest"));
                }

                if (objective.Hook is Architect AA && AA.HookSupposedToBeAlive && AA.IsAlive == false)
                {
                    return (true, Loc.En("quest.an_architect_that_was_supposed_to"));
                }

                if (objective.Hook.Expunged || objective.InflictUponEntityX.Expunged || (objective.InflictUponEntityY != null && objective.InflictUponEntityY.Expunged))
                {
                    return (true, Loc.En("quest.an_important_piece_was_expunged_from"));
                }

                // Destroyed outright (deleted): nobody can find the hook or act on the target any more.
                static bool Gone(Entity e) => e != null && !Game1.GameWorld.EntityLedger.ContainsKey(e.ID) && !Game1.TemporaryEntityLedger.ContainsKey(e.ID);
                if (!objective.MarkedAsComplete && (Gone(objective.Hook) || Gone(objective.InflictUponEntityX) || Gone(objective.InflictUponEntityY)))
                {
                    return (true, Loc.En("quest.an_important_piece_of_the_quest"));
                }

                // HookType-based obsolescence
                if (objective.HookType.Contains("personseeks") ||
                    objective.HookType.Contains("insane") ||
                    objective.HookType.Contains("dyingman") ||
                    objective.HookType.Contains("mysterioustalker") ||
                    objective.HookType.Contains("deathcreature"))
                {
                    if (objective.Hook is Architect hookArchitect && (!hookArchitect.IsAlive || hookArchitect.Bound))
                    {
                        return (true, Loc.En("quest.an_important_character_is_lost_to", ("hookArchitect", hookArchitect.Name)));
                    }
                }

                // Task-based obsolescence
                if (objective.ActualTask == "free x from bondage")
                {
                    if (objective.InflictUponEntityX is Architect a)
                    {
                        if (!a.Bound && !Game1.LoadedArchitects.Contains(a))
                        {
                            return (true, Loc.En("quest.has_been_freed_by_other_means", ("a", a.Name)));
                        }
                        if (!a.IsAlive)
                        {
                            return (true, Loc.En("quest.is_dead", ("a", a.Name)));
                        }
                    }
                }
                else if (objective.ActualTask == "deliver y to x")
                {
                    if (objective.InflictUponEntityX is Architect a && !a.IsAlive)
                    {
                        return (true, Loc.En("quest.delivery_target_is_dead", ("a", a.Name)));
                    }
                }
                else if (objective.ActualTask == "capture x")
                {
                    if (objective.InflictUponEntityX is Architect a && !a.IsAlive)
                    {
                        return (true, Loc.En("quest.surrender_target_is_dead", ("a", a.Name)));
                    }
                }
                else if (objective.ActualTask == "prevent plan x from succeeding")
                {
                    if (objective.InflictUponEntityX is Plan p && p.Complete)
                    {
                        return (true, Loc.En("quest.plan_has_already_completed", ("p", p.Name)));
                    }
                }
                else if (objective.ActualTask == "eliminate all life from x")
                {
                    if (objective.InflictUponEntityX is Location L && (L.Districts.All(d => !d.IsLoaded) && L.TruePopulation() == 0) )
                    {
                        return (true, Loc.En("quest.location_has_been_erased_of_life", ("L", L.Name)));
                    }
                }
                else if (objective.ActualTask == "intercept x and kill them")
                {
                    if (objective.InflictUponEntityX is Architect a && a.IsAlive == false && !Game1.LoadedArchitects.Contains(a))
                    {
                        return (true, Loc.En("quest.was_killed_by_other_means", ("a", a.Name)));
                    }
                }
            }

            return (false, Loc.En("quest.quest_is_still_completable"));
        }

    }

    [Serializable]
    public class Objective : Entity
    {
        public Quest ParentQuest;

        public bool IsActiveObjective = false;

        public Location ObjectiveLocation; //where you encounter the hook
        public string HookType; // what is the hook
        public Entity Hook;
        public TextStorage SightMessage; //message sent by hook. when you encounter it
        public string RequiredInteraction;
        public TextStorage PointerMessage; //message sent by hook. when you interact with it
        public string PointerIntrigue; //message sent by hook. when you interact with it

        public string ActualTask; //the ID of the task you must complete
        public Entity InflictUponEntityX; //what you need to do the task to
        public Entity InflictUponEntityY; //other task entity

        public bool IsLastQuest; //is this the last quest? If no, then we have a next objective
        public Objective NextObjective; //created at the place. uses related thigns?

        public Entity AppearingEntity; //this entity appears once the quest is complete
        public bool AppearsOnEdgeIfTrue;
        public string RequiredInteractionForLast;
        public TextStorage FinalMessage;
        public string FinalIntrigue;

        public bool MarkedAsComplete = false;

        public Objective(Quest parentQuest, string hookType, Entity hook, TextStorage sightMessage, string requiredInteraction, TextStorage pointerMessage, string pointerIntrigue, string actualTask, Entity inflictUponEntityX, Entity inflictUponEntityY, bool isLastQuest, Objective nextObjectve, Location objectiveLocation, Entity appearingEntity, bool appearsOnEdgeIfTrue, string requiredInteractionForLast, TextStorage finalMessage)
        {
            HookType = hookType;
            Hook = hook;
            SightMessage = sightMessage;
            RequiredInteraction = requiredInteraction;
            PointerMessage = pointerMessage;
            PointerIntrigue = pointerIntrigue;
            ActualTask = actualTask;
            InflictUponEntityX = inflictUponEntityX;
            InflictUponEntityY = inflictUponEntityY;
            IsLastQuest = isLastQuest;
            NextObjective = nextObjectve;
            ObjectiveLocation = objectiveLocation;
            AppearingEntity = appearingEntity;
            AppearsOnEdgeIfTrue = appearsOnEdgeIfTrue;
            RequiredInteractionForLast = requiredInteractionForLast;
            FinalMessage = finalMessage;
            ParentQuest = parentQuest;

            ObjectiveLocation.Objectives.Add(this);
        }



        public bool Completed(Architect Completee)
        {
            if (ActualTask == "free x from bondage")
            {
                // 1: X is an architect, test if X.Bound is false.
                if (InflictUponEntityX is Architect architect && !architect.Bound && architect.Block == Completee.Block && architect.Room == Completee.Room)
                {
                    return true;
                }
            }
            else if (ActualTask == "eliminate all life from x")
            {
                if (InflictUponEntityX is Location location)
                {
                    // If no districts are loaded, rely on the true population
                    if (!location.Districts.Any(d => d.IsLoaded))
                    {
                        if (location.TruePopulation() == 0)
                        {
                            return true;
                        }
                    }
                    else
                    {
                        // Check if TruePopulation is 0
                        bool onlyPartyOrDeadArchitectsLoaded = !Game1.LoadedArchitects
                            .Any(a => !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a) && a.IsAlive);

                        if (location.TruePopulation() == 0 && onlyPartyOrDeadArchitectsLoaded)
                        {
                            return true;
                        }
                    }

                }
            }

            else if (ActualTask == "deliver y to x")
            {
                // 3: X is an architect, check if they have object Y in clothing, inventory, or hands.
                if (InflictUponEntityX is Architect targetArchitect && InflictUponEntityY is Object targetObject && targetArchitect.Block == Completee.Block && targetArchitect.Room == Completee.Room)
                {
                    if (targetArchitect.Clothing.Contains(targetObject) ||
                        targetArchitect.Inventory.Contains(targetObject) ||
                        targetArchitect.MainHeldObject == targetObject ||
                        targetArchitect.OffHeldObject == targetObject)
                    {
                        return true;
                    }
                }
            }
            else if (ActualTask == "reactivate x")
            {
                // 4: Check if X.ConsoleOn is true.
                if (InflictUponEntityX is Object console && console.ConsoleOn && console.LastToggler == Completee)
                {
                    return true;
                }
            }
            else if (ActualTask == "steal x")
            {
                // 5: If Completee has the object X using the inventory conditions in 3.
                if (InflictUponEntityX is Object stolenObject &&
                    (Completee.Clothing.Contains(stolenObject) ||
                     Completee.Inventory.Contains(stolenObject) ||
                     Completee.MainHeldObject == stolenObject ||
                     Completee.OffHeldObject == stolenObject))
                {
                    return true;
                }
            }
            else if (ActualTask == "intercept x and kill them")
            {
                // 6: If X.IsAlive is false.
                if (InflictUponEntityX is Architect targetArchitect && !targetArchitect.IsAlive && targetArchitect.Block == Completee.Block && targetArchitect.Room == Completee.Room)
                {
                    return true;
                }
            }
            else if (ActualTask == "capture x")
            {
                // 7: If X.ArchitectsWhoISurrenderedTo has at least one member.
                if ((InflictUponEntityX is Architect surrenderingArchitect && (surrenderingArchitect.ArchitectsWhoISurrenderedTo.Count > 0 || surrenderingArchitect.Bound)) && surrenderingArchitect.Block == Completee.Block && surrenderingArchitect.Room == Completee.Room)
                {
                    return true;
                }
            }
            else if (ActualTask == "deactivate x")
            {
                // 8: If X.ConsoleOn is false.
                if (InflictUponEntityX is Object console && !console.ConsoleOn && console.LastToggler == Completee)
                {
                    return true;
                }
            }
            else if (ActualTask == "prevent plan x from succeeding")
            {
                // 9: Use Plan.Foiled for now.
                if (InflictUponEntityX is Plan targetedPlan && targetedPlan.Foiled().Item1)
                {
                    return true;
                }
            }

            return false; // If none of the conditions are met, return false.
        }
    }
}
