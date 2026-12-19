using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class FourthAdventures
    {
        static IEnumerable<Faction> Foes(StoryCtx c) => c.W.AllFactions.Where(x => (x != null && x != c.F && !x.Dissolved && (x == c.Rival || FactionLife.Positive(x) != FactionLife.Positive(c.F)))).OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID);
        static QuestStep Find(Quest q, string objective) => q.Plan.Steps.FirstOrDefault(s => s.Objective == objective);
        static string Strip(string t)
        {
            t = t.Trim();
            if (t.StartsWith("("))
            {
                int close = t.IndexOf(')');
                if (close > 0)
                {
                    t = t.Substring(close + 1).Trim();
                }
            }
            return t.TrimEnd('.') + ".";
        }

        // 3. The Witness · O · gentle

        public sealed class TheWitness : Adventure
        {
            public override string Id => "the_witness";
            public override int Number => 3;
            public override string Roles => "O";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                var places = c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(20).ToList();
                var byRegion = places.Where(l => l.Region != null).GroupBy(l => l.Region).ToDictionary(g => g.Key, g => g.First());
                foreach (var e in QuestLocate.EventsOfKind("killtarget", "theft", "plunder", "rivaltheft", "kidnaptarget", "razebuilding").Reverse().Take(400))
                {
                    if (string.IsNullOrWhiteSpace(e.EventData) || e.Region == null || !byRegion.TryGetValue(e.Region, out var scene))
                    {
                        continue;
                    }
                    if (!(QuestLocate.Live(e.ActorId) is Architect doer) || !c.Open(doer) || !c.Fair(doer) || !c.Humanoid(doer) || doer.Age < 16)
                    {
                        continue;
                    }
                    var dat = At(doer);
                    var involved = new HashSet<int>((e.Entities ?? new EntityList<Entity>()).Where(x => x != null).Select(x => x.ID)) { doer.ID };
                    // the witness
                    var witness = c.PeopleNear(scene, 0).Concat(c.PeopleNear(dat, 0))
                        .FirstOrDefault(a => !involved.Contains(a.ID) && c.Humanoid(a) && a.Age >= 14 && a != doer && At(a) != null);
                    if (witness == null)
                    {
                        continue;
                    }
                    var wat = At(witness);
                    bool afraid = wat == dat;
                    var leg = new Leg { PlaceId = wat.ID, TwistId = afraid ? "afraid" : "plain" }.Set("witness", witness).Set("target", doer).Set("place", dat);
                    string deed = Strip(e.EventData);
                    Tell(leg, Loc.T("drift.adv.the_witness.title", ("name", witness.Name)),
                        Loc.T("drift.adv.the_witness.0", ("place", scene.Name)) + " " + Why(c, "drift.adv.the_witness.why"),
                        Loc.T("drift.adv.the_witness.1", ("deed", deed), ("name", witness.Name), ("wplace", wat.Name), ("sex", witness.Sex))
                            + (afraid ? " " + Loc.T("drift.adv.the_witness.afraid", ("first", First(witness)), ("sex", witness.Sex)) : ""),
                        Loc.T("drift.adv.the_witness.2", ("first", First(witness)), ("wplace", wat.Name), ("sex", witness.Sex)) + Detour(c, dat));
                    // scene 1: the witness says it out loud (asked, or paid)
                    leg.Steps.Add(Step("persuade", "talk", Loc.T("drift.adv.the_witness.journal", ("name", witness.Name), ("wplace", wat.Name)), Loc.T("drift.adv.the_witness.talked", ("first", First(witness)), ("doer", doer.Name)))
                        .Ent("target", witness).Ent("other", doer).Val("ask", "testify")
                        .Or(Step("give", "pay", null, null).Ent("to", witness).Val("type", "fragment").Val("count", "3")));
                    // scene 2: the one who did it
                    var face = Scene(Step("subdue", "face", Loc.T("drift.adv.the_witness.doer", ("doer", doer.Name), ("place", dat.Name)), Loc.T("drift.adv.the_witness.done", ("doer", First(doer)))))
                        .Ent("target", doer).Guard("knowingguards", ("count", "1"));
                    face.Or(Step("persuade", "exile", null, null).Ent("target", doer).Val("ask", "leave_town"));
                    leg.Steps.Add(face);
                    Reveal(leg, "talk", "witness", Loc.T(afraid ? "drift.adv.the_witness.says_afraid" : "drift.adv.the_witness.says", ("doer", doer.Name), ("place", dat.Name), ("sex", doer.Sex)), "witness");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "exile")
                {
                    yield return "soul";
                    yield return "buried";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of vigor";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("place") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed == "exile"
                ? Loc.En("fourth_adventures.ran_out_of_on_the_word", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("place")?.Name), ("architectB", leg.Get<Architect>("witness")?.Name))
                : Loc.En("fourth_adventures.made_answer_for_an_old_deed", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("witness")?.Name));
        }

        // 7. The Old Map · O · gentle

        public sealed class TheOldMap : Adventure
        {
            public override string Id => "old_map";
            public override int Number => 7;
            public override string Roles => "O";
            public override bool Gentle => true;
            public override Leg Bind(StoryCtx c, string role)
            {
                // anywhere out of town
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && !c.W.SettlementTypes.Contains(l.Type) && !Clearings.Is(l)).Take(12))
                {
                    var blocks = l.Districts[0].DistrictMap.Where(b => b != null && b.Biome != "ocean" && b.Structures.Count == 0).ToList();
                    if (blocks.Count == 0)
                    {
                        continue;
                    }
                    var b = blocks[c.W.rnd.Next(blocks.Count)];
                    var finder = c.PeopleNear(l, 0).FirstOrDefault(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16);
                    string twist = Pick(c, ("buried", true), ("taken", finder != null)) ?? "buried";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("place", l).Set("block", b);
                    if (twist == "taken")
                    {
                        leg.Set("holder", finder);
                    }
                    bool wild = Places.Wild.Contains(l.Type) || Places.Strongholds.Contains(l.Type);
                    Tell(leg, Loc.T("drift.adv.old_map.title", ("place", l.Name)),
                        Loc.T("drift.adv.old_map.0", ("place", l.Name), ("type", l.Type), ("faction", c.F?.Name ?? "")) + " " + Why(c, "drift.adv.old_map.why"),
                        twist == "taken" ? Loc.T("drift.adv.old_map.1_taken", ("name", finder.Name), ("first", First(finder)), ("sex", finder.Sex))
                                         : Loc.T("drift.adv.old_map.1", ("place", l.Name), ("wild", wild ? "yes" : "no")),
                        Loc.T("drift.adv.old_map.2", ("place", l.Name), ("x", b.X), ("z", b.Z), ("taken", twist == "taken" ? "yes" : "no"), ("first", First(finder)), ("sex", finder?.Sex)) + Detour(c, l));
                    var st = Scene(Step("recover", twist == "taken" ? "take" : "dig", Loc.T(twist == "taken" ? "drift.adv.old_map.journal_taken" : "drift.adv.old_map.journal", ("place", l.Name), ("x", b.X), ("z", b.Z), ("first", First(finder))),
                        Loc.T("drift.adv.old_map.done", ("place", l.Name))));
                    if (wild && !c.Gentle)
                    {
                        st.Guard("beasts", ("count", "1")); // (early journeys: one guard, no beasts)
                    }
                    else
                    {
                        st.Guard("knowingguards", ("count", "1"));
                    }
                    if (twist != "taken")
                    {
                        st.Guard("interloper", ("count", c.Gentle ? "2" : "3"));   // others are digging for it too (playtest 12-09)
                    }
                    if (twist == "taken")
                    {
                        st.Or(Step("persuade", "talk", null, null).Ent("target", finder).Val("ask", "hand_over_key"));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "read", "map", Loc.T("drift.adv.old_map.read", ("place", l.Name), ("x", b.X), ("z", b.Z)));
                    return leg;
                }
                return null;
            }

            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var l = leg.Get<Location>("place"); var b = leg.Get<Block>("block");
                if (l == null || b == null || by == null)
                {
                    return false;
                }
                var sheet = c.Core?.HomeCivilization?.CulturalSheet ?? l.HomeCivilization?.CulturalSheet;
                if (sheet == null)
                {
                    return false;
                }
                var map = new Object(null, "scroll", new EntityList<Material>() { sheet }, c.Giver) { Name = Loc.En("fourth_adventures.old_map_of", ("l", l.Name)) };
                map.UpdateNames(true, null, false);
                map.LetterContent = new Letter(c.Giver, by, new TextStorage(Loc.T("drift.adv.old_map.text", ("place", l.Name), ("x", b.X), ("z", b.Z), ("faction", c.F?.Name ?? "")), Color.LightBlue, new EntityList<Entity>()), false);
                map.AddProvenance(Loc.En("fourth_adventures.kept_by_marks_a_cache_at", ("stamp", Event.Stamp()), ("F", c.F?.Name), ("l", l.Name)));
                by.Inventory.Add(map);
                leg.Set("map", map);
                var cache = Journeys.ImbuedItem(null, false, b);
                cache.AddProvenance(Loc.En("fourth_adventures.buried_at_by_long_ago", ("stamp", Event.Stamp()), ("l", l.Name), ("F", c.F?.Name)));
                if (leg.TwistId == "taken" && leg.Get<Architect>("holder") is Architect h && h.IsAlive)
                {
                    h.Inventory.Add(cache);
                }
                else
                {
                    cache.Block = b;
                    b.BuriedObjects.Add(cache);
                }
                QuestLocate.Invalidate();
                leg.Set("item", cache);
                var st = Find(q, "recover");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = cache.ID;
                foreach (var alt in st.Alternatives ?? new List<QuestStep>())
                {
                    if (alt.Objective == "persuade")
                    {
                        alt.Ents["item"] = cache.ID;
                    }
                }
                return true;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "buried";
                }
                else if (way == "fight")
                {
                    yield return "gear:holder";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => Loc.En("fourth_adventures.dug_up_an_old_cache_of", ("location", leg.Get<Location>("place")?.Name));
        }

        // 15. Already Paid · M

        public sealed class AlreadyPaid : Adventure
        {
            public override string Id => "already_paid";
            public override int Number => 15;
            public override string Roles => "M";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                var found = new List<(Architect M, Architect T, string Why, int Rank)>();
                foreach (var m in FactionLife.Members(c.F).Where(m => m != null && m.IsAlive).OrderBy(m => m.ID))
                    foreach (var (oid, why) in m.Grievances)
                    {
                        if (!(QuestLocate.Live(oid) is Architect t) || !c.Open(t) || !c.Humanoid(t) || !c.Fair(t))
                        {
                            continue;
                        }
                        bool old = t.Age >= 55, poor = t.MainHeldObject == null && t.Inventory.Count(i => i != null && i.IsWeapon) == 0;
                        found.Add((m, t, why, (old ? 2 : 0) + (poor ? 1 : 0)));
                    }
                foreach (var (m, t, why, rank) in found.OrderByDescending(x => x.Rank).ThenBy(x => c.Tiles(At(x.T))).ThenBy(x => x.T.ID))
                {
                    var at = At(t);
                    string twist = rank >= 2 ? "old" : rank == 1 ? "poor" : "plain";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("member", m);
                    string grievance = DriftJobs.Grievance(why, t);
                    Tell(leg, Loc.T("drift.adv.already_paid.title", ("name", t.Name)),
                        Loc.T("drift.adv.already_paid.0", ("name", t.Name), ("member", m.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.already_paid.why"),
                        (string.IsNullOrEmpty(grievance) ? Loc.T("drift.adv.already_paid.1_plain", ("member", First(m)), ("sex", m.Sex)) : Loc.T("drift.adv.already_paid.1", ("member", First(m)), ("grievance", grievance)))
                            + " " + Loc.T("drift.adv.already_paid.twist", ("twist", twist), ("first", First(t)), ("sex", t.Sex)),
                        Loc.T("drift.adv.already_paid.2", ("place", at.Name), ("first", First(t)), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "collect", Loc.T("drift.adv.already_paid.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.already_paid.done", ("member", First(m)))))
                        .Ent("target", t).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("persuade", "hear", null, null).Ent("target", t).Val("ask", "share_secret"));
                    leg.Steps.Add(st);
                    // what they know
                    var aim = Foes(c).Select(FactionLife.Core).FirstOrDefault(l => l != null && l != at && l != c.Core && FactionLife.Tiles(at, l) <= Journeys.TilesFor(c.Number) && (c.J == null || !c.J.Visited.Contains(l.ID)));
                    if (aim != null)
                    {
                        leg.Set("aim", aim);
                    }
                    Reveal(leg, "talk", "target", aim != null ? Loc.T("drift.adv.already_paid.says", ("aim", aim.Name)) : Loc.T("drift.adv.already_paid.says_none", ("member", First(m))), "target", aim != null ? "lead:aim" : null);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "hear")
                {
                    yield return "spell";
                    yield return "buried";
                }
                else
                {
                    yield return "gear:target";
                    yield return "soul";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed == "hear"
                ? Loc.En("fourth_adventures.heard_out_who_once_wronged", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name))
                : Loc.En("fourth_adventures.collected_on_s_old_debt_to", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name));
        }

        // 23. The Feast · M

        public sealed class TheFeast : Adventure
        {
            public override string Id => "the_feast";
            public override int Number => 23;
            public override string Roles => "M";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var members = FactionLife.Members(foe).Where(a => a != null && a.IsAlive && !a.Bound).ToList();
                    foreach (var g in members.Where(a => a.HomeStructure != null && !a.HomeStructure.Burned).GroupBy(a => a.HomeStructure).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.ID))
                    {
                        var s = g.Key; var at = s.Block?.District?.Location;
                        if (at == null || !c.Near(at) || !c.SafeAt(at) || (c.J != null && c.J.Used.Contains(s.ID)))
                        {
                            continue;
                        }
                        var host = g.Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a) && At(a) == at).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                        if (host == null)
                        {
                            continue;
                        }
                        var aim = foe.CurrentPlan?.PlanLocation ?? FactionLife.Core(foe);
                        if (aim == null || aim == at || aim == c.Core || FactionLife.Tiles(at, aim) > Journeys.TilesFor(c.Number) || (c.J != null && c.J.Visited.Contains(aim.ID)))
                        {
                            aim = null;
                        }
                        var leg = new Leg { PlaceId = at.ID, TwistId = g.Count() >= 4 ? "crowd" : "small" }.Set("target", host).Set("structure", s).Set("faction", foe);
                        if (aim != null)
                        {
                            leg.Set("aim", aim);
                        }
                        string sName = s.Called();
                        Tell(leg, Loc.T("drift.adv.the_feast.title", ("faction", foe.Name)),
                            Loc.T("drift.adv.the_feast.0", ("faction", foe.Name), ("structure", sName), ("place", at.Name)) + " " + Why(c, "drift.adv.the_feast.why"),
                            Loc.T("drift.adv.the_feast.1", ("name", host.Name), ("n", g.Count()), ("sex", host.Sex)) + (Deed(host) is string deed ? " " + Loc.T("drift.adv.the_feast.deed", ("deed", deed)) : ""),
                            Loc.T("drift.adv.the_feast.2", ("structure", sName), ("first", First(host)), ("sex", host.Sex)) + Detour(c, at));
                        var st = Scene(Step("subdue", "crash", Loc.T("drift.adv.the_feast.journal", ("structure", sName), ("place", at.Name)), Loc.T("drift.adv.the_feast.done", ("faction", foe.Name))))
                            .Ent("target", host).Guard("knowingguards", ("count", "2"), ("plus", "1"));
                        st.Or(Step("perform", "guest", null, null).Ent("structure", s))
                          .Or(Step("peer_at", "listen", null, null).Ent("structure", s));
                        leg.Steps.Add(st);
                        Reveal(leg, "arrive", "target", aim != null ? Loc.T("drift.adv.the_feast.overheard", ("aim", aim.Name), ("faction", foe.Name)) : Loc.T("drift.adv.the_feast.overheard_none", ("faction", foe.Name)), null, aim != null ? "lead:aim" : null);
                        return leg;
                    }
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "guest")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
                else if (way == "listen")
                {
                    yield return "skill";
                    yield return "potion:potion of shadows";
                }
                else
                {
                    yield return "gear:target";
                    yield return "soul";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "guest" => Loc.En("fourth_adventures.sat_at_the_table_of_as", ("faction", leg.Get<Faction>("faction")?.Name)),
                "listen" => Loc.En("fourth_adventures.listened_at_the_walls_of_while", ("called", leg.Get<Structure>("structure")?.Called()), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("fourth_adventures.broke_up_a_feast_of_at", ("faction", leg.Get<Faction>("faction")?.Name), ("called", leg.Get<Structure>("structure")?.Called())),
            };
        }

        // 41. The Watchtower · M · gentle

        public sealed class TheWatchtower : Adventure
        {
            public override string Id => "watchtower";
            public override int Number => 41;
            public override string Roles => "M";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && (Places.Strongholds.Contains(l.Type) || Places.Wild.Contains(l.Type) || c.W.CalamityStructures.Contains(l.Type))).Take(12))
                {
                    var people = l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.IsAlive && !a.Bound && QuestLocate.WhereIs(a) == l).ToList();
                    var lookout = people.Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Age >= 16).OrderBy(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (lookout == null)
                    {
                        continue;
                    }
                    int n = people.Count(a => !c.MemberIds.Contains(a.ID) && !c.Party.Contains(a));
                    var leg = new Leg { PlaceId = l.ID, TwistId = n >= 8 ? "worse" : "plain" }.Set("target", lookout).Set("place", l);
                    Tell(leg, Loc.T("drift.adv.watchtower.title", ("place", l.Name)),
                        Loc.T("drift.adv.watchtower.0", ("place", l.Name), ("type", l.Type)) + " " + Why(c, "drift.adv.watchtower.why"),
                        Loc.T("drift.adv.watchtower.1", ("name", lookout.Name), ("first", First(lookout)), ("sex", lookout.Sex)),
                        Loc.T("drift.adv.watchtower.2", ("place", l.Name), ("first", First(lookout)), ("sex", lookout.Sex)) + Detour(c, l));
                    var st = Scene(Step("subdue", "take", Loc.T("drift.adv.watchtower.journal", ("place", l.Name), ("first", First(lookout))), Loc.T("drift.adv.watchtower.done", ("place", l.Name))))
                        .Ent("target", lookout).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("peer_at", "scout", null, null).Ent("place", l));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "place", Loc.T(n >= 8 ? "drift.adv.watchtower.worse" : "drift.adv.watchtower.seen", ("place", l.Name), ("n", n)));
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "scout")
                {
                    yield return "skill";
                    yield return "potion:potion of shadows";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "scout"
                ? Loc.En("fourth_adventures.looked_over_unseen", ("location", leg.Get<Location>("place")?.Name))
                : Loc.En("fourth_adventures.took_the_lookout_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("place")?.Name));
        }
    }
}
