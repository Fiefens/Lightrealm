using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;
using static Lightrealm.SixthAdventures;

namespace Lightrealm
{
    public static class SeventhAdventures
    {
        static bool Mine(StoryCtx c, Architect x, Architect m) =>
            m.Mother == x || m.Father == x || m.Spouse == x || x.Spouse == m || m.Siblings.Contains(x) || x.Siblings.Contains(m) || x.Mother == m || x.Father == m;
        static IEnumerable<Architect> Here(StoryCtx c, Location l) => c.PeopleNear(l, 0).Where(a => c.Humanoid(a) && QuestLocate.WhereIs(a) == l);

        // 4. The Ledger · O

        public sealed class TheLedger : Adventure
        {
            public override string Id => "the_ledger";
            public override int Number => 4;
            public override string Roles => "O";
            static readonly HashSet<string> Clerks = new() { "trader", "merchant", "scribe", "scholar", "political figure", "luminary" };

            public override Leg Bind(StoryCtx c, string role)
            {
                int reach = Journeys.TilesFor(c.Number);
                foreach (var foe in Foes(c))
                    foreach (var clerk in FactionLife.Members(foe).Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Age >= 16)
                                                                 .OrderByDescending(a => Clerks.Contains(a.Profession ?? "") ? 1 : 0).ThenBy(a => c.Tiles(At(a))).ThenBy(a => a.ID).Take(12))
                    {
                        var house = HouseHere(c, clerk);
                        if (house == null)
                        {
                            continue;
                        }
                        var at = At(clerk);
                        var supplier = c.W.AllLocations.Where(l => l != null && l != at && l != c.Core && l.Districts.Count > 0 && FactionLife.Tiles(at, l) <= reach && c.SafeAt(l) && (c.J == null || !c.J.Visited.Contains(l.ID)))
                                         .SelectMany(l => l.Districts.SelectMany(d => d.DistrictArchitects))
                                         .Where(a => a != null && a.IsAlive && !a.Bound && a.Profession is "trader" or "merchant" && FactionLife.FactionOf(a) != foe && !c.MemberIds.Contains(a.ID) && At(a) != null)
                                         .OrderByDescending(a => a.Wealth).ThenBy(a => a.ID).FirstOrDefault();
                        var aim = supplier != null ? At(supplier) : null;
                        string twist = c.Gentle ? "open" : "locked";
                        var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("clerk", clerk).Set("house", house).Set("faction", foe);
                        if (aim != null)
                        {
                            leg.Set("aim", aim).Set("supplier", supplier);
                        }
                        string hn = house.Called();
                        Tell(leg, Loc.T("drift.adv.the_ledger.title", ("faction", foe.Name)),
                            Loc.T("drift.adv.the_ledger.0", ("faction", foe.Name), ("name", clerk.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.the_ledger.why"),
                            Loc.T("drift.adv.the_ledger.1", ("first", First(clerk)), ("prof", clerk.Profession ?? ""), ("house", hn), ("sex", clerk.Sex)),
                            Loc.T("drift.adv.the_ledger.2", ("house", hn), ("place", at.Name), ("first", First(clerk)), ("locked", twist == "locked" ? "yes" : "no"), ("sex", clerk.Sex)) + Detour(c, at));
                        var st = Scene(Step("recoverdoc", "steal", Loc.T("drift.adv.the_ledger.journal", ("house", hn), ("place", at.Name), ("first", First(clerk))), Loc.T("drift.adv.the_ledger.done", ("faction", foe.Name))))
                            .Guard("knowingguards", ("count", "1"));
                        if (twist == "locked")
                        {
                            st.Guard("lockeddoor");
                        }
                        st.Or(Step("give", "bribe", null, null).Ent("to", clerk).Val("type", "fragment").Val("count", "3"))
                          .Or(Step("capture", "take", null, null).Ent("target", clerk));
                        leg.Steps.Add(st);
                        Reveal(leg, "done", null, aim != null ? Loc.T("drift.adv.the_ledger.names", ("supplier", supplier.Name), ("aim", aim.Name), ("faction", foe.Name)) : Loc.T("drift.adv.the_ledger.names_none", ("faction", foe.Name)), null, aim != null ? "lead:aim" : null);
                        return leg;
                    }
                return null;
            }

            // the ledger itself, in the keeper's house
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var clerk = leg.Get<Architect>("clerk"); var house = leg.Get<Structure>("house"); var foe = leg.Get<Faction>("faction"); var sup = leg.Get<Architect>("supplier"); var aim = leg.Get<Location>("aim");
                if (clerk == null || house == null)
                {
                    return false;
                }
                var doc = Scroll(c, house.Block?.District?.Location, clerk, Loc.En("seventh_adventures.ledger_of", ("clerk", foe?.Name ?? clerk.Name)),
                    Loc.T("drift.adv.the_ledger.text", ("faction", foe?.Name ?? ""), ("supplier", sup?.Name ?? ""), ("aim", aim?.Name ?? ""), ("known", sup != null ? "yes" : "no")));
                return Hide(c, leg, q, house, doc, Loc.En("seventh_adventures.kept_by", ("clerk", clerk.Name)));
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "steal")
                {
                    yield return "skill";
                    yield return "potion:potion of shadows";
                }
                else if (way == "bribe")
                {
                    yield return "soul";
                    yield return "store";
                }
                else
                {
                    yield return "gear:clerk";
                    yield return "soul";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "steal" => Loc.En("seventh_adventures.stole_the_ledger_of_from", ("faction", leg.Get<Faction>("faction")?.Name), ("architect", leg.Get<Architect>("clerk")?.Name)),
                "bribe" => Loc.En("seventh_adventures.paid_for_a_look_at_the", ("architect", leg.Get<Architect>("clerk")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("seventh_adventures.took_who_kept_the_ledger_of", ("architect", leg.Get<Architect>("clerk")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
            };
        }

        // 12. Won't Come Home · M

        public sealed class WontComeHome : Adventure
        {
            public override string Id => "wont_come_home";
            public override int Number => 12;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                var leader = FactionLife.Leader(c.F) ?? c.Giver;
                if (leader == null || c.Giver == null || At(c.Giver) == null)
                {
                    return null;
                }
                var mem = FactionLife.Members(c.F).Where(m => m != null && m.IsAlive && m != leader && m != c.Giver && !c.Party.Contains(m) && c.Humanoid(m) && m.Age >= 16
                                                            && At(m) is Location l && l != c.Core && c.Near(l) && c.SafeAt(l) && QuestLocate.Reachable(m)
                                                            && (c.J == null || !c.J.Used.Contains(m.ID)) && c.D?.RecentPeople?.Contains(m.ID) != true)
                                                 .OrderByDescending(m => m.Bound && m.Master is Architect ? 2 : m.Grievances.Any(g => g.Item1 == leader.ID) ? 1 : 0)
                                                 .ThenBy(m => c.Tiles(At(m))).ThenBy(m => m.ID).ToList();
                foreach (var m in mem.Take(8))
                {
                    var at = At(m);
                    var captor = m.Bound ? m.Master : null;
                    bool held = captor != null && captor.IsAlive && QuestLocate.Reachable(captor);
                    if (m.Bound && !held)
                    {
                        continue;
                    }
                    bool grudge = m.Grievances.Any(g => g.Item1 == leader.ID);
                    string twist = held ? "held" : grudge ? "grudge" : "away";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("member", m);
                    if (held)
                    {
                        leg.Set("captor", captor);
                    }
                    string why = grudge ? DriftJobs.Grievance(m.Grievances.First(g => g.Item1 == leader.ID).Item2, leader) : "";
                    Tell(leg, Loc.T("drift.adv.wont_come_home.title", ("name", m.Name)),
                        Loc.T("drift.adv.wont_come_home.0", ("name", m.Name), ("place", at.Name), ("held", held ? "yes" : "no")) + " " + Why(c, "drift.adv.wont_come_home.why"),
                        twist == "held" ? Loc.T("drift.adv.wont_come_home.1_held", ("first", First(m)), ("captor", captor.Name), ("sex", m.Sex))
                        : twist == "grudge" && !string.IsNullOrEmpty(why) ? Loc.T("drift.adv.wont_come_home.1_grudge", ("first", First(m)), ("leader", First(leader)), ("grievance", why), ("sex", m.Sex))
                        : Loc.T("drift.adv.wont_come_home.1", ("first", First(m)), ("leader", First(leader)), ("sex", m.Sex)),
                        Loc.T(held ? "drift.adv.wont_come_home.2_held" : "drift.adv.wont_come_home.2", ("place", at.Name), ("first", First(m)), ("captor", held ? First(captor) : ""), ("giver", First(c.Giver)), ("sex", m.Sex)) + Detour(c, at));
                    string journal = Loc.T("drift.adv.wont_come_home.journal", ("name", m.Name), ("place", at.Name));
                    string done = Loc.T("drift.adv.wont_come_home.done", ("first", First(m)));
                    QuestStep st;
                    if (held)
                    {
                        st = Scene(Step("free", "free", journal, done)).Ent("captive", m).Guard("knowingguards", ("count", "1"));
                        if (!c.Gentle)
                        {
                            st.Guard("traps", ("count", "1"));
                        }
                        st.Or(Step("persuade", "talk", null, null).Ent("target", captor).Ent("other", m).Val("ask", "release_captive"));
                    }
                    else
                    {
                        st = Scene(Step("confront", "come", journal, done)).Ent("target", m).Val("demand", "come").Guard("knowingguards", ("count", "1"));
                        if (grudge)
                        {
                            st.Or(Step("persuade", "talk", null, null).Ent("target", m).Ent("other", leader).Val("ask", "drop_grudge"));
                        }
                        st.Or(Step("capture", "drag", null, null).Ent("target", m).Ent("bring", c.Giver));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "member", Loc.T("drift.adv.wont_come_home.arrive", ("twist", twist), ("leader", First(leader))), held ? null : "member");
                    return leg;
                }
                return null;
            }

            // freed, told or talked round: they go home on their own
            public override void Done(StoryCtx c, Leg leg, Architect by)
            {
                var m = leg.Get<Architect>("member");
                if (m == null || !m.IsAlive || m.Bound || leg.WayUsed == "drag" || c.Core == null || m.Location == c.Core)
                {
                    return;
                }
                m.NextMigrationLocation = c.Core; m.MigrationReason = Loc.En("seventh_adventures.going_home_to", ("F", c.F?.Name ?? Loc.En("seventh_adventures.my_people")));
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "buried";
                }
                else if (way == "come")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
                else if (way == "drag")
                {
                    yield return "potion:potion of mending";
                    yield return "skill";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override LocString Home(DriftState d, Leg leg, Architect by) =>
                leg.Get<Architect>("member") is Architect m && m.IsAlive ? Loc.S("drift.adv.wont_come_home.home", ("first", First(m)), ("way", leg.WayUsed ?? "")) : null;

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "free" => Loc.En("seventh_adventures.freed_from", ("architect", leg.Get<Architect>("member")?.Name), ("architectB", leg.Get<Architect>("captor")?.Name)),
                "drag" => Loc.En("seventh_adventures.dragged_home", ("architect", leg.Get<Architect>("member")?.Name)),
                _ => Loc.En("seventh_adventures.brought_home", ("architect", leg.Get<Architect>("member")?.Name)),
            };
        }

        // 18. Old Ground · M

        public sealed class OldGround : Adventure
        {
            public override string Id => "old_ground";
            public override int Number => 18;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                var mem = FactionLife.Members(c.F).Where(m => m != null).ToList();
                bool Ours(Architect x) => x != null && (c.MemberIds.Contains(x.ID) || mem.Any(m => Mine(c, x, m)));
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && c.W.SettlementTypes.Contains(l.Type)).Take(20))
                    foreach (var h in l.AllStructures.Where(s => s != null && s.Type == "big house" && !s.Burned && (c.J == null || !c.J.Used.Contains(s.ID))).OrderBy(s => s.ID))
                    {
                        if (!(h.Owner is Architect occ) || !c.Open(occ) || !c.Humanoid(occ) || !c.Fair(occ) || At(occ) != l || Ours(occ))
                        {
                            continue;
                        }
                        var former = h.AssociatedEvents.Where(e => e?.Entities != null && e.Entities.Count > 0).Select(e => e.Entities[0] as Architect).LastOrDefault(x => x != null && x != occ && Ours(x));
                        if (former == null)
                        {
                            continue;
                        }
                        var of = FactionLife.FactionOf(occ);
                        bool theirs = Foe(c, of);
                        bool family = Here(c, l).Any(k => k.Age < 16 && (k.Mother == occ || k.Father == occ));
                        string twist = theirs ? "hideout" : family ? "family" : "plain";
                        var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("occupant", occ).Set("house", h).Set("former", former);
                        if (theirs)
                        {
                            leg.Set("faction", of);
                        }
                        string hn = h.Called();
                        Tell(leg, Loc.T("drift.adv.old_ground.title", ("house", hn)),
                            Loc.T("drift.adv.old_ground.0", ("house", hn), ("place", l.Name), ("former", former.Name)) + " " + Why(c, "drift.adv.old_ground.why"),
                            Loc.T("drift.adv.old_ground.1", ("first", First(occ)), ("name", occ.Name), ("twist", twist), ("faction", of?.Name ?? ""), ("sex", occ.Sex)),
                            Loc.T("drift.adv.old_ground.2", ("place", l.Name), ("house", hn), ("first", First(occ)), ("sex", occ.Sex)) + Detour(c, l));
                        var st = Scene(Step("subdue", "drive", Loc.T("drift.adv.old_ground.journal", ("house", hn), ("place", l.Name), ("first", First(occ))), Loc.T("drift.adv.old_ground.done", ("house", hn))))
                            .Ent("target", occ).Guard("knowingguards", ("count", twist == "hideout" ? "2" : "1"));
                        st.Or(Step("persuade", "talk", null, null).Ent("target", occ).Val("ask", "leave_town"))
                          .Or(Step("give", "buy", null, null).Ent("to", occ).Val("type", "fragment").Val("count", "4"));
                        leg.Steps.Add(st);
                        Reveal(leg, "arrive", "occupant", Loc.T("drift.adv.old_ground.arrive", ("former", First(former)), ("twist", twist)), "occupant");
                        return leg;
                    }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "buried:house";
                    yield return "soul";
                }
                else if (way == "buy")
                {
                    yield return "buried:house";
                    yield return "store";
                }
                else
                {
                    yield return "buried:house";
                    yield return "gear:occupant";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "talk" => Loc.En("seventh_adventures.talked_out_of_the_house_that", ("architect", leg.Get<Architect>("occupant")?.Name), ("architectB", leg.Get<Architect>("former")?.Name)),
                "buy" => Loc.En("seventh_adventures.bought_back_the_house_that_was", ("architect", leg.Get<Architect>("former")?.Name), ("architectB", leg.Get<Architect>("occupant")?.Name)),
                _ => Loc.En("seventh_adventures.drove_out_of_the_house_that", ("architect", leg.Get<Architect>("occupant")?.Name), ("architectB", leg.Get<Architect>("former")?.Name)),
            };
        }

