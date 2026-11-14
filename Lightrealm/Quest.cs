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
        public EntityList<Objective> Objectives = new EntityList<Objective>();
        public static Dictionary<string, int> QuestFailureReasons = new Dictionary<string, int>();


        public Block LocationOfFragmentReward;
        public Object FragmentReward;


        public static HashSet<string> specialRaces = new HashSet<string>
                    {
                        "shade", "shadeheart", "isofractal", "icosidodecahedron", "photonexus", "hypernexus"
                    };

        public bool Failed = false;

        /// <summary>Picks an artifact for a fetch/steal quest. Letters are numerous and usually easy to get, so they're
        /// chosen only now and then when anything else is available.</summary>
        static Object PickQuestArtifact(List<Object> pool)
        {
            var rnd = Game1.GameWorld.rnd;
            var nonLetters = pool.Where(o => o.LetterContent == null).ToList();
            if (nonLetters.Count > 0 && (nonLetters.Count == pool.Count || rnd.Next(100) >= 12))
                return nonLetters[rnd.Next(nonLetters.Count)];
            return pool[rnd.Next(pool.Count)];
        }


        public Quest(World w)
        {
            int ObjectiveCount = 2;

            Location previousPointedLocation = null;

            long ticksPerYear = 290_304_000L;
            long min = ticksPerYear * 5;  // 1,451,520,000
            long max = ticksPerYear * 10; // 2,903,040,000


            //this ensures that quests that end NOT due to plans are just as prevalent as quests that DO end due to plan execution. Just make more quests.

            Dictionary<string, List<string>> TaskOptions = new()
{
    { "findnoteplan", new List<string> { "prevent plan x from succeeding", "deactivate x", "intercept x and kill them" } },
    { "findnotenormal", new List<string> { "free x from bondage", "deliver y to x", "reactivate x", "steal x", "intercept x and kill them" } },
    { "personseeksprotectionkillbad", new List<string> { "intercept x and kill them", "capture x", "steal x" } },
    { "personseekshelplostsomeone", new List<string> { "free x from bondage", "deliver y to x", "reactivate x" } },
    { "livingobject", new List<string> { "steal x", "intercept x and kill them", "eliminate all life from x", "deliver y to x", "deactivate x", "reactivate x" } },
    { "dyingmanlastwords", new List<string> { "intercept x and kill them", "steal x", "capture x", "eliminate all life from x", "prevent plan x from succeeding", "deliver y to x", "reactivate x" } },
    { "insaneseemingguy", new List<string> { "intercept x and kill them", "steal x", "capture x", "eliminate all life from x", "prevent plan x from succeeding", "deliver y to x", "reactivate x" } },
    { "warreportstakeoutcamp", new List<string> { "eliminate all life from x", "prevent plan x from succeeding", "intercept x and kill them" } },
    { "warreportssaveofficer", new List<string> { "free x from bondage", "deliver y to x", "reactivate x" } },
    { "warreportsstopplan", new List<string> { "prevent plan x from succeeding", "deactivate x", "intercept x and kill them" } },
    { "deadperson", new List<string> { "prevent plan x from succeeding", "intercept x and kill them", "steal x" } },
    { "otherworldlyvoices", new List<string> { "intercept x and kill them", "steal x", "capture x", "eliminate all life from x", "prevent plan x from succeeding", "free x from bondage", "deliver y to x", "reactivate x" } },
    { "deathcreature", new List<string> { "eliminate all life from x", "intercept x and kill them", "deactivate x" } },
    { "constructscapturesomeone", new List<string> { "capture x", "deactivate x", "steal x" } },
    { "powervisits", new List<string> { "deliver y to x", "reactivate x", "capture x" } },
    { "mysterioustalker", new List<string> { "prevent plan x from succeeding", "deliver y to x", "steal x" } },
    { "mysteriousskyprojectilefalls", new List<string> { "reactivate x", "steal x", "deactivate x" } }
};



            int FailedQuestPoints = 0;

            for (int i = 0; i < ObjectiveCount; i++)
            {
                EntityList<Location> ObjectiveLocations = new EntityList<Location>(
                    Game1.GameWorld.AllLocations
                    .Where(l => Game1.GameWorld.SettlementTypes.Contains(l.Type))
                    .ToList()
                );

                // What this attempt did to a real character, so it can be taken back if the attempt fails.
                Architect killedForHook = null, madeDyingForHook = null;
                Event deathForHook = null;

                void FailIteration(string reason)
                {
                    i--;
                    FailedQuestPoints++;
                    UndoHookHistory(killedForHook, madeDyingForHook, deathForHook);


                    if((Game1.GameWorld.Cycle / 290304000) > 180)
                    // Track the reason for failure
                    if (QuestFailureReasons.ContainsKey(reason))
                        QuestFailureReasons[reason]++;
                    else
                        QuestFailureReasons[reason] = 1;

                    foreach (Object o in Game1.GameWorld.QuestConsoles)
                    {
                        if (o.QuestConsoleUsedFor == this)
                            o.QuestConsoleUsedFor = null;
                    }
                }

                if (FailedQuestPoints >= 10)
                {
                    Failed = true;
                    UndoPartialQuest();
                    return;
                }

                Location ObjectiveLocation;

                if (i == 0)
                {
                    EntityList<Location> PsbLoc = new EntityList<Location>(
    Game1.GameWorld.AllLocations
        .Where(l => Game1.GameWorld.SettlementTypes.Contains(l.Type) && l.TruePopulation() > 0)
        .ToList()
);

                    if (PsbLoc.Count == 0)
                        continue; // Safety check, restart loop iteration if no valid locations exist

                    ObjectiveLocation = PsbLoc[Game1.GameWorld.rnd.Next(PsbLoc.Count)];
                }
                else
                {
                    // For subsequent objectives, use the previous objective's pointed location
                    ObjectiveLocation = previousPointedLocation;
                }



                // If the hook is a living being (Architect) at a location
                List<Architect> validArchitects = ObjectiveLocation.Districts
                    .SelectMany(d => d.DistrictArchitects)
                    .Where(a => a.IsValidQuestTarget())
                    .ToList();




                List<string> HookTypes = new()
                {
                    "findnoteplan", "findnotenormal", "personseeksprotectionkillbad", "personseekshelplostsomeone", "livingobject",
                    "dyingmanlastwords", "insaneseemingguy", "warreportstakeoutcamp", "warreportssaveofficer", "warreportsstopplan",
                    "deadperson", "otherworldlyvoices"
                };

                if (i == 0)
                {
                    HookTypes.AddRange(new List<string>
                    {
                        "deathcreature", "constructscapturesomeone", "powervisits",
                        "blightcultist", "mysterioustalker", "mysteriousskyprojectilefalls"
                    });
                }

                List<(string PointerMessage, string TriggerType, string TriggerMessage, string ID)> PossibleTasks = new List<(string PointerMessage, string TriggerType, string TriggerMessage, string ID)>();



                HashSet<string> architectRequiredHooks = new()
{
    "dyingmanlastwords", "insaneseemingguy", "deadperson", "mysterioustalker", "personseeksprotectionkillbad", "personseekshelplostsomeone"
};
                // Remove those types if no valid architects exist
                if (validArchitects.Count == 0)
                {
                    HookTypes = HookTypes.Where(h => !architectRequiredHooks.Contains(h)).ToList();
                }

                // Pick a hook type randomly from filtered list
                if (HookTypes.Count == 0)
                {
                    FailIteration("There weren't any valid hook types."); // No suitable hooks left
                    continue;
                }



                string HookType = HookTypes[Game1.GameWorld.rnd.Next(HookTypes.Count)];


                if(HookType == "deadperson" && Game1.GameWorld.rnd.Next(2) == 1)
                {
                    HookType = HookTypes[Game1.GameWorld.rnd.Next(HookTypes.Count)]; //this basically makes it less common ig?
                }

                Entity Hook = null; // Determine if the hook is an object or an architect

                if (HookType.Contains("findnote") || HookType == "warreportsstopplan")
                {
                    // Notes should be scrolls or books
                    string objectType = "scroll";

                    // Pick a random material from valid categories
                    EntityList<Material> materialList = Game1.GameWorld.Sheets;
                    if (materialList.Count == 0) materialList = Game1.GameWorld.Cloths; // Fallback

                    Material material = materialList[Game1.GameWorld.rnd.Next(materialList.Count)];

                    Hook = new Object(null, objectType, new EntityList<Material>() { material }, null);
                }
                else if (HookType.Contains("warreport"))
                {
                    if (Game1.GameWorld.rnd.Next(2) == 0 || validArchitects.Count == 0) // 50% chance for a scroll
                    {
                        // Select a meaningful object type for war reports
                        string objectType = "scroll";

                        // Pick a random material from valid categories
                        EntityList<Material> materialList = Game1.GameWorld.Sheets;
                        if (materialList.Count == 0) materialList = Game1.GameWorld.Cloths; // Fallback

                        Material material = materialList[Game1.GameWorld.rnd.Next(materialList.Count)];

                        Hook = new Object(null, objectType, new EntityList<Material>() { material }, null);
                    }
                    else
                    {
                        Hook = validArchitects[Game1.GameWorld.rnd.Next(validArchitects.Count)];
                    }


                    if(Hook == null)
                    {
                        FailIteration("Couldn't find a war report hook."); continue;
                    }
                }
                else if (HookType.Contains("personseeks") || HookType.Contains("insane") || HookType.Contains("dyingman") || HookType.Contains("mysterioustalker") || HookType.Contains("deadperson"))
                {
                    if (validArchitects.Count > 0)
                    {
                        Hook = validArchitects[Game1.GameWorld.rnd.Next(validArchitects.Count)];
                        int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
                        int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);

                        string Date = "(" + Month + "/" + Year + ")";

                        if (HookType.Contains("dyingman"))
                        {
                            if (!((Architect)Hook).TerminalTalk) madeDyingForHook = (Architect)Hook;
                            ((Architect)Hook).TerminalTalk = true;
                        }
                        else if (HookType.Contains("deadperson"))
                        {
                            if (((Architect)Hook).IsAlive) killedForHook = (Architect)Hook;
                            ((Architect)Hook).IsAlive = false;

                            deathForHook = new Event(Date + " " + Hook.Name + " died under mysterious circumstances.", ObjectiveLocation.Region, new EntityList<Entity>() { Hook });
                            Game1.GameWorld.HistoricalEvents.Add(deathForHook);
                        }
                    }
                    else
                    {
                        FailIteration("Couldn't find a random architect for a general hook type."); continue;
                    }

                }
                else if (HookType == "deathcreature")
                {
                    Hook = new Architect("", Game1.Sexes[Game1.GameWorld.rnd.Next(Game1.Sexes.Count())], Game1.GameWorld.GetRace("shade"), 0, "cluster", new EntityList<Object>(), null, null, null, null, 4, true);

                    (Hook as Architect).OppositionTags.Clear();

                    string Name = "";

                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        Name = Game1.GameWorld.GenerateUniqueName(String.Concat("1S", Game1.GameWorld.rnd.Next(2, 10), "s"), Hook, Game1.GameWorld.rnd);
                    }
                    else
                    {
                        Name = Game1.GameWorld.GenerateUniqueName(String.Concat("1S", Game1.GameWorld.rnd.Next(2, 5), "s 1S", Game1.GameWorld.rnd.Next(2, 5), "s"), Hook, Game1.GameWorld.rnd);
                    }

                }
                else if (HookType == "constructscapturesomeone")
                {
                    Hook = new Architect("", Game1.Sexes[Game1.GameWorld.rnd.Next(Game1.Sexes.Count())], Game1.GameWorld.ConstructRaces[Game1.GameWorld.rnd.Next(Game1.GameWorld.ConstructRaces.Count)], 0, "sentry", new EntityList<Object>(), null, null, null, null, 4, true);

                    string Name = "";

                    (Hook as Architect).OppositionTags.Clear();

                    if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                    {
                        Name = Game1.GameWorld.GenerateUniqueName(String.Concat("1S", Game1.GameWorld.rnd.Next(2, 10), "s"), Hook, Game1.GameWorld.rnd);
                    }
                    else
                    {
                        Name = Game1.GameWorld.GenerateUniqueName(String.Concat("1S", Game1.GameWorld.rnd.Next(2, 5), "s 1S", Game1.GameWorld.rnd.Next(2, 5), "s"), Hook, Game1.GameWorld.rnd);
                    }

                    Hook.Name = Name;
                }
                else if (HookType == "livingobject" || HookType == "otherworldlyvoices" || HookType == "mysteriousskyprojectilefalls")
                {
                    // Select an artifact-like object
                    string[] artifactObjects = { "orb", "fragment", "gem" };
                    string selectedObject = artifactObjects[Game1.GameWorld.rnd.Next(artifactObjects.Length)];

                    // Choose relevant material based on object type
                    EntityList<Material> materialList = Game1.GameWorld.Stones;
                    if (selectedObject == "orb") materialList = Game1.GameWorld.Gemstones;
                    else if (selectedObject == "gem") materialList = Game1.GameWorld.Gemstones;

                    Material selectedMaterial = materialList[Game1.GameWorld.rnd.Next(materialList.Count)];

                    Hook = new Object(null, selectedObject, new EntityList<Material>() { selectedMaterial }, null);
                }
                else
                {
                    // Default fallback case (if no HookType match was found)
                    string[] fallbackObjects = { "fragment", "orb", "gem" };
                    string selectedObject = fallbackObjects[Game1.GameWorld.rnd.Next(fallbackObjects.Length)];

                    // Choose relevant material based on object type
                    EntityList<Material> materialList = Game1.GameWorld.Stones;
                    if (selectedObject == "orb") materialList = Game1.GameWorld.Gemstones;
                    else if (selectedObject == "gem") materialList = Game1.GameWorld.Gemstones;

                    Material selectedMaterial = materialList[Game1.GameWorld.rnd.Next(materialList.Count)];

                    Hook = new Object(null, selectedObject, new EntityList<Material>() { selectedMaterial }, null);
                }


                string SightMessage = "";
                string RequiredAction = "";

                // Random selection function
                string GetRandomMessage(params string[] messages)
                {
                    return messages[Game1.GameWorld.rnd.Next(messages.Length)];
                }

                string hookName = "";

                if (Hook is Architect A)
                {
                    hookName = "the " + A.Profession;
                }
                else if (Hook is Object O)
                {
                    O.UpdateNames(true, null, true);
                    hookName = "the " + Hook.ReferredToNames.FirstOrDefault() ?? "???";
                }

                if (Hook is Architect C && C.IsAlive == false)
                    hookName += "'s corpse";

                // Determine the HookCategory
                string HookCategory = "";

                if (Hook is Architect architect)
                {
                    HookCategory = architect.IsAlive == false ? "DeadPerson" : "LivingPerson";
                }
                else if (Hook is Object obj)
                {
                    HookCategory = obj.Type switch
                    {
                        "scroll" or "sheet" or "book" => "ReadableObject",
                        _ => "OtherObject"
                    };
                }


                // Determine the sight message based on the hook type
                switch (HookCategory)
                {
                    case "LivingPerson":
                        SightMessage = GetRandomMessage(
                            $"{Game1.Capitalize(hookName)}'s flames seem to be burning too quickly, as if they are unnaturally unfocused.",
                            $"There's something off about {hookName}'s stance, as if they are waiting for something.",
                            $"{Game1.Capitalize(hookName)} makes eye contact for just a moment before looking away."
                        );
                        RequiredAction = Game1.GameWorld.HumanoidRaces.Contains((Hook as Architect).Race) ? "offerassistance" : "examine";
                        (Hook as Architect).HookSupposedToBeAlive = true;
                        break;

                    case "DeadPerson":
                        SightMessage = GetRandomMessage(
                            $"{Game1.Capitalize(hookName)}'s body lies motionless, their eyes vacant and unseeing.",
                            $"{Game1.Capitalize(hookName)} is unnaturally still, their form frozen in an eerie silence.",
                            $"A chill settles over you as you realize {hookName} is no longer burning."
                        );
                        RequiredAction = "examine";
                        break;

                    case "ReadableObject":
                        SightMessage = GetRandomMessage(
                            $"{Game1.Capitalize(hookName)} is positioned deliberately, as if meant to be found.",
                            $"Faint traces of ink remain on {hookName}, its contents obscured.",
                            $"A slight indentation on {hookName} suggests it was in someone's posession not long ago."
                        );
                        RequiredAction = "read";
                        break;

                    case "OtherObject":
                        SightMessage = GetRandomMessage(
                            $"{Game1.Capitalize(hookName)} sits untouched, its presence oddly conspicuous.",
                            $"A faint shimmer clings to {hookName}, catching the light just so.",
                            $"Something about {hookName}'s placement feels intentional."
                        );
                        RequiredAction = "examine";
                        break;

                    default:
                        SightMessage = GetRandomMessage(
                            $"{Game1.Capitalize(hookName)} stands out among the surroundings, though you can't say why.",
                            $"The presence of {hookName} sticks out unnaturally, demanding examination.",
                            $"{Game1.Capitalize(hookName)} rests in an unassuming spot, yet you feel drawn to look closer."
                        );
                        RequiredAction = "examine";
                        break;
                }

                TextStorage ActualSightMessage = new TextStorage(SightMessage, Color.Magenta, new EntityList<Entity>() { Hook });

                List<string> availableTasks = TaskOptions.ContainsKey(HookType)
                    ? TaskOptions[HookType]
                        .Where(task => !Objectives.Any(o => o.ActualTask == task))
                        .ToList()
                    : new List<string>();




                if (i != 0 && Objectives[0].ActualTask == "deactivate x")
                {
                    availableTasks.Remove("reactivate x");
                }
                else if (i != 0 && Objectives[0].ActualTask == "reactivate x")
                {
                    availableTasks.Remove("deactivate x");
                }


                if (availableTasks.Count == 0)
                {
                    FailIteration("There were no available Task Options left."); continue;
                }

                string SelectedTask = availableTasks[Game1.GameWorld.rnd.Next(availableTasks.Count)];



                Entity InflictUponEntityX = null;
                Entity InflictUponEntityY = null;

                switch (SelectedTask)
                {
                    case "prevent plan x from succeeding":
                        var allPlans = Game1.GameWorld.AllFactions
                                            .Where(f => f.CurrentPlan != null)
                                            .Select(f => f.CurrentPlan)
                                            .ToList();

                        if (allPlans.Count == 0)
                        {
                            FailIteration("No plans existed to attack."); continue;
                        } // Failure: No valid plans
                        InflictUponEntityX = allPlans[Game1.GameWorld.rnd.Next(allPlans.Count)];
                        break;

                    case "free x from bondage":
                        var boundArchitects = Game1.GameWorld.AllHistoricalArchitects.Where(a => a.Bound && a.IsValidQuestTarget()).ToList();
                        if (boundArchitects.Count == 0)
                        {
                            FailIteration("There was no one to free from bondagee."); continue;
                        } // Failure: No bound architects
                        InflictUponEntityX = boundArchitects[Game1.GameWorld.rnd.Next(boundArchitects.Count)];
                        break;

                    case "eliminate all life from x":
                        var smallPopLocations = Game1.GameWorld.AllLocations
                            .Where(l => l.TruePopulation() <= 8 && l.TruePopulation() >= 1
                                        && l.Type != "stronghold"
                                        && l.Type != "monument"
                                        && l.Type != "fortress"
                                        && l.Type != "sanctum" && l.AllStructures.Count == 0)
                            .ToList();
                        if (smallPopLocations.Count == 0)
                        {
                            FailIteration("There were no locations to eliminate all life from."); continue;
                        } // Failure: No valid locations
                        InflictUponEntityX = smallPopLocations[Game1.GameWorld.rnd.Next(smallPopLocations.Count)];
                        break;


                    case "deliver y to x":
                        var allArtifacts = Game1.GameWorld.AllArtifacts.Where(a => a.Imbuements.Count < 2 && a.IsValidQuestTarget() && a.Weight < 7001).ToList();
                        if (allArtifacts.Count == 0)
                        {
                            FailIteration("There were no artifacts to deliver to anyone."); continue;
                        } // Failure: No valid artifacts
                        InflictUponEntityY = PickQuestArtifact(allArtifacts);

                        var deliveryTarget = Game1.GameWorld.AllHistoricalArchitects
                            .Where(a => a.HomeLocation != null && a.Location != null && a.Location == a.HomeLocation && !Game1.MenacingStructures.Contains(a.Location.Type) && a.IsValidQuestTarget())
                            .ToList();
                        if (deliveryTarget.Count == 0)
                        {
                            FailIteration("There were no people to deliver artifacts to."); continue;
                        } // Failure: No valid delivery targets
                        InflictUponEntityX = deliveryTarget[Game1.GameWorld.rnd.Next(deliveryTarget.Count)];
                        break;

                    case "reactivate x":
                        var inactiveConsoles = Game1.GameWorld.QuestConsoles.Where(c => !c.ConsoleOn && c.QuestConsoleUsedFor == null).ToList();
                        if (inactiveConsoles.Count == 0)
                        {
                            FailIteration("There were no consoles to reactivate."); continue;
                        } // Failure: No inactive consoles
                        InflictUponEntityX = inactiveConsoles[Game1.GameWorld.rnd.Next(inactiveConsoles.Count)];

                        // Move console from usable to unusable
                        (InflictUponEntityX as Object).QuestConsoleUsedFor = this;
                        break;

                    case "steal x":
                        var stealableArtifacts = Game1.GameWorld.AllArtifacts.Where(o => o.Type != "console" && !Game1.GameWorld.AllLegendarySpells.Contains(o.SpecialKnowledge)).ToList();
                        if (stealableArtifacts.Count == 0)
                        {
                            FailIteration("There were no artifacts to steal."); continue;
                        } // Failure: No valid artifacts
                        InflictUponEntityX = PickQuestArtifact(stealableArtifacts);
                        break;

                    case "intercept x and kill them":
                    case "capture x":
                        var interceptTargets = Game1.GameWorld.AllHistoricalArchitects.Where(a => a.Level >= 2 && a.Level <= 6 && a.IsValidQuestTarget()).ToList();
                        if (interceptTargets.Count == 0)
                        {
                            FailIteration("There were no decent targets to intercept or capture."); continue;
                        } // Failure: No valid targets
                        InflictUponEntityX = interceptTargets[Game1.GameWorld.rnd.Next(interceptTargets.Count)];
                        break;

                    case "deactivate x":
                        var activeConsoles = Game1.GameWorld.QuestConsoles.Where(c => c.ConsoleOn && c.QuestConsoleUsedFor == null).ToList();
                        if (activeConsoles.Count == 0)
                        {
                            FailIteration("There were no consoles to deactivate."); continue;
                        } // Failure: No active consoles
                        InflictUponEntityX = activeConsoles[Game1.GameWorld.rnd.Next(activeConsoles.Count)];

                        // Move console from usable to unusable
                        (InflictUponEntityX as Object).QuestConsoleUsedFor = this;
                        break;

                    default:
                        FailIteration("Invalid task type!"); continue;
                }

                string PointerMessageString = "";
                EntityList<Entity> PointerMessageEntities = new EntityList<Entity>();
                string PointerIntrigue = "";
                var objectiveDescriptions = new Dictionary<string, string>
                {
                    { "GI", "gathering intelligence" },
                    { "ESP", "espionage" },
                    { "CI", "kidnapping" },
                    { "SVT", "stealing" },
                    { "RB", "razing" },
                    { "GT", "stealing" }
                };

                // Generate the pointer message and intrigue based on the task
                if (Hook != null)
                {

                    string xName = !string.IsNullOrEmpty(InflictUponEntityX?.Name)
                        ? InflictUponEntityX.Name
                        : InflictUponEntityX?.ReferredToNames.FirstOrDefault() ?? "???";

                    string yName = !string.IsNullOrEmpty(InflictUponEntityY?.Name)
                        ? InflictUponEntityY.Name
                        : InflictUponEntityY?.ReferredToNames.FirstOrDefault() ?? "???";


                    switch (SelectedTask)
                    {
                        case "prevent plan x from succeeding":
                            string planObjective = objectiveDescriptions.ContainsKey((InflictUponEntityX as Plan).ObjectiveTypes[0])
    ? objectiveDescriptions[(InflictUponEntityX as Plan).ObjectiveTypes[0]]
    : "Unknown Objective";

                            PointerMessageString = $"{Game1.Capitalize(hookName)} spills an unnatural operation {xName} at {(InflictUponEntityX as Plan).PlanLocation.Name}. Details are slim, but it targets " + Game1.FormatAndList((InflictUponEntityX as Plan).ObjectiveEntities[0].Select(e => e.Name).ToList()) + " with " + planObjective + ".";
                            PointerMessageEntities.Add(Hook); 
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerMessageEntities.Add((InflictUponEntityX as Plan).PlanLocation);
                            PointerMessageEntities.AddRange((InflictUponEntityX as Plan).ObjectiveEntities[0]);

                            PointerIntrigue = $"{Game1.Capitalize(hookName)} advised you to stop {xName} at {(InflictUponEntityX as Plan).PlanLocation.Name}, which targets " + Game1.FormatAndList((InflictUponEntityX as Plan).ObjectiveEntities[0].Select(e => e.Name).ToList()) + " with " + (InflictUponEntityX as Plan).ObjectiveTypes[0] + ".";
                            break;

                        case "free x from bondage":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} implies desperate pleas about {xName}, whose fate is sealed unless someone frees them.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} urged you to free {xName}.";
                            break;

                        case "eliminate all life from x":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} confirms the existential threat of {xName}. The only path forward is erasure of all life.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} requested you eliminate all life from {xName}.";
                            break;

                        case "deliver y to x":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} details {yName} must reach {xName} before it's too late.";
                            PointerMessageEntities.Add(Hook); 
                            PointerMessageEntities.Add(InflictUponEntityY);

                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} requested you deliver {yName} to {xName}.";
                            break;

                        case "reactivate x":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} details {xName}, an ancient device left deactivated. It must be restarted.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);

                            PointerIntrigue = $"{Game1.Capitalize(hookName)} advised you to reactivate {xName}.";
                            break;

                        case "steal x":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} details {xName} as an item of great interest. It must be retrieved, by any means.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} instructed you to steal {xName}.";
                            break;

                        case "intercept x and kill them":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} confirms the repeated failures to remove {xName}. A final strike is needed.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} requested you kill {xName}.";
                            break;

                        case "capture x":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} warns that {xName} is slipping away. Their capture or surrender is the only option.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} requested you capture {xName}.";
                            break;

                        case "deactivate x":
                            PointerMessageString = $"{Game1.Capitalize(hookName)} warns that a device named {xName} is wreaking havoc. It must be shut down.";
                            PointerMessageEntities.Add(Hook);
                            PointerMessageEntities.Add(InflictUponEntityX);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} instructed you to deactivate {xName}.";
                            break;

                        default:
                            PointerMessageString = $"{Game1.Capitalize(hookName)} hints at an unfolding event, but no clear direction is given.";
                            PointerMessageEntities.Add(Hook);
                            PointerIntrigue = $"{Game1.Capitalize(hookName)} left you uncertain.";
                            break;
                    }
                }

                Entity AppearingEntity = null;
                bool AppearsOnEdgeIfTrue = false;
                string RequiredInteractionForLast = null;

                string FinalMessageString = null;
                EntityList<Entity> FinalMessageEntities = new EntityList<Entity>();


                bool IsLastQuest = (i == ObjectiveCount - 1);

                // Select a random settlement-type location
                EntityList<Location> PossibleLocations = new EntityList<Location>(
     Game1.GameWorld.AllLocations
     .Where(l => Game1.GameWorld.SettlementTypes.Contains(l.Type) && l.TruePopulation() > 0)
     .ToList()
 );

                if (PossibleLocations.Count == 0)
                {
                    FailIteration("No possible locations!"); continue;
                }

                Location ObjectiveNextLocation = PossibleLocations[Game1.GameWorld.rnd.Next(PossibleLocations.Count)];

                if (SelectedTask == "prevent plan x from succeeding")
                {
                    // Select a random architect who is NOT part of Calamity
                    List<Architect> vldForFacton = Game1.GameWorld.AllHistoricalArchitects
                        .Where(a => a.IsValidQuestTarget())
                        .ToList();

                    if (vldForFacton.Count == 0)
                    {
                        FailIteration("There were no architects valid to appear on the edge to congratulate you."); continue;
                    }

                    AppearingEntity = vldForFacton[Game1.GameWorld.rnd.Next(vldForFacton.Count)]; // The architect who arrives
                    AppearsOnEdgeIfTrue = true; // They appear at the **edge** of the district
                    RequiredInteractionForLast = "approach"; // Player must **approach** them

                    // Choose between two final messages: gratitude or a warning
                    if (Game1.GameWorld.rnd.Next(2) == 0) // 50% chance for each
                    {
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} approaches you. \"You've done what I could not. Seek out {ObjectiveNextLocation.Name}.\"";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);

                    }
                    else
                    {
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} eyes you warily. \"Your interference is, intriguing. We can assist further, but you must head to {ObjectiveNextLocation.Name}.\"";
                    }
                }
                else if (SelectedTask == "free x from bondage")
                {
                    // Ensure the target is a valid bound Architect
                    if (InflictUponEntityX == null || !(InflictUponEntityX is Architect freedPerson) || !(freedPerson.IsValidQuestTarget()))
                    {
                        FailIteration("The target to free was not a valid quest target."); continue;
                    }

                    // The freed person is always the appearing entity
                    AppearingEntity = freedPerson;
                    AppearsOnEdgeIfTrue = false; // They appear right near the player
                    RequiredInteractionForLast = "approach"; // Player must speak to them

                    // Choose between two final messages: gratitude or hostility
                    if (true) // 50% chance for each
                    {
                        // Common Outcome: Freed person expresses gratitude and points to a location
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} exhales deeply, rubbing their wrists. \"I'm free... I, I can't thank you enough. I cannot help much, but head to {ObjectiveNextLocation.Name}, the remnant can assist you better there.\"";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }
                else if (SelectedTask == "eliminate all life from x")
                {
                    AppearsOnEdgeIfTrue = true; // Always appears at the edge

                    if (Game1.GameWorld.rnd.Next(2) == 0) // 50% chance for a person or object remnant
                    {
                        // Common Outcome: A specific person arrives
                        List<Architect> vldForFacton = Game1.GameWorld.AllHistoricalArchitects
                            .Where(a => a.IsValidQuestTarget())
                            .ToList();

                        if (vldForFacton.Count == 0)
                        {
                            FailIteration("Could not find an architect to congratulate you for eliminating all life."); continue;
                        }

                        AppearingEntity = vldForFacton[Game1.GameWorld.rnd.Next(vldForFacton.Count)];
                        RequiredInteractionForLast = "approach"; // Player must speak to them

                        // Final message: Person hints at next location
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} steps cautiously into the ruins. \"You have done well. Seek out my nuance at {ObjectiveNextLocation.Name}.\""; 
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        // Uncommon Outcome: A magical object appears in the ruins
                        AppearingEntity = Game1.GameWorld.MagicalSuperLoot(Game1.GameWorld.rnd.Next(1, 5));
                        RequiredInteractionForLast = "pickup"; // Player must pick it up

                        // Final message: Object reveals something in the silence
                        FinalMessageString = $"Only in the quiet can you hear it-the hum, the whisper of {AppearingEntity.ReferredToNames[0]}. It whispers of {ObjectiveNextLocation.Name}...";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }
                else if (SelectedTask == "deliver y to x")
                {
                    if (InflictUponEntityX == null || InflictUponEntityY == null)
                    {
                        FailIteration("The entities you were supposed to deliver with were null."); continue;
                    }

                    if (Game1.GameWorld.rnd.Next(2) == 0 && InflictUponEntityX.IsValidQuestTarget()) // 50% chance for X or Y to become the remnant
                    {
                        // Common Outcome: X (the recipient) becomes the remnant
                        AppearingEntity = InflictUponEntityX; // The recipient
                        AppearsOnEdgeIfTrue = false; // They appear **right near** the player
                        RequiredInteractionForLast = "approach"; 

                        // Final message: X gives vague insight about the next location
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} clutches {InflictUponEntityY.ReferredToNames[0]} with an unreadable expression. \"This... this changes everything. {ObjectiveNextLocation.Name} is our only option, the next step is there.\"";
                        FinalMessageEntities.Add(AppearingEntity); 
                        FinalMessageEntities.Add(InflictUponEntityY);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else if (InflictUponEntityY.IsValidQuestTarget())
                    {
                        // Uncommon Outcome: Y (the delivered object) becomes sentient
                        AppearingEntity = InflictUponEntityY; // The object itself
                        AppearsOnEdgeIfTrue = false; // Appears **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must inspect the object

                        // Final message: The object seems to call to the next location
                        FinalMessageString = $"As you step away, {AppearingEntity.ReferredToNames[0]} trembles slightly, as if awakening. A whisper, just beyond hearing, urges you toward {ObjectiveNextLocation.Name}.";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        FailIteration("The enetities you were supposed to deliver with were not valid quest targets."); continue;
                    }
                }
                else if (SelectedTask == "reactivate x")
                {
                    if (InflictUponEntityX == null || !(InflictUponEntityX is Object reactivatedDevice) || !reactivatedDevice.IsValidQuestTarget())
                    {
                        FailIteration("The entitiy you were supposed to activate was not a valid quest target."); continue;
                    }

                    AppearingEntity = reactivatedDevice; // The same device remains, but now acts as a remnant
                    AppearsOnEdgeIfTrue = false; // The device remains **right near** the player
                    RequiredInteractionForLast = "approach"; // Player must examine it

                    if (Game1.GameWorld.rnd.Next(2) == 0) // 50% chance for either outcome
                    {
                        // Common Outcome: The device itself remains "active" in an eerie way
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} hums quietly, its surface pulsing with unfamiliar energy. A strange sequence of coordinates flashes on its display, leading toward {ObjectiveNextLocation.Name}.";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        // Uncommon Outcome: The device reveals something, then shuts down
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} crackles as it processes an unknown signal. A distorted voice speaks briefly: \"... {ObjectiveNextLocation.Name} ... future ...\" before the device abruptly powers down, lifeless.";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }
                else if (SelectedTask == "steal x")
                {
                    if (InflictUponEntityX == null || !(InflictUponEntityX is Object stolenObject) || !stolenObject.IsValidQuestTarget())
                    {
                        FailIteration("The entity you were supposed to steal was not a valid quest target."); continue;
                    }

                    // Scan all architects to see if one had the stolen object in their inventory
                    List<Architect> carriers = Game1.GameWorld.AllHistoricalArchitects
                        .Where(a => a.Inventory.Contains(stolenObject))
                        .ToList();

                    if (carriers.Count > 0 && Game1.GameWorld.rnd.Next(2) == 0) // 50% chance for the carrier to be the remnant
                    {
                        // Common Outcome: The Architect who carried the object is the remnant
                        AppearingEntity = carriers[Game1.GameWorld.rnd.Next(carriers.Count)]; // Select one randomly
                        AppearsOnEdgeIfTrue = false; // They appear **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must speak to them

                        // Final message: The previous owner reacts strangely after losing the item
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} sits defeated, but why were they headed to {ObjectiveNextLocation.Name}...\"";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        // Uncommon Outcome: The object itself is the remnant
                        AppearingEntity = stolenObject; // The object remains
                        AppearsOnEdgeIfTrue = false; // The object appears **right near** the player
                        RequiredInteractionForLast = "pickup"; // Player must pick up the object


                        // Final message: The object hums faintly, hinting at the next location
                        FinalMessageString = $"As you hold {AppearingEntity.ReferredToNames[0]}, an engraving hints at a home location, somewhere in {ObjectiveNextLocation.Name}?";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }
                else if (SelectedTask == "intercept x and kill them")
                {
                    if (InflictUponEntityX == null || !(InflictUponEntityX is Architect targetArchitect))
                    {
                        FailIteration("The entity you were supposed to kill was not a valid quest target."); continue;
                    }

                    if (Game1.GameWorld.rnd.Next(2) == 0 || !targetArchitect.IsValidQuestTarget()) // 50% chance for object drop
                    {
                        // Common Outcome: The target drops a magical object
                        AppearingEntity = Game1.GameWorld.MagicalSuperLoot(targetArchitect.Level); // Generate loot based on their level
                        AppearsOnEdgeIfTrue = false; // The object appears **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must pick it up

                        // Final message: The object itself seems to call attention
                        FinalMessageString = $"As {targetArchitect.ReferredToNames[0]} collapses, something falls from their grasp-{AppearingEntity.ReferredToNames[0]}. A strange insignia draws your attention, did this come from {ObjectiveNextLocation.Name}?";
                        FinalMessageEntities.Add(targetArchitect);
                        FinalMessageEntities.Add(AppearingEntity); 
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        // Uncommon Outcome: The dying target speaks and reveals a location
                        AppearingEntity = targetArchitect; // The architect is still the remnant (briefly)
                        AppearsOnEdgeIfTrue = false; // They are **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must listen to their dying words

                        // Final message: The target reveals information in their last moments
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} gasps for breath, their voice weak but urgent. \"I've failed {ObjectiveNextLocation.Name}...\"";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }
                else if (SelectedTask == "capture x")
                {
                    if (InflictUponEntityX == null || !(InflictUponEntityX is Architect targetArchitect) || !InflictUponEntityX.IsValidQuestTarget())
                    {
                        FailIteration("The entity you were supposed to capture was not a valid quest target."); continue;
                    }

                    if (Game1.GameWorld.rnd.Next(2) == 0) // 50% chance for direct information
                    {
                        // Common Outcome: The target reveals a location
                        AppearingEntity = targetArchitect; // The architect is the remnant
                        AppearsOnEdgeIfTrue = false; // They are **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must speak to them

                        // Final message: The captive provides information under duress
                        FinalMessageString = $"{AppearingEntity.ReferredToNames[0]} speaks, \"You know not what you do. If no one gets to {ObjectiveNextLocation.Name}...\"";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        // Uncommon Outcome: The target reveals a hidden letter (scroll object)
                        AppearingEntity = new Object(null, "scroll", new EntityList<Material>() { Game1.GameWorld.Sheets[Game1.GameWorld.rnd.Next(Game1.GameWorld.Sheets.Count)] }, null);
                        AppearsOnEdgeIfTrue = false; // The object appears **right near** the player
                        RequiredInteractionForLast = "read"; // Player must read the scroll

                        // Final message: The captive mentions a letter containing hidden information
                        FinalMessageString = $"{AppearingEntity} reads, \"{targetArchitect.ReferredToNames[0]}, seek out {ObjectiveNextLocation.Name}. Your next engagement is there.\"";
                        FinalMessageEntities.Add(AppearingEntity);
                        FinalMessageEntities.Add(targetArchitect);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }
                else if (SelectedTask == "deactivate x")
                {
                    if (InflictUponEntityX == null || !(InflictUponEntityX is Object targetDevice) || !InflictUponEntityX.IsValidQuestTarget())
                    {
                        FailIteration("The entity you were supposed to deactivate was not avalid quest target."); continue;
                    }

                    if (Game1.GameWorld.rnd.Next(2) == 0) // 50% chance for mysterious sound
                    {
                        // Common Outcome: A sound from the device leads you to a location
                        AppearingEntity = targetDevice; // Nothing physically appears, just a sound
                        AppearsOnEdgeIfTrue = false; // No entity is present, but sound is heard **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must listen carefully

                        // Final message: A cryptic sound points to the next objective
                        FinalMessageString = $"As you shut down {targetDevice.ReferredToNames[0]}, an ancient symbol emnates, did this come from {ObjectiveNextLocation.Name}?";
                        FinalMessageEntities.Add(targetDevice);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                    else
                    {
                        // Uncommon Outcome: The device itself speaks before deactivating
                        AppearingEntity = targetDevice; // The device remains as the remnant
                        AppearsOnEdgeIfTrue = false; // The device is **right near** the player
                        RequiredInteractionForLast = "approach"; // Player must examine it before it powers down

                        // Final message: The device utters cryptic words before shutting off
                        FinalMessageString = $"{targetDevice.ReferredToNames[0]} flickers weakly before a distorted voice emerges: \"Access denied... Reconfigure at {ObjectiveNextLocation.Name}.\".";
                        FinalMessageEntities.Add(targetDevice);
                        FinalMessageEntities.Add(ObjectiveNextLocation);
                    }
                }


                TextStorage PointerMessage = new TextStorage(PointerMessageString, Color.Magenta, PointerMessageEntities);
                TextStorage FinalMessage = new TextStorage(FinalMessageString, Color.Magenta, FinalMessageEntities);

                Objective newObjective = new Objective
                (
                   this, // Parent Quest
                   HookType,
                   Hook,
                   ActualSightMessage,
                   RequiredAction,
                   PointerMessage,
                   PointerIntrigue,
                   SelectedTask,
                   InflictUponEntityX,
                   InflictUponEntityY,
                   (i == ObjectiveCount - 1), // Last objective check
                   null, // Next objective, assigned later
                   ObjectiveLocation, // Location is now linked correctly
                   AppearingEntity,
                   AppearsOnEdgeIfTrue,
                   RequiredInteractionForLast, FinalMessage
                );

                newObjective.FinalIntrigue = "You were mysteriously directed to " + ObjectiveNextLocation.Name + " to search for something important.";

                Hook.HookedObjective = newObjective;
                Hook.AssociatedQuest = this;

                AppearingEntity.IAmAFinalPointerThatFollowsAfterThisObjective = newObjective;

                Objectives.Add(newObjective);

                // Store where this objective pointed the player to
                if (ObjectiveNextLocation != null)
                    previousPointedLocation = ObjectiveNextLocation;

                // Link objectives together
                if (i > 0)
                {
                    Objectives[i - 1].NextObjective = newObjective;
                }
            }


            Objectives[0].IsActiveObjective = true;


            //last quest points to block where cool item is stored... 

            //NOT E THAT WE DO ASSIGN ALL THE NONSENSE BUT WE ARE REPLACING IT NOW IF ITS LAST.

            // Generate a precise burial location
            Location BuryLoc = Game1.GameWorld.AllLocations[Game1.GameWorld.rnd.Next(Game1.GameWorld.AllLocations.Count)];
            District BuryDist = BuryLoc.Districts[Game1.GameWorld.rnd.Next(BuryLoc.Districts.Count)];
            Block BuryBloc = BuryDist.DistrictMap[Game1.GameWorld.rnd.Next(49)];

            // Add the buried object

            Object o = new Object(null, "invocation crystal", new EntityList<Material>() { Game1.GameWorld.Archaeon }, false, false, null, null, 10, false, BuryBloc, null, null, false);

            LocationOfFragmentReward = BuryBloc;
            FragmentReward = o;

            BuryBloc.BuriedObjects.Add(o);

            


            // Generate two possible final messages
            string FinalMessage1 = "";
            string FinalMessage2 = "";

            if (Objectives.Last().ActualTask == "prevent plan x from succeeding")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} reveals something strange, an exact location of something buried. [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} bestows to you a precise location of something hidden beneath the earth.";
            }
            else if (Objectives.Last().ActualTask == "free x from bondage")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} whispers urgently, \"Something else was buried, long ago, in secrecy. Take this knowledge and use it well.\" [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} nods with gratitude. \"There's something I must tell you... A place. A buried secret. Don't ignore it.\" ";
            }
            else if (Objectives.Last().ActualTask == "eliminate all life from x")
            {
                FinalMessage1 = $"In the silence of the ruins, a voice calls from nowhere. It speaks of something buried, something waiting. [Intrigue Updated]";
                FinalMessage2 = $"The air feels different. You swear you hear a whisper, guiding you to a hidden place beneath the earth. ";
            }
            else if (Objectives.Last().ActualTask == "deliver y to x")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} somehow speaks to you. \"This was buried long ago... Here's the exact place.\" [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} conjures symbols upon the earth. \"It's been hidden for ages, but I can tell you where.\" ";
            }
            else if (Objectives.Last().ActualTask == "reactivate x")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} hums with energy. Symbols flash, revealing an exact location where something was buried. [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} flickers for a moment, then an unseen force projects a map. A buried truth lies ahead. ";
            }
            else if (Objectives.Last().ActualTask == "steal x")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} stares at the stolen object. \"It was only a small step towards the real gift...\" [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} gasps for heat. \"Thats a petty treasure compared to this...\" ";
            }
            else if (Objectives.Last().ActualTask == "intercept x and kill them")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]}, on the brink of collapse, \"You do not know what you've started... don't let them find this...\" [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} weakly points to the ground. \"It's already too late... unless you can reach it...\" ";
            }
            else if (Objectives.Last().ActualTask == "capture x")
            {
                FinalMessage1 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} sighs. \"Who put you up to this? Do not let them get this crystal...\" [Intrigue Updated]";
                FinalMessage2 = $"{Objectives.Last().AppearingEntity.ReferredToNames[0]} scowls. \"Heres where they hid it. From all of us. Now let me go.\" ";
            }
            else if (Objectives.Last().ActualTask == "deactivate x")
            {
                FinalMessage1 = $"The moment {Objectives.Last().AppearingEntity.ReferredToNames[0]} powers down, you can finally see scratched into the side, a rather precise location. [Intrigue Updated]";
                FinalMessage2 = $"A final pulse escapes from {Objectives.Last().AppearingEntity.ReferredToNames[0]}. A sequence of numbers flashes, coordinates to something buried. ";
            }

            // Randomly select one of the two final messages
            int outcome = Game1.GameWorld.rnd.Next(2);
            string newFinalMessage = outcome == 0 ? FinalMessage1 : FinalMessage2;

            // Set Intrigue details with precise buried location
            string Intrigue = $"You were pointed to a very precise dig site: {BuryBloc.GetTextDescription()}, in the district of {BuryDist.Name}, at {BuryLoc.Name}.";
            Objectives.Last().FinalMessage = new TextStorage(newFinalMessage, Color.Magenta, new EntityList<Entity>() { });

            if(Objectives.Last().ActualTask != "eliminate all life from x")
                Objectives.Last().FinalMessage.Entities.Add(Objectives.Last().AppearingEntity);

            Objectives.Last().FinalIntrigue = Intrigue;
        }

        /// <summary>Takes back what picking a hook did to a real person (killed, or made to be dying), for an attempt
        /// that didn't become an objective: otherwise people die "under mysterious circumstances" for no quest at all.</summary>
        static void UndoHookHistory(Architect killed, Architect madeDying, Event death)
        {
            if (killed != null) killed.IsAlive = true;
            if (madeDying != null) madeDying.TerminalTalk = false;
            if (death != null)
            {
                Game1.GameWorld.HistoricalEvents.Remove(death);
                foreach (Entity e in death.Entities)
                {
                    e.AssociatedEvents.Remove(death);
                    if (e.GetType() != typeof(Location)) e.Significance--;
                }
            }
        }

        /// <summary>A quest that gave up partway (Failed) is never added to the world, so take back the objectives it
        /// already made: otherwise their hooks stay in the world pointing at a quest that doesn't exist.</summary>
        void UndoPartialQuest()
        {
            foreach (Objective o in Objectives.ToList())
            {
                o.ObjectiveLocation?.Objectives.Remove(o);
                if (o.AppearingEntity?.IAmAFinalPointerThatFollowsAfterThisObjective == o)
                    o.AppearingEntity.IAmAFinalPointerThatFollowsAfterThisObjective = null;
                if (o.Hook != null && o.Hook.HookedObjective == o)
                {
                    o.Hook.HookedObjective = null;
                    o.Hook.AssociatedQuest = null;
                }
                // this objective's hook may have been killed (or made to be dying) when it was picked
                if (o.Hook is Architect ha && o.HookType != null)
                {
                    if (o.HookType.Contains("deadperson") && !ha.IsAlive)
                    {
                        var death = Game1.GameWorld.HistoricalEvents.LastOrDefault(ev => ev.EventData.EndsWith("died under mysterious circumstances.") && ev.Entities._entityIds.Contains(ha.ID));
                        UndoHookHistory(ha, null, death);
                    }
                    else if (o.HookType.Contains("dyingman"))
                        UndoHookHistory(null, ha, null);
                }
                o.Delete();
            }
            Objectives.Clear();
            foreach (Object c in Game1.GameWorld.QuestConsoles)
                if (c.QuestConsoleUsedFor == this)
                    c.QuestConsoleUsedFor = null;
        }

        public bool Dissolved = false;

        public void Dissolve(string Reason)
        {
            // Both of a quest's objectives can be followed at once, so the per-objective obsolescence checks can ask
            // for the same quest twice.
            if (Dissolved) return;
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
                    Game1.Announcements.Add(new TextStorage("O-----------------------------------O", Color.Red, new EntityList<Entity>()));
                    Game1.Announcements.Add(new TextStorage(Message, Color.Red, new EntityList<Entity>()));
                    Game1.Announcements.Add(new TextStorage("O-----------------------------------O", Color.Red, new EntityList<Entity>()));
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
                            FancyAnnounce("You sense a lack of satisfaction in one of your missions (Quest Terminated: " + Reason + ")");
                            Game1.Announcements.Add(new TextStorage("[Intrigue Updated]", Color.Red, new EntityList<Entity>()));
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
                // Nobody follows, places or points at this objective any more. (These used to be left behind: the
                // party's list and the location's list then held deleted objectives, which crashed the next
                // objective update and the next load of that place.)
                if (Game1.GameWorld.GamePlayerAssociation != null)
                    foreach (Party p in Game1.GameWorld.GamePlayerAssociation.Parties)
                        p.ActiveObjectives.Remove(o);
                o.ObjectiveLocation.Objectives.Remove(o);
                if (o.AppearingEntity != null)
                {
                    Game1.LoadedFinalPointers.Remove(o.AppearingEntity);
                    if (o.AppearingEntity.IAmAFinalPointerThatFollowsAfterThisObjective == o)
                        o.AppearingEntity.IAmAFinalPointerThatFollowsAfterThisObjective = null;
                }

                if (o.Hook == null || !Game1.GameWorld.EntityLedger.ContainsKey(o.Hook.ID))
                    continue;   // the hook itself is already gone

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
                        // Keep hook objects that history remembers; otherwise delete them and every reference
                        // the location's structures hold, so nothing is left pointing at a deleted object.
                        if (!o.ObjectiveLocation.Districts.Any(d => d.IsLoaded) && O.AssociatedEvents.Count == 0)
                        {
                            foreach (Structure st in o.ObjectiveLocation.AllStructures)
                            {
                                st.HistoricalObjects.Remove(O);
                                foreach (Room r in st.Rooms)
                                    r.Objects.Remove(O);
                            }
                            if (o.ObjectiveLocation.Prism != null)
                                o.ObjectiveLocation.Prism.HistoricalObjects.Remove(O);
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
                    o.QuestConsoleUsedFor = null;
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
            foreach (Objective objective in Objectives)
            {
                // Skip if completed by any active architect
                if (Game1.GameWorld.GamePlayerAssociation?.ActiveParty != null && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => objective.Completed(a)))
                    continue;

                if (objective.ObjectiveLocation.TruePopulation() == 0 && objective.ObjectiveLocation.Districts.All(a => !a.IsLoaded))
                    return (true, $"An important location of the quest is now desolate.");

                if (objective.Hook is Architect AA && AA.HookSupposedToBeAlive && AA.IsAlive == false)
                    return (true, $"An architect that was supposed to be alive has deceased.");

                if (objective.Hook.Expunged || objective.InflictUponEntityX.Expunged || (objective.InflictUponEntityY != null && objective.InflictUponEntityY.Expunged))
                    return (true, $"An important piece was expunged from history.");

                // Destroyed outright (deleted): nobody can find the hook or act on the target any more.
                static bool Gone(Entity e) => e != null && !Game1.GameWorld.EntityLedger.ContainsKey(e.ID) && !Game1.TemporaryEntityLedger.ContainsKey(e.ID);
                if (!objective.MarkedAsComplete && (Gone(objective.Hook) || Gone(objective.InflictUponEntityX) || Gone(objective.InflictUponEntityY)))
                    return (true, $"An important piece of the quest no longer exists.");

                // HookType-based obsolescence
                if (objective.HookType.Contains("personseeks") ||
                    objective.HookType.Contains("insane") ||
                    objective.HookType.Contains("dyingman") ||
                    objective.HookType.Contains("mysterioustalker") ||
                    objective.HookType.Contains("deathcreature"))
                {
                    if (objective.Hook is Architect hookArchitect && (!hookArchitect.IsAlive || hookArchitect.Bound))
                        return (true, $"An important character {hookArchitect.Name} is lost to history.");
                }

                // Task-based obsolescence
                if (objective.ActualTask == "free x from bondage")
                {
                    if (objective.InflictUponEntityX is Architect a)
                    {
                        if (!a.Bound && !Game1.LoadedArchitects.Contains(a))
                            return (true, $"{a.Name} has been freed by other means.");
                        if (!a.IsAlive)
                            return (true, $"{a.Name} is dead.");
                    }
                }
                else if (objective.ActualTask == "deliver y to x")
                {
                    if (objective.InflictUponEntityX is Architect a && !a.IsAlive)
                        return (true, $"Delivery target {a.Name} is dead.");
                }
                else if (objective.ActualTask == "capture x")
                {
                    if (objective.InflictUponEntityX is Architect a && !a.IsAlive)
                        return (true, $"Surrender target {a.Name} is dead.");
                }
                else if (objective.ActualTask == "prevent plan x from succeeding")
                {
                    if (objective.InflictUponEntityX is Plan p && p.Complete)
                        return (true, $"Plan {p.Name} has already completed.");
                }
                else if (objective.ActualTask == "eliminate all life from x")
                {
                    if (objective.InflictUponEntityX is Location L && (L.Districts.All(d => !d.IsLoaded) && L.TruePopulation() == 0) )
                        return (true, $"Location {L.Name} has been erased of life.");
                }
                else if (objective.ActualTask == "intercept x and kill them")
                {
                    if (objective.InflictUponEntityX is Architect a && a.IsAlive == false && !Game1.LoadedArchitects.Contains(a))
                        return (true, $"{a.Name} was killed by other means.");
                }
            }

            return (false, "Quest is still completable.");
        }

    }

    [Serializable]
    public class Objective : Entity
    {
        public Quest ParentQuest;

        public bool IsActiveObjective = false;

        public Location ObjectiveLocation; //where you encounter the hook
        public string HookType; //what is the hook? is it an object that is special, a dying man, or something else? what makes it specific? 
        public Entity Hook; //this is the thing you will encounter in the world that will optionally draw you in. if you encounter a hook entity it will send you a message.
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
        public bool AppearsOnEdgeIfTrue; //do they appear on the edge of the district or right near the player?
        public string RequiredInteractionForLast; //what interaction with this thing must occur to get the pointer to the location?
        public TextStorage FinalMessage; //what message do they give you that points to the next objective location?
        public string FinalIntrigue; //what message do they give you that points to the next objective location?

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
                    return true;
            }
            else if (ActualTask == "eliminate all life from x")
            {
                if (InflictUponEntityX is Location location)
                {
                    // If no districts are loaded, rely on the true population
                    if (!location.Districts.Any(d => d.IsLoaded))
                    {
                        if (location.TruePopulation() == 0)
                            return true;
                    }
                    else
                    {
                        // Check if TruePopulation is 0, and only player's party architects or dead architects are loaded
                        bool onlyPartyOrDeadArchitectsLoaded = !Game1.LoadedArchitects
                            .Any(a => !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a) && a.IsAlive);

                        if (location.TruePopulation() == 0 && onlyPartyOrDeadArchitectsLoaded)
                            return true;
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
                        return true;
                }
            }
            else if (ActualTask == "reactivate x")
            {
                // 4: Check if X.ConsoleOn is true.
                if (InflictUponEntityX is Object console && console.ConsoleOn && console.LastToggler == Completee)
                    return true;
            }
            else if (ActualTask == "steal x")
            {
                // 5: If Completee has the object X using the inventory conditions in 3.
                if (InflictUponEntityX is Object stolenObject &&
                    (Completee.Clothing.Contains(stolenObject) ||
                     Completee.Inventory.Contains(stolenObject) ||
                     Completee.MainHeldObject == stolenObject ||
                     Completee.OffHeldObject == stolenObject))
                    return true;
            }
            else if (ActualTask == "intercept x and kill them")
            {
                // 6: If X.IsAlive is false.
                if (InflictUponEntityX is Architect targetArchitect && !targetArchitect.IsAlive && targetArchitect.Block == Completee.Block && targetArchitect.Room == Completee.Room)
                    return true;
            }
            else if (ActualTask == "capture x")
            {
                // 7: If X.ArchitectsWhoISurrenderedTo has at least one member.
                if ((InflictUponEntityX is Architect surrenderingArchitect && (surrenderingArchitect.ArchitectsWhoISurrenderedTo.Count > 0 || surrenderingArchitect.Bound)) && surrenderingArchitect.Block == Completee.Block && surrenderingArchitect.Room == Completee.Room)
                    return true;
            }
            else if (ActualTask == "deactivate x")
            {
                // 8: If X.ConsoleOn is false.
                if (InflictUponEntityX is Object console && !console.ConsoleOn && console.LastToggler == Completee)
                    return true;
            }
            else if (ActualTask == "prevent plan x from succeeding")
            {
                // 9: Use Plan.Foiled for now.
                if (InflictUponEntityX is Plan targetedPlan && targetedPlan.Foiled().Item1)
                    return true;
            }

            return false; // If none of the conditions are met, return false.
        }
    }
}
