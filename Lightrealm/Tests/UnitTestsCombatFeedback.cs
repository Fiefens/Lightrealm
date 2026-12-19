using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void CombatFeedbackTests()
        {
            // threat
            Test("threat: the same leader with 1 vs 12 followers gives different tiers", () =>
            {
                double party = Threat.PowerOf(3);
                var one = new List<double> { Threat.PowerOf(3) };
                var many = one.Concat(Enumerable.Repeat(Threat.PowerOf(1), 12)).ToList();
                var t1 = Threat.TierOf(Threat.GroupPower(one) / party); var t12 = Threat.TierOf(Threat.GroupPower(many) / party);
                Expect(t1 < t12 && t12 == ThreatTier.Beyond, $"{t1} vs {t12}");
            });

            Test("threat: an unvisited place shows Unknown; a visit records it", () =>
            {
                var p = W.GamePlayerAssociation.ActiveParty;
                var l = W.AllLocations.FirstOrDefault(x => x != null && !x.Explored && !(p.KnownThreat?.ContainsKey(x.ID) ?? false) && x.Districts.Count > 0);
                Need(l != null, "no unexplored place");
                try
                {
                    Expect(Threat.KnownTier(l) == ThreatTier.Unknown, $"read {Threat.KnownTier(l)}");
                    Threat.Note(l);
                    Expect(Threat.KnownTier(l) != ThreatTier.Unknown && Threat.Known(l).Visited, $"after a visit: {Threat.KnownTier(l)}");
                    Expect(Threat.Reasons(l).Length > 0, "no reasons");
                }
                finally { p.KnownThreat.Remove(l.ID); }
            });

            Test("threat: heard of (explored, not visited) gives a tier from hearsay", () =>
            {
                var p = W.GamePlayerAssociation.ActiveParty;
                var l = W.AllLocations.FirstOrDefault(x => x != null && !x.Explored && !(p.KnownThreat?.ContainsKey(x.ID) ?? false) && x.Districts.Count > 0);
                Need(l != null, "no unexplored place");
                try { l.Explored = true; var n = Threat.Known(l); Expect(n != null && !n.Visited && Threat.KnownTier(l) != ThreatTier.Unknown, "no hearsay tier"); }
                finally { l.Explored = false; }
            });

            Test("threat: never blocks; a warning says risky or deadly by who's in there, once", () =>
            {
                Need(!Multiplayer.Active, "multiplayer");
                var ranked = W.AllLocations.Where(x => x != null && x.Districts.Count > 0).Select(x => (L: x, P: Threat.FightPower(x))).OrderBy(x => x.P).ToList();
                var party = W.GamePlayerAssociation.ActiveParty;
                var lv = party.Architects.ToList().Select(a => (a, a.Level)).ToList();
                try
                {
                    foreach (var (a, _) in lv) a.Level = 1;
                    Threat.Forget();
                    Expect(W.AllLocations.All(Threat.ConfirmEnter), "entering was blocked");
                    Expect(ranked.Any(x => Threat.Warning(x.L) == 0) && ranked.Any(x => Threat.Warning(x.L) == 2), "level 1: every place says the same");
                    var worst = ranked[^1].L;
                    Expect(Threat.Warning(worst) == 2 && Threat.WarningLine(worst) != null, "the strongest place has no warning at level 1");
                    Expect(Threat.ArrivalLines(worst).Count > 0 && Threat.ArrivalLines(worst).Count == 0, "arriving should warn once");
                    foreach (var (a, _) in lv) a.Level = 60;
                    Expect(Threat.Warning(worst) == 0 && Threat.WarningLine(worst) == null, "still warned at level 60");
                }
                finally { foreach (var (a, l) in lv) a.Level = l; Threat.Forget(); }
            });

            Test("INFO threat: the warning ratio by kind of place", () =>
            {
                foreach (int at in new[] { 1, 3, 5, 8 })
                {
                    double me = Threat.PowerOf(at, 0.1, 0.03 * at);
                    string Row(IGrouping<string, Location> g)
                    {
                        var r = g.Select(l => Threat.FightPower(l) / me).OrderBy(v => v).ToList();
                        return $"{g.Key}:{r[r.Count / 2]:0.0}/{r[^1]:0.0}({r.Count(v => v >= 2.5) * 100 / r.Count}%d {r.Count(v => v >= 1.5 && v < 2.5) * 100 / r.Count}%r)";
                    }
                    Record($"threat: ratios at level {at} (median/top, % deadly, % risky)", "INFO", string.Join(" ", W.AllLocations.Where(l => l != null && l.Districts.Count > 0).GroupBy(l => l.Type).OrderBy(g => g.Key).Select(Row)));
                }
            });

            Test("threat: gear and paths raise a fighter's power", () =>
            {
                double bare = Threat.PowerOf(4), geared = Threat.PowerOf(4, 0.2, 0.09);
                Expect(geared > bare * 1.25, $"{bare} vs {geared}");
                Expect(Threat.GearBonus(Me) >= 0 && Threat.GearBonus(Me) <= Threat.WeaponMax + Threat.ArmorMax, Threat.GearBonus(Me).ToString());
            });

            // recap
            void WithNotes(Action body)
            {
                var saved = Me.PlayNotes;
                try { Me.PlayNotes = new PlayNotes(); body(); }
                finally { Me.PlayNotes = saved; }
            }
            FightLog Dead() => new FightLog { Died = true, Over = true, Seconds = 30, MyLevel = 3, KillerId = 1, KillerLevel = 4, KillerName = "a bandit", KillingBlowPart = "torso", KillingBlowPartExposure = 10, ThreatTierAtStart = ThreatTier.Even };

            Test("recap: a pain knock-out with a salve in the bag gives lesson A, salve wording", () => WithNotes(() =>
            {
                var log = Dead(); log.KnockedOutByPain = 1; log.KoCyclesLost = 50; log.PainReliefInReach = 12; log.HighPainSeconds = 15;
                var r = Recap.Build(Me, log, false);
                Expect(r.LessonId?.StartsWith("recap.a.salve") == true, r.LessonId ?? "none");
                Expect(r.What.Contains("a bandit") && r.What.Contains("torso"), r.What);
            }));

            Test("recap: a potion carried into a Deadly place, not drunk, gives lesson B", () => WithNotes(() =>
            {
                var log = Dead(); log.EntryTier = ThreatTier.Deadly; log.ThreatTierAtStart = ThreatTier.Risky; log.PotionsCarriedAtEntry.Add("potion of stoneskin");
                var r = Recap.Build(Me, log, false);
                Expect(r.LessonId?.StartsWith("recap.b") == true && r.Lesson.Contains("potion of stoneskin"), r.LessonId + ": " + r.Lesson);
                log.DrankEarly = true;
                Expect(Recap.Build(Me, log, false).LessonId?.StartsWith("recap.b") != true, "drunk at the door, still blamed");
            }));

            Test("recap: a killing blow on an exposed part gives lesson C", () => WithNotes(() =>
            {
                var log = Dead(); log.KillingBlowPart = "left leg"; log.KillingBlowPartExposure = 85; log.ExposedSeconds = 5;
                var r = Recap.Build(Me, log, false);
                Expect(r.LessonId?.StartsWith("recap.c.blow") == true && r.Lesson.Contains("left leg"), r.LessonId + ": " + r.Lesson);
            }));

            Test("recap: an unused defensive ability is named over an unused damage one", () => WithNotes(() =>
            {
                var log = Dead(); log.Available.Add(Loc.En("fight_log.double_strike")); log.Available.Add("backflip");
                Me.PlayNotes.EverUsed.Add(Loc.En("fight_log.double_strike")); Me.PlayNotes.EverUsed.Add("backflip");
                var r = Recap.Build(Me, log, false);
                Expect(r.LessonId?.StartsWith("recap.d") == true && r.Lesson.Contains("backflip"), r.LessonId + ": " + r.Lesson);
            }));

            Test("recap: an out-of-depth fight (3+ levels) says so, with no blame lesson", () => WithNotes(() =>
            {
                var log = Dead(); log.EnemyLevel = log.MyLevel + 8; log.KillingBlowPartExposure = 90; log.Available.Add("backflip");
                var r = Recap.Build(Me, log, false);
                Expect(r.LessonId?.StartsWith("recap.depth") == true && r.Lesson.Contains((log.MyLevel + 8).ToString()) && r.Second == null, r.LessonId + ": " + r.Lesson + " / " + r.Second);
                var near = Dead(); near.EnemyLevel = near.MyLevel + 1; near.KillerLevel = near.MyLevel + 1;
                Expect(Recap.Build(Me, near, false).LessonId?.StartsWith("recap.depth") != true, "a level+1 fight read as out of depth");
            }));

            Test("recap: a retired lesson isn't shown again; the next-best one is", () => WithNotes(() =>
            {
                var log = Dead(); log.KillingBlowPartExposure = 90; log.Available.Add(Loc.En("fight_log.double_strike")); Me.PlayNotes.EverUsed.Add(Loc.En("fight_log.double_strike"));
                Expect(Recap.Build(Me, log, false).LessonId?.StartsWith("recap.c") == true, "C not first");
                Me.PlayNotes.RecapProgress["C"] = 2;
                var r = Recap.Build(Me, log, false);
                Expect(r.LessonId?.StartsWith("recap.d") == true, r.LessonId ?? "none");
            }));

            Test("recap: the same wording isn't shown twice in a row", () => WithNotes(() =>
            {
                var log = Dead(); log.KillingBlowPartExposure = 90;
                var a = Recap.Build(Me, log, true).LessonId; var b = Recap.Build(Me, log, true).LessonId;
                Expect(a != null && b != null && a != b, a + " / " + b);
            }));

            Test("recap: the live hooks record a fight; the world hash doesn't change", () => WithNotes(() =>
            {
                string before = DeterminismTest.WorldHash(W);
                int cc = Me.CombatCycles;
                var old = FightLog.Of(Me);
                try
                {
                    Me.CombatCycles = 20;
                    FightLog.Tick(Me);
                    var log = FightLog.Of(Me);
                    Expect(log != null && !log.Over, "no log started");
                    FightLog.OnFaltered(Me); FightLog.Command(Me, "use_skill", new List<Entity>());
                    Expect(log.Faltered == 1, "falter not counted");
                    PathSuggest.Add(Me, "FOC", 5, "spells");
                    Me.CombatCycles = 0; FightLog.Tick(Me);
                    Expect(log.Over, "fight not finished");
                    Expect(DeterminismTest.WorldHash(W) == before, "the hash changed");
                }
                finally { Me.CombatCycles = cc; if (old != null) FightLog.Logs[Me.ID] = old; else FightLog.Logs.Remove(Me.ID); }
            }));

            // path suggestions
            void WithBuild(int[] stats, Action body)
            {
                int[] s = { Me.Strength, Me.Dexterity, Me.Agility, Me.Endurance, Me.Focus, Me.Charisma, Me.Creativity };
                int lv = Me.Level;
                var levels = PathScreen.Paths.Select(p => p.Get(Me)).ToArray();
                var saved = Me.PlayNotes; var spells = Me.SpellsKnown.ToList();
                try
                {
                    Me.Strength = stats[0]; Me.Dexterity = stats[1]; Me.Agility = stats[2]; Me.Endurance = stats[3]; Me.Focus = stats[4]; Me.Charisma = stats[5]; Me.Creativity = stats[6];
                    foreach (var p in PathScreen.Paths) p.Set(Me, 0);
                    Me.SpellsKnown.Clear(); Me.Level = 1;
                    Me.PlayNotes = new PlayNotes();
                    body();
                }
                finally
                {
                    Me.Strength = s[0]; Me.Dexterity = s[1]; Me.Agility = s[2]; Me.Endurance = s[3]; Me.Focus = s[4]; Me.Charisma = s[5]; Me.Creativity = s[6];
                    for (int i = 0; i < levels.Length; i++) PathScreen.Paths[i].Set(Me, levels[i]);
                    Me.Level = lv; Me.PlayNotes = saved; Me.SpellsKnown.Clear(); foreach (var e in spells) Me.SpellsKnown.Add(e);
                }
            }
            string Names(List<PathSuggest.Pick> l) => string.Join(",", l.Select(p => p.Path.Name + (p.OffStat ? "*" : "")));
            var even = new[] { 5, 5, 5, 5, 5, 5, 5 };

            Test("pathsuggest: the highest stat's paths come first, whatever you've done", () => WithBuild(new[] { 3, 3, 3, 3, 9, 3, 3 }, () =>
            {
                for (int i = 0; i < 15; i++) PathSuggest.Command(Me, "demand_surrender", new List<Entity>());
                var s = PathSuggest.Best(Me);
                Expect(s.Count >= 3 && s[0].Path.Stat == "FOC" && !s[0].OffStat && s[0].Reason.Contains("9"), Names(s) + " / " + s[0].Reason);
            }));

            Test("pathsuggest: a stat with too few paths is topped up from the next highest", () =>
            {
                string thin = PathSuggest.Stats.FirstOrDefault(st => PathScreen.Paths.Count(p => p.Stat == st) is > 0 and < 3);
                Need(thin != null, "every stat has 3+ paths");
                int k = Array.IndexOf(PathSuggest.Stats, thin), next = (k + 1) % PathSuggest.Stats.Length;
                var build = new[] { 2, 2, 2, 2, 2, 2, 2 }; build[k] = 10; build[next] = 7;
                WithBuild(build, () =>
                {
                    var s = PathSuggest.Best(Me);
                    Expect(s.Count >= 3, Names(s));
                    Expect(s.TakeWhile(p => !p.OffStat).All(p => p.Path.Stat == thin) && s.Where(p => p.OffStat).All(p => p.Path.Stat == PathSuggest.Stats[next]), Names(s));
                });
            });
        }
    }
}