        // 21. The Shrine · M · gentle

        public sealed class TheShrine : Adventure
        {
            public override string Id => "the_shrine";
            public override int Number => 21;
            public override string Roles => "M";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(25))
                {
                    var shrine = l.AllStructures.Where(s => s != null && s.Type == "shrine" && !s.Burned && (c.J == null || !c.J.Used.Contains(s.ID))).OrderBy(s => s.ID).FirstOrDefault();
                    if (shrine == null)
                    {
                        continue;
                    }
                    var keeper = Here(c, l).Where(a => c.Fair(a) && a.Age >= 16 && Foe(c, FactionLife.FactionOf(a))).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    bool defiled = keeper == null && Here(c, l).Any(a => c.Outlaw(a));
                    string twist = keeper != null ? "keeper" : defiled ? "defiled" : "offering";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("shrine", shrine).Set("place", l);
                    if (keeper != null)
                    {
                        leg.Set("keeper", keeper).Set("faction", FactionLife.FactionOf(keeper));
                    }
                    string sn = shrine.Called();
                    Tell(leg, Loc.T("drift.adv.the_shrine.title", ("place", l.Name)),
                        Loc.T("drift.adv.the_shrine.0", ("shrine", sn), ("place", l.Name)) + " " + Why(c, "drift.adv.the_shrine.why"),
                        Loc.T("drift.adv.the_shrine.1", ("twist", twist), ("keeper", keeper?.Name ?? ""), ("faction", FactionLife.FactionOf(keeper)?.Name ?? ""), ("sex", keeper?.Sex ?? "")),
                        Loc.T("drift.adv.the_shrine.2", ("place", l.Name), ("shrine", sn), ("keeper", keeper != null ? First(keeper) : ""), ("kept", keeper != null ? "yes" : "no")) + Detour(c, l));
                    var st = Scene(Step("offer", "offer", Loc.T("drift.adv.the_shrine.journal", ("shrine", sn), ("place", l.Name)), Loc.T("drift.adv.the_shrine.done", ("place", l.Name))))
                        .Ent("place", l).Ent("structure", shrine).GuardAs("recover").Guard("knowingguards", ("count", "1"));
                    st.Or(Step("act", "clean", null, null).Ent("target", shrine).Val("how", "clean"))
                      .Or(Step("act", "curse", null, null).Ent("target", shrine).Val("how", "curse"));
                    if (keeper != null)
                    {
                        st.Or(Step("subdue", "drive", null, null).Ent("target", keeper));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", keeper != null ? "keeper" : null, Loc.T("drift.adv.the_shrine.arrive", ("twist", twist), ("keeper", keeper != null ? First(keeper) : "")), keeper != null ? "keeper" : null);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "offer")
                {
                    yield return "imbued";
                    yield return "potion:potion of mending";
                }
                else if (way == "clean")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
                else if (way == "curse")
                {
                    yield return "spell";
                    yield return "potion:potion of shadows";
                }
                else if (way == "drive")
                {
                    yield return "gear:keeper";
                    yield return "soul";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "clean" => Loc.En("seventh_adventures.cleaned_the_shrine_at", ("location", leg.Get<Location>("place")?.Name)),
                "curse" => Loc.En("seventh_adventures.cursed_the_shrine_at", ("location", leg.Get<Location>("place")?.Name)),
                "drive" => Loc.En("seventh_adventures.drove_away_from_the_shrine_at", ("architect", leg.Get<Architect>("keeper")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                _ => Loc.En("seventh_adventures.made_an_offering_at_the_shrine", ("location", leg.Get<Location>("place")?.Name)),
            };
        }

        // 22. The Broken Works · M

        public sealed class BrokenWorks : Adventure
        {
            public override string Id => "broken_works";
            public override int Number => 22;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var dev in BuiltInConnections.DevicesNear(c.Anchor, c.MaxTiles).Take(20))
                {
                    var at = dev.ConsoleDropLocation;
                    if (!c.Near(at) || !c.SafeAt(at) || (c.J != null && c.J.Used.Contains(dev.ID)))
                    {
                        continue;
                    }
                    var part = MoreSeeds.PartNear(at, c.Anchor);
                    if (part == null)
                    {
                        continue;
                    }
                    string purpose = Devices.Purpose(dev);
                    var breaker = Here(c, at).Where(a => c.Fair(a) && a.Age >= 16 && (Foe(c, FactionLife.FactionOf(a)) || c.Outlaw(a))).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    string twist = breaker != null ? "broken" : "worn";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("device", dev).Set("part", part).Set("place", at);
                    if (breaker != null)
                    {
                        leg.Set("breaker", breaker);
                    }
                    string partName = $"{part.Type} of {part.Materials.FirstOrDefault()?.Name ?? "metal"}";
                    Tell(leg, Loc.T("drift.adv.broken_works.title", ("purpose", purpose), ("place", at.Name)),
                        Loc.T("drift.adv.broken_works.0", ("purpose", purpose), ("place", at.Name)) + " " + Why(c, "drift.adv.broken_works.why"),
                        breaker != null ? Loc.T("drift.adv.broken_works.1_broken", ("purpose", purpose), ("breaker", breaker.Name), ("sex", breaker.Sex)) : Loc.T("drift.adv.broken_works.1", ("purpose", purpose)),
                        Loc.T("drift.adv.broken_works.2", ("place", at.Name), ("purpose", purpose), ("part", partName), ("where", QuestLocate.Where(part)), ("breaker", breaker != null ? First(breaker) : "")) + Detour(c, at));
                    var st = Scene(Step("repair", "repair", Loc.T("drift.adv.broken_works.journal", ("purpose", purpose), ("place", at.Name), ("part", partName)), Loc.T("drift.adv.broken_works.done", ("purpose", purpose))))
                        .Ent("device", dev).Ent("part", part).Val("purpose", purpose).GuardAs("device").Guard("knowingguards", ("count", "1"));
                    if (!c.Gentle)
                    {
                        st.Guard("pylons", ("count", "1"));
                    }
                    st.Or(Step("act", "force", null, null).Ent("target", dev).Val("how", "shove"))
                      .Or(Step("peer_at", "around", null, null).Ent("place", at));
                    if (breaker != null)
                    {
                        st.Or(Step("subdue", "culprit", null, null).Ent("target", breaker));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", breaker != null ? "breaker" : null, Loc.T("drift.adv.broken_works.arrive", ("purpose", purpose), ("breaker", breaker != null ? First(breaker) : ""), ("broken", breaker != null ? "yes" : "no")), breaker != null ? "breaker" : null);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "repair")
                {
                    yield return "skill";
                    yield return "imbued";
                }
                else if (way == "force")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
                else if (way == "around")
                {
                    yield return "skill";
                    yield return "potion:potion of shadows";
                }
                else
                {
                    yield return "gear:breaker";
                    yield return "soul";
                }
            }

            public override string History(Leg leg)
            {
                var dev = leg.Get<Object>("device"); string what = dev != null ? Devices.Purpose(dev) : "device"; string where = leg.Get<Location>("place")?.Name;
                return leg.WayUsed switch
                {
                    "repair" => Loc.En("seventh_adventures.mended_the_at", ("what", what), ("where", where)),
                    "force" => Loc.En("seventh_adventures.forced_the_broken_at", ("what", what), ("where", where)),
                    "around" => Loc.En("seventh_adventures.climbed_around_the_broken_at", ("what", what), ("where", where)),
                    _ => Loc.En("seventh_adventures.caught_who_broke_the_at", ("architect", leg.Get<Architect>("breaker")?.Name), ("what", what), ("where", where)),
                };
            }
        }

        // 24. Sickness · M · gentle

        public sealed class Sickness : Adventure
        {
            public override string Id => "sickness";
            public override int Number => 24;
            public override string Roles => "M";
            public override bool Gentle => true;
            static readonly HashSet<string> Healers = new() { "healer", "druid", "priest", "doctor", "herbalist", "cleric", "alchemist", "monk" };

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && c.W.SettlementTypes.Contains(l.Type)).Take(20))
                {
                    var here = Here(c, l).ToList();
                    var sick = here.Where(a => a.Age >= 12).OrderByDescending(a => JO.Hurt(a) ? 1 : 0).ThenByDescending(a => a.Significant ? 1 : 0).ThenByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (sick == null)
                    {
                        continue;
                    }
                    var healer = here.Where(a => a != sick && Healers.Contains(a.Profession ?? "")).OrderBy(a => a.ID).FirstOrDefault();
                    var beast = c.PlacesNear(l, 2).Where(p => p != l && Places.Wild.Contains(p.Type) && c.Near(p) && c.SafeAt(p))
                                  .SelectMany(p => p.Districts.SelectMany(d => d.DistrictArchitects))
                                  .Where(a => a != null && a.IsAlive && !a.Bound && !a.IsCalamity && !a.Transient && !c.Humanoid(a) && c.Fair(a) && QuestLocate.Reachable(a) && (c.J == null || !c.J.Used.Contains(a.ID)))
                                  .OrderBy(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    var foe = here.FirstOrDefault(a => a != sick && Foe(c, FactionLife.FactionOf(a)));
                    string twist = sick.Significant ? "needed" : foe != null ? "rival" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("sick", sick).Set("place", l);
                    if (healer != null)
                    {
                        leg.Set("healer", healer);
                    }
                    if (beast != null)
                    {
                        leg.Set("beast", beast);
                    }
                    string source = beast != null ? At(beast).Name : "";
                    Tell(leg, Loc.T("drift.adv.sickness.title", ("place", l.Name)),
                        Loc.T("drift.adv.sickness.0", ("place", l.Name), ("name", sick.Name)) + " " + Why(c, "drift.adv.sickness.why"),
                        Loc.T("drift.adv.sickness.1", ("first", First(sick)), ("twist", twist), ("foe", foe?.Name ?? ""), ("faction", FactionLife.FactionOf(foe)?.Name ?? ""), ("sex", sick.Sex)),
                        Loc.T("drift.adv.sickness.2", ("place", l.Name), ("first", First(sick)), ("healer", healer != null ? First(healer) : ""), ("source", source), ("kind", beast?.Race?.Name ?? ""), ("hashealer", healer != null ? "yes" : "no"), ("hassource", beast != null ? "yes" : "no"), ("sex", sick.Sex)) + Detour(c, l));
                    var st = Scene(Step("heal", "heal", Loc.T("drift.adv.sickness.journal", ("name", sick.Name), ("place", l.Name)), Loc.T("drift.adv.sickness.done", ("place", l.Name), ("first", First(sick)))))
                        .Ent("target", sick).Val("sick", "1").GuardAs("free").Guard("knowingguards", ("count", "1"));
                    if (healer != null)
                    {
                        st.Or(Step("give", "healer", null, null).Ent("to", healer).Val("type", "fragment").Val("count", "3"));
                    }
                    if (beast != null)
                    {
                        st.Or(Step("kill", "source", null, null).Ent("target", beast));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "sick", Loc.T("drift.adv.sickness.arrive", ("first", First(sick)), ("sex", sick.Sex)));
                    return leg;
                }
                return null;
            }

            // the healer paid or the source ended: the sickness lifts
            public override void Done(StoryCtx c, Leg leg, Architect by)
            {
                if (leg.WayUsed == "heal" || !(leg.Get<Architect>("sick") is Architect s) || !s.IsAlive)
                {
                    return;
                }
                s.Energy = s.MaxEnergy; s.Bleeding = 0;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "heal")
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
                else if (way == "healer")
                {
                    yield return "store";
                    yield return "potion:potion of mending";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "healer" => Loc.En("seventh_adventures.paid_for_to_be_healed_in", ("architect", leg.Get<Architect>("sick")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                "source" => Loc.En("seventh_adventures.ended_a_sickness_in_at_its", ("location", leg.Get<Location>("place")?.Name)),
                _ => Loc.En("seventh_adventures.healed_in", ("architect", leg.Get<Architect>("sick")?.Name), ("location", leg.Get<Location>("place")?.Name)),
            };
        }

        // 25. The Burning House · M

        public sealed class BurningHouse : Adventure
        {
            public override string Id => "burning_house";
            public override int Number => 25;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var t in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16 && (Foe(c, FactionLife.FactionOf(a)) || c.Outlaw(a))).Take(150))
                {
                    var at = At(t);
                    var tf = FactionLife.FactionOf(t);
                    var victim = Here(c, at).Where(v => v != t && v.Age >= 16 && !Foe(c, FactionLife.FactionOf(v)) && FactionLife.FactionOf(v) != tf && !c.Outlaw(v) && HouseHere(c, v) is Structure h && h.Type is "house" or "big house")
                                            .OrderByDescending(v => v.Significant ? 1 : 0).ThenBy(v => v.ID).FirstOrDefault();
                    if (victim == null)
                    {
                        continue;
                    }
                    var house = HouseHere(c, victim);
                    bool theirs = Foe(c, tf);
                    var leg = new Leg { PlaceId = at.ID, TwistId = theirs ? "theirs" : "outlaw" }.Set("target", t).Set("victim", victim).Set("house", house);
                    if (theirs)
                    {
                        leg.Set("faction", tf);
                    }
                    string hn = house.Called();
                    Tell(leg, Loc.T("drift.adv.burning_house.title", ("place", at.Name)),
                        Loc.T("drift.adv.burning_house.0", ("victim", victim.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.burning_house.why"),
                        Loc.T("drift.adv.burning_house.1", ("name", t.Name), ("theirs", theirs ? "yes" : "no"), ("faction", tf?.Name ?? ""), ("victim", First(victim)), ("sex", t.Sex)),
                        Loc.T("drift.adv.burning_house.2", ("place", at.Name), ("house", hn), ("first", First(t)), ("victim", First(victim)), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "catch", Loc.T("drift.adv.burning_house.journal", ("name", t.Name), ("house", hn), ("place", at.Name)), Loc.T("drift.adv.burning_house.done", ("victim", First(victim)))))
                        .Ent("target", t).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("act", "douse", null, null).Ent("target", house).Val("how", "unflame"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "house", Loc.T("drift.adv.burning_house.arrive", ("house", hn), ("first", First(t))), null, "fire:house");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "douse")
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
                else
                {
                    yield return "gear:target";
                    yield return "soul";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "douse"
                ? Loc.En("seventh_adventures.put_out_the_fire_at_the", ("architect", leg.Get<Architect>("victim")?.Name))
                : Loc.En("seventh_adventures.caught_who_set_fire_to_the", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("victim")?.Name));
        }

        // 30. The Pirate Toll · M (needs a cove)

        public sealed class PirateToll : Adventure
        {
            public override string Id => "pirate_toll";
            public override int Number => 30;
            public override string Roles => "M";
            public override bool Allowed(StoryCtx c) => c.W.AllLocations.Any(l => l != null && l.Type == "cove");

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => l.Type == "cove" && c.Near(l) && c.SafeAt(l)).Take(6))
                {
                    var crew = Here(c, l).Where(a => c.Fair(a) && a.Age >= 16).OrderByDescending(a => a.Level).ThenBy(a => a.ID).ToList();
                    if (crew.Count == 0)
                    {
                        continue;
                    }
                    var cap = crew[0];
                    var mate = crew.Skip(1).OrderByDescending(a => a.Grievances.Any(g => g.Item1 == cap.ID) ? 1 : 0).ThenBy(a => a.ID).FirstOrDefault();
                    var debt = cap.Debts.FirstOrDefault(d => c.MemberIds.Contains(d.Creditor));
                    var creditor = debt.Creditor != 0 ? QuestLocate.Live(debt.Creditor) as Architect : null;
                    if (creditor != null && !creditor.IsAlive)
                    {
                        creditor = null;
                    }
                    bool mutiny = mate != null && mate.Grievances.Any(g => g.Item1 == cap.ID);
                    string twist = creditor != null ? "owes" : mutiny ? "mutiny" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("target", cap).Set("cove", l);
                    if (mate != null)
                    {
                        leg.Set("mate", mate);
                    }
                    if (creditor != null)
                    {
                        leg.Set("creditor", creditor);
                    }
                    Tell(leg, Loc.T("drift.adv.pirate_toll.title", ("cove", l.Name)),
                        Loc.T("drift.adv.pirate_toll.0", ("cove", l.Name), ("name", cap.Name)) + " " + Why(c, "drift.adv.pirate_toll.why"),
                        Loc.T("drift.adv.pirate_toll.1", ("first", First(cap)), ("twist", twist), ("creditor", creditor?.Name ?? ""), ("mate", mate?.Name ?? ""), ("sex", cap.Sex)),
                        Loc.T("drift.adv.pirate_toll.2", ("cove", l.Name), ("first", First(cap)), ("mate", mate != null ? First(mate) : ""), ("crew", mate != null ? "yes" : "no"), ("sex", cap.Sex)) + Detour(c, l));
                    var st = Scene(Step("subdue", "take", Loc.T("drift.adv.pirate_toll.journal", ("name", cap.Name), ("cove", l.Name)), Loc.T("drift.adv.pirate_toll.done", ("cove", l.Name))))
                        .Ent("target", cap).Guard("knowingguards", ("count", "2"));
                    st.Or(Step("give", "pay", null, null).Ent("to", cap).Val("type", "fragment").Val("count", "3"));
                    if (mate != null)
                    {
                        st.Or(Step("persuade", "turn", null, null).Ent("target", mate).Ent("other", cap).Val("ask", "testify"));
                    }
                    if (creditor != null)
                    {
                        st.Or(Step("confront", "debt", null, null).Ent("target", cap).Ent("other", creditor).Val("demand", "pay"));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.pirate_toll.arrive", ("first", First(cap)), ("cove", l.Name)), "target");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "pay")
                {
                    yield return "soul";
                    yield return "store";
                }
                else if (way == "turn")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "debt")
                {
                    yield return "store";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "pay" => Loc.En("seventh_adventures.paid_the_toll_of_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("cove")?.Name)),
                "turn" => Loc.En("seventh_adventures.turned_the_crew_of_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("cove")?.Name)),
                "debt" => Loc.En("seventh_adventures.called_in_what_of_owed", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("cove")?.Name)),
                _ => Loc.En("seventh_adventures.beat_who_held_the_water_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("cove")?.Name)),
            };
        }
    }
}
