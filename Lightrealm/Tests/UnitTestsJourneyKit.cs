using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static Party JP => W.GamePlayerAssociation.ActiveParty;

        static Quest OneStep(Architect giver, QuestStep step)
        {
            var q = new Quest(W, plot: true);
            q.Plan = new QuestPlan { HookId = giver.ID, AskerId = giver.ID, Finale = "journey", Seed = "test: kit" };
            q.Plan.Steps.Add(step);
            W.AllQuests.Add(q);
            QuestRuntime.Start(q, Me);
            return q;
        }

        static void Place(Architect a, Architect beside)
        {
            a.Location = beside.Location; a.District = beside.District; a.Block = beside.Block; a.Room = beside.Room;
            if (a.District != null && !a.District.DistrictArchitects.Contains(a))
            {
                a.District.DistrictArchitects.Add(a);
            }
            if (!Game1.LoadedArchitects.Contains(a))
            {
                Game1.LoadedArchitects.Add(a);
            }
            if (a.Room != null)
            {
                if (!a.Room.Architects.Contains(a))
                {
                    a.Room.Architects.Add(a);
                }
            }
            else if (a.Block != null && !a.Block.Architects.Contains(a))
            {
                a.Block.Architects.Add(a);
            }
        }

        static void Unplace(params Architect[] people)
        {
            foreach (var a in people.Where(a => a != null))
            {
                a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);
                JP.Architects.Remove(a);
                foreach (var m in W.AllHistoricalArchitects.Concat(Game1.LoadedArchitects).Where(m => m != null).ToList()) m.KnownArchitects.Remove(a);
                if (W.GamePlayerAssociation.Associates.Contains(a))
                {
                    W.GamePlayerAssociation.Associates.Remove(a);
                }
            }
            Bury(people);
        }

        static void JourneyFrameworkTests()
        {
            Test("journeys: registry - fixtures stay out of real games; templates found by reflection; eligibility", () =>
            {
                bool was = StoryTemplates.Fixtures;
                try
                {
                    StoryTemplates.Fixtures = false;
                    Expect(StoryTemplates.All.All(t => t.GetType().GetCustomAttributes(typeof(NotInGameAttribute), true).Length == 0), "a test fixture is in a real game");
                    StoryTemplates.Fixtures = true;
                    foreach (var id in new[] { "fx_word", "fx_trouble", "fx_reckoning", "fx_road" }) Expect(StoryTemplates.Get(id) != null, $"fixture {id} wasn't found");
                    Expect(StoryTemplates.All.Select(t => t.Number).SequenceEqual(StoryTemplates.All.Select(t => t.Number).OrderBy(n => n)), "not in a fixed order");
                }
                finally { StoryTemplates.Fixtures = was; }
                var pair = JourneyFactions().FirstOrDefault();
                Need(pair.D != null, "no faction can take a recruit");
                var c0 = StoryCtx.For(pair.D, new Journey { Number = 0 }, pair.D.Core, 4);
                Expect(!StoryTemplates.Eligible(c0, "M").Any(t => t.Id == "fx_trouble"), "a non-gentle middle is eligible in the first journey");
                Expect(StoryTemplates.Eligible(c0, "F").Any(t => t.Id == "fx_reckoning"), "finales should be eligible even when gentle");
                Expect(StoryTemplates.Eligible(StoryCtx.For(pair.D, new Journey { Number = 3 }, pair.D.Core, 6), "M").Any(t => t.Id == "fx_trouble"), "the middle isn't eligible later on");
            });

            Test("journeys: new objectives - registered, validate, and Solve completes each", () =>
            {
                QuestModules.EnsureReady();
                foreach (var id in new[] { "give", "tame", "perform", "heal", "write", "dig_at", "peer_at", "claim", "burn_one", "duel", "let_go" })
                    Expect(QuestModules.Objective(id) != null, $"objective '{id}' isn't registered");
                var other = TempPerson(Me.Location); Place(other, Me);
                var foe = TempPerson(Me.Location); Place(foe, Me);
                var scroll = new Object(null, "scroll", new EntityList<Material>() { W.Vitalium }, null);
                Me.Inventory.Add(scroll);
                var building = Me.District?.DistrictMap.Where(b => b != null).SelectMany(b => b.Structures).FirstOrDefault(s => s != null && !s.Burned && !W.GamePlayerAssociation.Residences.Contains(s));
                var block = Me.Block ?? Me.District?.DistrictMap.FirstOrDefault(b => b != null);
                bool burnedWas = building?.Burned ?? false;
                try
                {
                    var cases = new List<QuestStep>
                    {
                        new QuestStep { Objective = "give" }.Ent("to", other).Ent("item", scroll),
                        new QuestStep { Objective = "give" }.Ent("to", other).Val("type", "fragment").Val("count", 2),
                        new QuestStep { Objective = "perform" }.Ent("place", Me.Location),
                        new QuestStep { Objective = "write" }.Ent("topic", Me.Location).Ent("to", other),
                        new QuestStep { Objective = "dig_at" }.Ent("block", block),
                        new QuestStep { Objective = "peer_at" }.Ent("place", Me.Location),
                        new QuestStep { Objective = "duel" }.Ent("target", foe),
                    };
                    if (building != null)
                    {
                        cases.Add(new QuestStep { Objective = "claim" }.Ent("structure", building));
                        cases.Add(new QuestStep { Objective = "burn_one" }.Ent("structure", building));
                    }
                    foreach (var st in cases)
                    {
                        var m = QuestModules.Objective(st.Objective);
                        var c = StepCtx.For(null, st);
                        string bad = m.Validate(c);
                        Expect(bad == null, $"{st.Objective}: {bad}");
                        if (bad != null)
                        {
                            continue;
                        }
                        m.Begin(c);
                        Expect(m.Check(c, out _) == StepStatus.Ongoing, $"{st.Objective}: done before anything happened");
                        m.Solve(c, Me);
                        Expect(m.Check(c, out string why) == StepStatus.Done, $"{st.Objective}: Solve didn't complete it ({why})");
                        Expect(m.Place(c) != null, $"{st.Objective}: no place for the map");
                    }
                    // heal: hurt first; let_go: held first
                    other.Energy = other.MaxEnergy * 0.2m;
                    var heal = new QuestStep { Objective = "heal" }.Ent("target", other);
                    var hm = QuestModules.Objective("heal"); var hc = StepCtx.For(null, heal);
                    Expect(hm.Validate(hc) == null, "heal: a hurt person doesn't validate");
                    other.Energy = other.MaxEnergy;
                    Expect(hm.Check(hc, out _) == StepStatus.Ongoing, "heal: well again on their own counts as the party's doing");
                    hm.Solve(hc, Me);
                    Expect(hm.Check(hc, out _) == StepStatus.Done, "heal: not done after the party helped");
                    foe.IsAlive = true; foe.Bound = true;
                    var lg = new QuestStep { Objective = "let_go" }.Ent("target", foe);
                    var lm = QuestModules.Objective("let_go"); var lc = StepCtx.For(null, lg);
                    Expect(lm.Validate(lc) == null, "let_go: a held person doesn't validate");
                    lm.Solve(lc, Me);
                    Expect(lm.Check(lc, out _) == StepStatus.Done, "let_go: not done once untied and let go");
                }
                finally
                {
                    Me.Inventory.Remove(scroll);
                    if (building != null)
                    {
                        building.Burned = burnedWas;
                        W.GamePlayerAssociation.Residences.Remove(building);
                    }
                    Unplace(other, foe);
                }
            });

            Test("journeys: commands are heard - give, perform here, dig here reach a step; a duel with help fails", () =>
            {
                QuestModules.EnsureReady();
                var giver = TempPerson(Me.Location);
                var other = TempPerson(Me.Location); Place(other, Me);
                var foe = TempPerson(Me.Location); Place(foe, Me);
                var ally = TempPerson(Me.Location); Place(ally, Me);
                var gift = new Object(null, "scroll", new EntityList<Material>() { W.Vitalium }, null);
                var made = new List<Quest>();
                try
                {
                    // give: the item changes hands, the give is heard from the hand-over
                    var q1 = OneStep(giver, new QuestStep { Objective = "give", Way = "give", Journal = "Give." }.Ent("to", other).Ent("item", gift)); made.Add(q1);
                    other.Inventory.Add(gift);
                    QuestRuntime.Interacted(Me, other, "give");
                    QuestRuntime.Tick();
                    Expect(q1.Plan.State == "done", $"give: {q1.Plan.State}");
                    // perform / dig: heard from the command through the doer's place and block
                    var q2 = OneStep(giver, new QuestStep { Objective = "perform", Journal = "Sing." }.Ent("place", Me.Location)
                        .Or(new QuestStep { Objective = "dig_at", Way = "dig" }.Ent("block", Me.Block))); made.Add(q2);
                    JourneyActs.Heard(Me, "dig", new List<Entity>());
                    QuestRuntime.Tick();
                    Expect(q2.Plan.State == "done" && q2.Plan.Steps[0].V("way") == (Me.Block != null ? "dig" : "perform"), $"dig here wasn't heard ({q2.Plan.State}, way {q2.Plan.Steps[0].V("way")})");
                    var q3 = OneStep(giver, new QuestStep { Objective = "perform", Journal = "Sing." }.Ent("to", other)); made.Add(q3);
                    JourneyActs.Heard(Me, "perform_composition", new List<Entity>());
                    QuestRuntime.Tick();
                    Expect(q3.Plan.State == "done", $"performing to someone in the room wasn't heard ({q3.Plan.State})");
                    // duel: one striker wins it; a second striker closes the way
                    var q4 = OneStep(giver, new QuestStep { Objective = "duel", Way = "duel", Journal = "Duel." }.Ent("target", foe)
                        .Or(new QuestStep { Objective = "persuade", Way = "talk" }.Ent("target", foe).Val("ask", "step_down"))); made.Add(q4);
                    JP.Architects.Add(ally);
                    QuestRuntime.Struck(Me, foe); QuestRuntime.Struck(ally, foe);
                    QuestRuntime.Tick();
                    Expect(q4.Plan.State == "active" && q4.Plan.Steps[0].V("closed") != null, $"a duel with help didn't close the duel way ({q4.Plan.State})");
                    JP.Architects.Remove(ally);
                    var q5 = OneStep(giver, new QuestStep { Objective = "duel", Way = "duel", Journal = "Duel." }.Ent("target", foe)); made.Add(q5);
                    QuestRuntime.Struck(Me, foe);
                    foe.IsAlive = false;
                    QuestRuntime.Tick();
                    Expect(q5.Plan.State == "done", $"a fair duel won wasn't done ({q5.Plan.State})");
                }
                finally
                {
                    foreach (var q in made) W.AllQuests.Remove(q);
                    JP.Architects.Remove(ally);
                    foe.IsAlive = true;
                    Unplace(giver, other, foe, ally);
                }
            });

            Test("journeys: hidden ways and reveals - arriving opens the duel, talk says its line once, hostile turns them", () =>
            {
                var saved = W.Drift;
                var pair = JourneyFactions().FirstOrDefault();
                Need(pair.D != null, "no faction can take a recruit");
                var foe = TempPerson(Me.Location); Place(foe, Me);
                Quest q = null;
                try
                {
                    var d = pair.D; W.Drift = d;
                    q = OneStep(d.Giver, new QuestStep { Objective = "subdue", Way = "fight", Journal = "Fight." }.Ent("target", foe)
                        .Or(new QuestStep { Objective = "duel", Way = "duel" }.Ent("target", foe).Val("hidden", "1")));
                    Expect(q.Plan.Steps[0].Alternatives[0].State == "hidden", "the hidden way began open");
                    var leg = new Leg { TemplateId = "fx_trouble", Role = "M", PlaceId = Me.Location.ID, QuestId = q.ID }.Set("target", foe);
                    leg.Reveals.Add(new Reveal { Trigger = "arrive", Slot = "target", Line = "One of you. Alone.", Speaker = "target", Effect = "way:duel" });
                    leg.Reveals.Add(new Reveal { Trigger = "talk", Slot = "target", Line = "You'll regret asking.", Speaker = "target", Effect = "hostile:target" });
                    d.Journey = new Journey(); d.Journey.Legs.Add(leg); d.ActiveQuestId = q.ID;
                    Journeys.Tick();
                    Expect(leg.Reveals[0].Said && q.Plan.Steps[0].Alternatives[0].State == "active", "arriving beside them didn't open the duel");
                    QuestRuntime.Interacted(Me, foe, "greet");
                    Expect(leg.Reveals[1].Said && foe.Task == "killtarget" && foe.TargetArchitect == Me, "talking didn't reveal / turn them");
                    int logs = d.Journey.Log.Count;
                    QuestRuntime.Interacted(Me, foe, "greet");
                    Expect(d.Journey.Log.Count == logs, "a reveal fired twice");
                }
                finally
                {
                    if (q != null)
                    {
                        W.AllQuests.Remove(q);
                    }
                    if (pair.D != null)
                    {
                        pair.D.Journey = null;
                        pair.D.ActiveQuestId = 0;
                    }
                    W.Drift = saved;
                    Unplace(foe);
                }
            });

            Test("journeys: reward kinds - buried, skill, spell, crystal, imbued, greater, stacked, store, person (and home again)", () =>
            {
                var invBefore = Me.Inventory.ToList();
                var spellsBefore = Me.SpellsKnown.ToList();
                var profsBefore = Me.Proficiencies.ToList();
                var buddy = TempPerson(Me.Location); Place(buddy, Me);
                var d = new DriftState { Journey = new Journey() };
                var leg = new Leg { PlaceId = Me.Location.ID }.Set("target", buddy);
                Block cacheBlock = null;
                bool stackedWas = Journeys.StackedOn;
                try
                {
                    Journeys.Reward(d, Me, leg, "buried");
                    var br = leg.Rewards.LastOrDefault(r => r.StartsWith("buried:"));
                    Expect(br != null, "no cache: " + string.Join(",", leg.Rewards));
                    if (br != null)
                    {
                        cacheBlock = Entity.EntityGetOrNull<Block>(int.Parse(br.Substring(7)));
                        Expect(cacheBlock != null && cacheBlock.BuriedObjects.Any(o => d.Journey.Caches.ContainsValue(o.ID)), "the cache isn't buried where it was said");
                    }
                    string prof = Me.Proficiencies.OrderByDescending(p => p.Item2).ThenBy(p => p.Item1, StringComparer.Ordinal).First().Item1;
                    int lvl = Me.GetProficiency(prof);
                    Journeys.Reward(d, Me, leg, "skill");
                    Expect(Me.GetProficiency(prof) == lvl + 1, $"skill: {prof} {lvl} -> {Me.GetProficiency(prof)}");
                    int spells = Me.SpellsKnown.Count;
                    Journeys.Reward(d, Me, leg, "spell");
                    Expect(Me.SpellsKnown.Count == spells + 1 || W.AllSpells.All(s => Me.SpellsKnown.Contains(s)), "spell: none learned");
                    Journeys.Reward(d, Me, leg, "crystal");
                    Expect(Me.Inventory.Any(o => o.Type == Loc.En("pirates.invocation_crystal") && !invBefore.Contains(o)), "no crystal");
                    Journeys.Reward(d, Me, leg, "imbued:+attack");
                    var imb = Me.Inventory.Last();
                    Expect(imb.Imbuements.Count == 1 && imb.Imbuements[0].BuffOrResult == "+attack" && imb.Imbuements[0].SecondPower is >= 5 and <= 8, $"imbued: {imb.Imbuements.Count} x {imb.Imbuements.FirstOrDefault()?.SecondPower}");
                    Journeys.Reward(d, Me, leg, "greater:+attack");
                    var gr = Me.Inventory.Last();
                    Expect(gr.Imbuements.Count == 1 && gr.Imbuements[0].SecondPower > 8, $"greater: power {gr.Imbuements.FirstOrDefault()?.SecondPower}");
                    Journeys.StackedOn = false;
                    Journeys.Reward(d, Me, leg, "stacked:+shield");
                    Expect(leg.Rewards.Last().StartsWith("greater:"), "stacked while off should give a greater one: " + leg.Rewards.Last());
                    Journeys.StackedOn = true;
                    Journeys.Reward(d, Me, leg, "stacked:+shield");
                    var st = Me.Inventory.Last();
                    Expect(st.Imbuements.Count == 3 && st.Imbuements.All(i => i.BuffOrResult == "+shield"), $"stacked: {st.Imbuements.Count}");
                    Journeys.Reward(d, Me, leg, "store");
                    Expect(leg.Rewards.Last().StartsWith(Loc.En("journey_kit.store")) || leg.Rewards.Last().StartsWith("imbued:"), (Loc.En("journey_kit.store") + " ") + leg.Rewards.Last());
                    Journeys.Reward(d, Me, leg, "person:target");
                    Expect(JP.Architects.Contains(buddy) && d.Journey.Helpers.Contains(buddy.ID), "person: they didn't come along");
                    Journeys.Release(d, d.Journey, Me);
                    Expect(!JP.Architects.Contains(buddy) && d.Journey.Helpers.Count == 0, "the helper didn't leave at the end");
                    Expect(RewardKindsCovered(leg), "a reward kind was never made: " + string.Join(",", leg.Rewards));
                }
                finally
                {
                    Journeys.StackedOn = stackedWas;
                    JP.Architects.Remove(buddy);
                    foreach (var o in Me.Inventory.ToList()) if (!invBefore.Contains(o)) Me.Inventory.Remove(o);
                    Me.SpellsKnown.Clear(); Me.SpellsKnown.AddRange(spellsBefore);
                    Me.Proficiencies = profsBefore;
                    if (cacheBlock != null)
                    {
                        foreach (var o in cacheBlock.BuriedObjects.ToList()) if (d.Journey.Caches.ContainsValue(o.ID) || o.Type.StartsWith("potion")) cacheBlock.BuriedObjects.Remove(o);
                    }
                    Unplace(buddy);
                }
            });

            Test("journeys: road legs - a far next stop gets a road encounter on the way; a near one doesn't", () =>
            {
                var saved = W.Drift;
                try
                {
                    int tried = 0, made = 0; string seen = null;
                    foreach (var (f, d) in JourneyFactions().Take(6))
                    {
                        W.Drift = d;
                        var j = new Journey { Number = 3, LegsPlanned = 3 };
                        var from = d.Core;
                        Expect(Journeys.Road(d, j, from, new Leg { PlaceId = from.ID }) == null, "a road leg for no distance at all");
                        Leg road = null; Location far = null;
                        foreach (var cand in W.AllLocations.Where(l => l != null && l.Districts.Count > 0 && l != from && FactionLife.Tiles(from, l) is > 4 and <= 10)
                                                           .OrderBy(l => FactionLife.Tiles(from, l)).ThenBy(l => l.ID).Take(12))
                        {
                            tried++;
                            j.Visited.Clear(); j.Visited.Add(cand.ID);
                            road = Journeys.Road(d, j, from, new Leg { PlaceId = cand.ID });
                            if (road != null)
                            {
                                far = cand;
                                break;
                            }
                        }
                        if (road == null)
                        {
                            continue;
                        }
                        made++;
                        Expect(road.Role == "R" && StoryTemplates.Get(road.TemplateId)?.Roles.Contains("R") == true, $"not a road template: {road.TemplateId}");
                        Expect(road.PlaceId != far.ID && road.PlaceId != from.ID, "the road leg is at the start or the end");
                        seen ??= $"{f.Name}: {from.Name} -> {far.Name} ({FactionLife.Tiles(from, far)}t), road at {Entity.EntityGetOrNull<Location>(road.PlaceId)?.Name}";
                    }
                    Record("journeys: road legs (info)", "INFO", $"{made} of {tried}: {seen}");
                    Need(tried > 0, "no faction has a place 5-10 tiles from home");
                    Expect(made > 0, "no road leg bound on any far hop");
                }
                finally { W.Drift = saved; }
            });
        }

        static bool RewardKindsCovered(Leg leg) =>
            new[] { "buried", "skill", "spell", "imbued", "greater", "stacked", "person" }.All(k => leg.Rewards.Any(r => r.StartsWith(k + ":"))) && leg.Rewards.Contains("crystal");
    }
}
