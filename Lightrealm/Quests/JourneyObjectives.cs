using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    // Objectives for Drift journey ways

    // shared bits for the journey objectives
    static class JO
    {
        // Who did it, from a "by:<how>" mark (any of several hows), else null
        public static Architect By(StepCtx c, params string[] hows)
        {
            foreach (var h in hows)
                if (int.TryParse(c.V(Loc.En("drift_state.by") + h), out int id))
                {
                    return QuestLocate.Live(id) as Architect ?? c.Party.FirstOrDefault(a => a.IsAlive);
                }
            return null;
        }
        public static StepStatus Done(StepCtx c, Architect by) { c.By = by ?? c.Party.FirstOrDefault(a => a.IsAlive); return StepStatus.Done; }
        public static Location Where(Entity e) => e switch
        {
            Architect a => QuestLocate.WhereIs(a),
            Object o => QuestLocate.Item(o).At,
            Location l => l,
            Structure s => s.Block?.District?.Location,
            Block b => b.District?.Location,
            Room r => r.Structure?.Block?.District?.Location,
            _ => null,
        };
        public static bool Hurt(Architect a) => a != null && (a.Energy < a.MaxEnergy * 0.6m || a.Bleeding > 0 || a.UnconsciousCycles > 0);
        public static bool Well(Architect a) => a != null && a.IsAlive && a.Energy >= a.MaxEnergy * 0.9m && a.Bleeding <= 0 && a.UnconsciousCycles <= 0;
        public static List<Architect> PartyOf() => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Where(a => a != null).ToList() ?? new List<Architect>();
    }

    public sealed class GiveObjective : IObjectiveModule
    {
        public string Id => "give";
        public string Doc => Loc.En("journey_objectives.give_someone_a_specific_item_or");
        public ParamDef[] Params => new[]
        {
            new ParamDef("to", "architect", true, Loc.En("built_in_objectives.who_gets_it")),
            new ParamDef("item", "object", false, Loc.En("journey_objectives.the_item_else_type")),
            new ParamDef("type", "type", false, Loc.En("journey_objectives.an_object_type_when_any_of")),
            new ParamDef("count", "int", false, Loc.En("journey_objectives.how_many_of_type_default_1")),
        };
        static int Count(Architect a, string type) => a == null ? 0 : a.Inventory.Count(o => o != null && o.Type == type);
        public string Validate(StepCtx c)
        {
            var to = c.E<Architect>("to");
            if (!QuestLocate.Reachable(to))
            {
                return Loc.En("journey_objectives.give_who_gets_it_isn_t");
            }
            var item = c.E<Object>("item");
            if (item == null && string.IsNullOrEmpty(c.V("type")))
            {
                return Loc.En("journey_objectives.give_no_item_and_no_type");
            }
            if (item != null && QuestLocate.Holds(to, item))
            {
                return Loc.En("journey_objectives.give_they_have_it_already");
            }
            return null;
        }
        public void Begin(StepCtx c)
        {
            if (!string.IsNullOrEmpty(c.V("type")))
            {
                c.Step.Vals["had"] = Count(c.E<Architect>("to"), c.V("type")).ToString();
            }
        }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var to = c.E<Architect>("to");
            if (to == null || !to.IsAlive)
            {
                why = Loc.En("journey_objectives.they_re_gone");
                return StepStatus.Failed;
            }
            var item = c.E<Object>("item");
            if (item != null)
            {
                return QuestLocate.Holds(to, item) ? JO.Done(c, JO.By(c, "give")) : StepStatus.Ongoing;
            }
            if (c.E<Object>("item") == null && c.Step.Ents.ContainsKey("item"))
            {
                why = Loc.En("journey_objectives.the_item_is_gone");
                return StepStatus.Failed;
            }
            // count what arrives, not the total: they may spend or absorb fragments meanwhile (playtest 12-09: the toll could never be paid)
            int now = Count(to, c.V("type")), given = c.I("given");
            if (now > c.I("had"))
            {
                given += now - c.I("had");
                c.Step.Vals["given"] = given.ToString();
            }
            c.Step.Vals["had"] = now.ToString();
            return given >= Math.Max(1, c.I("count", 1)) ? JO.Done(c, JO.By(c, "give")) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("to"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("to") is Entity t)
            {
                yield return ("to", t);
            }
            if (c.E("item") is Entity i)
            {
                yield return ("item", i);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var to = c.E<Architect>("to");
            if (to == null)
            {
                return;
            }
            if (c.E<Object>("item") is Object item)
            {
                if (QuestLocate.Holder(item) is Architect h)
                {
                    if (h.MainHeldObject == item)
                    {
                        h.MainHeldObject = null;
                    }
                    if (h.OffHeldObject == item)
                    {
                        h.OffHeldObject = null;
                    }
                    h.Inventory.Remove(item);
                    h.Clothing.Remove(item);
                }
                to.Inventory.Add(item);
            }
            else
            {
                for (int i = 0; i < Math.Max(1, c.I("count", 1)); i++) to.Inventory.Add(new Object(null, c.V("type"), new EntityList<Material>() { c.W.Vitalium }, null));
            }
            c.Step.Vals["by:give"] = by.ID.ToString();
        }
    }

    // tame a creature: it ends up in the party (tame_creature)
    public sealed class TameObjective : IObjectiveModule
    {
        public string Id => "tame";
        public string Doc => Loc.En("journey_objectives.tame_a_specific_creature_it_joins");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, Loc.En("journey_objectives.the_creature")) };
        public string Validate(StepCtx c)
        {
            var t = c.E<Architect>("target");
            if (!QuestLocate.Reachable(t))
            {
                return Loc.En("journey_objectives.tame_the_creature_isn_t_alive");
            }
            if (c.W.HumanoidRaces.Contains(t.Race))
            {
                return Loc.En("journey_objectives.tame_only_creatures_can_be_tamed");
            }
            return JO.PartyOf().Contains(t) ? Loc.En("journey_objectives.tame_it_s_ours_already") : null;
        }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("journey_objectives.the_creature_is_dead");
                return StepStatus.Failed;
            }
            return c.Party.Contains(t) ? JO.Done(c, JO.By(c, "tame")) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var t = c.E<Architect>("target");
            if (t != null)
            {
                PartyFollow.JoinFollowing(t);
                if (!JO.PartyOf().Contains(t))
                {
                    c.W.GamePlayerAssociation.ActiveParty.Architects.Add(t);
                }
                c.Step.Vals["by:tame"] = by.ID.ToString();
            }
        }
    }

    public sealed class PerformObjective : IObjectiveModule
    {
        public string Id => "perform";
        public string Doc => Loc.En("journey_objectives.perform_a_song_or_recital_in");
        public ParamDef[] Params => new[]
        {
            new ParamDef("place", "location", false, Loc.En("journey_objectives.anywhere_in_this_place")),
            new ParamDef("structure", "structure", false, Loc.En("journey_objectives.inside_this_building")),
            new ParamDef("to", "architect", false, Loc.En("journey_objectives.with_this_person_listening")),
        };
        public string Validate(StepCtx c)
        {
            if (c.E("place") == null && c.E("structure") == null && c.E("to") == null)
            {
                return Loc.En("journey_objectives.perform_no_place_building_or_listener");
            }
            if (c.Step.Ents.ContainsKey("to") && !QuestLocate.Reachable(c.E<Architect>("to")))
            {
                return Loc.En("journey_objectives.perform_the_listener_isn_t_alive");
            }
            return null;
        }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            if (c.Step.Ents.ContainsKey("to") && !(c.E<Architect>("to") is Architect a && a.IsAlive))
            {
                why = Loc.En("journey_objectives.the_listener_is_gone");
                return StepStatus.Failed;
            }
            return JO.By(c, "perform") is Architect by ? JO.Done(c, by) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => JO.Where(c.E("to") ?? c.E("structure") ?? c.E("place"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            foreach (var k in new[] { "to", "structure", "place" })
            {
                if (c.E(k) is Entity e)
                {
                    yield return (k, e);
                }
            }
        }
        public void Solve(StepCtx c, Architect by) => c.Step.Vals["by:perform"] = by.ID.ToString();
    }

    public sealed class HealObjective : IObjectiveModule
    {
        public string Id => "heal";
        public string Doc => Loc.En("journey_objectives.make_a_hurt_person_well_again");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who."), new ParamDef("sick", "bool", false, Loc.En("journey_objectives.a_sickness_drift_s_sickness_at")) };
        static readonly string[] Helps = { "give", "cast", "brew", "heal", "free", "evoke_healing" };
        static bool Sick(StepCtx c) => c.V("sick") == "1";
        // the sickness, kept up until someone helps: weak, never quite well
        static void Sicken(Architect t)
        {
            if (t != null && t.IsAlive && t.Energy > t.MaxEnergy * 0.4m)
            {
                t.Energy = Math.Round(t.MaxEnergy * 0.4m);
            }
        }
        public string Validate(StepCtx c)
        {
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                return Loc.En("journey_objectives.heal_they_aren_t_alive");
            }
            return Sick(c) || JO.Hurt(t) ? null : Loc.En("journey_objectives.heal_they_aren_t_hurt");
        }
        public void Begin(StepCtx c)
        {
            if (Sick(c))
            {
                Sicken(c.E<Architect>("target"));
            }
        }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("built_in_objectives.they_died");
                return StepStatus.Failed;
            }
            var by = JO.By(c, Helps);
            if (Sick(c))
            {
                if (by == null)
                {
                    Sicken(t);
                    return StepStatus.Ongoing;
                }
                t.Energy = t.MaxEnergy; t.Bleeding = 0; t.UnconsciousCycles = 0;   // (the cure takes)
                return JO.Done(c, by);
            }
            return by != null && JO.Well(t) ? JO.Done(c, by) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var t = c.E<Architect>("target");
            if (t == null)
            {
                return;
            }
            t.Energy = t.MaxEnergy; t.Bleeding = 0; t.UnconsciousCycles = 0;
            c.Step.Vals["by:give"] = by.ID.ToString();
        }
    }

    public sealed class WriteObjective : IObjectiveModule
    {
        public string Id => "write";
        public string Doc => Loc.En("journey_objectives.write_a_book_poem_or_song");
        public ParamDef[] Params => new[] { new ParamDef("topic", "object", true, Loc.En("journey_objectives.what_it_s_about_any_entity")), new ParamDef("to", "architect", false, Loc.En("journey_objectives.who_reads_it")) };
        public string Validate(StepCtx c)
        {
            if (c.E("topic") == null)
            {
                return Loc.En("journey_objectives.write_no_topic");
            }
            if (c.Step.Ents.ContainsKey("to") && !QuestLocate.Reachable(c.E<Architect>("to")))
            {
                return Loc.En("journey_objectives.write_the_reader_isn_t_alive");
            }
            return null;
        }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var writer = JO.By(c, "write");
            if (writer == null)
            {
                return StepStatus.Ongoing;
            }
            if (!c.Step.Ents.ContainsKey("to"))
            {
                return JO.Done(c, writer);
            }
            var to = c.E<Architect>("to");
            if (to == null || !to.IsAlive)
            {
                why = Loc.En("journey_objectives.the_reader_is_gone");
                return StepStatus.Failed;
            }
            bool has = to.Inventory.Concat(new[] { to.MainHeldObject, to.OffHeldObject }).Any(o => o?.CompositionContent?.Subject?.ID == c.Step.Ents["topic"]);
            return has ? JO.Done(c, writer) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("to"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("topic") is Entity t)
            {
                yield return ("topic", t);
            }
            if (c.E("to") is Entity r)
            {
                yield return ("to", r);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            c.Step.Vals["by:write"] = by.ID.ToString();
            if (c.E<Architect>("to") is Architect to)
            {
                var book = new Object(null, "book", new EntityList<Material>() { c.W.Vitalium }, by) { CompositionContent = new Composition("book", by, c.E("topic")) };
                to.Inventory.Add(book);
            }
        }
    }

    // dig on a given block (dig): a buried cache, a grave, a marked spot
    public sealed class DigAtObjective : IObjectiveModule
    {
        public string Id => "dig_at";
        public string Doc => Loc.En("journey_objectives.dig_on_a_marked_block_a");
        public ParamDef[] Params => new[] { new ParamDef("block", "block", true, Loc.En("journey_objectives.where_to_dig")) };
        public string Validate(StepCtx c) => c.E<Block>("block")?.District?.Location == null ? "dig_at: no such block" : null;
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why) { why = null; return JO.By(c, "dig") is Architect by ? JO.Done(c, by) : StepStatus.Ongoing; }
        public Location Place(StepCtx c) => c.E<Block>("block")?.District?.Location;
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("block") is Entity b)
            {
                yield return ("block", b);
            }
        }
        public void Solve(StepCtx c, Architect by) => c.Step.Vals["by:dig"] = by.ID.ToString();
    }

    public sealed class PeerAtObjective : IObjectiveModule
    {
        public string Id => "peer_at";
        public string Doc => Loc.En("journey_objectives.scout_a_place_peer_or_climb");
        public ParamDef[] Params => new[] { new ParamDef("place", "location", false, Loc.En("journey_objectives.the_place")), new ParamDef("structure", "structure", false, Loc.En("journey_objectives.the_building_climb_it_or_peer")) };
        public string Validate(StepCtx c) => c.E("place") == null && c.E("structure") == null ? "peer_at: no place or building" : null;
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why) { why = null; return JO.By(c, "peer", "climb") is Architect by ? JO.Done(c, by) : StepStatus.Ongoing; }
        public Location Place(StepCtx c) => JO.Where(c.E("structure") ?? c.E("place"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            foreach (var k in new[] { "structure", "place" })
            {
                if (c.E(k) is Entity e)
                {
                    yield return (k, e);
                }
            }
        }
        public void Solve(StepCtx c, Architect by) => c.Step.Vals["by:peer"] = by.ID.ToString();
    }

    // Claim a building as the party's own (claim_structure)
    public sealed class ClaimObjective : IObjectiveModule
    {
        public string Id => "claim";
        public string Doc => Loc.En("journey_objectives.claim_a_building_for_your_association");
        public ParamDef[] Params => new[] { new ParamDef("structure", "structure", true, Loc.En("built_in_objectives.the_building")) };
        static bool Ours(StepCtx c, Structure s) => c.W.GamePlayerAssociation?.Residences?.Contains(s) == true;
        public string Validate(StepCtx c)
        {
            var s = c.E<Structure>("structure");
            if (s == null || s.Burned)
            {
                return Loc.En("journey_objectives.claim_the_building_is_gone");
            }
            return Ours(c, s) ? Loc.En("journey_objectives.claim_it_s_ours_already") : null;
        }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var s = c.E<Structure>("structure");
            if (s == null || s.Burned)
            {
                why = Loc.En("journey_objectives.the_building_is_gone");
                return StepStatus.Failed;
            }
            return Ours(c, s) ? JO.Done(c, JO.By(c, "claim")) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => JO.Where(c.E("structure"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("structure") is Entity s)
            {
                yield return ("structure", s);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var s = c.E<Structure>("structure");
            if (s != null)
            {
                c.W.GamePlayerAssociation.Residences.Add(s);
            }
            c.Step.Vals["by:claim"] = by.ID.ToString();
        }
    }

    public sealed class BurnOneObjective : IObjectiveModule
    {
        public string Id => "burn_one";
        public string Doc => Loc.En("journey_objectives.burn_one_building_down_raze_inside");
        public ParamDef[] Params => new[] { new ParamDef("structure", "structure", true, Loc.En("built_in_objectives.the_building")) };
        public string Validate(StepCtx c) { var s = c.E<Structure>("structure"); return s == null ? "burn_one: no building" : s.Burned ? "burn_one: it's burnt already" : null; }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var s = c.E<Structure>("structure");
            if (s == null)
            {
                why = Loc.En("journey_objectives.the_building_is_gone");
                return StepStatus.Failed;
            }
            bool lit = JO.By(c, "raze") != null;
            bool burnt = s.Burned || (s.Rooms.Count > 0 && s.Rooms.All(Fire.BurntOut)) || (lit && s.Rooms.Any(Fire.BurntOut));
            return lit && burnt ? JO.Done(c, JO.By(c, "raze")) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => JO.Where(c.E("structure"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("structure") is Entity s)
            {
                yield return ("structure", s);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var s = c.E<Structure>("structure");
            if (s != null)
            {
                s.Burned = true;
            }
            c.Step.Vals["by:raze"] = by.ID.ToString();
        }
    }

    public sealed class DuelObjective : IObjectiveModule
    {
        public string Id => "duel";
        public string Doc => Loc.En("journey_objectives.beat_someone_one_on_one_no");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, Loc.En("journey_objectives.the_champion")) };
        public string Validate(StepCtx c)
        {
            var t = c.E<Architect>("target");
            if (!QuestLocate.Reachable(t))
            {
                return Loc.En("journey_objectives.duel_the_champion_isn_t_alive");
            }
            return t.Bound ? Loc.En("journey_objectives.duel_they_re_held") : null;
        }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            var hitters = c.Party.Where(a => c.V(Loc.En("journey_objectives.hit") + a.ID) == "1").ToList();
            if (hitters.Count > 1)
            {
                why = Loc.En("journey_objectives.it_wasn_t_one_on_one");
                return StepStatus.Failed;
            }
            if (t == null)
            {
                why = Loc.En("journey_objectives.the_champion_is_gone");
                return StepStatus.Failed;
            }
            bool beaten = !t.IsAlive || CaptureObjective.Defeated(t) || t.ArchitectsWhoISurrenderedTo.Any(a => c.Party.Contains(a));
            if (!beaten)
            {
                return StepStatus.Ongoing;
            }
            if (hitters.Count == 0)
            {
                why = Loc.En("journey_objectives.someone_else_beat_them");
                return StepStatus.Failed;
            }
            return JO.Done(c, hitters[0]);
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var t = c.E<Architect>("target");
            c.Step.Vals[Loc.En("journey_objectives.hit") + by.ID] = "1";
            if (t != null)
            {
                t.IsAlive = false;
            }
        }
    }

    public sealed class LetGoObjective : IObjectiveModule
    {
        public string Id => "let_go";
        public string Doc => Loc.En("journey_objectives.release_someone_who_s_held_untie");
        public ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who.") };
        public string Validate(StepCtx c)
        {
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                return "let_go: they aren't alive";
            }
            return t.Bound || t.DraggedBy != null || CaptureObjective.Defeated(t) ? null : "let_go: they aren't held";
        }
        public void Begin(StepCtx c) { }
        public StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("built_in_objectives.they_died");
                return StepStatus.Failed;
            }
            var by = JO.By(c, "free", "let_go");
            return by != null && !t.Bound && t.DraggedBy == null && !c.Party.Contains(t) ? JO.Done(c, by) : StepStatus.Ongoing;
        }
        public Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            if (c.E("target") is Entity t)
            {
                yield return ("target", t);
            }
        }
        public void Solve(StepCtx c, Architect by)
        {
            var t = c.E<Architect>("target");
            if (t != null)
            {
                t.Bound = false;
                t.DraggedBy = null;
            }
            c.Step.Vals["by:free"] = by.ID.ToString();
        }
    }

    public static class JourneyObjectives
    {
        public static void RegisterAll()
        {
            QuestModules.Register(new GiveObjective());
            QuestModules.Register(new TameObjective());
            QuestModules.Register(new PerformObjective());
            QuestModules.Register(new HealObjective());
            QuestModules.Register(new WriteObjective());
            QuestModules.Register(new DigAtObjective());
            QuestModules.Register(new PeerAtObjective());
            QuestModules.Register(new ClaimObjective());
            QuestModules.Register(new BurnOneObjective());
            QuestModules.Register(new DuelObjective());
            QuestModules.Register(new LetGoObjective());
        }
    }
}
