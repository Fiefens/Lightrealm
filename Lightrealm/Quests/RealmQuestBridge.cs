using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Realms;

namespace Lightrealm.Quests
{
    public static class RealmQuestBridge
    {
        // Kinds the realm runtime has always checked itself
        public static readonly HashSet<string> RealmKinds = new() { "kill", "reach", "collect", "talk", "flag" };

        public static bool IsModule(string kind) => !RealmKinds.Contains(kind ?? "") && QuestModules.Objective(kind) != null;

        public static IEnumerable<IQuestModule> Catalogue()
        {
            QuestModules.EnsureReady();
            return QuestModules.Objectives.Values.Cast<IQuestModule>().Concat(QuestModules.Obstacles.Values);
        }

        // A step from a realm objective
        public static QuestStep Build(RealmObjective o, Func<string, int?> idOf)
        {
            var m = QuestModules.Objective(o.Kind);
            var st = new QuestStep { Objective = o.Kind, Journal = o.Text, Say = o.Text, Link = "realm" };
            if (m == null)
            {
                return st;
            }
            bool targetUsed = false;
            foreach (var p in m.Params)
            {
                string v = o.Params != null && o.Params.TryGetValue(p.Name, out var pv) ? pv : null;
                if (v == null && !targetUsed && IsEntity(p.Kind) && !string.IsNullOrEmpty(o.Target))
                {
                    v = o.Target;
                    targetUsed = true;
                }
                if (v == null && p.Kind == "int" && p.Name == "count" && o.Count > 0)
                {
                    v = o.Count.ToString();
                }
                if (v == null)
                {
                    continue;
                }
                if (IsEntity(p.Kind))
                {
                    if (idOf(v) is int id)
                    {
                        st.Ents[p.Name] = id;
                    }
                }
                else
                {
                    st.Vals[p.Name] = v;
                }
            }
            foreach (var ob in o.Obstacles ?? new List<RealmObstacle>())
            {
                var spec = new ObstacleSpec { Module = ob.Module };
                var om = QuestModules.Obstacle(ob.Module);
                foreach (var kv in ob.Params ?? new Dictionary<string, string>())
                {
                    var def = om?.Params.FirstOrDefault(p => p.Name == kv.Key);
                    if (def != null && IsEntity(def.Kind))
                    {
                        if (idOf(kv.Value) is int id)
                        {
                            spec.Ents[kv.Key] = id;
                        }
                    }
                    else
                    {
                        spec.Vals[kv.Key] = kv.Value;
                    }
                }
                st.Obstacles.Add(spec);
            }
            return st;
        }

        // what's wrong with a realm objective that uses a module (empty = fine)
        public static List<string> Check(RealmObjective o, Func<string, bool> exists)
        {
            var bad = new List<string>();
            var m = QuestModules.Objective(o.Kind);
            if (m == null)
            {
                bad.Add(Loc.En("realm_quest_bridge.unknown_objective_kind", ("kind", o.Kind)));
                return bad;
            }
            bool targetUsed = false;
            foreach (var p in m.Params)
            {
                string v = o.Params != null && o.Params.TryGetValue(p.Name, out var pv) ? pv : null;
                if (v == null && !targetUsed && IsEntity(p.Kind) && !string.IsNullOrEmpty(o.Target))
                {
                    v = o.Target;
                    targetUsed = true;
                }
                if (v == null)
                {
                    if (p.Required)
                    {
                        bad.Add($"'{o.Kind}' needs {p.Name} ({p.Doc})");
                    }
                    continue;
                }
                if (IsEntity(p.Kind) && !exists(v))
                {
                    bad.Add(Loc.En("realm_quest_bridge.isn_t_placed_in_the_realm", ("p", p.Name), ("v", v)));
                }
                if (p.Kind == "int" && !int.TryParse(v, out _))
                {
                    bad.Add(Loc.En("realm_quest_bridge.isn_t_a_number", ("p", p.Name), ("v", v)));
                }
                if (p.Kind == "bool" && v != "true" && v != "false")
                {
                    bad.Add(Loc.En("realm_quest_bridge.isn_t_true_or_false", ("p", p.Name), ("v", v)));
                }
            }
            foreach (var key in (o.Params ?? new Dictionary<string, string>()).Keys)
                if (!m.Params.Any(p => p.Name == key))
                {
                    bad.Add(Loc.En("realm_quest_bridge.has_no_parameter_it_takes", ("kind", o.Kind), ("key", key), ("T", string.Join(", ", m.Params.Select(p => p.Name)))));
                }
            var ctx = new StepCtx { W = Game1.GameWorld, Step = new QuestStep { Objective = o.Kind }, Party = new List<Architect>() };
            foreach (var ob in o.Obstacles ?? new List<RealmObstacle>())
            {
                var om = QuestModules.Obstacle(ob.Module);
                if (om == null)
                {
                    bad.Add(Loc.En("realm_quest_bridge.unknown_obstacle", ("module", ob.Module), ("T", string.Join(", ", QuestModules.Obstacles.Keys))));
                    continue;
                }
                if (!om.Fits(o.Kind, ctx))
                {
                    bad.Add(Loc.En("realm_quest_bridge.obstacle_doesn_t_make_sense_around", ("module", ob.Module), ("kind", o.Kind)));
                }
                foreach (var p in om.Params.Where(p => p.Required))
                    if (ob.Params == null || !ob.Params.ContainsKey(p.Name))
                    {
                        bad.Add(Loc.En("realm_quest_bridge.obstacle_needs", ("module", ob.Module), ("p", p.Name)));
                    }
            }
            return bad;
        }

        static bool IsEntity(string kind) => kind is "architect" or "object" or "location" or "structure";
    }
}
