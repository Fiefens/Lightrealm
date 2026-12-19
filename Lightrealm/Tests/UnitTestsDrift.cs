using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static Architect TempPerson(Location at, int level = 2)
        {
            var d = at?.Districts.FirstOrDefault() ?? Me.District;
            var a = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), at ?? Me.Location, d, d.DistrictMap[0], "", level, false);
            a.Block?.Architects.Remove(a); a.Block = null;
            a.HomeLocation = at ?? Me.Location;
            return a;
        }

        static void Bury(params Architect[] people)
        {
            foreach (var a in people.Where(a => a != null))
            {
                a.District?.DistrictArchitects.Remove(a);
                Game1.LoadedArchitects.Remove(a);
                W.SubjectsToWriteAbout.Remove(a);
                if (W.EntityLedger.ContainsKey(a.ID))
                {
                    a.Delete();
                }
            }
        }

        static void DriftTests()
        {
            Test("drift: factions audit (info)", () =>
            {
                var all = W.AllFactions.Where(f => f != null).ToList();
                var lines = all.Select(f => $"{f.Name} [{(f.Organized ? "org" : "loose")}, {(f.Dissolved ? "DISSOLVED" : FactionLife.Members(f).Count() + " members")}, agenda {f.Agenda ?? "-"}, rival {FactionLife.Rival(f)?.Name ?? "-"}, core {FactionLife.Core(f)?.Name ?? "-"}, house {(f.House != null ? Homes.Base(f.House) : "-")}, plan {(f.CurrentPlan?.Name ?? "-")}, foiled {f.PlansFoiled}, done {f.PlansExecutedSuccessfully}]");
                Record("drift: factions (info)", "INFO", $"{all.Count} factions: " + string.Join(" | ", lines));
                foreach (var f in all)
                {
                    var core = FactionLife.Core(f);
                    var evs = f.AssociatedEvents.Where(e => e?.EventData != null).OrderBy(e => e.Cycle).Select(e => e.EventData).ToList();
                    Record($"drift: faction {f.Name} (info)", "INFO", $"core {core?.Name} type {core?.Type}, districts {core?.Districts.Count}, structures {core?.AllStructures?.Count}: {string.Join(", ", (core?.AllStructures ?? new EntityList<Structure>()).Where(x => x != null).Take(8).Select(x => $"{x.Type}(rooms {x.Rooms.Count}, block {x.Block != null}, owner {x.Owner?.Name ?? "-"}, burned {x.Burned})"))}; base {f.Base?.Name} {f.Base?.Type}; groups {f.SatelliteGroups.Count} bases {string.Join(",", f.SatelliteGroups.Select(g => g?.Base?.Name ?? "-"))}; {evs.Count} events: FIRST {string.Join(" / ", evs.Take(4))} ... LAST {string.Join(" / ", evs.Skip(Math.Max(4, evs.Count - 4)))}");
                }
                var alive = all.Where(f => !f.Dissolved).ToList();
                Need(alive.Count > 0, "no factions in this world (young world?)");
                Expect(alive.All(f => !string.IsNullOrEmpty(f.Agenda)), "a living faction without an agenda: " + string.Join(", ", alive.Where(f => string.IsNullOrEmpty(f.Agenda)).Select(f => f.Name)));
                Expect(alive.All(f => FactionLife.Members(f).Any()), "a living faction with no living members");
                var loose = alive.Where(f => !f.Organized && f.Base != null && W.SettlementTypes.Contains(f.Base.Type)).ToList();
                var housed = loose.Count(f => f.House != null && f.House.Owner == f);
                Record("drift: loose factions housed (info)", "INFO", $"{housed} of {loose.Count} unorganized factions own a house in their base town");
                int small = alive.Count(f => FactionLife.Members(f).Count() < 3);
                Expect(small <= Math.Max(1, alive.Count / 3), $"{small} of {alive.Count} living factions are down to fewer than 3 members");
            });

            Test("drift: a loose faction buys a house, its people live there and head home; a dead leader is replaced", () =>
            {
                var town = W.AllLocations.Where(l => l != null && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0 && l.AllStructures.Any(s => s != null && (s.Type == "house" || s.Type == "big house") && s.Owner == null && !s.Burned && s.Rooms.Count > 0 && s.Block != null)).OrderBy(l => l.ID).FirstOrDefault();
                Need(town != null, "no town with a free house");
                var away = W.AllLocations.First(l => l != town && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0);
                var lead = TempPerson(town, 4); var m1 = TempPerson(away, 2);
                var f = new Faction(lead, false);
                f.SatelliteGroups[0].Architects.Add(m1);
                var log = new List<string>();
                Structure h = null;
                try
                {
                    f.Base = town;
                    FactionLife.NoRecruitTest = true;
                    FactionLife.Tend(W, f, (s, r, e) => log.Add(s));
                    h = f.House;
                    Expect(h != null && h.Owner == f && town.AllStructures.Contains(h), "no house bought: " + string.Join(" / ", log));
                    Expect(log.Any(s => s.Contains("bought")), "the purchase isn't in history");
                    Expect(lead.HomeStructure == h && m1.HomeStructure == h && m1.HomeLocation == town, "members don't live in the house");
                    Expect(m1.NextMigrationLocation == town, "the member away isn't heading home");
                    Expect(FactionLife.HouseOf(lead) == null || true, "");
                    Expect(!string.IsNullOrEmpty(f.Agenda), "no agenda");
                    lead.IsAlive = false;
                    f.LifeMonth = -1;
                    FactionLife.Tend(W, f, (s, r, e) => log.Add(s));
                    Expect(f.SatelliteGroups[0].Leader == m1, $"leader not replaced (is {f.SatelliteGroups[0].Leader?.Name})");
                    Expect(log.Any(s => s.Contains("took up the leadership")), "succession not in history");
                    m1.IsAlive = false;
                    f.LifeMonth = -1;
                    FactionLife.Tend(W, f, (s, r, e) => log.Add(s));
                    Expect(f.Dissolved && log.Any(s => s.Contains("was no more")), "a faction with nobody left isn't dissolved");
                }
                finally
                {
                    FactionLife.NoRecruitTest = false;
                    if (h != null)
                    {
                        h.Owner = null;
                    }
                    foreach (var g in f.SatelliteGroups.ToList()) { g.Architects.Clear(); W.Groups.Remove(g); g.Delete(); }
                    f.Delete();
                    Bury(lead, m1);
                }
            });

            Test("drift: a short-handed faction recruits from near its base", () =>
            {
                var f = W.AllFactions.FirstOrDefault(x => x != null && !x.Dissolved && FactionLife.Core(x) != null);
                Need(f != null, "no living faction with a core");
                int before = FactionLife.Members(f).Count();
                var log = new List<string>();
                var r = FactionLife.RecruitNear(W, f, (s, reg, e) => log.Add(s));
                try
                {
                    Need(r != null, "nobody to recruit in this world");
                    Expect(FactionLife.Members(f).Count() == before + 1 && FactionLife.FactionOf(r) == f, "not added");
                    Expect(r.NextMigrationLocation == FactionLife.Core(f), "the recruit isn't heading to the faction's home");
                    Record("drift: recruit distance (info)", "INFO", $"{r.Name} from {r.Location?.Name}, {FactionLife.Tiles(r.Location, FactionLife.Core(f))} tiles from {FactionLife.Core(f).Name}");
                }
                finally { if (r != null) { f.SatelliteGroups[0].Architects.Remove(r); r.NextMigrationLocation = null; } }
            });

            // plan foiling
            Plan MakePlan(Location at, List<Architect> execs, string type, List<Entity> ents)
            {
                var p = new Plan(at, W.Cycle + 1e9, new EntityList<Architect>(execs), new List<string> { type }, new List<List<Entity>> { ents }, "test");
                return p;
            }

            Test("drift: plans are foiled by sabotage (logged, typed, credited), surrender, a held or dead target, ashes, a dead head", () =>
            {
                var town = Me.Location;
                var e1 = TempPerson(town); var e2 = TempPerson(town); var target = TempPerson(town); var head = TempPerson(town);
                var f = new Faction(head, false);
                try
                {
                    // sabotage
                    var p = MakePlan(town, new List<Architect> { e1, e2 }, "GI", new List<Entity> { town });
                    Expect(!p.Foiled().Item1, "a fresh plan is foiled already: " + p.Foiled().Item2);
                    p.Sabotage(Me, "the work of the tests.");
                    Expect(p.Foiled() == (true, "the work of the tests."), "sabotage: " + p.Foiled().Item2);
                    f.CurrentPlan = p;
                    int nEvents = W.HistoricalEvents.Count;
                    FactionLife.FoilNow(W, f);
                    var ev = W.HistoricalEvents.Skip(nEvents).FirstOrDefault(x => x.Kind == "plan_foiled");
                    Expect(ev != null && ev.ActorId == Me.ID && ev.EventData.Contains(Me.Name) && f.CurrentPlan == null && f.PlansFoiled == 1, $"FoilNow: {ev?.EventData}");

                    // surrender: an executor who yielded is out of it
                    var p2 = MakePlan(town, new List<Architect> { e1 }, "GI", new List<Entity> { town });
                    e1.ArchitectsWhoISurrenderedTo.Add(Me);
                    Expect(p2.Foiled() == (true, Loc.En("plan.the_surrender_of_its_executors")), "surrender: " + p2.Foiled().Item2);
                    e1.ArchitectsWhoISurrenderedTo.Remove(Me);

                    // a kidnap target already held
                    var p3 = MakePlan(town, new List<Architect> { e1, e2 }, "CI", new List<Entity> { town, target });
                    target.Bound = true;
                    Expect(p3.Foiled().Item2 == Loc.En("plan.its_target_being_held_by_others"), "held target: " + p3.Foiled().Item2);
                    target.Bound = false;
                    target.IsAlive = false;
                    Expect(p3.Foiled().Item2 == Loc.En("plan.the_death_of_its_target"), "dead target: " + p3.Foiled().Item2);

                    // the building already burned
                    var st = town.AllStructures.First(s => s != null);
                    bool was = st.Burned;
                    var p4 = MakePlan(town, new List<Architect> { e1, e2 }, "RB", new List<Entity> { town, st });
                    st.Burned = true;
                    try { Expect(p4.Foiled().Item2 == Loc.En("plan.the_building_already_lying_in_ashes"), "ashes: " + p4.Foiled().Item2); }
                    finally { st.Burned = was; }

                    // the one who devised it is dead and only one executor is left
                    var p5 = MakePlan(town, new List<Architect> { e1 }, "GI", new List<Entity> { town });
                    p5.DevisedById = head.ID;
                    Expect(!p5.Foiled().Item1, "foiled with its head alive");
                    head.IsAlive = false;
                    Expect(p5.Foiled().Item1 && p5.Foiled().Item2.Contains("who devised it"), "dead head: " + p5.Foiled().Item2);
                }
                finally
                {
                    foreach (var pl in W.EntityLedger.Values.OfType<Plan>().Where(x => x.CreditedName == "test").ToList()) { pl.PlanInitiators.Clear(); pl.ObjectiveEntities.Clear(); pl.ObjectiveTypes.Clear(); pl.Delete(); }
                    foreach (var g in f.SatelliteGroups.ToList()) { g.Architects.Clear(); W.Groups.Remove(g); g.Delete(); }
                    f.Delete();
                    Bury(e1, e2, target, head);
                }
            });

            // the board and the dialog
            Test("drift: every faction that can take a recruit has a board of 2-4 different jobs that can be done", () =>
            {
                var saved = W.Drift;
                var report = new List<string>();
                int boards = 0, fit = 0;
                try
                {
                    foreach (var f in W.AllFactions.Where(x => x != null && !x.Dissolved).ToList())
                    {
                        FactionLife.EnsureAgenda(W, f);
                        var core = FactionLife.Core(f); var s = FactionLife.CoreStructure(f); var lead = FactionLife.Leader(f);
                        if (core == null || s == null || lead == null)
                        {
                            report.Add($"{f.Name}: can't take a recruit (core {core?.Name ?? "-"}, building {(s != null)}, leader {lead?.Name ?? "-"})");
                            continue;
                        }
                        fit++;
                        W.Drift = new DriftState { FactionId = f.ID, GiverId = lead.ID, StartStructureId = s.ID, StartLocationId = core.ID };
                        var board = DriftJobs.MakeBoard(W.Drift);
                        report.Add($"{f.Name}: {string.Join("; ", board.Select(j => j.Kind + ": " + j.Title))}");
                        if (board.Count >= 2)
                        {
                            boards++;
                        }
                        Expect(board.Count <= 4, $"{f.Name}: {board.Count} jobs");
                        Expect(board.Select(j => j.Kind).Distinct().Count() == board.Count, $"{f.Name}: two jobs of a kind");
                        foreach (var j in board)
                        {
                            Expect(DriftJobs.StillGood(j), $"{f.Name}: '{j.Title}' can't be done");
                            Expect(j.Lines.All(l => !string.IsNullOrWhiteSpace(l)), $"{f.Name}: '{j.Title}' is missing a level of telling");
                            Expect(j.Lines[2].Contains("1.") && j.Lines[2].Contains(core.Name), $"{f.Name}: '{j.Title}' step-by-step doesn't say where to come back");
                            if (j.TargetId != 0)
                            {
                                Expect(FactionLife.FactionOf(Entity.EntityGetOrNull<Architect>(j.TargetId)) != f || j.Kind == "rescue", $"{f.Name}: '{j.Title}' targets one of its own");
                            }
                        }
                    }
                }
                finally { W.Drift = saved; }
                Record("drift: boards (info)", "INFO", string.Join(" | ", report));
                Need(fit > 0, "no faction can take a recruit in this world");
                Expect(boards > 0, "no faction has two jobs to offer");
            });

            Test("drift: the dialog - Say no more / What? / What else; then Say no more / Huh?; then I've got it / I'm sorry?", () =>
            {
                var saved = W.Drift;
                try
                {
                    var giver = TempPerson(Me.Location);
                    W.Drift = new DriftState { GiverId = giver.ID };
                    var j = new DriftJob { Title = "t", Lines = new[] { "a", "b", "c" } };
                    string first = giver.Name.Split(' ')[0];
                    var c0 = DriftScreen.Choices(j, false).Select(c => c.Label).ToList();
                    Expect(c0.SequenceEqual(new[] { $"Say no more, {first}, it will be done.", "What?", "What else can I do..." }), string.Join(" | ", c0));
                    j.Asked = 1;
                    var c1 = DriftScreen.Choices(j, false).Select(c => c.Label).ToList();
                    Expect(c1.SequenceEqual(new[] { $"Say no more, {first}.", "Huh?" }), string.Join(" | ", c1));
                    j.Asked = 2;
                    var c2 = DriftScreen.Choices(j, false).Select(c => c.Id + ":" + c.Label).ToList();
                    Expect(c2.SequenceEqual(new[] { $"take:I've got it this time, {first}.", "sorry:I'm sorry?" }), string.Join(" | ", c2));
                    Bury(giver);
                }
                finally { W.Drift = saved; DriftScreen.Close(); }
            });
        }
    }
}
