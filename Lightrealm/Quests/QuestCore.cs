using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    // the quest framework

    [Serializable]
    public class QuestPlan
    {
        public int HookId;
        // "person" or "document" (an IHookModule id)
        public string HookModule = "person";
        // What you notice when you first see the hook (said once)
        public string SightLine;
        public int AskerId;
        public string Seed;
        public List<QuestStep> Steps = new List<QuestStep>();
        // -1 until the hook is spoken to; then the index of the step being done
        public int Current = -1;
        // waiting (hook not met), active, done, failed
        public string State = "waiting";
        public string Finale = "crystal";
        public bool SightSaid;
        [System.Runtime.Serialization.OptionalField] public bool RumorSaid;
        [System.Runtime.Serialization.OptionalField] public int HookBlockId;
        public string EndedEarly;
        public int CrystalId;

        public QuestStep Step => Current >= 0 && Current < Steps.Count ? Steps[Current] : null;
        public Architect Asker => QuestLocate.Live(AskerId) as Architect;
    }

    [Serializable]
    public class QuestStep
    {
        public string Objective;
        public Dictionary<string, int> Ents = new Dictionary<string, int>();
        public Dictionary<string, string> Vals = new Dictionary<string, string>();
        public List<ObstacleSpec> Obstacles = new List<ObstacleSpec>();
        public string Say;
        public int SpeakerId;
        // the one plain journal line
        public string Journal;
        // Said when it's done (before the next step's Say)
        public string DoneLine;
        public string Link = "";
        // pending, active, done, failed
        public string State = "pending";
        public string FailReason;
        [System.Runtime.Serialization.OptionalField] public List<QuestStep> Alternatives;
        [System.Runtime.Serialization.OptionalField] public string Way;

        // this step and its alternatives
        public IEnumerable<QuestStep> AllWays()
        {
            yield return this;
            if (Alternatives != null)
            {
                foreach (var a in Alternatives) yield return a;
            }
        }
        public QuestStep Or(QuestStep alt) { (Alternatives ??= new List<QuestStep>()).Add(alt); return this; }

        public QuestStep Ent(string key, Entity e)
        {
            if (e != null)
            {
                Ents[key] = e.ID;
            }
            return this;
        }
        // A value, or a default
        public string V(string key, string def = null) => Vals.TryGetValue(key, out var v) ? v : def;
        public int I(string key, int def = 0) => int.TryParse(V(key), out int n) ? n : def;
        public QuestStep Val(string key, object v)
        {
            if (v != null)
            {
                Vals[key] = v.ToString();
            }
            return this;
        }
        public QuestStep Guard(string module, params (string, string)[] vals)
        {
            var o = new ObstacleSpec { Module = module };
            foreach (var (k, v) in vals) o.Vals[k] = v;
            Obstacles.Add(o);
            return this;
        }
        public QuestStep GuardAs(string objective) => Val("guardas", objective);
        // the objective obstacles fit against: GuardAs, else the step's own
        public string GuardedAs => V("guardas") ?? Objective;
    }

    [Serializable]
    public class ObstacleSpec
    {
        public string Module;
        public Dictionary<string, string> Vals = new Dictionary<string, string>();
        public Dictionary<string, int> Ents = new Dictionary<string, int>();
        public List<int> Live = new List<int>();
        // How many of its people have been put down for good
        public int Downed;
        // Set once a one-shot obstacle (an ambush) has happened
        public bool Fired;
        public string V(string key, string def = null) => Vals.TryGetValue(key, out var v) ? v : def;
    }

    public sealed class ParamDef
    {
        public string Kind;
        public string Name;
        public bool Required;
        public string Doc;
        public ParamDef(string name, string kind, bool required, string doc) { Name = name; Kind = kind; Required = required; Doc = doc; }
        public static readonly ParamDef[] None = Array.Empty<ParamDef>();
    }

    public enum StepStatus { Ongoing, Done, Failed }

    public sealed class StepCtx
    {
        public World W;
        public Quest Q;              // null for a realm objective
        public QuestPlan Plan;       // null for a realm objective
        public QuestStep Step;
        public List<Architect> Party;
        public Func<string, Entity> Resolve;
        // Who did it, when Check says Done (the crystal goes to them)
        public Architect By;

        public Entity E(string key) => Resolve?.Invoke(key);
        public T E<T>(string key) where T : Entity => E(key) as T;
        public string V(string key, string def = null) => Step != null && Step.Vals.TryGetValue(key, out var v) ? v : def;
        public int I(string key, int def = 0) => int.TryParse(V(key), out int n) ? n : def;
        public Architect Asker => Plan == null ? null : Entity.EntityGetOrNull<Architect>(Plan.AskerId);

        public static StepCtx For(Quest q, QuestStep s)
        {
            var w = Game1.GameWorld;
            return new StepCtx
            {
                W = w, Q = q, Plan = q?.Plan, Step = s,
                Party = w?.GamePlayerAssociation?.ActiveParty?.Architects?.Where(a => a != null).ToList() ?? new List<Architect>(),
                Resolve = k => s != null && s.Ents.TryGetValue(k, out int id) ? QuestLocate.Live(id) : null,
            };
        }
    }

    // module contracts

    public interface IQuestModule
    {
        string Id { get; }
        // One line for the realm creator's module list
        string Doc { get; }
        ParamDef[] Params { get; }
    }

    public interface IObjectiveModule : IQuestModule
    {
        string Validate(StepCtx c);
        // the step was just given
        void Begin(StepCtx c);
        StepStatus Check(StepCtx c, out string why);
        // Where the step happens (put on the map as a lead)
        Location Place(StepCtx c);
        IEnumerable<(string Role, Entity E)> Touched(StepCtx c);
        void Solve(StepCtx c, Architect by);
    }

    public interface IObstacleModule : IQuestModule
    {
        bool Fits(string objective, StepCtx c);
        // the step's district just loaded: put what's left of it in place
        void Spawn(StepCtx c, ObstacleSpec o, District d);
        // every few cycles while loaded (guards who know notice you)
        void Tick(StepCtx c, ObstacleSpec o);
        // the step is done (an ambush may come now)
        void AfterDone(StepCtx c, ObstacleSpec o);
        // the district is unloading, or the step ended: take it all away
        void Despawn(StepCtx c, ObstacleSpec o);
    }

    public interface IConnection
    {
        string Id { get; }
        string From { get; }
        IEnumerable<QuestStep> Propose(StepCtx last, Entity fact);
    }

    public interface IFinaleModule : IQuestModule
    {
        void Finish(StepCtx c);
    }

    // the registry

    public static class QuestModules
    {
        public static readonly SortedDictionary<string, IObjectiveModule> Objectives = new SortedDictionary<string, IObjectiveModule>(StringComparer.Ordinal);
        public static readonly SortedDictionary<string, IObstacleModule> Obstacles = new SortedDictionary<string, IObstacleModule>(StringComparer.Ordinal);
        public static readonly SortedDictionary<string, IFinaleModule> Finales = new SortedDictionary<string, IFinaleModule>(StringComparer.Ordinal);
        public static readonly List<IConnection> Connections = new List<IConnection>();
        static bool _ready;

        public static void Register(IObjectiveModule m) => Objectives[m.Id] = m;
        public static void Register(IObstacleModule m) => Obstacles[m.Id] = m;
        public static void Register(IFinaleModule m) => Finales[m.Id] = m;
        public static void Register(IConnection c) { Connections.RemoveAll(x => x.Id == c.Id); Connections.Add(c); }

        public static void EnsureReady()
        {
            if (_ready)
            {
                return;
            }
            _ready = true;
            BuiltInObjectives.RegisterAll();
            PlaceObjectives.RegisterAll();
            BuiltInObstacles.RegisterAll();
            MoreObstacles.RegisterAll();
            BuiltInConnections.RegisterAll();
            MoreConnections.RegisterAll();
            WarQuests.RegisterLinks();
            MoreSeeds.RegisterAll();
            Register(new CrystalFinale());
            Register(new SubdueObjective());   // Drift (Drift/DriftState.cs)
            Register(new DriftFinale());
            Register(new ActObjective());     // Drift journeys (Drift/Journeys.cs)
            Register(new JourneyFinale());
            JourneyObjectives.RegisterAll();
            SpellObjectives.RegisterAll();     // banish, raise, truth (Quests/SpellObjectives.cs)
        }

        public static IObjectiveModule Objective(string id) { EnsureReady(); return id != null && Objectives.TryGetValue(id, out var m) ? m : null; }
        public static IObstacleModule Obstacle(string id) { EnsureReady(); return id != null && Obstacles.TryGetValue(id, out var m) ? m : null; }
        public static IFinaleModule Finale(string id) { EnsureReady(); return id != null && Finales.TryGetValue(id, out var m) ? m : null; }
    }

    public sealed class CrystalFinale : IFinaleModule
    {
        public string Id => "crystal";
        public string Doc => Loc.En("quest_core.the_invocation_crystal_manifests_in_the");
        public ParamDef[] Params => ParamDef.None;

        public void Finish(StepCtx c)
        {
            var by = c.By ?? c.Party.FirstOrDefault(a => a.IsAlive);
            if (by == null)
            {
                return;
            }
            var crystal = new Object(null, Loc.En("pirates.invocation_crystal"), new EntityList<Material>() { c.W.Archaeon }, false, false, null, null, 10, false, by.Block, null, null, false);
            by.Inventory.Add(crystal);
            if (c.Plan != null)
            {
                c.Plan.CrystalId = crystal.ID;
            }
            if (c.Q != null)
            {
                c.Q.FragmentReward = crystal;
                c.Q.LocationOfFragmentReward = null;
            }
            by.AnnounceToParty(Loc.S("quest_core.stability_gathers_in_the_air_around", ("by", by.ReferredToNames[0])), Microsoft.Xna.Framework.Color.Gold, new EntityList<Entity>() { by, crystal });
            try { Fx.DiamondFx.LevelUp(by); } catch { }
        }
    }
}
