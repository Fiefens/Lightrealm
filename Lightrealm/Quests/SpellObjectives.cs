using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    // Objectives built around one spell the journey teaches first (playtest 12-09: "give me a spell and a job for it")

    // Banish someone alive (Expel): out of the world, not dead
    public sealed class BanishObjective : IObjectiveModule
    {
        public string Id => "banish";
        public string Doc => Loc.En("spell_objectives.banish_doc");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who.") };
        public static bool Gone(Architect t) => t != null && t.IsAlive && t.FractalCycles != 0;
        public string Validate(StepCtx c) => c.E<Architect>("target") is Architect t && t.IsAlive ? null : "banish: they aren't alive";
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("spell_objectives.banish_dead");
                return StepStatus.Failed;
            }
            return Gone(t) ? JO.Done(c, JO.By(c, "cast")) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by) => c.E<Architect>("target")?.Fractallize(Fractal.Permanent);
    }

    // Raise someone who died (Resurrect): the body must still lie where they fell
    public sealed class RaiseObjective : IObjectiveModule
    {
        public string Id => "raise";
        public string Doc => Loc.En("spell_objectives.raise_doc");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who.") };
        // a body the party can stand beside
        public static bool Body(Architect t) => t != null && !t.IsAlive && t.FractalCycles == 0 && t.District != null && t.Block != null
                                                && t.Block.District == t.District && t.Location == t.District.Location;
        public string Validate(StepCtx c) => Body(c.E<Architect>("target")) ? null : "raise: no body to raise";
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            if (t == null)
            {
                why = Loc.En("spell_objectives.raise_gone");
                return StepStatus.Failed;
            }
            return t.IsAlive ? JO.Done(c, JO.By(c, "cast")) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => c.E<Architect>("target")?.Location;
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            if (c.E<Architect>("target") is Architect t)
            {
                t.IsAlive = true;
                t.Energy = 100;
                foreach (var o in t.BodyParts) o.Integrity = 100;
            }
        }
    }

    // Make a liar tell the truth (Truthfulness)
    public sealed class TruthObjective : IObjectiveModule
    {
        public string Id => "truth";
        public string Doc => Loc.En("spell_objectives.truth_doc");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who.") };
        public string Validate(StepCtx c) => c.E<Architect>("target") is Architect t && t.IsAlive ? null : "truth: they aren't alive";
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("spell_objectives.truth_dead");
                return StepStatus.Failed;
            }
            var by = t.ArchitectsIWillTellTruthTo.FirstOrDefault(c.Party.Contains);
            return by != null ? JO.Done(c, by) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by) => c.E<Architect>("target")?.ArchitectsIWillTellTruthTo.Add(by);
    }

    public static class SpellObjectives
    {
        public static void RegisterAll()
        {
            QuestModules.Register(new BanishObjective());
            QuestModules.Register(new RaiseObjective());
            QuestModules.Register(new TruthObjective());
        }
    }
}
