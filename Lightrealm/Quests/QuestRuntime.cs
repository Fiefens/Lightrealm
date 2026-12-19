using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Quests
{
    public static class QuestRuntime
    {
        static World W => Game1.GameWorld;
        static Party P => W?.GamePlayerAssociation?.ActiveParty;

        public static bool IsWaitingHook(Entity e) => e != null && W?.AllQuests != null && Plans("waiting").Any(q => q.Plan.HookId == e.ID);

        public static bool InActiveQuest(Structure s)
        {
            if (s == null || W?.AllQuests == null)
            {
                return false;
            }
            bool Hit(Dictionary<string, int> ents) => ents != null && ents.Values.Any(id => id == s.ID || s.Rooms.Any(r => r != null && r.ID == id));
            return Plans("active").Any(q => q.Plan.Steps.Any(st => st != null && st.State != "done" && st.State != "failed"
                && (Hit(st.Ents) || st.Obstacles.Any(o => o != null && Hit(o.Ents)))));
        }

        // the people an active step is about (who you have to find): the district map marks their block deep magenta (playtest 12-09)
        static long _targetsFrame = -1;
        static HashSet<int> _targets = new HashSet<int>();
        public static bool IsActiveTarget(Architect a)
        {
            if (a == null || W?.AllQuests == null)
            {
                return false;
            }
            if (_targetsFrame != Game1.DrawFrameNumber)
            {
                _targetsFrame = Game1.DrawFrameNumber;
                var set = new HashSet<int>();
                foreach (var q in Plans("active"))
                    foreach (var st in q.Plan.Steps)
                        if (st != null && st.State == "active" && st.Ents != null)
                        {
                            foreach (var id in st.Ents.Values)
                            {
                                set.Add(id);
                            }
                        }
                _targets = set;
            }
            return _targets.Contains(a.ID) && a.IsAlive && P?.Architects.Contains(a) != true;
        }

        static IEnumerable<Quest> Plans(string state) =>
            W.AllQuests.ToList().Where(q => q != null && q.Plan != null && !q.Dissolved && q.Plan.State == state).OrderBy(q => q.ID);

        public static readonly List<Func<IEnumerable<QuestStep>>> ExternalSteps = new List<Func<IEnumerable<QuestStep>>>();
        static IEnumerable<QuestStep> External() => ExternalSteps.SelectMany(f => f() ?? Enumerable.Empty<QuestStep>()).ToList();

        public static void BeginExternal(QuestStep st)
        {
            QuestModules.EnsureReady();
            st.State = "active";
            QuestModules.Objective(st.Objective)?.Begin(StepCtx.For(null, st));
            foreach (var d in LoadedDistricts()) SpawnFor(null, st, d);
        }

        public static readonly HashSet<int> YieldWatch = new HashSet<int>();
        public static void WatchYield(Architect t)
        {
            var party = P?.Architects;
            if (party == null || t.ArchitectsWhoISurrenderedTo.Any(party.Contains))
            {
                return;
            }
            CaptureObjective.TryYield(t, party);
        }

        public static bool IsHook(Entity e) => e?.AssociatedQuest?.Plan is QuestPlan p && p.State == "waiting" && p.HookId == e.ID;

        // starting

        public static bool Interacted(Architect by, Entity target, string how)
        {
            if (W == null || P == null || by == null || target == null || !P.Architects.Contains(by))
            {
                return false;
            }
            bool handled = DriftDirector.Talked(by, target, how);   // Drift: the faction's giver and people
            if (!handled && IsHook(target) && !(target is Architect ha && (!ha.IsAlive || ha.UnconsciousCycles > 0)))
            {
                Start(target.AssociatedQuest, by);
                handled = true;
            }
            foreach (var q in Plans("active"))
            {
                if (q.Plan.Step == null)
                {
                    continue;
                }
                foreach (var st in q.Plan.Step.AllWays())   // (a journey step's other ways hear it too)
                    if (st.Objective == "talk" && st.Ents.TryGetValue("who", out int id) && id == target.ID)
                    {
                        st.Vals["talked"] = "1";
                    }
            }
            Acted(by, how, target);
            Journeys.Heard(by, target, how);   // journey twists revealed by talk, untying, examining
            return handled;
        }

        public static void Acted(Architect by, string how, params Entity[] about)
        {
            if (W == null || P == null || by == null || string.IsNullOrEmpty(how) || !P.Architects.Contains(by))
            {
                return;
            }
            var ids = new HashSet<int>(about.Where(e => e != null).Select(e => e.ID));
            if (ids.Count == 0)
            {
                return;
            }
            foreach (var q in Plans("active"))
            {
                if (q.Plan.Step == null)
                {
                    continue;
                }
                foreach (var st in q.Plan.Step.AllWays())
                    if (st.Ents.Values.Any(ids.Contains))
                    {
                        st.Vals[Loc.En("drift_state.by") + how] = by.ID.ToString();
                    }
            }
        }

        public static void Struck(Architect by, Architect victim)
        {
            if (W == null || by == null || victim == null || by == victim)
            {
                return;
            }
            foreach (var q in Plans("active"))
            {
                if (q.Plan.Step == null)
                {
                    continue;
                }
                foreach (var st in q.Plan.Step.AllWays())
                    if (st.Ents.ContainsValue(victim.ID))
                    {
                        st.Vals[Loc.En("journey_objectives.hit") + by.ID] = "1";
                    }
            }
        }

        public static void Start(Quest q, Architect by)
        {
            var plan = q.Plan;
            if (plan == null || plan.State != "waiting")
            {
                return;
            }
            plan.State = "active";
            plan.Current = 0;
            CompanionDirector.QuestStarted(q, by);
            Say(q, plan.Steps[0], by, true);
            Begin(q, plan.Steps[0]);
        }

        static Location StepPlace(QuestStep st, Architect by)
        {
            foreach (var e in st.Ents.Values.Select(QuestLocate.Live))
            {
                if (e is Location l)
                {
                    return l;
                }
                if (e is Architect a && a != by && a.Location != null)
                {
                    return a.Location;
                }
                if (e is Structure s && s.Block?.District?.Location != null)
                {
                    return s.Block.District.Location;
                }
            }
            return null;
        }

        // A step is given: who says it, the journal line, the map lead
        static void Say(Quest q, QuestStep st, Architect by, bool fromHook)
        {
            var speaker = st.SpeakerId != 0 ? QuestLocate.Live(st.SpeakerId) as Architect : null;
            if (fromHook && speaker == null)
            {
                speaker = QuestLocate.Live(q.Plan.HookId) as Architect;
            }
            string line = st.Say ?? "";
            if (line.StartsWith("\""))
            {
                // only someone alive and right here can say it
                bool here = speaker != null && speaker.IsAlive && speaker.UnconsciousCycles <= 0 && speaker.District != null && speaker.District == by.District;
                if (here)
                {
                    if (!by.KnownArchitects.Contains(speaker) && !P.Architects.Contains(speaker))
                    {
                        // they say who they are first: the party knows them by name from now on
                        string before = speaker.ReferredToNames.FirstOrDefault() ?? speaker.Name;
                        foreach (var a in P.Architects)
                        {
                            if (!a.KnownArchitects.Contains(speaker))
                            {
                                a.KnownArchitects.Add(speaker);
                            }
                            if (!speaker.KnownArchitects.Contains(a))
                            {
                                speaker.KnownArchitects.Add(a);
                            }
                        }
                        speaker.UpdateNames();
                        line = $"{Cap(before)}: " + Loc.S("quest_runtime.introduces", ("name", speaker.Name)).ToString() + " " + line;
                    }
                    else
                    {
                        line = $"{Cap(speaker.ReferredToNames.FirstOrDefault() ?? speaker.Name.Split(' ')[0])}: {line}";
                    }
                }
                else if (!string.IsNullOrEmpty(st.Journal))
                {
                    line = speaker != null && !speaker.IsAlive
                        ? Loc.S("quest_runtime.lead_from_belongings", ("name", speaker.ReferredToNames.FirstOrDefault() ?? speaker.Name), ("lead", st.Journal)).ToString()
                        : Loc.S("quest_runtime.lead_plain", ("lead", st.Journal)).ToString();
                }
            }
            if (line.Length > 0)
            {
                by.AnnounceToParty(line, Color.Magenta, new EntityList<Entity>(new Entity[] { speaker }.Concat(st.Ents.Values.Select(QuestLocate.Live)).Where(e => e != null)));
            }
            if (!string.IsNullOrEmpty(st.Journal))
            {
                P.Intrigue.Add(new TextStorage(st.Journal, Color.Magenta, new EntityList<Entity>()) { AttachedQuest = q });
                by.AnnounceToParty(Loc.S("quest_runtime.intrigue_updated_map_updated"), Color.Magenta, new EntityList<Entity>());
            }
            var place = QuestModules.Objective(st.Objective)?.Place(StepCtx.For(q, st));
            if (place?.Region != null && !P.CurrentlyMarkedRegions.Contains(place.Region))
            {
                P.CurrentlyMarkedRegions.Add(place.Region);
            }
        }

        public static Block HookPost(Quest q, Architect h)
        {
            var d = h?.District;
            if (q?.Plan == null || d?.DistrictMap == null)
            {
                return null;
            }
            var b = q.Plan.HookBlockId != 0 ? Entity.EntityGetOrNull<Block>(q.Plan.HookBlockId) : null;
            if (b != null && b.District == d)
            {
                return b;
            }
            b = h.HomeStructure?.Block?.District == d ? h.HomeStructure.Block : h.Block;
            if (b == null)
            {
                return null;
            }
            if (b.HasWell())
            {
                b = d.DistrictMap.Where(x => x != null && !x.HasWell() && x.Biome != "ocean").OrderBy(x => Math.Max(Math.Abs(x.X - b.X), Math.Abs(x.Z - b.Z))).ThenBy(x => x.ID).FirstOrDefault() ?? b;
            }
            q.Plan.HookBlockId = b.ID;
            return b;
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        static void Begin(Quest q, QuestStep st)
        {
            st.State = "active";
            var c = StepCtx.For(q, st);
            QuestModules.Objective(st.Objective)?.Begin(c);
            if (st.Alternatives != null)
            {
                foreach (var alt in st.Alternatives) { alt.State = alt.V("hidden") == "1" ? "hidden" : "active"; QuestModules.Objective(alt.Objective)?.Begin(StepCtx.For(q, alt)); }
            }
            // already standing where its obstacles belong: put them in place now
            foreach (var d in LoadedDistricts()) SpawnFor(q, st, d);
        }

        // ticking

        // every few cycles (Game1's objective update)
        public static void Tick()
        {
            if (W?.AllQuests == null || P == null)
            {
                return;
            }
            QuestModules.EnsureReady();
            // now and then
            if ((ulong)Math.Round(W.Cycle) % 500 == 0)
            {
                foreach (var q in Plans("waiting").ToList())
                    if (!Game1.LoadedArchitects.Contains(QuestLocate.Live(q.Plan.HookId) as Architect) && !Game1.LoadedArchitects.Any(a => a.Inventory.Any(i => i.ID == q.Plan.HookId)) && Obsolete(q) is var (gone, why) && gone)
                    {
                        Dissolve(q, why);
                    }
            }
            // a hook in sight: what you notice about them, once
            foreach (var q in Plans("waiting"))
            {
                if (q.Plan.SightSaid || !(QuestLocate.Live(q.Plan.HookId) is Architect h) || !h.IsAlive || !Game1.LoadedArchitects.Contains(h))
                {
                    continue;
                }
                var seer = P.Architects.FirstOrDefault(a => a.IsAlive && a.Block != null && a.Block == h.Block && a.Room == h.Room);
                if (seer == null || string.IsNullOrEmpty(q.Plan.SightLine))
                {
                    continue;
                }
                q.Plan.SightSaid = true;
                // what you notice, then plainly what to do about it
                seer.AnnounceToParty(Loc.S("quest_runtime.to_need_help_offer_your_assistance", ("sight_line", q.Plan.SightLine), ("choice", (h.Sex == "female" ? Loc.S("quest_runtime.she_seems") : (h.Sex == "male" ? Loc.S("quest_runtime.he_seems") : Loc.S("quest_runtime.they_seem")))), ("choice2", (h.Sex == "female" ? Loc.S("quest_runtime.her") : (h.Sex == "male" ? Loc.S("quest_runtime.him") : Loc.S("quest_runtime.them"))))), Color.Magenta, new EntityList<Entity>() { h });
            }
            Persuasion.Prune();
            DriftDirector.Tick();
            YieldWatch.Clear();
            foreach (var q in Plans("active"))
                if (q.Plan.Step is QuestStep qs)
                {
                    foreach (var cs in qs.AllWays())
                    {
                        if ((cs.Objective == "capture" || cs.Objective == "subdue") && cs.Ents.TryGetValue("target", out int tid))
                        {
                            YieldWatch.Add(tid);
                        }
                    }
                }
            foreach (var es in External())   // (realm quests' capture objectives too)
                if (es.Objective == "capture" && es.Ents.TryGetValue("target", out int etid))
                {
                    YieldWatch.Add(etid);
                }
            foreach (var ext in External())
            {
                var c = StepCtx.For(null, ext);
                foreach (var o in ext.Obstacles) QuestModules.Obstacle(o.Module)?.Tick(c, o);
                if (ext.Objective == "confront")
                {
                    OpenConfront(null, ext); // (realm quests' confront objectives too)
                }
            }
            foreach (var q in Plans("active"))
            {
                var plan = q.Plan;
                var st = plan.Step;
                if (st == null)
                {
                    Finish(q, null);
                    continue;
                }
                var c = StepCtx.For(q, st);
                foreach (var o in st.Obstacles) QuestModules.Obstacle(o.Module)?.Tick(c, o);
                var mod = QuestModules.Objective(st.Objective);
                if (mod == null)
                {
                    Fail(q, Loc.En("quest_runtime.unknown_objective", ("objective", st.Objective)));
                    continue;
                }
                if (st.Objective == "confront")
                {
                    OpenConfront(q, st);
                }
                Heir(q, st);
                Follow(q, st, mod, c);
                // the one the step is about vanished without a trace
                var lost = st.Ents.Where(kv => kv.Key is "target" or "captive" or "to" or "who").Select(kv => QuestLocate.Live(kv.Value)).OfType<Architect>()
                              .FirstOrDefault(a => a.IsAlive && !QuestLocate.Findable(a));
                if (lost == null)
                {
                    st.Vals.Remove("lost");
                }
                else
                {
                    int n = int.TryParse(st.Vals.TryGetValue("lost", out var lv) ? lv : "0", out int x) ? x + 1 : 1;
                    st.Vals["lost"] = n.ToString();
                    if (n > 400)
                    {
                        st.State = "failed";
                        st.FailReason = Loc.En("quest_runtime.vanished_without_a_trace", ("lost", lost.Name));
                        Fail(q, st.FailReason);
                        continue;
                    }
                }
                var status = mod.Check(c, out string why);
                // a journey step's other ways
                if (status != StepStatus.Done && st.Alternatives != null)
                {
                    foreach (var alt in st.Alternatives)
                    {
                        var am = QuestModules.Objective(alt.Objective);
                        if (am == null || alt.State is "failed" or "hidden")
                        {
                            continue; // (hidden: a twist's way not revealed yet)
                        }
                        var ac = StepCtx.For(q, alt);
                        var astatus = am.Check(ac, out string awhy);
                        if (astatus == StepStatus.Failed)
                        {
                            alt.State = "failed";
                            alt.FailReason = awhy;
                            continue;
                        }
                        if (astatus != StepStatus.Done)
                        {
                            continue;
                        }
                        alt.State = "done";
                        st.Vals["way"] = alt.Way ?? alt.Objective;
                        c.By = ac.By;
                        status = StepStatus.Done;
                        break;
                    }
                }
                else if (status == StepStatus.Done && st.Alternatives != null)
                {
                    st.Vals["way"] = st.Way ?? st.Objective;
                }
                // the main way failed, but another is still open: the step goes on
                if (status == StepStatus.Failed && st.Alternatives != null && st.Alternatives.Any(a => a.State is not ("failed" or "hidden")))
                {
                    st.Vals["closed"] = why ?? "";
                    continue;
                }
                if (status == StepStatus.Failed)
                {
                    st.State = "failed";
                    st.FailReason = why;
                    Fail(q, why);
                    continue;
                }
                if (status != StepStatus.Done)
                {
                    continue;
                }
                if (!st.Vals.ContainsKey("way"))
                {
                    st.Vals["way"] = st.Way ?? st.Objective;
                }
                Complete(q, st, c);
            }
        }

        static void Heir(Quest q, QuestStep st)
        {
            var asker = QuestLocate.Live(q.Plan.AskerId) as Architect;
            if (asker == null || asker.IsAlive)
            {
                return;
            }
            var heir = new[] { asker.Spouse }.Concat(W.AllHistoricalArchitects.Where(a => a != null && (a.Mother == asker || a.Father == asker)).OrderBy(a => a.ID))
                                            .FirstOrDefault(a => a != null && a.IsAlive && !P.Architects.Contains(a) && QuestLocate.Reachable(a));
            if (heir == null)
            {
                return;
            }
            LocString rel = (heir == asker.Spouse ? Loc.S("quest_runtime.spouse") : Loc.S("quest_runtime.child"));
            q.Plan.AskerId = heir.ID;
            foreach (var s in q.Plan.Steps.Where(s => s.State != "done"))
            {
                foreach (var k in s.Ents.Where(kv => kv.Value == asker.ID).Select(kv => kv.Key).ToList()) s.Ents[k] = heir.ID;
                if (s.Journal != null)
                {
                    P.Intrigue.RemoveAll(t => t.AttachedQuest == q && t.Data == s.Journal);
                    s.Journal = s.Journal.Replace(asker.Name, heir.Name);
                    if (s == st)
                    {
                        P.Intrigue.Add(new TextStorage(s.Journal, Color.Magenta, new EntityList<Entity>()) { AttachedQuest = q });
                    }
                }
            }
            P.Architects.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("quest_runtime.word_reaches_you_is_dead_their", ("asker", asker.Name), ("rel", rel), ("heir", heir.Name), ("location", heir.Location?.Name)), Color.Magenta, new EntityList<Entity>() { heir });
            if (heir.Location?.Region != null && !P.CurrentlyMarkedRegions.Contains(heir.Location.Region))
            {
                P.CurrentlyMarkedRegions.Add(heir.Location.Region);
            }
        }

        static void OpenConfront(Quest q, QuestStep st)
        {
            if (st.V("menu") == "1" || st.V("complied") != null)
            {
                return;
            }
            if (long.TryParse(st.V("menuafter"), out long after) && W.Cycle < after)
            {
                return;
            }
            if (!(st.Ents.TryGetValue("target", out int tid) && QuestLocate.Live(tid) is Architect t) || !t.IsAlive)
            {
                return;
            }
            if (st.V("refusedonce") == "1" && !CaptureObjective.Defeated(t) && !t.ArchitectsWhoISurrenderedTo.Any(P.Architects.Contains))
            {
                return;
            }
            var by = P.Architects.Where(a => a.IsAlive && QuestLocate.Together(a, t)).OrderBy(a => a.ID).FirstOrDefault();
            if (by == null)
            {
                return;
            }
            Persuasion.BeginConfront(by, t, q, q?.Plan.Current ?? -1, st);
        }

        // playtest 12-09: the district of a place that holds an active step's objective (the travel cursor defaults to it), else 0
        public static int DistrictIndexFor(Location l)
        {
            if (W?.AllQuests == null || l?.Districts == null || l.Districts.Count < 2)
            {
                return 0;
            }
            QuestModules.EnsureReady();
            foreach (var q in Plans("active"))
                if (q.Plan.Step is QuestStep st && st.State == "active")
                {
                    var c = StepCtx.For(q, st);
                    for (int i = 0; i < l.Districts.Count; i++)
                        if (l.Districts[i] != null && ObstacleBase.Anchor(c, l.Districts[i]).Block != null)
                        {
                            return i;
                        }
                }
            return 0;
        }

        static IEnumerable<QuestStep> ActiveSteps(string objective) =>
            Plans("active").Select(q => q.Plan.Step).Concat(External()).Where(s => s != null && s.Objective == objective && s.State == "active");

        public static bool WantsOffering(Architect by, Object altar)
        {
            if (W == null || P == null || by == null || !P.Architects.Contains(by))
            {
                return false;
            }
            var s = altar?.Room?.Structure;
            return ActiveSteps("offer").Any(st => (!st.Ents.TryGetValue("place", out int pid) || pid == by.Location?.ID) && (s == null || s.Type == "shrine"));
        }

        public static void Offered(Architect by, Object o)
        {
            if (W == null || P == null || by == null || !P.Architects.Contains(by))
            {
                return;
            }
            foreach (var st in ActiveSteps("offer").Where(st => (!st.Ents.TryGetValue("place", out int pid) || pid == by.Location?.ID) && st.V("converted") == null))
            {
                st.Vals["converted"] = o.ID.ToString();
                by.AnnounceToParty(Loc.S("quest_runtime.there_it_is_divine_now_take", ("name", o.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { o });
                break;
            }
        }

        // something was crafted: a craft step wanting one of these has it
        public static void Crafted(Architect by, Object o)
        {
            if (W == null || P == null || by == null || o == null || !P.Architects.Contains(by))
            {
                return;
            }
            foreach (var st in ActiveSteps("craft").Where(st => st.V("type") == o.Type && st.V("crafted") == null))
            { st.Vals["crafted"] = o.ID.ToString(); break; }
        }

        public static void Journal(Quest q, QuestStep st, string line, Location place)
        {
            if (P == null)
            {
                return;
            }
            P.Intrigue.RemoveAll(t => t.AttachedQuest == q && t.Data == st.Journal);
            st.Journal = line;
            P.Intrigue.Add(new TextStorage(line, Color.Magenta, new EntityList<Entity>()) { AttachedQuest = q });
            if (place?.Region != null && !P.CurrentlyMarkedRegions.Contains(place.Region))
            {
                P.CurrentlyMarkedRegions.Add(place.Region);
            }
        }

        static LocString WordSource(Entity about)
        {
            if (about is Architect m && DriftDirector.IsMember(m))
            {
                return Loc.S("quest_runtime.word_source_runner", ("faction", W.Drift.Faction.Name));
            }
            var lead = P.Architects.FirstOrDefault(a => a.IsAlive);
            var here = (IEnumerable<Architect>)lead?.Room?.Architects ?? lead?.Block?.Architects;
            var local = here?.Where(a => a != null && a != about && a.IsAlive && a.UnconsciousCycles <= 0 && !P.Architects.Contains(a) && Game1.GameWorld.HumanoidRaces.Contains(a.Race)).OrderBy(a => a.ID).FirstOrDefault();
            if (local != null)
            {
                return Loc.S("quest_runtime.word_source_local", ("who", local.Name));
            }
            return Loc.S("quest_runtime.word_source_traveller");
        }

        static void Follow(Quest q, QuestStep st, IObjectiveModule mod, StepCtx c)
        {
            if (!st.Ents.Keys.Any(k => k is "target" or "captive" or "item" or "to" or "who") || st.Objective is "network" or "mark" or "repair")
            {
                return;
            }
            var place = mod.Place(c);
            if (place == null)
            {
                return;
            }
            if (!st.Vals.TryGetValue("at", out var was))
            {
                st.Vals["at"] = place.ID.ToString();
                return;
            }
            if (was == place.ID.ToString())
            {
                return;
            }
            st.Vals["at"] = place.ID.ToString();
            var who = c.E("target") ?? c.E("captive") ?? c.E("item") ?? c.E("to") ?? c.E("who") ?? c.E("device");
            bool road = who is Architect wa && QuestLocate.OnTheRoad(wa);
            // the word comes from someone
            LocString source = WordSource(who);
            LocString line = (road ? Loc.S("quest_runtime.word_from_left_heading_for", ("source", source), ("who", who.Name), ("place", place.Name)) : Loc.S("quest_runtime.word_from_is_in_now", ("source", source), ("value", who?.Name ?? Loc.En("quest_runtime.what_you_re_after")), ("place", place.Name)));
            P.Architects.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("quest_runtime.intrigue_updated_map_updated_2", ("line", line)), Color.Magenta, new EntityList<Entity>());
            P.Intrigue.RemoveAll(t => t.AttachedQuest == q && t.Data == st.Journal);
            st.Journal = Loc.En("quest_runtime.has_moved_on_to", ("journal", st.Journal), ("who", who?.Name), ("place", place.Name));
            P.Intrigue.Add(new TextStorage(st.Journal, Color.Magenta, new EntityList<Entity>()) { AttachedQuest = q });
            if (place.Region != null && !P.CurrentlyMarkedRegions.Contains(place.Region))
            {
                P.CurrentlyMarkedRegions.Add(place.Region);
            }
        }

        public static void ForceStep(Quest q, Architect by)
        {
            if (q?.Plan?.State != "active" || !(q.Plan.Step is QuestStep st))
            {
                return;
            }
            if (!st.Vals.ContainsKey("way"))
            {
                st.Vals["way"] = st.Way ?? st.Objective;
            }
            var c = StepCtx.For(q, st); c.By = by;
            Complete(q, st, c);
        }

        static void Complete(Quest q, QuestStep st, StepCtx c)
        {
            var plan = q.Plan;
            st.State = "done";
            var by = c.By ?? P.Architects.FirstOrDefault(a => a.IsAlive);
            foreach (var o in st.Obstacles) QuestModules.Obstacle(o.Module)?.AfterDone(c, o);
            WarQuests.StepDone(q, st, by);   // a war step moves its war
            if (!string.IsNullOrEmpty(st.DoneLine))
            {
                by?.AnnounceToParty(st.DoneLine, Color.Magenta, new EntityList<Entity>());
            }
            // this step's journal line is spent
            P.Intrigue.RemoveAll(t => t.AttachedQuest == q && t.Data == st.Journal);
            plan.Current++;
            var next = plan.Step;
            if (next == null)
            {
                Finish(q, c);
                return;
            }
            // a later step may no longer be possible
            var nm = QuestModules.Objective(next.Objective);
            var nbad = nm == null ? Loc.En("quest_runtime.unknown_objective", ("objective", next.Objective)) : nm.Validate(StepCtx.For(q, next));
            // someone on the road (fled, migrating) can still be followed
            if (nbad != null && next.Ents.Values.Select(QuestLocate.Live).OfType<Architect>().All(a => QuestLocate.Findable(a)) && nbad.Contains("isn't alive and placed"))
            {
                nbad = null;
            }
            if (nbad != null)
            {
                plan.EndedEarly = Loc.En("quest_runtime.step_could_no_longer_be_done", ("current", plan.Current + 1), ("objective", next.Objective), ("nbad", nbad));
                Console.WriteLine($"[quests] {q.ID} ends early: {plan.EndedEarly}");
                plan.Steps.RemoveRange(plan.Current, plan.Steps.Count - plan.Current);
                Finish(q, c); return;
            }
            if (by != null)
            {
                Say(q, next, by, false);
            }
            Begin(q, next);
        }

        static void Finish(Quest q, StepCtx c)
        {
            var plan = q.Plan;
            plan.State = "done";
            CompanionDirector.QuestDone(q);
            c ??= StepCtx.For(q, null);
            QuestModules.Finale(plan.Finale ?? "crystal")?.Finish(c);
            P.Intrigue.RemoveAll(t => t.AttachedQuest == q);
            Release(q);
        }

        public static void Fail(Quest q, string why)
        {
            var plan = q.Plan;
            if (plan == null || plan.State == "failed")
            {
                return;
            }
            plan.State = "failed";
            var lead = P?.Architects.FirstOrDefault(a => a.IsAlive);
            if (lead != null && plan.Current >= 0)
            {
                lead.AnnounceToParty(Loc.S("quest_runtime.a_quest_has_failed", ("why", why)), Color.Red, new EntityList<Entity>());
                if (plan.Current >= 0 && QuestLocate.Live(plan.AskerId) is Architect asker && asker.IsAlive)
                {
                    foreach (var a in P.Architects) asker.ChangeOpinion(a, -40, "disappointed");
                }
            }
            P?.Intrigue.RemoveAll(t => t.AttachedQuest == q);
            Release(q);
        }

        static void Release(Quest q)
        {
            foreach (var st in q.Plan.Steps)
            {
                var c = StepCtx.For(q, st);
                // guards stand down; nothing new comes (an unfinished step's ambush never fires)
                foreach (var o in st.Obstacles)
                {
                    if (st.State != "done")
                    {
                        o.Fired = true;
                    }
                    var om = QuestModules.Obstacle(o.Module);
                    om?.AfterDone(c, o);
                    om?.Despawn(c, o);   // traps and mines go
                }
                foreach (var id in st.Ents.Values)
                    if (QuestLocate.Live(id) is Entity e)
                    {
                        if (e.AssociatedQuest == q)
                        {
                            e.AssociatedQuest = null;
                        }
                        if (e is Object ob && ob.QuestConsoleUsedFor == q)
                        {
                            ob.QuestConsoleUsedFor = null;
                        }
                    }
            }
            if (QuestLocate.Live(q.Plan.HookId) is Entity h && h.AssociatedQuest == q)
            {
                h.AssociatedQuest = null;
            }
            q.Dissolved = true;
            W.AllQuests.Remove(q);
        }

        public static void Dissolve(Quest q, string why)
        {
            if (q.Plan.State == "active")
            {
                Fail(q, why);
                return;
            }
            if (q.Plan.State == "waiting")
            {
                q.Plan.State = "failed";
                q.Plan.EndedEarly = (Loc.En("quest_runtime.dissolved_before_anyone_took_it_up") + " ") + why;
            }
            Release(q);
        }

        public static (bool, string) Obsolete(Quest q)
        {
            var plan = q.Plan;
            if (plan.State != "waiting")
            {
                return (false, "");
            }
            if (plan.HookModule == "document")
            {
                if (!(QuestLocate.Live(plan.HookId) is Object doc) || QuestLocate.Item(doc).At == null)
                {
                    return (true, Loc.En("quest_runtime.the_note_was_lost"));
                }
            }
            else
            {
                if (!(QuestLocate.Live(plan.HookId) is Architect h) || !h.IsAlive || h.Bound)
                {
                    return (true, Loc.En("quest_runtime.the_one_who_would_have_asked"));
                }
                if (!QuestLocate.Reachable(h))
                {
                    return (true, Loc.En("quest_runtime.the_one_who_would_have_asked_2"));
                }
                if (P != null && P.Architects.Count > 0 && !P.Architects.Any(m => m.IsAlive && CommandProcessor.CanUnderstandEachOther(h, m)))
                {
                    return (true, Loc.En("quest_runtime.the_one_who_would_have_asked_3"));
                }
            }
            var st = plan.Steps.FirstOrDefault();
            var m = QuestModules.Objective(st?.Objective);
            var bad = m == null ? Loc.En("quest_runtime.no_objective") : m.Validate(StepCtx.For(q, st));
            // someone on the road (migrating) will arrive somewhere: not a reason to drop the quest
            if (bad != null && bad.Contains("isn't alive and placed") && st.Ents.Values.Select(QuestLocate.Live).OfType<Architect>().All(a => QuestLocate.Findable(a)))
            {
                bad = null;
            }
            return bad != null ? (true, bad) : (false, "");
        }

        // obstacles

        static IEnumerable<District> LoadedDistricts() =>
            Game1.LoadedArchitects.Select(a => a?.District).Where(d => d != null && d.IsLoaded).Distinct().ToList();   // (spawning adds people)

        public static void OnDistrictLoad(District d)
        {
            if (W?.AllQuests == null || d == null)
            {
                return;
            }
            QuestModules.EnsureReady();
            OfferHere(d);
            foreach (var q in Plans("active"))
                if (q.Plan.Step is QuestStep st)
                {
                    SpawnFor(q, st, d);
                }
            foreach (var ext in External()) SpawnFor(null, ext, d);
        }

        static void OfferHere(District d)
        {
            var l = d.Location;
            if (P == null || l == null || !W.SettlementTypes.Contains(l.Type) || !W.AllowSideQuests || Game1.GameWorld.GameMode == "ascendant")
            {
                return;
            }
            if (Realms.Realmwalker.Active)
            {
                return;
            }
            bool HookHere(Quest q) => QuestLocate.Live(q.Plan.HookId) is Architect h && h.IsAlive && h.Location == l;
            if (!Plans("waiting").Any(HookHere) && W.Cycle - l.QuestOfferCycle >= 24192000)
            {
                l.QuestOfferCycle = Math.Max(1, W.Cycle);
                var q = QuestGen.TryMakeAt(W, l);
                if (q != null && !q.Failed)
                {
                    W.SuccessfulQuests++;
                    W.AllQuests.Add(q);
                }
            }
            // someone asking for help waits outside, in the street by their building
            foreach (var q in Plans("waiting").ToList())
            {
                if (!(QuestLocate.Live(q.Plan.HookId) is Architect hw) || !hw.IsAlive || hw.District != d || !Game1.LoadedArchitects.Contains(hw))
                {
                    continue;
                }
                if (hw.Bound || hw.UnconsciousCycles > 0)
                {
                    continue;
                }
                var post = HookPost(q, hw);
                if (post == null)
                {
                    continue;
                }
                if (hw.Room != null)
                {
                    hw.Room.Architects.Remove(hw);
                    hw.Room = null;
                }
                if (hw.Block != post)
                {
                    Relocation.MoveWithin(hw, post, null, null);
                }
                if (!post.Architects.Contains(hw))
                {
                    post.Architects.Add(hw);
                }
                hw.Task = "questwait"; hw.CyclesLeftInTask = 9999999; hw.Target = (hw.Location, hw.District, post, null);
            }
            // one small hint, once a game, the first time someone asking for help is in town
            foreach (var q in Plans("waiting").ToList())
            {
                if (q.Plan.RumorSaid || !(QuestLocate.Live(q.Plan.HookId) is Architect h) || !h.IsAlive || h.Location != l)
                {
                    continue;
                }
                q.Plan.RumorSaid = true;
                if (P.QuestMarkerHintSaid)
                {
                    continue;
                }
                var lead = P.Architects.FirstOrDefault(a => a.IsAlive);
                if (lead == null)
                {
                    break;
                }
                P.QuestMarkerHintSaid = true;
                lead.AnnounceToParty(Loc.S("quest_runtime.pink_marker_hint"), Color.Magenta, new EntityList<Entity>());
            }
        }

        static void SpawnFor(Quest q, QuestStep st, District d)
        {
            if (st.Obstacles.Count == 0)
            {
                return;
            }
            var c = StepCtx.For(q, st);
            if (ObstacleBase.Anchor(c, d).Block == null)
            {
                return; // the objective isn't in this district
            }
            foreach (var o in st.Obstacles)
            {
                if (o.Live.Count > 0)
                {
                    continue; // already in place
                }
                var m = QuestModules.Obstacle(o.Module);
                if (m == null || !m.Fits(st.GuardedAs, c))
                {
                    continue;
                }
                m.Spawn(c, o, d);
            }
        }

        public static void OnDistrictUnload(District d)
        {
            if (W?.AllQuests == null || d == null)
            {
                return;
            }
            var all = W.AllQuests.ToList().Where(q => q?.Plan != null).OrderBy(q => q.ID).SelectMany(q => q.Plan.Steps.Select(st => (q, st)))
                       .Concat(External().Select(st => ((Quest)null, st)));
            foreach (var (q, st) in all)
                {
                    var c = StepCtx.For(q, st);
                    foreach (var o in st.Obstacles)
                        if (o.Live.Count > 0 && o.Live.Select(QuestLocate.Live).Any(e => (e as Architect)?.District == d || (e as Object)?.Block?.District == d))
                        {
                            QuestModules.Obstacle(o.Module)?.Despawn(c, o);
                        }
                }
        }
    }
}
