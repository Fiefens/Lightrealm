using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    // ascendant recruiting (LIGHTREALM_UT_ONLY=ascrecruit)
    public static partial class UnitTests
    {
        static void AscendantRecruitTests()
        {
            Test("ascrecruit: who could sign on (info)", () =>
            {
                var towns = W.AllLocations.Where(l => l != null && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0).ToList();
                int named = 0, alive = 0, free = 0, groupless = 0, unplaced = 0, townsWithFree = 0;
                var groups = new Dictionary<string, int>();
                foreach (var l in towns)
                {
                    bool any = false;
                    foreach (var d in l.Districts)
                    {
                        unplaced += d.UnplacedPopulation;
                        foreach (var a in d.DistrictArchitects)
                        {
                            named++;
                            if (!a.IsAlive || a.Bound || a.IsCalamity)
                            {
                                continue;
                            }
                            alive++;
                            if (a.Group == null)
                            {
                                groupless++;
                                any = true;
                                free++;
                            }
                            else
                            {
                                string k = a.Group.GetType().Name;
                                groups[k] = groups.TryGetValue(k, out int n) ? n + 1 : 1;
                            }
                        }
                    }
                    if (any)
                    {
                        townsWithFree++;
                    }
                }
                Record("ascrecruit: pool (info)", "INFO", $"{towns.Count} towns; named {named}, alive+free-to-move {alive}, no group {groupless}; towns with someone free {townsWithFree}; unplaced {unplaced}; in groups by type: {string.Join(", ", groups.Select(k => k.Key + " " + k.Value))}");
            });

            Test("ascrecruit: a player squad recruits most of the time, from named folk or the town's ordinary people", () =>
            {
                var party = W.GamePlayerAssociation?.ActiveParty;
                Need(party != null, "no player party");
                var town = W.AllLocations.Where(l => l != null && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 1 && l.Districts.Sum(d => d.UnplacedPopulation) > 30 && l != Me.Location)
                            .OrderBy(l => l.ID).FirstOrDefault();
                Need(town != null, "no town with ordinary folk");
                var before = party.Architects.ToList();
                var assocBefore = W.GamePlayerAssociation.Associates.ToList();
                var got = new List<Architect>();
                int tries = 12, commoners = 0;
                try
                {
                    for (int i = 0; i < tries; i++)
                    {
                        // always the last district (the old code only looked there, and gave up if it was empty)
                        var d = town.Districts[town.Districts.Count - 1];
                        int unplaced = town.Districts.Sum(x => x.UnplacedPopulation);
                        WorldActionInitiator.InitiateAction(W, "recruitment", party, new EntityList<Entity> { town, d }, true);
                        if (town.Districts.Sum(x => x.UnplacedPopulation) < unplaced)
                        {
                            commoners++;
                        }
                        if (WorldActionInitiator.LastRecruit != null)
                        {
                            got.Add(WorldActionInitiator.LastRecruit);
                        }
                    }
                    Record("ascrecruit: outcome (info)", "INFO", $"{got.Count} of {tries} recruited in {town.Name} ({commoners} ordinary folk stepped up), odds {WorldActionInitiator.LastRecruitOdds}: {string.Join(", ", got.Select(a => a.Name))}");
                    Expect(got.Count >= tries / 3, $"only {got.Count} of {tries} recruitment missions found anyone");
                    Expect(got.Distinct().Count() == got.Count, "the same person was recruited twice");
                    Expect(got.All(a => party.Architects.Contains(a) && W.GamePlayerAssociation.Associates.Contains(a)), "a recruit isn't in the squad and the association");
                }
                finally
                {
                    party.Architects.Clear(); party.Architects.AddRange(before);
                    W.GamePlayerAssociation.Associates.Clear(); W.GamePlayerAssociation.Associates.AddRange(assocBefore);
                    foreach (var a in got) if (a.Group == party) a.Group = null;
                }
            });
        }
    }
}
