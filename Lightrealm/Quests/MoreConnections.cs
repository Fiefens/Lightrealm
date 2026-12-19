using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public static class MoreConnections
    {
        static World W => Game1.GameWorld;
        static bool Placed(Architect a) => QuestLocate.Reachable(a);
        static bool Fresh(Entity e) => e != null && !W.PlotUsed.Contains(e.ID);
        static int Dist(Location a, Location b) => a?.Region == null || b?.Region == null ? int.MaxValue : Math.Abs(a.Region.X - b.Region.X) + Math.Abs(a.Region.Z - b.Region.Z);

        public static void RegisterAll()
        {
            // a person you dealt with
            QuestModules.Register(new Link("target.home.raze", "target", (c, e) =>
            {
                var t = e as Architect; var h = t?.HomeStructure;
                if (h == null || h.Burned || Where.Of(h) == null || !Fresh(h) || c.Step.Objective == "raze")
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "raze", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("more_connections.has_a_place_of_their_own", ("split", t.Name.Split(' ')[0]), ("T", Where.Name(h)), ("of", Where.Of(h).Name)),
                    Journal = Loc.En("more_connections.burn_s_in_go_in_and", ("T", Where.Name(h)), ("t", t.Name), ("of", Where.Of(h).Name)),
                    DoneLine = Loc.En("more_connections.burns_to_the_ground", ("T", Where.Name(h))),
                }.Ent("structure", h) };
            }));

            QuestModules.Register(new Link("target.letter", "target", (c, e) =>
            {
                var t = e as Architect;
                if (t == null)
                {
                    return null;
                }
                var doc = W.AllLocations.Where(l => l?.AllStructures != null).SelectMany(l => l.AllStructures).SelectMany(s => s.HistoricalObjects)
                                       .Where(o => o?.LetterContent != null && (o.LetterContent.Author == t || o.LetterContent.Recipient == t) && Fresh(o) && QuestLocate.Item(o).At != null)
                                       .OrderBy(o => o.ID).FirstOrDefault();
                if (doc == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "recoverdoc", SpeakerId = t.IsAlive ? t.ID : 0,
                    Say = Loc.En("more_connections.a_letter_of_s_lies_whatever", ("T", (t.IsAlive ? (Loc.En("more_connections.ask_my_letters_not_me") + " ") : "")), ("split", t.Name.Split(' ')[0]), ("questLocate", QuestLocate.Where(doc))),
                    Journal = Loc.En("more_connections.find_and_read", ("doc", doc.Name), ("questLocate", QuestLocate.Where(doc))),
                    DoneLine = Loc.En("more_connections.you_read", ("doc", doc.Name)),
                }.Ent("item", doc) };
            }));

            QuestModules.Register(new Link("target.mentor", "target", (c, e) =>
            {
                var t = e as Architect;
                var m = t == null ? null : Entity.EntityGetOrNull<Architect>(t.MentorId);
                if (!Placed(m) || m == t || !Fresh(m) || m.IsCalamity)
                {
                    return null;
                }
                return new[] {
                    new QuestStep {
                        Objective = "confront", SpeakerId = t.ID,
                        Say = Loc.En("more_connections.taught_me_everything_this_too_they", ("m", m.Name), ("location", m.Location.Name)),
                        Journal = Loc.En("more_connections.confront_s_mentor_in_it_ends", ("m", m.Name), ("t", t.Name), ("location", m.Location.Name)),
                        DoneLine = Loc.En("more_connections.gives_their_word", ("m", m.Name)),
                    }.Ent("target", m).Ent("other", c.Asker).Val("demand", "leave"),
                    new QuestStep {
                        Objective = "persuade", SpeakerId = t.ID,
                        Say = Loc.En("more_connections.taught_me_they_d_listen_to", ("m", m.Name), ("location", m.Location.Name)),
                        Journal = Loc.En("more_connections.persuade_s_mentor_to_call_off", ("m", m.Name), ("t", t.Name), ("location", m.Location.Name)),
                        DoneLine = $"{m.Name} agrees.",
                    }.Ent("target", m).Val("ask", "call_off_guards"),
                };
            }));

            QuestModules.Register(new Link("target.debt", "target", (c, e) =>
            {
                var t = e as Architect;
                if (t == null || t.Debts.Count == 0)
                {
                    return null;
                }
                foreach (var (cid, amount, _, why) in t.Debts.OrderBy(d => d.Creditor))
                {
                    var cr = Entity.EntityGetOrNull<Architect>(cid);
                    if (!Placed(cr) || cr == t || !Fresh(cr))
                    {
                        continue;
                    }
                    if (!t.IsAlive || !Placed(t))
                    {
                        return null;
                    }
                    return new[] { new QuestStep {
                        Objective = "confront", SpeakerId = cr.ID,
                        Say = Loc.En("more_connections.word_comes_from_while_you_re", ("cr", cr.Name), ("split", t.Name.Split(' ')[0]), ("amount", amount), ("why", why)),
                        Journal = Loc.En("more_connections.make_pay_the_they_owe", ("t", t.Name), ("cr", cr.Name), ("amount", amount), ("location", t.Location.Name)),
                        DoneLine = $"{t.Name} pays.",
                    }.Ent("target", t).Ent("other", cr).Val("demand", "pay") };
                }
                return null;
            }));

            QuestModules.Register(new Link("target.employer", "target", (c, e) =>
            {
                var t = e as Architect; var boss = t?.Group?.Leader;
                if (boss == null || boss == t || !Placed(boss) || !Fresh(boss))
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "confront", SpeakerId = t.ID,
                    Say = Loc.En("more_connections.i_work_for_want_this_to", ("boss", boss.Name), ("location", boss.Location.Name)),
                    Journal = Loc.En("more_connections.confront_of_in_call_it_off", ("boss", boss.Name), ("group", t.Group.Name), ("location", boss.Location.Name)),
                    DoneLine = Loc.En("more_connections.calls_it_off", ("boss", boss.Name)),
                }.Ent("target", boss).Ent("other", c.Asker).Val("demand", "leave") };
            }));

            // a raider (hold)
            QuestModules.Register(new Link("raider.capture", "raider", (c, e) =>
            {
                var r = e as Architect;
                if (!Placed(r) || !Fresh(r) || r.IsCalamity)
                {
                    return null;
                }
                return new[] {
                    new QuestStep {
                        Objective = "capture", SpeakerId = c.Asker?.ID ?? 0,
                        Say = Loc.En("more_connections.led_them_they_re_back_in", ("r", r.Name), ("location", r.Location.Name)),
                        Journal = Loc.En("more_connections.capture_who_led_the_raid_in", ("r", r.Name), ("location", r.Location.Name), ("asker", c.Asker?.Name)),
                        DoneLine = Loc.En("more_connections.answers_for_the_raid", ("r", r.Name)),
                    }.Ent("target", r).Ent("bring", c.Asker),
                    new QuestStep {
                        Objective = "kill", SpeakerId = c.Asker?.ID ?? 0,
                        Say = Loc.En("more_connections.led_them_they_don_t_get", ("r", r.Name), ("location", r.Location.Name)),
                        Journal = Loc.En("more_connections.kill_who_led_the_raid", ("r", r.Name), ("location", r.Location.Name)),
                        DoneLine = Loc.En("more_connections.won_t_raid_again", ("r", r.Name)),
                    }.Ent("target", r),
                };
            }));
            QuestModules.Register(new Link("raider.home", "raider", (c, e) =>
            {
                var r = e as Architect; var h = r?.HomeStructure;
                if (h == null || h.Burned || Where.Of(h) == null || !Fresh(h))
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "raze", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("more_connections.they_came_from_in_burn_it", ("T", Where.Name(h)), ("of", Where.Of(h).Name)),
                    Journal = Loc.En("more_connections.burn_where_s_raiders_came_from", ("T", Where.Name(h)), ("r", r.Name), ("of", Where.Of(h).Name)),
                    DoneLine = $"{Where.Name(h)} burns.",
                }.Ent("structure", h) };
            }));

            // a document you read
            QuestModules.Register(new Link("doc.lead", "item", (c, e) =>
            {
                var doc = e as Object; var au = doc?.LetterContent?.Author;
                if (au == null || c.Step.Objective != "recoverdoc")
                {
                    return null;
                }
                foreach (var (fid, why) in au.Grievances)
                {
                    var foe = Entity.EntityGetOrNull<Architect>(fid);
                    if (!Placed(foe) || foe == au || !Fresh(foe) || foe.IsCalamity || string.IsNullOrWhiteSpace(why))
                    {
                        continue;
                    }
                    string told = (why.Trim().StartsWith(foe.Name) ? why.Trim() : $"{foe.Name} {why.Trim()}").TrimEnd('.');
                    bool capture = W.rnd.Next(2) == 0;
                    return new[] { new QuestStep {
                        Objective = capture ? "capture" : "confront", SpeakerId = 0,
                        Say = Loc.En("more_connections.the_letter_is_from_is_in", ("au", au.Name), ("told", told), ("foe", foe.Name), ("location", foe.Location.Name)),
                        Journal = capture ? Loc.En("more_connections.make_yield_beat_them_until_they", ("foe", foe.Name), ("au", au.Name), ("location", foe.Location.Name))
                                          : Loc.En("more_connections.confront_named_in_s_letter_and", ("foe", foe.Name), ("au", au.Name), ("location", foe.Location.Name)),
                        DoneLine = Loc.En("more_connections.is_dealt_with", ("foe", foe.Name)),
                    }.Ent("target", foe).Ent("other", au).Val("demand", "leave") };
                }
                if (doc.LetterContent.Recipient is Architect rc && Placed(rc) && Fresh(rc) && rc != au)
                {
                    return new[] { new QuestStep {
                        Objective = "talk", SpeakerId = 0,
                        Say = Loc.En("more_connections.the_letter_was_meant_for_in", ("rc", rc.Name), ("location", rc.Location.Name)),
                        Journal = Loc.En("more_connections.take_word_of_the_letter_to", ("rc", rc.Name), ("location", rc.Location.Name)),
                        DoneLine = Loc.En("more_connections.listens_and_goes_pale", ("rc", rc.Name)),
                    }.Ent("who", rc) };
                }
                return null;
            }));

            // an item you carry
            QuestModules.Register(new Link("item.offer", "item", (c, e) =>
            {
                var it = e as Object; var asker = c.Asker;
                if (it == null || asker == null || !it.Materials.Any(m => m.Type == "metal" || m.Type == "gemstone") || c.Plan?.Steps.Any(s => s.Objective == "offer") == true)
                {
                    return null;
                }
                var temple = W.AllLocations.Where(l => l != null && W.SettlementTypes.Contains(l.Type) && l.AllStructures.Any(s => s.Type == "shrine" && !s.Burned) && Dist(l, asker.Location) <= 8)
                                           .OrderBy(l => Dist(l, asker.Location)).ThenBy(l => l.ID).FirstOrDefault();
                if (temple == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "offer", SpeakerId = asker.ID,
                    Say = Loc.En("more_connections.before_it_comes_home_take_it", ("temple", temple.Name)),
                    Journal = Loc.En("more_connections.offer_at_the_shrine_in_give", ("it", it.Name ?? "it"), ("temple", temple.Name)),
                    DoneLine = Loc.En("more_connections.it_comes_back_changed_gleaming"),
                }.Ent("place", temple) };
            }));

            // the forge, ore, devices
            QuestModules.Register(new Link("forge.craft", "place", (c, e) =>
            {
                var l = e as Location;
                if (c.Step.Objective != "gather" || c.Step.V("type") != "ore" || l == null || !l.AllStructures.Any(s => s.Type == "forge" && !s.Burned))
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "craft", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("more_connections.good_ore_now_smelt_it_at", ("l", l.Name)),
                    Journal = Loc.En("more_connections.smelt_the_ore_into_a_bar", ("l", l.Name)),
                    DoneLine = Loc.En("more_connections.a_good_heavy_bar"),
                }.Val("type", "bar").Ent("place", l) };
            }));
            QuestModules.Register(new Link("craft.repair", "place", (c, e) =>
            {
                var l = e as Location;
                if (c.Step.Objective != "craft" || c.Step.V("type") != "bar" || l == null)
                {
                    return null;
                }
                var dev = BuiltInConnections.DevicesNear(l, 6).FirstOrDefault(d => !d.ConsoleOn && Fresh(d));
                if (dev == null)
                {
                    return null;
                }
                dev.RepairPart = "bar";
                string purpose = Devices.Purpose(dev);
                return new[] { new QuestStep {
                    Objective = "repair", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("more_connections.that_bar_is_for_the_at", ("purpose", purpose), ("consoleDropLocation", dev.ConsoleDropLocation.Name)),
                    Journal = Loc.En("more_connections.mend_the_at_with_the_bar", ("purpose", purpose), ("consoleDropLocation", dev.ConsoleDropLocation.Name)),
                    DoneLine = Loc.En("more_connections.the_runs_again", ("purpose", purpose)),
                }.Ent("device", dev).Val("purpose", purpose) };
            }));

            // the one who asked
            QuestModules.Register(new Link("asker.debt", "asker", (c, e) =>
            {
                var a = e as Architect;
                if (a == null)
                {
                    return null;
                }
                var debtor = W.AllHistoricalArchitects.Where(d => d != null && d.IsAlive && d != a && d.Debts.Any(x => x.Creditor == a.ID) && Placed(d) && Fresh(d)).OrderBy(d => d.ID).FirstOrDefault();
                if (debtor == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "confront", SpeakerId = a.ID,
                    Say = Loc.En("more_connections.and_while_you_re_out_there", ("debtor", debtor.Name), ("location", debtor.Location.Name)),
                    Journal = Loc.En("more_connections.make_pay_what_they_owe", ("debtor", debtor.Name), ("a", a.Name), ("location", debtor.Location.Name)),
                    DoneLine = $"{debtor.Name} pays.",
                }.Ent("target", debtor).Ent("other", a).Val("demand", "pay") };
            }));
            QuestModules.Register(new Link("asker.claim", "asker", (c, e) =>
            {
                var a = e as Architect; var home = a?.Location;
                if (home == null || c.Plan?.Steps.Any(s => s.Objective == "mark") == true || W.rnd.Next(3) != 0)
                {
                    return null;
                }
                var tower = W.AllLocations.Where(o => o != null && o != home && Dist(o, home) <= 8).SelectMany(o => o.AllStructures)
                                          .Where(s => s != null && (s.Type == "watchtower" || s.Type == "spire") && !s.Burned && Where.Of(s) != null && Fresh(s))
                                          .OrderBy(s => Dist(Where.Of(s), home)).ThenBy(s => s.ID).FirstOrDefault();
                if (tower == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "mark", SpeakerId = a.ID,
                    Say = Loc.En("more_connections.one_more_thing_take_my_banner", ("T", Where.Name(tower)), ("of", Where.Of(tower).Name)),
                    Journal = Loc.En("more_connections.plant_s_banner_at_the_top", ("a", a.Name), ("T", Where.Name(tower)), ("of", Where.Of(tower).Name)),
                    DoneLine = Loc.En("more_connections.the_banner_flies"),
                }.Ent("structure", tower) };
            }));
            QuestModules.Register(new Link("asker.forge", "asker", (c, e) =>
            {
                var a = e as Architect; var home = a?.Location;
                if (home == null || !home.AllStructures.Any(s => s.Type == "forge" && !s.Burned) || c.Plan?.Steps.Any(s => s.Objective == "gather") == true || W.rnd.Next(4) != 0)
                {
                    return null; // (now and then: any town with a forge could ask)
                }
                return new[] { new QuestStep {
                    Objective = "gather", SpeakerId = a.ID,
                    Say = Loc.En("more_connections.our_forge_is_short_of_ore"),
                    Journal = Loc.En("more_connections.gather_2_ore_up_on_the", ("a", a.Name), ("home", home.Name)),
                    DoneLine = Loc.En("more_connections.ore_enough"),
                }.Val("type", "ore").Val("count", 2).Ent("place", home) };
            }));
            QuestModules.Register(new Link("asker.ward.repair", "asker", (c, e) =>
            {
                var a = e as Architect;
                var dev = BuiltInConnections.DevicesNear(a?.Location, 6).FirstOrDefault(d => !d.ConsoleOn && Fresh(d));
                if (dev == null || c.Plan?.Steps.Any(s => s.Objective is "repair" or "device" or "network") == true)
                {
                    return null;
                }
                var part = MoreSeeds.PartNear(dev.ConsoleDropLocation, a.Location);
                if (part == null)
                {
                    return null;
                }
                string purpose = Devices.Purpose(dev);
                return new[] { new QuestStep {
                    Objective = "repair", SpeakerId = a.ID,
                    Say = Loc.En("more_connections.the_at_broke_while_you_were", ("purpose", purpose), ("consoleDropLocation", dev.ConsoleDropLocation.Name), ("T", (part != null ? Loc.En("more_connections.a_of_there_s_one", ("type", part.Type), ("first", part.Materials.First().Name), ("questLocate", QuestLocate.Where(part))) : Loc.En("more_connections.a_metal_bar")))),
                    Journal = Loc.En("more_connections.mend_the_at", ("purpose", purpose), ("consoleDropLocation", dev.ConsoleDropLocation.Name)),
                    DoneLine = Loc.En("more_connections.the_runs_again", ("purpose", purpose)),
                }.Ent("device", dev).Ent("part", part).Val("purpose", purpose) };
            }));

            // a building you held
            QuestModules.Register(new Link("hold.mark", "structure", (c, e) =>
            {
                var s = e as Structure;
                if (s == null || c.Step.Objective != "hold" || c.Plan?.Steps.Any(x => x.Objective == "mark") == true)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "mark", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("more_connections.they_broke_now_let_them_see", ("T", Where.Name(s))),
                    Journal = Loc.En("more_connections.plant_the_banner_at_the_top", ("T", Where.Name(s)), ("of", Where.Of(s)?.Name)),
                    DoneLine = Loc.En("more_connections.the_banner_flies_over_the_town"),
                }.Ent("structure", s) };
            }));
        }
    }
}
