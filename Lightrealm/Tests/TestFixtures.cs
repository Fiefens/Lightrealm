using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class TestFixtures
    {
        static Architect Someone(StoryCtx c, Location near, int within, bool fight) =>
            c.PeopleNear(near, within).FirstOrDefault(a => c.Humanoid(a) && a.Age >= 16 && (!fight || c.Fair(a)) && FactionLife.FactionOf(a) != c.F);

        static Leg Tell(Leg leg, string title, string vague, string what, string huh)
        {
            leg.Title = title; leg.Lines[0] = vague; leg.Lines[1] = what; leg.Lines[2] = "1. " + huh;
            return leg;
        }

        [NotInGame]
        public sealed class FxWord : StoryTemplate
        {
            public override string Id => "fx_word";
            public override int Number => 901;
            public override string Roles => "O";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                var who = Someone(c, c.Anchor, c.MaxTiles, false);
                if (who == null)
                {
                    return null;
                }
                var at = QuestLocate.WhereIs(who);
                var leg = Tell(new Leg { PlaceId = at.ID, TwistId = "plain" }.Set("target", who),
                    Loc.En("test_fixtures.a_word_with", ("who", who.Name)), Loc.En("test_fixtures.find_in", ("who", who.Name), ("at", at.Name)), Loc.En("test_fixtures.knows_something_get_it_out_of", ("first", First(who))), Loc.En("test_fixtures.travel_to_and_talk_to", ("at", at.Name), ("who", who.Name)));
                bool firstLeg = c.J != null && c.J.Number == 0 && c.J.Legs.Count == 0;
                var thief = Someone(c, at, firstLeg ? 5 : 3, true) is Architect t && t != who && (c.Outlaw(t) || (c.Rival != null && FactionLife.FactionOf(t) == c.Rival)) ? t : null;
                if (thief != null)
                {
                    leg.TwistId = "thief";
                    leg.Set("thief", thief);
                    leg.Steps.Add(Step("subdue", "fight", Loc.En("test_fixtures.deal_with_first", ("thief", thief.Name)), Loc.En("drift_jobs.is_dealt_with", ("first", First(thief)))).Ent("target", thief)
                        .Or(Step("persuade", "talk", null, null).Ent("target", thief).Val("ask", "let_pass")));
                }
                leg.Steps.Add(Step("talk", "talk", Loc.En("test_fixtures.talk_to_in", ("who", who.Name), ("at", at.Name)), Loc.En("test_fixtures.told_you", ("first", First(who)))).Ent("who", who)
                    .Or(Step("persuade", "persuade", null, null).Ent("target", who).Val("ask", "share_secret"))
                    .Or(Step("act", "look", null, null).Ent("target", who).Val("how", "examine")));
                Reveal(leg, "talk", "target", Loc.En("test_fixtures.lowers_voice_the_trail_goes_on", ("first", First(who)), ("T", (who.Sex == "female" ? "her" : who.Sex == "male" ? "his" : "their"))), "target");
                return leg;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (leg.Slot("thief") != 0 && QuestLocate.Live(leg.Slot("thief")) is Architect th && (!th.IsAlive || CaptureObjective.Defeated(th) || th.Bound))
                {
                    yield return "gear:thief";
                }
                yield return way is "talk" or "persuade" ? "soul" : "potion:potion of swiftness";
            }

            public override string History(Leg leg) => Loc.En("test_fixtures.had_a_word_with", ("architect", leg.Get<Architect>("target")?.Name));
        }

        [NotInGame]
        public sealed class FxTrouble : StoryTemplate
        {
            public override string Id => "fx_trouble";
            public override int Number => 902;
            public override string Roles => "M";

            public override Leg Bind(StoryCtx c, string role)
            {
                var t = Someone(c, c.Anchor, c.MaxTiles, true);
                if (t == null)
                {
                    return null;
                }
                var at = QuestLocate.WhereIs(t);
                if (!c.Near(at))
                {
                    return null;
                }
                var leg = Tell(new Leg { PlaceId = at.ID, TwistId = "champion" }.Set("target", t),
                    $"Trouble: {t.Name}", Loc.En("test_fixtures.stands_in_the_way_in", ("t", t.Name), ("at", at.Name)), Loc.En("test_fixtures.beat_or_talk_them_out_of", ("first", First(t))), Loc.En("test_fixtures.travel_to_deal_with", ("at", at.Name), ("t", t.Name)));
                leg.Steps.Add(Step("subdue", "fight", Loc.En("test_fixtures.deal_with_in", ("t", t.Name), ("at", at.Name)), Loc.En("test_fixtures.is_out_of_the_way", ("first", First(t)))).Ent("target", t)
                    .Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "step_down"))
                    .Or(Hidden(Step("duel", "duel", null, null).Ent("target", t))));
                Reveal(leg, "arrive", "target", Loc.En("test_fixtures.looks_you_over_one_of_you", ("first", First(t))), "target", "way:duel");
                return leg;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "fight")
                {
                    yield return "gear";
                    yield return "skill";
                }
                else if (way == "duel")
                {
                    yield return "greater";
                }
                else
                {
                    yield return "spell";
                }
            }

            public override string History(Leg leg) => Loc.En("test_fixtures.dealt_with", ("architect", leg.Get<Architect>("target")?.Name));
        }

        [NotInGame]
        public sealed class FxReckoning : StoryTemplate
        {
            public override string Id => "fx_reckoning";
            public override int Number => 903;
            public override string Roles => "F";

            public override Leg Bind(StoryCtx c, string role)
            {
                var t = Someone(c, c.Anchor, c.MaxTiles, true);
                if (t == null)
                {
                    return null;
                }
                var at = QuestLocate.WhereIs(t);
                if (!c.Near(at))
                {
                    return null;
                }
                var leg = Tell(new Leg { PlaceId = at.ID, TwistId = "end" }.Set("target", t),
                    Loc.En("test_fixtures.the_reckoning", ("t", t.Name)), Loc.En("test_fixtures.it_ends_with_in", ("t", t.Name), ("at", at.Name)), Loc.En("test_fixtures.beat_or_make_them_step_aside", ("first", First(t))), Loc.En("test_fixtures.travel_to_face", ("at", at.Name), ("t", t.Name)));
                leg.Steps.Add(Step("subdue", "fight", Loc.En("test_fixtures.face_in", ("t", t.Name), ("at", at.Name)), Loc.En("test_fixtures.is_beaten", ("first", First(t)))).Ent("target", t)
                    .Or(Step("persuade", "talk", null, null).Ent("target", t).Val("ask", "step_down")));
                Reveal(leg, "done", null, Loc.En("test_fixtures.word_of_it_will_travel"));
                return leg;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                yield return "soul";
                if (way == "fight")
                {
                    yield return "gear";
                    yield return "crystal";
                }
                else
                {
                    yield return "imbued";
                    yield return "person:target";
                }
            }

            public override string History(Leg leg) => Loc.En("test_fixtures.settled_things_with", ("architect", leg.Get<Architect>("target")?.Name));
        }

        [NotInGame]
        public sealed class FxRoad : StoryTemplate
        {
            public override string Id => "fx_road";
            public override int Number => 904;
            public override string Roles => "R";

            public override Leg Bind(StoryCtx c, string role)
            {
                var who = Someone(c, c.Anchor, Math.Max(1, c.MaxTiles), false);
                if (who == null)
                {
                    return null;
                }
                var at = QuestLocate.WhereIs(who);
                var leg = Tell(new Leg { PlaceId = at.ID, TwistId = "road" }.Set("target", who).Set("place", at),
                    Loc.En("test_fixtures.on_the_road", ("at", at.Name)), Loc.En("test_fixtures.on_the_way", ("at", at.Name)), Loc.En("test_fixtures.someone_on_the_road", ("who", who.Name)), Loc.En("test_fixtures.stop_at", ("at", at.Name)));
                leg.Steps.Add(Step("talk", "talk", Loc.En("test_fixtures.talk_to_on_the_road_at", ("who", who.Name), ("at", at.Name)), Loc.En("test_fixtures.on_you_go")).Ent("who", who)
                    .Or(Step("peer_at", "scout", null, null).Ent("place", at)));
                return leg;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way) { yield return way == "scout" ? "buried" : "potion"; }
            public override string History(Leg leg) => Loc.En("test_fixtures.met_on_the_road", ("architect", leg.Get<Architect>("target")?.Name));
        }
    }
}
