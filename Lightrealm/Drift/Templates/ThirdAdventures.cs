using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class ThirdAdventures
    {
        static bool Foe(StoryCtx c, Faction f) => f != null && f != c.F && !f.Dissolved && (f == c.Rival || FactionLife.Positive(f) != FactionLife.Positive(c.F));
        static IEnumerable<Faction> Foes(StoryCtx c) => c.W.AllFactions.Where(x => Foe(c, x)).OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID);

        // A scroll with a letter on it (English name: item names are game data)
        static Object Scroll(StoryCtx c, Location where, Architect from, Entity to, string name, string text)
        {
            var sheet = where?.HomeCivilization?.CulturalSheet ?? c.Core?.HomeCivilization?.CulturalSheet ?? c.Giver?.HomeLocation?.HomeCivilization?.CulturalSheet;
            if (sheet == null)
            {
                return null;
            }
            var doc = new Object(null, "scroll", new EntityList<Material>() { sheet }, from) { Name = name };
            doc.UpdateNames(true, null, false);
            doc.LetterContent = new Letter(from, to, new TextStorage(text, Color.LightBlue, new EntityList<Entity>()), false);
            return doc;
        }

        static QuestStep Find(Quest q, string objective) => q.Plan.Steps.FirstOrDefault(s => s.Objective == objective);

        // 2. Dead Letter · O · gentle

        public sealed class DeadLetter : Adventure
        {
            public override string Id => "dead_letter";
            public override int Number => 2;
            public override string Roles => "O";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var town in c.PlacesNear().Where(l => c.W.SettlementTypes.Contains(l.Type) && c.Near(l) && c.SafeAt(l)).Take(8))
                {
                    var head = town.Government as Architect ?? (town.Government as Group)?.Leader;
                    if (head == null || !c.Open(head) || !c.Humanoid(head) || At(head) != town)
                    {
                        continue;
                    }
                    var thief = Foes(c).SelectMany(f => FactionLife.Members(f).Where(a => c.Open(a) && c.Fair(a) && c.Humanoid(a)))
                        .Concat(c.PeopleNear(town, 3).Where(a => c.Fair(a) && c.Humanoid(a) && c.Outlaw(a) && a.Age >= 16))
                        .Where(a => a != head && FactionLife.Tiles(town, At(a)) <= 3).Distinct()
                        .OrderBy(a => FactionLife.Tiles(town, At(a))).ThenBy(a => a.ID).FirstOrDefault();
                    if (thief == null)
                    {
                        continue;
                    }
                    var tat = At(thief);
                    var theirs = FactionLife.FactionOf(thief);
                    var hf = FactionLife.FactionOf(head);
                    bool cold = Foe(c, hf) || head.Grievances.Any(g => c.MemberIds.Contains(g.Item1));
                    string twist = cold ? "threat" : "offer";
                    var leg = new Leg { PlaceId = town.ID, TwistId = twist }.Set("to", head).Set("town", town).Set("thief", thief);
                    Tell(leg, Loc.T("drift.adv.dead_letter.title", ("name", head.Name)),
                        Loc.T("drift.adv.dead_letter.0", ("name", head.Name), ("town", town.Name), ("giver", First(c.Giver))) + " " + Why(c, "drift.adv.dead_letter.why"),
                        (theirs != null ? Loc.T("drift.adv.dead_letter.1", ("thief", thief.Name), ("faction", theirs.Name), ("place", tat.Name), ("sex", thief.Sex))
                                        : Loc.T("drift.adv.dead_letter.1_outlaw", ("thief", thief.Name), ("place", tat.Name), ("sex", thief.Sex))),
                        Loc.T("drift.adv.dead_letter.2", ("thief", First(thief)), ("place", tat.Name), ("name", head.Name), ("town", town.Name), ("sex", thief.Sex)) + Detour(c, town));
                    // scene 1: the would-be thief
                    leg.Steps.Add(Scene(Step("subdue", "thief", Loc.T("drift.adv.dead_letter.thief", ("thief", thief.Name), ("place", tat.Name)), Loc.T("drift.adv.dead_letter.thief_done", ("thief", First(thief)))))
                        .Ent("target", thief).Guard("knowingguards", ("count", "1"))
                        .Or(Step("persuade", "warn", null, null).Ent("target", thief).Val("ask", "stop_following")));
                    // scene 2: the letter
                    leg.Steps.Add(Step("return", "deliver", Loc.T("drift.adv.dead_letter.journal", ("name", head.Name), ("town", town.Name)), Loc.T("drift.adv.dead_letter.done", ("first", First(head)))).Ent("to", head)
                        .Or(Step("write", "rewrite", null, null).Ent("topic", c.F).Ent("to", head)));
                    Reveal(leg, "read", "item", Loc.T(cold ? "drift.adv.dead_letter.read_threat" : "drift.adv.dead_letter.read_offer", ("name", First(head)), ("town", town.Name)));
                    return leg;
                }
                return null;
            }

            // the letter, in the carrier's bag
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var head = leg.Get<Architect>("to"); var town = leg.Get<Location>("town");
                if (head == null || by == null)
                {
                    return false;
                }
                string text = Loc.T(leg.TwistId == "threat" ? "drift.adv.dead_letter.letter_threat" : "drift.adv.dead_letter.letter_offer",
                                    ("name", First(head)), ("town", town?.Name ?? ""), ("faction", c.F?.Name ?? ""), ("giver", c.Giver?.Name ?? ""));
                var doc = Scroll(c, c.Core, c.Giver, head, Loc.En("third_adventures.letter_to", ("head", head.Name)), text);
                if (doc == null)
                {
                    return false;
                }
                doc.AddProvenance(Loc.En("third_adventures.written_by_of_to", ("stamp", Event.Stamp()), ("giver", c.Giver?.Name), ("F", c.F?.Name), ("head", head.Name)));
                by.Inventory.Add(doc);
                leg.Set("item", doc);
                var st = Find(q, "return");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = doc.ID;
                return true;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "rewrite")
                {
                    yield return "spell";
                    yield return "buried";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("town") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed == "rewrite"
                ? Loc.En("third_adventures.carried_a_letter_of_their_own", ("architect", leg.Get<Architect>("to")?.Name))
                : Loc.En("third_adventures.carried_a_letter_to_past", ("architect", leg.Get<Architect>("to")?.Name), ("architectB", leg.Get<Architect>("thief")?.Name));
        }

        // 8. The Courier · O · gentle

        public sealed class TheCourier : Adventure
        {
            public override string Id => "the_courier";
            public override int Number => 8;
            public override string Roles => "O";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var core = FactionLife.Core(foe);
                    foreach (var cr in FactionLife.Members(foe).Where(a => a != FactionLife.Leader(foe) && c.Open(a) && c.Fair(a) && c.Humanoid(a) && At(a) != core).OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID))
                    {
                        var at = At(cr);
                        var aim = foe.CurrentPlan?.PlanLocation ?? core;
                        if (aim == null || aim == at || aim == c.Core || FactionLife.Tiles(at, aim) > Journeys.TilesFor(c.Number))
                        {
                            aim = null;
                        }
                        string twist = Pick(c, ("young", cr.Age < 20), ("plain", cr.Age >= 20));
                        var leg = new Leg { PlaceId = at.ID, TwistId = twist ?? "plain" }.Set("target", cr).Set("faction", foe);
                        if (aim != null)
                        {
                            leg.Set("aim", aim);
                        }
                        Tell(leg, Loc.T("drift.adv.the_courier.title", ("faction", foe.Name)),
                            Loc.T("drift.adv.the_courier.0", ("faction", foe.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.the_courier.why"),
                            Loc.T("drift.adv.the_courier.1", ("name", cr.Name), ("first", First(cr)), ("sex", cr.Sex)) + (twist == "young" ? " " + Loc.T("drift.adv.the_courier.young", ("first", First(cr)), ("sex", cr.Sex)) : ""),
                            Loc.T("drift.adv.the_courier.2", ("place", at.Name), ("first", First(cr)), ("early", c.Gentle ? "yes" : "no"), ("sex", cr.Sex)) + Detour(c, at));
                        var st = Scene(Step("recover", "take", Loc.T("drift.adv.the_courier.journal", ("name", cr.Name), ("place", at.Name)), Loc.T("drift.adv.the_courier.done", ("faction", foe.Name))))
                            .Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                        if (!c.Gentle)
                        {
                            st.Guard("ambush", ("chance", "40"), ("count", "2")).Obstacles.Last().Ents["sender"] = cr.ID;
                        }
                        st.Or(Step("persuade", "talk", null, null).Ent("target", cr).Val("ask", "hand_over_key"));
                        leg.Steps.Add(st);
                        Reveal(leg, "read", "item", aim != null ? Loc.T("drift.adv.the_courier.read", ("aim", aim.Name), ("faction", foe.Name)) : Loc.T("drift.adv.the_courier.read_none", ("faction", foe.Name)), null, aim != null ? "lead:aim" : null);
                        return leg;
                    }
                }
                return null;
            }

            // the orders, in the courier's bag
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var cr = leg.Get<Architect>("target"); var foe = leg.Get<Faction>("faction"); var aim = leg.Get<Location>("aim");
                if (cr == null || foe == null)
                {
                    return false;
                }
                var boss = FactionLife.Leader(foe);
                string text = Loc.T("drift.adv.the_courier.letter", ("aim", aim?.Name ?? "?"), ("faction", foe.Name), ("boss", boss?.Name ?? ""), ("first", First(cr)));
                var doc = Scroll(c, At(cr), boss ?? cr, cr, Loc.En("third_adventures.orders_of", ("foe", foe.Name)), text);
                if (doc == null)
                {
                    return false;
                }
                doc.AddProvenance(Loc.En("third_adventures.orders_of_carried_by", ("stamp", Event.Stamp()), ("foe", foe.Name), ("cr", cr.Name)));
                cr.Inventory.Add(doc);
                QuestLocate.Invalidate();
                leg.Set("item", doc);
                var st = Find(q, "recover");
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
                    yield return "buried";
                }
                else if (way == "fight")
                {
                    yield return "gear:target";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "skill";
                    yield return "potion:potion of shadows";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => Loc.En("third_adventures.took_the_orders_of_from_their", ("faction", leg.Get<Faction>("faction")?.Name), ("architect", leg.Get<Architect>("target")?.Name));
        }

        // 10. The Scholar · O · gentle

        public sealed class TheScholar : Adventure
        {
            public override string Id => "the_scholar";
            public override int Number => 10;
            public override string Roles => "O";
            public override bool Gentle => true;
            static readonly HashSet<string> Learned = new() { "scholar", "sorcerer", "warlock", "mage", "magician", "necromancer", "druidcrafter", "spatiomancer", "perceptomancer" };

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var s in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && Learned.Contains(a.Profession ?? "")).Take(60))
                {
                    var at = At(s);
                    var house = s.HomeStructure;
                    if (house == null || house.Burned || house.Block?.District?.Location != at || (c.J != null && c.J.Used.Contains(house.ID)))
                    {
                        continue;
                    }
                    var aim = c.W.AllLocations.Where(l => l != null && l.Districts.Count > 0 && l != at && l != c.Core && (l.Type is "keep" or "outpost" or "spire" || c.W.CalamityStructures.Contains(l.Type))
                                                          && (c.J == null || !c.J.Visited.Contains(l.ID)) && FactionLife.Tiles(at, l) <= Journeys.TilesFor(c.Number) && c.SafeAt(l))
                                                .OrderBy(l => FactionLife.Tiles(at, l)).ThenBy(l => l.ID).FirstOrDefault();
                    if (aim == null)
                    {
                        continue;
                    }
                    var sf = FactionLife.FactionOf(s);
                    string twist = Foe(c, sf) ? "theirs" : "trade";
                    var topic = (Entity)c.Rival ?? c.F;
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("scholar", s).Set("house", house).Set("aim", aim);
                    string houseName = house.Called();
                    Tell(leg, Loc.T("drift.adv.the_scholar.title", ("name", s.Name)),
                        Loc.T("drift.adv.the_scholar.0", ("name", s.Name), ("aim", aim.Name), ("type", aim.Type), ("place", at.Name), ("sex", s.Sex)) + " " + Why(c, "drift.adv.the_scholar.why"),
                        Loc.T("drift.adv.the_scholar.1", ("first", First(s)), ("prof", s.Profession), ("sex", s.Sex)) + (twist == "theirs" ? " " + Loc.T("drift.adv.the_scholar.theirs", ("first", First(s)), ("faction", sf.Name), ("sex", s.Sex)) : ""),
                        Loc.T("drift.adv.the_scholar.2", ("house", houseName), ("place", at.Name), ("first", First(s)), ("topic", topic?.Name ?? ""), ("sex", s.Sex)) + Detour(c, at));
                    leg.Steps.Add(Scene(Step("recoverdoc", "read", Loc.T("drift.adv.the_scholar.journal", ("house", houseName), ("place", at.Name), ("first", First(s))), Loc.T("drift.adv.the_scholar.done", ("aim", aim.Name))))
                        .Guard("knowingguards", ("count", "1"))
                        .Or(Step("write", "trade", null, null).Ent("topic", topic).Ent("to", s))
                        .Or(Step("persuade", "talk", null, null).Ent("target", s).Val("ask", "share_secret")));
                    Reveal(leg, "read", "item", Loc.T("drift.adv.the_scholar.read", ("aim", aim.Name), ("type", aim.Type)), null, "lead:aim");
                    return leg;
                }
                return null;
            }

            // the notes, in the scholar's house
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var s = leg.Get<Architect>("scholar"); var house = leg.Get<Structure>("house"); var aim = leg.Get<Location>("aim");
                if (s == null || house == null || aim == null)
                {
                    return false;
                }
                var doc = Scroll(c, house.Block?.District?.Location, s, s, Loc.En("third_adventures.notes_on", ("aim", aim.Name)), Loc.T("drift.adv.the_scholar.notes", ("aim", aim.Name), ("type", aim.Type), ("first", First(s))));
                if (doc == null)
                {
                    return false;
                }
                doc.AddProvenance(Loc.En("third_adventures.notes_by_on", ("stamp", Event.Stamp()), ("s", s.Name), ("aim", aim.Name)));
                house.HistoricalObjects.Add(doc);
                QuestLocate.Invalidate();
                leg.Set("item", doc);
                var st = Find(q, "recoverdoc");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = doc.ID;
                return true;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "trade")
                {
                    yield return "spell";
                    yield return "soul";
                }
                else if (way == "talk")
                {
                    yield return "spell";
                }
                else
                {
                    yield return "skill";
                    yield return "potion:potion of shadows";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => Loc.En("third_adventures.learned_from_what_waits_at", ("architect", leg.Get<Architect>("scholar")?.Name), ("location", leg.Get<Location>("aim")?.Name));
        }

        // 11. The Prisoner · O/M · gentle

        public sealed class ThePrisoner : Adventure
        {
            public override string Id => "the_prisoner";
            public override int Number => 11;
            public override string Roles => "OM";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(20))
                    foreach (var cap in l.Districts.SelectMany(d => d.DistrictArchitects)
                                         .Where(a => a != null && a.IsAlive && a.Bound && !a.IsCalamity && !a.Transient && c.Humanoid(a) && a.DraggedBy == null && QuestLocate.Reachable(a) && At(a) == l
                                                     && !c.Party.Contains(a) && (c.J == null || !c.J.Used.Contains(a.ID)) && c.D?.RecentPeople?.Contains(a.ID) != true)
                                         .OrderByDescending(a => a.Significance).ThenBy(a => a.ID).Take(2))
                    {
                        var captor = cap.Master is Architect m && m.IsAlive && !m.Bound && At(m) == l && c.Humanoid(m) && !c.MemberIds.Contains(m.ID) && !c.Party.Contains(m) && c.Fair(m) ? m : null;
                        var kin = new[] { cap.Spouse, cap.Mother, cap.Father }.Concat(cap.Siblings).FirstOrDefault(k => k != null && k.IsAlive && c.MemberIds.Contains(k.ID));
                        string deed = Taken(cap);
                        string twist = c.MemberIds.Contains(cap.ID) ? "ours" : kin != null ? "kin" : deed != null ? "deed" : "plain";
                        var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("captive", cap).Set("holder", captor);
                        if (kin != null)
                        {
                            leg.Set("kin", kin);
                        }
                        string first = First(cap);
                        string cast = twist switch
                        {
                            "ours" => Loc.T("drift.adv.the_prisoner.1_ours", ("first", first), ("sex", cap.Sex)),
                            "kin" => Loc.T("drift.adv.the_prisoner.1_kin", ("first", first), ("kin", kin.Name), ("sex", cap.Sex)),
                            "deed" => Loc.T("drift.adv.the_prisoner.1_deed", ("deed", deed)),
                            _ => Loc.T("drift.adv.the_prisoner.1", ("first", first), ("sex", cap.Sex)),
                        };
                        Tell(leg, Loc.T("drift.adv.the_prisoner.title", ("name", cap.Name)),
                            Loc.T(cap.Master != null ? "drift.adv.the_prisoner.0" : "drift.adv.the_prisoner.0_none", ("name", cap.Name), ("place", l.Name), ("captor", cap.Master?.Name ?? "")) + " " + Why(c, "drift.adv.the_prisoner.why"),
                            cast,
                            Loc.T("drift.adv.the_prisoner.2", ("place", l.Name), ("first", first), ("early", c.Gentle ? "yes" : "no"), ("sex", cap.Sex))
                                + (captor != null ? " " + Loc.T("drift.adv.the_prisoner.2_captor", ("captor", First(captor)), ("first", first), ("sex", captor.Sex)) : "") + Detour(c, l));
                        var st = Scene(Step("free", "free", Loc.T("drift.adv.the_prisoner.journal", ("name", cap.Name), ("place", l.Name)), Loc.T("drift.adv.the_prisoner.done", ("first", first))))
                            .Ent("captive", cap).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                        if (!c.Gentle)
                        {
                            st.Guard("traps", ("count", "1"));
                        }
                        if (captor != null)
                        {
                            st.Or(Step("persuade", "talk", null, null).Ent("target", captor).Ent("other", cap).Val("ask", "release_captive"));
                        }
                        leg.Steps.Add(st);
                        Reveal(leg, "untie", "captive", Loc.T("drift.adv.the_prisoner.untie", ("first", first)), "captive");
                        return leg;
                    }
                return null;
            }

            static string Taken(Architect cap)
            {
                var e = QuestLocate.EventsOfKind("kidnaptarget").LastOrDefault(x => x.Entities?.Contains(cap) == true && !string.IsNullOrWhiteSpace(x.EventData));
                if (e == null)
                {
                    return null;
                }
                string t = e.EventData.Trim();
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
                    yield return "soul";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => Loc.En("third_adventures.freed_held_at", ("architect", leg.Get<Architect>("captive")?.Name), ("location", Entity.EntityGetOrNull<Location>(leg.PlaceId)?.Name));
        }

        // 27. The Beast Road · M/R · gentle

        public sealed class TheBeastRoad : Adventure
        {
            public override string Id => "beast_road";
            public override int Number => 27;
            public override string Roles => "OMR";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && (Places.Wild.Contains(l.Type) || Places.Strongholds.Contains(l.Type) || c.W.CalamityStructures.Contains(l.Type))).Take(20))
                {
                    var beast = l.Districts.SelectMany(d => d.DistrictArchitects)
                                 .Where(a => a != null && a.IsAlive && !a.IsCalamity && !a.Bound && !a.Transient && !c.Humanoid(a) && a.Master == null && c.Fair(a)
                                             && QuestLocate.Reachable(a) && At(a) == l && !c.Party.Contains(a) && (c.J == null || !c.J.Used.Contains(a.ID)) && c.D?.RecentPeople?.Contains(a.ID) != true)
                                 .OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (beast == null)
                    {
                        continue;
                    }
                    var town = c.PlacesNear(l, 3).FirstOrDefault(x => c.W.SettlementTypes.Contains(x.Type) && x != c.Core);
                    string twist = Pick(c, ("cache", true), ("hungry", town != null));
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("target", beast).Set("place", l);
                    if (town != null)
                    {
                        leg.Set("town", town);
                    }
                    string kind = beast.Race?.Name ?? "beast";
                    Tell(leg, Loc.T("drift.adv.beast_road.title", ("place", l.Name)),
                        Loc.T("drift.adv.beast_road.0", ("place", l.Name), ("kind", ("aeiou".Contains(char.ToLower(kind[0])) ? "An " : "A ") + kind)) + " " + Why(c, "drift.adv.beast_road.why"),
                        twist == "hungry" ? Loc.T("drift.adv.beast_road.1_hungry", ("kind", kind), ("town", town.Name)) : Loc.T("drift.adv.beast_road.1_cache", ("kind", kind)),
                        Loc.T("drift.adv.beast_road.2", ("place", l.Name), ("kind", kind)) + Detour(c, l));
                    leg.Steps.Add(Scene(Step("kill", "slay", Loc.T("drift.adv.beast_road.journal", ("kind", kind), ("place", l.Name)), Loc.T("drift.adv.beast_road.done", ("place", l.Name))))
                        .Ent("target", beast).Guard("beasts", ("count", c.Gentle ? "1" : "2"))
                        .Or(Step("tame", "tame", null, null).Ent("target", beast)));
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.beast_road.arrive", ("kind", kind)));
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "tame")
                {
                    yield return "skill";
                    yield return "potion:potion of mending";
                }
                else
                {
                    yield return leg.TwistId == "cache" ? "buried:place" : "soul";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "tame"
                ? Loc.En("third_adventures.tamed_the_that_held_the_road", ("race", leg.Get<Architect>("target")?.Race?.Name ?? "beast"), ("location", leg.Get<Location>("place")?.Name))
                : Loc.En("third_adventures.cleared_the_road_at_of_beasts", ("location", leg.Get<Location>("place")?.Name));
        }

        // 48. The Burning · F

        public sealed class TheBurning : Adventure
        {
            public override string Id => "the_burning";
            public override int Number => 48;
            public override string Roles => "F";
            public override bool Allowed(StoryCtx c) => c.Rival != null;

            public override Leg Bind(StoryCtx c, string role)
            {
                var targets = FactionLife.AgendaTargets(c.F);
                var members = FactionLife.Members(c.Rival).ToList();
                foreach (var l in c.PlacesNear().Where(l => targets.Contains(l) && c.Near(l) && c.SafeAt(l)).Take(8))
                {
                    var s = members.Select(FactionLife.HouseOf).FirstOrDefault(h => h != null && h.Block?.District?.Location == l && !h.Burned)
                         ?? members.Select(m => m.HomeStructure).FirstOrDefault(h => h != null && !h.Burned && h.Block?.District?.Location == l);
                    if (s == null || (c.J != null && c.J.Used.Contains(s.ID)))
                    {
                        continue;
                    }
                    var keeper = members.Where(m => m.HomeStructure == s && c.Open(m) && c.Humanoid(m)).OrderByDescending(m => m.Level).ThenBy(m => m.ID).FirstOrDefault();
                    bool town = c.W.SettlementTypes.Contains(l.Type);
                    string twist = town ? "town" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("structure", s).Set("place", l);
                    if (keeper != null)
                    {
                        leg.Set("keeper", keeper);
                    }
                    string sName = s.Called();
                    Tell(leg, Loc.T("drift.adv.the_burning.title", ("structure", sName)),
                        Loc.T("drift.adv.the_burning.0", ("structure", sName), ("place", l.Name), ("rival", c.Rival.Name)) + " " + Why(c, "drift.adv.the_burning.why"),
                        (keeper != null ? Loc.T("drift.adv.the_burning.1", ("name", keeper.Name), ("sex", keeper.Sex)) : Loc.T("drift.adv.the_burning.1_none", ("rival", c.Rival.Name)))
                            + (town ? " " + Loc.T("drift.adv.the_burning.town", ("place", l.Name)) : ""),
                        Loc.T("drift.adv.the_burning.2", ("structure", sName), ("place", l.Name), ("early", c.Gentle ? "yes" : "no")) + Detour(c, l));
                    var st = Scene(Step("raze", "burn", Loc.T("drift.adv.the_burning.journal", ("structure", sName), ("place", l.Name)), Loc.T("drift.adv.the_burning.done", ("rival", c.Rival.Name))))
                        .Ent("structure", s).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"), ("plus", c.Gentle ? "0" : "1"));
                    if (!c.Gentle)
                    {
                        st.Guard("traps", ("count", "1"));
                    }
                    st.Or(Step("claim", "take", null, null).Ent("structure", s));
                    leg.Steps.Add(st);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "take")
                {
                    yield return "store";
                    yield return "soul";
                    yield return "buried";
                }
                else
                {
                    yield return "imbued";
                    yield return "soul";
                    yield return "crystal";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "take"
                ? Loc.En("third_adventures.took_from_its_owners", ("called", leg.Get<Structure>("structure")?.Called()))
                : Loc.En("third_adventures.burned_to_the_ground", ("called", leg.Get<Structure>("structure")?.Called()));
        }
    }
}
