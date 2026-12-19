using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public sealed class Link : IConnection
    {
        public string Id { get; }
        public string From { get; }
        readonly Func<StepCtx, Entity, IEnumerable<QuestStep>> _propose;
        public Link(string id, string from, Func<StepCtx, Entity, IEnumerable<QuestStep>> propose) { Id = id; From = from; _propose = propose; }
        public IEnumerable<QuestStep> Propose(StepCtx last, Entity fact)
        {
            foreach (var s in _propose(last, fact) ?? Enumerable.Empty<QuestStep>())
                if (s != null)
                {
                    s.Link = Id;
                    yield return s;
                }
        }
    }

    public static class BuiltInConnections
    {
        static World W => Game1.GameWorld;
        static string First(Entity e) => e is Architect a ? a.Name.Split(' ')[0] : e?.Name;
        static bool Placed(Architect a) => QuestLocate.Reachable(a);

        public static Architect ThiefOf(Object o)
        {
            if (o?.Provenance == null)
            {
                return null;
            }
            foreach (var a in W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive).OrderBy(a => a.ID))
                if (o.Provenance.Any(p => (p.StartsWith("Taken") || p.StartsWith("Stolen")) && p.Contains(" by " + a.Name)) )
                {
                    return a;
                }
            return null;
        }

        public static IEnumerable<Object> DevicesNear(Location l, int range)
        {
            if (l?.Region == null)
            {
                return Enumerable.Empty<Object>();
            }
            return W.QuestConsoles.Where(o => o != null && o.QuestConsoleUsedFor == null && o.ConsoleDropLocation?.Region != null && !Quest.AtGreatBase(o)
                                              && Math.Abs(o.ConsoleDropLocation.Region.X - l.Region.X) + Math.Abs(o.ConsoleDropLocation.Region.Z - l.Region.Z) <= range
                                              && !W.PlotUsed.Contains(o.ID))
                                  .OrderBy(o => Math.Abs(o.ConsoleDropLocation.Region.X - l.Region.X) + Math.Abs(o.ConsoleDropLocation.Region.Z - l.Region.Z)).ThenBy(o => o.ID);
        }

        public static string[] Purposes => Devices.Purposes;
        public static string PurposeOf(Object device) => Devices.Purpose(device);

        public static void RegisterAll()
        {
            // from an item you recovered
            QuestModules.Register(new Link("item.ward", "item", (c, e) =>
            {
                var item = e as Object; var asker = c.Asker;
                var home = asker?.Location;
                var dev = DevicesNear(home, 6).FirstOrDefault(d => !d.ConsoleOn);
                if (item == null || dev == null)
                {
                    return null;
                }
                string purpose = PurposeOf(dev);
                return new[] { new QuestStep {
                    Objective = "device",
                    Say = Loc.En("built_in_connections.turning_over_you_find_the_mark", ("item", item.ReferredToNames[0]), ("purpose", purpose), ("purposeB", purpose), ("home", home.Name)),
                    Journal = Loc.En("built_in_connections.use_to_reactivate_the_near_in", ("item", item.Name), ("purpose", purpose), ("home", home.Name), ("consoleDropLocation", dev.ConsoleDropLocation.Name)),
                    DoneLine = Loc.En("built_in_connections.the_hums_back_to_life", ("purpose", purpose)),
                }.Ent("device", dev).Ent("item", item).Val("on", "true").Val("purpose", purpose) };
            }));

            QuestModules.Register(new Link("item.thief.capture", "item", (c, e) =>
            {
                var thief = ThiefOf(e as Object);
                if (!Placed(thief) || thief.IsCalamity)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "capture", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("built_in_connections.getting_it_back_isn_t_enough", ("thief", thief.Name), ("location", thief.Location.Name)),
                    Journal = Loc.En("built_in_connections.capture_in_alive", ("thief", thief.Name), ("location", thief.Location.Name)),
                    DoneLine = Loc.En("built_in_connections.gives_up", ("thief", thief.Name)),
                }.Ent("target", thief).Ent("bring", c.Asker) };
            }));

            QuestModules.Register(new Link("item.thief.kill", "item", (c, e) =>
            {
                var thief = ThiefOf(e as Object);
                if (!Placed(thief))
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "kill", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("built_in_connections.will_only_take_it_again_they", ("thief", thief.Name), ("location", thief.Location.Name)),
                    Journal = Loc.En("built_in_connections.kill_in", ("thief", thief.Name), ("location", thief.Location.Name)),
                    DoneLine = Loc.En("built_in_connections.won_t_steal_again", ("thief", thief.Name)),
                }.Ent("target", thief) };
            }));

            // from a thief / target you dealt with
            QuestModules.Register(new Link("thief.haul", "target", (c, e) =>
            {
                var thief = e as Architect;
                if (thief == null)
                {
                    return null;
                }
                // something else they took, still where they left it
                var other = W.AllArtifacts.Where(o => o?.Provenance != null && o.Name != null && !W.PlotUsed.Contains(o.ID) && o.AssociatedQuest == null
                                                      && o.Weight <= RecoverObjective.CarryLimit && o.Provenance.Any(p => (p.StartsWith("Taken") || p.StartsWith("Stolen")) && p.Contains(" by " + thief.Name)))
                                          .OrderBy(o => o.ID).FirstOrDefault(o => QuestLocate.Item(o).At != null);
                if (other == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "recover", SpeakerId = thief.ID,
                    Say = Loc.En("built_in_connections.fine_you_want_the_rest_take", ("other", other.Name), ("questLocate", QuestLocate.Where(other))),
                    Journal = $"Recover {other.Name}: {QuestLocate.Where(other)}.",
                    DoneLine = Loc.En("built_in_connections.is_yours", ("other", other.Name)),
                }.Ent("item", other).Ent("thief", thief) };
            }));

            QuestModules.Register(new Link("target.home", "target", (c, e) =>
            {
                var t = e as Architect;
                var house = t?.HomeStructure;
                var keep = house?.HistoricalObjects.Where(o => o?.Name != null && !W.PlotUsed.Contains(o.ID) && o.AssociatedQuest == null && o.Weight <= RecoverObjective.CarryLimit).OrderBy(o => o.ID).FirstOrDefault();
                if (keep == null)
                {
                    return null;
                }
                string where = house.Block?.District?.Location?.Name ?? Loc.En("built_in_connections.their_town");
                return new[] { new QuestStep {
                    Objective = "recover", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("built_in_connections.kept_at_in_that_belongs_with", ("first", First(t)), ("keep", keep.Name), ("house", house.Name), ("where", where)),
                    Journal = Loc.En("built_in_connections.recover_from_in", ("keep", keep.Name), ("house", house.Name), ("where", where)),
                    DoneLine = Loc.En("built_in_connections.is_yours_2", ("keep", keep.Name)),
                }.Ent("item", keep).Ent("holder", t) };
            }));

            QuestModules.Register(new Link("target.group", "target", (c, e) =>
            {
                var t = e as Architect;
                var boss = t?.Group?.Leader;
                if (boss == null || boss == t || !Placed(boss))
                {
                    return null;
                }
                bool alive = W.rnd.Next(2) == 0;
                return new[] { new QuestStep {
                    Objective = alive ? "capture" : "kill", SpeakerId = t.ID,
                    Say = Loc.En("built_in_connections.i_only_did_what_told_me", ("boss", boss.Name), ("bossB", boss.Name), ("group", t.Group.Name), ("location", boss.Location.Name)),
                    Journal = Loc.En("built_in_connections.leader_of", ("T", (alive ? "Make" : "Kill")), ("boss", boss.Name), ("group", t.Group.Name), ("TB", (alive ? Loc.En("built_in_connections.yield_beat_them_until_they_surrender") : "")), ("location", boss.Location.Name)),
                    DoneLine = Loc.En("built_in_connections.is_finished", ("boss", boss.Name)),
                }.Ent("target", boss) };
            }));

            QuestModules.Register(new Link("target.captives", "target", (c, e) =>
            {
                var t = e as Architect;
                var held = t?.KidnappedPeopleWhoActuallyMatter.Where(a => a != null && a.IsAlive && a.Bound && Placed(a) && !W.PlotUsed.Contains(a.ID)
                                                                       && a.District != null && a.District.DistrictArchitects.Contains(a)).OrderBy(a => a.ID).FirstOrDefault();
                if (held == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "free", SpeakerId = t.ID,
                    Say = Loc.En("built_in_connections.kill_me_and_rots_they_re", ("held", held.Name), ("location", held.Location.Name)),
                    Journal = Loc.En("built_in_connections.free_held_for_in", ("held", held.Name), ("t", t.Name), ("location", held.Location.Name)),
                    DoneLine = Loc.En("built_in_connections.is_free", ("held", held.Name)),
                }.Ent("captive", held) };
            }));

            QuestModules.Register(new Link("target.grievance", "target", (c, e) =>
            {
                // beaten, they point at the one THEY blame - a real grudge of theirs
                var t = e as Architect;
                if (t == null)
                {
                    return null;
                }
                foreach (var (fid, why) in t.Grievances)
                {
                    var foe = Entity.EntityGetOrNull<Architect>(fid);
                    if (!Placed(foe) || foe == t || foe.IsCalamity || W.PlotUsed.Contains(foe.ID) || string.IsNullOrWhiteSpace(why))
                    {
                        continue;
                    }
                    string told = (why.Trim().StartsWith(foe.Name) ? why.Trim() : $"{foe.Name} {why.Trim()}").Replace("your community", "our community").Replace(" your ", " my ").TrimEnd('.');
                    bool alive = W.rnd.Next(2) == 0;
                    return new[] {
                        new QuestStep {
                            Objective = alive ? "capture" : "kill", SpeakerId = t.ID,
                            Say = Loc.En("built_in_connections.you_think_i_m_the_one", ("told", told), ("location", foe.Location.Name)),
                            Journal = Loc.En("built_in_connections.named_by", ("T", (alive ? "Make" : "Kill")), ("foe", foe.Name), ("TB", (alive ? " yield" : "")), ("t", t.Name), ("location", foe.Location.Name)),
                            DoneLine = alive ? $"{foe.Name} yields." : Loc.En("built_in_connections.is_dead", ("foe", foe.Name)),
                        }.Ent("target", foe),
                        new QuestStep {
                            Objective = "persuade", SpeakerId = t.ID,
                            Say = Loc.En("built_in_connections.as_long_as_walks_free_i", ("told", told), ("foe", foe.Name)),
                            Journal = Loc.En("built_in_connections.persuade_to_let_go_of_their", ("t", t.Name), ("foe", foe.Name)),
                            DoneLine = Loc.En("built_in_connections.lets_it_go", ("t", t.Name)),
                        }.Ent("target", t).Ent("other", foe).Val("ask", "drop_grudge"),
                    };
                }
                return null;
            }));

            QuestModules.Register(new Link("target.rival", "target", (c, e) =>
            {
                var t = e as Architect;
                var rival = t?.RivalIds.Select(Entity.EntityGetOrNull<Architect>).FirstOrDefault(r => Placed(r) && !W.PlotUsed.Contains(r.ID));
                if (rival == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "capture", SpeakerId = t.ID,
                    Say = Loc.En("built_in_connections.this_was_s_doing_as_much", ("rival", rival.Name), ("location", rival.Location.Name)),
                    Journal = Loc.En("built_in_connections.make_s_rival_yield", ("rival", rival.Name), ("t", t.Name), ("location", rival.Location.Name)),
                    DoneLine = $"{rival.Name} yields.",
                }.Ent("target", rival) };
            }));

            // from a captive you freed
            QuestModules.Register(new Link("captive.captor", "captive", (c, e) =>
            {
                var cap = e as Architect;
                var captor = cap?.Master;
                if (!Placed(captor) || captor == cap)
                {
                    return null;
                }
                bool alive = W.rnd.Next(2) == 0;
                return new[] {
                    new QuestStep { Objective = alive ? "capture" : "kill", SpeakerId = cap.ID,
                        Say = Loc.En("built_in_connections.it_was_they_re_in_please", ("captor", captor.Name), ("location", captor.Location.Name)),
                        Journal = $"{(alive ? "Capture" : Loc.En("built_in_connections.kill"))} {captor.Name}, in {captor.Location.Name}.",
                        DoneLine = Loc.En("built_in_connections.won_t_hold_anyone_again", ("captor", captor.Name)) }.Ent("target", captor),
                    new QuestStep { Objective = alive ? "kill" : "capture", SpeakerId = cap.ID,
                        Say = Loc.En("built_in_connections.did_this_go", ("captor", captor.Name), ("location", captor.Location.Name)),
                        Journal = $"{(alive ? Loc.En("built_in_connections.kill") : "Make")} {captor.Name}{(alive ? "" : (" " + Loc.En("built_in_connections.yield_beat_them_until_they_surrender_2")))}, in {captor.Location.Name}.",
                        DoneLine = Loc.En("built_in_connections.is_finished_2", ("captor", captor.Name)) }.Ent("target", captor),
                };
            }));

            QuestModules.Register(new Link("captive.others", "captive", (c, e) =>
            {
                var cap = e as Architect;
                var captor = cap?.Master;
                var other = captor?.KidnappedPeopleWhoActuallyMatter.Where(a => a != null && a != cap && a.IsAlive && a.Bound && Placed(a) && !W.PlotUsed.Contains(a.ID)).OrderBy(a => a.ID).FirstOrDefault();
                if (other == null)
                {
                    return null;
                }
                return new[] { new QuestStep {
                    Objective = "free", SpeakerId = cap.ID,
                    Say = Loc.En("built_in_connections.i_wasn_t_the_only_one", ("other", other.Name), ("location", other.Location.Name)),
                    Journal = Loc.En("built_in_connections.free_held_in", ("other", other.Name), ("location", other.Location.Name)),
                    DoneLine = Loc.En("built_in_connections.is_free_2", ("other", other.Name)),
                }.Ent("captive", other) };
            }));

            // from a device you set
            QuestModules.Register(new Link("device.network", "device", (c, e) =>
            {
                var dev = e as Object;
                var next = DevicesNear(dev?.ConsoleDropLocation, 8).FirstOrDefault(d => d != dev);
                if (next == null)
                {
                    return null;
                }
                bool on = !next.ConsoleOn;
                string purpose = PurposeOf(next);
                return new[] { new QuestStep {
                    Objective = "device",
                    Say = Loc.En("built_in_connections.the_answers_another_far_off_the", ("purposeOf", PurposeOf(dev)), ("purpose", purpose), ("consoleDropLocation", next.ConsoleDropLocation.Name)),
                    Journal = Loc.En("built_in_connections.the_at", ("T", (on ? Loc.En("built_in_connections.reactivate") : Loc.En("built_in_connections.shut_down"))), ("purpose", purpose), ("consoleDropLocation", next.ConsoleDropLocation.Name)),
                    DoneLine = $"The {purpose} {(on ? "wakes" : Loc.En("built_in_connections.goes_quiet"))}.",
                }.Ent("device", next).Val("on", on ? "true" : "false").Val("purpose", purpose) };
            }));

            // from the one who asked (a step back home)
            QuestModules.Register(new Link("asker.rival", "asker", (c, e) =>
            {
                var asker = e as Architect;
                var rival = asker?.RivalIds.Select(Entity.EntityGetOrNull<Architect>).FirstOrDefault(r => Placed(r) && !W.PlotUsed.Contains(r.ID));
                if (rival == null)
                {
                    return null;
                }
                if (W.rnd.Next(2) == 0)
                {
                    return new[] { new QuestStep {
                        Objective = "persuade", SpeakerId = asker.ID,
                        Say = Loc.En("built_in_connections.one_more_thing_and_i_have", ("rival", rival.Name)),
                        Journal = Loc.En("built_in_connections.persuade_s_rival_to_make_peace", ("rival", rival.Name), ("asker", asker.Name), ("location", rival.Location.Name)),
                        DoneLine = Loc.En("built_in_connections.agrees_to_make_peace", ("rival", rival.Name)),
                    }.Ent("target", rival).Ent("other", asker).Val("ask", "make_peace") };
                }
                return new[] { new QuestStep {
                    Objective = "capture", SpeakerId = asker.ID,
                    Say = Loc.En("built_in_connections.one_more_thing_has_been_working", ("rival", rival.Name)),
                    Journal = Loc.En("built_in_connections.make_s_rival_surrender", ("rival", rival.Name), ("asker", asker.Name), ("location", rival.Location.Name)),
                    DoneLine = $"{rival.Name} yields.",
                }.Ent("target", rival) };
            }));
        }
    }
}
