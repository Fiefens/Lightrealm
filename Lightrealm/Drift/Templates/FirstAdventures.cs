using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class FirstAdventures
    {
        static bool Gear(Object o) => o != null && (o.IsWeapon || o.Type is "helmet" or "chestplate" or "gauntlets" or "boots" or "shield" or "ring" or "amulet" or "necklace");

        // 6. The Robbed Grave · O · gentle

        public sealed class RobbedGrave : Adventure
        {
            public override string Id => "robbed_grave";
            public override int Number => 6;
            public override string Roles => "O";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var tomb in c.PlacesNear().Where(l => l.Type == "tomb" && c.Near(l) && c.SafeAt(l)).Take(6))
                    foreach (var s in tomb.AllStructures.Where(s => s != null && !s.Burned).OrderBy(s => s.ID))
                        foreach (var stone in s.HistoricalObjects.Where(o => o?.Name != null && o.Name.StartsWith((Loc.En("first_adventures.the_headstone_of") + " "))).OrderBy(o => o.ID))
                        {
                            if (c.J != null && c.J.Used.Contains(stone.ID))
                            {
                                continue;
                            }
                            string dead = stone.Name.Substring((Loc.En("first_adventures.the_headstone_of") + " ").Length);
                            var goods = s.HistoricalObjects.Where(o => o != stone && Gear(o) && QuestGen.Free(o) && o.Weight <= RecoverObjective.CarryLimit && QuestLocate.Item(o).At == tomb)
                                         .OrderByDescending(o => o.Provenance?.Any(p => p.Contains(dead)) == true ? 1 : 0)
                                         .ThenByDescending(o => o.Imbuements?.Count ?? 0).ThenBy(o => o.ID).FirstOrDefault();
                            if (goods == null)
                            {
                                continue;
                            }
                            var (town, head) = TownNear(c, tomb);
                            var leader = c.Rival != null ? FactionLife.Leader(c.Rival) : null;
                            string twist = Pick(c, ("paid", leader != null && leader.IsAlive), ("plain", true));
                            var leg = new Leg { PlaceId = tomb.ID, TwistId = twist }.Set("item", goods).Set("stone", stone).Set("tomb", tomb);
                            if (head != null)
                            {
                                leg.Set("to", head).Set("town", town);
                            }
                            string item = goods.ReferredToNames.FirstOrDefault() ?? goods.Type;
                            Tell(leg, Loc.T("drift.adv.robbed_grave.title", ("dead", dead)),
                                Loc.T("drift.adv.robbed_grave.0", ("dead", dead), ("tomb", tomb.Name), ("item", item)) + " " + Why(c, "drift.adv.robbed_grave.why"),
                                Loc.T("drift.adv.robbed_grave.1", ("dead", dead), ("epitaph", stone.Description ?? ""), ("item", item)),
                                Loc.T("drift.adv.robbed_grave.2", ("tomb", tomb.Name), ("item", item)) + (head != null ? " " + Loc.T("drift.adv.robbed_grave.2_town", ("town", town.Name), ("head", head.Name)) : "") + Detour(c, tomb));
                            // scene 1: the diggers in the tomb, and the tomb's own traps
                            var take = Scene(Step("recover", "recover", Loc.T("drift.adv.robbed_grave.take", ("item", item), ("tomb", tomb.Name)), Loc.T("drift.adv.robbed_grave.taken", ("item", item))))
                                .Ent("item", goods).Guard("knowingguards", ("count", c.Gentle ? "1" : "3")).Guard("traps", ("count", c.Gentle ? "1" : "2"));
                            if (!c.Gentle)
                            {
                                take.Guard("beasts", ("count", "1"));
                            }
                            if (twist == "paid" && !c.Gentle)
                            {
                                take.Guard("ambush", ("chance", "50"), ("count", "2")).Obstacles.Last().Ents["sender"] = leader.ID;
                            }
                            leg.Steps.Add(take);
                            // scene 2: what's done with it - back with the dead, or to the living
                            var rest = Step("lay", "rest", Loc.T("drift.adv.robbed_grave.rest", ("item", item), ("dead", dead)) + (head != null ? " " + Loc.T("drift.adv.robbed_grave.rest_town", ("town", town.Name), ("head", head.Name)) : ""), Loc.T("drift.adv.robbed_grave.rested", ("dead", dead)))
                                .Ent("item", goods).Ent("at", stone);
                            if (head != null)
                            {
                                rest.Or(Step("return", "town", null, null).Ent("item", goods).Ent("to", head));
                            }
                            leg.Steps.Add(rest);
                            Reveal(leg, "examine", "stone", Loc.T("drift.adv.robbed_grave.epitaph", ("epitaph", stone.Description ?? dead)));
                            if (twist == "paid")
                            {
                                Reveal(leg, "arrive", null, Loc.T("drift.adv.robbed_grave.paid", ("leader", leader.Name), ("rival", c.Rival.Name)));
                            }
                            return leg;
                        }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "town")
                {
                    yield return "imbued";
                    yield return "potion:potion of mending";
                }
                else
                {
                    yield return "soul";
                    yield return "skill";
                }
            }

            public override string History(Leg leg)
            {
                string dead = leg.Get<Object>("stone")?.Name?.Replace((Loc.En("first_adventures.the_headstone_of") + " "), "") ?? Loc.En("eighth_adventures.the_dead");
                return leg.WayUsed == "town"
                    ? Loc.En("first_adventures.drove_grave_robbers_out_of_and", ("location", leg.Get<Location>("tomb")?.Name), ("dead", dead), ("architect", leg.Get<Architect>("to")?.Name))
                    : Loc.En("first_adventures.drove_grave_robbers_out_of_and_2", ("location", leg.Get<Location>("tomb")?.Name), ("dead", dead));
            }
        }

        // 4. The Stolen Orders · O/M · gentle

        public sealed class StolenOrders : Adventure
        {
            public override string Id => "stolen_orders";
            public override int Number => 4;
            public override string Roles => "OM";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var other in c.W.AllFactions.Where(x => x != null && x != c.F && !x.Dissolved && x.CurrentPlan != null)
                                                   .OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => FactionLife.Tiles(c.Anchor, FactionLife.Core(x))).ThenBy(x => x.ID))
                {
                    var p = other.CurrentPlan;
                    bool aimedAtUs = p.ObjectiveEntities.SelectMany(x => x).Any(e => e != null && (c.MemberIds.Contains(e.ID) || e == c.Core || e == c.F.House));
                    if (other != c.Rival && !aimedAtUs && FactionLife.Positive(other) == FactionLife.Positive(c.F))
                    {
                        continue;
                    }
                    var exec = p.PlanInitiators.Where(Plan.Able).Where(c.Open).OrderBy(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (exec == null)
                    {
                        continue;
                    }
                    var hall = FactionLife.HouseOf(exec) ?? FactionLife.CoreStructure(other);
                    var at = hall?.Block?.District?.Location;
                    if (hall == null || at == null || !c.Near(at) || !c.SafeAt(at) || (c.J != null && c.J.Used.Contains(hall.ID)))
                    {
                        continue;
                    }
                    var aim = p.PlanLocation ?? p.ObjectiveEntities.SelectMany(x => x).OfType<Location>().FirstOrDefault();
                    if (aim != null && (FactionLife.Tiles(at, aim) > Journeys.TilesFor(c.Number) || aim == c.Core))
                    {
                        aim = null; // (the next stop stays near: a far target isn't the lead)
                    }
                    string aims = Game1.FormatAndList(p.ObjectiveEntities.SelectMany(x => x).Where(e => e is Location or Architect or Structure or Faction).Select(e => e is Structure st ? st.Called() : e.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(3).ToList());
                    string twist = Pick(c, ("us", aimedAtUs), ("them", !aimedAtUs));
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("hall", hall).Set("exec", exec).Set("faction", other).Set("plan", p);
                    if (aim != null)
                    {
                        leg.Set("aim", aim);
                    }
                    leg.Vals["aims"] = aims;
                    string hallName = hall.Called();
                    Tell(leg, Loc.T("drift.adv.stolen_orders.title", ("faction", other.Name)),
                        Loc.T(twist == "us" ? "drift.adv.stolen_orders.0_us" : "drift.adv.stolen_orders.0_them", ("faction", other.Name), ("plan", p.Name), ("aims", string.IsNullOrEmpty(aims) ? "?" : aims)) + " " + Why(c, "drift.adv.stolen_orders.why"),
                        Loc.T("drift.adv.stolen_orders.1", ("name", exec.Name), ("first", First(exec)), ("hall", hallName), ("place", at.Name), ("sex", exec.Sex)),
                        Loc.T("drift.adv.stolen_orders.2", ("hall", hallName), ("place", at.Name), ("early", c.Gentle ? "yes" : "no")) + Detour(c, at));
                    // the one scene: the orders are inside, behind a locked door (the key is on a guard outside)
                    var get = Scene(Step("recoverdoc", "read", Loc.T("drift.adv.stolen_orders.journal", ("hall", hallName), ("place", at.Name)), Loc.T("drift.adv.stolen_orders.done", ("plan", p.Name))))
                        .Guard("lockeddoor").Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    if (!c.Gentle)
                    {
                        get.Guard("shockmines", ("count", "1"));
                    }
                    get.Or(Step("burn_one", "burn", null, null).Ent("structure", hall))
                       .Or(Step("persuade", "talk", null, null).Ent("target", exec).Val("ask", "share_secret"));
                    leg.Steps.Add(get);
                    if (aim != null)
                    {
                        Reveal(leg, "read", "item", Loc.T("drift.adv.stolen_orders.read", ("plan", p.Name), ("aim", aim.Name)), null, "lead:aim");
                    }
                    return leg;
                }
                return null;
            }

            // the orders themselves, put in the hall
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var hall = leg.Get<Structure>("hall"); var exec = leg.Get<Architect>("exec"); var p = leg.Get<Plan>("plan"); var other = leg.Get<Faction>("faction");
                var sheet = hall?.Block?.District?.Location?.HomeCivilization?.CulturalSheet ?? c.Core?.HomeCivilization?.CulturalSheet ?? c.Giver?.HomeLocation?.HomeCivilization?.CulturalSheet;
                if (hall == null || p == null || sheet == null)
                {
                    return false;
                }
                var doc = new Object(null, "scroll", new EntityList<Material>() { sheet }, exec);
                LocString text = Loc.T("drift.adv.stolen_orders.letter", ("plan", p.Name), ("faction", other?.Name ?? ""), ("aims", leg.Vals.GetValueOrDefault("aims") ?? ""), ("name", exec?.Name ?? ""));
                doc.LetterContent = new Letter(exec, other, new TextStorage(text, Color.LightBlue, new EntityList<Entity>()), false);
                doc.Name = Loc.En("first_adventures.orders_for", ("p", p.Name)); doc.UpdateNames(true, null, false);
                doc.AddProvenance(Loc.En("first_adventures.orders_for_of", ("stamp", Event.Stamp()), ("p", p.Name), ("other", other?.Name)));
                hall.HistoricalObjects.Add(doc);
                QuestLocate.Invalidate();
                leg.Set("item", doc);
                var st = q.Plan.Steps.FirstOrDefault(s => s.Objective == "recoverdoc");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = doc.ID;
                return true;
            }

            public override void Done(StoryCtx c, Leg leg, Architect by)
            {
                var other = leg.Get<Faction>("faction"); var p = leg.Get<Plan>("plan");
                if (other == null || p == null || other.CurrentPlan != p)
                {
                    return;
                }
                p.Sabotage(by, leg.WayUsed == "burn" ? Loc.En("first_adventures.its_orders_burned_with", ("called", leg.Get<Structure>("hall")?.Called())) : Loc.En("first_adventures.its_orders_fell_into_the_hands", ("F", c.F?.Name)));
                FactionLife.FoilNow(c.W, other);
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "burn")
                {
                    yield return "imbued";
                }
                else if (way == "talk")
                {
                    yield return "spell";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of shadows";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => Loc.En("first_adventures.got_hold_of_the_orders_for", ("plan", leg.Get<Plan>("plan")?.Name), ("faction", leg.Get<Faction>("faction")?.Name));
        }

        // 29. Into the Lair · M

        public sealed class IntoTheLair : Adventure
        {
            public override string Id => "into_the_lair";
            public override int Number => 29;
            public override string Roles => "OM";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var lair in c.PlacesNear().Where(l => c.W.CalamityStructures.Contains(l.Type) && c.Near(l)).Take(8))
                {
                    var beast = lair.Districts.SelectMany(d => d.DistrictArchitects)
                                    .Where(a => a != null && a.IsCalamity && a.IsAlive && !a.Bound && !a.Transient && QuestLocate.Reachable(a) && At(a) == lair && (c.J == null || !c.J.Used.Contains(a.ID)) && !c.Party.Contains(a))
                                    .OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (beast == null)
                    {
                        continue;
                    }
                    var (town, head) = TownNear(c, lair);
                    string deed = Deed(beast);
                    string twist = Pick(c, ("deed", deed != null), ("quiet", deed == null));
                    var leg = new Leg { PlaceId = lair.ID, TwistId = twist }.Set("target", beast).Set("lair", lair);
                    if (head != null)
                    {
                        leg.Set("asker", head).Set("town", town);
                    }
                            Tell(leg, Loc.T("drift.adv.into_the_lair.title", ("beast", beast.Name), ("lair", lair.Name)),
                        Loc.T("drift.adv.into_the_lair.0", ("beast", beast.Name), ("lair", lair.Name)) + (head != null ? " " + Loc.T("drift.adv.into_the_lair.0_town", ("town", town.Name), ("head", head.Name)) : "") + " " + Why(c, "drift.adv.into_the_lair.why"),
                        twist == "deed" ? Loc.T("drift.adv.into_the_lair.1_deed", ("beast", beast.Name), ("deed", deed)) : Loc.T("drift.adv.into_the_lair.1_quiet", ("beast", beast.Name), ("lair", lair.Name)),
                        Loc.T("drift.adv.into_the_lair.2", ("lair", lair.Name), ("beast", beast.Name)) + Detour(c, lair));
                    leg.Steps.Add(Scene(Step("kill", "slay", Loc.T("drift.adv.into_the_lair.journal", ("beast", beast.Name), ("lair", lair.Name)), Loc.T("drift.adv.into_the_lair.done", ("beast", beast.Name))))
                        .Ent("target", beast).Guard("beasts", ("count", "2")).Guard("traps", ("count", "2"))
                        .Or(Step("subdue", "drive", null, null).Ent("target", beast)));
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.into_the_lair.arrive", ("beast", beast.Name)));
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                yield return "soul";
                yield return "crystal";
                if (leg.Slot("asker") != 0)
                {
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.Get<Architect>("target")?.IsAlive == true
                ? Loc.En("first_adventures.beat_in_its_lair_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("lair")?.Name))
                : Loc.En("first_adventures.slew_in_its_lair_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("lair")?.Name));
        }

        // 36. The Raid · O/M/F . gentle

        public sealed class TheRaid : Adventure
        {
            public override string Id => "the_raid";
            public override int Number => 36;
            public override string Roles => "OMF";
            public override bool Gentle => true;   // (early: two waves of two, one guard with the raider)

            public override Leg Bind(StoryCtx c, string role)
            {
                var raiders = (c.Rival != null ? FactionLife.Members(c.Rival).Where(a => c.Open(a) && c.Fair(a) && c.Humanoid(a)) : Enumerable.Empty<Architect>())
                    .Concat(c.PeopleNear().Where(a => c.Fair(a) && c.Humanoid(a) && c.Outlaw(a) && a.Age >= 16).Take(12));
                foreach (var r in raiders)
                {
                    var rat = At(r);
                    var town = c.PlacesNear(rat, 3).FirstOrDefault(l => c.W.SettlementTypes.Contains(l.Type) && l != rat && c.Near(l) && c.SafeAt(l) && (c.J == null || !c.J.Visited.Contains(l.ID)));
                    if (town == null)
                    {
                        continue;
                    }
                    var head = town.Government as Architect ?? (town.Government as Group)?.Leader;
                    var hall = (head != null ? head.HomeStructure : null) is Structure hs && hs.Block?.District?.Location == town && !hs.Burned ? hs
                             : town.AllStructures.Where(s => s != null && !s.Burned && s.Block != null).OrderBy(s => s.ID).FirstOrDefault();
                    if (hall == null)
                    {
                        continue;
                    }
                    bool rivals = c.Rival != null && FactionLife.FactionOf(r) == c.Rival;
                    string deed = Deed(r);
                    var leg = new Leg { PlaceId = town.ID, TwistId = rivals ? "rival" : "outlaw" }.Set("target", r).Set("town", town).Set("hall", hall);
                    string hallName = hall.Called();
                    Tell(leg, Loc.T("drift.adv.the_raid.title", ("town", town.Name)),
                        Loc.T("drift.adv.the_raid.0", ("town", town.Name), ("name", r.Name)) + (rivals ? " " + Loc.T("drift.adv.the_raid.0_rival", ("name", First(r)), ("rival", c.Rival.Name)) : "") + " " + Why(c, "drift.adv.the_raid.why"),
                        Loc.T("drift.adv.the_raid.1", ("name", r.Name), ("first", First(r)), ("place", rat.Name), ("sex", r.Sex)) + (deed != null ? " " + Loc.T("drift.adv.the_raid.deed", ("deed", deed)) : ""),
                        Loc.T("drift.adv.the_raid.2", ("hall", hallName), ("town", town.Name), ("first", First(r)), ("place", rat.Name), ("sex", r.Sex)) + Detour(c, town));
                    // scene 1: hold the hall through the waves
                    leg.Steps.Add(Scene(Step("hold", "hold", Loc.T("drift.adv.the_raid.hold", ("hall", hallName), ("town", town.Name), ("first", First(r))), Loc.T("drift.adv.the_raid.held", ("town", town.Name), ("first", First(r)))))
                        .Ent("structure", hall).Val("cycles", c.Gentle ? 600 : 900).Val("waves", c.Gentle ? 2 : 3)
                        .Guard("waves", ("count", c.Gentle ? "2" : "3")).Also(s => s.Obstacles.Last().Ents["sender"] = r.ID));
                    // scene 2: after the raider
                    leg.Steps.Add(Scene(Step("subdue", "fight", Loc.T("drift.adv.the_raid.after", ("name", r.Name), ("place", rat.Name)), Loc.T("drift.adv.the_raid.done", ("first", First(r)))))
                        .Ent("target", r).Guard("knowingguards", ("count", "1"))
                        .Or(Step("persuade", "talk", null, null).Ent("target", r).Val("ask", "stop_raid"))
                        .Or(Hidden(Step("duel", "duel", null, null).Ent("target", r))));
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_raid.duel", ("first", First(r))), "target", "way:duel");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "potion:potion of stoneskin";
                }
                else
                {
                    yield return "gear:target";
                    yield return way == "duel" ? "greater" : "soul";
                }
            }

            public override string History(Leg leg) => Loc.En("first_adventures.held_against_the_raid_of", ("location", leg.Get<Location>("town")?.Name), ("architect", leg.Get<Architect>("target")?.Name));
        }

        // 43. The Champion · F

        public sealed class TheChampion : Adventure
        {
            public override string Id => "the_champion";
            public override int Number => 43;
            public override string Roles => "F";

            public override Leg Bind(StoryCtx c, string role)
            {
                var foes = c.W.AllFactions.Where(x => x != null && x != c.F && !x.Dissolved && (x == c.Rival || FactionLife.Positive(x) != FactionLife.Positive(c.F)))
                                          .OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID)
                                          .SelectMany(x => FactionLife.Members(x).Where(a => c.Open(a) && c.Fair(a) && c.Humanoid(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).Take(3))
                                          .Concat(c.PeopleNear().Where(a => c.Fair(a) && c.Humanoid(a) && c.Outlaw(a) && a.Age >= 16).OrderByDescending(a => a.Level).ThenBy(a => a.ID).Take(3));
                foreach (var t in foes)
                {
                    var at = At(t);
                    if (!c.Near(at))
                    {
                        continue;
                    }
                    var their = FactionLife.FactionOf(t);
                    var boss = their != null ? FactionLife.Leader(their) : null;
                    bool doubter = boss != null && boss != t && t.Grievances.Any(g => g.Item1 == boss.ID);
                    string deed = Deed(t);
                    var leg = new Leg { PlaceId = at.ID, TwistId = doubter ? "doubter" : "loyal" }.Set("target", t);
                    if (doubter)
                    {
                        leg.Set("boss", boss);
                    }
                    Tell(leg, Loc.T("drift.adv.the_champion.title", ("name", t.Name)),
                        Loc.T(their != null ? "drift.adv.the_champion.0" : "drift.adv.the_champion.0_outlaw", ("name", t.Name), ("faction", their?.Name ?? ""), ("sex", t.Sex)) + " " + Why(c, "drift.adv.the_champion.why"),
                        (deed != null ? Loc.T("drift.adv.the_champion.1", ("first", First(t)), ("deed", deed)) : Loc.T("drift.adv.the_champion.1_none", ("first", First(t))))
                            + (doubter ? " " + Loc.T("drift.adv.the_champion.doubter", ("first", First(t)), ("boss", boss.Name), ("sex", t.Sex)) : ""),
                        Loc.T("drift.adv.the_champion.2", ("place", at.Name), ("first", First(t)), ("early", c.Gentle ? "yes" : "no"), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.the_champion.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.the_champion.done", ("first", First(t)))))
                        .Ent("target", t).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"), ("plus", c.Gentle ? "0" : "1"));
                    if (!c.Gentle)
                    {
                        st.Guard("gatekeeper", ("demand", "weapons"), ("plus", "2"));
                    }
                    st.Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "step_down"))
                      .Or(Hidden(Step("duel", "duel", null, null).Ent("target", t)));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_champion.duel", ("first", First(t)), ("sex", t.Sex)), "target", "way:duel");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "crystal"; yield return "soul";
                    if (leg.TwistId == "doubter")
                    {
                        yield return "person:target";
                    }
                }
                else
                {
                    yield return "gear:target";
                    yield return "greater";
                    yield return way == "duel" ? "skill" : "soul";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "talk"
                ? Loc.En("first_adventures.talked_into_stepping_down", ("architect", leg.Get<Architect>("target")?.Name))
                : Loc.En("first_adventures.beat_champion_of_their_people", ("architect", leg.Get<Architect>("target")?.Name));
        }
    }

    static class StepExt
    {
        public static QuestStep Also(this QuestStep s, Action<QuestStep> a) { a(s); return s; }
    }
}
