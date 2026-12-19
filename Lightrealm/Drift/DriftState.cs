using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    [Serializable]
    public class DriftState
    {
        public int FactionId;
        // Who hands out jobs (the leader, or whoever of the faction is home)
        public int GiverId;
        // the faction's own building you start in (room 1)
        public int StartStructureId;
        public int StartLocationId;
        public string Role;
        public int JobsDone;
        // the jobs on offer now (2-4)
        public List<DriftJob> Board = new List<DriftJob>();
        // the job taken (its quest id; 0 = none)
        public int ActiveQuestId;
        public DriftJob Active;
        public LocString PendingDebrief;
        // Factions you drifted with before (a new Drift picks another)
        public List<int> PastFactions = new List<int>();
        // Lines of the faction's people already said (each once)
        public List<string> Said = new List<string>();
        public List<string> Log = new List<string>();
        // the journey under way (Drift/Journeys.cs); null between journeys
        [System.Runtime.Serialization.OptionalField] public Journey Journey;
        [System.Runtime.Serialization.OptionalField] public int JourneysDone;
        [System.Runtime.Serialization.OptionalField] public int Trust;
        [System.Runtime.Serialization.OptionalField] public List<string> RecentTemplates = new List<string>();
        [System.Runtime.Serialization.OptionalField] public List<int> RecentPeople = new List<int>();
        [System.Runtime.Serialization.OptionalField] public bool Joined;

        public Faction Faction => Entity.EntityGetOrNull<Faction>(FactionId);
        public Architect Giver => Entity.EntityGetOrNull<Architect>(GiverId);
        public Location Core => FactionLife.Core(Faction) ?? Entity.EntityGetOrNull<Location>(StartLocationId);

        public int Radius => JobsDone < 4 ? 8 : JobsDone < 6 ? 12 : JobsDone < 9 ? 20 : 999;
        // the first three jobs are gentle: few, weak guards, nothing in a lair
        public bool Gentle => JobsDone < 3;
    }

    [Serializable]
    public class DriftJob
    {
        public string Kind;
        // the short line in the list
        public string Title;
        // vague, more context ("What?"), step by step ("Huh?")
        public string[] Lines = new string[3];
        // How far down the lines you asked (0-2)
        public int Asked;
        public List<QuestStep> Steps = new List<QuestStep>();
        public int TargetId, ItemId, PlanId, PlanFactionId, PlaceId, StructureId;
        // Said when it's done (filled from what really happened)
        public string Done;
        [System.Runtime.Serialization.OptionalField] public Journey Journey;
    }

    namespace Quests
    {
        public sealed class SubdueObjective : IObjectiveModule
        {
            public string Id => "subdue";
            public string Doc => Loc.En("drift_state.someone_must_be_dealt_with_beaten");
            public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who.") };
            public string Validate(StepCtx c)
            {
                var t = c.E<Architect>("target");
                if (!QuestLocate.Reachable(t))
                {
                    return Loc.En("drift_state.subdue_the_target_isn_t_alive");
                }
                return t.Bound ? Loc.En("drift_state.subdue_they_re_held_already") : null;
            }
            public void Begin(StepCtx c) { }
            public StepStatus Check(StepCtx c, out string why)
            {
                why = null;
                var t = c.E<Architect>("target");
                bool done = t == null || !t.IsAlive || t.Bound || CaptureObjective.Defeated(t) || t.ArchitectsWhoISurrenderedTo.Any(a => c.Party.Contains(a));
                if (!done)
                {
                    return StepStatus.Ongoing;
                }
                c.By = (t != null ? c.Party.FirstOrDefault(a => a.IsAlive && a.Block != null && a.Block == t.Block) : null) ?? c.Party.FirstOrDefault(a => a.IsAlive);
                return StepStatus.Done;
            }
            public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
            public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
            {
                var t = c.E<Architect>("target");
                if (t != null)
                {
                    yield return ("target", t);
                }
            }
            public void Solve(StepCtx c, Architect by)
            {
                var t = c.E<Architect>("target");
                if (t != null)
                {
                    t.IsAlive = false;
                }
            }
        }

        public sealed class ActObjective : IObjectiveModule
        {
            public string Id => "act";
            public string Doc => Loc.En("drift_state.the_party_does_something_to_a");
            public ParamDef[] Params => new[] { new ParamDef("target", "object", true, Loc.En("drift_state.the_person_or_thing_any_entity")), new ParamDef("how", "string", true, Loc.En("drift_state.what_was_done_read_examine_tie")) };
            public string Validate(StepCtx c)
            {
                var t = c.E("target");
                if (t == null)
                {
                    return Loc.En("drift_state.act_the_target_doesn_t_exist");
                }
                if (t is Architect a && !QuestLocate.Reachable(a))
                {
                    return Loc.En("drift_state.act_the_target_isn_t_alive");
                }
                return string.IsNullOrEmpty(c.V("how")) ? Loc.En("drift_state.act_no_how") : null;
            }
            public void Begin(StepCtx c) { }
            public StepStatus Check(StepCtx c, out string why)
            {
                why = null;
                if (c.E("target") == null)
                {
                    why = Loc.En("drift_state.it_s_gone");
                    return StepStatus.Failed;
                }
                if (!int.TryParse(c.V(Loc.En("drift_state.by") + c.V("how")), out int bid))
                {
                    return StepStatus.Ongoing;
                }
                c.By = QuestLocate.Live(bid) as Architect ?? c.Party.FirstOrDefault(a => a.IsAlive);
                return StepStatus.Done;
            }
            public Location Place(StepCtx c) => c.E("target") switch
            {
                Architect a => QuestLocate.WhereIs(a),
                Object o => QuestLocate.Item(o).At,
                Location l => l,
                Structure s => s.Block?.District?.Location,
                _ => null,
            };
            public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
            {
                var t = c.E("target");
                if (t != null)
                {
                    yield return ("target", t);
                }
            }
            public void Solve(StepCtx c, Architect by) => c.Step.Vals[Loc.En("drift_state.by") + c.V("how")] = by.ID.ToString();
        }

        public sealed class JourneyFinale : IFinaleModule
        {
            public string Id => "journey";
            public string Doc => Loc.En("drift_state.a_drift_journey_leg_its_rewards");
            public ParamDef[] Params => ParamDef.None;
            public void Finish(StepCtx c) => Journeys.LegDone(c.Q, c.By);
        }

        public sealed class DriftFinale : IFinaleModule
        {
            public string Id => "drift";
            public string Doc => Loc.En("drift_state.a_drift_job_the_faction_hears");
            public ParamDef[] Params => ParamDef.None;
            public void Finish(StepCtx c) => DriftDirector.JobDone(c.Q, c.By);
        }
    }
}
