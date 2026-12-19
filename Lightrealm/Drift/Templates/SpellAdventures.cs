using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    // Adventures that teach a spell first and are built around it (playtest 12-09):
    // Expel someone alive, Resurrect someone, make a liar talk with Truthfulness
    public static class SpellAdventures
    {
        static string Kin(Architect a) => new[] { a.Spouse, a.Mother, a.Father }.Concat(a.Siblings ?? new EntityList<Architect>()).FirstOrDefault(k => k != null && k.IsAlive)?.Name;

        // 53. The Banishing · O/M · gentle
        public sealed class TheBanishing : Adventure
        {
            public override string Id => "the_banishing";
            public override int Number => 53;
            public override string Roles => "OM";
            public override bool Gentle => true;
            public override int Weight(StoryCtx c) => 25;
            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var t in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16 && (c.Outlaw(a) || Deed(a) != null)).Take(60))
                {
                    var at = At(t);
                    if (at == null || !c.SafeAt(at))
                    {
                        continue;
                    }
                    var leg = new Leg { PlaceId = at.ID, TwistId = "plain" }.Set("target", t).Set("place", at);
                    leg.Vals["teach"] = "expel";
                    Tell(leg, Loc.T("drift.adv.the_banishing.title", ("name", t.Name)),
                        Loc.T("drift.adv.the_banishing.0", ("name", t.Name), ("place", at.Name)) + (Deed(t) is string deed ? " " + deed : ""),
                        Loc.T("drift.adv.the_banishing.1", ("sex", t.Sex)),
                        Loc.T("drift.adv.the_banishing.2", ("first", First(t)), ("place", at.Name), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("banish", "expel", Loc.T("drift.adv.the_banishing.journal", ("first", First(t)), ("place", at.Name)),
                                                           Loc.T("drift.adv.the_banishing.done", ("first", First(t)))))
                        .Ent("target", t).GuardAs("capture").Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    st.Or(Step("capture", "take", null, null).Ent("target", t));
                    leg.Steps.Add(st);
                    return leg;
                }
                return null;
            }
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by) => JourneyBrief.Teach(c, leg, by);
            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                yield return "soul";
                if (way == "expel")
                {
                    yield return "skill";
                }
            }
            public override string History(Leg leg) => Loc.En("spell_adventures.banished", ("architect", leg.Get<Architect>("target")?.Name));
        }

        // 54. The Raising · O/M · gentle
        public sealed class TheRaising : Adventure
        {
            public override string Id => "the_raising";
            public override int Number => 54;
            public override string Roles => "OM";
            public override bool Gentle => true;
            public override int Weight(StoryCtx c) => 25;
            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(16))
                {
                    var body = l.Districts.SelectMany(d => d.DistrictArchitects)
                                .Where(a => a != null && c.Humanoid(a) && RaiseObjective.Body(a) && !a.IsCalamity && !a.Transient && !c.Party.Contains(a) && (c.J == null || !c.J.Used.Contains(a.ID)))
                                .OrderBy(a => a.ID).FirstOrDefault();
                    if (body == null)
                    {
                        continue;
                    }
                    string kin = Kin(body);
                    var leg = new Leg { PlaceId = l.ID, TwistId = kin != null ? "kin" : "plain" }.Set("target", body).Set("place", l);
                    leg.Vals["teach"] = "resurrect";
                    Tell(leg, Loc.T("drift.adv.the_raising.title", ("name", body.Name)),
                        Loc.T("drift.adv.the_raising.0", ("name", body.Name), ("place", l.Name), ("faction", c.F?.Name ?? "")),
                        kin != null ? Loc.T("drift.adv.the_raising.1_kin", ("kin", kin), ("first", First(body))) : Loc.T("drift.adv.the_raising.1", ("first", First(body))),
                        Loc.T("drift.adv.the_raising.2", ("first", First(body)), ("place", l.Name)) + Detour(c, l));
                    var st = Scene(Step("raise", "raise", Loc.T("drift.adv.the_raising.journal", ("first", First(body)), ("place", l.Name)),
                                                          Loc.T("drift.adv.the_raising.done", ("first", First(body)))))
                        .Ent("target", body).GuardAs("free").Guard("knowingguards", ("count", "1"));
                    leg.Steps.Add(st);
                    return leg;
                }
                return null;
            }
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by) => JourneyBrief.Teach(c, leg, by);
            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                yield return "soul";
                yield return "potion:potion of mending";
            }
            public override string History(Leg leg) => Loc.En("spell_adventures.raised", ("architect", leg.Get<Architect>("target")?.Name));
        }

        // 55. The Liar · O/M · gentle
        public sealed class TheLiar : Adventure
        {
            public override string Id => "the_liar";
            public override int Number => 55;
            public override string Roles => "OM";
            public override bool Gentle => true;
            public override int Weight(StoryCtx c) => 25;
            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var t in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16 && c.W.SettlementTypes.Contains(At(a)?.Type ?? "")).Take(60))
                {
                    var at = At(t);
                    if (at == null || !c.SafeAt(at))
                    {
                        continue;
                    }
                    var leg = new Leg { PlaceId = at.ID, TwistId = "plain" }.Set("target", t).Set("place", at);
                    leg.Vals["teach"] = "truthfulness";
                    Tell(leg, Loc.T("drift.adv.the_liar.title", ("name", t.Name)),
                        Loc.T("drift.adv.the_liar.0", ("name", t.Name), ("place", at.Name), ("faction", c.F?.Name ?? "")),
                        Loc.T("drift.adv.the_liar.1", ("first", First(t)), ("sex", t.Sex)),
                        Loc.T("drift.adv.the_liar.2", ("first", First(t)), ("place", at.Name), ("sex", t.Sex)) + Detour(c, at));
                    var st = Scene(Step("truth", "truth", Loc.T("drift.adv.the_liar.journal", ("first", First(t)), ("place", at.Name)),
                                                          Loc.T("drift.adv.the_liar.done", ("first", First(t)))))
                        .Ent("target", t).GuardAs("subdue").Guard("knowingguards", ("count", "1"));
                    st.Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "share_secret"))
                      .Or(Step("subdue", "beat", null, null).Ent("target", t));
                    leg.Steps.Add(st);
                    return leg;
                }
                return null;
            }
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by) => JourneyBrief.Teach(c, leg, by);
            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                yield return "buried:target";
                if (way == "truth")
                {
                    yield return "soul";
                }
            }
            public override string History(Leg leg) => Loc.En("spell_adventures.told_the_truth", ("architect", leg.Get<Architect>("target")?.Name));
        }
    }
}
