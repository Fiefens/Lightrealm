using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public static partial class QuestPlayTest
    {
        static bool Drift => Environment.GetEnvironmentVariable("LIGHTREALM_QP_DRIFT") == "1" || JourneyPlay;
        static bool JourneyPlay => Environment.GetEnvironmentVariable("LIGHTREALM_QP_JOURNEY") == "1";
        static int _driftJobsBefore;

        static IEnumerable<string> DriftScript()
        {
            yield return "drift: into the world";
            var d = W.Drift;
            Check(d != null, "a Drift began from the mode screen (D, then the first role)");
            if (d == null)
            {
                Log("  problem: " + DriftSetup.Problem);
                yield break;
            }
            var f = d.Faction; var giver = d.Giver; var start = Entity.EntityGetOrNull<Structure>(d.StartStructureId);
            Log($"DRIFT: {Me.Name} joins {f.Name} ({(f.Organized ? "organized" : "loose")}, agenda {f.Agenda}, rival {FactionLife.Rival(f)?.Name ?? "-"}), core {d.Core?.Name}, start {start?.Called()}, giver {giver?.Name}, role {d.Role}");
            foreach (var l in DriftSetup.Synopsis(W, f, Me, d)) Log("  synopsis: " + l);
            var me = Me;
            Architect.TestEveryCycle = a => { if (a == me && a.IsAlive) { a.Energy = Math.Max(a.Energy, a.MaxEnergy); a.Bleeding = 0; a.Pain = 0; } };

            // the start
            Check(Me.Location == d.Core && Me.Room != null && Me.Room == start?.Rooms.FirstOrDefault(), $"you wake in room 1 of {start?.Called()} (in {Me.Location?.Name}, room {Me.Room?.Structure?.Called()})");
            // only the recruit's own kit: a bandage, a vial and (where the region has fiber) a salve
            Check(Me.Inventory.All(o => o.Type is "salve" or "bandage" or "vial") && Me.Inventory.Count(o => o.Type is "bandage" or "vial") == 2,
                  $"only the kit in your bag ({string.Join(", ", Me.Inventory.Select(o => o.Type))})");
            Check(Me.Clothing.All(c => c.IsPlainClothing && c.Materials.All(m => m.Type == "cloth")), "only plain cloth clothes on you: " + string.Join(", ", Me.Clothing.Select(c => c.Type)));
            var gear = Me.Room?.Objects.ToList() ?? new List<Object>();
            Check(gear.Any(o => o.IsWeapon) || Me.SpellsKnown.Count > 0, $"your gear is on the floor: {string.Join(", ", gear.Select(o => o.Type))}");
            Check(giver != null && Game1.LoadedArchitects.Contains(giver) && giver.Room == Me.Room, $"{giver?.Name} waits in the room ({giver?.Room?.Structure?.Called()})");
            foreach (var s in Pass(() => false, 6)) yield return s;
            var hostile = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && DriftDirector.IsMember(a) && (a.TargetArchitect == Me || a.GetOpinion(Me) <= -200)).ToList();
            Check(hostile.Count == 0, "nobody of the faction turns on the new recruit: " + string.Join(", ", hostile.Select(a => a.Name)));
            var homeMates = Game1.LoadedArchitects.Count(a => a != null && a.IsAlive && DriftDirector.IsMember(a) && a.Room?.Structure == start);
            Log($"  ({homeMates} of the faction in {start?.Called()} when it loaded)");
            foreach (var o in gear.Where(o => !o.Fixture && o.IsWeapon || o.IsWearable).ToList())
            {
                Run("pick_up_item", o);
                yield return "picking up gear";
            }
            Check(Me.Inventory.Any() || Me.MainHeldObject != null, $"gear picked up ({Me.Inventory.Count} in the bag)");
            var weapon = Me.Inventory.FirstOrDefault(o => o.IsWeapon);
            if (weapon != null && Me.MainHeldObject == null)
            {
                Me.Inventory.Remove(weapon);
                Me.MainHeldObject = weapon;
                Log($"  (wielding {weapon.Type} - a shortcut for the equip screen)");
            }

            // journeys
            if (JourneyPlay)
            {
                foreach (var s in JourneyLoop(d)) yield return s;
                yield break;
            }
            Environment.SetEnvironmentVariable("LIGHTREALM_JOURNEYS", "0");
            for (int n = 1; n <= Want; n++)
            {
                giver = d.Giver;
                Log("");
                Log($"DRIFT JOB {n} (done so far {d.JobsDone}, radius {d.Radius}{(d.Gentle ? ", gentle" : "")})");
                if (giver == null || !giver.IsAlive)
                {
                    Check(false, "the giver is gone");
                    yield break;
                }
                foreach (var s in Travel(giver.Location, giver.District)) yield return s;
                if (!GoTo(giver))
                {
                    Check(false, $"{giver.Name} is there");
                    yield break;
                }
                Run("ask_for_work", giver);
                yield return "asking the giver for work";
                Check(DriftScreen.Mode == "board", $"talking to {giver.Name} opens the board (mode {DriftScreen.Mode})");
                Check(d.Board.Count >= 2 && d.Board.Count <= 4, $"2-4 jobs on the board: {string.Join("; ", d.Board.Select(j => j.Kind + ": " + j.Title))}");
                if (d.Board.Count < 2)
                {
                    Log("  board diagnostics: " + DriftJobs.Why(d));
                }
                if (d.Board.Count == 0)
                {
                    yield break;
                }
                string[] can = { "grudge", "outlaw", "foil", "rescue", "reclaim", "scout", "raze", "recruit", "message" };
                var job = d.Board.OrderBy(j => Array.IndexOf(can, j.Kind) < 0 ? 99 : Array.IndexOf(can, j.Kind)).ThenBy(j => j.Kind == (n % 2 == 0 ? "foil" : "") ? 0 : 1).First();
                var first = job.Steps.First();
                var place = QuestModules.Objective(first.Objective).Place(StepCtx.For(null, first));
                DriftScreen.Pick(job);
                Check(place == null || P.CurrentlyMarkedRegions.Contains(place.Region), $"picking it marks the map ({place?.Name})");
                Log($"  picked {job.Kind}: {job.Title} - {FactionLife.Tiles(d.Core, place)} tiles from home");
                Log($"    vague: {job.Lines[0]}");
                DriftScreen.Choose("more");
                Log($"    What?: {job.Lines[1]}");
                DriftScreen.Choose("more");
                Log($"    Huh?: {job.Lines[2]}");
                Check(job.Asked == 2 && DriftScreen.Choices(job, false).Any(c => c.Id == "sorry"), "Huh? leaves I've got it / I'm sorry?");
                int before = W.AllQuests.Count;
                DriftScreen.Choose("take");
                var q = DriftDirector.ActiveQuest;
                Check(q != null && q.Plan.State == "active" && DriftScreen.Mode == "none", "I've got it this time: the job is a quest, the screen closes");
                if (q == null)
                {
                    yield break;
                }
                for (int i = 0; i < q.Plan.Steps.Count; i++) Log($"  plan {i + 1}. {q.Plan.Steps[i].Objective} {q.Plan.Steps[i].Journal}  obstacles: {string.Join(",", q.Plan.Steps[i].Obstacles.Select(o => o.Module + "x" + o.V("count", "1")))}");
                if (d.Gentle)
                {
                    Check(q.Plan.Steps.SelectMany(s => s.Obstacles).All(o => o.Module is "knowingguards" or "traps" && o.V("count", "1") == "1"), "a gentle job's obstacles are one guard or one trap at most");
                }
                _driftJobsBefore = d.JobsDone;
                foreach (var s in Steps(q)) yield return s;
                if (q.Plan.State == "active")
                {
                    QuestRuntime.Fail(q, "test moved on");
                }
                foreach (var s in Pass(() => d.ActiveQuestId == 0, 6)) yield return s;
            }

            // i'm sorry?
            giver = d.Giver;
            if (giver != null && giver.IsAlive)
            {
                foreach (var s in Travel(giver.Location, giver.District)) yield return s;
                GoTo(giver);
                Run("ask_for_work", giver);
                yield return "asking the giver for work again";
                if (DriftScreen.Mode == "board" && d.Board.Count > 0)
                {
                    DriftScreen.Pick(d.Board[0]); DriftScreen.Choose("more"); DriftScreen.Choose("more"); DriftScreen.Choose("sorry");
                    Check(giver.Task == "killtarget" && giver.TargetArchitect == Me, $"I'm sorry? - {giver.Name} attacks (task {giver.Task})");
                }
                else
                {
                    Check(false, "no board for the I'm sorry? check");
                }
            }
            Log("");
            Log("drift log: " + string.Join(" | ", d.Log));
        }

        static IEnumerable<string> DriftJobFinished(Quest q)
        {
            var d = W.Drift;
            Check(d != null && d.JobsDone == _driftJobsBefore + 1 && d.ActiveQuestId == 0, $"the job counts as done ({d?.JobsDone})");
            var ev = W.HistoricalEvents.LastOrDefault(e => e.Kind == "drift_job");
            Check(ev != null && ev.ActorId == Me.ID, "it's in history: " + ev?.EventData);
            Check(!W.AllQuests.Contains(q), "the quest let go");
            Log("    said: " + Recent(4));
            yield break;
        }
    }
}
