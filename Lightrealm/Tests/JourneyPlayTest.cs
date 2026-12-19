using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public static partial class QuestPlayTest
    {
        static IEnumerable<string> JourneyLoop(DriftState d)
        {
            int waysPlayed = 0;
            var waysSeen = new List<string>();
            // the real templates are being rewritten
            if (Environment.GetEnvironmentVariable("LIGHTREALM_JOURNEY_FIXTURES") != "0")
            {
                StoryTemplates.Fixtures = true;
            }
            for (int n = 1; n <= Want; n++)
            {
                var giver = d.Giver;
                Log("");
                Log($"JOURNEY {n} (journeys done {d.JourneysDone}, legs planned {Journeys.LegsFor(d.JourneysDone)}, max {Journeys.TilesFor(d.JourneysDone)} tiles a leg{(Journeys.IsGentle(d.JourneysDone) ? ", gentle" : "")})");
                if (giver == null || !giver.IsAlive)
                {
                    Check(false, "the leader is gone");
                    yield break;
                }
                foreach (var s in Travel(giver.Location, giver.District)) yield return s;
                if (!GoTo(giver))
                {
                    Check(false, $"{giver.Name} is there");
                    yield break;
                }
                Run("ask_for_work", giver);
                yield return "asking the leader for work";
                var job = d.Board.FirstOrDefault();
                Check(job != null && job.Kind == "journey" && d.Board.Count == 1, $"the leader gives a journey's charge (board: {string.Join("; ", d.Board.Select(j => j.Kind + ": " + j.Title))})");
                Check(DriftScreen.Mode == "job", $"the charge opens straight away (mode {DriftScreen.Mode})");
                if (job?.Journey == null)
                {
                    Log("  board diagnostics: " + DriftJobs.Why(d));
                    // which openers bind near home, at the journey's reach and wider (why there was no charge)
                    var jj = new Journey { Number = d.JourneysDone, LegsPlanned = Journeys.LegsFor(d.JourneysDone) };
                    foreach (int tiles in new[] { Journeys.TilesFor(jj.Number), 99 })
                    {
                        var cx = StoryCtx.For(d, jj, d.Core, tiles);
                        Log($"  openers at {tiles} tiles: " + string.Join(", ", StoryTemplates.All.Where(t => t.Roles.Contains("O")).Select(t => $"{t.Id} {(StoryTemplates.Eligible(cx, "O").Contains(t) ? (t.Bind(cx, "O") != null ? "binds" : "no bind") : "not eligible")}")));
                    }
                    {   // why the people near home aren't free for a story
                        var cx = StoryCtx.For(d, jj, d.Core, Journeys.TilesFor(jj.Number));
                        var why = new Dictionary<string, int>();
                        var places = cx.PlacesNear().ToList();
                        foreach (var a in places.SelectMany(l => l.Districts.SelectMany(x => x.DistrictArchitects)).Where(a => a != null).Distinct())
                        {
                            string r = !a.IsAlive ? "dead" : a.Bound ? "bound" : a.IsCalamity ? "calamity" : a.Transient ? "transient" : cx.MemberIds.Contains(a.ID) ? "ours"
                                     : d.RecentPeople?.Contains(a.ID) == true ? "recent" : !Quests.QuestGen.Free(a) ? "in a quest" : !Quests.QuestLocate.Reachable(a) ? "unreachable"
                                     : !cx.Near(Quests.QuestLocate.WhereIs(a)) ? "not near (or home/visited)" : "open";
                            why[r] = why.GetValueOrDefault(r) + 1;
                        }
                        Log($"  people near home ({places.Count} places): " + string.Join(", ", why.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
                        Log("  places: " + string.Join(", ", places.Take(14).Select(l => $"{l.Name} ({l.Type}, {FactionLife.Tiles(d.Core, l)}t, {l.Districts.Sum(x => x.DistrictArchitects.Count)} people)")));
                    }
                    Log($"  recent templates:{string.Join(",", d.RecentTemplates ?? new List<string>())}; recent people: {d.RecentPeople?.Count ?? 0}");
                    yield break;
                }
                var j = job.Journey;
                Log($"  charge: {job.Title} ({j.LegsPlanned} stops planned)");
                Log($"    vague: {job.Lines[0]}");
                DriftScreen.Choose("more"); Log($"    What?: {job.Lines[1]}");
                DriftScreen.Choose("more"); Log($"    Huh?: {job.Lines[2]}");
                int doneBefore = d.JourneysDone, trustBefore = d.Trust, fragsBefore = Me.Inventory.Count(o => o.Type == "fragment");
                DriftScreen.Choose("take");
                Check(d.Journey == j && DriftDirector.ActiveQuest?.Plan.State == "active" && DriftScreen.Mode == "none", "taken: the first leg is a quest, the screen closes");
                Location last = d.Core;
                int legGuard = 0;
                while (d.Journey == j && legGuard++ < 8)
                {
                    var q = DriftDirector.ActiveQuest;
                    if (q == null || q.Plan.State != "active")
                    {
                        foreach (var s in Pass(() => DriftDirector.ActiveQuest?.Plan.State == "active" || d.Journey != j, 6)) yield return s;
                        continue;
                    }
                    var leg = j.Current;
                    var place = Entity.EntityGetOrNull<Location>(leg.PlaceId);
                    int tiles = FactionLife.Tiles(last, place);
                    Log($"  LEG {j.Legs.Count} [{leg.Role}] {leg.TemplateId} (twist {leg.TwistId ?? "-"}): {leg.Title} - {place?.Name}, {tiles} tiles from the last");
                    if (leg.Role != "H" && leg.Role != "R")
                    {
                        Check(tiles <= Journeys.TilesFor(j.Number) + 6, $"leg {j.Legs.Count} is near the last ({tiles} tiles)");
                        Check(j.Legs.Take(j.Legs.Count - 1).All(l => l.PlaceId != leg.PlaceId || l.Role == "H"), "the leg doesn't send you back to a place this journey used");
                        Check(leg.Steps.All(s => !string.IsNullOrEmpty(s.Journal)) && leg.Lines.All(l => !string.IsNullOrWhiteSpace(l)), "the leg is told (journal lines, three tellings)");
                    }
                    for (int i = 0; i < q.Plan.Steps.Count; i++)
                        Log($"    plan {i + 1}. {q.Plan.Steps[i].Objective} [{string.Join("/", q.Plan.Steps[i].AllWays().Select(w => w.Way ?? w.Objective))}] {q.Plan.Steps[i].Journal}  obstacles: {string.Join(",", q.Plan.Steps[i].Obstacles.Select(o => o.Module + "x" + o.V("count", "1")))}");
                    if (Journeys.IsGentle(j.Number))
                    {
                        Check(q.Plan.Steps.SelectMany(s => s.Obstacles).All(o => (o.Module is "knowingguards" or "traps" && o.V("count", "1") == "1") || o.Module == "lockeddoor" || (o.Module == "waves" && int.Parse(o.V("count", "3")) <= 2)), "a gentle journey's obstacles are one guard and one trap at most (an adventure's locked door, or waves of two)");
                    }
                    var evBefore = W.HistoricalEvents.Count(e => e.Kind == "drift_journey");
                    foreach (var s in PlayLeg(q, waysPlayed++)) yield return s;
                    if (q.Plan.State == "active")
                    {
                        Log("    (the leg couldn't be played: failing it to see the journey go on)");
                        QuestRuntime.Fail(q, "test moved on");
                    }
                    foreach (var s in Pass(() => DriftDirector.ActiveQuest != q || d.Journey != j, 6)) yield return s;
                    if (leg.Role == "H")
                    {
                        break;
                    }
                    if (leg.Failed)
                    {
                        Log("    leg FAILED, the journey went on");
                        continue;
                    }
                    waysSeen.Add(leg.TemplateId + ":" + leg.WayUsed);
                    Check(leg.WayUsed != null, $"the leg knows how it was done ({leg.WayUsed})");
                    Check(leg.Rewards.Count > 0, $"the leg left a reward ({string.Join(", ", leg.Rewards)})");
                    Check(W.HistoricalEvents.Count(e => e.Kind == "drift_journey") == evBefore + 1, "the leg is in history: " + W.HistoricalEvents.LastOrDefault(e => e.Kind == "drift_journey")?.EventData);
                    Log($"    done by '{leg.WayUsed}', rewards {string.Join(", ", leg.Rewards)}; said: {Recent(4)}");
                    if (leg.Role != "R")
                    {
                        last = place ?? last;
                    }
                }
                Check(d.Journey == null, "the journey ended");
                Check(d.JourneysDone == doneBefore + 1 && d.Trust == trustBefore + 1, $"home: the journey counts ({d.JourneysDone}), hidden trust {d.Trust}");
                int frags = Me.Inventory.Count(o => o.Type == "fragment") - fragsBefore;
                Check(frags > 0, $"the leader paid fragments ({frags})");
                Check(W.HistoricalEvents.Any(e => e.Kind == "drift_journey_home" && e.ActorId == Me.ID), "the homecoming is in history");
                Log($"    debrief: {Recent(4)}");
                Log("  journey log: " + string.Join(" | ", d.Log.Where(l => l.StartsWith($"journey {doneBefore}"))));
            }
            Log("");
            Log("ways played: " + string.Join(", ", waysSeen));

            // i'm sorry? (from the charge, straight away)
            var g = d.Giver;
            if (g != null && g.IsAlive)
            {
                foreach (var s in Travel(g.Location, g.District)) yield return s;
                GoTo(g);
                Run("ask_for_work", g);
                yield return "asking for work again";
                if (DriftScreen.Mode == "job")
                {
                    DriftScreen.Choose("more");
                    DriftScreen.Choose("more");
                    DriftScreen.Choose("sorry");
                    Check(g.Task == "killtarget" && g.TargetArchitect == Me, $"I'm sorry? - {g.Name} attacks (task {g.Task})");
                }
                else
                {
                    Check(false, $"no charge for the I'm sorry? check (mode {DriftScreen.Mode})");
                }
            }
            Log("drift log: " + string.Join(" | ", d.Log));
        }

        static IEnumerable<string> PlayLeg(Quest q, int pick)
        {
            int guard = 0;
            while (q.Plan.State == "active" && guard++ < 8)
            {
                var st = q.Plan.Step; int at = q.Plan.Current;
                var open = st.AllWays().Where(w => w.State is not ("failed" or "hidden")).ToList();
                var ways = open.Where(w => Playable.Contains(w.Objective)).ToList();   // (ways the driver can't play yet are skipped, and logged)
                if (ways.Count == 0)
                {
                    ways = open;
                }
                if (ways.Count < open.Count)
                {
                    Log($"    (not played by this driver: {string.Join(", ", open.Except(ways).Select(w => w.Way ?? w.Objective))})");
                }
                var way = ways[pick % ways.Count];
                Log($"  step {at + 1}: way '{way.Way ?? way.Objective}' ({way.Objective}) - {st.Journal}");
                foreach (var s in DoStep(q, way)) yield return s;
                foreach (var s in Pass(() => q.Plan.Current != at || q.Plan.State != "active")) yield return s;
                if (q.Plan.Current == at && q.Plan.State == "active" && way != st)
                {
                    Log($"    (way '{way.Way}' didn't finish it: the main way)");
                    foreach (var s in DoStep(q, st)) yield return s;
                    foreach (var s in Pass(() => q.Plan.Current != at || q.Plan.State != "active")) yield return s;
                }
                Check(q.Plan.Current != at || q.Plan.State == "done", $"step {at + 1} completed by playing it{(q.Plan.State == "failed" ? " (FAILED: " + st.FailReason + ")" : "")} (way {st.V("way")})");
                if (q.Plan.Current == at && q.Plan.State == "active")
                {
                    yield break;
                }
            }
        }
    }
}
