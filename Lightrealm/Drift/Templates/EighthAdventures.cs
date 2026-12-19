using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;
using static Lightrealm.SixthAdventures;

namespace Lightrealm
{
    public static class EighthAdventures
    {
        static IEnumerable<Architect> Here(StoryCtx c, Location l) => c.PeopleNear(l, 0).Where(a => c.Humanoid(a) && QuestLocate.WhereIs(a) == l);
        static string ItemName(Object o) => o?.ReferredToNames?.FirstOrDefault() ?? o?.Name ?? o?.Type ?? "it";
        static Architect HeadOf(Location l) => l?.Government as Architect ?? (l?.Government as Group)?.Leader;

        // 31. The Shaft · M

        public sealed class TheShaft : Adventure
        {
            public override string Id => "the_shaft";
            public override int Number => 31;
            public override string Roles => "M";
            public override bool Allowed(StoryCtx c) => c.W.AllLocations.Any(l => l != null && l.Type == "commune");

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => l.Type == "commune" && c.Near(l) && c.SafeAt(l)).Take(6))
                {
                    var shaft = l.AllStructures.Where(s => s != null && s.Type == ExtraPlaces.Shaft && !s.Burned && s.Block != null && (c.J == null || !c.J.Used.Contains(s.ID))).OrderBy(s => s.ID).FirstOrDefault();
                    if (shaft == null)
                    {
                        continue;
                    }
                    var finder = Here(c, l).Where(a => a.Age >= 16).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    string twist = finder != null ? "finder" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("shaft", shaft).Set("place", l);
                    if (finder != null)
                    {
                        leg.Set("finder", finder);
                    }
                    Tell(leg, Loc.T("drift.adv.the_shaft.title", ("place", l.Name)),
                        Loc.T("drift.adv.the_shaft.0", ("place", l.Name)) + " " + Why(c, "drift.adv.the_shaft.why"),
                        finder != null ? Loc.T("drift.adv.the_shaft.1_finder", ("name", finder.Name), ("first", First(finder)), ("sex", finder.Sex)) : Loc.T("drift.adv.the_shaft.1"),
                        Loc.T("drift.adv.the_shaft.2", ("place", l.Name)) + Detour(c, l));
                    var st = Scene(Step("dig_at", "dig", Loc.T("drift.adv.the_shaft.journal", ("place", l.Name)), Loc.T("drift.adv.the_shaft.done", ("place", l.Name))))
                        .Ent("block", shaft.Block).GuardAs("recover").Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    if (!c.Gentle)
                    {
                        st.Guard("traps", ("count", "1"));
                    }
                    st.Or(Step("act", "climb", null, null).Ent("target", shaft).Val("how", "climb"))
                      .Or(Step("act", "shore", null, null).Ent("target", shaft).Val("how", "reinforce"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", finder != null ? "finder" : null, Loc.T("drift.adv.the_shaft.arrive", ("finder", finder != null ? First(finder) : ""), ("known", finder != null ? "yes" : "no")), finder != null ? "finder" : null);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "dig")
                {
                    yield return "buried:place";
                    yield return "skill";
                }
                else if (way == "climb")
                {
                    yield return "buried:place";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "buried:place";
                    yield return "soul";
                }
            }

            public override string History(Leg leg) => Loc.En("eighth_adventures.dug_out_what_lay_under_the", ("location", leg.Get<Location>("place")?.Name));
        }

        // 32. The Blame · M

        public sealed class TheBlame : Adventure
        {
            public override string Id => "the_blame";
            public override int Number => 32;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                var mem = FactionLife.Members(c.F).Where(m => m != null && m.IsAlive && !m.Bound && !c.Party.Contains(m) && c.Humanoid(m) && m.Age >= 16 && At(m) != null).ToList();
                if (mem.Count == 0)
                {
                    return null;
                }
                var people = Foes(c).SelectMany(f => FactionLife.Members(f).Where(a => c.Open(a))).Concat(c.PeopleNear().Where(c.Outlaw))
                                    .Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16).Distinct().OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID);
                foreach (var t in people.Take(120))
                {
                    var deed = Deed(t);
                    if (deed == null)
                    {
                        continue;
                    }
                    var at = At(t);
                    var m = mem.Where(x => FactionLife.Tiles(At(x), at) <= 3).OrderBy(x => FactionLife.Tiles(At(x), at)).ThenBy(x => x.ID).FirstOrDefault();
                    if (m == null)
                    {
                        continue;
                    }
                    var head = HeadOf(at);
                    if (head != null && (head == t || !head.IsAlive || head.Bound || At(head) != at || !QuestLocate.Reachable(head) || c.Party.Contains(head)))
                    {
                        head = null;
                    }
                    var tf = FactionLife.FactionOf(t);
                    bool theirs = Foe(c, tf);
                    var leg = new Leg { PlaceId = at.ID, TwistId = theirs ? "theirs" : "outlaw" }.Set("target", t).Set("member", m);
                    if (head != null)
                    {
                        leg.Set("head", head);
                    }
                    if (theirs)
                    {
                        leg.Set("faction", tf);
                    }
                    Tell(leg, Loc.T("drift.adv.the_blame.title", ("member", m.Name)),
                        Loc.T("drift.adv.the_blame.0", ("member", m.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.the_blame.why"),
                        Loc.T("drift.adv.the_blame.1", ("name", t.Name), ("deed", deed), ("theirs", theirs ? "yes" : "no"), ("faction", tf?.Name ?? ""), ("member", First(m))),
                        Loc.T("drift.adv.the_blame.2", ("place", at.Name), ("first", First(t)), ("head", head?.Name ?? ""), ("hashead", head != null ? "yes" : "no"), ("member", First(m)), ("sex", t.Sex)) + Detour(c, at));
                    string journal = Loc.T("drift.adv.the_blame.journal", ("name", t.Name), ("place", at.Name), ("member", First(m)));
                    string done = Loc.T("drift.adv.the_blame.done", ("member", First(m)));
                    var st = head != null ? Scene(Step("capture", "hand", journal, done)).Ent("target", t).Ent("bring", head) : Scene(Step("subdue", "catch", journal, done)).Ent("target", t);
                    st.Guard("knowingguards", ("count", "1"));
                    st.Or(Step("confront", "prove", null, null).Ent("target", t).Ent("other", m).Val("demand", "pay"));
                    if (head != null)
                    {
                        st.Or(Step("give", "pay", null, null).Ent("to", head).Val("type", "fragment").Val("count", "3"));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_blame.arrive", ("member", First(m))), "target");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "prove")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "pay")
                {
                    yield return "store";
                    yield return "potion:potion of mending";
                }
                else
                {
                    yield return "gear:target";
                    yield return "soul";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "prove" => Loc.En("eighth_adventures.made_own_up_to_what_was", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name)),
                "pay" => Loc.En("eighth_adventures.paid_for_the_blame_on_to", ("architect", leg.Get<Architect>("member")?.Name)),
                _ => Loc.En("eighth_adventures.handed_over_who_did_what_was", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name)),
            };
        }

        // 33. The Bribe · M · gentle

        public sealed class TheBribe : Adventure
        {
            public override string Id => "the_bribe";
            public override int Number => 33;
            public override string Roles => "M";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                if (c.Giver == null || At(c.Giver) == null)
                {
                    return null;
                }
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && c.W.SettlementTypes.Contains(l.Type)).Take(20))
                {
                    var head = HeadOf(l);
                    if (!c.Open(head) || !c.Humanoid(head) || !c.Fair(head) || At(head) != l)
                    {
                        continue;
                    }
                    bool owes = head.Debts.Any(d => c.MemberIds.Contains(d.Creditor) || d.Creditor == c.Giver.ID);
                    string twist = owes ? "owes" : head.Reputation > 30 ? "honest" : "greedy";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("head", head).Set("place", l);
                    Tell(leg, Loc.T("drift.adv.the_bribe.title", ("name", head.Name)),
                        Loc.T("drift.adv.the_bribe.0", ("name", head.Name), ("place", l.Name)) + " " + Why(c, "drift.adv.the_bribe.why"),
                        Loc.T("drift.adv.the_bribe.1", ("first", First(head)), ("twist", twist), ("giver", First(c.Giver)), ("sex", head.Sex)),
                        Loc.T("drift.adv.the_bribe.2", ("place", l.Name), ("first", First(head)), ("sex", head.Sex)) + Detour(c, l));
                    var st = Scene(Step("give", "pay", Loc.T("drift.adv.the_bribe.journal", ("name", head.Name), ("place", l.Name)), Loc.T("drift.adv.the_bribe.done", ("place", l.Name))))
                        .Ent("to", head).Val("type", "fragment").Val("count", "3").GuardAs("confront").Guard("knowingguards", ("count", "1"));
                    st.Or(Step("persuade", "talk", null, null).Ent("target", head).Val("ask", "let_pass"))
                      .Or(Step("confront", "shame", null, null).Ent("target", head).Ent("other", c.Giver).Val("demand", owes ? "pay" : "leave"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "head", Loc.T("drift.adv.the_bribe.arrive", ("first", First(head)), ("twist", twist)), "head");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "pay")
                {
                    yield return "soul";
                    yield return "potion:potion of shadows";
                }
                else if (way == "talk")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "pay" => Loc.En("eighth_adventures.paid_of_to_let_them_pass", ("architect", leg.Get<Architect>("head")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                "talk" => Loc.En("eighth_adventures.talked_of_into_letting_them_pass", ("architect", leg.Get<Architect>("head")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                _ => Loc.En("eighth_adventures.shamed_of_in_front_of_everyone", ("architect", leg.Get<Architect>("head")?.Name), ("location", leg.Get<Location>("place")?.Name)),
            };
        }

        // 34. The Rival Recruiter · M

        public sealed class RivalRecruiter : Adventure
        {
            public override string Id => "rival_recruiter";
            public override int Number => 34;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var core = FactionLife.Core(foe);
                    foreach (var t in FactionLife.Members(foe).Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Age >= 16 && At(a) != core && c.W.SettlementTypes.Contains(At(a).Type))
                                                             .OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID).Take(10))
                    {
                        var at = At(t);
                        var recruit = Here(c, at).Where(a => a != t && a.Age >= 16 && a.Age <= 35 && FactionLife.FactionOf(a) == null).OrderBy(a => a.Wealth).ThenBy(a => a.ID).FirstOrDefault();
                        if (recruit == null)
                        {
                            continue;
                        }
                        var aim = Aim(c, foe, at);
                        string twist = recruit.Wealth <= 0 ? "desperate" : "plain";
                        var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("recruit", recruit).Set("faction", foe);
                        if (aim != null)
                        {
                            leg.Set("aim", aim);
                        }
                        Tell(leg, Loc.T("drift.adv.rival_recruiter.title", ("faction", foe.Name), ("place", at.Name)),
                            Loc.T("drift.adv.rival_recruiter.0", ("faction", foe.Name), ("place", at.Name), ("name", t.Name)) + " " + Why(c, "drift.adv.rival_recruiter.why"),
                            Loc.T("drift.adv.rival_recruiter.1", ("first", First(t)), ("recruit", recruit.Name), ("twist", twist), ("sex", recruit.Sex)),
                            Loc.T("drift.adv.rival_recruiter.2", ("place", at.Name), ("first", First(t)), ("recruit", First(recruit)), ("sex", t.Sex)) + Detour(c, at));
                        var st = Scene(Step("subdue", "run_off", Loc.T("drift.adv.rival_recruiter.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.rival_recruiter.done", ("faction", foe.Name), ("place", at.Name))))
                            .Ent("target", t).Guard("knowingguards", ("count", "1"));
                        st.Or(Step("confront", "warn", null, null).Ent("target", t).Ent("other", recruit).Val("demand", "leave"))
                          .Or(Step("persuade", "outtalk", null, null).Ent("target", recruit).Ent("other", t).Val("ask", "stop_following"));
                        leg.Steps.Add(st);
                        Reveal(leg, "done", null, aim != null ? Loc.T("drift.adv.rival_recruiter.sent", ("aim", aim.Name), ("faction", foe.Name)) : Loc.T("drift.adv.rival_recruiter.sent_none", ("faction", foe.Name)), null, aim != null ? "lead:aim" : null);
                        return leg;
                    }
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "warn")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
                else if (way == "outtalk")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of mending";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "warn" => Loc.En("eighth_adventures.warned_of_off_a_recruit", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "outtalk" => Loc.En("eighth_adventures.talked_out_of_joining", ("architect", leg.Get<Architect>("recruit")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("eighth_adventures.ran_of_out_of_town", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
            };
        }

        // 35. The Restless Dead · M

        public sealed class RestlessDead : Adventure
        {
            public override string Id => "restless_dead";
            public override int Number => 35;
            public override string Roles => "M";
            static readonly HashSet<string> Raisers = new() { "necromancer", "warlock", "sorcerer" };

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var tomb in c.PlacesNear().Where(l => l.Type == "tomb" && c.Near(l) && c.SafeAt(l)).Take(6))
                    foreach (var s in tomb.AllStructures.Where(s => s != null && !s.Burned && (c.J == null || !c.J.Used.Contains(s.ID))).OrderBy(s => s.ID))
                    {
                        var stone = s.HistoricalObjects.Where(o => o?.Name != null && o.Name.StartsWith((Loc.En("first_adventures.the_headstone_of") + " ")) && (c.J == null || !c.J.Used.Contains(o.ID))).OrderBy(o => o.ID).FirstOrDefault();
                        if (stone == null)
                        {
                            continue;
                        }
                        string dead = stone.Name.Substring((Loc.En("first_adventures.the_headstone_of") + " ").Length);
                        var raiser = c.PeopleNear(tomb, 2).Where(a => c.Humanoid(a) && c.Fair(a) && Raisers.Contains(a.Profession ?? "")).OrderBy(a => a.ID).FirstOrDefault();
                        string twist = raiser != null ? "raised" : "walk";
                        var leg = new Leg { PlaceId = tomb.ID, TwistId = twist }.Set("tomb", tomb).Set("crypt", s).Set("stone", stone);
                        if (raiser != null)
                        {
                            leg.Set("raiser", raiser);
                        }
                        Tell(leg, Loc.T("drift.adv.restless_dead.title", ("tomb", tomb.Name)),
                            Loc.T("drift.adv.restless_dead.0", ("tomb", tomb.Name), ("dead", dead)) + " " + Why(c, "drift.adv.restless_dead.why"),
                            Loc.T("drift.adv.restless_dead.1", ("dead", dead), ("epitaph", stone.Description ?? ""), ("raiser", raiser?.Name ?? ""), ("raised", raiser != null ? "yes" : "no"), ("place", raiser != null ? At(raiser)?.Name ?? "" : "")),
                            Loc.T("drift.adv.restless_dead.2", ("tomb", tomb.Name), ("dead", dead)) + Detour(c, tomb));
                        var st = Scene(Step("clear", "destroy", Loc.T("drift.adv.restless_dead.journal", ("tomb", tomb.Name)), Loc.T("drift.adv.restless_dead.done", ("tomb", tomb.Name), ("dead", dead))))
                            .Ent("structure", s).Guard("beasts", ("count", c.Gentle ? "1" : "2"));
                        if (raiser != null)
                        {
                            st.Guard("knowingguards", ("count", "1"));
                        }
                        st.Or(Step("act", "tend", null, null).Ent("target", stone).Val("how", "clean"))
                          .Or(Step("act", "bind", null, null).Ent("target", s).Val("how", "raise_dead"));
                        leg.Steps.Add(st);
                        Reveal(leg, "examine", "stone", Loc.T("drift.adv.restless_dead.epitaph", ("epitaph", string.IsNullOrWhiteSpace(stone.Description) ? dead : stone.Description)));
                        Reveal(leg, "arrive", null, Loc.T("drift.adv.restless_dead.arrive", ("dead", dead)));
                        return leg;
                    }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "tend")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "bind")
                {
                    yield return "spell";
                    yield return "potion:potion of shadows";
                }
                else
                {
                    yield return "imbued";
                    yield return "soul";
                }
            }

            public override string History(Leg leg)
            {
                string dead = leg.Get<Object>("stone")?.Name?.Replace((Loc.En("first_adventures.the_headstone_of") + " "), "") ?? Loc.En("eighth_adventures.the_dead");
                return leg.WayUsed switch
                {
                    "tend" => Loc.En("eighth_adventures.laid_to_rest_at", ("dead", dead), ("location", leg.Get<Location>("tomb")?.Name)),
                    "bind" => Loc.En("eighth_adventures.bound_the_restless_dead_of_to", ("location", leg.Get<Location>("tomb")?.Name)),
                    _ => Loc.En("eighth_adventures.put_down_the_dead_that_walked", ("location", leg.Get<Location>("tomb")?.Name)),
                };
            }
        }

        // 37. The Cursed Thing · M

        public sealed class CursedThing : Adventure
        {
            public override string Id => "cursed_thing";
            public override int Number => 37;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(25))
                    foreach (var s in l.AllStructures.Where(s => s != null && !s.Burned).OrderBy(s => s.ID))
                    {
                        var o = s.HistoricalObjects.Where(x => x != null && (x.Provenance?.Count ?? 0) >= 2 && x.Imbuements.Count > 0 && QuestGen.Free(x) && x.Weight <= RecoverObjective.CarryLimit
                                                             && (c.J == null || !c.J.Used.Contains(x.ID)) && QuestLocate.Item(x).At == l)
                                    .OrderByDescending(x => x.Provenance.Count).ThenBy(x => x.ID).FirstOrDefault();
                        if (o == null)
                        {
                            continue;
                        }
                        var keeper = s.Owner as Architect;
                        if (keeper != null && (!c.Open(keeper) || !c.Humanoid(keeper) || At(keeper) != l))
                        {
                            keeper = null;
                        }
                        string twist = keeper != null ? "kept" : "forgotten";
                        var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("item", o).Set("house", s);
                        if (keeper != null)
                        {
                            leg.Set("keeper", keeper);
                        }
                        string item = ItemName(o), hn = s.Called();
                        string past = o.Provenance.First().Trim();
                        if (past.StartsWith("("))
                        {
                            int close = past.IndexOf(')');
                            if (close > 0)
                            {
                                past = past.Substring(close + 1).Trim();
                            }
                        }
                        Tell(leg, Loc.T("drift.adv.cursed_thing.title", ("item", item)),
                            Loc.T("drift.adv.cursed_thing.0", ("item", item), ("house", hn), ("place", l.Name)) + " " + Why(c, "drift.adv.cursed_thing.why"),
                            Loc.T("drift.adv.cursed_thing.1", ("item", item), ("past", past.TrimEnd('.')), ("n", o.Provenance.Count), ("keeper", keeper?.Name ?? ""), ("kept", keeper != null ? "yes" : "no")),
                            Loc.T("drift.adv.cursed_thing.2", ("house", hn), ("place", l.Name), ("item", item), ("keeper", keeper != null ? First(keeper) : ""), ("kept", keeper != null ? "yes" : "no")) + Detour(c, l));
                        var st = Scene(Step("recover", "take", Loc.T("drift.adv.cursed_thing.journal", ("item", item), ("house", hn), ("place", l.Name)), Loc.T("drift.adv.cursed_thing.done", ("item", item))))
                            .Ent("item", o).Guard("knowingguards", ("count", "1"));
                        if (!c.Gentle)
                        {
                            st.Guard("traps", ("count", "1"));
                        }
                        if (keeper != null)
                        {
                            st.Or(Step("persuade", "talk", null, null).Ent("target", keeper).Ent("item", o).Val("ask", "hand_over_key"));
                        }
                        leg.Steps.Add(st);
                        Reveal(leg, "examine", "item", Loc.T("drift.adv.cursed_thing.examine", ("item", item), ("n", o.Provenance.Count)));
                        return leg;
                    }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "skill";
                    yield return "soul";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "talk"
                ? Loc.En("eighth_adventures.was_handed_by_curse_and_all", ("itemName", ItemName(leg.Get<Object>("item"))), ("architect", leg.Get<Architect>("keeper")?.Name))
                : Loc.En("eighth_adventures.took_from_curse_and_all", ("itemName", ItemName(leg.Get<Object>("item"))), ("called", leg.Get<Structure>("house")?.Called()));
        }

        // 39. The Divided Town · M

        public sealed class DividedTown : Adventure
        {
            public override string Id => "divided_town";
            public override int Number => 39;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && c.W.SettlementTypes.Contains(l.Type)).Take(20))
                {
                    var head = HeadOf(l);
                    if (!c.Open(head) || !c.Humanoid(head) || !c.Fair(head) || At(head) != l)
                    {
                        continue;
                    }
                    var other = Here(c, l).Where(a => a != head && a.Age >= 16 && c.Fair(a) && (a.RivalIds.Contains(head.ID) || head.RivalIds.Contains(a.ID) || a.Grievances.Any(g => g.Item1 == head.ID) || head.Grievances.Any(g => g.Item1 == a.ID)))
                                          .OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (other == null)
                    {
                        continue;
                    }
                    var hf = FactionLife.FactionOf(head); var of = FactionLife.FactionOf(other);
                    string twist = Foe(c, hf) ? "head_theirs" : Foe(c, of) ? "other_theirs" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("head", head).Set("challenger", other).Set("place", l);
                    Tell(leg, Loc.T("drift.adv.divided_town.title", ("place", l.Name)),
                        Loc.T("drift.adv.divided_town.0", ("place", l.Name), ("head", head.Name), ("other", other.Name)) + " " + Why(c, "drift.adv.divided_town.why"),
                        Loc.T("drift.adv.divided_town.1", ("head", First(head)), ("other", First(other)), ("twist", twist), ("faction", (twist == "head_theirs" ? hf : of)?.Name ?? "")),
                        Loc.T("drift.adv.divided_town.2", ("place", l.Name), ("head", First(head)), ("other", First(other))) + Detour(c, l));
                    var st = Scene(Step("subdue", "for_head", Loc.T("drift.adv.divided_town.journal", ("place", l.Name), ("head", First(head)), ("other", First(other))), Loc.T("drift.adv.divided_town.done", ("place", l.Name))))
                        .Ent("target", other).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("subdue", "for_other", null, null).Ent("target", head))
                      .Or(Step("persuade", "peace", null, null).Ent("target", head).Ent("other", other).Val("ask", "make_peace"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "challenger", Loc.T("drift.adv.divided_town.arrive", ("head", First(head))), "challenger");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "for_head")
                {
                    yield return "gear:challenger";
                    yield return "soul";
                }
                else if (way == "for_other")
                {
                    yield return "gear:head";
                    yield return "soul";
                }
                else if (way == "peace")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "for_head" => Loc.En("eighth_adventures.beat_for_of", ("architect", leg.Get<Architect>("challenger")?.Name), ("architectB", leg.Get<Architect>("head")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                "for_other" => Loc.En("eighth_adventures.beat_of_for", ("architect", leg.Get<Architect>("head")?.Name), ("location", leg.Get<Location>("place")?.Name), ("architectB", leg.Get<Architect>("challenger")?.Name)),
                _ => Loc.En("eighth_adventures.made_peace_between_and_in", ("architect", leg.Get<Architect>("head")?.Name), ("architectB", leg.Get<Architect>("challenger")?.Name), ("location", leg.Get<Location>("place")?.Name)),
            };
        }

        // 52. The Crystal · F

        public sealed class TheCrystal : Adventure
        {
            public override string Id => "the_crystal";
            public override int Number => 52;
            public override string Roles => "F";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                var leader = FactionLife.Leader(c.F) ?? c.Giver;
                if (leader == null)
                {
                    return null;
                }
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && (l.Type is "lair" or "ruin" or "cave" or "den" or "nest" or "tomb" || c.W.CalamityStructures.Contains(l.Type))).Take(12))
                {
                    var s = l.AllStructures.Where(x => x != null && !x.Burned && x.Block != null && (c.J == null || !c.J.Used.Contains(x.ID))).OrderBy(x => x.ID).FirstOrDefault();
                    if (s == null)
                    {
                        continue;
                    }
                    var old = leader.AssociatedEvents.LastOrDefault(e => e?.Entities != null && e.Entities.Contains(l) && !string.IsNullOrWhiteSpace(e.EventData));
                    string past = old?.EventData?.Trim() ?? "";
                    if (past.StartsWith("("))
                    {
                        int close = past.IndexOf(')');
                        if (close > 0)
                        {
                            past = past.Substring(close + 1).Trim();
                        }
                    }
                    string twist = old != null ? "old" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("place", l).Set("site", s).Set("leader", leader);
                    Tell(leg, Loc.T("drift.adv.the_crystal.title", ("place", l.Name)),
                        Loc.T("drift.adv.the_crystal.0", ("place", l.Name), ("type", l.Type), ("leader", First(leader)), ("old", old != null ? "yes" : "no")) + " " + Why(c, "drift.adv.the_crystal.why"),
                        twist == "old" ? Loc.T("drift.adv.the_crystal.1_old", ("leader", First(leader)), ("past", past.TrimEnd('.')), ("sex", leader.Sex)) : Loc.T("drift.adv.the_crystal.1", ("leader", First(leader)), ("sex", leader.Sex)),
                        Loc.T("drift.adv.the_crystal.2", ("place", l.Name), ("site", s.Called())) + Detour(c, l));
                    var st = Scene(Step("clear", "clear", Loc.T("drift.adv.the_crystal.journal", ("site", s.Called()), ("place", l.Name)), Loc.T("drift.adv.the_crystal.done", ("place", l.Name))))
                        .Ent("structure", s).Guard("beasts", ("count", "2")).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    st.Or(Step("hold", "outlast", null, null).Ent("structure", s).Val("cycles", "900").Val("waves", "3"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", null, Loc.T("drift.adv.the_crystal.arrive", ("place", l.Name)));
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "outlast")
                {
                    yield return "crystal";
                    yield return "soul";
                    yield return "skill";
                }
                else
                {
                    yield return "crystal";
                    yield return "greater";
                    yield return "soul";
                }
            }

            public override LocString Home(DriftState d, Leg leg, Architect by) =>
                Loc.S("drift.adv.the_crystal.home", ("place", Entity.EntityGetOrNull<Location>(leg.PlaceId)?.Name ?? ""), ("old", leg.TwistId == "old" ? "yes" : "no"));

            public override string History(Leg leg) => Loc.En("eighth_adventures.finished_what_was_left_undone_at", ("location", leg.Get<Location>("place")?.Name));
        }
    }
}
