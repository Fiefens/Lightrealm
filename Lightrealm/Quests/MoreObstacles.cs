using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Quests
{
    // more obstacles

    static class Places
    {
        public static readonly HashSet<string> Wild = new() { "lair", "tomb", "hoard", "ruin", "cave", "den", "nest", "preserve" };
        public static readonly HashSet<string> Strongholds = new() { "fortress", "garrison", "spire", "core", "keep", "bastion", "fort", "outpost", "stronghold", "monument", "sanctum" };
        public static string Type(StepCtx c) => QuestModules.Objective(c.Step?.Objective)?.Place(c)?.Type ?? "";
    }

    public sealed class Pylons : ObstacleBase
    {
        public override string Id => "pylons";
        public override string Doc => Loc.En("more_obstacles.pylons_lock_the_objective_device_won");
        static readonly HashSet<string> Fit = new() { "device", "network", "repair", "kill", "recover" };
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, _, block) = Anchor(c, d);
            if (block == null)
            {
                return;
            }
            if (Wards.Pylons(c.Step, d).Any() && o.Live.Count == 0 && (d.PylonBlock1 != null || d.PylonRoom != null))
            {
                o.Vals["own"] = "district";
                return;
            }
            if (o.Vals.TryGetValue("down", out var dn) && dn == "1")
            {
                return; // already destroyed
            }
            var spots = new[] { 8, 12, 36, 40, 10, 38, 22, 26 }.Select(i => d.DistrictMap[i]).Where(b => b != null && b != block).ToList();
            for (int i = 0; i < Count(o, 2) && i < spots.Count; i++)
            {
                var p = new Object(null, "pylon", new EntityList<Material>() { c.W.Shadesteel }, null);
                p.Integrity = 100;
                spots[i].Objects.Add(p); p.Block = spots[i];
                o.Live.Add(p.ID);
            }
            if (o.Live.Count > 0 && c.Party.FirstOrDefault(a => a.IsAlive && a.District == d) is Architect seer)
            {
                seer.AnnounceToParty(Loc.S("more_obstacles.pylons_hum_somewhere_in_this_district"), Color.Orange, new EntityList<Entity>());
            }
        }
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            if (o.Live.Count == 0)
            {
                return;
            }
            bool any = o.Live.Select(QuestLocate.Live).OfType<Object>().Any(p => p.Integrity > 0 && (p.Block?.Objects.Contains(p) ?? false));
            if (!any && o.Vals.GetValueOrDefault("down") != "1")
            {
                o.Vals["down"] = "1";
                c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.the_last_pylon_falls_the_field"), Color.Green, new EntityList<Entity>());
            }
            // a pylon-held target's wounds close while the field stands
            if (c.Step.Objective == "kill" && c.E<Architect>("target") is Architect t && t.IsAlive && Wards.Locked(c.Step, t.District) && t.Energy < t.MaxEnergy)
            {
                t.Energy = Math.Min(t.MaxEnergy, t.Energy + 2);
            }
        }
        public override void Despawn(StepCtx c, ObstacleSpec o)
        {
            if (o.Live.Count > 0 && !o.Live.Select(QuestLocate.Live).OfType<Object>().Any(p => p.Integrity > 0))
            {
                o.Vals["down"] = "1";
            }
            base.Despawn(c, o);
        }
    }

    public sealed class LockedDoor : ObstacleBase
    {
        public override string Id => "lockeddoor";
        public override string Doc => Loc.En("more_obstacles.the_objective_s_building_is_locked");
        static readonly HashSet<string> Fit = new() { "recover", "free", "device", "repair", "recoverdoc", "strip" };
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, room, block) = Anchor(c, d);
            var s = room?.Structure;
            if (s == null || block == null)
            {
                return; // open air: nothing to lock
            }
            if (o.Vals.GetValueOrDefault("open") == "1")
            {
                return;
            }
            s.Reinforced = true;
            s.DoorIntegrity = Math.Max(s.DoorIntegrity, 300);
            o.Ents["structure"] = s.ID;
            // the keyholder, outside on the block
            var g = Fighter(c, GuardRace(c, d), d, block, null, PartyLevel(c), "guard");
            var key = new Object(null, "key", new EntityList<Material>() { c.W.Metals.First() }, null) { Name = (Loc.En("more_obstacles.key_to") + " ") + Where.Name(s) };
            key.UpdateNames(true, null, false);
            g.Inventory.Add(key);
            o.Ents["key"] = key.ID;
            o.Live.Add(g.ID); o.Live.Add(key.ID);
        }
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            foreach (int id in o.Live)
                if (QuestLocate.Live(id) is Architect g && g.IsAlive && g.Task != "killtarget" && c.Party.FirstOrDefault(a => a.IsAlive && a.Block == g.Block && a.Room == null) is Architect foe)
                {
                    Attack(g, foe);
                }
            if (o.Ents.TryGetValue("structure", out int sid) && QuestLocate.Live(sid) is Structure s && !s.Reinforced)
            {
                o.Vals["open"] = "1";
            }
            // the keyholder beaten: the key falls from their belt
            if (o.Ents.TryGetValue("key", out int kid) && QuestLocate.Live(kid) is Object key)
            {
                foreach (var g in o.Live.Select(QuestLocate.Live).OfType<Architect>())
                    if (g.Inventory.Contains(key) && (!g.IsAlive || CaptureObjective.Defeated(g)) && g.Block != null)
                    {
                        g.Inventory.Remove(key);
                        if (g.Room != null)
                        {
                            g.Room.Objects.Add(key);
                            key.Room = g.Room;
                        }
                        else
                        {
                            g.Block.Objects.Add(key);
                        }
                        key.Block = g.Block;
                        c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.falls_from_s_belt", ("key", key.Name), ("name", g.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { key });
                    }
            }
        }
        public override void AfterDone(StepCtx c, ObstacleSpec o)
        {
            if (o.Ents.TryGetValue("structure", out int sid) && QuestLocate.Live(sid) is Structure s)
            {
                s.Reinforced = false;
            }
        }
        public override void Despawn(StepCtx c, ObstacleSpec o)
        {
            // the key leaves with its guard
            if (o.Ents.TryGetValue("key", out int kid) && QuestLocate.Live(kid) is Object key && c.Party.Any(a => QuestLocate.Holds(a, key)))
            {
                o.Live.Remove(kid);
            }
            base.Despawn(c, o);
            if (o.Vals.GetValueOrDefault("open") != "1" && o.Ents.TryGetValue("structure", out int sid) && QuestLocate.Live(sid) is Structure s)
            {
                s.Reinforced = false; // (respawned on the next load)
            }
        }
    }

    public static class Locks
    {
        public static void TryUnlock(Architect a, Entity subject)
        {
            var w = Game1.GameWorld;
            if (a == null || w?.AllQuests == null)
            {
                return;
            }
            var s = subject as Structure;
            if (s == null || !s.Reinforced)
            {
                return;
            }
            foreach (var q in w.AllQuests.ToList().Where(q => q?.Plan?.State == "active"))
                foreach (var o in q.Plan.Steps.SelectMany(st => st.Obstacles).Where(o => o.Module == "lockeddoor"))
                    if (o.Ents.TryGetValue("structure", out int sid) && sid == s.ID && o.Ents.TryGetValue("key", out int kid) && QuestLocate.Live(kid) is Object key && QuestLocate.Holds(a, key))
                    {
                        s.Reinforced = false;
                        o.Vals["open"] = "1";
                        a.AnnounceToParty(Loc.S("more_obstacles.turns_in_the_lock_the_door", ("name", Game1.Capitalize(a.ReferredToNames[0])), ("key", key.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { key });
                        return;
                    }
        }
    }

    public sealed class Beasts : ObstacleBase
    {
        public override string Id => "beasts";
        public override string Doc => Loc.En("more_obstacles.a_lair_beast_construct_or_shade");
        static readonly HashSet<string> Fit = new() { "recover", "free", "device", "kill", "clear", "strip", "capture", "subdue", "recoverdoc", "raze", "repair", "network" };
        public override bool Fits(string objective, StepCtx c)
        {
            string t = Places.Type(c);
            if (t == "")
            {
                return Fit.Contains(objective); // (a realm's place: the author decides)
            }
            return Fit.Contains(objective) && (Places.Wild.Contains(t) || Places.Strongholds.Contains(t) || c.W.CalamityStructures.Contains(t));   // (a calamity's tower lair has its brood too)
        }
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, room, block) = Anchor(c, d);
            if (block == null)
            {
                return;
            }
            string t = d.Location?.Type ?? "";
            var w = c.W;
            Race race = t is "garrison" or "core" ? (w.GetRace("shadebeast") ?? w.GetRace("shade")) :
                        Places.Strongholds.Contains(t) ? w.ConstructRaces.OrderBy(r => r.Name).FirstOrDefault() :
                        w.WildRaces.OrderBy(r => r.Name).ElementAtOrDefault(Math.Abs(d.ID) % Math.Max(1, w.WildRaces.Count));
            if (race == null)
            {
                return;
            }
            int left = Count(o, 1) - o.Downed;
            for (int i = 0; i < left; i++)
            {
                var b = Fighter(c, race, d, block, room, PartyLevel(c) + 1, "beast");
                o.Live.Add(b.ID);
            }
        }
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            Reap(o);
            foreach (int id in o.Live)
                if (QuestLocate.Live(id) is Architect b && b.IsAlive && b.Task != "killtarget" && c.Party.FirstOrDefault(a => a.IsAlive && a.Block == b.Block && a.Room == b.Room) is Architect foe)
                {
                    Attack(b, foe);
                }
        }
        public override void Despawn(StepCtx c, ObstacleSpec o) { Reap(o); o.Live.Clear(); }
    }

    public sealed class Waves : ObstacleBase
    {
        public override string Id => "waves";
        public override string Doc => Loc.En("more_obstacles.waves_of_attackers_while_a_hold");
        public override ParamDef[] Params => new[] { new ParamDef("count", "int", false, Loc.En("more_obstacles.attackers_per_wave_3")), new ParamDef("sender", "architect", false, Loc.En("more_obstacles.whose_people_they_are")) };
        public override bool Fits(string objective, StepCtx c) => objective == "hold";
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            Reap(o);
            var h = HoldObjective.Holder(c);
            if (h?.District == null || !h.District.IsLoaded)
            {
                return;
            }
            int waves = Math.Max(1, c.I("waves", 3));
            int due = Math.Min(waves, 1 + c.I("held") * waves / HoldObjective.Length(c));
            int sent = int.TryParse(o.Vals.GetValueOrDefault("sent"), out int s) ? s : 0;
            if (sent >= due || o.Live.Count >= Count(o, 3) * 2)
            {
                return;
            }
            var d = h.District;
            var sender = o.Ents.TryGetValue("sender", out int sid) ? QuestLocate.Live(sid) as Architect : null;
            var race = sender?.Race != null && (c.W.HumanoidRaces.Contains(sender.Race) || c.W.ExtraRaces.Contains(sender.Race)) ? sender.Race : GuardRace(c, d);
            for (int i = 0; i < Count(o, 3); i++)
            {
                var a = Fighter(c, race, d, EdgeBlock(c, d), null, PartyLevel(c), "raider");
                Attack(a, h, 10000);
                o.Live.Add(a.ID);
            }
            o.Vals["sent"] = (sent + 1).ToString();
            h.AnnounceToParty(Loc.S("more_obstacles.wave_of_they_re_coming", ("value", sent + 1), ("waves", waves)), Color.Red, new EntityList<Entity>());
        }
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
        public override void Despawn(StepCtx c, ObstacleSpec o) { Reap(o); o.Live.Clear(); }
    }

    public sealed class Interloper : ObstacleBase
    {
        public override string Id => "interloper";
        public override string Doc => Loc.En("more_obstacles.a_hostile_rival_party_heads_for");
        static readonly HashSet<string> Fit = new() { "recover", "device", "repair", "recoverdoc", "capture", "subdue", "strip" };
        public override bool Fits(string objective, StepCtx c) => Fit.Contains(objective);
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, _, block) = Anchor(c, d);
            if (block == null || o.Vals.GetValueOrDefault("got") == "1" && o.Downed >= Count(o, 3))
            {
                return;
            }
            var start = EdgeBlock(c, d);
            var race = c.W.HumanoidRaces.Where(r => r != GuardRace(c, d)).OrderBy(r => r.Name).ElementAtOrDefault(Math.Abs(d.ID) % Math.Max(1, c.W.HumanoidRaces.Count - 1)) ?? GuardRace(c, d);
            int left = Count(o, 3) - o.Downed;
            for (int i = 0; i < left; i++)
            {
                var f = Fighter(c, race, d, start, null, PartyLevel(c), "mercenary");
                JourneyBrief.NameLead(o, f);   // the one the briefing named
                o.Live.Add(f.ID);
            }
            o.Vals["next"] = ((long)c.W.Cycle + 120).ToString();
            if (left > 0 && o.Vals.GetValueOrDefault("seen") != "1" && c.Party.FirstOrDefault(a => a.IsAlive && a.District == d) is Architect seer && QuestLocate.Live(o.Live[0]) is Architect lead)
            {
                o.Vals["seen"] = "1";
                seer.AnnounceToParty(Loc.S("more_obstacles.others_have_come_for_it_too", ("lead", lead.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { lead });
            }
        }
        static int Step(int from, int to)
        {
            int fx = from % 7, fz = from / 7, tx = to % 7, tz = to / 7;
            if (fx != tx)
            {
                fx += Math.Sign(tx - fx);
            }
            else if (fz != tz)
            {
                fz += Math.Sign(tz - fz);
            }
            return fx + fz * 7;
        }
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            Reap(o);
            var crew = o.Live.Select(QuestLocate.Live).OfType<Architect>().Where(a => a.IsAlive).ToList();
            if (crew.Count == 0)
            {
                return;
            }
            foreach (var a in crew)
                if (a.Task != "killtarget" && c.Party.FirstOrDefault(p => p.IsAlive && p.Block == a.Block && p.Room == a.Room) is Architect foe)
                {
                    Attack(a, foe);
                }
            if (o.Vals.GetValueOrDefault("got") == "1")
            {
                return;
            }
            var lead = crew[0];
            if (lead.District == null || !lead.District.IsLoaded || lead.Task == "killtarget" || lead.UnconsciousCycles > 0)
            {
                return;
            }
            var (thing, room, block) = Anchor(c, lead.District);
            if (block == null)
            {
                return;
            }
            if (!long.TryParse(o.Vals.GetValueOrDefault("next"), out long next) || c.W.Cycle < next)
            {
                return;
            }
            o.Vals["next"] = ((long)c.W.Cycle + 120).ToString();
            var map = lead.District.DistrictMap;
            int at = map.IndexOf(lead.Block), goal = map.IndexOf(block);
            if (at < 0 || goal < 0)
            {
                return;
            }
            if (at != goal)
            {
                var nb = map[Step(at, goal)];
                foreach (var a in crew.Where(x => x.Block == lead.Block && x.Room == null && x.Task != "killtarget"))
                { a.Block.Architects.Remove(a); a.Block = nb; nb.Architects.Add(a); }
                return;
            }
            // there: a capture target is theirs
            if (thing is Architect prey && c.Step.Objective == "capture" && prey.IsAlive && !prey.Bound && !prey.ArchitectsWhoISurrenderedTo.Any(c.Party.Contains))
            {
                if (prey.Block != lead.Block || prey.Room != lead.Room)
                {
                    lead.Block?.Architects.Remove(lead);
                    lead.Room?.Architects.Remove(lead);
                    lead.Block = prey.Block;
                    lead.Room = prey.Room;
                    (prey.Room != null ? prey.Room.Architects : prey.Block.Architects).Add(lead);
                }
                prey.Bound = true; prey.DraggedBy = lead;
                prey.TargetArchitect = null; prey.Task = "";
                o.Vals["got"] = "1";
                c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.too_slow_s_crew_has_tied", ("lead", lead.ReferredToNames[0]), ("prey", prey.Name)), Color.Red, new EntityList<Entity>() { lead, prey });
                if (c.Q != null)
                {
                    QuestRuntime.Journal(c.Q, c.Step, Loc.En("more_obstacles.s_crew_has_tied_up_beat", ("lead", lead.Name), ("prey", prey.Name), ("preyB", prey.Name)), lead.Location);
                }
                return;
            }
            // a building to strip: they carry off the best of it
            if (c.Step.Objective == "strip" && c.E<Structure>("structure") is Structure ss && ss.Rooms.Count > 0)
            {
                var best = StripObjective.Left(c, ss).Where(x => ss.Rooms.Any(r => r.Objects.Contains(x))).OrderByDescending(x => x.Value()).ThenBy(x => x.ID).FirstOrDefault();
                if (best != null)
                {
                    foreach (var r in ss.Rooms) r.Objects.Remove(best);
                    ss.HistoricalObjects.Remove(best);
                    lead.Inventory.Add(best);
                    c.Step.Ent("holder", lead);
                    o.Vals["got"] = "1";
                    c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.s_crew_got_in_first_and", ("lead", Game1.Capitalize(lead.ReferredToNames[0])), ("best", best.ReferredToNames[0])), Color.Red, new EntityList<Entity>() { lead, best });
                }
                return;
            }
            // there: they take it
            if (thing is Object item && c.Step.Objective is "recover" or "recoverdoc" && !c.Party.Any(p => QuestLocate.Holds(p, item)) && QuestLocate.Holder(item) == null)
            {
                foreach (var r in block.Structures.SelectMany(s => s.Rooms)) r.Objects.Remove(item);
                block.Objects.Remove(item);
                block.BuriedObjects.Remove(item);   // a buried cache: they dig it up (it stayed in the ground too before)
                if (item.Room?.Structure != null)
                {
                    item.Room.Structure.HistoricalObjects.Remove(item);
                }
                lead.Inventory.Add(item);
                c.Step.Ent("holder", lead);
                o.Vals["got"] = "1";
                c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.too_slow_has_now_take_it", ("lead", lead.ReferredToNames[0]), ("item", item.ReferredToNames[0])), Color.Red, new EntityList<Entity>() { lead, item });
                if (c.Q != null)
                {
                    QuestRuntime.Journal(c.Q, c.Step, Loc.En("more_obstacles.s_crew_took_first_take_it", ("lead", lead.Name), ("item", item.Name), ("location", lead.Location?.Name)), lead.Location);
                }
            }
            else if (thing is Object dev && dev.Type == "console" && c.Step.Objective is "device" or "repair")
            {
                bool want = c.V("on", "true") != "false";
                if (dev.ConsoleOn == want)
                {
                    dev.ConsoleOn = !want;
                }
                dev.LastToggler = lead;
                c.Step.Vals.Remove(Loc.En("devices.tries") + dev.ID);
                o.Vals["got"] = "1";
                c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.s_crew_got_to_the_first", ("lead", Game1.Capitalize(lead.ReferredToNames[0])), ("purpose", Devices.Purpose(dev))), Color.Red, new EntityList<Entity>() { lead, dev });
            }
        }
        public override void Despawn(StepCtx c, ObstacleSpec o)
        {
            // whatever they carried of the quest's is dropped where they stood, not lost with them
            foreach (var a in o.Live.Select(QuestLocate.Live).OfType<Architect>())
                foreach (var it in a.Inventory.Where(x => c.Step.Ents.ContainsValue(x.ID)).ToList())
                {
                    a.Inventory.Remove(it);
                    if (a.Room != null)
                    {
                        a.Room.Objects.Add(it);
                        it.Room = a.Room;
                        a.Room.Structure?.HistoricalObjects.Add(it);
                    }
                    else
                    {
                        a.Block?.Objects.Add(it);
                    }
                    it.Block = a.Block;
                    c.Step.Vals.Remove("got");
                }
            Reap(o); o.Live.Clear();
        }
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

    public sealed class Gatekeeper : ObstacleBase
    {
        public override string Id => "gatekeeper";
        public override string Doc => Loc.En("more_obstacles.a_higher_level_keeper_blocks_the");
        public override ParamDef[] Params => new[] { new ParamDef("demand", "string", false, Loc.En("more_obstacles.toll_weapons_armour_or_nothing_default")), new ParamDef("plus", "int", false, Loc.En("more_obstacles.levels_above_the_party_2_4")) };
        static readonly HashSet<string> Fit = new() { "recover", "free", "device", "repair", "network", "strip", "raze", "recoverdoc", "kill", "capture", "subdue", "mark", "clear" };
        public override bool Fits(string objective, StepCtx c)
        {
            string t = Places.Type(c);
            if (t == "")
            {
                return Fit.Contains(objective); // (a realm's place: the author decides)
            }
            return Fit.Contains(objective) && !Places.Wild.Contains(t) && (c.W.SettlementTypes.Contains(t) || Places.Strongholds.Contains(t) || t == "monastery" || t == "commune" || t == "cove");
        }
        public static readonly string[] DemandKinds = { "toll", "weapons", "armour", "nothing" };
        public override void Spawn(StepCtx c, ObstacleSpec o, District d)
        {
            var (_, room, block) = Anchor(c, d);
            if (block == null || room == null)
            {
                return; // a keeper keeps a door: the objective must be indoors
            }
            if (o.Vals.GetValueOrDefault("passed") == "1" && o.Downed > 0)
            {
                return;
            }
            int plus = int.TryParse(o.Vals.GetValueOrDefault("plus"), out int p) ? Math.Clamp(p, 2, 4) : 3;
            var k = Fighter(c, GuardRace(c, d), d, block, null, PartyLevel(c) + plus, "keeper");
            k.KitOutArchitect($"generic{Math.Max(1, PartyLevel(c) + plus + 1)}");   // better gear than the guards
            o.Live.Add(k.ID);
            o.Ents["structure"] = room.Structure?.ID ?? 0;
            if (!o.Vals.ContainsKey("demand"))
            {
                o.Vals["demand"] = DemandKinds[Math.Abs(k.ID) % DemandKinds.Length];
            }
        }
        public static Architect Keeper(ObstacleSpec o) => o.Live.Select(QuestLocate.Live).OfType<Architect>().FirstOrDefault();
        static bool Standing(Architect k) => k != null && k.IsAlive && k.UnconsciousCycles <= 0 && !CaptureObjective.Defeated(k);
        public override void Tick(StepCtx c, ObstacleSpec o)
        {
            Reap(o);
            var k = Keeper(o);
            if (o.Vals.GetValueOrDefault("passed") == "1")
            {
                return;
            }
            if (!Standing(k))
            {
                if (k != null || o.Downed > 0)
                {
                    o.Vals["passed"] = "1";
                    c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.the_keeper_is_down_the_way"), Color.Green, new EntityList<Entity>());
                }
                return;
            }
            if (k.Task == "killtarget")
            {
                return; // fighting: no talking now
            }
            if (long.TryParse(o.Vals.GetValueOrDefault("menuafter"), out long after) && c.W.Cycle < after)
            {
                return;
            }
            var by = c.Party.Where(a => a.IsAlive && a.Block == k.Block && a.Room == null && !Persuasion.Waiting.ContainsKey(a.ID)).OrderBy(a => a.ID).FirstOrDefault();
            if (by == null || Persuasion.Waiting.Values.Any(x => x.Target == k.ID))
            {
                return;
            }
            Persuasion.Waiting[by.ID] = new Persuasion.Pending { By = by.ID, Target = k.ID, Mode = "gate", Ask = o.Vals["demand"] == "toll" ? "lower_toll" : "let_pass", QuestId = -3 };
            k.AnnounceToParty($"{Game1.Capitalize(k.ReferredToNames[0])}: \"{Speech(o, k, by)}\"", UITheme.Event, new EntityList<Entity>() { k });
        }
        public static int Toll(Architect k) => 40 * Math.Max(1, k.Level);
        public static string Speech(ObstacleSpec o, Architect k, Architect by) => o.Vals.GetValueOrDefault("demand") switch
        {
            "toll" => Loc.En("more_obstacles.nobody_passes_without_paying_and_you", ("toll", Toll(k))),
            "weapons" => Loc.En("more_obstacles.your_weapons_stay_with_me_you"),
            "armour" => Loc.En("more_obstacles.take_off_that_armour_nobody_goes"),
            _ => Loc.En("more_obstacles.you_go_in_with_nothing_not"),
        };
        public static string ComplyLabel(ObstacleSpec o, Architect k) => o.Vals.GetValueOrDefault("demand") switch
        {
            "toll" => Loc.En("more_obstacles.pay_the_toll", ("toll", Toll(k))), "weapons" => Loc.En("more_obstacles.hand_over_your_weapons"), "armour" => Loc.En("more_obstacles.hand_over_your_armour"), _ => Loc.En("more_obstacles.hand_over_everything_you_carry"),
        };

        // the gate obstacle a pending menu is about (by its keeper)
        public static (QuestStep St, ObstacleSpec O) Find(int keeperId)
        {
            var w = Game1.GameWorld;
            foreach (var st in (w?.AllQuests?.ToList() ?? new List<Quest>()).Where(q => q?.Plan?.State == "active").OrderBy(q => q.ID).Select(q => q.Plan.Step).Where(s => s != null)
                               .Concat(QuestRuntime.ExternalSteps.SelectMany(f => f() ?? Enumerable.Empty<QuestStep>())))
                foreach (var o in st.Obstacles.Where(x => x.Module == "gatekeeper"))
                    if (o.Live.Contains(keeperId))
                    {
                        return (st, o);
                    }
            return (null, null);
        }
        public static bool IsKeeper(Architect a) => a != null && Find(a.ID).O != null;

        static readonly HashSet<string> ArmourTypes = new() { "helmet", "chestplate", "left gauntlet", "right gauntlet", "leggings", "left boot", "right boot", "shield", "cuirass", "greaves", "pauldron" };

        public static void Resolve(Persuasion.Pending p, string choice)
        {
            var by = Entity.EntityGetOrNull<Architect>(p.By); var k = Entity.EntityGetOrNull<Architect>(p.Target);
            var (st, o) = Find(p.Target);
            if (by == null || k == null || o == null)
            {
                return;
            }
            switch (choice)
            {
                case "demand":
                {
                    string demand = o.Vals.GetValueOrDefault("demand");
                    var taken = new List<Object>();
                    if (demand == "toll")
                    {
                        int toll = Toll(k);
                        if (by.Wealth < toll)
                        {
                            k.AnnounceToParty(Loc.S("more_obstacles.you_haven_t_got_it_come", ("first", First(k))), UITheme.Notice, new EntityList<Entity>() { k });
                            o.Vals["menuafter"] = ((long)Game1.GameWorld.Cycle + 300).ToString();
                            return;
                        }
                        by.Wealth -= toll;
                        o.Vals["toll"] = (int.TryParse(o.Vals.GetValueOrDefault("toll"), out int t0) ? t0 : 0) + toll + "";
                        o.Vals["tollfrom"] = by.ID.ToString();
                    }
                    else
                    {
                        bool Take(Object x) => x != null && (demand == "nothing" || (demand == "weapons" && x.IsWeapon) || (demand == "armour" && ArmourTypes.Contains(x.Type)));
                        if (Take(by.MainHeldObject))
                        {
                            taken.Add(by.MainHeldObject);
                            by.MainHeldObject = null;
                        }
                        if (Take(by.OffHeldObject))
                        {
                            taken.Add(by.OffHeldObject);
                            by.OffHeldObject = null;
                        }
                        foreach (var x in by.Inventory.Where(Take).ToList()) { by.Inventory.Remove(x); taken.Add(x); }
                        if (demand == "armour")
                        {
                            foreach (var x in by.Clothing.Where(Take).ToList()) { by.Clothing.Remove(x); taken.Add(x); }
                        }
                        o.Vals["stash"] = string.Join(",", new[] { o.Vals.GetValueOrDefault("stash") }.Where(s => !string.IsNullOrEmpty(s)).Concat(taken.Select(x => by.ID + ":" + x.ID)));
                    }
                    o.Vals["passed"] = "1";
                    k.AnnounceToParty(Loc.S("more_obstacles.go_on_in", ("first", First(k)), ("choice", (taken.Count > 0 ? Loc.S("more_obstacles.thing_kept_safe", ("taken_count", taken.Count), ("choice", (taken.Count == 1 ? "" : "s"))) : Loc.S("more_obstacles.good")))), UITheme.Social, new EntityList<Entity>() { k });
                    break;
                }
                case "persuade":
                    Persuasion.Waiting[by.ID] = new Persuasion.Pending { By = by.ID, Target = k.ID, Ask = p.Ask, Mode = "persuade", QuestId = -3, Step = -1,
                        Bars = Math.Clamp(4 + Math.Clamp(k.Level - by.Level, 0, 1), 4, 5), Window = Math.Clamp(0.07f + by.Charisma * 0.006f, 0.07f, 0.16f), Speed = 0.7f + 0.06f * Math.Clamp(k.Level, 0, 8) };
                    by.AnnounceToParty($"{First(by)}: \"{Persuasion.Line(Persuasion.Asks[p.Ask], k, null)}\"", UITheme.Social, new EntityList<Entity>() { by, k });
                    break;
                case "fight":
                    by.AnnounceToParty(Loc.S("more_obstacles.squares_up_to", ("first", First(by)), ("name", k.ReferredToNames[0])), UITheme.Combat, new EntityList<Entity>() { k });
                    k.Task = "killtarget"; k.TargetArchitect = by; k.CyclesLeftInTask = 3000; k.Target = (by.Location, by.District, by.Block, by.Room);
                    break;
                default:
                    o.Vals["menuafter"] = ((long)Game1.GameWorld.Cycle + 300).ToString();
                    break;
            }
        }

        // A keeper talked round (Persuasion.Resolve): the way is open
        public static void Persuaded(Architect by, Architect k)
        {
            var (_, o) = Find(k.ID);
            if (o == null)
            {
                return;
            }
            o.Vals["passed"] = "1";
        }

        static string First(Architect a) => a.Name.Split(' ')[0];

        // does a keeper stop this person going into this building?
        public static bool Blocks(Architect a, Entity subject)
        {
            if (!(subject is Structure s) || a == null)
            {
                return false;
            }
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || !party.Contains(a))
            {
                return false;
            }
            foreach (var q in Game1.GameWorld.AllQuests.ToList().Where(q => q?.Plan?.State == "active"))
                if (q.Plan.Step is QuestStep st)
                {
                    foreach (var o in st.Obstacles.Where(x => x.Module == "gatekeeper" && x.Vals.GetValueOrDefault("passed") != "1"))
                        if (o.Ents.TryGetValue("structure", out int sid) && sid == s.ID && Keeper(o) is Architect k && Standing(k) && k.Block == a.Block)
                        {
                            a.AnnounceToParty(Loc.S("more_obstacles.steps_into_the_doorway_not_so", ("name", Game1.Capitalize(k.ReferredToNames[0]))), Color.Orange, new EntityList<Entity>() { k });
                            if (!Persuasion.Waiting.ContainsKey(a.ID))
                            {
                                o.Vals.Remove("menuafter");
                            }
                            return true;
                        }
                }
            return false;
        }

        public override void AfterDone(StepCtx c, ObstacleSpec o)
        {
            if (o.Vals.GetValueOrDefault("returned") == "1")
            {
                return;
            }
            o.Vals["returned"] = "1";
            int n = 0;
            foreach (var pair in (o.Vals.GetValueOrDefault("stash") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = pair.Split(':');
                if (bits.Length == 2 && int.TryParse(bits[0], out int oid) && int.TryParse(bits[1], out int iid) && QuestLocate.Live(oid) is Architect owner && owner.IsAlive && QuestLocate.Live(iid) is Object it)
                {
                    owner.Inventory.Add(it);
                    n++;
                }
            }
            if (int.TryParse(o.Vals.GetValueOrDefault("toll"), out int toll) && toll > 0 && int.TryParse(o.Vals.GetValueOrDefault("tollfrom"), out int tf) && QuestLocate.Live(tf) is Architect payer)
            {
                payer.Wealth += toll;
                n++;
            }
            if (n > 0)
            {
                c.Party.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("more_obstacles.the_keeper_s_word_holds_everything"), Color.Green, new EntityList<Entity>());
            }
            var k = Keeper(o);
            if (k != null && k.IsAlive)
            {
                k.Task = "";
                k.TargetArchitect = null;
                k.CombatCycles = 0;
            }
        }
        public override void Despawn(StepCtx c, ObstacleSpec o) { Reap(o); o.Live.Clear(); }
    }

    public static class MoreObstacles
    {
        public static void RegisterAll()
        {
            foreach (var m in new IObstacleModule[] { new Pylons(), new LockedDoor(), new Beasts(), new Waves(), new Interloper(), new Gatekeeper() })
                QuestModules.Register(m);
        }
    }
}
