using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void CompanionTests()
        {
            // runs a test with a clean companion memory on Me, put back after
            void Clean(Action body)
            {
                var saved = Me.SentCompanionMessages.ToList();
                int fight = CompanionDirector.TestFight;
                var inv = Me.Inventory.ToList();
                var main = Me.MainHeldObject; var off = Me.OffHeldObject;
                int souls = Me.SpendableLevels, mode = Companion.Mode;
                try { Companion.Mode = 2; Me.SentCompanionMessages.Clear(); CompanionDirector.TestClearFirsts(); body(); }
                finally
                {
                    Me.SentCompanionMessages.Clear(); Me.SentCompanionMessages.AddRange(saved);
                    CompanionDirector.TestFight = fight; CompanionDirector.TestClearFirsts();
                    Me.Inventory.Clear(); foreach (var o in inv) Me.Inventory.Add(o);
                    Me.MainHeldObject = main; Me.OffHeldObject = off; Me.SpendableLevels = souls; Companion.Mode = mode;
                }
            }

            Test("companion: every companion.* line is in English.xlsx, none mentions the calamity", () =>
            {
                var rows = LocXlsx.Read(System.IO.Path.Combine(Loc.LangDir, "English.xlsx")).Where(r => r.Id.StartsWith("companion.")).ToList();
                Expect(rows.Count >= 65, $"{rows.Count} companion rows");   // (65: the 15 idea rows went with the Idea system, 12-05)
                foreach (var r in rows)
                    foreach (var bad in new[] { "calamity", "a keep", "the keep", "grievance", "gang", "beat the game" })
                        Expect(!r.Text.ToLower().Contains(bad), $"{r.Id} mentions '{bad}': {r.Text}");
            });

            Test("companion: directions and distances read right", () =>
            {
                Expect(CompanionDirector.Dir(0, -1) == "north" && CompanionDirector.Dir(1, -1) == "north-east" && CompanionDirector.Dir(-2, 0) == "west" && CompanionDirector.Dir(1, 3) == "south", "compass words");
                Expect(Loc.T("companion.where.blocks", ("n", 1), ("dir", "east")) == "1 block east", Loc.T("companion.where.blocks", ("n", 1), ("dir", "east")));
                Expect(Loc.T("companion.where.blocks", ("n", 3), ("dir", "east")) == "3 blocks east", "plural");
            });

            Test("companion: market weapon nudges escalate once each, then stop (no weapon, nothing affordable)", () => Clean(() =>
            {
                Me.MainHeldObject = null; Me.OffHeldObject = null;
                foreach (var o in Me.Inventory.Where(o => o.IsWeapon).ToList()) Me.Inventory.Remove(o);
                var said = new List<string>();
                for (int i = 0; i < 6; i++) { var (r, s) = CompanionDirector.Pick(Me, "market", 999); if (s != null) said.Add(r.Id + "=" + (s.Id ?? "pulse")); }
                Expect(said.Count > 0 && said[0] == "market.weapon=companion.market.weapon.1", (Loc.En("companion_director.first") + " ") + string.Join(", ", said));
                Expect(said.Contains("market.weapon=companion.market.weapon.2b"), "nothing affordable outside a market: " + string.Join(", ", said));
                Expect(said.Count == said.Distinct().Count(), "said twice: " + string.Join(", ", said));
                Expect(!said.Any(x => x.StartsWith("market.weapon=pulse")), "pulsed after 'nothing fits your purse' stopped the rule");
                // not stuck long enough: nothing
                Me.SentCompanionMessages.Clear();
                var (r0, s0) = CompanionDirector.Pick(Me, "market", 1);
                Expect(s0 == null || r0.Id != "market.weapon", "spoke before 2 s");
            }));

            Test("companion: a weapon in the bag gets 'hold it', then the menu pulses; holding it silences it", () => Clean(() =>
            {
                var w = new Object(null, "dagger", new EntityList<Material> { W.Metals[0] }, null);
                Me.MainHeldObject = null; Me.OffHeldObject = null; Me.Inventory.Add(w);
                int cc = Me.CombatCycles; Me.CombatCycles = 0;
                string lt = Me.Location.Type;
                try
                {
                    Me.Location.Type = "village";   // a safe place: no nagging yet (only from keeps and camps up)
                    var (r0, _) = CompanionDirector.Pick(Me, "outside", 999);
                    Expect(r0?.Id != "market.wield", $"nagged in a safe place ({Threat.Assess(Me.Location)})");
                    Me.SentCompanionMessages.Clear();
                    Me.Location.Type = "keep";
                    var (r1, s1) = CompanionDirector.Pick(Me, "outside", 999);
                    Expect(r1?.Id == "market.wield" && s1.Id == "companion.market.wield", $"got {r1?.Id} {s1?.Id}");
                    Expect(Loc.T(s1.Id, s1.Slots).Contains(w.Type), "doesn't name the weapon: " + Loc.T(s1.Id, s1.Slots));
                    var (r2, s2) = CompanionDirector.Pick(Me, "outside", 999);
                    Expect(r2?.Id == "market.wield" && s2.Pulse == "menu", $"second step {r2?.Id} {s2?.Pulse}");
                    Me.SentCompanionMessages.Clear();
                    Me.Inventory.Remove(w); Me.MainHeldObject = w;
                    var (r3, _) = CompanionDirector.Pick(Me, "outside", 999);
                    Expect(r3?.Id != "market.wield", "still nagging while holding it");
                }
                finally { Me.CombatCycles = cc; Me.Location.Type = lt; }
            }));

            Test("companion: fight help is two different wordings in the first fights, then silent", () => Clean(() =>
            {
                var said = new List<string>();
                for (int f = 1; f <= 5; f++)
                {
                    CompanionDirector.TestFight = f; CompanionDirector.TestStruck = false;
                    for (int k = 0; k < 3; k++)
                    {
                        var (r, s) = CompanionDirector.Pick(Me, "reaction", 999);
                        if (s != null)
                        {
                            said.Add($"{f}:{s.Id}");
                        }
                    }
                }
                Expect(said.Count == 2, "reaction lines: " + string.Join(", ", said));
                Expect(said[0].StartsWith("1:companion.fight.react.1") && said[1].StartsWith("2:companion.fight.react.2"), string.Join(", ", said));
            }));

            Test("companion: striking from too far gets 'approach', once a fight, two wordings, then never", () => Clean(() =>
            {
                string color = Me.CompanionColor;
                if (Me.CompanionColor == "nocomp")
                {
                    Me.CompanionColor = Game1.FlamingSphereNames.Keys.First(k => k != "nocomp");
                }
                try
                {
                    var said = new List<string>();
                    for (int f = 1; f <= 4; f++)
                    {
                        CompanionDirector.TestFight = f;
                        for (int k = 0; k < 3; k++)
                        {
                            int before = Me.SentCompanionMessages.Count(m => m.StartsWith("r:fight.approach:") && !m.Contains("fight" + f) && m.Length < 22);
                            CompanionDirector.TooFar(Me);
                        }
                        said.AddRange(Me.SentCompanionMessages.Where(m => m == "r:fight.approach:0" || m == "r:fight.approach:1").Where(m => !said.Contains(m)));
                    }
                    Expect(said.SequenceEqual(new[] { "r:fight.approach:0", "r:fight.approach:1" }), string.Join(", ", said));
                    Expect(Me.SentCompanionMessages.Contains("r:fight.approach:fight1") && Me.SentCompanionMessages.Contains("r:fight.approach:fight2") && !Me.SentCompanionMessages.Contains("r:fight.approach:fight3"), "fired in a third fight: " + string.Join(", ", Me.SentCompanionMessages.Where(m => m.Contains("approach"))));
                }
                finally { Me.CompanionColor = color; Companion.Clear(); }
            }));

            Test("companion: hurt out of a fight gets 'rest', then the orb pulses; healthy, it's quiet", () => Clean(() =>
            {
                decimal e = Me.Energy; int cc = Me.CombatCycles; double pain = Me.Pain;
                try
                {
                    Me.CombatCycles = 0; Me.Pain = 0; Me.Energy = Me.MaxEnergy;
                    var (r0, _) = CompanionDirector.Pick(Me, "town", 999);
                    Expect(r0?.Id != "rest", "nagged to rest at full energy");
                    Me.Energy = Me.MaxEnergy * 0.3m;
                    var said = new List<string>();
                    for (int k = 0; k < 6; k++) { var (r, sy) = CompanionDirector.Pick(Me, "town", 999); if (r?.Id == "rest") said.Add(sy.Id ?? "pulse:" + sy.Pulse); }
                    Expect(said.SequenceEqual(new[] { "companion.rest", "pulse:orb" }), string.Join(", ", said));
                }
                finally { Me.Energy = e; Me.CombatCycles = cc; Me.Pain = pain; }
            }));

            Test("companion: 'On' says what opens up (a soul, a potion) and stays quiet on the rest", () => Clean(() =>
            {
                Companion.Mode = 1;
                CompanionDirector.TestObserve(Me);
                Me.SpendableLevels += 1;
                var shirt = new Object(null, "shortsleeve shirt", new EntityList<Material> { W.Cloths[0] }, null);
                shirt.Imbuements.Clear();
                Me.Inventory.Add(shirt);
                CompanionDirector.TestObserve(Me);
                Expect(CompanionDirector.TestPendingFirsts.SequenceEqual(new[] { "companion.first.soul" }), string.Join(", ", CompanionDirector.TestPendingFirsts));
                Expect(!CompanionDirector.Rules.Where(r => r.GuideOnly).Any(r => { var (pr, _) = CompanionDirector.Pick(Me, r.Contexts[0], 999); return pr == r; }), "a guide-only notice spoke");
                Companion.Mode = 2;
            }));

            Test("companion: exposure is taught until it's fixed twice while it mattered; once could be luck", () => Clean(() =>
            {
                var part = Me.BodyParts[0]; int was = part.Exposure; int cc = Me.CombatCycles;
                var all = Me.BodyParts.Select(p => (p, p.Exposure)).ToList();
                string Picked() { var (r, y) = CompanionDirector.Pick(Me, "fight", 0, 0); return r?.Id; }
                try
                {
                    Me.CombatCycles = 100;
                    foreach (var (p, _) in all) p.Exposure = 0;
                    CompanionDirector.Acted(Me, "reposition");
                    Expect(!CompanionDirector.KnowsStance(Me) && !Me.SentCompanionMessages.Any(m => m.StartsWith("fix#")), "covering up with nothing open counted");
                    part.Exposure = 80;
                    Expect(Picked() != "fight.exposed", "taught before a strike was thrown");
                    CompanionDirector.Struck(Me); CompanionDirector.Struck(Me);
                    Expect(Picked() == "fight.exposed", "two strikes with an open part, and it said " + Picked());
                    CompanionDirector.Acted(Me, "reposition");
                    Expect(!CompanionDirector.KnowsStance(Me), "one fix counted as learned");
                    CompanionDirector.Struck(Me); CompanionDirector.Struck(Me);
                    CompanionDirector.Acted(Me, "retract");
                    Expect(CompanionDirector.KnowsStance(Me), "two fixes and it still isn't learned");
                    CompanionDirector.Struck(Me); CompanionDirector.Struck(Me);
                    Expect(Picked() is not ("fight.exposed" or "fight.forgot"), "nagged after it was learned: " + Picked());
                    for (int i = 0; i < 4; i++) CompanionDirector.Struck(Me);
                    Expect(Picked() == "fight.forgot", "six strikes uncovered and it said " + Picked());
                }
                finally { foreach (var (p, e) in all) p.Exposure = e; Me.CombatCycles = cc; CompanionDirector.Clear(); }
            }));

            Test("companion: lines last three times as long, and what's critical goes first", () => Clean(() =>
            {
                Companion.Clear();
                Companion.Queue(Me, "test.a", "one"); Companion.Queue(Me, "test.b", "two"); Companion.Queue(Me, "test.c", "three", critical: true); Companion.Queue(Me, "test.d", "four", critical: true);
                Expect(Companion.TestQueueIds.SequenceEqual(new[] { "test.c", "test.d", "test.a", "test.b" }), string.Join(", ", Companion.TestQueueIds));
                Expect(Companion.TestReadTime("a short one") >= 27, $"a line stays {Companion.TestReadTime("a short one")} s");
                Companion.Clear();
            }));

            Test("companion: picking up something written is a first, said once", () => Clean(() =>
            {
                CompanionDirector.TestObserve(Me);
                var book = new Object(null, "book", new EntityList<Material> { W.Cloths[0] }, null);
                book.Imbuements.Clear();
                Me.Inventory.Add(book);
                CompanionDirector.TestObserve(Me);
                Expect(CompanionDirector.TestPendingFirsts.Contains("companion.first.readable"), string.Join(", ", CompanionDirector.TestPendingFirsts));
            }));

            Test("companion: the game runs the companion's clocks at real speed; the settings label follows the mode", () =>
            {
                Expect(CompanionDirector.Speed == 1, $"speed {CompanionDirector.Speed} outside a test run");
                int m = Companion.Mode;
                try
                {
                    Companion.Mode = 1; Expect(Game1.CompanionTipsButton.DisplayText == "Companion: On", Game1.CompanionTipsButton.DisplayText);
                    Companion.Mode = 0; Expect(Game1.CompanionTipsButton.DisplayText == "Companion: Off", Game1.CompanionTipsButton.DisplayText);
                }
                finally { Companion.Mode = m; }
            });

            Test("companion: firsts come once - a soul, a potion, clothing", () => Clean(() =>
            {
                CompanionDirector.TestObserve(Me);
                Me.SpendableLevels += 1;
                var potion = Potion.Make(W, "potion of might");
                var shirt = new Object(null, "shortsleeve shirt", new EntityList<Material> { W.Cloths[0] }, null);
                shirt.Imbuements.Clear(); potion.Imbuements.Clear();   // (a random roll can imbue them: then they're "imbued" firsts)
                Me.Inventory.Add(potion); Me.Inventory.Add(shirt);
                CompanionDirector.TestObserve(Me);
                var firsts = CompanionDirector.TestPendingFirsts;
                Expect(firsts.Count > 0, "no firsts at all");
                Expect(firsts.Contains("companion.first.soul") && firsts.Contains("companion.first.potion") && firsts.Contains("companion.first.clothing"), string.Join(", ", firsts));
                CompanionDirector.TestClearFirsts();
                Me.SpendableLevels += 1;
                var potion2 = Potion.Make(W, "potion of vigor"); Me.Inventory.Add(potion2);
                CompanionDirector.TestObserve(Me);
                Expect(CompanionDirector.TestPendingFirsts.Count == 0, "said again: " + string.Join(", ", CompanionDirector.TestPendingFirsts));
            }));

            Test("companion: old tips are routed - the old Guide notes and replaced tips say nothing", () => Clean(() =>
            {
                int before = Game1.CompanionMessages.Count;
                string color = Me.CompanionColor;
                if (Me.CompanionColor == "nocomp")
                {
                    Me.CompanionColor = Game1.FlamingSphereNames.Keys.First();
                }
                try
                {
                    Me.CompanionMessage("combatlens", "");
                    Expect(!Me.SentCompanionMessages.Contains("n:combatlens") && Game1.CompanionMessages.Count == before, "an old Guide note still did something");
                    Me.CompanionMessage("shopping", ""); Me.CompanionMessage("askaround", ""); Me.CompanionMessage("pylondefense", "");
                    Expect(!Me.SentCompanionMessages.Contains("shopping") && !Me.SentCompanionMessages.Contains("pylondefense"), "a replaced tip was still sent");
                    Me.CompanionMessage("fire", "");
                    Expect(Me.SentCompanionMessages.Contains("fire"), "a kept danger tip wasn't sent");
                }
                finally { Me.CompanionColor = color; Companion.Clear(); }
            }));
        }
    }
}
