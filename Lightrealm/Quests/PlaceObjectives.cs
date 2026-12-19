using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Quests
{
    // Objectives about devices and places

    static class Where
    {
        public static Location Of(Structure s) => s?.Block?.District?.Location;
        public static string Name(Structure s) => s == null ? Loc.En("place_objectives.the_building") : (s.Name ?? ("the " + s.Type));
        // A party member inside this building right now
        public static Architect Inside(StepCtx c, Structure s) => s == null ? null : c.Party.FirstOrDefault(a => a.IsAlive && a.Room?.Structure == s);
        public static void Mark(Location l)
        {
            var p = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty;
            if (p != null && l?.Region != null && !p.CurrentlyMarkedRegions.Contains(l.Region))
            {
                p.CurrentlyMarkedRegions.Add(l.Region);
            }
        }
    }

    public sealed class RepairObjective : ObjectiveBase
    {
        public override string Id => "repair";
        public override string Doc => Loc.En("place_objectives.mend_a_broken_device_bring_a");
        public override ParamDef[] Params => new[] { new ParamDef("device", "object", true, Loc.En("built_in_objectives.the_device")), new ParamDef("part", "object", false, Loc.En("place_objectives.the_part_or_anything_of_its")), new ParamDef("purpose", "string", false, Loc.En("built_in_objectives.what_it_does_in_words")) };
        public override string Validate(StepCtx c)
        {
            var o = c.E<Object>("device");
            if (o == null)
            {
                return Loc.En("place_objectives.repair_the_device_doesn_t_exist");
            }
            if (QuestLocate.Item(o).At == null && o.ConsoleDropLocation == null)
            {
                return Loc.En("place_objectives.repair_it_can_t_be_found");
            }
            if (c.Step.Ents.ContainsKey("part") && c.E<Object>("part") == null)
            {
                return Loc.En("place_objectives.repair_the_part_doesn_t_exist");
            }
            if (c.E<Object>("part") is Object p && QuestLocate.Item(p).At == null && !c.Party.Any(a => QuestLocate.Holds(a, p)))
            {
                return Loc.En("place_objectives.repair_the_part_can_t_be");
            }
            return null;
        }
        public override void Begin(StepCtx c)
        {
            if (c.E<Object>("device") is Object o && c.V("repairedby") == null)
            {
                o.ConsoleBroken = true;
                o.ConsoleOn = false;
            }
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var o = c.E<Object>("device");
            if (o == null)
            {
                why = Loc.En("built_in_objectives.the_device_was_destroyed");
                return StepStatus.Failed;
            }
            if (o.ConsoleBroken || !o.ConsoleOn || !int.TryParse(c.V("repairedby"), out int bid))
            {
                return StepStatus.Ongoing;
            }
            c.By = QuestLocate.Live(bid) as Architect ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) { var o = c.E<Object>("device"); return QuestLocate.Item(o).At ?? o?.ConsoleDropLocation; }
        public override void Solve(StepCtx c, Architect by) { var o = c.E<Object>("device"); o.ConsoleBroken = false; o.ConsoleOn = true; o.LastToggler = by; c.Step.Vals["repairedby"] = by.ID.ToString(); }
    }

    // Two or three devices of one network, all set the same way
    public sealed class NetworkObjective : ObjectiveBase
    {
        public override string Id => "network";
        public override string Doc => Loc.En("place_objectives.set_every_device_of_a_network");
        public override ParamDef[] Params => new[] { new ParamDef("device", "object", true, Loc.En("place_objectives.the_first_device")), new ParamDef("device2", "object", true, Loc.En("place_objectives.the_second")), new ParamDef("device3", "object", false, Loc.En("place_objectives.a_third")), new ParamDef("on", "bool", false, Loc.En("place_objectives.true_on_default_false_off")) };
        bool WantOn(StepCtx c) => c.V("on", "true") != "false";
        static IEnumerable<Object> All(StepCtx c) => new[] { "device", "device2", "device3" }.Select(c.E<Object>).Where(o => o != null);
        public override string Validate(StepCtx c)
        {
            if (c.E<Object>("device") == null || c.E<Object>("device2") == null)
            {
                return Loc.En("place_objectives.network_a_device_doesn_t_exist");
            }
            if (All(c).All(o => o.ConsoleOn == WantOn(c)))
            {
                return Loc.En("place_objectives.network_they_re_all_set_already");
            }
            return All(c).Any(o => QuestLocate.Item(o).At == null && o.ConsoleDropLocation == null) ? Loc.En("place_objectives.network_a_device_can_t_be") : null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var all = All(c).ToList();
            if (all.Count < 2)
            {
                why = Loc.En("place_objectives.a_device_of_the_network_was");
                return StepStatus.Failed;
            }
            bool want = WantOn(c);
            // one more set: say where the next one is
            int set = all.Count(o => o.ConsoleOn == want && o.LastToggler != null && c.Party.Contains(o.LastToggler));
            if (set < all.Count && c.I("set") < set)
            {
                c.Step.Vals["set"] = set.ToString();
                var next = all.First(o => !(o.ConsoleOn == want && o.LastToggler != null && c.Party.Contains(o.LastToggler)));
                var at = Place(c);
                c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("place_objectives.of_set_the_next_the_at", ("set", set), ("all_count", all.Count), ("purpose", Devices.Purpose(next)), ("at", at?.Name)), Color.Magenta, new EntityList<Entity>() { next });
                if (c.Q != null)
                {
                    QuestRuntime.Journal(c.Q, c.Step, Loc.En("place_objectives.the_rest_of_the_network_next", ("T", (want ? "Wake" : "Silence")), ("purpose", Devices.Purpose(next)), ("at", at?.Name), ("set", set), ("all", all.Count)), at);
                }
            }
            if (set < all.Count)
            {
                return StepStatus.Ongoing;
            }
            c.By = all.Select(o => o.LastToggler).LastOrDefault(c.Party.Contains);
            return StepStatus.Done;
        }
        // the next device still to set (its place is the lead)
        public override Location Place(StepCtx c)
        {
            bool want = WantOn(c);
            var next = All(c).FirstOrDefault(o => !(o.ConsoleOn == want && o.LastToggler != null && c.Party.Contains(o.LastToggler))) ?? c.E<Object>("device");
            return next == null ? null : QuestLocate.Item(next).At ?? next.ConsoleDropLocation;
        }
        public override void Solve(StepCtx c, Architect by) { foreach (var o in All(c)) { o.ConsoleOn = WantOn(c); o.LastToggler = by; } }
    }

    public sealed class HoldObjective : ObjectiveBase
    {
        public override string Id => "hold";
        public override string Doc => Loc.En("place_objectives.hold_a_building_or_place_for");
        public override ParamDef[] Params => new[] { new ParamDef("structure", "structure", false, Loc.En("place_objectives.the_building_to_hold")), new ParamDef("place", "location", false, Loc.En("place_objectives.or_a_whole_place")),
                                                     new ParamDef("cycles", "int", false, Loc.En("place_objectives.how_long_900")), new ParamDef("waves", "int", false, Loc.En("place_objectives.how_many_waves_3")) };
        public override string Validate(StepCtx c) => c.E("structure") == null && c.E("place") == null ? Loc.En("place_objectives.hold_no_building_or_place") : null;
        public static int Length(StepCtx c) => Math.Max(60, c.I("cycles", 900));
        public static Architect Holder(StepCtx c)
        {
            // inside, or on its doorstep (its block): fighting at the door is still holding it
            if (c.E<Structure>("structure") is Structure s)
            {
                return Where.Inside(c, s) ?? c.Party.FirstOrDefault(a => a.IsAlive && a.UnconsciousCycles <= 0 && a.Room == null && a.Block != null && a.Block == s.Block);
            }
            var l = c.E<Location>("place");
            return c.Party.FirstOrDefault(a => a.IsAlive && a.UnconsciousCycles <= 0 && a.Location == l && a.Block != null);
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            if (!c.Party.Any(a => a.IsAlive))
            {
                why = Loc.En("place_objectives.everyone_holding_it_fell");
                return StepStatus.Failed;
            }
            var h = Holder(c);
            long now = (long)c.W.Cycle;
            long last = long.TryParse(c.V("last"), out long l) ? l : now;
            int held = c.I("held");
            if (h == null)
            {
                if (c.V("in") == "1" && held > 0)
                {
                    c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("place_objectives.you_ve_left_your_post_the"), Color.Orange, new EntityList<Entity>());
                    c.Step.Vals["held"] = "0";
                }
                c.Step.Vals["in"] = "0";
                c.Step.Vals["last"] = now.ToString();
                return StepStatus.Ongoing;
            }
            if (c.V("in") != "1")
            {
                h.AnnounceToParty(Loc.S("place_objectives.you_take_your_post_hold_it", ("choice", (Length(c) >= 600 ? Loc.S("place_objectives.for_minute_or_so", ("value", Length(c) / 600), ("choice", (Length(c) >= 1200 ? "s" : ""))) : Loc.S("place_objectives.for_seconds_or_so", ("value", Length(c) / 10))))), Color.Magenta, new EntityList<Entity>());
            }
            c.Step.Vals["in"] = "1";
            held += (int)Math.Clamp(now - last, 0, 60);
            c.Step.Vals["held"] = held.ToString();
            c.Step.Vals["last"] = now.ToString();
            if (held < Length(c))
            {
                return StepStatus.Ongoing;
            }
            c.By = h;
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => Where.Of(c.E<Structure>("structure")) ?? c.E<Location>("place");
        public override void Solve(StepCtx c, Architect by)
        {
            c.Step.Vals["held"] = Length(c).ToString(); c.Step.Vals["in"] = "1";
            if (c.E<Structure>("structure") is Structure s)
            {
                if (s.Rooms.Count == 0)
                {
                    s.Rooms.Add(new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>()));
                }
                by.Room = s.Rooms[0]; by.Block = s.Block; by.District = s.Block?.District; by.Location = Where.Of(s);
            }
            else if (c.E<Location>("place") is Location pl)
            {
                by.Location = pl;
                by.District = pl.Districts[0];
                by.Block = pl.Districts[0].DistrictMap[24];
                by.Room = null;
            }
        }
    }

    public sealed class MarkObjective : ObjectiveBase
    {
        public override string Id => "mark";
        public override string Doc => Loc.En("place_objectives.plant_a_banner_or_beacon_at");
        public override ParamDef[] Params => new[] { new ParamDef("structure", "structure", true, Loc.En("place_objectives.the_building_a_spire_a_tower")), new ParamDef("item", "object", false, Loc.En("place_objectives.the_banner_one_is_handed_over")) };
        public override string Validate(StepCtx c) => c.E<Structure>("structure") == null ? Loc.En("place_objectives.mark_the_building_doesn_t_exist") : Where.Of(c.E<Structure>("structure")) == null ? Loc.En("place_objectives.mark_the_building_isn_t_anywhere") : null;
        public override void Begin(StepCtx c)
        {
            if (c.E<Object>("item") != null)
            {
                return;
            }
            var by = c.Party.Where(a => a.IsAlive).OrderBy(a => a.ID).FirstOrDefault();
            if (by == null)
            {
                return;
            }
            var civ = c.Asker?.Location?.HomeCivilization;
            var banner = new Object(null, "banner", new EntityList<Material>() { civ?.CulturalCloth ?? c.W.Cloths.First() }, c.Asker) { Name = (c.Asker != null ? c.Asker.Name.Split(' ')[0] + "'s" : "A") + " Banner" };
            banner.UpdateNames(true, null, false);
            by.Inventory.Add(banner);
            c.Step.Ent("item", banner);
            by.AnnounceToParty(Loc.S("place_objectives.is_handed", ("by", Game1.Capitalize(by.ReferredToNames[0])), ("banner", banner.Name)), Color.Magenta, new EntityList<Entity>() { banner });
        }
        // Rooms with no stair going up from them
        public static IEnumerable<Room> Top(Structure s) => s.Rooms.Where(r => !r.Objects.OfType<Door>().Any(d => d.Type == "staircase" && d.Direction == "up"));
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            var s = c.E<Structure>("structure"); var b = c.E<Object>("item");
            if (s == null)
            {
                why = Loc.En("journey_objectives.the_building_is_gone");
                return StepStatus.Failed;
            }
            if (b == null)
            {
                if (c.V("begun") == "1")
                {
                    why = Loc.En("place_objectives.the_banner_was_lost");
                    return StepStatus.Failed;
                }
                return StepStatus.Ongoing;
            }
            c.Step.Vals["begun"] = "1";
            var top = Top(s).FirstOrDefault(r => r.Objects.Contains(b));
            if (top == null)
            {
                return StepStatus.Ongoing;
            }
            c.By = c.Party.FirstOrDefault(a => a.IsAlive && a.Room == top) ?? Where.Inside(c, s) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => Where.Of(c.E<Structure>("structure"));
        public override void Solve(StepCtx c, Architect by)
        {
            var s = c.E<Structure>("structure");
            if (s.Rooms.Count == 0)
            {
                s.Rooms.Add(new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>()));
            }
            if (c.E<Object>("item") == null)
            {
                Begin(c);
            }
            var b = c.E<Object>("item"); Lift(b);
            var top = Top(s).First();
            top.Objects.Add(b); b.Room = top; b.Block = s.Block;
            by.Room = top; by.Block = s.Block; by.District = s.Block?.District; by.Location = Where.Of(s);
        }
    }

    public sealed class RazeObjective : ObjectiveBase
    {
        public override string Id => "raze";
        public override string Doc => Loc.En("place_objectives.burn_a_building_to_the_ground");
        public override ParamDef[] Params => new[] { new ParamDef("structure", "structure", true, Loc.En("built_in_objectives.the_building")) };
        public override string Validate(StepCtx c)
        {
            var s = c.E<Structure>("structure");
            if (s == null)
            {
                return Loc.En("place_objectives.raze_the_building_doesn_t_exist");
            }
            if (s.Burned)
            {
                return Loc.En("place_objectives.raze_it_s_already_burnt");
            }
            return Where.Of(s) == null ? Loc.En("place_objectives.raze_the_building_isn_t_anywhere") : null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var s = c.E<Structure>("structure");
            if (s == null)
            {
                why = Loc.En("journey_objectives.the_building_is_gone");
                return StepStatus.Failed;
            }
            if (!s.Burned)
            {
                return StepStatus.Ongoing;
            }
            c.By = (int.TryParse(c.V("by:raze"), out int rid) ? QuestLocate.Live(rid) as Architect : null) ?? c.Party.FirstOrDefault(a => a.IsAlive && a.Location == Where.Of(s)) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => Where.Of(c.E<Structure>("structure"));
        public override void Solve(StepCtx c, Architect by) { var s = c.E<Structure>("structure"); s.Burned = true; s.BurnInterior(); c.Step.Vals["by:raze"] = by.ID.ToString(); }
    }

    public sealed class StripObjective : ObjectiveBase
    {
        public override string Id => "strip";
        public override string Doc => Loc.En("place_objectives.take_everything_that_can_be_carried");
        public override ParamDef[] Params => new[] { new ParamDef("structure", "structure", true, Loc.En("built_in_objectives.the_building")) };
        public override string Validate(StepCtx c) => c.E<Structure>("structure") is Structure s ? (Where.Of(s) == null ? Loc.En("place_objectives.strip_the_building_isn_t_anywhere") : null) : Loc.En("place_objectives.strip_the_building_doesn_t_exist");
        public static List<Object> Left(StepCtx c, Structure s)
        {
            bool Takeable(Object o) => o != null && o.Weight <= RecoverObjective.CarryLimit && !(o is Door) && !(o.Type ?? "").Contains("door") && o.Type != "staircase"
                                       && !Lightrealm.Traps.IsTrap(o.Type) && o.Type != "rope trap" && o.Type != "shock mine" && !o.IsBodyPart && !c.Party.Any(a => QuestLocate.Holds(a, o));
            return s.Rooms.SelectMany(r => r.Objects).Concat(s.HistoricalObjects).Where(Takeable).Distinct().ToList();
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var s = c.E<Structure>("structure");
            if (s == null)
            {
                why = Loc.En("journey_objectives.the_building_is_gone");
                return StepStatus.Failed;
            }
            if (!c.Party.Any(a => a.IsAlive))
            {
                why = Loc.En("place_objectives.nobody_lived_to_carry_it_off");
                return StepStatus.Failed;
            }
            var inside = Where.Inside(c, s);
            if (inside == null || s.Rooms.Count == 0)
            {
                return StepStatus.Ongoing; // judged while you're in it
            }
            int left = Left(c, s).Count;
            if (left > 0)
            {
                if (c.I("left", -1) != left && (c.I("left", -1) == -1 || left % 5 == 0))
                {
                    inside.AnnounceToParty(Loc.S("place_objectives.still_to_take_from", ("where", Where.Name(s)), ("left", left)), Color.Magenta, new EntityList<Entity>());
                }
                c.Step.Vals["left"] = left.ToString();
                return StepStatus.Ongoing;
            }
            c.By = inside;
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => Where.Of(c.E<Structure>("structure"));
        public override void Solve(StepCtx c, Architect by)
        {
            var s = c.E<Structure>("structure");
            foreach (var o in Left(c, s)) { foreach (var r in s.Rooms) r.Objects.Remove(o); s.HistoricalObjects.Remove(o); by.Inventory.Add(o); }
            if (s.Rooms.Count == 0)
            {
                s.Rooms.Add(new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>()));
            }
            by.Room = s.Rooms[0]; by.Block = s.Block; by.District = s.Block?.District; by.Location = Where.Of(s);
        }
    }

    public sealed class OfferObjective : ObjectiveBase
    {
        public override string Id => "offer";
        public override string Doc => "Offer an item at an altar (give it to the altar) and get it back divine (shadesteel/prismite).";
        public override ParamDef[] Params => new[] { new ParamDef("place", "location", true, Loc.En("place_objectives.the_temple_s_town")), new ParamDef("structure", "structure", false, Loc.En("place_objectives.the_shrine")) };
        public override string Validate(StepCtx c)
        {
            var l = c.E<Location>("place");
            if (l == null)
            {
                return Loc.En("place_objectives.offer_no_place");
            }
            return l.AllStructures.Any(s => s.Type == "shrine") ? null : Loc.En("place_objectives.offer_there_s_no_shrine_there");
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            if (!(int.TryParse(c.V("converted"), out int id) && QuestLocate.Live(id) is Object o))
            {
                return StepStatus.Ongoing;
            }
            c.By = c.Party.FirstOrDefault(a => QuestLocate.Holds(a, o));
            return c.By != null ? StepStatus.Done : StepStatus.Ongoing;   // (it lands at your feet: pick it up)
        }
        public override Location Place(StepCtx c) => c.E<Location>("place");
        public override void Solve(StepCtx c, Architect by)
        {
            var o = new Object(null, "dagger", new EntityList<Material>() { c.W.Prismite }, null);
            by.Inventory.Add(o); c.Step.Vals["converted"] = o.ID.ToString();
        }
    }

    // Make a given thing at a forge ("craft", then the recipe)
    public sealed class CraftObjective : ObjectiveBase
    {
        public override string Id => "craft";
        public override string Doc => Loc.En("place_objectives.craft_an_item_of_a_type");
        public override ParamDef[] Params => new[] { new ParamDef("type", "type", true, Loc.En("place_objectives.what_to_make_a_recipe")), new ParamDef("place", "location", false, Loc.En("place_objectives.where_a_town_with_a_forge")) };
        public override string Validate(StepCtx c) => Game1.Recipes.Count == 0 || Game1.Recipes.Any(r => r.Item1 == c.V("type")) ? null : Loc.En("place_objectives.craft_no_recipe_for", ("V", c.V("type")));
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null;
            if (!(int.TryParse(c.V("crafted"), out int id) && QuestLocate.Live(id) is Object o))
            {
                return StepStatus.Ongoing;
            }
            c.By = c.Party.FirstOrDefault(a => QuestLocate.Holds(a, o)) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => c.E<Location>("place");
        public override void Solve(StepCtx c, Architect by)
        {
            var o = new Object(null, c.V("type"), new EntityList<Material>() { c.W.Metals.First() }, by);
            by.Inventory.Add(o); c.Step.Vals["crafted"] = o.ID.ToString();
        }
    }

    public sealed class GatherObjective : ObjectiveBase
    {
        public override string Id => "gather";
        public override string Doc => Loc.En("place_objectives.carry_n_of_a_raw_resource");
        public override ParamDef[] Params => new[] { new ParamDef("type", "type", true, Loc.En("place_objectives.log_ore_stone_pile_sand_bunch")), new ParamDef("count", "int", false, Loc.En("built_in_obstacles.how_many_3")), new ParamDef("biome", "string", false, Loc.En("place_objectives.where_it_s_found_said_in")) };
        public static readonly Dictionary<string, string[]> Biomes = new()
        {
            ["log"] = new[] { "forest", "lightforest", "taiga" }, ["ore"] = new[] { "snowpeak" }, ["stone"] = new[] { "mountain" },
            ["pile"] = new[] { "desert" }, ["bunch"] = new[] { "plains" }, ["block"] = new[] { "tundra", "ice" },
        };
        public override string Validate(StepCtx c) => !Biomes.ContainsKey(c.V("type") ?? "") ? Loc.En("place_objectives.gather_isn_t_gathered", ("V", c.V("type"))) : Nearest(c) == null ? Loc.En("place_objectives.gather_nowhere_in_this_world_yields") : null;
        public static readonly Dictionary<string, string> Words = new() { ["log"] = "logs", ["ore"] = "ore", ["stone"] = "stone", ["pile"] = "sand", ["bunch"] = "fiber", ["block"] = "ice" };
        public static readonly Dictionary<string, string> WhereWords = new() { ["log"] = Loc.En("place_objectives.in_the_forests"), ["ore"] = Loc.En("place_objectives.up_on_the_snowy_peaks"), ["stone"] = Loc.En("place_objectives.in_the_mountains"), ["pile"] = Loc.En("place_objectives.in_the_desert"), ["bunch"] = Loc.En("place_objectives.on_the_plains"), ["block"] = Loc.En("place_objectives.out_on_the_tundra") };
        public static int Count(StepCtx c) => Math.Max(1, c.I("count", 3));
        public static Region Nearest(StepCtx c)
        {
            var w = c.W; var from = c.Asker?.Location?.Region ?? c.Party.FirstOrDefault()?.Location?.Region;
            if (from == null || !Biomes.TryGetValue(c.V("type") ?? "", out var bs))
            {
                return null;
            }
            Region best = null; int bd = int.MaxValue;
            for (int i = 0; i < w.WorldMap.Length; i++)
            {
                var r = w.WorldMap[i];
                if (r == null || r.Location != null || !bs.Contains(r.Biome))
                {
                    continue;
                }
                int d = Math.Abs(r.X - from.X) + Math.Abs(r.Z - from.Z);
                if (d < bd)
                {
                    bd = d;
                    best = r;
                }
            }
            return best;
        }
        public override void Begin(StepCtx c)
        {
            var p = c.W.GamePlayerAssociation?.ActiveParty;
            if (Nearest(c) is Region r && p != null && !p.CurrentlyMarkedRegions.Contains(r))
            {
                p.CurrentlyMarkedRegions.Add(r);
            }
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; string t = c.V("type");
            c.By = c.Party.FirstOrDefault(a => a.Inventory.Count(i => i.Type == t) >= Count(c));
            return c.By != null ? StepStatus.Done : StepStatus.Ongoing;
        }
        public override Location Place(StepCtx c) => null;
        public override void Solve(StepCtx c, Architect by)
        {
            string t = c.V("type");
            var m = t switch { "log" => c.W.Woods.First(), "ore" => c.W.Metals.First(), "pile" => c.W.Sands.FirstOrDefault() ?? c.W.Stones.First(), "bunch" => c.W.Fibers.FirstOrDefault() ?? c.W.Woods.First(), "block" => c.W.Ices.FirstOrDefault() ?? c.W.Stones.First(), _ => c.W.Stones.First() };
            for (int i = by.Inventory.Count(x => x.Type == t); i < Count(c); i++) by.Inventory.Add(new Object(null, t, new EntityList<Material>() { m }, null));
        }
    }

    public sealed class RecoverDocObjective : ObjectiveBase
    {
        public override string Id => "recoverdoc";
        public override string Doc => Loc.En("place_objectives.take_a_document_letter_ledger_will");
        public override ParamDef[] Params => new[] { new ParamDef("item", "object", true, Loc.En("place_objectives.the_document")) };
        public override string Validate(StepCtx c)
        {
            var o = c.E<Object>("item");
            if (o == null)
            {
                return Loc.En("place_objectives.recoverdoc_the_document_doesn_t_exist");
            }
            if (QuestLocate.Item(o).At == null)
            {
                return Loc.En("place_objectives.recoverdoc_it_can_t_be_found");
            }
            if (QuestLocate.Holder(o) is Architect h && !QuestLocate.Reachable(h))
            {
                return Loc.En("place_objectives.recoverdoc_whoever_carries_it_can_t");
            }
            return null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var o = c.E<Object>("item");
            if (o == null)
            {
                why = Loc.En("place_objectives.the_document_was_destroyed");
                return StepStatus.Failed;
            }
            var holder = c.Party.FirstOrDefault(a => QuestLocate.Holds(a, o));
            if (holder == null)
            {
                return StepStatus.Ongoing;
            }
            if (c.V("by:read") == null && c.V("toldread") != "1")
            {
                c.Step.Vals["toldread"] = "1";
                holder.AnnounceToParty(Loc.S("place_objectives.you_have_read_it", ("name", o.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { o });
            }
            if (c.V("by:read") == null)
            {
                return StepStatus.Ongoing;
            }
            c.By = QuestLocate.Live(int.Parse(c.V("by:read"))) as Architect ?? holder;
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.Item(c.E<Object>("item")).At;
        public override void Solve(StepCtx c, Architect by) { var o = c.E<Object>("item"); Lift(o); by.Inventory.Add(o); c.Step.Vals["by:read"] = by.ID.ToString(); }
    }

    public sealed class LayObjective : ObjectiveBase
    {
        public override string Id => "lay";
        public override string Doc => Loc.En("place_objectives.lay_an_item_beside_another_thing");
        public override ParamDef[] Params => new[] { new ParamDef("item", "object", true, Loc.En("place_objectives.what_to_lay_down")), new ParamDef("at", "object", true, Loc.En("place_objectives.beside_what_a_headstone")) };
        public override string Validate(StepCtx c)
        {
            var at = c.E<Object>("at");
            if (c.E<Object>("item") == null)
            {
                return Loc.En("place_objectives.lay_the_item_doesn_t_exist");
            }
            if (at == null)
            {
                return Loc.En("place_objectives.lay_there_s_nothing_to_lay");
            }
            return QuestLocate.Item(at).At == null ? Loc.En("place_objectives.lay_it_can_t_be_found") : null;
        }
        // Where the thing stands right now (its room or block), if it's loaded
        static EntityList<Object> Spot(Object at)
        {
            foreach (var a in Game1.LoadedArchitects)
            {
                if (a?.District != null)
                {
                    foreach (var b in a.District.DistrictMap)
                {
                    if (b == null)
                    {
                        continue;
                    }
                    if (b.Objects.Contains(at))
                    {
                        return b.Objects;
                    }
                    foreach (var s in b.Structures)
                    {
                        foreach (var r in s.Rooms)
                        {
                            if (r.Objects.Contains(at))
                            {
                                return r.Objects;
                            }
                        }
                    }
                }
                }
            }
            var kept = QuestLocate.Item(at).Kept;
            if (kept != null)
            {
                foreach (var r in kept.Rooms)
                {
                    if (r.Objects.Contains(at))
                    {
                        return r.Objects;
                    }
                }
            }
            return null;
        }
        public override StepStatus Check(StepCtx c, out string why)
        {
            why = null; var it = c.E<Object>("item"); var at = c.E<Object>("at");
            if (it == null)
            {
                why = Loc.En("built_in_objectives.it_was_destroyed");
                return StepStatus.Failed;
            }
            if (at == null)
            {
                why = Loc.En("place_objectives.the_resting_place_is_gone");
                return StepStatus.Failed;
            }
            var here = Spot(at);
            if (here == null || !here.Contains(it))
            {
                return StepStatus.Ongoing;
            }
            c.By = c.Party.FirstOrDefault(a => a.IsAlive && (a.Room?.Objects == here || a.Block?.Objects == here)) ?? c.Party.FirstOrDefault(a => a.IsAlive);
            return StepStatus.Done;
        }
        public override Location Place(StepCtx c) => QuestLocate.Item(c.E<Object>("at")).At;
        public override void Solve(StepCtx c, Architect by)
        {
            var it = c.E<Object>("item"); var at = c.E<Object>("at");
            Lift(it);
            var (_, s, l) = QuestLocate.Item(at);
            if (s != null)
            {
                if (s.Rooms.Count == 0)
                {
                    s.Rooms.Add(new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>()));
                }
                if (!s.Rooms[0].Objects.Contains(at))
                {
                    s.HistoricalObjects.Remove(at);
                    s.Rooms[0].Objects.Add(at);
                }
                s.Rooms[0].Objects.Add(it);
                by.Room = s.Rooms[0];
                by.Block = s.Block;
            }
        }
    }

    public static class PlaceObjectives
    {
        public static void RegisterAll()
        {
            foreach (var m in new IObjectiveModule[] { new RepairObjective(), new NetworkObjective(), new HoldObjective(), new MarkObjective(), new RazeObjective(),
                                                        new StripObjective(), new OfferObjective(), new CraftObjective(), new GatherObjective(), new RecoverDocObjective(), new LayObjective() })
                QuestModules.Register(m);
        }
    }
}
