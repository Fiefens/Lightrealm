using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    // A base so each objective only says what's special about it
    public abstract class ObjectiveBase : IObjectiveModule
    {
        public abstract string Id { get; }
        public abstract string Doc { get; }
        public abstract ParamDef[] Params { get; }
        public virtual string Validate(StepCtx c)
        {
            foreach (var p in Params.Where(p => p.Required && (p.Kind is "architect" or "object" or "location" or "structure")))
                if (c.E(p.Name) == null)
                {
                    return Loc.En("built_in_objectives.doesn_t_exist", ("id", Id), ("p", p.Name));
                }
            return null;
        }
        public virtual void Begin(StepCtx c) { }
        public abstract StepStatus Check(StepCtx c, out string why);
        public abstract Location Place(StepCtx c);
        public virtual IEnumerable<(string Role, Entity E)> Touched(StepCtx c)
        {
            foreach (var kv in c.Step.Ents)
            {
                var e = QuestLocate.Live(kv.Value);
                if (e != null)
                {
                    yield return (kv.Key, e);
                }
            }
        }
        public abstract void Solve(StepCtx c, Architect by);

        // A party member who's in the same place as e (block and room)
        protected static Architect Beside(StepCtx c, Entity e) => c.Party.FirstOrDefault(a => a.IsAlive && QuestLocate.Together(a, e));

        // tests: move a party member next to someone, as walking there would
        protected static void Walk(Architect by, Architect to)
        {
            if (by == null || to == null)
            {
                return;
            }
            if (to.Block == null && to.District != null)
            {
                to.Block = to.District.DistrictMap[24]; // (unloaded: stand them somewhere)
            }
            by.Location = to.Location; by.District = to.District; by.Room = to.Room;
            if (to.Block != null)
            {
                by.Block = to.Block;
            }
        }

        // tests: take an item out of wherever it is (as picking it up would)
        protected static void Lift(Object o)
        {
            var h = QuestLocate.Holder(o);
            if (h != null)
            {
                if (h.MainHeldObject == o)
                {
                    h.MainHeldObject = null;
                }
                if (h.OffHeldObject == o)
                {
                    h.OffHeldObject = null;
                }
                h.Inventory.Remove(o); h.Clothing.Remove(o);
            }
            var (_, s, l) = QuestLocate.Item(o);
            s?.HistoricalObjects.Remove(o);
            if (s != null)
            {
                foreach (var r in s.Rooms) r.Objects.Remove(o);
            }
            if (l?.Districts != null)
            {
                foreach (var d in l.Districts) foreach (var b in d.DistrictMap) { b?.Objects.Remove(o); b?.BuriedObjects.Remove(o); }
            }
        }
    }

    // things

    public sealed class RecoverObjective : ObjectiveBase
    {
        public const double CarryLimit = 6000;
        public override string Id => "recover";
        public override string Doc => Loc.En("built_in_objectives.get_hold_of_an_item_from");
        public override ParamDef[] Params => new[] { new ParamDef("item", "object", true, Loc.En("built_in_objectives.the_item_to_recover")) };
        public override string Validate(StepCtx c)
        {
            var o = c.E<Object>("item");
            if (o == null)
            {
                return Loc.En("built_in_objectives.recover_the_item_doesn_t_exist");
            }
            if (o.Weight > CarryLimit)
            {
                return Loc.En("built_in_objectives.recover_the_item_is_too_heavy");
            }
            var at = QuestLocate.Item(o);
            if (at.At == null)
            {
                return Loc.En("built_in_objectives.recover_the_item_can_t_be");
            }
            if (at.Holder != null && !QuestLocate.Reachable(at.Holder))
            {
                return Loc.En("built_in_objectives.recover_whoever_carries_it_can_t");
            }
            if (c.Party.Any(a => QuestLocate.Holds(a, o)))
            {
                return Loc.En("built_in_objectives.recover_the_party_already_has_it");
            }
            return null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var o = c.E<Object>("item");
            if (o == null)
            {
                why = Loc.En("built_in_objectives.it_was_destroyed");
                return StepStatus.Failed;
            }
            c.By = c.Party.FirstOrDefault(a => QuestLocate.Holds(a, o));
            if (c.By != null)
            {
                return StepStatus.Done;
            }
            // whoever carries it gives it up once beaten
            var holder = QuestLocate.Holder(o);
            // a dead holder lying here
            if (holder != null && !holder.IsAlive && !c.Party.Contains(holder) && holder.Block?.District?.IsLoaded == true)
            {
                if (holder.MainHeldObject == o)
                {
                    holder.MainHeldObject = null;
                }
                if (holder.OffHeldObject == o)
                {
                    holder.OffHeldObject = null;
                }
                holder.Inventory.Remove(o); holder.Clothing.Remove(o);
                if (holder.Room != null)
                {
                    if (!holder.Room.Objects.Contains(o))
                    {
                        holder.Room.Objects.Add(o);
                    }
                    o.Room = holder.Room;
                }
                else if (!holder.Block.Objects.Contains(o))
                {
                    holder.Block.Objects.Add(o);
                }
                o.Block = holder.Block;
                QuestLocate.Invalidate();
                return StepStatus.Ongoing;
            }
            if (holder != null && holder.IsAlive && !c.Party.Contains(holder) && (CaptureObjective.Defeated(holder) || holder.ArchitectsWhoISurrenderedTo.Any(c.Party.Contains))
                && Beside(c, holder) is Architect winner && holder.Block != null)
            {
                if (holder.MainHeldObject == o)
                {
                    holder.MainHeldObject = null;
                }
                if (holder.OffHeldObject == o)
                {
                    holder.OffHeldObject = null;
                }
                holder.Inventory.Remove(o); holder.Clothing.Remove(o);
                if (holder.Room != null)
                {
                    holder.Room.Objects.Add(o);
                    o.Room = holder.Room;
                }
                else
                {
                    holder.Block.Objects.Add(o);
                }
                o.Block = holder.Block;
                winner.AnnounceToParty(Loc.S("built_in_objectives.throws_down_take_it_just_take", ("holder", Game1.Capitalize(holder.ReferredToNames[0])), ("name", o.ReferredToNames[0])), Microsoft.Xna.Framework.Color.Magenta, new EntityList<Entity>() { holder, o });
            }
            return StepStatus.Ongoing;
        }
        public override Location Place(StepCtx c) => QuestLocate.Item(c.E<Object>("item")).At;
        public override void Solve(StepCtx c, Architect by) { var o = c.E<Object>("item"); Lift(o); by.Inventory.Add(o); }
    }

    // Give an item to a person (its owner, usually), standing with them
    public sealed class ReturnObjective : ObjectiveBase
    {
        public override string Id => "return";
        public override string Doc => Loc.En("built_in_objectives.give_an_item_to_a_person");
        public override ParamDef[] Params => new[] { new ParamDef("item", "object", true, Loc.En("built_in_objectives.the_item_to_give")), new ParamDef("to", "architect", true, Loc.En("built_in_objectives.who_gets_it")) };
        public override string Validate(StepCtx c)
        {
            var to = c.E<Architect>("to");
            if (!QuestLocate.Reachable(to))
            {
                return Loc.En("built_in_objectives.return_the_person_to_give_it");
            }
            return c.E<Object>("item") == null ? Loc.En("built_in_objectives.return_the_item_doesn_t_exist") : null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var to = c.E<Architect>("to"); var o = c.E<Object>("item");
            if (to == null || !to.IsAlive)
            {
                why = Loc.En("built_in_objectives.died_before_it_reached_them", ("to", to?.Name ?? "they"));
                return StepStatus.Failed;
            }
            if (o == null)
            {
                why = Loc.En("built_in_objectives.it_was_destroyed");
                return StepStatus.Failed;
            }
            if (!QuestLocate.Holds(to, o))
            {
                return StepStatus.Ongoing;
            }
            // whoever handed it over (the give command tells the quest), else someone with them
            c.By = (int.TryParse(c.V("by:give"), out int gid) ? QuestLocate.Live(gid) as Architect : null) ?? Beside(c, to) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("to"));
        public override void Solve(StepCtx c, Architect by) { var o = c.E<Object>("item"); var to = c.E<Architect>("to"); Lift(o); to.Inventory.Add(o); Walk(by, to); }
    }

    public sealed class DeliverObjective : ObjectiveBase
    {
        readonly ReturnObjective _give = new ReturnObjective();
        public override string Id => "deliver";
        public override string Doc => Loc.En("built_in_objectives.carry_a_nearby_item_to_someone");
        public override ParamDef[] Params => new[] { new ParamDef("item", "object", true, Loc.En("built_in_objectives.the_item_close_by")), new ParamDef("to", "architect", true, Loc.En("built_in_objectives.who_gets_it")), new ParamDef("giver", "architect", false, Loc.En("built_in_objectives.who_it_s_near")) };
        public override string Validate(StepCtx c)
        {
            var bad = _give.Validate(c);
            if (bad != null)
            {
                return bad.Replace("return:", "deliver:");
            }
            var giver = c.E<Architect>("giver");
            var at = QuestLocate.Item(c.E<Object>("item")).At;
            if (giver != null && at != giver.Location && !c.Party.Any(a => QuestLocate.Holds(a, c.E<Object>("item"))))
            {
                return Loc.En("built_in_objectives.deliver_the_item_isn_t_near");
            }
            return null;
        }
        public override StepStatus Check(StepCtx c, out string why) => _give.Check(c, out why);
        public override Location Place(StepCtx c) => _give.Place(c);
        public override void Solve(StepCtx c, Architect by) => _give.Solve(c, by);
    }

    // have N of a type of thing on you
    public sealed class CollectObjective : ObjectiveBase
    {
        public override string Id => "collect";
        public override string Doc => Loc.En("built_in_objectives.carry_n_of_a_type_of");
        public override ParamDef[] Params => new[] { new ParamDef("type", "type", true, Loc.En("built_in_objectives.object_type")), new ParamDef("count", "int", false, Loc.En("built_in_objectives.how_many_1")) };
        public override string Validate(StepCtx c) => string.IsNullOrEmpty(c.V("type")) ? Loc.En("built_in_objectives.collect_no_type") : null;
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; string t = c.V("type"); int n = Math.Max(1, c.I("count", 1));
            c.By = c.Party.FirstOrDefault(a => a.Inventory.Count(i => i.Type == t) >= n);
            return c.By != null ? StepStatus.Done : StepStatus.Ongoing;
        }
        public override Location Place(StepCtx c) => c.E<Location>("place");
        public override void Solve(StepCtx c, Architect by)
        {
            for (int i = by.Inventory.Count(x => x.Type == c.V("type")); i < Math.Max(1, c.I("count", 1)); i++)
                by.Inventory.Add(new Object(null, c.V("type"), new EntityList<Material>() { c.W.Vitalium }, null));
        }
    }

    // people

    public sealed class KillObjective : ObjectiveBase
    {
        public override string Id => "kill";
        public override string Doc => Loc.En("built_in_objectives.a_named_person_must_die");
        public override ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who.") };
        public override string Validate(StepCtx c) => QuestLocate.Reachable(c.E<Architect>("target")) ? null : Loc.En("built_in_objectives.kill_the_target_isn_t_alive");
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var t = c.E<Architect>("target");
            if (t != null && t.IsAlive)
            {
                return StepStatus.Ongoing;
            }
            c.By = (t != null ? c.Party.FirstOrDefault(a => a.Block != null && a.Block == t.Block) : null) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public override void Solve(StepCtx c, Architect by) { var t = c.E<Architect>("target"); Walk(by, t); t.IsAlive = false; }
    }

    // Free a captive: unbound, with you
    public sealed class FreeObjective : ObjectiveBase
    {
        public override string Id => "free";
        public override string Doc => Loc.En("built_in_objectives.free_a_bound_captive");
        public override ParamDef[] Params => new[] { new ParamDef("captive", "architect", true, Loc.En("built_in_objectives.who_s_held")) };
        public override string Validate(StepCtx c)
        {
            var a = c.E<Architect>("captive");
            if (!QuestLocate.Reachable(a))
            {
                return Loc.En("built_in_objectives.free_the_captive_isn_t_alive");
            }
            return a.Bound ? null : Loc.En("built_in_objectives.free_they_aren_t_held");
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var a = c.E<Architect>("captive");
            if (a == null || !a.IsAlive)
            {
                why = $"{a?.Name ?? Loc.En("built_in_objectives.the_captive")} died";
                return StepStatus.Failed;
            }
            if (a.Bound)
            {
                return StepStatus.Ongoing;
            }
            // freed by the party
            c.By = (int.TryParse(c.V("by:free"), out int fid) ? QuestLocate.Live(fid) as Architect : null) ?? Beside(c, a);
            return c.By != null ? StepStatus.Done : StepStatus.Ongoing;
        }
        public override Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("captive"));
        public override void Solve(StepCtx c, Architect by) { var a = c.E<Architect>("captive"); a.Bound = false; Walk(by, a); }
    }

    public sealed class CaptureObjective : ObjectiveBase
    {
        public override string Id => "capture";
        public override string Doc => Loc.En("built_in_objectives.make_someone_yield_with_bring_then");
        public override ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who."), new ParamDef("bring", "architect", false, Loc.En("built_in_objectives.who_wants_them_brought_alive_and")) };
        public override string Validate(StepCtx c)
        {
            if (!QuestLocate.Reachable(c.E<Architect>("target")))
            {
                return Loc.En("built_in_objectives.capture_the_target_isn_t_alive");
            }
            if (c.Step.Ents.ContainsKey("bring") && !QuestLocate.Findable(c.E<Architect>("bring")))
            {
                return Loc.En("built_in_objectives.capture_whoever_wants_them_brought_is");
            }
            return null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = $"{t?.Name ?? Loc.En("built_in_objectives.the_target")} died";
                return StepStatus.Failed;
            }
            // on someone else's rope (a rival crew got there first): not yours until that one is beaten
            if (t.DraggedBy is Architect rival && rival.IsAlive && !c.Party.Contains(rival) && !Defeated(rival))
            {
                return StepStatus.Ongoing;
            }
            // veiled by one of you (Ethereality): held in the fractal realm, like a captive
            var veiler = t.VeiledById != 0 ? c.Party.FirstOrDefault(p => p.ID == t.VeiledById && p.IsAlive) : null;
            bool beaten = t.Bound || veiler != null || t.ArchitectsWhoISurrenderedTo.Any(a => c.Party.Contains(a)) || TryYield(t, c.Party);
            if (!beaten)
            {
                return StepStatus.Ongoing;
            }
            var bring = c.E<Architect>("bring");
            if (bring == null)
            {
                // they yielded to one of you
                c.By = t.ArchitectsWhoISurrenderedTo.FirstOrDefault(c.Party.Contains) ?? veiler ?? Beside(c, t);
                return c.By != null ? StepStatus.Done : StepStatus.Ongoing;
            }
            // to be brought in: tied, on a party member's rope, standing with whoever wants them
            if (!bring.IsAlive)
            {
                why = Loc.En("built_in_objectives.who_wanted_them_brought_died", ("bring", bring.Name));
                return StepStatus.Failed;
            }
            if (c.V("phase") != "bring")
            {
                c.Step.Vals["phase"] = "bring";
                c.Step.Vals["at"] = (QuestLocate.WhereIs(bring)?.ID ?? 0).ToString();   // (the next place to go is theirs - not news)
                var lead = c.Party.FirstOrDefault(a => a.IsAlive);
                string where = QuestLocate.WhereIs(bring)?.Name ?? Loc.En("built_in_objectives.wherever_they_are");
                lead?.AnnounceToParty(Loc.S("built_in_objectives.tie_up_and_bring_them_to", ("name", t.ReferredToNames[0]), ("bring", bring.Name), ("where", where)), Microsoft.Xna.Framework.Color.Magenta, new EntityList<Entity>() { t, bring });
                if (c.Q != null)
                {
                    QuestRuntime.Journal(c.Q, c.Step, Loc.En("built_in_objectives.tie_up_and_bring_them_to_2", ("t", t.Name), ("bring", bring.Name), ("where", where)), QuestLocate.WhereIs(bring));
                }
            }
            if (t.Bound && t.DraggedBy != null && c.Party.Contains(t.DraggedBy) && t.Block != null && t.Block == bring.Block && t.Room == bring.Room)
            {
                c.By = t.DraggedBy;
                t.DraggedBy = null;   // handed over: they stay here, tied, with whoever wanted them
                return StepStatus.Done;
            }
            return StepStatus.Ongoing;
        }
        public static bool TryYield(Architect t, IList<Architect> party)
        {
            if (t == null || !t.IsAlive || !Defeated(t))
            {
                return false;
            }
            var winner = party.FirstOrDefault(a => a.IsAlive && QuestLocate.Together(a, t));
            if (winner == null)
            {
                return false;
            }
            t.ArchitectsWhoISurrenderedTo.Add(winner);
            winner.ArchitectsWhoSurrenderedToMe.Add(t);
            t.TargetArchitect = null; t.Task = ""; t.CyclesLeftInTask = 0; t.CombatCycles = 0;
            t.Bleeding = 0;
            t.HoldCycles = Math.Max(t.HoldCycles, 1500);   // they stay where they knelt, waiting to be tied
            winner.AnnounceToParty(Loc.S("built_in_objectives.drops_to_their_knees_enough_i", ("name", Game1.Capitalize(t.ReferredToNames[0]))), Microsoft.Xna.Framework.Color.Magenta, new EntityList<Entity>() { t });
            return true;
        }

        // beaten: knocked out, or worn down to under a third of their energy
        public static bool Defeated(Architect t) => t.UnconsciousCycles > 0 || t.Energy <= t.MaxEnergy * 0.3m;
        public override Location Place(StepCtx c) => c.V("phase") == "bring" && c.E<Architect>("bring") is Architect b ? QuestLocate.WhereIs(b) : QuestLocate.WhereIs(c.E<Architect>("target"));
        public override void Solve(StepCtx c, Architect by)
        {
            var t = c.E<Architect>("target"); Walk(by, t); t.ArchitectsWhoISurrenderedTo.Add(by);
            if (c.E<Architect>("bring") is Architect b)
            {
                // tied, led to them
                c.Step.Vals["phase"] = "bring";
                Walk(by, b);
                t.Bound = true; t.DraggedBy = by;
                t.Location = b.Location; t.District = b.District; t.Block = b.Block; t.Room = b.Room;
            }
        }
    }

    // speak with someone (any talk)
    public sealed class TalkObjective : ObjectiveBase
    {
        public override string Id => "talk";
        public override string Doc => Loc.En("built_in_objectives.talk_to_someone");
        public override ParamDef[] Params => new[] { new ParamDef("who", "architect", true, "Who.") };
        public override string Validate(StepCtx c) => QuestLocate.Reachable(c.E<Architect>("who")) ? null : Loc.En("built_in_objectives.talk_they_aren_t_alive_and");
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var w = c.E<Architect>("who");
            if (w == null || !w.IsAlive)
            {
                why = Loc.En("built_in_objectives.they_died");
                return StepStatus.Failed;
            }
            if (c.V("talked") != "1")
            {
                return StepStatus.Ongoing;
            }
            c.By = Beside(c, w) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("who"));
        public override void Solve(StepCtx c, Architect by) { Walk(by, c.E<Architect>("who")); c.Step.Vals["talked"] = "1"; }
    }

    // places, devices

    // Get to a place
    public sealed class ReachObjective : ObjectiveBase
    {
        public override string Id => "reach";
        public override string Doc => Loc.En("built_in_objectives.arrive_at_a_location");
        public override ParamDef[] Params => new[] { new ParamDef("place", "location", true, "Where.") };
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var l = c.E<Location>("place");
            c.By = c.Party.FirstOrDefault(a => a.IsAlive && a.Location == l && a.Block != null);
            return c.By != null ? StepStatus.Done : StepStatus.Ongoing;
        }
        public override Location Place(StepCtx c) => c.E<Location>("place");
        public override void Solve(StepCtx c, Architect by) { var l = c.E<Location>("place"); by.Location = l; by.District = l.Districts[0]; by.Block = l.Districts[0].DistrictMap[24]; by.Room = null; }
    }

    public sealed class DeviceObjective : ObjectiveBase
    {
        public override string Id => "device";
        public override string Doc => Loc.En("built_in_objectives.turn_a_device_console_on_or");
        public override ParamDef[] Params => new[] { new ParamDef("device", "object", true, Loc.En("built_in_objectives.the_device")), new ParamDef("on", "bool", false, Loc.En("built_in_objectives.true_turn_it_on_default_false")), new ParamDef("purpose", "string", false, Loc.En("built_in_objectives.what_it_does_in_words")) };
        bool WantOn(StepCtx c) => c.V("on", "true") != "false";
        public override string Validate(StepCtx c)
        {
            var o = c.E<Object>("device");
            if (o == null)
            {
                return Loc.En("built_in_objectives.device_it_doesn_t_exist");
            }
            if (o.ConsoleOn == WantOn(c))
            {
                return Loc.En("built_in_objectives.device_it_s_already_that_way");
            }
            return QuestLocate.Item(o).At == null && o.ConsoleDropLocation == null ? Loc.En("built_in_objectives.device_it_can_t_be_found") : null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var o = c.E<Object>("device");
            if (o == null)
            {
                why = Loc.En("built_in_objectives.the_device_was_destroyed");
                return StepStatus.Failed;
            }
            if (o.ConsoleOn != WantOn(c) || o.LastToggler == null || !c.Party.Contains(o.LastToggler))
            {
                return StepStatus.Ongoing;
            }
            c.By = o.LastToggler;
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) { var o = c.E<Object>("device"); return QuestLocate.Item(o).At ?? o?.ConsoleDropLocation; }
        public override void Solve(StepCtx c, Architect by) { var o = c.E<Object>("device"); o.ConsoleOn = WantOn(c); o.LastToggler = by; }
    }

    public sealed class ClearObjective : ObjectiveBase
    {
        public override string Id => "clear";
        public override string Doc => Loc.En("built_in_objectives.leave_nothing_alive_in_a_building");
        public override ParamDef[] Params => new[] { new ParamDef("structure", "structure", false, Loc.En("built_in_objectives.the_building")), new ParamDef("place", "location", false, Loc.En("built_in_objectives.or_a_whole_location")) };
        public override string Validate(StepCtx c) => c.E("structure") == null && c.E("place") == null ? Loc.En("built_in_objectives.clear_no_structure_or_place") : null;
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            if (c.E<Structure>("structure") is Structure s)
            {
                var inside = c.Party.FirstOrDefault(a => a.IsAlive && a.Room?.Structure == s);
                if (inside == null || s.Rooms.Count == 0)
                {
                    return StepStatus.Ongoing; // only judged while loaded and there
                }
                bool any = s.Rooms.Any(r => r.Architects.Any(a => a.IsAlive && !c.Party.Contains(a)));
                c.By = inside;
                return any ? StepStatus.Ongoing : StepStatus.Done;
            }
            var l = c.E<Location>("place");
            if (l == null)
            {
                return StepStatus.Ongoing;
            }
            bool loaded = l.Districts.Any(d => d.IsLoaded);
            bool clear = l.TruePopulation() == 0 && (!loaded || !Game1.LoadedArchitects.Any(a => a.IsAlive && !c.Party.Contains(a)));
            c.By = c.Party.FirstOrDefault(a => a.IsAlive && a.Location == l) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return clear ? StepStatus.Done : StepStatus.Ongoing;
        }
        public override Location Place(StepCtx c) => c.E<Structure>("structure")?.Block?.District?.Location ?? c.E<Location>("place");
        public override void Solve(StepCtx c, Architect by)
        {
            if (c.E<Structure>("structure") is Structure s)
            {
                if (s.Rooms.Count == 0)
                {
                    s.Rooms.Add(new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>()));
                }
                foreach (var r in s.Rooms)
                {
                    foreach (var a in r.Architects.ToList())
                    {
                        if (!c.Party.Contains(a))
                        {
                            a.IsAlive = false;
                        }
                    }
                }
                by.Room = s.Rooms[0]; by.Block = s.Block; by.District = s.Block?.District; by.Location = s.Block?.District?.Location;
            }
            else
            {
                c.Step.Vals["solved"] = "1";
            }
        }
    }

    public sealed class PersuadeObjective : ObjectiveBase
    {
        public override string Id => "persuade";
        public override string Doc => Loc.En("built_in_objectives.persuade_someone_to_do_something_one");
        public override ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who."), new ParamDef("ask", "string", true, (Loc.En("built_in_objectives.what") + " ") + string.Join(", ", Persuasion.Asks.Keys)),
                                                     new ParamDef("other", "architect", false, Loc.En("built_in_objectives.the_other_person_the_ask_is")), new ParamDef("item", "object", false, Loc.En("built_in_objectives.the_item_the_ask_is_about")) };
        public override string Validate(StepCtx c)
        {
            if (!QuestLocate.Reachable(c.E<Architect>("target")))
            {
                return Loc.En("built_in_objectives.persuade_the_target_isn_t_alive");
            }
            return Persuasion.Asks.ContainsKey(c.V("ask") ?? "") ? null : Loc.En("built_in_objectives.persuade_no_such_ask", ("V", c.V("ask")));
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("built_in_objectives.died_before_they_could_be_persuaded", ("t", t?.Name ?? "they"));
                return StepStatus.Failed;
            }
            if (c.V("refused") == "1")
            {
                why = Loc.En("built_in_objectives.won_t_be_persuaded", ("t", t.Name));
                return StepStatus.Failed;
            }
            if (!int.TryParse(c.V("by:persuaded"), out int bid))
            {
                return StepStatus.Ongoing;
            }
            c.By = QuestLocate.Live(bid) as Architect;
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public override void Solve(StepCtx c, Architect by) { Walk(by, c.E<Architect>("target")); c.Step.Vals["by:persuaded"] = by.ID.ToString(); }
    }

    public sealed class ConfrontObjective : ObjectiveBase
    {
        public override string Id => "confront";
        public override string Doc => Loc.En("built_in_objectives.confront_someone_with_a_demand_item");
        public override ParamDef[] Params => new[] { new ParamDef("target", "architect", true, "Who."), new ParamDef("demand", "string", true, Loc.En("built_in_objectives.item_pay_leave_or_come")),
                                                     new ParamDef("item", "object", false, Loc.En("built_in_objectives.for_item_what_they_must_give")), new ParamDef("other", "architect", false, Loc.En("built_in_objectives.for_pay_leave_who_it_s")) };
        public override string Validate(StepCtx c)
        {
            if (!QuestLocate.Reachable(c.E<Architect>("target")))
            {
                return Loc.En("built_in_objectives.confront_the_target_isn_t_alive");
            }
            string d = c.V("demand");
            if (!Persuasion.Demands.Contains(d))
            {
                return Loc.En("built_in_objectives.confront_no_such_demand", ("d", d));
            }
            if (d == "item" && (c.E<Object>("item") == null || !QuestLocate.Holds(c.E<Architect>("target"), c.E<Object>("item"))))
            {
                return Loc.En("built_in_objectives.confront_they_don_t_have_the");
            }
            return null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var t = c.E<Architect>("target");
            if (t == null || !t.IsAlive)
            {
                why = Loc.En("built_in_objectives.died_before_giving_in", ("t", t?.Name ?? "they"));
                return StepStatus.Failed;
            }
            if (!int.TryParse(c.V("complied"), out int bid))
            {
                return StepStatus.Ongoing;
            }
            c.By = QuestLocate.Live(bid) as Architect;
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.WhereIs(c.E<Architect>("target"));
        public override void Solve(StepCtx c, Architect by)
        {
            var t = c.E<Architect>("target"); Walk(by, t);
            if (c.V("demand") == "item" && c.E<Object>("item") is Object o)
            {
                Lift(o);
                by.Inventory.Add(o);
            }
            c.Step.Vals["complied"] = by.ID.ToString();
        }
    }

    public static class BuiltInObjectives
    {
        public static void RegisterAll()
        {
            foreach (var m in new IObjectiveModule[] { new RecoverObjective(), new ReturnObjective(), new DeliverObjective(), new CollectObjective(),
                                                        new KillObjective(), new FreeObjective(), new CaptureObjective(), new TalkObjective(),
                                                        new ReachObjective(), new DeviceObjective(), new ClearObjective(),
                                                        new PersuadeObjective(), new ConfrontObjective() })
                QuestModules.Register(m);
        }
    }
}
