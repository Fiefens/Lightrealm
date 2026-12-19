using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static IEnumerable<(Faction F, DriftState D)> JourneyFactions()
        {
            foreach (var f in W.AllFactions.Where(x => x != null && !x.Dissolved).OrderBy(x => x.ID).ToList())
            {
                FactionLife.EnsureAgenda(W, f);
                var core = FactionLife.Core(f); var s = FactionLife.CoreStructure(f); var lead = FactionLife.Leader(f);
                if (core == null || s == null || lead == null)
                {
                    continue;
                }
                yield return (f, new DriftState { FactionId = f.ID, GiverId = lead.ID, StartStructureId = s.ID, StartLocationId = core.ID });
            }
        }

        static void JourneyTestsInner()
        {
            Test("journeys: adventures - each binds in some world faction, early and late; scenes carry their own obstacles; told in full", () =>
            {
                var saved = W.Drift;
                var advs = StoryTemplates.All.OfType<Adventure>().ToList();
                var bound = advs.ToDictionary(t => t.Id, t => 0);
                var report = new List<string>();
                try
                {
                    foreach (var (f, d) in JourneyFactions())
                    {
                        W.Drift = d;
                        foreach (int number in new[] { 0, 3 })
                        {
                            var j = new Journey { Number = number, LegsPlanned = 3 };
                            var c = StoryCtx.For(d, j, d.Core, 999);
                            foreach (var t in advs.Where(t => number >= t.MinJourney && (!c.Gentle || t.Gentle || t.Roles.Contains("F"))))
                                foreach (var role in t.Roles.Select(r => r.ToString()))
                                {
                                    var leg = t.Bind(c, role);
                                    if (leg == null)
                                    {
                                        continue;
                                    }
                                    bound[t.Id]++;
                                    Expect(leg.Steps.All(s => s.V("preset") == "1" || s.Objective is "lay" or "return" or "persuade" or "talk"), $"{t.Id}: a scene without its own obstacles");
                                    Expect(leg.Steps.Any(s => s.Obstacles.Count > 0), $"{t.Id}: nothing in the way at all");
                                    foreach (var st in leg.Steps) foreach (var ob in st.Obstacles)
                                        Expect(QuestModules.Obstacle(ob.Module)?.Fits(st.GuardedAs, StepCtx.For(null, st)) == true, $"{t.Id}: '{ob.Module}' doesn't fit '{st.GuardedAs}' at {Entity.EntityGetOrNull<Location>(leg.PlaceId)?.Type}");
                                    Expect(leg.Lines.All(l => !l.Contains("{") && !l.Contains("drift.adv.")), $"{t.Id}: unfilled text: {string.Join(" / ", leg.Lines)}");
                                    Expect(leg.Steps.All(s => !s.Journal.Contains("{")), $"{t.Id}: unfilled journal");
                                    foreach (var way in leg.Steps.Last().AllWays().Select(w => w.Way).Append("fight"))
                                        Expect(t.Rewards(leg, way).Any(), $"{t.Id}: no reward for '{way}'");
                                    if (t is FirstAdventures.StolenOrders)
                                    {
                                        var q = new Quest(W, plot: true) { Plan = new QuestPlan() };
                                        foreach (var st in leg.Steps) q.Plan.Steps.Add(new QuestStep { Objective = st.Objective, Ents = new Dictionary<string, int>(st.Ents) });
                                        Expect(t.Prepare(c, leg, q, Me), "the orders couldn't be written");
                                        var doc = leg.Get<Object>("item");
                                        Expect(doc?.LetterContent != null && QuestLocate.Item(doc).At != null, "the orders aren't anywhere");
                                        leg.Get<Structure>("hall")?.HistoricalObjects.Remove(doc); doc?.Delete(); QuestLocate.Invalidate();
                                    }
                                    if (!report.Any(r => r.StartsWith($"[{t.Id} ")))
                                    {
                                        report.Add($"[{t.Id} j{number} {role} {leg.TwistId}] {leg.Title}: {leg.Lines[0]} || {leg.Lines[1]} || {leg.Lines[2]}");
                                    }
                                }
                        }
                    }
                    // the first journey's openers at the real distances from each home
                    var nearHome = new List<string>();
                    foreach (var (f, d) in JourneyFactions())
                    {
                        W.Drift = d;
                        var j = new Journey { Number = 0, LegsPlanned = 2 };
                        var parts = new List<string>();
                        foreach (int tiles in new[] { 4, 7, 10 })
                        {
                            var c = StoryCtx.For(d, j, d.Core, tiles);
                            parts.Add($"{tiles}: " + string.Join(" ", StoryTemplates.Eligible(c, "O").Where(t => t.Bind(c, "O") != null).Select(t => t.Id)));
                        }
                        var around = StoryCtx.For(d, j, d.Core, 10).PlacesNear().Where(l => l != d.Core).GroupBy(l => l.Type).Select(g => $"{g.Key} {g.Count()}");
                        nearHome.Add($"{f.Name} at {d.Core?.Name} [{string.Join(" | ", parts)}] places within 10: {string.Join(", ", around)}");
                    }
                    Record("journeys: openers near home, first journey (info)", "INFO", string.Join(" #### ", nearHome));
                }
                finally { W.Drift = saved; }
                Record("journeys: adventure binds (info)", "INFO", string.Join(", ", bound.Select(kv => $"{kv.Key} {kv.Value}")));
                Record("journeys: adventure samples (info)", "INFO", string.Join(" #### ", report));
                Expect(advs.Count == 56, $"{advs.Count} adventures");
                Expect(bound.Values.Sum() > 0, "no adventure binds anywhere in this world");
            });

            Test("journeys: the difficulty table (legs, distance, gentle)", () =>
            {
                Expect(Journeys.LegsFor(0) == 2 && Journeys.LegsFor(1) == 2 && Journeys.LegsFor(2) == 3 && Journeys.LegsFor(4) == 3, "legs 0-4");
                Expect(Journeys.LegsFor(5) >= 3 && Journeys.LegsFor(9) <= 4 && Journeys.LegsFor(10) >= 4 && Journeys.LegsFor(11) <= 5, "legs 5+");
                Expect(Journeys.TilesFor(0) == 4 && Journeys.TilesFor(3) == 6 && Journeys.TilesFor(7) == 8 && Journeys.TilesFor(12) == 10, "tiles");
                Expect(Journeys.IsGentle(0) && Journeys.IsGentle(1) && !Journeys.IsGentle(2), "gentle");
                Expect(StoryTemplates.All.Select(t => t.Id).Distinct().Count() == StoryTemplates.All.Count, "two templates share an id");
                Expect(StoryTemplates.All.Any(t => t.Roles.Contains("O") && t.Gentle) && StoryTemplates.All.Any(t => t.Roles.Contains("F")), "no gentle opener or no finale");
            });

            Test("journeys: ways - a step's other objective completes it and names the way; the main way names its own", () =>
            {
                QuestModules.EnsureReady();
                var giver = TempPerson(Me.Location);
                var other = TempPerson(Me.Location);
                var book = new Object(null, "scroll", new EntityList<Material>() { W.Vitalium }, null);
                Me.Inventory.Add(book);
                var made = new List<Quest>();
                try
                {
                    foreach (bool useAlt in new[] { true, false })
                    {
                        var q = new Quest(W, plot: true);
                        q.Plan = new QuestPlan { HookId = giver.ID, AskerId = giver.ID, Finale = "journey", Seed = "test: ways" };
                        q.Plan.Steps.Add(new QuestStep { Objective = "talk", Way = "talk", Journal = "Talk." }.Ent("who", other)
                            .Or(new QuestStep { Objective = "act", Way = "read" }.Ent("target", book).Val("how", "read")));
                        W.AllQuests.Add(q); made.Add(q);
                        QuestRuntime.Start(q, Me);
                        Expect(q.Plan.Steps[0].Alternatives[0].State == "active", "the other way didn't begin");
                        if (useAlt)
                        {
                            QuestRuntime.Interacted(Me, book, "read");
                        }
                        else
                        {
                            q.Plan.Steps[0].Vals["talked"] = "1";
                        }
                        QuestRuntime.Tick();
                        Expect(q.Plan.State == "done", $"the step wasn't completed by the {(useAlt ? "other" : "main")} way (state {q.Plan.State})");
                        Expect(q.Plan.Steps[0].V("way") == (useAlt ? "read" : "talk"), $"way recorded as '{q.Plan.Steps[0].V("way")}'");
                    }
                    // a closed way (it failed) doesn't fail the step while another is open
                    var q2 = new Quest(W, plot: true);
                    q2.Plan = new QuestPlan { HookId = giver.ID, AskerId = giver.ID, Finale = "journey", Seed = "test: ways closed" };
                    q2.Plan.Steps.Add(new QuestStep { Objective = "persuade", Way = "talk", Journal = "Persuade." }.Ent("target", other).Val("ask", "share_secret")
                        .Or(new QuestStep { Objective = "act", Way = "read" }.Ent("target", book).Val("how", "read")));
                    W.AllQuests.Add(q2); made.Add(q2);
                    QuestRuntime.Start(q2, Me);
                    q2.Plan.Steps[0].Vals["refused"] = "1";
                    QuestRuntime.Tick();
                    Expect(q2.Plan.State == "active", $"a refused persuasion failed the step though reading was still open ({q2.Plan.State})");
                    QuestRuntime.Interacted(Me, book, "read");
                    QuestRuntime.Tick();
                    Expect(q2.Plan.State == "done" && q2.Plan.Steps[0].V("way") == "read", $"the open way didn't finish it ({q2.Plan.State}, way {q2.Plan.Steps[0].V("way")})");
                }
                finally
                {
                    foreach (var q in made) W.AllQuests.Remove(q);
                    Me.Inventory.Remove(book);
                    Bury(giver, other);
                }
            });

            Test("journeys: every template binds somewhere in this world, and its legs are well told", () =>
            {
                var saved = W.Drift;
                var report = new List<string>();
                var bound = StoryTemplates.All.ToDictionary(t => t.Id, t => 0);
                try
                {
                    foreach (var (f, d) in JourneyFactions())
                    {
                        W.Drift = d;
                        var j = new Journey { Number = 3, LegsPlanned = 3 };
                        var c = StoryCtx.For(d, j, d.Core, 999);
                        foreach (var t in StoryTemplates.All)
                            foreach (var role in t.Roles.Select(r => r.ToString()))
                            {
                                var leg = t.Bind(c, role);
                                if (leg == null)
                                {
                                    continue;
                                }
                                bound[t.Id]++;
                                Expect(!string.IsNullOrWhiteSpace(leg.Title) && leg.Lines.All(l => !string.IsNullOrWhiteSpace(l)), $"{t.Id} for {f.Name}: not fully told");
                                Expect(t is Adventure || leg.Lines[2].Contains("1."), $"{t.Id}: 'Huh?' isn't step by step: {leg.Lines[2]}");   // (adventures tell the way in prose, not as numbered orders)
                                Expect(leg.Steps.Count > 0 && leg.Steps.All(s => !string.IsNullOrEmpty(s.Journal) && !string.IsNullOrEmpty(s.DoneLine)), $"{t.Id}: a step without a journal or done line");
                                Expect(leg.Steps.Last().AllWays().Count() >= 2 || leg.Slot("holder") == 0, $"{t.Id}: only one way to do it, with someone to face");   // (nobody holds it in person: free it / take it is the way)
                                Expect(leg.Steps.All(s => s.AllWays().Select(w => w.Way).Distinct().Count() == s.AllWays().Count()), $"{t.Id}: two ways with one name");
                                Expect(Entity.EntityGetOrNull<Location>(leg.PlaceId) != null, $"{t.Id}: no place");
                                Expect(!leg.Slots.Values.Select(QuestLocate.Live).OfType<Architect>().Any(a => c.Party.Contains(a)), $"{t.Id}: a slot is the party");
                                if (leg.Get<Architect>("target") is Architect tg)
                                {
                                    Expect(FactionLife.FactionOf(tg) != f, $"{t.Id}: targets one of its own ({tg.Name})");
                                }
                                foreach (var st in leg.Steps) foreach (var w in st.AllWays())
                                    {
                                        if (w.Objective is "return" or "recoverdoc" or "recover" && !w.Ents.ContainsKey("item"))
                                        {
                                            continue; // (the letter / the orders are written when the leg starts)
                                        }
                                        var bad = QuestModules.Objective(w.Objective)?.Validate(StepCtx.For(null, w));
                                        Expect(bad == null, $"{t.Id}: way '{w.Way}' can't be done: {bad}");
                                    }
                                foreach (var r in new[] { "fight", "talk", "sneak", "free", "take", "deliver" })
                                    Expect(t.Rewards(leg, r).Any(), $"{t.Id}: no reward for '{r}'");
                                if (report.Count < 30)
                                {
                                    report.Add($"{t.Id} for {f.Name} ({role}, twist {leg.TwistId}): {leg.Lines[0]}");
                                }
                            }
                    }
                }
                finally { W.Drift = saved; }
                Record("journeys: binds per template (info)", "INFO", string.Join(", ", bound.Select(kv => $"{kv.Key} {kv.Value}")));
                Record("journeys: sample legs (info)", "INFO", string.Join(" | ", report));
                Need(bound.Values.Sum() > 0, "no faction can take a recruit in this world");
                Expect(bound["fx_word"] > 0, "the fixture opener never binds");
                Expect(bound["fx_reckoning"] > 0, "the fixture finale never binds");
            });

            Test("journeys: every faction that can take a recruit gets a charge - opener near home, told three ways", () =>
            {
                var saved = W.Drift;
                var report = new List<string>();
                int fit = 0, charged = 0;
                try
                {
                    foreach (var (f, d) in JourneyFactions())
                    {
                        fit++;
                        W.Drift = d;
                        var job = Journeys.Charge(d);
                        if (job == null)
                        {
                            // why: the nearest people a gentle opener could use, and what rules them out
                            var c0 = StoryCtx.For(d, new Journey { Number = 0 }, d.Core, Journeys.TilesFor(0) + 6);
                            var near = c0.PlacesNear().Where(l => l != d.Core).SelectMany(l => l.Districts.SelectMany(x => x.DistrictArchitects)).Where(a => a != null && a.IsAlive && c0.Humanoid(a)).Distinct().ToList();
                            var pl = c0.PlacesNear().ToList();
                            report.Add($"{f.Name}: NO CHARGE (core {d.Core?.Name} [{d.Core?.Region?.X},{d.Core?.Region?.Z}], {pl.Count} places {string.Join("/", pl.Take(4).Select(l => l.Name + ":" + l.Districts.Sum(x => x.DistrictArchitects.Count) + ":" + W.AllHistoricalArchitects.Count(a => a != null && a.Location == l)))}; within {c0.MaxTiles}t: {near.Count} people, open {near.Count(c0.Open)}, reachable {near.Count(QuestLocate.Reachable)}, free {near.Count(a => QuestGen.Free(a))}, member {near.Count(a => c0.MemberIds.Contains(a.ID))}, safe {near.Count(a => c0.SafeAt(QuestLocate.WhereIs(a)))})");
                            continue;
                        }
                        charged++;
                        var leg = job.Journey.Current;
                        int tiles = FactionLife.Tiles(d.Core, Entity.EntityGetOrNull<Location>(leg.PlaceId));
                        report.Add($"{f.Name}: {leg.TemplateId} ({leg.TwistId}) {tiles}t - {job.Lines[0]}");
                        Expect(job.Kind == "journey" && leg.Role == "O", $"{f.Name}: not an opener ({leg.Role})");
                        Expect(StoryTemplates.Get(leg.TemplateId).Gentle, $"{f.Name}: the first journey's opener isn't gentle ({leg.TemplateId})");
                        Expect(tiles <= Journeys.TilesFor(0) + 6, $"{f.Name}: the opener is {tiles} tiles from home");
                        Expect(job.Lines.All(l => !string.IsNullOrWhiteSpace(l)) && !job.Title.StartsWith("A journey"), $"{f.Name}: the charge isn't fully told, or the card still says 'A journey:'");   // (playtest 12-09: only the leader's words)
                        Expect(Journeys.StillGood(job), $"{f.Name}: the charge can't be taken");
                        Expect(job.Journey.LegsPlanned == 2, $"{f.Name}: first journey has {job.Journey.LegsPlanned} legs");
                    }
                }
                finally { W.Drift = saved; }
                Record("journeys: charges (info)", "INFO", string.Join(" | ", report));
                Need(fit > 0, "no faction can take a recruit in this world");
                Record("journeys: factions charged (info)", "INFO", $"{charged} of {fit}");
                Need(charged > 0, $"no faction of {fit} could give a charge in this world (nobody free near any core)");
            });

            Test("journeys: whole journeys solved leg by leg - ways rotate, rewards by way, next leg near, home and debrief", () =>
            {
                var saved = W.Drift;
                var where = (Me.Location, Me.District, Me.Block, Me.Room);
                int levels = Me.SpendableLevels;
                var invBefore = Me.Inventory.ToList();
                var killed = new List<Architect>();
                var partyBefore = JP.Architects.ToList();
                var spellsBefore = Me.SpellsKnown.ToList();
                var profsBefore = Me.Proficiencies.ToList();
                var lines = new List<string>();
                int journeys = 0, legsDone = 0;
                var waysUsed = new HashSet<string>();
                try
                {
                    foreach (var (f, d0) in JourneyFactions().Take(4))
                    {
                        var d = d0;
                        W.Drift = d;
                        for (int jn = 0; jn < 3; jn++)
                        {
                            var job = Journeys.Charge(d);
                            if (job == null)
                            {
                                lines.Add($"{f.Name} journey {jn}: no charge");
                                break;
                            }
                            d.Board = new List<DriftJob> { job };
                            Expect(DriftDirector.Accept(job, Me), $"{f.Name}: the charge couldn't be taken");
                            var j = d.Journey;
                            Expect(j != null && DriftDirector.ActiveQuest?.Plan.State == "active", $"{f.Name}: no active leg after taking it");
                            if (j == null)
                            {
                                break;
                            }
                            int doneBefore = d.JourneysDone, trustBefore = d.Trust, fragsBefore = Me.Inventory.Count(o => o.Type == "fragment");
                            Location last = d.Core;
                            int guard = 0, pick = jn;
                            while (d.Journey == j && guard++ < 10)
                            {
                                var q = DriftDirector.ActiveQuest;
                                Expect(q != null && q.Plan.State == "active", $"{f.Name}: journey {jn} stalled (log {string.Join(" | ", j.Log)})");
                                if (q == null)
                                {
                                    break;
                                }
                                var leg = j.Current;
                                var place = Entity.EntityGetOrNull<Location>(leg.PlaceId);
                                if (leg.Role != "H" && leg.Role != "R")
                                {
                                    Expect(FactionLife.Tiles(last, place) <= Journeys.TilesFor(j.Number) + 6, $"{leg.TemplateId}: {FactionLife.Tiles(last, place)} tiles from the last leg");
                                    Expect(j.Legs.Count(l => l.PlaceId == leg.PlaceId && l.Role != "H") == 1, $"{leg.TemplateId}: back to a place this journey used");
                                }
                                // each step by one of its ways (rotating), the way a player would leave the world
                                for (int s = 0; s < 6 && q.Plan.State == "active"; s++)
                                {
                                    var st = q.Plan.Step;
                                    var ways = st.AllWays().Where(w => w.State != "hidden").ToList();
                                    var way = ways[pick++ % ways.Count];
                                    if (way.Objective == "subdue" && way.Ents.TryGetValue("target", out int tid) && QuestLocate.Live(tid) is Architect victim)
                                    {
                                        killed.Add(victim);
                                    }
                                    QuestModules.Objective(way.Objective).Solve(StepCtx.For(q, way), Me);
                                    for (int k = 0; k < 3 && q.Plan.Step == st && q.Plan.State == "active"; k++) QuestRuntime.Tick();
                                    Expect(q.Plan.Step != st || q.Plan.State != "active", $"{leg.TemplateId}: way '{way.Way}' ({way.Objective}) solved but the step didn't end");
                                    if (q.Plan.Step == st)
                                    {
                                        break;
                                    }
                                }
                                Expect(q.Plan.State == "done", $"{leg.TemplateId}: the leg's quest is {q.Plan.State}");
                                if (q.Plan.State != "done")
                                {
                                    break;
                                }
                                if (leg.Role == "H")
                                {
                                    continue;
                                }
                                legsDone++;
                                waysUsed.Add(leg.WayUsed);
                                Expect(leg.WayUsed != null && leg.Rewards.Count > 0, $"{leg.TemplateId}: way {leg.WayUsed}, rewards {leg.Rewards.Count}");
                                lines.Add($"{f.Name} j{jn} {leg.Role} {leg.TemplateId}({leg.TwistId}) way {leg.WayUsed}: {string.Join(",", leg.Rewards)}");
                                if (leg.Role != "R")
                                {
                                    last = place ?? last;
                                }
                            }
                            Expect(d.Journey == null, $"{f.Name}: journey {jn} didn't end (log {string.Join(" | ", j.Log)})");
                            Expect(d.JourneysDone == doneBefore + 1 && d.Trust == trustBefore + 1, $"{f.Name}: home didn't count (done {d.JourneysDone}, trust {d.Trust})");
                            Expect(Me.Inventory.Count(o => o.Type == "fragment") > fragsBefore, $"{f.Name}: no fragments at the debrief");
                            Expect(j.Legs.Last().Role == "H", $"{f.Name}: the journey didn't end with the way home");
                            Expect(j.StoryLegs <= j.LegsPlanned, $"{f.Name}: more legs than planned");
                            Expect(j.Helpers.Count == 0 && !JP.Architects.Any(a => a != Me && j.Legs.Any(l => l.Rewards.Contains(Loc.En("journey_kit.person") + a.ID))), $"{f.Name}: a journey helper didn't go home");
                            journeys++;
                            if (d.Giver == null || !d.Giver.IsAlive)
                            {
                                break;
                            }
                        }
                    }
                }
                finally
                {
                    W.Drift = saved;
                    foreach (var q in W.AllQuests.ToList().Where(q => q?.Plan?.Seed != null && q.Plan.Seed.StartsWith("journey "))) W.AllQuests.Remove(q);
                    foreach (var a in killed) a.IsAlive = true;
                    foreach (var a in JP.Architects.ToList()) if (a != Me && !partyBefore.Contains(a)) JP.Architects.Remove(a);
                    (Me.Location, Me.District, Me.Block, Me.Room) = where;
                    Me.SpendableLevels = levels;
                    foreach (var o in Me.Inventory.ToList()) if (!invBefore.Contains(o)) Me.Inventory.Remove(o);
                    Me.SpellsKnown.Clear(); Me.SpellsKnown.AddRange(spellsBefore);
                    Me.Proficiencies = profsBefore;
                }
                Record("journeys: solved (info)", "INFO", $"{journeys} journeys, {legsDone} legs, ways {string.Join(",", waysUsed)}: " + string.Join(" | ", lines));
                Need(journeys > 0, "no faction could give a journey");
                Expect(waysUsed.Count >= 2, "every leg went the same way");
            });

            Test("journeys: a leg that fails resolves itself - the journey goes on, or goes home", () =>
            {
                var saved = W.Drift;
                var where = (Me.Location, Me.District, Me.Block, Me.Room);
                var invBefore = Me.Inventory.ToList();
                try
                {
                    var pair = JourneyFactions().FirstOrDefault(x => Journeys.Charge(x.D) != null);
                    Need(pair.D != null, "no faction could give a journey");
                    var d = pair.D;
                    W.Drift = d;
                    var job = Journeys.Charge(d);
                    d.Board = new List<DriftJob> { job };
                    Expect(DriftDirector.Accept(job, Me), "the charge couldn't be taken");
                    var j = d.Journey;
                    var q = DriftDirector.ActiveQuest;
                    QuestRuntime.Fail(q, "a test closed every way");
                    DriftDirector.Tick();
                    Expect(j.Legs[0].Failed, "the leg isn't marked failed");
                    Expect(d.Journey == j && j.Legs.Count == 2 && DriftDirector.ActiveQuest?.Plan.State == "active" && DriftDirector.ActiveQuest != q, $"the journey didn't go on with a new leg ({j.Legs.Count} legs, log {string.Join(" | ", j.Log)})");
                    // the way home failing ends it, with a word for next time
                    while (d.Journey == j && j.Current.Role != "H")
                    {
                        var lq = DriftDirector.ActiveQuest;
                        if (lq == null)
                        {
                            break;
                        }
                        QuestRuntime.Fail(lq, "test");
                        DriftDirector.Tick();
                    }
                    if (d.Journey == j)
                    {
                        QuestRuntime.Fail(DriftDirector.ActiveQuest, "the leader is gone");
                        DriftDirector.Tick();
                    }
                    Expect(d.Journey == null && d.ActiveQuestId == 0 && d.PendingDebrief != null, "a failed way home didn't end the journey with a word for later");
                }
                finally
                {
                    W.Drift = saved;
                    foreach (var q in W.AllQuests.ToList().Where(q => q?.Plan?.Seed != null && q.Plan.Seed.StartsWith("journey "))) W.AllQuests.Remove(q);
                    (Me.Location, Me.District, Me.Block, Me.Room) = where;
                    foreach (var o in Me.Inventory.ToList()) if (!invBefore.Contains(o)) Me.Inventory.Remove(o);
                }
            });

            Test("journeys: asking for work gives the charge; LIGHTREALM_JOURNEYS=0 brings the old board back", () =>
            {
                var saved = W.Drift;
                string env = Environment.GetEnvironmentVariable("LIGHTREALM_JOURNEYS");
                try
                {
                    var pair = JourneyFactions().FirstOrDefault(x => Journeys.Charge(x.D) != null);
                    Need(pair.D != null, "no faction could give a journey");
                    W.Drift = pair.D;
                    Environment.SetEnvironmentVariable("LIGHTREALM_JOURNEYS", null);
                    DriftDirector.OpenBoard(Me);
                    Expect(pair.D.Board.Count == 1 && pair.D.Board[0].Kind == "journey" && DriftScreen.Mode == "job", $"not the charge: {string.Join(", ", pair.D.Board.Select(b => b.Kind))} (mode {DriftScreen.Mode})");
                    DriftScreen.Close();
                    pair.D.Board.Clear();
                    Environment.SetEnvironmentVariable("LIGHTREALM_JOURNEYS", "0");
                    DriftDirector.OpenBoard(Me);
                    Expect(pair.D.Board.All(b => b.Kind != "journey") && DriftScreen.Mode == "board", $"the old board didn't come back: {string.Join(", ", pair.D.Board.Select(b => b.Kind))}");
                }
                finally { Environment.SetEnvironmentVariable("LIGHTREALM_JOURNEYS", env); W.Drift = saved; DriftScreen.Close(); }
            });

            Test("journeys: joining a faction from Chronicle - only at its core, yes gives a joined membership and work, leave ends it; refusals", () =>
            {
                var saved = W.Drift; string mode = W.GameMode;
                var loc = Me.Location;
                var party = W.GamePlayerAssociation.ActiveParty.Architects.Where(a => a != null && a.IsAlive).ToList();
                Faction f = null; EntityList<Architect> listed = null; Architect host = null; (Location, District, Block, Room) hostWas = default;
                try
                {
                    W.Drift = null; W.GameMode = "chronicle";
                    foreach (var (ff, _) in JourneyFactions())
                    {
                        host = FactionLife.Members(ff).Where(m => m != null && m.IsAlive && m.UnconsciousCycles <= 0 && !m.Bound && !party.Contains(m) && ff.Organized && FactionLife.FactionOf(m) == ff).OrderBy(m => m.ID).FirstOrDefault();
                        if (host != null && FactionJoin.Refusal(ff, host, party) == null)
                        {
                            f = ff;
                            break;
                        }
                    }
                    Need(f != null, "no organized faction would take this party");
                    bool wasPast = DriftSetup.Past.Contains(f.ID);

                    Expect(FactionJoin.AskHere(Me) == null || FactionLife.FactionOf(FactionJoin.AskHere(Me)) != f, "offered away from the core");
                    FactionJoin.Talked(Me, host, FactionJoin.Join);
                    Expect(W.Drift == null || !FactionJoin.AtCore(Me, f), "joined away from the core");
                    W.Drift = null;

                    // stand at the core
                    Me.Location = FactionLife.Core(f);
                    hostWas = (host.Location, host.District, host.Block, host.Room);
                    host.Location = Me.Location; host.District = Me.District; host.Block = Me.Block; host.Room = Me.Room;
                    var list = Me.Room?.Architects ?? Me.Block?.Architects;
                    if (list != null && !list.Contains(host))
                    {
                        list.Add(host);
                        listed = list;
                    }
                    var who = FactionJoin.AskHere(Me);
                    Expect(who != null && FactionLife.FactionOf(who) == f, $"nobody of {f.Name} to ask at its core (at core {FactionJoin.AtCore(Me, f)}, room {Me.Room?.ID}, block {Me.Block?.ID})");

                    int was = host.GetOpinion(Me);
                    host.ChangeOpinion(Me, -50 - was, "test");
                    Expect(FactionJoin.Refusal(f, host, party) == "drift.join.no.dislike", "took in someone they hate");
                    host.ChangeOpinion(Me, was - host.GetOpinion(Me), "test");

                    FactionJoin.Talked(Me, who ?? host, FactionJoin.Join);
                    Expect(W.Drift != null && W.Drift.Joined && W.Drift.FactionId == f.ID, "not a joined membership after yes");
                    Expect(FactionJoin.AskHere(Me) == null, "still offered after joining");
                    Expect(DriftDirector.WorkGiverHere(Me) != null || W.Drift?.Giver != null, "no one to give work");
                    Expect(FactionJoin.LeaveHere(Me) != null, "can't leave at the core");

                    var d = W.Drift;
                    d.Joined = false;   // a Drift game: no leaving
                    FactionJoin.Talked(Me, FactionJoin.LeaveHere(Me) ?? DriftDirector.WorkGiverHere(Me) ?? host, FactionJoin.Leave);
                    Expect(W.Drift == d, "left a Drift game's faction");
                    d.Joined = true;
                    FactionJoin.Talked(Me, FactionJoin.LeaveHere(Me) ?? host, FactionJoin.Leave);
                    Expect(W.Drift == null, "still a member after leaving");
                    Expect(FactionJoin.AskHere(Me) != null, "can't ask again after leaving");
                    if (!wasPast)
                    {
                        DriftSetup.Past.Remove(f.ID);
                    }
                }
                finally
                {
                    listed?.Remove(host);
                    if (host != null && hostWas.Item1 != null)
                    {
                        (host.Location, host.District, host.Block, host.Room) = hostWas;
                    }
                    Me.Location = loc;
                    W.Drift = saved; W.GameMode = mode; DriftScreen.Close();
                }
            });

            Test("journeys: rewards - gear comes off the beaten one with its story, a soul, a named potion", () =>
            {
                var foe = TempPerson(Me.Location, 3);
                var sword = new Object(null, "dagger", new EntityList<Material>() { W.Vitalium }, null) { IsWeapon = true };
                foe.MainHeldObject = sword;
                int levels = Me.SpendableLevels;
                var d = new DriftState { Journey = new Journey() };
                var leg = new Leg { PlaceId = Me.Location.ID }.Set("target", foe);
                try
                {
                    Journeys.Reward(d, Me, leg, "gear");
                    Expect(Me.Inventory.Contains(sword) && foe.MainHeldObject == null, "the dagger didn't change hands");
                    Expect(sword.Provenance?.LastOrDefault()?.Contains(foe.Name) == true, "the dagger doesn't remember where it came from: " + sword.Provenance?.LastOrDefault());
                    Expect(d.Journey.Proudest != null && d.Journey.Proudest.Contains(foe.Name.Split(' ')[0]), "the debrief won't name it");
                    Journeys.Reward(d, Me, leg, "soul");
                    Expect(Me.SpendableLevels == levels + 1, "no soul");
                    Journeys.Reward(d, Me, leg, "potion:potion of shadows");
                    Expect(Me.Inventory.Any(o => o.Type == "potion of shadows"), "no potion of shadows");
                    Expect(leg.Rewards.Count == 3, string.Join(",", leg.Rewards));
                }
                finally
                {
                    Me.SpendableLevels = levels;
                    Me.Inventory.Remove(sword);
                    foreach (var p in Me.Inventory.Where(o => o.Type == "potion of shadows").ToList()) Me.Inventory.Remove(p);
                    Bury(foe);
                }
            });
        }
    }
}
