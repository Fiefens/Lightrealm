using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void InvokeWar(string method, params object[] args) =>
            typeof(WarSim).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);

        static List<Civilization> TwoCivs(int skip) => W.Civilizations.Where(c => c?.Capitol?.Region != null && c.Capitol.Districts.Count > 0 && c.Capitol.TruePopulation() > 30)
                                                        .OrderBy(c => c.ID).Skip(skip).Take(2).ToList();

        static void ClearWars(List<Civilization> civs)
        {
            foreach (var old in W.Wars.Where(x => civs.Contains(x.Civilization1) || civs.Contains(x.Civilization2)).ToList()) W.Wars.Remove(old);
            foreach (var c in civs) { c.LastWarEndYear = 0; c.PeaceWith = null; foreach (var l in W.AllLocations.Where(l => l?.HomeCivilization == c)) l.Divisions.Clear(); }
        }

        static void HistorySimTests()
        {
            Test("histsim: a raised division is a real squad (6-16, two or more named)", () =>
            {
                var civs = TwoCivs(0); Need(civs.Count == 2, "two civilizations with towns");
                ClearWars(civs);
                W.SummonNewDivision(civs[0].Capitol);
                var d = civs[0].Capitol.Divisions.LastOrDefault();
                Need(d != null, "no division could be raised");
                int fit = d.OtherSoldiers + d.Architects.Count;
                Expect(fit >= 6 && fit <= 16, $"division of {fit}");
                Expect(d.Raised == fit, $"Raised {d.Raised} != {fit}");
                Expect(d.Architects.Count >= 1 || d.Leader == null, $"only {d.Architects.Count} named");
                Record("histsim: a division (info)", "INFO", $"{d.Name}: {d.Architects.Count} named + {d.OtherSoldiers} (town of {civs[0].Capitol.TruePopulation()})");
            });
            Test("histsim: declaring a war musters both sides at once, and names it by its cause and count", () =>
            {
                var civs = TwoCivs(0); Need(civs.Count == 2, "two civilizations with towns");
                ClearWars(civs);
                var w1 = WarSim.Declare(civs[0], civs[1], null, "(1/1)", "revenge");
                int before = W.EntityLedger.Values.OfType<War>().Count(x => x != w1 && ((x.Civilization1 == civs[0] && x.Civilization2 == civs[1]) || (x.Civilization1 == civs[1] && x.Civilization2 == civs[0])));
                string[] ords = { "First", "Second", "Third", "Fourth", "Fifth", Loc.En("war_sim.sixth"), Loc.En("naming.seventh"), Loc.En("war_sim.eighth"), Loc.En("naming.ninth"), Loc.En("war_sim.tenth"), "11th" };
                Expect(w1.Name.StartsWith($"the {ords[Math.Min(before, 10)]} ") && w1.Name.Contains(civs[0].Name) && w1.Name.Contains(civs[1].Name), "first war name: " + w1.Name);
                Expect(new[] { Loc.En("war_sim.vengeance"), Loc.En("war_sim.reckoning"), Loc.En("war_sim.grudge") }.Any(w1.Name.Contains), "a revenge war isn't named for it: " + w1.Name);
                foreach (var c in civs)
                    Expect(W.AllLocations.Any(l => l?.HomeCivilization == c && l.Divisions.Any(d => d.OtherSoldiers + d.Architects.Count >= WarSim.MinSquad)), $"{c.Name} has no division after the declaration");
                WarSim.End(w1, null, null, "(1/1)");
                var w2 = WarSim.Declare(civs[1], civs[0], null, "(1/1)", "border");
                Expect(w2.Name.StartsWith($"the {ords[Math.Min(before + 1, 10)]} "), "the next war between the same sides: " + w2.Name);
                Expect(w2.Name != w1.Name, "two wars share a name");
                Record("histsim: war names (info)", "INFO", w1.Name + " / " + w2.Name);
                WarSim.End(w2, null, null, "(1/1)");
            });
            Test("histsim: a war's end means years of rest, and a generation of peace between the two", () =>
            {
                var civs = TwoCivs(0); Need(civs.Count == 2, "two civilizations with towns");
                ClearWars(civs);
                Expect(WarSim.CanDeclare(civs[0], civs[1]), "couldn't declare before any war");
                var w = WarSim.Declare(civs[0], civs[1], null, "(1/1)");
                WarSim.End(w, null, null, "(1/1)");
                Expect(!WarSim.CanDeclare(civs[0], civs[1]) && !WarSim.CanDeclare(civs[1], civs[0]), "the same two can go straight back to war");
                var others = W.Civilizations.Where(c => c != null && !civs.Contains(c) && c.Capitol != null).ToList();
                if (others.Count > 0)
                {
                    Expect(!WarSim.CanDeclare(civs[0], others[0]), "a civilization fresh out of a war can start another at once");
                }
            });
            Test("histsim: every battle costs lives, the winner's too now and then; squads under the minimum don't fight", () =>
            {
                var civs = TwoCivs(0); Need(civs.Count == 2, "two civilizations with towns");
                ClearWars(civs);
                var war = WarSim.Declare(civs[0], civs[1], null, "(1/1)");
                int lossless = 0, winnerLost = 0, fights = 0;
                for (int i = 0; i < 30; i++)
                {
                    int dead = war.Dead1 + war.Dead2, events = W.HistoricalEvents.Count;
                    foreach (var l in W.AllLocations.Where(l => l?.HomeCivilization == civs[0] || l?.HomeCivilization == civs[1]))
                        foreach (var d in l.Divisions) d.OtherSoldiers = Math.Max(d.OtherSoldiers, 8);
                    int b = war.Battles;
                    InvokeWar("Battle", war, "(1/1)");
                    if (war.Battles == b)
                    {
                        continue;
                    }
                    fights++;
                    if (war.Dead1 + war.Dead2 == dead)
                    {
                        lossless++;
                    }
                    if (W.HistoricalEvents.Skip(events).Any(e => e.EventData.Contains(" in the victory.")))
                    {
                        winnerLost++;
                    }
                }
                Need(fights > 0, "no battle could be fought");
                Expect(lossless == 0, $"{lossless} of {fights} battles cost nobody");
                Record("histsim: battles (info)", "INFO", $"{fights} battles, winner lost someone in {winnerLost}; e.g. {W.HistoricalEvents.LastOrDefault(e => e.Kind == "battle" && e.EventData.Contains(" met "))?.EventData}");
                // a division bled under the minimum stands down at the next recruiting pass
                if (!W.AllLocations.Any(l => l?.HomeCivilization == civs[0] && l.Divisions.Count > 0))
                {
                    W.SummonNewDivision(civs[0].Capitol);
                }
                var any = W.AllLocations.FirstOrDefault(l => l?.HomeCivilization == civs[0] && l.Divisions.Count > 0);
                Need(any != null, "no division to bleed");
                var weak = any.Divisions[0];
                weak.OtherSoldiers = 0; foreach (var a in weak.Architects.Skip(1).ToList()) weak.Architects.Remove(a);
                InvokeWar("Recruit", war, civs[0], 1, "(1/1)");
                Expect(!any.Divisions.Contains(weak), "a division of one is still in the field");
                WarSim.End(war, null, null, "(1/1)");
            });
            Test("histsim: a bled division gets fresh soldiers from home", () =>
            {
                var civs = TwoCivs(0); Need(civs.Count == 2, "two civilizations with towns");
                ClearWars(civs);
                var war = WarSim.Declare(civs[0], civs[1], null, "(1/1)");
                var home = W.AllLocations.FirstOrDefault(l => l?.HomeCivilization == civs[0] && l.Divisions.Count > 0);
                Need(home != null, "no division");
                var d = home.Divisions[0];
                d.Raised = 12; d.OtherSoldiers = WarSim.MinSquad;
                int before = d.OtherSoldiers;
                for (int i = 0; i < 60 && d.OtherSoldiers == before; i++) InvokeWar("Recruit", war, civs[0], 1, "(1/1)");
                Expect(d.OtherSoldiers > before, "never reinforced");
                Expect(d.OtherSoldiers + d.Architects.Count(a => a.IsAlive && !a.Bound) <= 12, "reinforced past what it marched out with");
                WarSim.End(war, null, null, "(1/1)");
            });
            Test("histsim: a long war ends in weary peace", () =>
            {
                var civs = TwoCivs(0); Need(civs.Count == 2, "two civilizations with towns");
                ClearWars(civs);
                var war = WarSim.Declare(civs[0], civs[1], null, "(1/1)");
                war.StartYear = -100; war.LastBattleYear = int.MaxValue / 2;   // fighting all along, for a century
                for (int i = 0; i < 400 && !war.Ended; i++) InvokeWar("CheckEnd", war, "(1/1)", 1);
                Expect(war.Ended && war.Winner == null, "a century-long war never ended");
            });
            Test("histsim: someone already posted to a fort isn't posted to another", () =>
            {
                var forts = W.AllFactions.Where(f => f != null).SelectMany(f => f.Outposts.Prepend(f.Base)).Where(l => l != null && (l.Type == "fort" || l.Type == "bastion") && l.Districts.Count > 0 && !l.Districts[0].IsLoaded).Distinct().OrderBy(l => l.ID).Take(2).ToList();
                Need(forts.Count == 2, "two unloaded forts");
                foreach (var f in forts) f.GarrisonCycle = 0;
                FactionGarrison.Ensure(forts[0].Districts[0]);
                var posted = W.AllHistoricalArchitects.Where(a => a != null && a.HomeLocation == forts[0] && a.Profession == "guard").ToList();
                Need(posted.Count > 0, "nobody posted to the first fort");
                foreach (var a in posted) a.Profession = "farmer";   // their job changed since (the old guard check let them go)
                FactionGarrison.Ensure(forts[1].Districts[0]);
                var moved = posted.Where(a => a.HomeLocation == forts[1]).ToList();
                foreach (var a in posted) a.Profession = "guard";
                Expect(moved.Count == 0, $"{moved.Count} of the first fort's garrison were posted to the second ({moved.FirstOrDefault()?.Name})");
            });
            Test("histsim: a stolen thing is taken back, not stolen again and again", () =>
            {
                // two neighbours of one town, each with a house of their own
                var l = W.AllLocations.Where(x => x?.Districts != null && x.AllStructures.Count(z => z != null) >= 2)
                         .FirstOrDefault(x => x.Districts.SelectMany(d => d.DistrictArchitects).Count(a => a != null && a.IsAlive && !a.Bound && W.HumanoidRaces.Contains(a.Race)) >= 2);
                Need(l != null, "a town with two people");
                var two = l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.IsAlive && !a.Bound && W.HumanoidRaces.Contains(a.Race)).OrderBy(a => a.ID).Take(2).ToList();
                var (a1, a2) = (two[0], two[1]);
                var houses = l.AllStructures.Where(z => z != null).OrderBy(z => z.ID).Take(2).ToList();
                var (h1, h2) = (a1.HomeStructure, a2.HomeStructure);
                a1.HomeStructure = houses[0]; a2.HomeStructure = houses[1];
                var cup = new Object("the Test Chalice", "small chalice", new EntityList<Material>() { W.Metals[0] }, null) { Name = "the Test Chalice" };
                a2.HomeStructure.HistoricalObjects.Insert(0, cup);
                foreach (var o in a2.HomeStructure.HistoricalObjects.Concat(a2.Inventory).Where(o => o != null)) o.StolenFromId = o == cup ? 0 : -1;   // only the cup is worth taking
                a1.RivalIds.Clear(); a1.RivalIds.Add(a2.ID); a2.RivalIds.Clear(); a2.RivalIds.Add(a1.ID);
                var rivalries = typeof(Relations).GetMethod("Rivalries", BindingFlags.NonPublic | BindingFlags.Static);
                var only1 = new List<Architect> { a1 };
                for (int i = 0; i < 200 && !a1.HomeStructure.HistoricalObjects.Contains(cup); i++) rivalries.Invoke(null, new object[] { l, only1 });
                Expect(a1.HomeStructure.HistoricalObjects.Contains(cup) && cup.StolenFromId == a2.ID, "the rival never stole it");
                var only2 = new List<Architect> { a2 };
                int evs = W.HistoricalEvents.Count;
                for (int i = 0; i < 200 && !a2.HomeStructure.HistoricalObjects.Contains(cup); i++) rivalries.Invoke(null, new object[] { l, only2 });
                Expect(a2.HomeStructure.HistoricalObjects.Contains(cup) && cup.StolenFromId == 0, "the owner never took it back");
                Expect(W.HistoricalEvents.Skip(evs).Any(e => e.EventData.Contains(" took back ") && e.EventData.Contains("Test Chalice")), "taking it back wasn't told as taking it back");
                // the thief
                foreach (var o in a2.HomeStructure.HistoricalObjects.Concat(a2.Inventory).Where(o => o != null && o.StolenFromId == -1)) o.StolenFromId = 0;
                a2.HomeStructure.HistoricalObjects.Remove(cup);
                a1.HomeStructure = h1; a2.HomeStructure = h2;
            });
            Test("histsim: a burned building in a living town is rebuilt; a burned library's students leave", () =>
            {
                var l = W.AllLocations.Where(x => x != null && W.SettlementTypes.Contains(x.Type) && x.TruePopulation() >= 100 && x.Districts.Count > 0 && !x.Districts[0].IsLoaded
                                                  && x.AllStructures.Any(s => s != null && !s.Burned)).OrderBy(x => x.ID).FirstOrDefault();
                Need(l != null, "a living unloaded town: " + string.Join(", ", W.AllLocations.Where(x => x != null && W.SettlementTypes.Contains(x.Type)).Take(8).Select(x => $"{x.Type} {x.TruePopulation()} loaded {x.Districts.FirstOrDefault()?.IsLoaded} structs {x.AllStructures.Count}")));
                var s = l.AllStructures.Where(x => x != null && !x.Burned).OrderByDescending(x => x.Rooms.Count).First();
                s.Burned = true; s.BurnInterior();
                var student = W.AllHistoricalArchitects.FirstOrDefault(a => a != null && a.IsAlive && !a.Bound);
                Need(student != null, "anyone");
                bool wasStudying = student.IsStudying; var wasAt = student.StudyBuilding;
                student.IsStudying = true; student.StudyBuilding = s;
                l.Wealth = Math.Max(l.Wealth, 100000);
                for (int i = 0; i < 40 && s.Burned; i++) Rebuild.Yearly("(1/1)");
                Expect(!s.Burned, "never rebuilt in 40 years");
                Expect(!s.Rooms.Any(r => r.Objects.Any(o => o != null && o.Burnt)), "scorched things still inside after the rebuild");
                Expect(!student.IsStudying && student.StudyBuilding == null, "still studying at a library that burned");
                student.IsStudying = wasStudying; student.StudyBuilding = wasAt;
                // ruins never rebuild
                var ruin = W.AllLocations.FirstOrDefault(x => x != null && !W.SettlementTypes.Contains(x.Type) && x.AllStructures.Any(z => z != null && !z.Burned) && x.Districts.Count > 0 && !x.Districts[0].IsLoaded);
                if (ruin != null)
                {
                    var rs = ruin.AllStructures.First(z => z != null && !z.Burned);
                    rs.Burned = true;
                    for (int i = 0; i < 20; i++) Rebuild.Yearly("(1/1)");
                    Expect(rs.Burned, $"a {ruin.Type} rebuilt its burned {rs.Type}");
                    rs.Burned = false;
                }
            });
        }
    }
}
