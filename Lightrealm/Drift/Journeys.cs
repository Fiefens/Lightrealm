using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class Journeys
    {
        static World W => Game1.GameWorld;
        static DriftState D => W?.Drift;
        static Party P => W?.GamePlayerAssociation?.ActiveParty;
        static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "them";

        public static bool Enabled => Environment.GetEnvironmentVariable("LIGHTREALM_JOURNEYS") != "0";

        // difficulty (design doc section 4)

        public static bool IsGentle(int number) => number <= 1;
        public static int LegsFor(int number) => number <= 1 ? 2 : number <= 4 ? 3 : number <= 9 ? 3 + number % 2 : 4 + number % 2;
        public static int TilesFor(int number) => number <= 1 ? 4 : number <= 4 ? 6 : number <= 9 ? 8 : 10;

        // the charge

        public static DriftJob Charge(DriftState d)
        {
            QuestModules.EnsureReady();
            DriftJobs.Touch();
            if (d?.Faction == null || d.Core == null || d.Giver == null)
            {
                return null;
            }
            var j = new Journey { Number = d.JourneysDone, LegsPlanned = LegsFor(d.JourneysDone) };
            var leg = BindLeg(d, j, d.Core, "O");
            if (leg == null)
            {
                return null;
            }
            j.Legs.Add(leg); Note(j, leg);
            var job = new DriftJob { Kind = "journey", Journey = j };
            Show(d, job, leg, first: true);
            return job;
        }

        static void Show(DriftState d, DriftJob job, Leg leg, bool first)
        {
            JourneyBrief.Prime(leg);   // name who stands in the way (the dialog warns of them)
            // playtest 12-09: only the leader's words; what stands in the way is said in them, briefly
            job.Title = leg.Title;
            job.Lines = new string[3];
            string dangers = string.Join(" ", JourneyBrief.Dangers(leg.Steps));
            string taught = JourneyBrief.Taught(leg);
            job.Lines[0] = (first ? Loc.T("drift.journey.charge", ("agenda", d.Faction?.Agenda ?? ""), ("rival", FactionLife.Rival(d.Faction)?.Name ?? "")) + " " : "") + leg.Lines[0]
                + (dangers != "" ? " " + dangers : "") + (taught != null ? " " + taught : "");
            job.Lines[1] = leg.Lines[1];
            job.Lines[2] = leg.Lines[2];
            job.Asked = 0;
            job.Steps = leg.Steps;
            job.TargetId = leg.Slot("target") != 0 ? leg.Slot("target") : leg.Slot("captive") != 0 ? leg.Slot("captive") : leg.Slot("holder");
            job.ItemId = leg.Slot("item");
            job.PlaceId = leg.PlaceId;
        }

        static Leg BindLeg(DriftState d, Journey j, Location anchor, string role)
        {
            int tiles = TilesFor(j.Number);
            bool wantFight = j.Number == 0 && j.Legs.Count == 0;
            for (int widen = 0; widen < 3; widen++)
            {
                var c = StoryCtx.For(d, j, anchor, tiles + widen * 3);
                var order = Order(c, d, j, role);
                Leg firstBound = null, canFight = null;
                foreach (var t in order)
                {
                    var leg = t.Bind(c, role);
                    if (leg == null)
                    {
                        continue;
                    }
                    leg.TemplateId = t.Id; leg.Role = role;
                    if (!wantFight || leg.Steps.Any(s => s.Objective is "subdue" or "kill" or "capture" or "free" or "recover"))
                    {
                        return leg;
                    }
                    if (leg.Steps.SelectMany(s => s.AllWays()).Any(s => s.Objective is "subdue" or "kill" or "capture"))
                    {
                        canFight ??= leg;
                    }
                    firstBound ??= leg;
                }
                if (canFight != null || firstBound != null)
                {
                    return canFight ?? firstBound;
                }
            }
            return null;
        }

        static List<StoryTemplate> Order(StoryCtx c, DriftState d, Journey j, string role) => StoryTemplates.Eligible(c, role)
            .Where(t => !j.Legs.Any(l => l.TemplateId == t.Id))
            .Select(t => (t, w: Math.Max(0, t.Weight(c)), u: W.rnd.NextDouble()))
            .Select(x => (x.t, k: x.w <= 0 ? -1.0 : Math.Pow(x.u, 1.0 / x.w)))
            .OrderBy(x => d.RecentTemplates?.Contains(x.t.Id) == true ? 1 : 0).ThenByDescending(x => x.k).Select(x => x.t).ToList();

        static void Note(Journey j, Leg leg)
        {
            foreach (var id in leg.Slots.Values)
            {
                if (!j.Used.Contains(id))
                {
                    j.Used.Add(id);
                }
            }
            if (leg.PlaceId != 0 && !j.Visited.Contains(leg.PlaceId))
            {
                j.Visited.Add(leg.PlaceId);
            }
        }

        public static bool StillGood(DriftJob job)
        {
            var leg = job?.Journey?.Current;
            if (leg == null)
            {
                return false;
            }
            foreach (var kv in leg.Slots)
            {
                var e = QuestLocate.Live(kv.Value);
                if (kv.Key is "target" or "captive" or "holder" or "thief")
                {
                    if (!(e is Architect a) || !QuestLocate.Reachable(a))
                    {
                        return false;
                    }
                }
                else if (kv.Key is "item" or "town" && e == null)
                {
                    return false;
                }
            }
            if (leg.Get<Architect>("captive") is Architect cap && !cap.Bound)
            {
                return false;
            }
            return true;
        }

        // running legs

        // "Say no more": the journey starts with its first leg
        public static bool Begin(DriftState d, DriftJob job, Architect by)
        {
            if (d == null || job?.Journey == null || by == null || !StillGood(job))
            {
                return false;
            }
            d.Journey = job.Journey;
            var q = StartLeg(d, job.Journey.Current, by);
            if (q == null)
            {
                d.Journey = null;
                return false;
            }
            d.Active = job;
            d.Board.Remove(job);
            d.Log.Add(Loc.En("journeys.journey_began_with", ("number", job.Journey.Number), ("templateId", job.Journey.Current.TemplateId)));
            return true;
        }

        static Quest StartLeg(DriftState d, Leg leg, Architect by)
        {
            var j = d.Journey; var giver = d.Giver;
            if (j == null || leg == null || giver == null)
            {
                return null;
            }
            var q = new Quest(W, plot: true);
            var plan = new QuestPlan { HookId = giver.ID, AskerId = giver.ID, HookModule = "person", Seed = Loc.En("journeys.journey_leg", ("number", j.Number), ("indexOf", j.Legs.IndexOf(leg) + 1), ("templateId", leg.TemplateId)), Finale = "journey" };
            q.Plan = plan;
            foreach (var st in leg.Steps) plan.Steps.Add(Copy(st));
            var t = StoryTemplates.Get(leg.TemplateId);
            var ctx = StoryCtx.For(d, j, Entity.EntityGetOrNull<Location>(leg.PlaceId), TilesFor(j.Number));
            if (t != null && !t.Prepare(ctx, leg, q, by))
            {
                return null;
            }
            if (leg.Role == "H")
            {
                plan.Steps.Add(new QuestStep
                {
                    Objective = "talk", Link = "drift.report",
                    Journal = Loc.T("drift.journey.home.journal", ("giver", giver.Name), ("home", d.Core?.Name), ("sex", giver.Sex)),
                    DoneLine = Loc.T("drift.journey.home.done", ("giver", First(giver))),
                }.Ent("who", giver));
            }
            bool gentle = IsGentle(j.Number);
            foreach (var st in plan.Steps)
            {
                if (st.Objective is "talk" or "return" or "reach" or "act" or "persuade")
                {
                    continue;
                }
                if (st.V("preset") == "1")
                {
                    continue; // (the template set its own obstacles: an adventure's scene)
                }
                if (gentle)
                {
                    DriftJobs.Gentle(q, st);
                }
                else
                {
                    var probe = new QuestStep { Objective = st.Objective == "subdue" ? "capture" : st.Objective, Ents = st.Ents, Vals = st.Vals };
                    QuestGen.PickObstacles(W, q, probe);
                    st.Obstacles.AddRange(probe.Obstacles);
                }
            }
            // the first leg of the first journey
            if (j.Number == 0 && j.Legs.IndexOf(leg) == 0 && !plan.Steps.Any(s => s.Obstacles.Count > 0))
            {
                var st = plan.Steps.FirstOrDefault(s => QuestModules.Obstacle("traps")?.Fits(s.GuardedAs == "subdue" ? "capture" : s.GuardedAs, StepCtx.For(q, s)) == true);
                st?.Guard("traps", ("count", "1"));
            }
            giver.AssociatedQuest = q;
            foreach (var st in plan.Steps)
                foreach (var way in st.AllWays())
                    foreach (var id in way.Ents.Values)
                    {
                        var e = QuestLocate.Live(id);
                        if (e == null || e == giver)
                        {
                            continue;
                        }
                        if (e is Object o)
                        {
                            W.PlotUsed.Add(o.ID);
                            o.AssociatedQuest ??= q;
                        }
                        else if (e is Architect a && st.Objective != "return")
                        {
                            W.PlotUsed.Add(a.ID);
                        }
                        else if (e is Structure)
                        {
                            W.PlotUsed.Add(e.ID);
                        }
                    }
            W.AllQuests.Add(q);
            leg.QuestId = q.ID;
            d.ActiveQuestId = q.ID;
            QuestRuntime.Start(q, by);
            RevealNow(leg, "start", null, by);
            MaybeMessenger(d, leg, by);
            return q;
        }

        static QuestStep Copy(QuestStep s) => new QuestStep
        {
            Objective = s.Objective, Say = s.Say, SpeakerId = s.SpeakerId, Journal = s.Journal, DoneLine = s.DoneLine, Link = s.Link, Way = s.Way,
            Ents = new Dictionary<string, int>(s.Ents), Vals = new Dictionary<string, string>(s.Vals),
            Alternatives = s.Alternatives?.Select(Copy).ToList(),
            Obstacles = s.Obstacles.Select(o => new ObstacleSpec { Module = o.Module, Vals = new Dictionary<string, string>(o.Vals), Ents = new Dictionary<string, int>(o.Ents) }).ToList(),
        };

        public static string WayOf(Quest q, Leg leg)
        {
            var way = q?.Plan?.Steps.Where(s => s.Link != "drift.report").Select(s => s.V("way")).LastOrDefault(w => w != null) ?? "done";
            if (way is "subdue" or "kill" or "capture")
            {
                return "fight";
            }
            if (way is "talk" or "persuade" or "read" or "duel")
            {
                return way == "persuade" ? "talk" : way; // (a duel ends with them beaten too: keep it a duel)
            }
            var foe = leg.Get<Architect>("target") ?? leg.Get<Architect>("holder");
            if (foe != null && !(QuestLocate.Live(leg.Slot("captive")) is Architect cap && cap == foe)
                && (!foe.IsAlive || (foe.Bound && P?.Architects.Contains(foe.Master) == true) || CaptureObjective.Defeated(foe) || foe.ArchitectsWhoISurrenderedTo.Any(a => P?.Architects.Contains(a) == true)))
            {
                return "fight";
            }
            return way;
        }

        // a leg done

        public static void LegDone(Quest q, Architect by)
        {
            var d = D; var j = d?.Journey;
            if (j == null || q == null)
            {
                return;
            }
            var leg = j.Legs.FirstOrDefault(l => l.QuestId == q.ID);
            if (leg == null)
            {
                return;
            }
            by ??= P?.Architects.FirstOrDefault(a => a.IsAlive);
            if (leg.Role == "H")
            {
                j.Log.Add("home");
                Debrief(d, by);
                return;
            }
            if (!leg.Reveals.All(r => r.Said))
            {
                foreach (var r in leg.Reveals.Where(r => !r.Said && r.Trigger == "done")) Say(leg, r, by);
            }
            var t = StoryTemplates.Get(leg.TemplateId);
            if (t != null)
            {
                leg.WayUsed = WayOf(q, leg);
                var ctx = StoryCtx.For(d, j, Entity.EntityGetOrNull<Location>(leg.PlaceId), TilesFor(j.Number));
                t.Done(ctx, leg, by);
                if (by != null)
                {
                    foreach (var r in t.Rewards(leg, leg.WayUsed)) foreach (var who in Recipients(by)) Reward(d, who, leg, who == by ? r : (r == null ? null : r.StartsWith("gear") ? "imbued" : r.StartsWith("person") ? "soul" : r));
                }
                var f = d.Faction;
                var ents = new EntityList<Entity>() { f };
                if (by != null)
                {
                    ents.Add(by);
                }
                foreach (var e in leg.Slots.Values.Select(QuestLocate.Live).OfType<Architect>().Take(2)) ents.Add(e);
                W.HistoricalEvents.Add(new Event($"{Event.Stamp()} {by?.Name}, of {f?.Name}, {t.History(leg)}.", Entity.EntityGetOrNull<Location>(leg.PlaceId)?.Region ?? d.Core?.Region, ents).Typed("drift_journey", by));
                if (leg.Role != "R")
                {
                    d.JobsDone++;
                }
                var g = d.Giver;
                if (g != null && by != null)
                {
                    g.ChangeOpinion(by, 10, Loc.En("journeys.did_the_work"));
                }
            }
            j.Log.Add($"leg {j.Legs.IndexOf(leg) + 1} {leg.TemplateId}: {leg.WayUsed ?? "home"}");
            d.Log.Add(Loc.En("journeys.journey_done_by_way", ("number", j.Number), ("templateId", leg.TemplateId), ("wayUsed", leg.WayUsed)));
            if (leg.Role == "R" && j.Pending != null)
            {
                StartPending(d, by);
                return;
            }
            var lead = Entity.EntityGetOrNull<Location>(leg.LeadId) ?? t?.Lead(StoryCtx.For(d, j, null, TilesFor(j.Number)), leg);
            NextLeg(d, by, lead ?? by?.Location ?? d.Core);
        }

        public static void LegFailed(DriftState d, string why)
        {
            var j = d?.Journey; var leg = j?.Current;
            if (leg == null)
            {
                if (d != null)
                {
                    d.Journey = null;
                    d.Active = null;
                    d.ActiveQuestId = 0;
                }
                return;
            }
            leg.Failed = true;
            j.Log.Add(Loc.En("journeys.leg_failed", ("legs", j.Legs.Count), ("templateId", leg.TemplateId), ("why", why)));
            d.Log.Add(Loc.En("journeys.journey_failed", ("number", j.Number), ("templateId", leg.TemplateId), ("why", why)));
            var by = P?.Architects.FirstOrDefault(a => a.IsAlive);
            d.ActiveQuestId = 0;
            if (leg.Role == "H" || by == null)
            {
                // the way home itself failed
                End(d, Loc.S("drift.journey.ended", ("why", why ?? "")));
                return;
            }
            by.AnnounceToParty(Loc.S("drift.journey.leg_failed", ("why", why ?? "")), Color.Magenta, new EntityList<Entity>());
            if (leg.Role == "R" && j.Pending != null)
            {
                StartPending(d, by);
                return;
            }
            NextLeg(d, by, Entity.EntityGetOrNull<Location>(leg.PlaceId) ?? by.Location ?? d.Core);
        }

        static void NextLeg(DriftState d, Architect by, Location anchor)
        {
            var j = d.Journey;
            if (j == null || by == null)
            {
                return;
            }
            int story = j.StoryLegs;
            Leg next = null;
            bool done = story >= j.LegsPlanned || j.Legs.Any(l => l.Role == "F" && !l.Failed);
            if (!done)
            {
                bool last = story + 1 >= j.LegsPlanned;
                next = BindLeg(d, j, anchor, last ? "F" : "M") ?? (last ? BindLeg(d, j, anchor, "M") : BindLeg(d, j, anchor, "F"));
                if (next != null && next.Role == "F")
                {
                    j.LegsPlanned = story + 1; // (a finale is always the last leg)
                }
                // nothing of the right shape near
                if (next == null && BindLeg(d, j, anchor, "O") is Leg o)
                {
                    o.Role = last ? "F" : "M";
                    next = o;
                }
                if (next == null)
                {
                    j.CalledHome = true;
                }
            }
            next ??= HomeLeg(d);
            // a long way to the next stop
            if (next.Role != "H")
            {
                Note(j, next);
                if (Road(d, j, anchor, next) is Leg road)
                {
                    j.Pending = next;
                    next = road;
                }
            }
            j.Legs.Add(next); Note(j, next);
            if (next.Role == "H")
            {
                by.AnnounceToParty(j.CalledHome ? Loc.S("drift.journey.called_home", ("faction", d.Faction?.Name), ("giver", First(d.Giver))) : Loc.S("drift.journey.go_home", ("giver", First(d.Giver)), ("home", d.Core?.Name)), Color.Magenta, new EntityList<Entity>() { d.Giver });
            }
            else
            {
                by.AnnounceToParty(Loc.S("drift.journey.lead", ("line", next.Lines[0])), Color.Magenta, new EntityList<Entity>(next.Slots.Values.Select(QuestLocate.Live).Where(e => e != null)));
            }
            if (d.Active != null)
            {
                Show(d, d.Active, next, first: false);
            }
            if (StartLeg(d, next, by) == null)
            {
                if (next.Role == "R" && j.Pending != null)
                {
                    j.Legs.Remove(next);
                    StartPending(d, by);
                    return;
                }
                // it couldn't start
                if (next.Role == "H")
                {
                    End(d, Loc.S("drift.journey.ended", ("why", Loc.En("journeys.the_way_home_is_gone"))));
                    return;
                }
                j.Legs.Remove(next);
                j.CalledHome = true;
                var homeLeg = HomeLeg(d);
                j.Legs.Add(homeLeg);
                if (d.Active != null)
                {
                    Show(d, d.Active, homeLeg, first: false);
                }
                if (StartLeg(d, homeLeg, by) == null)
                {
                    End(d, Loc.S("drift.journey.ended", ("why", Loc.En("journeys.the_way_home_is_gone"))));
                }
            }
        }

        // the last leg: home to the leader, who hears how it went
        static Leg HomeLeg(DriftState d)
        {
            var leg = new Leg { TemplateId = "home", Role = "H", PlaceId = d.Core?.ID ?? 0, Title = Loc.T("drift.journey.home.title", ("home", d.Core?.Name)) };
            leg.Lines[0] = leg.Lines[1] = leg.Lines[2] = Loc.T("drift.journey.home.journal", ("giver", d.Giver?.Name), ("home", d.Core?.Name), ("sex", d.Giver?.Sex));
            return leg;
        }

        static void End(DriftState d, LocString line)
        {
            d.PendingDebrief = line;
            if (d.Journey != null)
            {
                Release(d, d.Journey, P?.Architects.FirstOrDefault(a => a.IsAlive));
            }
            d.Journey = null; d.Active = null; d.ActiveQuestId = 0;
            d.Board.Clear();
        }

        // rewards

        public static void Reward(DriftState d, Architect by, Leg leg, string kind)
        {
            var j = d.Journey;
            if (by == null || string.IsNullOrEmpty(kind))
            {
                return;
            }
            if (kind == "gear" || kind.StartsWith("gear:"))
            {
                var foe = kind.StartsWith("gear:") ? leg.Get<Architect>(kind.Substring(5)) : leg.Get<Architect>("target") ?? leg.Get<Architect>("holder");
                var item = foe == null ? null : BestGear(foe);
                if (item == null)
                {
                    Reward(d, by, leg, "potion");
                    return;
                }
                if (foe.MainHeldObject == item)
                {
                    foe.MainHeldObject = null;
                }
                if (foe.OffHeldObject == item)
                {
                    foe.OffHeldObject = null;
                }
                foe.Inventory.Remove(item); foe.Clothing.Remove(item);
                item.Room = null;
                by.Inventory.Add(item);
                var place = Entity.EntityGetOrNull<Location>(leg.PlaceId) ?? foe.Location;
                item.AddProvenance(Loc.En("journeys.taken_from_by_in", ("stamp", Event.Stamp()), ("foe", foe.Name), ("by", by.Name), ("place", place?.Name)));
                by.AnnounceToParty(Loc.S("drift.journey.reward.gear", ("item", item.ReferredToNames.FirstOrDefault() ?? item.Type), ("target", First(foe))), Color.Gold, new EntityList<Entity>() { item, foe });
                leg.Rewards.Add($"gear:{item.ID}");
                if (j != null)
                {
                    j.Proudest = Loc.T("drift.journey.proud.gear", ("target", First(foe)), ("item", item.ReferredToNames.FirstOrDefault() ?? item.Type));
                }
            }
            else if (kind == "soul")
            {
                by.SpendableLevels++;
                by.AnnounceToParty(Loc.S("drift.journey.reward.soul", ("who", by.ReferredToNames.FirstOrDefault() ?? by.Name)), Color.Gold, new EntityList<Entity>() { by });
                leg.Rewards.Add("soul");
                if (j != null && j.Proudest == null)
                {
                    j.Proudest = Loc.T("drift.journey.proud.soul");
                }
            }
            else if (kind == "potion" || kind.StartsWith(Loc.En("journeys.potion")))
            {
                var p = Potion.Make(W, kind.StartsWith(Loc.En("journeys.potion")) ? kind.Substring(7) : null);
                by.Inventory.Add(p);
                by.AnnounceToParty(Loc.S("drift.journey.reward.potion", ("potion", p.Type)), Color.Gold, new EntityList<Entity>() { p });
                leg.Rewards.Add(Loc.En("journeys.potion") + p.Type);
            }
            else
            {
                RewardMore(d, by, leg, kind);
            }
        }

        public static List<Architect> Recipients(Architect by)
        {
            var list = new List<Architect>();
            if (by != null)
            {
                list.Add(by);
            }
            if (!Multiplayer.Active || P == null || by == null)
            {
                return list;
            }
            int mine = MultiplayerGame.OwnerOf(by);
            var seen = new HashSet<int> { mine };
            foreach (var a in P.Architects)
            {
                if (a == null || !a.IsAlive || a.Bound)
                {
                    continue;
                }
                int owner = MultiplayerGame.OwnerOf(a);
                if (owner >= 0 && seen.Add(owner))
                {
                    list.Add(a);
                }
            }
            return list;
        }

        public static Object BestGear(Architect a)
        {
            if (a.MainHeldObject is Object m && m.IsWeapon)
            {
                return m;
            }
            if (a.OffHeldObject is Object o && o.IsWeapon)
            {
                return o;
            }
            var armor = a.Clothing.Where(c => c != null && c.IsWearable && !c.IsPlainClothing && c.Type != "amulet" && c.Type != "underwear").OrderByDescending(c => c.Weight).ThenBy(c => c.ID).FirstOrDefault();
            return armor ?? a.Inventory.Where(i => i != null && i.IsWeapon).OrderByDescending(i => i.Weight).ThenBy(i => i.ID).FirstOrDefault();
        }

        // home

        public static void Debrief(DriftState d, Architect by)
        {
            var j = d.Journey; var g = d.Giver;
            if (j == null)
            {
                return;
            }
            int legs = j.Legs.Count(l => l.Role != "H" && l.Role != "R" && !l.Failed && l.WayUsed != null);
            int frags = Math.Min(30, 3 + 2 * legs + j.Number);
            if (by != null)
            {
                foreach (var who in Recipients(by))
                {
                    for (int i = 0; i < frags; i++) who.Inventory.Add(new Object(null, "fragment", new EntityList<Material>() { W.Vitalium }, null));
                    who.AnnounceToParty(Loc.S("drift.journey.reward.fragments", ("giver", First(g)), ("n", frags)), Color.Gold, new EntityList<Entity>() { g });
                }
            }
            // the templates' own homecomings (an heirloom handed back)
            var lines = new List<LocString>();
            foreach (var leg in j.Legs.Where(l => !l.Failed))
                if (StoryTemplates.Get(leg.TemplateId)?.Home(d, leg, by) is LocString hl)
                {
                    lines.Add(hl);
                }
            d.Trust++;
            d.JourneysDone++;
            // the people this journey was about rest for a while too
            d.RecentPeople ??= new List<int>();
            foreach (var id in j.Used.Where(id => QuestLocate.Live(id) is Architect)) { d.RecentPeople.Remove(id); d.RecentPeople.Add(id); }
            while (d.RecentPeople.Count > 12) d.RecentPeople.RemoveAt(0);
            d.RecentTemplates ??= new List<string>();
            foreach (var leg in j.Legs.Where(l => l.Role != "H" && l.Role != "R")) { d.RecentTemplates.Remove(leg.TemplateId); d.RecentTemplates.Add(leg.TemplateId); }
            while (d.RecentTemplates.Count > 6) d.RecentTemplates.RemoveAt(0);
            LocString say = Loc.S(j.CalledHome ? "drift.journey.debrief_early" : "drift.journey.debrief", ("legs", legs));
            say = Loc.S("drift.then", ("a", say), ("b", j.Proudest != null ? Loc.S("drift.journey.proud", ("line", j.Proudest)) : Loc.S("drift.journey.proud.none")));
            say = Loc.S("drift.then", ("a", say), ("b", Loc.S("drift.journey.again")));
            if (g != null && by != null && g.IsAlive && g.District == by.District)
            {
                by.AnnounceToParty(DriftDirector.Says(g, say), Color.Magenta, new EntityList<Entity>() { g });
                foreach (var l in lines) by.AnnounceToParty(l, Color.Magenta, new EntityList<Entity>() { g });
            }
            else
            {
                d.PendingDebrief = say;
            }
            var f = d.Faction;
            W.HistoricalEvents.Add(new Event(Loc.En("journeys.came_home_to_from_a_journey", ("stamp", Event.Stamp()), ("by", by?.Name), ("f", f?.Name), ("legs", legs), ("T", (legs == 1 ? "leg" : "legs"))), d.Core?.Region, new EntityList<Entity>() { f }).Typed("drift_journey_home", by));
            d.Log.Add(Loc.En("journeys.journey_home_legs_fragments_trust", ("number", j.Number), ("legs", legs), ("frags", frags), ("trust", d.Trust)));
            Release(d, j, by);
            d.Journey = null; d.Active = null; d.ActiveQuestId = 0;
            d.Board.Clear();
        }
    }
}
