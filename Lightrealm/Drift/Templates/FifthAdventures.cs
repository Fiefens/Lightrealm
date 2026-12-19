using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class FifthAdventures
    {
        static bool Foe(StoryCtx c, Faction f) => f != null && f != c.F && !f.Dissolved && (f == c.Rival || FactionLife.Positive(f) != FactionLife.Positive(c.F));
        static IEnumerable<Faction> Foes(StoryCtx c) => c.W.AllFactions.Where(x => Foe(c, x)).OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID);
        static QuestStep Find(Quest q, string objective) => q.Plan.Steps.FirstOrDefault(s => s.Objective == objective);

        // A scroll (English name: item names are game data)
        static Object Scroll(StoryCtx c, Location where, Architect from, string name, string text)
        {
            var sheet = where?.HomeCivilization?.CulturalSheet ?? c.Core?.HomeCivilization?.CulturalSheet;
            if (sheet == null)
            {
                return null;
            }
            var doc = new Object(null, "scroll", new EntityList<Material>() { sheet }, from) { Name = name };
            doc.UpdateNames(true, null, false);
            doc.LetterContent = new Letter(from, from, new TextStorage(text, Color.LightBlue, new EntityList<Entity>()), false);
            return doc;
        }

        // 19. The Toll · M · gentle

        public sealed class TheToll : Adventure
        {
            public override string Id => "the_toll";
            public override int Number => 19;
            public override string Roles => "M";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(10))
                {
                    var keeper = c.PeopleNear(l, 0).Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 18 && At(a) == l)
                                  .OrderByDescending(a => Foe(c, FactionLife.FactionOf(a)) ? 1 : 0).ThenByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (keeper == null)
                    {
                        continue;
                    }
                    var theirs = FactionLife.FactionOf(keeper);
                    bool orders = Foe(c, theirs);
                    bool grudge = c.Giver != null && keeper.Grievances.Any(g => g.Item1 == c.Giver.ID);
                    string twist = orders ? "orders" : grudge ? "grudge" : "plain";
                    int price = c.Gentle ? 3 : 5;
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("target", keeper).Set("place", l);
                    leg.Vals["meet"] = "target";   // the keeper meets you where you arrive (playtest 12-09)
                    if (orders)
                    {
                        leg.Set("faction", theirs);
                    }
                    Tell(leg, Loc.T("drift.adv.the_toll.title", ("place", l.Name)),
                        Loc.T("drift.adv.the_toll.0", ("place", l.Name), ("name", keeper.Name)) + " " + Why(c, "drift.adv.the_toll.why"),
                        Loc.T("drift.adv.the_toll.1", ("first", First(keeper)), ("n", price), ("sex", keeper.Sex))
                            + (twist == "orders" ? " " + Loc.T("drift.adv.the_toll.orders", ("first", First(keeper)), ("faction", theirs.Name), ("sex", keeper.Sex))
                             : twist == "grudge" ? " " + Loc.T("drift.adv.the_toll.grudge", ("first", First(keeper)), ("giver", First(c.Giver)), ("sex", keeper.Sex)) : ""),
                        Loc.T("drift.adv.the_toll.2", ("place", l.Name), ("first", First(keeper)), ("n", price), ("sex", keeper.Sex)) + Detour(c, l));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.the_toll.journal", ("name", keeper.Name), ("place", l.Name), ("n", price)), Loc.T("drift.adv.the_toll.done", ("place", l.Name))))
                        .Ent("target", keeper).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("give", "pay", null, null).Ent("to", keeper).Val("type", "fragment").Val("count", price.ToString()))
                      .Or(Step("perform", "sing", null, null).Ent("to", keeper))
                      .Or(Step("persuade", "talk", null, null).Ent("target", keeper).Val("ask", "lower_toll"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_toll.arrive", ("first", First(keeper)), ("n", price), ("sex", keeper.Sex)), "target");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "pay")
                {
                    yield return "soul";
                    yield return "buried";
                }
                else if (way == "sing")
                {
                    yield return "skill";
                    yield return "potion:potion of vigor";
                }
                else if (way == "talk")
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "pay" => Loc.En("fifth_adventures.paid_s_toll_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                "sing" => Loc.En("fifth_adventures.sang_their_way_past_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                "talk" => Loc.En("fifth_adventures.talked_out_of_a_toll_at", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                _ => Loc.En("fifth_adventures.fought_past_who_kept_a_toll", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("place")?.Name)),
            };
        }

        // 20. The Locked Room · M

        public sealed class TheLockedRoom : Adventure
        {
            public override string Id => "locked_room";
            public override int Number => 20;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                var people = Foes(c).SelectMany(f => FactionLife.Members(f).Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a)).OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID))
                    .Concat(c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && c.Outlaw(a) && a.Age >= 16));
                foreach (var o in people.Take(80))
                {
                    var at = At(o); var house = o.HomeStructure;
                    if (house == null || house.Burned || house.Block?.District?.Location != at || (c.J != null && c.J.Used.Contains(house.ID)))
                    {
                        continue;
                    }
                    var theirs = FactionLife.FactionOf(o);
                    var aim = theirs != null ? FactionLife.Core(theirs) : null;
                    if (aim == null || aim == at || aim == c.Core || FactionLife.Tiles(at, aim) > Journeys.TilesFor(c.Number) || (c.J != null && c.J.Visited.Contains(aim.ID)))
                    {
                        aim = null;
                    }
                    var leg = new Leg { PlaceId = at.ID, TwistId = theirs != null ? "faction" : "outlaw" }.Set("owner", o).Set("house", house);
                    if (theirs != null)
                    {
                        leg.Set("faction", theirs);
                    }
                    if (aim != null)
                    {
                        leg.Set("aim", aim);
                    }
                    string hn = house.Called();
                    Tell(leg, Loc.T("drift.adv.locked_room.title", ("house", hn)),
                        Loc.T("drift.adv.locked_room.0", ("name", o.Name), ("house", hn), ("place", at.Name)) + " " + Why(c, "drift.adv.locked_room.why"),
                        (theirs != null ? Loc.T("drift.adv.locked_room.1", ("first", First(o)), ("faction", theirs.Name), ("sex", o.Sex)) : Loc.T("drift.adv.locked_room.1_outlaw", ("first", First(o)), ("sex", o.Sex)))
                            + (Deed(o) is string deed ? " " + Loc.T("drift.adv.locked_room.deed", ("deed", deed), ("first", First(o))) : ""),
                        Loc.T("drift.adv.locked_room.2", ("house", hn), ("first", First(o)), ("sex", o.Sex)) + Detour(c, at));
                    var st = Scene(Step("recoverdoc", "break", Loc.T("drift.adv.locked_room.journal", ("house", hn), ("place", at.Name), ("first", First(o))), Loc.T("drift.adv.locked_room.done", ("first", First(o)))))
                        .Guard("lockeddoor").Guard("knowingguards", ("count", "1"));
                    if (!c.Gentle)
                    {
                        st.Guard("traps", ("count", "1"));
                    }
                    st.Or(Step("persuade", "talk", null, null).Ent("target", o).Val("ask", "hand_over_key"));
                    leg.Steps.Add(st);
                    Reveal(leg, "read", "item", aim != null ? Loc.T("drift.adv.locked_room.read", ("aim", aim.Name), ("faction", theirs.Name)) : Loc.T("drift.adv.locked_room.read_none", ("first", First(o))), null, aim != null ? "lead:aim" : null);
                    return leg;
                }
                return null;
            }

            // the accounts, in the owner's house
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var o = leg.Get<Architect>("owner"); var house = leg.Get<Structure>("house"); var aim = leg.Get<Location>("aim");
                if (o == null || house == null)
                {
                    return false;
                }
                var doc = Scroll(c, house.Block?.District?.Location, o, Loc.En("fifth_adventures.accounts_of", ("o", o.Name)),
                    Loc.T("drift.adv.locked_room.text", ("aim", aim?.Name ?? ""), ("faction", leg.Get<Faction>("faction")?.Name ?? ""), ("first", First(o)), ("known", aim != null ? "yes" : "no")));
                if (doc == null)
                {
                    return false;
                }
                doc.AddProvenance(Loc.En("fifth_adventures.kept_by_under_lock", ("stamp", Event.Stamp()), ("o", o.Name)));
                house.HistoricalObjects.Add(doc);
                QuestLocate.Invalidate();
                leg.Set("item", doc);
                var st = Find(q, "recoverdoc");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = doc.ID;
                foreach (var alt in st.Alternatives ?? new List<QuestStep>())
                {
                    if (alt.Objective == "persuade")
                    {
                        alt.Ents["item"] = doc.ID;
                    }
                }
                return true;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "spell";
                }
                else if (way == "fight")
                {
                    yield return "gear:owner";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "store";
                    yield return "potion:potion of shadows";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => Loc.En("fifth_adventures.read_the_locked_up_accounts_of", ("architect", leg.Get<Architect>("owner")?.Name));
        }

        // 26. The Duel · M

        public sealed class TheDuel : Adventure
        {
            public override string Id => "the_duel";
            public override int Number => 26;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var boss = FactionLife.Leader(foe);
                    var t = FactionLife.Members(foe).Where(a => a != boss && c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Age >= 16 && a.Age < 60)
                              .OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (t == null)
                    {
                        continue;
                    }
                    var at = At(t);
                    bool reluctant = boss != null && t.Grievances.Any(g => g.Item1 == boss.ID);
                    bool hurt = t.Energy < t.MaxEnergy * 0.7m || t.Bleeding > 0;
                    string twist = reluctant ? "reluctant" : hurt ? "hurt" : "fair";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("faction", foe);
                    if (reluctant)
                    {
                        leg.Set("boss", boss);
                    }
                    Tell(leg, Loc.T("drift.adv.the_duel.title", ("name", t.Name)),
                        Loc.T("drift.adv.the_duel.0", ("name", t.Name), ("faction", foe.Name), ("place", at.Name), ("sex", t.Sex)) + " " + Why(c, "drift.adv.the_duel.why"),
                        (Deed(t) is string deed ? Loc.T("drift.adv.the_duel.1", ("first", First(t)), ("deed", deed)) : Loc.T("drift.adv.the_duel.1_none", ("first", First(t)), ("sex", t.Sex)))
                            + (twist == "reluctant" ? " " + Loc.T("drift.adv.the_duel.reluctant", ("first", First(t)), ("boss", boss.Name), ("sex", t.Sex)) : ""),
                        Loc.T("drift.adv.the_duel.2", ("place", at.Name), ("first", First(t)), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.the_duel.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.the_duel.done", ("first", First(t)))))
                        .Ent("target", t).Guard("knowingguards", ("count", "2"), ("plus", "1"));
                    st.Or(Step("duel", "duel", null, null).Ent("target", t))
                      .Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", reluctant ? "step_down" : "let_pass"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T(twist == "hurt" ? "drift.adv.the_duel.arrive_hurt" : "drift.adv.the_duel.arrive", ("first", First(t)), ("sex", t.Sex)), "target");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "duel")
                {
                    yield return "gear:target";
                    yield return "greater";
                }
                else if (way == "talk")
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

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "duel" => Loc.En("fifth_adventures.beat_of_one_on_one", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "talk" => Loc.En("fifth_adventures.talked_their_way_past_of", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("fifth_adventures.fought_past_of_and_their_friends", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
            };
        }

        // 45. The Standard · F

        public sealed class TheStandard : Adventure
        {
            public override string Id => "the_standard";
            public override int Number => 45;
            public override string Roles => "F";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var members = FactionLife.Members(foe).Where(a => a != null && a.IsAlive).ToList();
                    // carried: a banner a member holds (WarSim standards taken in battle)
                    var bearer = members.Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Inventory.Any(o => o?.Type == "banner" && QuestGen.Free(o)))
                                        .OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID).FirstOrDefault();
                    Leg leg = null; Location at = null;
                    if (bearer != null)
                    {
                        at = At(bearer);
                        var flag = bearer.Inventory.First(o => o?.Type == "banner" && QuestGen.Free(o));
                        leg = new Leg { PlaceId = at.ID, TwistId = "trophy" }.Set("holder", bearer).Set("item", flag).Set("faction", foe);
                    }
                    else
                    {
                        // hung: in their house (a loose faction's) or their leader's home
                        var boss = FactionLife.Leader(foe);
                        var house = (boss != null ? FactionLife.HouseOf(boss) ?? boss.HomeStructure : null);
                        at = house?.Block?.District?.Location;
                        if (house == null || house.Burned || at == null || !c.Near(at) || !c.SafeAt(at) || (c.J != null && c.J.Used.Contains(house.ID)))
                        {
                            continue;
                        }
                        leg = new Leg { PlaceId = at.ID, TwistId = "hung" }.Set("structure", house).Set("faction", foe);
                        var keeper = members.Where(a => a.HomeStructure == house && c.Open(a) && c.Humanoid(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                        if (keeper != null)
                        {
                            leg.Set("holder", keeper);
                        }
                    }
                    if (at == null || !c.Near(at) || !c.SafeAt(at))
                    {
                        continue;
                    }
                    bool hung = leg.TwistId == "hung";
                    var s = leg.Get<Structure>("structure");
                    var h = leg.Get<Architect>("holder");
                    Tell(leg, Loc.T("drift.adv.the_standard.title", ("faction", foe.Name)),
                        Loc.T(hung ? "drift.adv.the_standard.0_hung" : "drift.adv.the_standard.0", ("faction", foe.Name), ("place", at.Name), ("structure", s?.Called() ?? "")) + " " + Why(c, "drift.adv.the_standard.why"),
                        hung ? (h != null ? Loc.T("drift.adv.the_standard.1_hung", ("name", h.Name), ("sex", h.Sex)) : Loc.T("drift.adv.the_standard.1_empty"))
                             : Loc.T("drift.adv.the_standard.1", ("name", h.Name), ("item", leg.Get<Object>("item")?.Name ?? Loc.En("fifth_adventures.the_standard")), ("sex", h.Sex)),
                        Loc.T(hung ? "drift.adv.the_standard.2_hung" : "drift.adv.the_standard.2", ("place", at.Name), ("structure", s?.Called() ?? ""), ("first", First(h)), ("early", c.Gentle ? "yes" : "no"), ("sex", h?.Sex)) + Detour(c, at));
                    var st = Scene(Step("recover", "take", Loc.T("drift.adv.the_standard.journal", ("faction", foe.Name), ("place", at.Name)), Loc.T("drift.adv.the_standard.done", ("faction", foe.Name))))
                        .Guard("knowingguards", ("count", c.Gentle ? "1" : "2"), ("plus", c.Gentle ? "0" : "1"));
                    if (!c.Gentle)
                    {
                        st.Guard(hung ? "lockeddoor" : "traps", hung ? Array.Empty<(string, string)>() : new[] { ("count", "1") });
                    }
                    if (hung)
                    {
                        st.Or(Step("burn_one", "burn", null, null).Ent("structure", s));
                    }
                    else
                    {
                        st.Or(Step("persuade", "talk", null, null).Ent("target", h).Ent("item", leg.Get<Object>("item")).Val("ask", "return_item")); // (a trophy: it isn't theirs)
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", hung ? "structure" : "holder", Loc.T("drift.adv.the_standard.arrive", ("faction", foe.Name)));
                    return leg;
                }
                return null;
            }

            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                if (leg.TwistId != "hung")
                {
                    return true;
                }
                var s = leg.Get<Structure>("structure"); var foe = leg.Get<Faction>("faction");
                if (s == null || foe == null)
                {
                    return false;
                }
                var cloth = s.Block?.District?.Location?.HomeCivilization?.CulturalCloth ?? c.W.Cloths.First();
                var flag = new Object(null, "banner", new EntityList<Material>() { cloth }, FactionLife.Leader(foe)) { Name = Loc.En("fifth_adventures.standard_of", ("foe", foe.Name)) };
                flag.UpdateNames(true, null, false);
                flag.AddProvenance(Loc.En("fifth_adventures.raised_by", ("stamp", Event.Stamp()), ("foe", foe.Name)));
                s.HistoricalObjects.Add(flag);
                QuestLocate.Invalidate();
                leg.Set("item", flag);
                var st = Find(q, "recover");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = flag.ID;
                return true;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "burn")
                {
                    yield return "imbued";
                    yield return "crystal";
                }
                else if (way == "talk")
                {
                    yield return "soul";
                    yield return "crystal";
                }
                else if (way == "fight")
                {
                    yield return "gear:holder";
                    yield return "soul";
                    yield return "crystal";
                }
                else
                {
                    yield return "greater";
                    yield return "soul";
                }
            }

            public override LocString Home(DriftState d, Leg leg, Architect by) =>
                leg.WayUsed is "take" or "fight" or "talk" && leg.Get<Faction>("faction") is Faction f ? Loc.S("drift.adv.the_standard.home", ("faction", f.Name)) : null;

            public override string History(Leg leg) => leg.WayUsed == "burn"
                ? Loc.En("fifth_adventures.burned_the_standard_of_where_it", ("faction", leg.Get<Faction>("faction")?.Name))
                : Loc.En("fifth_adventures.took_the_standard_of", ("faction", leg.Get<Faction>("faction")?.Name));
        }

        // 46. The Rival's Beast · F

        public sealed class TheRivalsBeast : Adventure
        {
            public override string Id => "rivals_beast";
            public override int Number => 46;
            public override string Roles => "F";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var ids = new HashSet<int>(FactionLife.Members(foe).Select(m => m.ID));
                    var core = FactionLife.Core(foe);
                    bool Ok(Architect a) => a != null && a.IsAlive && !a.Bound && !a.IsCalamity && !a.Transient && !c.Humanoid(a) && !c.Party.Contains(a) && QuestLocate.Reachable(a)
                                            && (c.J == null || !c.J.Used.Contains(a.ID)) && c.D?.RecentPeople?.Contains(a.ID) != true && c.Fair(a) && At(a) is Location l && c.Near(l) && c.SafeAt(l);
                    var kept = c.W.AllHistoricalArchitects.Where(a => a?.Master != null && ids.Contains(a.Master.ID) && Ok(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    var beast = kept ?? core?.Districts.SelectMany(d => d.DistrictArchitects).Where(a => Ok(a) && At(a) == core).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (beast == null)
                    {
                        continue;
                    }
                    var at = At(beast);
                    var handler = beast.Master is Architect m && m.IsAlive && !m.Bound && At(m) == at && c.Humanoid(m) ? m : null;
                    string twist = handler != null ? "handler" : beast.Level > c.PartyLevel + 2 ? "big" : "plain";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", beast).Set("faction", foe);
                    if (handler != null)
                    {
                        leg.Set("holder", handler);
                    }
                    string kind = beast.Race?.Name ?? "beast";
                    Tell(leg, Loc.T("drift.adv.rivals_beast.title", ("faction", foe.Name), ("kind", kind)),
                        Loc.T(kept != null ? "drift.adv.rivals_beast.0" : "drift.adv.rivals_beast.0_home", ("faction", foe.Name), ("akind", ("aeiou".Contains(char.ToLower(kind[0])) ? "an " : "a ") + kind), (Loc.En("fifth_adventures.akind"), ("aeiou".Contains(char.ToLower(kind[0])) ? "An " : "A ") + kind), ("place", at.Name), ("master", beast.Master?.Name ?? "")) + " " + Why(c, "drift.adv.rivals_beast.why"),
                        twist == "handler" ? Loc.T("drift.adv.rivals_beast.1_handler", ("kind", kind), ("name", handler.Name), ("sex", handler.Sex))
                        : twist == "big" ? Loc.T("drift.adv.rivals_beast.1_big", ("kind", kind)) : Loc.T("drift.adv.rivals_beast.1", ("kind", kind)),
                        Loc.T("drift.adv.rivals_beast.2", ("place", at.Name), ("kind", kind)) + Detour(c, at));
                    var st = Scene(Step("kill", "slay", Loc.T("drift.adv.rivals_beast.journal", ("kind", kind), ("place", at.Name)), Loc.T("drift.adv.rivals_beast.done", ("faction", foe.Name))))
                        .Ent("target", beast).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    if (!c.Gentle)
                    {
                        st.Guard("traps", ("count", "1"));
                    }
                    st.Or(Step("tame", "tame", null, null).Ent("target", beast));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.rivals_beast.arrive", ("kind", kind)));
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "tame")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else
                {
                    yield return "greater";
                    yield return "crystal";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "tame"
                ? Loc.En("fifth_adventures.tamed_the_that_kept", ("race", leg.Get<Architect>("target")?.Race?.Name ?? "beast"), ("faction", leg.Get<Faction>("faction")?.Name))
                : Loc.En("fifth_adventures.killed_the_that_kept", ("race", leg.Get<Architect>("target")?.Race?.Name ?? "beast"), ("faction", leg.Get<Faction>("faction")?.Name));
        }
    }
}
