using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Quests
{
    public abstract class ObstacleBase : IObstacleModule
    {
        public abstract string Id { get; }
        public abstract string Doc { get; }
        public virtual ParamDef[] Params => new[] { new ParamDef("count", "int", false, Loc.En("built_in_obstacles.how_many")) };
        public abstract bool Fits(string objective, StepCtx c);
        public virtual void Spawn(StepCtx c, ObstacleSpec o, District d) { }
        public virtual void Tick(StepCtx c, ObstacleSpec o) { }
        public virtual void AfterDone(StepCtx c, ObstacleSpec o) { }
        public virtual void Despawn(StepCtx c, ObstacleSpec o)
        {
            foreach (int id in o.Live)
                if (QuestLocate.Live(id) is Object ob)
                {
                    // wherever it ended up (picked up, moved), it's gone for good
                    ob.Room?.Objects.Remove(ob); ob.Block?.Objects.Remove(ob);
                    QuestLocate.Holder(ob)?.Inventory.Remove(ob);
                    ob.AwareArchitects.Clear();
                    ob.Delete();
                }
            o.Live.Clear();
        }

        protected static int Count(ObstacleSpec o, int def) => int.TryParse(o.Vals.TryGetValue("count", out var v) ? v : null, out int n) ? n : def;

        // Party level (the opposition is matched to it)
        public static int PartyLevel(StepCtx c) => c.Party.Count == 0 ? 1 : Math.Max(1, (int)Math.Round(c.Party.Average(a => a.Level)));

        public static (Entity Thing, Room Room, Block Block) Anchor(StepCtx c, District d)
        {
            // what the objective is about comes first
            var keys = c.Step?.Objective switch
            {
                "device" or "repair" => new[] { "device", "structure" },
                "network" => new[] { "device", "device2", "device3" },
                "hold" or "mark" => new[] { "structure", "place" },
                "recoverdoc" => new[] { "item" },
                "lay" => new[] { "at" },
                "free" => new[] { "captive" },
                "kill" or "capture" or "subdue" or "confront" or "persuade" => new[] { "target" },
                "clear" or "raze" or "strip" => new[] { "structure" },
                "return" or "deliver" => new[] { "to" },
                _ => new[] { "item", "captive", "target", "device", "structure", "who", "to" },
            };
            foreach (var key in keys)
            {
                var e = c.E(key);
                switch (e)
                {
                    case Architect a when a.District == d && a.Block != null: return (a, a.Room, a.Block);
                    case Object ob:
                        var holder = QuestLocate.Holder(ob);
                        if (holder != null && holder.District == d && holder.Block != null)
                        {
                            return (ob, holder.Room, holder.Block);
                        }
                        if (ob.Room != null && ob.Room.Structure?.Block?.District == d && ob.Room.Objects.Contains(ob))
                        {
                            return (ob, ob.Room, ob.Room.Structure.Block);
                        }
                        // where it physically lies in this district
                        foreach (var b in d.DistrictMap)
                        {
                            if (b == null)
                            {
                                continue;
                            }
                            if (b.Objects.Contains(ob) || b.BuriedObjects.Contains(ob))
                            {
                                return (ob, null, b); // (buried: its guards stand over the spot)
                            }
                            foreach (var s in b.Structures)
                            {
                                foreach (var r in s.Rooms)
                                if (r.Objects.Contains(ob) || r.Objects.Any(x => x.ContainedObjects.Contains(ob)))
                                {
                                    return (ob, r, b);
                                }
                            }
                        }
                        var kept = QuestLocate.Item(ob).Kept;
                        if (kept?.Block?.District == d)
                        {
                            return (ob, kept.Rooms.LastOrDefault(), kept.Block);
                        }
                        break;
                    case Structure s when s.Block?.District == d: return (s, s.Rooms.LastOrDefault(), s.Block);
                    case Location l when l == d.Location && d.DistrictMap.Count > 24: return (l, null, d.DistrictMap[24]);
                }
            }
            return (null, null, null);
        }

        protected static Race GuardRace(StepCtx c, District d)
        {
            var w = c.W;
            var owner = c.E<Architect>("holder") ?? c.E<Architect>("thief") ?? c.E<Architect>("target");
            bool People(Race r) => r != null && !string.IsNullOrEmpty(r.Name) && (w.HumanoidRaces.Contains(r) || w.ExtraRaces.Contains(r));
            // people who'd guard it
            if (People(owner?.Race))
            {
                return owner.Race;
            }
            if (People(d.Location?.PrimaryRace))
            {
                return d.Location.PrimaryRace;
            }
            if (People(d.Location?.HomeCivilization?.PrimaryInhabitantRace))
            {
                return d.Location.HomeCivilization.PrimaryInhabitantRace;
            }
            return w.HumanoidRaces.Where(People).OrderBy(r => r.Name).First();
        }

        // A transient fighter at a block (and room), kitted to a level
        protected static Architect Fighter(StepCtx c, Race race, District d, Block b, Room r, int level, string role)
        {
            var w = c.W;
            var a = new Architect("", Game1.Sexes[w.rnd.Next(2)], race, 30, role, new EntityList<Object>(), d.Location, d, b, "", level, false);
            a.Name = w.GenerateUniqueArchitectName(a);
            a.PopulateSelf(w.HumanoidRaces.Contains(race) || w.ExtraRaces.Contains(race));
            a.Block = b; a.Room = r; a.District = d; a.Location = d.Location;
            if (r != null)
            {
                r.Architects.Add(a);
            }
            else
            {
                b.Architects.Add(a);
            }
            a.Transient = true;
            a.TransientDrain = 0;   // out of saves and history, but a real fighter
            a.LeavesBody = true;
            a.KitRolled = true;
            if (w.HumanoidRaces.Contains(race) || w.ExtraRaces.Contains(race))
            {
                a.KitOutArchitect($"generic{Math.Max(1, level)}");
            }
            if (a.Level < level)
            {
                a.Level = level;
            }
            a.UpdateNames();
            Game1.LoadedArchitects.Add(a);
            return a;
        }

        protected static void Attack(Architect a, Architect target, int cycles = 3000)
        {
            a.Task = "killtarget"; a.TargetArchitect = target; a.CyclesLeftInTask = cycles;
            a.Target = (target.Location, target.District, target.Block, target.Room);
        }

        static readonly int[] Edge = { 0, 1, 2, 3, 4, 5, 6, 42, 43, 44, 45, 46, 47, 48, 7, 14, 21, 28, 35, 13, 20, 27, 34, 41 };
        protected static Block EdgeBlock(StepCtx c, District d) => d.DistrictMap[Edge[c.W.rnd.Next(Edge.Length)]];

        protected static void Reap(ObstacleSpec o)
        {
            for (int i = o.Live.Count - 1; i >= 0; i--)
                if (!(QuestLocate.Live(o.Live[i]) is Architect a) || !a.IsAlive)
                {
                    o.Live.RemoveAt(i);
                    o.Downed++;
                }
        }
    }

    public sealed class KnowingGuards : ObstacleBase
    {
        public override string Id => "knowingguards";
        public override string Doc => Loc.En("built_in_obstacles.guards_around_the_objective_who_attack");
        static readonly HashSet<string> Fit = new() { "recover", "capture", "subdue", "free", "device", "kill", "clear", "network", "strip", "raze", "recoverdoc", "confront", "mark" };
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        public static int MaxFor(int partyLevel) => Math.Clamp(1 + partyLevel / 2, 1, 4);
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (thing, room, block) = Anchor(c, d);
            if (block == null)
            {
                return;
            }
            int left = Math.Min(Count(o, 3), MaxFor(PartyLevel(c))) - o.Downed;
            o.Vals.Remove("spoke");
            int level = PartyLevel(c) + (int.TryParse(o.Vals.TryGetValue("plus", out var p) ? p : "0", out int plus) ? plus : 0);
            var race = GuardRace(c, d);
            for (int i = 0; i < left; i++)
            {
                var g = Fighter(c, race, d, block, room, level, "guard");
                JourneyBrief.NameLead(o, g);   // the one the briefing named
                o.Live.Add(g.ID);
            }
            Knowing.Link(c);
        }
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            Reap(o);
            foreach (int id in o.Live)
            {
                if (!(QuestLocate.Live(id) is Architect g) || !g.IsAlive || g.Task == "killtarget")
                {
                    continue;
                }
                // someone who knows (the party), in the same block - inside or out
                var foe = c.Party.FirstOrDefault(a => a.IsAlive && a.Block != null && a.Block == g.Block);
                if (foe != null)
                {
                    Attack(g, foe);
                    // one of them says it (three saying the same line at once was odd: playtest 12-04)
                    if (!o.Vals.ContainsKey("spoke"))
                    {
                        o.Vals["spoke"] = "1";
                        g.AnnounceToParty(Loc.S("built_in_obstacles.you_re_here_for_it_i", ("name", Game1.Capitalize(g.ReferredToNames[0]))), Color.Red, new EntityList<Entity>() { g });
                    }
                }
            }
        }
        public override void Despawn(StepCtx c, ObstacleSpec o) { Reap(o); o.Live.Clear(); }   // transient: the district takes them away
        // the step is done: those left stand down
        public override void AfterDone(StepCtx c, ObstacleSpec o)
        {
            foreach (int id in o.Live)
            {
                if (QuestLocate.Live(id) is Architect g && g.IsAlive)
                {
                    g.Task = "";
                    g.TargetArchitect = null;
                    g.CombatCycles = 0;
                }
            }
        }
    }

    public sealed class Traps : ObstacleBase
    {
        public override string Id => "traps";
        public override string Doc => Loc.En("built_in_obstacles.traps_in_the_objective_s_room");
        static readonly HashSet<string> Fit = new() { "recover", "free", "capture", "subdue", "device", "network", "strip", "raze", "recoverdoc", "kill" };   // (kill: a lair's own traps, Into the Lair)
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        // the kinds this obstacle can lay (more join as trap types are added)
        public override ParamDef[] Params => new[] { new ParamDef("count", "int", false, Loc.En("built_in_obstacles.how_many")), new ParamDef("kind", "string", false, Loc.En("built_in_obstacles.one_kind_of_trap_traps_kinds")) };
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, room, block) = Anchor(c, d);
            if (block == null)
            {
                return;
            }
            var metal = d.Location?.HomeCivilization?.CulturalMetal ?? c.W.Vitalium;
            var kinds = o.Vals.TryGetValue("kind", out var k) && Lightrealm.Traps.IsTrap(k) ? new List<string> { k } : Lightrealm.Traps.ForLevel(PartyLevel(c)).ToList();
            var here = room != null ? room.Architects : block.Architects;
            for (int i = 0; i < Count(o, 2); i++)
            {
                var t = new Object(null, kinds[c.W.rnd.Next(kinds.Count)], new EntityList<Material>() { metal }, null) { ForPlayers = true };
                // whoever lives here knows where they are (only the party, coming in, doesn't)
                foreach (var a in here)
                {
                    if (a != null && !c.Party.Contains(a))
                    {
                        t.AwareArchitects.Add(a);
                    }
                }
                if (room != null)
                {
                    room.Objects.Add(t);
                    t.Room = room;
                }
                else
                {
                    block.Objects.Add(t);
                }
                t.Block = block;
                o.Live.Add(t.ID);
            }
            Knowing.Link(c);
        }
    }

    public sealed class ShockMines : ObstacleBase
    {
        public override string Id => "shockmines";
        public override string Doc => Loc.En("built_in_obstacles.shock_mines_around_the_objective_set");
        static readonly HashSet<string> Fit = new() { "recover", "device", "network", "strip", "recoverdoc", "free" };
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        public override ParamDef[] Params => new[] { new ParamDef("count", "int", false, Loc.En("built_in_obstacles.how_many")), new ParamDef("building", "bool", false, Loc.En("built_in_obstacles.mine_every_room_of_the_building")) };
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, room, block) = Anchor(c, d);
            if (block == null)
            {
                return;
            }
            var rooms = new List<Room>();
            if (room != null)
            {
                rooms.Add(room);
            }
            if (o.Vals.TryGetValue("building", out var all) && all == "true" && room?.Structure != null)
            {
                rooms = room.Structure.Rooms.ToList();
            }
            var metal = d.Location?.HomeCivilization?.CulturalMetal ?? c.W.Vitalium;
            foreach (var r in rooms)
                for (int i = 0; i < Math.Max(1, Count(o, 1)); i++)
                {
                    var m = new Object(null, "shock mine", new EntityList<Material>() { metal }, null);
                    r.Objects.Add(m); m.Room = r; m.Block = block;
                    o.Live.Add(m.ID);
                }
            if (rooms.Count == 0) // out in the open
            {
                for (int i = 0; i < Math.Max(1, Count(o, 1)); i++)
                {
                    var m = new Object(null, "shock mine", new EntityList<Material>() { metal }, null);
                    block.Objects.Add(m); m.Block = block;
                    o.Live.Add(m.ID);
                }
            }
        }
    }

    public sealed class Ambush : ObstacleBase
    {
        public override string Id => "ambush";
        public override string Doc => Loc.En("built_in_obstacles.reinforcements_arrive_after_the_objective_is");
        public override ParamDef[] Params => new[] { new ParamDef("sender", "architect", true, Loc.En("built_in_obstacles.who_sends_them")), new ParamDef("chance", "int", false, Loc.En("built_in_obstacles.percent_25")), new ParamDef("count", "int", false, Loc.En("built_in_obstacles.how_many_3")) };
        static readonly HashSet<string> Fit = new() { "recover", "capture", "subdue", "free", "kill", "strip", "device" };
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        public override void AfterDone(StepCtx c, ObstacleSpec o)
        {
            if (o.Fired)
            {
                return;
            }
            o.Fired = true;
            var sender = o.Ents.TryGetValue("sender", out int sid) ? QuestLocate.Live(sid) as Architect : null;
            int chance = int.TryParse(o.Vals.TryGetValue("chance", out var ch) ? ch : "25", out int n) ? n : 25;
            var by = c.By ?? c.Party.FirstOrDefault(a => a.IsAlive);
            if (sender == null || !sender.IsAlive || by?.District == null || c.W.rnd.Next(100) >= chance)
            {
                return;
            }
            var d = by.District;
            int level = PartyLevel(c) + 1;
            var race = sender.Race != null && (c.W.HumanoidRaces.Contains(sender.Race) || c.W.ExtraRaces.Contains(sender.Race)) ? sender.Race : GuardRace(c, d);
            Architect first = null;
            for (int i = 0; i < Count(o, 3); i++)
            {
                var a = Fighter(c, race, d, EdgeBlock(c, d), null, level, "mercenary");
                a.BoostedCycles = 200;
                Attack(a, by, 10000);
                o.Live.Add(a.ID);
                first ??= a;
            }
            if (first != null)
            {
                by.AnnounceToParty(Loc.S("built_in_obstacles.footsteps_closing_fast_shouts_sends_regards", ("first", Game1.Capitalize(first.ReferredToNames[0])), ("sender", sender.Name)), Color.Red, new EntityList<Entity>() { first, sender });
            }
        }
    }

    public static class Knowing
    {
        public static void Link(StepCtx c)
        {
            var guards = c.Step.Obstacles.Where(x => x.Module == "knowingguards").SelectMany(x => x.Live).Select(QuestLocate.Live).OfType<Architect>().ToList();
            foreach (var t in c.Step.Obstacles.Where(x => x.Module == "traps").SelectMany(x => x.Live).Select(QuestLocate.Live).OfType<Object>())
                foreach (var g in guards)
                {
                    if (!t.AwareArchitects.Contains(g))
                    {
                        t.AwareArchitects.Add(g);
                    }
                }
        }
    }

    public static class BuiltInObstacles
    {
        public static void RegisterAll()
        {
            foreach (var m in new IObstacleModule[] { new KnowingGuards(), new Traps(), new ShockMines(), new Ambush() })
                QuestModules.Register(m);
        }
    }
}
