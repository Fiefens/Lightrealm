using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class SixthAdventures
    {
        internal static bool Foe(StoryCtx c, Faction f) => f != null && f != c.F && !f.Dissolved && (f == c.Rival || FactionLife.Positive(f) != FactionLife.Positive(c.F));
        internal static IEnumerable<Faction> Foes(StoryCtx c) => c.W.AllFactions.Where(x => Foe(c, x)).OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID);
        internal static string A(string kind, bool cap = false)
        {
            string a = "aeiou".Contains(char.ToLower(kind[0])) ? "an " : "a ";
            return (cap ? char.ToUpper(a[0]) + a.Substring(1) : a) + kind;
        }
        internal static Location Aim(StoryCtx c, Faction f, Location from)
        {
            var core = FactionLife.Core(f);
            return core != null && core != from && core != c.Core && FactionLife.Tiles(from, core) <= Journeys.TilesFor(c.Number) && (c.J == null || !c.J.Visited.Contains(core.ID)) && c.SafeAt(core) ? core : null;
        }
        // their own house, in the place they are now (not burnt, not used)
        internal static Structure HouseHere(StoryCtx c, Architect a)
        {
            var h = a?.HomeStructure;
            return h == null || h.Burned || h.Block?.District?.Location != QuestLocate.WhereIs(a) || (c.J != null && c.J.Used.Contains(h.ID)) ? null : h;
        }

        // A scroll (English name: item names are game data)
        internal static Object Scroll(StoryCtx c, Location where, Architect from, string name, string text)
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

        internal static bool Hide(StoryCtx c, Leg leg, Quest q, Structure house, Object doc, string provenance)
        {
            if (doc == null || house == null)
            {
                return false;
            }
            doc.AddProvenance($"{Event.Stamp()} {provenance}");
            house.HistoricalObjects.Add(doc);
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

        static readonly HashSet<string> Learned = new() { "scholar", "sorcerer", "warlock", "mage", "magician", "necromancer", "druidcrafter", "spatiomancer", "perceptomancer", "scribe", "luminary", "archmage" };
        static readonly HashSet<string> Writers = new() { "scribe", "bard", "musician", "prophet", "scholar", "luminary", "political figure" };

        // 5. Loose Tongue · O · gentle

        public sealed class LooseTongue : Adventure
        {
            public override string Id => "loose_tongue";
            public override int Number => 5;
            public override string Roles => "O";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var core = FactionLife.Core(foe); var boss = FactionLife.Leader(foe);
                    var t = FactionLife.Members(foe).Where(a => a != boss && c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Age >= 16 && At(a) != core)
                                                    .OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID).FirstOrDefault();
                    if (t == null)
                    {
                        continue;
                    }
                    var at = At(t);
                    var aim = Aim(c, foe, at);
                    bool unhappy = boss != null && t.Grievances.Any(g => g.Item1 == boss.ID);
                    string twist = unhappy ? "unhappy" : !c.Gentle ? "bait" : "plain";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("faction", foe);
                    if (aim != null)
                    {
                        leg.Set("aim", aim);
                    }
                    Tell(leg, Loc.T("drift.adv.loose_tongue.title", ("name", t.Name)),
                        Loc.T("drift.adv.loose_tongue.0", ("name", t.Name), ("faction", foe.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.loose_tongue.why"),
                        (Deed(t) is string deed ? Loc.T("drift.adv.loose_tongue.1_deed", ("first", First(t)), ("deed", deed)) : Loc.T("drift.adv.loose_tongue.1", ("first", First(t)), ("sex", t.Sex)))
                            + (unhappy ? " " + Loc.T("drift.adv.loose_tongue.unhappy", ("first", First(t)), ("boss", boss.Name), ("sex", t.Sex)) : ""),
                        Loc.T("drift.adv.loose_tongue.2", ("place", at.Name), ("first", First(t)), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("capture", "take", Loc.T("drift.adv.loose_tongue.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.loose_tongue.done", ("first", First(t)))))
                        .Ent("target", t).Guard("knowingguards", ("count", twist == "bait" ? "2" : "1"));
                    st.Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "share_secret"))
                      .Or(Step("perform", "sing", null, null).Ent("to", t))
                      .Or(Step("give", "buy", null, null).Ent("to", t).Val("type", "fragment").Val("count", "2"));
                    leg.Steps.Add(st);
                    if (twist == "bait")
                    {
                        Reveal(leg, "arrive", null, Loc.T("drift.adv.loose_tongue.bait", ("first", First(t))));
                    }
                    Reveal(leg, "done", "target", aim != null ? Loc.T("drift.adv.loose_tongue.slip", ("aim", aim.Name), ("faction", foe.Name)) : Loc.T("drift.adv.loose_tongue.slip_none", ("faction", foe.Name)), "target", aim != null ? "lead:aim" : null);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "sing")
                {
                    yield return "skill";
                    yield return "potion:potion of vigor";
                }
                else if (way == "buy")
                {
                    yield return "soul";
                    yield return "potion:potion of shadows";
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
                "talk" => Loc.En("sixth_adventures.talked_of_into_saying_too_much", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "sing" => Loc.En("sixth_adventures.sang_of_into_saying_too_much", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "buy" => Loc.En("sixth_adventures.bought_of_drinks_until_they_talked", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("sixth_adventures.took_of_and_made_them_talk", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
            };
        }

        // 13. Both Sides · M

        public sealed class BothSides : Adventure
        {
            public override string Id => "both_sides";
            public override int Number => 13;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                var mem = FactionLife.Members(c.F).Where(m => m != null && m.IsAlive).ToDictionary(m => m.ID);
                var found = new List<(Architect T, Architect M, string Why, bool Mutual)>();
                foreach (var p in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16).Take(400))
                    foreach (var (oid, why) in p.Grievances)
                        if (mem.TryGetValue(oid, out var m) && !found.Any(f => f.T == p))
                        {
                            found.Add((p, m, why, m.Grievances.Any(g => g.Item1 == p.ID)));
                        }
                foreach (var (t, m, why, mutual) in found.OrderByDescending(x => x.Mutual ? 1 : 0).ThenBy(x => c.Tiles(At(x.T))).ThenBy(x => x.T.ID))
                {
                    var at = At(t);
                    var family = new[] { t.Spouse, t.Mother, t.Father }.Concat(t.Siblings).FirstOrDefault(k => k != null && k.IsAlive && !k.Bound && At(k) == at && (k.Age < 16 || k.Age >= 60));
                    string twist = mutual ? "both" : family != null ? "family" : "plain";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("member", m);
                    if (family != null)
                    {
                        leg.Set("family", family);
                    }
                    string grievance = DriftJobs.Grievance(why, m);
                    string theirs = mutual ? DriftJobs.Grievance(m.Grievances.First(g => g.Item1 == t.ID).Item2, t) : "";
                    Tell(leg, Loc.T("drift.adv.both_sides.title", ("name", t.Name), ("member", m.Name)),
                        Loc.T("drift.adv.both_sides.0", ("name", t.Name), ("member", m.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.both_sides.why"),
                        (string.IsNullOrEmpty(grievance) ? Loc.T("drift.adv.both_sides.1_plain", ("first", First(t)), ("member", First(m)), ("sex", t.Sex)) : Loc.T("drift.adv.both_sides.1", ("first", First(t)), ("grievance", grievance)))
                            + (twist == "both" && !string.IsNullOrEmpty(theirs) ? " " + Loc.T("drift.adv.both_sides.both", ("member", First(m)), ("grievance", theirs))
                             : twist == "family" ? " " + Loc.T("drift.adv.both_sides.family", ("first", First(t)), ("kin", family.Name), ("sex", t.Sex)) : ""),
                        Loc.T("drift.adv.both_sides.2", ("place", at.Name), ("first", First(t)), ("member", First(m)), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.both_sides.journal", ("name", t.Name), ("place", at.Name), ("member", First(m))), Loc.T("drift.adv.both_sides.done", ("first", First(t)), ("member", First(m)))))
                        .Ent("target", t).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("confront", "swear", null, null).Ent("target", t).Ent("other", m).Val("demand", "leave"))
                      .Or(Step("persuade", "peace", null, null).Ent("target", t).Ent("other", m).Val("ask", "make_peace"));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.both_sides.arrive", ("member", First(m))), "target");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "peace")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "swear")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "peace" => Loc.En("sixth_adventures.made_peace_between_and", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name)),
                "swear" => Loc.En("sixth_adventures.made_swear_off_a_grudge_against", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name)),
                _ => Loc.En("sixth_adventures.made_answer_for_a_grudge_against", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("member")?.Name)),
            };
        }

        // 14. Protected Man · M

        public sealed class ProtectedMan : Adventure
        {
            public override string Id => "protected_man";
            public override int Number => 14;
            public override string Roles => "M";
            public override int MinJourney => 2;
            static readonly HashSet<string> Hired = new() { "mercenary", "guard", "soldier", "knight", "duelist" };

            public override Leg Bind(StoryCtx c, string role)
            {
                var people = Foes(c).SelectMany(f => FactionLife.Members(f).Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a)).OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID))
                    .Concat(c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && c.Outlaw(a) && a.Age >= 16));
                foreach (var t in people.Take(120))
                {
                    var at = At(t);
                    bool Here(Architect a) => a != null && a != t && a.IsAlive && !a.Bound && !a.Transient && !a.IsCalamity && At(a) == at && !c.Party.Contains(a) && !c.MemberIds.Contains(a.ID) && (c.J == null || !c.J.Used.Contains(a.ID));
                    var guard = t.Group?.Architects?.Where(a => Here(a) && c.Humanoid(a) && a.Age >= 16 && QuestLocate.Reachable(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    var beast = guard != null ? null : at.Districts.SelectMany(d => d.DistrictArchitects).Where(a => Here(a) && a.Master == t && !c.Humanoid(a) && QuestLocate.Reachable(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (guard == null && beast == null)
                    {
                        continue;
                    }
                    bool wronged = guard != null && guard.Grievances.Any(g => c.MemberIds.Contains(g.Item1));
                    bool hired = guard != null && Hired.Contains(guard.Profession ?? "");
                    string twist = beast != null ? "beast" : wronged ? "wronged" : hired ? Loc.En("world.hired") : "plain";
                    var tf = FactionLife.FactionOf(t);
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("guard", guard ?? beast);
                    if (tf != null)
                    {
                        leg.Set("faction", tf);
                    }
                    var g = guard ?? beast;
                    string kind = beast?.Race?.Name ?? "beast";
                    Tell(leg, Loc.T("drift.adv.protected_man.title", ("name", t.Name)),
                        Loc.T("drift.adv.protected_man.0", ("name", t.Name), ("place", at.Name), ("faction", tf?.Name ?? ""), ("theirs", tf != null ? "yes" : "no")) + " " + Why(c, "drift.adv.protected_man.why"),
                        (beast != null ? Loc.T("drift.adv.protected_man.1_beast", ("first", First(t)), ("akind", A(kind)), ("sex", t.Sex)) : Loc.T("drift.adv.protected_man.1", ("first", First(t)), ("guard", guard.Name), ("sex", t.Sex)))
                            + (twist == "wronged" ? " " + Loc.T("drift.adv.protected_man.wronged", ("guard", First(guard)), ("sex", guard.Sex))
                             : twist == Loc.En("world.hired") ? " " + Loc.T("drift.adv.protected_man.hired", ("guard", First(guard)), ("sex", guard.Sex)) : ""),
                        Loc.T(beast != null ? "drift.adv.protected_man.2_beast" : "drift.adv.protected_man.2", ("place", at.Name), ("first", First(t)), ("guard", First(g)), ("kind", kind), ("sex", t.Sex), ("gsex", g.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.protected_man.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.protected_man.done", ("first", First(t)))))
                        .Ent("target", t).Guard("knowingguards", ("count", "2"), ("plus", "1"));
                    if (beast != null)
                    {
                        st.Or(Step("tame", "tame", null, null).Ent("target", beast));
                    }
                    else
                    {
                        st.Or(Step("persuade", "turn", null, null).Ent("target", guard).Val("ask", "leave_gate"));
                        if (hired)
                        {
                            st.Or(Step("give", "pay", null, null).Ent("to", guard).Val("type", "fragment").Val("count", "4"));
                        }
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "guard", Loc.T(beast != null ? "drift.adv.protected_man.arrive_beast" : "drift.adv.protected_man.arrive", ("guard", First(g)), ("kind", kind), ("first", First(t))), beast != null ? null : "guard");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "turn")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "pay")
                {
                    yield return "soul";
                    yield return "potion:potion of shadows";
                }
                else if (way == "tame")
                {
                    yield return "skill";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "gear:target";
                    yield return "soul";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "turn" => Loc.En("sixth_adventures.turned_away_from_guarding", ("architect", leg.Get<Architect>("guard")?.Name), ("architectB", leg.Get<Architect>("target")?.Name)),
                "pay" => Loc.En("sixth_adventures.paid_off_who_guarded", ("architect", leg.Get<Architect>("guard")?.Name), ("architectB", leg.Get<Architect>("target")?.Name)),
                "tame" => Loc.En("sixth_adventures.won_over_the_beast_that_guarded", ("architect", leg.Get<Architect>("target")?.Name)),
                _ => Loc.En("sixth_adventures.got_through_to_past_their_guard", ("architect", leg.Get<Architect>("target")?.Name)),
            };
        }

        // 28. The Tamer · M

        public sealed class TheTamer : Adventure
        {
            public override string Id => "the_tamer";
            public override int Number => 28;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(25))
                {
                    var beast = l.Districts.SelectMany(d => d.DistrictArchitects)
                                 .Where(a => a != null && a.IsAlive && !a.IsCalamity && !a.Bound && !a.Transient && !c.Humanoid(a) && c.Fair(a)
                                             && a.Master is Architect m && m.IsAlive && c.Humanoid(m) && !c.MemberIds.Contains(m.ID) && !c.Party.Contains(m)
                                             && QuestLocate.Reachable(a) && At(a) == l && !c.Party.Contains(a) && (c.J == null || !c.J.Used.Contains(a.ID)) && c.D?.RecentPeople?.Contains(a.ID) != true)
                                 .OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (beast == null)
                    {
                        continue;
                    }
                    var master = beast.Master;
                    var handler = !master.Bound && At(master) == l && c.Fair(master) && QuestLocate.Reachable(master) ? master : null;
                    string twist = handler != null ? "loyal" : beast.Level <= 2 ? "young" : "plain";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("target", beast).Set("place", l).Set("master", master);
                    if (handler != null)
                    {
                        leg.Set("handler", handler);
                    }
                    string kind = beast.Race?.Name ?? "beast";
                    Tell(leg, Loc.T("drift.adv.the_tamer.title", ("place", l.Name)),
                        Loc.T("drift.adv.the_tamer.0", ("place", l.Name), (Loc.En("fifth_adventures.akind"), A(kind, true)), ("master", master.Name)) + " " + Why(c, "drift.adv.the_tamer.why"),
                        twist == "loyal" ? Loc.T("drift.adv.the_tamer.1_loyal", ("kind", kind), ("master", First(master)), ("sex", master.Sex))
                        : twist == "young" ? Loc.T("drift.adv.the_tamer.1_young", ("kind", kind)) : Loc.T("drift.adv.the_tamer.1", ("kind", kind), ("master", First(master))),
                        Loc.T("drift.adv.the_tamer.2", ("place", l.Name), ("kind", kind), ("master", First(master)), ("here", handler != null ? "yes" : "no"), ("sex", master.Sex)) + Detour(c, l));
                    var st = Scene(Step("kill", "slay", Loc.T("drift.adv.the_tamer.journal", ("kind", kind), ("place", l.Name)), Loc.T("drift.adv.the_tamer.done", ("place", l.Name))))
                        .Ent("target", beast).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("tame", "tame", null, null).Ent("target", beast));
                    if (handler != null)
                    {
                        st.Or(Step("subdue", "handler", null, null).Ent("target", handler));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_tamer.arrive", ("kind", kind), ("master", First(master))));
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "tame")
                {
                    yield return "skill";
                    yield return "soul";
                }
                else if (way == "handler")
                {
                    yield return "gear:handler";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "tame" => Loc.En("sixth_adventures.won_over_the_kept_at", ("race", leg.Get<Architect>("target")?.Race?.Name ?? "beast"), ("architect", leg.Get<Architect>("master")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                "handler" => Loc.En("sixth_adventures.beat_who_kept_a_at", ("architect", leg.Get<Architect>("handler")?.Name), ("race", leg.Get<Architect>("target")?.Race?.Name ?? "beast"), ("location", leg.Get<Location>("place")?.Name)),
                _ => Loc.En("sixth_adventures.killed_the_kept_at", ("race", leg.Get<Architect>("target")?.Race?.Name ?? "beast"), ("architect", leg.Get<Architect>("master")?.Name), ("location", leg.Get<Location>("place")?.Name)),
            };
        }

        // 40. The Caravan · M/R · gentle

        public sealed class TheCaravan : Adventure
        {
            public override string Id => "the_caravan";
            public override int Number => 40;
            public override string Roles => "MR";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(20))
                {
                    var here = c.PeopleNear(l, 0).Where(a => c.Humanoid(a) && At(a) == l).ToList();
                    var trader = here.Where(a => a.Profession is "trader" or "merchant" && a.Age >= 16).OrderBy(a => a.ID).FirstOrDefault();
                    if (trader == null)
                    {
                        continue;
                    }
                    var squeezer = here.Where(a => a != trader && c.Fair(a) && a.Age >= 16 && (Foe(c, FactionLife.FactionOf(a)) || c.Outlaw(a)))
                                       .OrderByDescending(a => Foe(c, FactionLife.FactionOf(a)) ? 1 : 0).ThenByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (squeezer == null)
                    {
                        continue;
                    }
                    var sf = FactionLife.FactionOf(squeezer);
                    bool theirs = Foe(c, sf);
                    string twist = c.Outlaw(trader) ? "smuggler" : theirs ? "theirs" : "outlaw";
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("target", squeezer).Set("trader", trader).Set("place", l);
                    if (theirs)
                    {
                        leg.Set("faction", sf);
                    }
                    Tell(leg, Loc.T("drift.adv.the_caravan.title", ("place", l.Name)),
                        Loc.T("drift.adv.the_caravan.0", ("place", l.Name), ("trader", trader.Name), ("name", squeezer.Name)) + " " + Why(c, "drift.adv.the_caravan.why"),
                        (theirs ? Loc.T("drift.adv.the_caravan.1", ("first", First(squeezer)), ("faction", sf.Name), ("sex", squeezer.Sex)) : Loc.T("drift.adv.the_caravan.1_outlaw", ("first", First(squeezer)), ("sex", squeezer.Sex)))
                            + (twist == "smuggler" ? " " + Loc.T("drift.adv.the_caravan.smuggler", ("trader", First(trader)), ("sex", trader.Sex)) : ""),
                        Loc.T("drift.adv.the_caravan.2", ("place", l.Name), ("first", First(squeezer)), ("trader", First(trader)), ("sex", squeezer.Sex)) + Detour(c, l));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.the_caravan.journal", ("name", squeezer.Name), ("trader", First(trader)), ("place", l.Name)), Loc.T("drift.adv.the_caravan.done", ("trader", First(trader)))))
                        .Ent("target", squeezer).Guard("knowingguards", ("count", "1"));
                    st.Or(Step("persuade", "talk", null, null).Ent("target", squeezer).Ent("other", trader).Val("ask", "stop_following"))
                      .Or(Step("give", "buy", null, null).Ent("to", trader).Val("type", "fragment").Val("count", "3"))
                      .Or(Step("subdue", "rob", null, null).Ent("target", trader));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "trader", Loc.T("drift.adv.the_caravan.arrive", ("first", First(squeezer))), "trader");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
                else if (way == "buy")
                {
                    yield return "store";
                    yield return "soul";
                }
                else if (way == "rob")
                {
                    yield return "gear:trader";
                    yield return "potion:potion of shadows";
                }
                else
                {
                    yield return "gear:target";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "talk" => Loc.En("sixth_adventures.talked_into_leaving_the_trader_alone", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("trader")?.Name)),
                "buy" => Loc.En("sixth_adventures.bought_out_the_trader_before_could", ("architect", leg.Get<Architect>("trader")?.Name), ("architectB", leg.Get<Architect>("target")?.Name)),
                "rob" => Loc.En("sixth_adventures.robbed_the_trader_at", ("architect", leg.Get<Architect>("trader")?.Name), ("location", leg.Get<Location>("place")?.Name)),
                _ => Loc.En("sixth_adventures.stood_up_for_the_trader_against", ("architect", leg.Get<Architect>("trader")?.Name), ("architectB", leg.Get<Architect>("target")?.Name)),
            };
        }

        // 42. The Hostage Writer · M

        public sealed class TheHostageWriter : Adventure
        {
            public override string Id => "hostage_writer";
            public override int Number => 42;
            public override string Roles => "M";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var boss = FactionLife.Leader(foe);
                    foreach (var w in FactionLife.Members(foe).Where(a => a != boss && c.Open(a) && c.Humanoid(a) && c.Fair(a) && Writers.Contains(a.Profession ?? "")).OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID).Take(10))
                    {
                        var house = HouseHere(c, w);
                        if (house == null)
                        {
                            continue;
                        }
                        var at = At(w);
                        var aim = Aim(c, foe, at);
                        bool forced = boss != null && w.Grievances.Any(g => g.Item1 == boss.ID);
                        string twist = forced ? "forced" : "proud";
                        var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", w).Set("house", house).Set("faction", foe);
                        if (aim != null)
                        {
                            leg.Set("aim", aim);
                        }
                        string hn = house.Called();
                        Tell(leg, Loc.T("drift.adv.hostage_writer.title", ("name", w.Name)),
                            Loc.T("drift.adv.hostage_writer.0", ("name", w.Name), ("faction", foe.Name), ("place", at.Name), ("prof", w.Profession)) + " " + Why(c, "drift.adv.hostage_writer.why"),
                            Loc.T(forced ? "drift.adv.hostage_writer.1_forced" : "drift.adv.hostage_writer.1", ("first", First(w)), ("boss", boss?.Name ?? ""), ("sex", w.Sex)),
                            Loc.T("drift.adv.hostage_writer.2", ("house", hn), ("place", at.Name), ("first", First(w)), ("sex", w.Sex)) + Detour(c, at));
                        var st = Scene(Step("recoverdoc", "truth", Loc.T("drift.adv.hostage_writer.journal", ("house", hn), ("place", at.Name), ("first", First(w))), Loc.T("drift.adv.hostage_writer.done", ("first", First(w)))))
                            .Guard("knowingguards", ("count", "1"));
                        if (!c.Gentle)
                        {
                            st.Guard("lockeddoor");
                        }
                        st.Or(Step("persuade", "talk", null, null).Ent("target", w).Val("ask", "leave_town"))
                          .Or(Step("burn_one", "burn", null, null).Ent("structure", house))
                          .Or(Step("subdue", "silence", null, null).Ent("target", w));
                        leg.Steps.Add(st);
                        Reveal(leg, "read", "item", aim != null ? Loc.T("drift.adv.hostage_writer.read", ("aim", aim.Name), ("faction", foe.Name), ("first", First(w))) : Loc.T("drift.adv.hostage_writer.read_none", ("faction", foe.Name), ("first", First(w))), null, aim != null ? "lead:aim" : null);
                        return leg;
                    }
                }
                return null;
            }

            // the true account, hidden in the writer's house
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var w = leg.Get<Architect>("target"); var house = leg.Get<Structure>("house"); var foe = leg.Get<Faction>("faction"); var aim = leg.Get<Location>("aim");
                if (w == null || house == null)
                {
                    return false;
                }
                var doc = Scroll(c, house.Block?.District?.Location, w, Loc.En("sixth_adventures.true_account_by", ("w", w.Name)),
                    Loc.T("drift.adv.hostage_writer.text", ("faction", foe?.Name ?? ""), ("aim", aim?.Name ?? ""), ("known", aim != null ? "yes" : "no"), ("first", First(w))));
                return Hide(c, leg, q, house, doc, Loc.En("sixth_adventures.written_by_and_hidden", ("w", w.Name)));
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "skill";
                }
                else if (way == "burn")
                {
                    yield return "imbued";
                    yield return "potion:potion of shadows";
                }
                else if (way == "fight" || way == "silence")
                {
                    yield return "gear:target";
                    yield return "soul";
                }
                else
                {
                    yield return "skill";
                    yield return "spell";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "talk" => Loc.En("sixth_adventures.talked_into_putting_down_the_pen", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "burn" => Loc.En("sixth_adventures.burned_the_study_of_who_wrote", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "fight" or "silence" => Loc.En("sixth_adventures.silenced_who_wrote_for", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("sixth_adventures.found_what_of_really_wrote", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
            };
        }

        // 47. The Meeting · F

        public sealed class TheMeeting : Adventure
        {
            public override string Id => "the_meeting";
            public override int Number => 47;
            public override string Roles => "F";
            public override int MinJourney => 3;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var boss = FactionLife.Leader(foe);
                    if (!c.Open(boss) || !c.Humanoid(boss) || !c.Fair(boss))
                    {
                        continue;
                    }
                    var at = At(boss);
                    var heads = FactionLife.Members(foe).Where(a => a != boss && a.IsAlive && !a.Bound && At(a) == at && c.Humanoid(a) && a.Age >= 16).OrderByDescending(a => a.Level).ThenBy(a => a.ID).ToList();
                    if (heads.Count == 0)
                    {
                        continue;
                    }
                    var split = heads.FirstOrDefault(a => c.Open(a) && a.Grievances.Any(g => g.Item1 == boss.ID));
                    string twist = split != null ? "split" : heads.Count >= 3 ? "trap" : "plain";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", boss).Set("faction", foe);
                    if (split != null)
                    {
                        leg.Set("split", split);
                    }
                    Tell(leg, Loc.T("drift.adv.the_meeting.title", ("faction", foe.Name)),
                        Loc.T("drift.adv.the_meeting.0", ("faction", foe.Name), ("name", boss.Name), ("place", at.Name), ("n", heads.Count + 1)) + " " + Why(c, "drift.adv.the_meeting.why"),
                        (Deed(boss) is string deed ? Loc.T("drift.adv.the_meeting.1", ("first", First(boss)), ("deed", deed)) : Loc.T("drift.adv.the_meeting.1_none", ("first", First(boss)), ("sex", boss.Sex)))
                            + (twist == "split" ? " " + Loc.T("drift.adv.the_meeting.split", ("split", split.Name), ("first", First(boss)), ("sex", split.Sex))
                             : twist == "trap" ? " " + Loc.T("drift.adv.the_meeting.trap", ("faction", foe.Name)) : ""),
                        Loc.T("drift.adv.the_meeting.2", ("place", at.Name), ("first", First(boss)), ("split", split != null ? First(split) : ""), ("sex", boss.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "strike", Loc.T("drift.adv.the_meeting.journal", ("name", boss.Name), ("place", at.Name)), Loc.T("drift.adv.the_meeting.done", ("faction", foe.Name))))
                        .Ent("target", boss).Guard("knowingguards", ("count", "2"), ("plus", "1"));
                    if (twist == "trap" || !c.Gentle)
                    {
                        st.Guard("traps", ("count", twist == "trap" ? "2" : "1"));
                    }
                    st.Or(Step("confront", "face", null, null).Ent("target", boss).Ent("other", c.Giver).Val("demand", "leave"));
                    if (split != null)
                    {
                        st.Or(Step("persuade", "turn", null, null).Ent("target", split).Ent("other", boss).Val("ask", "testify"));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_meeting.arrive", ("first", First(boss)), ("faction", foe.Name)), "target");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "face")
                {
                    yield return "soul";
                    yield return "crystal";
                }
                else if (way == "turn")
                {
                    yield return "greater";
                    yield return "soul";
                }
                else
                {
                    yield return "gear:target";
                    yield return "greater";
                    yield return "soul";
                }
            }

            public override LocString Home(DriftState d, Leg leg, Architect by) =>
                leg.Get<Faction>("faction") is Faction f ? Loc.S("drift.adv.the_meeting.home", ("faction", f.Name), ("way", leg.WayUsed ?? "")) : null;

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "face" => Loc.En("sixth_adventures.faced_of_in_front_of_their", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "turn" => Loc.En("sixth_adventures.turned_against_of", ("architect", leg.Get<Architect>("split")?.Name), ("architectB", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("sixth_adventures.broke_up_a_meeting_of_and", ("faction", leg.Get<Faction>("faction")?.Name), ("architect", leg.Get<Architect>("target")?.Name)),
            };
        }

        // 49. The Legend · F

        public sealed class TheLegend : Adventure
        {
            public override string Id => "the_legend";
            public override int Number => 49;
            public override string Roles => "F";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var foe in Foes(c))
                {
                    var boss = FactionLife.Leader(foe);
                    var t = FactionLife.Members(foe).Where(a => a != boss && c.Open(a) && c.Humanoid(a) && c.Fair(a) && a.Age >= 18 && (a.Significant || a.Level >= c.PartyLevel))
                                                    .OrderByDescending(a => a.Significant ? 1 : 0).ThenByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (t == null)
                    {
                        continue;
                    }
                    var at = At(t);
                    string twist = t.Age >= 60 ? "old" : "honest";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", t).Set("faction", foe);
                    Tell(leg, Loc.T("drift.adv.the_legend.title", ("name", t.Name)),
                        Loc.T("drift.adv.the_legend.0", ("name", t.Name), ("faction", foe.Name), ("place", at.Name), ("sex", t.Sex)) + " " + Why(c, "drift.adv.the_legend.why"),
                        (Deed(t) is string deed ? Loc.T("drift.adv.the_legend.1", ("first", First(t)), ("deed", deed)) : Loc.T("drift.adv.the_legend.1_none", ("first", First(t)), ("sex", t.Sex)))
                            + " " + Loc.T(twist == "old" ? "drift.adv.the_legend.old" : "drift.adv.the_legend.honest", ("first", First(t)), ("n", t.Age), ("sex", t.Sex)),
                        Loc.T("drift.adv.the_legend.2", ("place", at.Name), ("first", First(t)), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("subdue", "fight", Loc.T("drift.adv.the_legend.journal", ("name", t.Name), ("place", at.Name)), Loc.T("drift.adv.the_legend.done", ("first", First(t)), ("faction", foe.Name))))
                        .Ent("target", t).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    if (!c.Gentle)
                    {
                        st.Guard("traps", ("count", "1"));
                    }
                    st.Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "step_down"));
                    if (twist == "honest")
                    {
                        st.Or(Hidden(Step("duel", "duel", null, null).Ent("target", t)));
                    }
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T(twist == "honest" ? "drift.adv.the_legend.arrive_honest" : "drift.adv.the_legend.arrive_old", ("first", First(t)), ("sex", t.Sex)), "target", twist == "honest" ? "way:duel" : null);
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "spell";
                    yield return "crystal";
                }
                else if (way == "duel")
                {
                    yield return "gear:target";
                    yield return "greater";
                    yield return "skill";
                }
                else
                {
                    yield return "gear:target";
                    yield return "greater";
                    yield return "soul";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "talk" => Loc.En("sixth_adventures.talked_into_leaving", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                "duel" => Loc.En("sixth_adventures.beat_of_in_an_honest_fight", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
                _ => Loc.En("sixth_adventures.beat_the_legend_of", ("architect", leg.Get<Architect>("target")?.Name), ("faction", leg.Get<Faction>("faction")?.Name)),
            };
        }

        // 50. The Long-Lost · F

        public sealed class TheLongLost : Adventure
        {
            public override string Id => "long_lost";
            public override int Number => 50;
            public override string Roles => "F";

            public override Leg Bind(StoryCtx c, string role)
            {
                var mem = FactionLife.Members(c.F).Where(m => m != null && m.IsAlive && !m.Bound && !c.Party.Contains(m)).ToList();
                if (mem.Count == 0 || c.Rival == null && !Foes(c).Any())
                {
                    return null;
                }
                var targets = FactionLife.AgendaTargets(c.F);
                foreach (var p in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 12).Take(500))
                {
                    var pf = FactionLife.FactionOf(p);
                    bool theirs = Foe(c, pf);
                    if (!theirs && !targets.Contains(At(p)))
                    {
                        continue;
                    }
                    var m = mem.FirstOrDefault(x => p.Mother == x || p.Father == x || x.Mother == p || x.Father == p || p.Spouse == x || x.Spouse == p || p.Siblings.Contains(x) || x.Siblings.Contains(p));
                    if (m == null || QuestLocate.WhereIs(m) == null)
                    {
                        continue;
                    }
                    var at = At(p);
                    var foe = theirs ? pf : c.Rival;
                    if (foe == null)
                    {
                        continue;
                    }
                    string twist = theirs ? Loc.En("world.joined") : "among";
                    string rel = p.Mother == m || p.Father == m ? "child" : m.Mother == p || m.Father == p ? "parent" : p.Spouse == m || m.Spouse == p ? "spouse" : "sibling";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("kin", p).Set("member", m).Set("faction", foe);
                    Tell(leg, Loc.T("drift.adv.long_lost.title", ("name", p.Name)),
                        Loc.T("drift.adv.long_lost.0", ("member", m.Name), ("rel", rel), ("name", p.Name), ("faction", foe.Name), ("place", at.Name), ("sex", p.Sex)) + " " + Why(c, "drift.adv.long_lost.why"),
                        Loc.T(twist == Loc.En("world.joined") ? "drift.adv.long_lost.1_joined" : "drift.adv.long_lost.1", ("first", First(p)), ("faction", foe.Name), ("member", First(m)), ("sex", p.Sex)),
                        Loc.T("drift.adv.long_lost.2", ("place", at.Name), ("first", First(p)), ("member", First(m)), ("sex", p.Sex)) + Detour(c, at));
                    var st = Scene(Step("confront", "come", Loc.T("drift.adv.long_lost.journal", ("name", p.Name), ("place", at.Name), ("member", First(m))), Loc.T("drift.adv.long_lost.done", ("first", First(p)), ("member", First(m)))))
                        .Ent("target", p).Val("demand", "come").Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    st.Or(Step("persuade", "talk", null, null).Ent("target", p).Val("ask", "leave_town"))
                      .Or(Step("capture", "drag", null, null).Ent("target", p).Ent("bring", m));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "kin", Loc.T("drift.adv.long_lost.arrive", ("member", First(m)), ("rel", rel), ("first", First(p))), "kin");
                    return leg;
                }
                return null;
            }

            // Talked round or told to come: they go home to the one who missed them
            public override void Done(StoryCtx c, Leg leg, Architect by)
            {
                var p = leg.Get<Architect>("kin"); var m = leg.Get<Architect>("member");
                if (p == null || !p.IsAlive || leg.WayUsed == "drag")
                {
                    return;
                }
                var home = QuestLocate.WhereIs(m) ?? c.Core;
                if (home != null && home != p.Location)
                {
                    p.NextMigrationLocation = home;
                    p.MigrationReason = Loc.En("sixth_adventures.going_home_to", ("m", m?.Name ?? Loc.En("sixth_adventures.my_family")));
                }
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "spell";
                    yield return "crystal";
                }
                else if (way == "drag")
                {
                    yield return "soul";
                    yield return "potion:potion of vigor";
                    yield return "crystal";
                }
                else
                {
                    yield return "soul";
                    yield return "greater";
                }
            }

            public override LocString Home(DriftState d, Leg leg, Architect by) =>
                leg.Get<Architect>("member") is Architect m && leg.Get<Architect>("kin") is Architect p && p.IsAlive ? Loc.S("drift.adv.long_lost.home", ("member", First(m)), ("first", First(p))) : null;

            public override string History(Leg leg) => leg.WayUsed == "drag"
                ? Loc.En("sixth_adventures.dragged_home_from_to", ("architect", leg.Get<Architect>("kin")?.Name), ("faction", leg.Get<Faction>("faction")?.Name), ("architectB", leg.Get<Architect>("member")?.Name))
                : Loc.En("sixth_adventures.brought_home_from_to", ("architect", leg.Get<Architect>("kin")?.Name), ("faction", leg.Get<Faction>("faction")?.Name), ("architectB", leg.Get<Architect>("member")?.Name));
        }

        // 51. The Agenda's Due · F

        public sealed class TheAgendasDue : Adventure
        {
            public override string Id => "agendas_due";
            public override int Number => 51;
            public override string Roles => "F";
            public override int MinJourney => 2;

            static string Kind(string agenda) => agenda switch
            {
                "order" => "justice", "enlightenment" => "knowledge", "rogue" => "riches",
                "vengeance" or "restoration" => "answer", _ => "rule",
            };

            public override Leg Bind(StoryCtx c, string role)
            {
                if (c.Giver == null || QuestLocate.WhereIs(c.Giver) == null)
                {
                    return null;
                }
                string agenda = c.F?.Agenda ?? "";
                string kind = Kind(agenda);
                Architect t = null; Structure house = null; string deed = null; Location town = null;
                switch (kind)
                {
                    case "justice":
                        t = c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && c.Outlaw(a) && a.Age >= 16).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                        break;
                    case "knowledge":
                        foreach (var s in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && Learned.Contains(a.Profession ?? "")).OrderByDescending(a => Foe(c, FactionLife.FactionOf(a)) ? 1 : 0).Take(40))
                            if (HouseHere(c, s) is Structure h)
                            {
                                t = s;
                                house = h;
                                break;
                            }
                        break;
                    case "riches":
                        foreach (var s in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 18 && a.Wealth > 0).OrderByDescending(a => a.Wealth).ThenBy(a => a.ID).Take(20))
                            if (HouseHere(c, s) is Structure h)
                            {
                                t = s;
                                house = h;
                                break;
                            }
                        break;
                    case "answer":
                        t = Foes(c).SelectMany(f => FactionLife.Members(f).Where(a => c.Open(a) && c.Humanoid(a) && c.Fair(a) && Deed(a) != null).OrderBy(a => c.Tiles(At(a))).ThenBy(a => a.ID)).FirstOrDefault();
                        deed = Deed(t);
                        break;
                    default:   // rule: a town's head (a hostile one first)
                        foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && c.W.SettlementTypes.Contains(l.Type)))
                        {
                            var head = l.Government as Architect ?? (l.Government as Group)?.Leader;
                            if (head == null || !c.Open(head) || !c.Humanoid(head) || !c.Fair(head) || At(head) != l)
                            {
                                continue;
                            }
                            if (t == null || (Foe(c, FactionLife.FactionOf(head)) && !Foe(c, FactionLife.FactionOf(t))))
                            {
                                t = head;
                                town = l;
                            }
                        }
                        break;
                }
                if (t == null)
                {
                    return null;
                }
                var at = At(t);
                var leg = new Leg { PlaceId = at.ID, TwistId = kind }.Set("target", t);
                if (house != null)
                {
                    leg.Set("house", house);
                }
                if (town != null)
                {
                    leg.Set("town", town);
                }
                var tf = FactionLife.FactionOf(t);
                string hn = house?.Called() ?? "";
                Tell(leg, Loc.T("drift.adv.agendas_due.title", ("kind", kind), ("name", t.Name), ("place", at.Name)),
                    Loc.T("drift.adv.agendas_due.0", ("kind", kind), ("agenda", agenda), ("name", t.Name), ("place", at.Name), ("house", hn), ("faction", c.F?.Name ?? "")),
                    Loc.T("drift.adv.agendas_due.1", ("kind", kind), ("first", First(t)), ("deed", deed ?? ""), ("them", tf != null && Foe(c, tf) ? tf.Name : ""), ("sex", t.Sex)),
                    Loc.T("drift.adv.agendas_due.2", ("kind", kind), ("place", at.Name), ("first", First(t)), ("house", hn), ("giver", First(c.Giver)), ("sex", t.Sex)) + Detour(c, at));
                string journal = Loc.T("drift.adv.agendas_due.journal", ("kind", kind), ("name", t.Name), ("place", at.Name), ("house", hn), ("giver", First(c.Giver)));
                string done = Loc.T("drift.adv.agendas_due.done", ("kind", kind), ("first", First(t)));
                QuestStep st;
                switch (kind)
                {
                    case "justice":
                        st = Scene(Step("capture", "justice", journal, done)).Ent("target", t).Ent("bring", c.Giver).Guard("knowingguards", ("count", "2"))
                            .Or(Step("persuade", "banish", null, null).Ent("target", t).Val("ask", "leave_town"));
                        break;
                    case "knowledge":
                        st = Scene(Step("recoverdoc", "take", journal, done)).Guard("knowingguards", ("count", "1"));
                        if (!c.Gentle)
                        {
                            st.Guard("lockeddoor");
                        }
                        st.Or(Step("write", "trade", null, null).Ent("topic", (Entity)c.Rival ?? c.F).Ent("to", t))
                          .Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "share_secret"));
                        break;
                    case "riches":
                        st = Scene(Step("confront", "shake", journal, done)).Ent("target", t).Ent("other", c.Giver).Val("demand", "pay").Guard("knowingguards", ("count", "2"))
                            .Or(Step("subdue", "rob", null, null).Ent("target", t));
                        break;
                    case "answer":
                        st = Scene(Step("subdue", "answer", journal, done)).Ent("target", t).Guard("knowingguards", ("count", "2"), ("plus", "1"))
                            .Or(Step("confront", "pay", null, null).Ent("target", t).Ent("other", c.Giver).Val("demand", "pay"));
                        if (!c.Gentle)
                        {
                            st.Guard("traps", ("count", "1"));
                        }
                        break;
                    default:
                        st = Scene(Step("subdue", "break", journal, done)).Ent("target", t).Guard("knowingguards", ("count", "2"), ("plus", "1"))
                            .Or(Step("persuade", "kneel", null, null).Ent("target", t).Val("ask", "step_down"));
                        break;
                }
                leg.Steps.Add(st);
                if (kind == "knowledge")
                {
                    Reveal(leg, "read", "item", Loc.T("drift.adv.agendas_due.read", ("first", First(t))));
                }
                else
                {
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.agendas_due.arrive", ("kind", kind), ("first", First(t))), "target");
                }
                return leg;
            }

            // enlightenment: the writings, in the learned person's house
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                if (leg.TwistId != "knowledge")
                {
                    return true;
                }
                var s = leg.Get<Architect>("target"); var house = leg.Get<Structure>("house");
                if (s == null || house == null)
                {
                    return false;
                }
                var doc = Scroll(c, house.Block?.District?.Location, s, Loc.En("sixth_adventures.writings_of", ("s", s.Name)), Loc.T("drift.adv.agendas_due.text", ("first", First(s)), ("prof", s.Profession ?? "")));
                return Hide(c, leg, q, house, doc, Loc.En("sixth_adventures.written_by", ("s", s.Name)));
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                switch (way)
                {
                    case "banish": case "kneel": case "talk": yield return "soul"; yield return "spell"; yield return "crystal"; break;
                    case "trade": yield return "spell"; yield return "greater"; break;
                    case "take": yield return "skill"; yield return "spell"; yield return "greater"; break;
                    case "shake": case "pay": yield return "store"; yield return "greater"; break;
                    case "rob": yield return "gear:target"; yield return "store"; break;
                    default: yield return "gear:target"; yield return "greater"; yield return "soul"; break;
                }
            }

            public override LocString Home(DriftState d, Leg leg, Architect by) =>
                Loc.S("drift.adv.agendas_due.home", ("kind", leg.TwistId ?? "rule"), ("first", First(leg.Get<Architect>("target"))));

            public override string History(Leg leg) => leg.TwistId switch
            {
                "justice" => Loc.En("sixth_adventures.brought_the_outlaw_to_justice", ("architect", leg.Get<Architect>("target")?.Name)),
                "knowledge" => Loc.En("sixth_adventures.brought_home_what_knew", ("architect", leg.Get<Architect>("target")?.Name)),
                "riches" => Loc.En("sixth_adventures.made_the_richest_in_pay", ("architect", leg.Get<Architect>("target")?.Name), ("location", Entity.EntityGetOrNull<Location>(leg.PlaceId)?.Name)),
                "answer" => Loc.En("sixth_adventures.made_answer_for_what_they_did", ("architect", leg.Get<Architect>("target")?.Name)),
                _ => Loc.En("sixth_adventures.brought_who_held_to_heel", ("architect", leg.Get<Architect>("target")?.Name), ("location", Entity.EntityGetOrNull<Location>(leg.PlaceId)?.Name)),
            };
        }
    }
}
