using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Quests
{
    public static class Devices
    {
        static World W => Game1.GameWorld;
        public static readonly string[] Purposes = { Loc.En("devices.shield_ward"), Loc.En("devices.water_pump"), "beacon", Loc.En("devices.tomb_seal"), Loc.En("devices.signal_relay"), Loc.En("devices.ember_forge"), Loc.En("devices.lightning_rod"), Loc.En("devices.pylon_link") };

        // What it does (fixed per device; stored the first time it's asked)
        public static string Purpose(Object o)
        {
            if (o == null)
            {
                return "device";
            }
            if (string.IsNullOrEmpty(o.DevicePurpose))
            {
                o.DevicePurpose = Purposes[Math.Abs(o.ID) % Purposes.Length];
            }
            return o.DevicePurpose;
        }

        static int Dist(Object a, Object b) => a.ConsoleDropLocation?.Region == null || b.ConsoleDropLocation?.Region == null ? int.MaxValue
            : Math.Abs(a.ConsoleDropLocation.Region.X - b.ConsoleDropLocation.Region.X) + Math.Abs(a.ConsoleDropLocation.Region.Z - b.ConsoleDropLocation.Region.Z);

        public static string Network(Object o)
        {
            if (o == null)
            {
                return null;
            }
            if (!string.IsNullOrEmpty(o.DeviceNetwork))
            {
                return o.DeviceNetwork;
            }
            string p = Purpose(o);
            var all = (W?.QuestConsoles ?? new EntityList<Object>()).Where(x => x != null && Purpose(x) == p).OrderBy(x => x.ID).ToList();
            if (!all.Contains(o))
            {
                all.Add(o);
            }
            var group = new List<Object> { o };
            for (int i = 0; i < group.Count; i++)
                foreach (var x in all)
                {
                    if (!group.Contains(x) && Dist(group[i], x) <= 8)
                    {
                        group.Add(x);
                    }
                }
            string name = "net:" + group.Min(x => x.ID);
            foreach (var x in group) x.DeviceNetwork = name;
            return name;
        }

        public static IEnumerable<Object> NetworkOf(Object o)
        {
            string n = Network(o);
            return (W?.QuestConsoles ?? new EntityList<Object>()).Where(x => x != null && Network(x) == n).OrderBy(x => x.ID);
        }

        // the furniture-sheet key for a device's texture ("device:beacon")
        public static string TextureKey(Object o) => o?.Type == "console" && o.StoredInvocation == null && o.ConsoleDropLocation != null ? Loc.En("devices.device") + Purpose(o) : null;

        // quest steps

        static readonly HashSet<string> DeviceObjectives = new() { "device", "network", "repair" };

        // Active steps (generated or a realm's) that have this device in hand
        public static IEnumerable<(Quest Q, QuestStep St)> StepsWith(Object o)
        {
            if (W?.AllQuests == null || o == null)
            {
                yield break;
            }
            foreach (var q in W.AllQuests.ToList().Where(q => q?.Plan?.State == "active").OrderBy(q => q.ID))
                if (q.Plan.Step is QuestStep st && DeviceObjectives.Contains(st.Objective) && st.Ents.ContainsValue(o.ID))
                {
                    yield return (q, st);
                }
            foreach (var f in QuestRuntime.ExternalSteps)
                foreach (var st in f() ?? Enumerable.Empty<QuestStep>())
                    if (st != null && st.State == "active" && DeviceObjectives.Contains(st.Objective) && st.Ents.ContainsValue(o.ID))
                    {
                        yield return (null, st);
                    }
        }

        // Attempts it takes (3-5), fixed per device
        public static int Needed(Object o) => 3 + Math.Abs(o.ID / 7) % 3;

        public static bool Attempt(Architect by, Object o)
        {
            var steps = StepsWith(o).ToList();
            if (steps.Count == 0)
            {
                return !o.ConsoleBroken || Repair(by, o, null);
            }
            var (q, st) = steps[0];
            LocString purpose = Purpose(o);
            if (Wards.Locked(st, by?.District))
            {
                by.AnnounceToParty(Loc.S("devices.the_won_t_answer_the_pylons", ("purpose", purpose)), Color.Orange, new EntityList<Entity>() { o });
                return false;
            }
            if (o.ConsoleBroken && !HasPart(by, o, st))
            {
                by.AnnounceToParty(Loc.S("devices.the_is_broken_it_needs", ("purpose", purpose), ("part_words", PartWords(o, st))), Color.Orange, new EntityList<Entity>() { o });
                return false;
            }
            string key = Loc.En("devices.tries") + o.ID;
            int need = Needed(o);
            int tries = int.TryParse(st.V(key), out int t) ? t : 0;
            if (tries >= need)
            {
                return o.ConsoleBroken ? Repair(by, o, st) : true;
            }
            by.CooldownCycles += 60;   // each attempt takes a while
            Alarm(st, by);
            int chance = Math.Clamp(55 + (by.Focus + by.Creativity) * 3, 30, 95);
            if (W.rnd.Next(100) < chance)
            {
                tries++;
                st.Vals[key] = tries.ToString();
                if (tries < need)
                {
                    by.AnnounceToParty(Loc.S("devices.you_work_the_s_something_gives", ("purpose", purpose), ("choice", (o.ConsoleBroken ? Loc.S("devices.innards") : Loc.S("devices.controls"))), ("tries", tries), ("need", need)), Color.LightBlue, new EntityList<Entity>() { o });
                    return false;
                }
                return o.ConsoleBroken ? Repair(by, o, st) : true;
            }
            by.AnnounceToParty(Loc.S("devices.the_sparks_and_fights_you_of", ("purpose", purpose), ("tries", tries), ("need", need)), Color.Orange, new EntityList<Entity>() { o });
            return false;
        }

        // the step's guards hear the device being worked and come
        static void Alarm(QuestStep st, Architect by)
        {
            if (by == null)
            {
                return;
            }
            foreach (var ob in st.Obstacles.Where(x => x.Module == "knowingguards" || x.Module == "interloper"))
                foreach (var id in ob.Live)
                    if (QuestLocate.Live(id) is Architect g && g.IsAlive && g.District == by.District && g.Task != "killtarget" && g.UnconsciousCycles <= 0)
                    {
                        g.Task = "killtarget"; g.TargetArchitect = by; g.CyclesLeftInTask = 3000;
                        g.Target = (by.Location, by.District, by.Block, by.Room);
                    }
        }

        // repair

        static Object PartItem(Object o, QuestStep st) => st != null && st.Ents.TryGetValue("part", out int pid) ? QuestLocate.Live(pid) as Object : null;
        static string PartType(Object o, QuestStep st) => PartItem(o, st)?.Type ?? o.RepairPart ?? "bar";

        public static string PartWords(Object o, QuestStep st)
        {
            var p = PartItem(o, st);
            return p != null ? Loc.En("devices.or_anything_like_it_a_of", ("p", p.ReferredToNames[0]), ("type", p.Type), ("materials", p.Materials.FirstOrDefault()?.Name)) : $"a {PartType(o, st)}";
        }

        static bool Fits(Object x, Object o, QuestStep st)
        {
            if (x == null)
            {
                return false;
            }
            var p = PartItem(o, st);
            if (p != null)
            {
                return x == p || (x.Type == p.Type && x.Materials.FirstOrDefault()?.Name == p.Materials.FirstOrDefault()?.Name);
            }
            return x.Type == PartType(o, st);
        }

        public static bool HasPart(Architect by, Object o, QuestStep st) =>
            by != null && (by.Inventory.Any(x => Fits(x, o, st)) || Fits(by.MainHeldObject, o, st) || Fits(by.OffHeldObject, o, st));

        // the part goes in, and the device is whole again
        static bool Repair(Architect by, Object o, QuestStep st)
        {
            if (!HasPart(by, o, st))
            {
                by?.AnnounceToParty(Loc.S("devices.the_is_broken_it_needs", ("purpose", Purpose(o)), ("part_words", PartWords(o, st))), Color.Orange, new EntityList<Entity>() { o });
                return false;
            }
            var part = by.Inventory.FirstOrDefault(x => Fits(x, o, st)) ?? (Fits(by.MainHeldObject, o, st) ? by.MainHeldObject : by.OffHeldObject);
            if (by.MainHeldObject == part)
            {
                by.MainHeldObject = null;
            }
            if (by.OffHeldObject == part)
            {
                by.OffHeldObject = null;
            }
            by.Inventory.Remove(part);
            o.ConsoleBroken = false;
            if (st != null)
            {
                st.Vals["repairedby"] = by.ID.ToString();
            }
            by.AnnounceToParty(Loc.S("devices.you_fit_into_the_it_s", ("part", part.ReferredToNames[0]), ("purpose", Purpose(o))), Color.Green, new EntityList<Entity>() { o, part });
            return true;
        }
    }

    public static class Wards
    {
        public static IEnumerable<Object> Pylons(QuestStep st, District d)
        {
            if (st == null || d == null)
            {
                yield break;
            }
            var o = st.Obstacles.FirstOrDefault(x => x.Module == "pylons");
            if (o == null)
            {
                yield break;
            }
            foreach (var id in o.Live)
            {
                if (QuestLocate.Live(id) is Object p && p.Type == "pylon" && p.Integrity > 0 && p.Block?.District == d)
                {
                    yield return p;
                }
            }
            foreach (var p in new[] { d.PylonBlock1?.Objects, d.PylonRoom?.Objects }.Where(x => x != null).SelectMany(x => x))
                if (p != null && p.Type == "pylon" && p.Integrity > 0)
                {
                    yield return p;
                }
        }

        public static bool Locked(QuestStep st, District d) => Pylons(st, d).Any();

        public static bool Holds(Entity e, District d, out QuestStep step)
        {
            step = null;
            var w = Game1.GameWorld;
            if (w?.AllQuests == null || e == null)
            {
                return false;
            }
            foreach (var q in w.AllQuests.ToList().Where(q => q?.Plan?.State == "active"))
                if (q.Plan.Step is QuestStep st && st.Ents.ContainsValue(e.ID) && Locked(st, d))
                {
                    step = st;
                    return true;
                }
            return false;
        }
    }
}
