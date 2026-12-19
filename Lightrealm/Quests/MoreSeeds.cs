using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public static class MoreSeeds
    {
        static World W => Game1.GameWorld;
        static Party P => W?.GamePlayerAssociation?.ActiveParty;
        static string First(Architect a) => a.Name.Split(' ')[0];
        static string Cap(string s) => Game1.Capitalize(s);
        static int Dist(Location a, Location b) => a?.Region == null || b?.Region == null ? int.MaxValue : Math.Abs(a.Region.X - b.Region.X) + Math.Abs(a.Region.Z - b.Region.Z);
        static int PartyLevel => P == null || P.Architects.Count == 0 ? 1 : (int)Math.Round(P.Architects.Average(a => a.Level));

        static bool CanAskAnywhere(Architect a) => a != null && QuestGen.Here(a) && a.IsAlive && !a.Bound && !QuestGen.InParty(a) && QuestGen.Free(a) && a.Location != null && a.Profession != "trader" && QuestLocate.Reachable(a) && !a.IsCalamity && (P == null || P.Architects.Count == 0 || P.Architects.Any(m => m.IsAlive && CommandProcessor.CanUnderstandEachOther(a, m)));

        static List<Architect> Reps(string civType) => W.AllHistoricalArchitects.Where(a => CanAskAnywhere(a) && a.Location?.HomeCivilization?.Type == civType && W.HumanoidRaces.Contains(a.Race)).OrderBy(a => a.ID).ToList();
        static List<Architect> RaceReps(string race) => W.AllHistoricalArchitects.Where(a => CanAskAnywhere(a) && a.Race?.Name == race).OrderBy(a => a.ID).ToList();

        internal static Architect Voice(Location l)
        {
            if (l == null)
            {
                return null;
            }
            if (l.Government is Architect lead && QuestGen.CanAsk(lead) && lead.Location == l)
            {
                return lead;
            }
            return l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.Location == l && QuestGen.CanAsk(a)).OrderBy(a => a.ID).FirstOrDefault();
        }

        static Structure Hall(Location l) => l?.AllStructures?.Where(s => s != null && !s.Burned && s.Block != null).OrderBy(s => s.Type switch { "prism" => 0, "tavern" => 1, "market" => 2, "shrine" => 3, "library" => 4, _ => 9 }).ThenBy(s => s.ID).FirstOrDefault();

        public static void RegisterAll()
        {
            void Add(string id, Func<World, QuestGen.Seeded> f)
            {
                if (!QuestGen.Seeds.Any(s => s.Id == id))
                {
                    QuestGen.Seeds.Add((id, f));
                }
            }
            Add("raid", Raid);
            Add("razed", Razed);
            Add("repair", Repair);
            Add("network", Network);
            Add("letter", Letter);
            Add("commission", Commission);
            Add("claim", Claim);
            Add("pirate", Pirate);
            Add("druid", Druid);
            Add("cultist", Cultist);
            Add("anarchist", Anarchist);
            Add("scavenger", Scavenger);
            Add("isofractal", Isofractal);
            Add("warfront", WarQuests.Warfront);
        }

        // history

        static QuestGen.Seeded Raid(World w)
        {
            var found = new List<(Architect Lead, Architect Raider, Structure Hall, Location At)>();
            foreach (var ev in QuestLocate.EventsOfKind("genericattack").Where(e => e.ActorId != 0))
            {
                var raider = Entity.EntityGetOrNull<Architect>(ev.ActorId);
                var l = ev.Entities.OfType<Location>().FirstOrDefault();
                if (raider == null || !raider.IsAlive || l == null || !w.SettlementTypes.Contains(l.Type))
                {
                    continue;
                }
                var lead = Voice(l);
                if (lead == null)
                {
                    continue;
                }
                var hall = Hall(l);
                if (hall == null || !QuestGen.Free(hall))
                {
                    continue;
                }
                found.Add((lead, raider, hall, l));
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (le, ra, ha, at) = found[w.rnd.Next(found.Count)];
            var st = new QuestStep
            {
                Objective = "hold", SpeakerId = le.ID,
                Say = Loc.En("more_seeds.s_people_hit_us_before_and", ("ra", ra.Name), ("T", Where.Name(ha))),
                Journal = Loc.En("more_seeds.hold_in_against_s_raiders_for", ("T", Where.Name(ha)), ("at", at.Name), ("ra", ra.Name), ("le", le.Name)),
                DoneLine = Loc.En("more_seeds.the_raiders_break_and_run_holds", ("at", at.Name)),
            }.Ent("structure", ha).Ent("raider", ra).Val("cycles", 900).Val("waves", 3);
            st.Guard("waves", ("count", "3")); st.Obstacles.Last().Ents["sender"] = ra.ID;
            st.Vals["preset"] = "1";
            return new QuestGen.Seeded { Asker = le, First = st, Seed = $"{ra.Name} attacked {at.Name}.", Sight = Loc.En("more_seeds.keeps_an_eye_on_the_road", ("cap", Cap(le.ReferredToNames[0]))) };
        }

        static QuestGen.Seeded Razed(World w)
        {
            var found = new List<(Architect Asker, Architect Razer, Structure Theirs, Structure Lost)>();
            foreach (var ev in QuestLocate.EventsOfKind("razebuilding").Where(e => e.ActorId != 0))
            {
                var razer = Entity.EntityGetOrNull<Architect>(ev.ActorId);
                var lost = ev.Entities.OfType<Structure>().FirstOrDefault();
                if (razer == null || !razer.IsAlive || lost == null || !lost.Burned || razer.IsCalamity)
                {
                    continue;
                }
                var theirs = razer.HomeStructure ?? (razer.Group?.Leader == razer ? razer.Location?.AllStructures.FirstOrDefault(x => x != null && x.Type is "keep" or "watchtower" or "barracks" or "hall" && !x.Burned) : null);
                if (theirs == null || theirs.Burned || Where.Of(theirs) == null || !QuestGen.Free(theirs))
                {
                    continue;
                }
                var l = Where.Of(lost);
                var asker = Voice(l);
                if (asker == null || asker == razer)
                {
                    continue;
                }
                found.Add((asker, razer, theirs, lost));
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (a, r, t, lo) = found[w.rnd.Next(found.Count)];
            var at = Where.Of(t);
            var st = new QuestStep
            {
                Objective = "raze", SpeakerId = a.ID,
                Say = Loc.En("more_seeds.burned_to_the_ground_their_own", ("r", r.Name), ("T", Where.Name(lo)), ("TB", Where.Name(t)), ("at", at.Name)),
                Journal = Loc.En("more_seeds.burn_s_in_go_inside_and", ("T", Where.Name(t)), ("r", r.Name), ("at", at.Name), ("a", a.Name)),
                DoneLine = Loc.En("more_seeds.is_ash", ("T", Where.Name(t))),
            }.Ent("structure", t).Ent("target", r);
            return new QuestGen.Seeded { Asker = a, First = st, Seed = $"{r.Name} razed {Where.Name(lo)}.", Sight = Loc.En("more_seeds.smells_of_old_smoke_and_won", ("cap", Cap(a.ReferredToNames[0]))) };
        }

        // devices

        internal static Object PartNear(params Location[] near)
        {
            foreach (var l in near.Where(x => x != null).Distinct())
                foreach (var s in l.AllStructures.Where(s => s != null && !s.Burned).OrderBy(s => s.ID))
                {
                    var o = s.HistoricalObjects.Where(x => x != null && QuestGen.Free(x) && x.Weight <= RecoverObjective.CarryLimit && x.Materials.Any(m => m.Type == "metal") && x.Name == null && x.LetterContent == null)
                                               .OrderBy(x => x.ID).FirstOrDefault();
                    if (o != null && QuestLocate.Item(o).At != null)
                    {
                        return o;
                    }
                }
            return null;
        }

        // A town's device is broken: bring a part and mend it
        static QuestGen.Seeded Repair(World w)
        {
            var found = new List<(Architect Lead, Object Dev)>();
            foreach (var l in w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type)).OrderBy(l => l.ID))
            {
                var lead = Voice(l);
                if (lead == null)
                {
                    continue;
                }
                var dev = BuiltInConnections.DevicesNear(l, 6).FirstOrDefault(d => !d.ConsoleOn);
                if (dev != null)
                {
                    found.Add((lead, dev));
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (le, de) = found[w.rnd.Next(found.Count)];
            string purpose = Devices.Purpose(de);
            var part = PartNear(de.ConsoleDropLocation, le.Location);
            if (part == null)
            {
                return null;
            }
            string partText = part != null ? Loc.En("more_seeds.of_there_s_one", ("type", part.Type), ("first", part.Materials.First().Name), ("questLocate", QuestLocate.Where(part))) : Loc.En("more_seeds.a_metal_bar_smelt_one_from");
            var st = new QuestStep
            {
                Objective = "repair", SpeakerId = le.ID,
                Say = Loc.En("more_seeds.the_at_is_broken_not_just", ("purpose", purpose), ("consoleDropLocation", de.ConsoleDropLocation.Name), ("partText", partText)),
                Journal = Loc.En("more_seeds.mend_the_at_with_a_for", ("purpose", purpose), ("consoleDropLocation", de.ConsoleDropLocation.Name), ("partText", partText), ("le", le.Name)),
                DoneLine = Loc.En("more_seeds.the_shudders_and_runs", ("purpose", purpose)),
            }.Ent("device", de).Ent("part", part).Val("purpose", purpose);
            return new QuestGen.Seeded { Asker = le, First = st, Seed = Loc.En("more_seeds.the_near_is_broken", ("purpose", purpose), ("location", le.Location.Name)), Sight = Loc.En("more_seeds.has_grease_on_their_hands_and", ("cap", Cap(le.ReferredToNames[0]))) };
        }

        static QuestGen.Seeded Network(World w)
        {
            var found = new List<(Architect Lead, List<Object> Devs)>();
            foreach (var l in w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type)).OrderBy(l => l.ID))
            {
                var lead = Voice(l);
                if (lead == null)
                {
                    continue;
                }
                var first = BuiltInConnections.DevicesNear(l, 6).FirstOrDefault(d => !d.ConsoleOn);
                if (first == null)
                {
                    continue;
                }
                var net = Devices.NetworkOf(first).Where(d => !d.ConsoleOn && d.QuestConsoleUsedFor == null && !w.PlotUsed.Contains(d.ID) && !Quest.AtGreatBase(d)).Take(3).ToList();
                if (net.Count >= 2)
                {
                    found.Add((lead, net));
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (le, ds) = found[w.rnd.Next(found.Count)];
            string purpose = Devices.Purpose(ds[0]);
            var st = new QuestStep
            {
                Objective = "network", SpeakerId = le.ID,
                Say = Loc.En("more_seeds.the_s_work_as_one_and", ("purpose", purpose), ("T", string.Join(", ", ds.Select(d => d.ConsoleDropLocation.Name).Distinct()))),
                Journal = Loc.En("more_seeds.wake_every_of_the_network_starting", ("purpose", purpose), ("ds", ds.Count), ("consoleDropLocation", ds[0].ConsoleDropLocation.Name), ("le", le.Name)),
                DoneLine = Loc.En("more_seeds.the_whole_network_hums_at_once", ("purpose", purpose)),
            }.Ent("device", ds[0]).Ent("device2", ds[1]).Ent("device3", ds.ElementAtOrDefault(2)).Val("on", "true").Val("purpose", purpose);
            return new QuestGen.Seeded { Asker = le, First = st, Seed = Loc.En("more_seeds.the_network_near_is_dark", ("purpose", purpose), ("location", le.Location.Name)), Sight = Loc.En("more_seeds.is_studying_a_map_covered_in", ("cap", Cap(le.ReferredToNames[0]))) };
        }

        // found notes

        static QuestGen.Seeded Letter(World w)
        {
            var found = new List<(Object Doc, Architect Author, Architect Foe, string Why)>();
            foreach (var l in w.AllLocations.Where(l => l != null && l.Districts.Count > 0).OrderBy(l => l.ID))
                foreach (var s in l.AllStructures.Where(s => s != null && !s.Burned).OrderBy(s => s.ID))
                    foreach (var o in s.HistoricalObjects.Where(o => o?.LetterContent != null && QuestGen.Free(o)).OrderBy(o => o.ID))
                    {
                        var au = o.LetterContent.Author;
                        if (au == null || !au.IsAlive || QuestGen.InParty(au) || !QuestGen.Free(au))
                        {
                            continue;
                        }
                        foreach (var (fid, why) in au.Grievances)
                        {
                            var foe = Entity.EntityGetOrNull<Architect>(fid);
                            if (!QuestLocate.Reachable(foe) || !QuestGen.Free(foe) || QuestGen.InParty(foe) || foe == au || foe.IsCalamity || string.IsNullOrWhiteSpace(why))
                            {
                                continue;
                            }
                            found.Add((o, au, foe, why.Trim())); break;
                        }
                    }
            if (found.Count == 0)
            {
                return null;
            }
            var (doc, a, f, reason) = found[w.rnd.Next(found.Count)];
            string told = (reason.StartsWith(f.Name) ? reason : $"{f.Name} {reason}").Replace("your community", "our community").Replace(" your ", " my ").TrimEnd('.');
            bool alive = w.rnd.Next(2) == 0;
            var st = new QuestStep
            {
                Objective = alive ? "capture" : "kill", SpeakerId = 0,
                Say = Loc.En("more_seeds.between_the_lines_of_has_written", ("doc", doc.ReferredToNames[0]), ("a", a.Name), ("told", told), ("location", f.Location.Name)),
                Journal = Loc.En("more_seeds.as_s_letter_asks", ("T", (alive ? "Make" : "Kill")), ("f", f.Name), ("TB", (alive ? " yield" : "")), ("a", a.Name), ("location", f.Location.Name)),
                DoneLine = alive ? $"{f.Name} yields." : Loc.En("more_seeds.is_dead", ("f", f.Name)),
            }.Ent("target", f);
            return new QuestGen.Seeded { Asker = a, First = st, Seed = $"{a.Name}'s letter: {told}", Hook = doc };
        }

        // commissions

        static QuestGen.Seeded Commission(World w)
        {
            var found = new List<Architect>();
            foreach (var l in w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type) && l.AllStructures.Any(s => s.Type == "forge" && !s.Burned)).OrderBy(l => l.ID))
                foreach (var a in w.AllHistoricalArchitects.Where(a => a != null && a.Location == l && QuestGen.CanAsk(a)).OrderBy(a => a.ID).Take(2)) found.Add(a);
            if (found.Count == 0)
            {
                return null;
            }
            var asker = found[w.rnd.Next(found.Count)];
            int n = 2 + 2 * w.rnd.Next(2);
            var st = new QuestStep
            {
                Objective = "gather", SpeakerId = asker.ID,
                Say = Loc.En("more_seeds.the_forge_in_has_gone_cold", ("location", asker.Location.Name), ("n", n)),
                Journal = Loc.En("more_seeds.bring_ore_from_the_snowy_peaks", ("n", n), ("asker", asker.Name), ("location", asker.Location.Name)),
                DoneLine = Loc.En("more_seeds.that_s_enough_ore"),
            }.Val("type", "ore").Val("count", n).Val("biome", "snowpeak").Ent("place", asker.Location);
            return new QuestGen.Seeded { Asker = asker, First = st, Seed = Loc.En("more_seeds.the_forge_in_needs_ore", ("location", asker.Location.Name)), Sight = Loc.En("more_seeds.has_soot_on_their_sleeves_and", ("cap", Cap(asker.ReferredToNames[0]))) };
        }

        // A town wants its banner flying over a tower nearby (another people's)
        static QuestGen.Seeded Claim(World w)
        {
            var found = new List<(Architect Lead, Structure Tower)>();
            foreach (var l in w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type)).OrderBy(l => l.ID))
            {
                var lead = Voice(l);
                if (lead == null)
                {
                    continue;
                }
                var tower = w.AllLocations.Where(o => o != null && o != l && o.HomeCivilization != l.HomeCivilization && Dist(o, l) <= 10)
                                          .SelectMany(o => o.AllStructures).Where(s => s != null && (s.Type == "watchtower" || s.Type == "spire") && !s.Burned && Where.Of(s) != null && QuestGen.Free(s))
                                          .OrderBy(s => Dist(Where.Of(s), l)).ThenBy(s => s.ID).FirstOrDefault();
                if (tower != null)
                {
                    found.Add((lead, tower));
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (le, tw) = found[w.rnd.Next(found.Count)];
            var st = new QuestStep
            {
                Objective = "mark", SpeakerId = le.ID,
                Say = Loc.En("more_seeds.in_looks_down_on_our_roads", ("T", Where.Name(tw)), ("of", Where.Of(tw).Name)),
                Journal = Loc.En("more_seeds.plant_s_banner_at_the_top", ("le", le.Name), ("T", Where.Name(tw)), ("of", Where.Of(tw).Name)),
                DoneLine = Loc.En("more_seeds.the_banner_snaps_in_the_wind"),
            }.Ent("structure", tw);
            st.Guard("knowingguards", ("count", "3"));
            return new QuestGen.Seeded { Asker = le, First = st, Seed = $"{le.Location.Name} wants {Where.Name(tw)}.", Sight = Loc.En("more_seeds.has_a_rolled_banner_under_one", ("cap", Cap(le.ReferredToNames[0]))) };
        }

        // factions

        static QuestGen.Seeded Pirate(World w)
        {
            var reps = Reps("pirate");
            foreach (var rep in reps.OrderBy(_ => w.rnd.Next()))
            {
                var lord = w.AllLocations.Where(l => l?.Type == "spire" && Dist(l, rep.Location) <= 15 && l.Government is Architect g && QuestLocate.Reachable(g) && QuestGen.Free(g) && !g.IsCalamity && (g.Profession == "warlock" || g.Profession == "sorcerer"))
                                         .OrderBy(l => Dist(l, rep.Location)).Select(l => (Architect)l.Government).FirstOrDefault();
                if (lord == null)
                {
                    continue;
                }
                var st = new QuestStep
                {
                    Objective = "kill", SpeakerId = rep.ID,
                    Say = Loc.En("more_seeds.there_s_a_in_a_spire", ("profession", lord.Profession), ("lord", lord.Name), ("location", lord.Location.Name)),
                    Journal = Loc.En("more_seeds.kill_the_of_for_the_pirates", ("lord", lord.Name), ("profession", lord.Profession), ("location", lord.Location.Name), ("locationB", rep.Location.Name)),
                    DoneLine = Loc.En("more_seeds.the_lights_over_go_out", ("location", lord.Location.Name)),
                }.Ent("target", lord);
                if (PartyLevel >= 3)
                {
                    st.Guard("pylons", ("count", "2"));
                }
                st.Guard("beasts", ("count", "1"));
                st.Guard("knowingguards", ("count", "3"));
                st.Vals["preset"] = "1";
                return new QuestGen.Seeded { Asker = rep, First = st, Seed = Loc.En("more_seeds.a_in_a_spire_troubles_the", ("profession", lord.Profession), ("location", rep.Location.Name)), Sight = Loc.En("more_seeds.salt_stained_and_scarred_is_glaring", ("cap", Cap(rep.ReferredToNames[0]))) };
            }
            return null;
        }

        static QuestGen.Seeded Druid(World w)
        {
            if (PartyLevel < 6)
            {
                return null;
            }
            var rep = Reps("druid").OrderBy(_ => w.rnd.Next()).FirstOrDefault();
            if (rep == null)
            {
                return null;
            }
            var heart = w.Shadeheart;
            if (heart != null && heart.IsAlive && !w.ShadeheartSlain && QuestLocate.Reachable(heart) && QuestGen.Free(heart) && w.rnd.Next(3) == 0)
            {
                return new QuestGen.Seeded { Asker = rep, Seed = Loc.En("more_seeds.the_shadeheart_beats_on"), Sight = Loc.En("more_seeds.has_dirt_under_their_nails_and", ("cap", Cap(rep.ReferredToNames[0]))),
                    First = new QuestStep
                    {
                        Objective = "kill", SpeakerId = rep.ID,
                        Say = Loc.En("more_seeds.the_shade_grows_from_one_heart", ("location", heart.Location.Name)),
                        Journal = Loc.En("more_seeds.kill_the_shadeheart_at_for_the", ("location", heart.Location.Name), ("locationB", rep.Location.Name)),
                        DoneLine = Loc.En("more_seeds.the_shadeheart_is_still"),
                    }.Ent("target", heart) };
            }
            var garrison = w.AllLocations.Where(l => l?.Type == "garrison" && l.Districts.Count > 0 && QuestGen.Free(l)).OrderBy(l => Dist(l, rep.Location)).ThenBy(l => l.ID).FirstOrDefault();
            if (garrison == null)
            {
                return null;
            }
            return new QuestGen.Seeded { Asker = rep, Seed = Loc.En("more_seeds.the_shade_holds", ("garrison", garrison.Name)), Sight = Loc.En("more_seeds.has_dirt_under_their_nails_and", ("cap", Cap(rep.ReferredToNames[0]))),
                First = new QuestStep
                {
                    Objective = "clear", SpeakerId = rep.ID,
                    Say = Loc.En("more_seeds.the_shade_has_a_garrison_at", ("garrison", garrison.Name)),
                    Journal = Loc.En("more_seeds.leave_nothing_of_the_shade_alive", ("garrison", garrison.Name), ("location", rep.Location.Name)),
                    DoneLine = Loc.En("more_seeds.is_silent_something_green_may_grow", ("garrison", garrison.Name)),
                }.Ent("place", garrison) };
        }

        static QuestGen.Seeded Cultist(World w)
        {
            var rep = Reps("cultist").OrderBy(_ => w.rnd.Next()).FirstOrDefault();
            if (rep == null)
            {
                return null;
            }
            // half the time
            if (w.rnd.Next(2) == 0 && Relic(w, rep) is QuestGen.Seeded relic)
            {
                return relic;
            }
            var temple = w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type) && (l.PrimaryRace?.Name == "nightfell" || l.PrimaryRace?.Name == "luminarch") && l.AllStructures.Any(s => s.Type == "shrine" && !s.Burned))
                                       .OrderBy(l => Dist(l, rep.Location)).ThenBy(l => l.ID).FirstOrDefault();
            if (temple == null)
            {
                return null;
            }
            string metal = temple.PrimaryRace.Name == "nightfell" ? "shadesteel" : "prismite";
            return new QuestGen.Seeded { Asker = rep, Seed = Loc.En("more_seeds.the_cultists_of_want", ("location", rep.Location.Name), ("metal", metal)), Sight = Loc.En("more_seeds.murmurs_prayers_to_a_god_you", ("cap", Cap(rep.ReferredToNames[0]))),
                First = new QuestStep
                {
                    Objective = "offer", SpeakerId = rep.ID,
                    Say = Loc.En("more_seeds.at_there_s_a_shrine_where", ("temple", temple.Name), ("metal", metal)),
                    Journal = Loc.En("more_seeds.offer_something_of_metal_or_gems", ("temple", temple.Name), ("rep", rep.Name)),
                    DoneLine = Loc.En("more_seeds.it_gleams_with", ("metal", metal)),
                }.Ent("place", temple).Ent("structure", temple.AllStructures.First(s => s.Type == "shrine" && !s.Burned)) };
        }

        static QuestGen.Seeded Relic(World w, Architect rep)
        {
            bool Isofractal(Location l) => l != null && (l.PrimaryRace?.Name == "isofractal" || l.HomeCivilization?.PrimaryInhabitantRace?.Name == "isofractal");
            var item = w.AllArtifacts.Where(o => o?.Name != null && QuestGen.Free(o) && o.AssociatedQuest == null && o.Weight <= RecoverObjective.CarryLimit
                                                 && (o.Imbuements.Count > 0 || o.IsWeapon) && QuestLocate.Item(o) is var at && at.At != null && Isofractal(at.At) && at.Holder == null)
                                     .OrderBy(o => Dist(QuestLocate.Item(o).At, rep.Location)).ThenBy(o => o.ID).FirstOrDefault();
            if (item == null)
            {
                return null;
            }
            var place = QuestLocate.Item(item).At;
            var st = new QuestStep
            {
                Objective = "recover", SpeakerId = rep.ID,
                Say = Loc.En("more_seeds.the_isofractals_of_keep_they_don", ("place", place.Name), ("item", item.Name), ("questLocate", QuestLocate.Where(item))),
                Journal = Loc.En("more_seeds.take_from_the_isofractals_of_for", ("item", item.Name), ("place", place.Name), ("questLocate", QuestLocate.Where(item)), ("rep", rep.Name)),
                DoneLine = Loc.En("more_seeds.is_in_your_hands_it_feels", ("item", item.Name)),
            }.Ent("item", item);
            st.Guard("knowingguards", ("count", "3"));
            if (PartyLevel >= 3)
            {
                st.Guard("traps", ("count", "2"));
            }
            return new QuestGen.Seeded { Asker = rep, Seed = Loc.En("more_seeds.the_cultists_of_want_kept_at", ("location", rep.Location.Name), ("item", item.Name), ("place", place.Name)), Sight = Loc.En("more_seeds.murmurs_prayers_to_a_god_you", ("cap", Cap(rep.ReferredToNames[0]))), First = st };
        }

        // anarchists: strip a capital's prism of everything in it - and live
        static QuestGen.Seeded Anarchist(World w)
        {
            var rep = Reps("anarchist").OrderBy(_ => w.rnd.Next()).FirstOrDefault();
            if (rep == null)
            {
                return null;
            }
            var prism = w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type)).SelectMany(l => l.AllStructures).Where(s => s?.Type == "prism" && !s.Burned && Where.Of(s) != null && QuestGen.Free(s))
                                      .OrderBy(s => Dist(Where.Of(s), rep.Location)).ThenBy(s => s.ID).FirstOrDefault();
            if (prism == null)
            {
                return null;
            }
            var at = Where.Of(prism);
            var st = new QuestStep
            {
                Objective = "strip", SpeakerId = rep.ID,
                Say = Loc.En("more_seeds.the_prism_in_is_where_they", ("at", at.Name)),
                Journal = Loc.En("more_seeds.strip_the_prism_in_of_everything", ("at", at.Name), ("rep", rep.Name)),
                DoneLine = Loc.En("more_seeds.the_prism_stands_empty"),
            }.Ent("structure", prism);
            st.Guard("knowingguards", ("count", "4"));
            st.Guard("lockeddoor");
            if (at.Government is Architect gov && gov.IsAlive)
            {
                st.Guard("ambush", ("chance", "75"), ("count", "3"));
                st.Obstacles.Last().Ents["sender"] = gov.ID;
            }
            st.Vals["preset"] = "1";
            return new QuestGen.Seeded { Asker = rep, First = st, Seed = Loc.En("more_seeds.the_anarchists_of_hate_the_prism", ("location", rep.Location.Name), ("at", at.Name)), Sight = Loc.En("more_seeds.is_scratching_a_crossed_out_prism", ("cap", Cap(rep.ReferredToNames[0]))) };
        }

        static readonly HashSet<string> Haunts = new() { "lair", "tomb", "hoard", "ruin", "sanctum", "keep", "cave", "den" };

        // scavengers: the shiniest thing in a lair, ruin or tomb within reach
        static QuestGen.Seeded Scavenger(World w)
        {
            var rep = Reps("scavenger").OrderBy(_ => w.rnd.Next()).FirstOrDefault();
            if (rep == null)
            {
                return null;
            }
            var best = w.AllLocations.Where(l => l != null && l != rep.Location && Dist(l, rep.Location) <= 20 && (Haunts.Contains(l.Type) || w.CalamityStructures.Contains(l.Type)))
                                     .SelectMany(l => l.AllStructures).SelectMany(s => s.HistoricalObjects)
                                     .Where(o => o != null && QuestGen.Free(o) && o.Weight <= RecoverObjective.CarryLimit && o.Materials.Any(m => m.Type == "gemstone" || m.Type == "metal") && QuestLocate.Item(o).At != null)
                                     .OrderByDescending(o => o.Value()).ThenBy(o => o.ID).FirstOrDefault();
            if (best == null)
            {
                return null;
            }
            string what = best.Name ?? $"a {best.Materials.First().Name} {best.Type}";
            return new QuestGen.Seeded { Asker = rep, Seed = Loc.En("more_seeds.the_scavengers_of_have_their_eye", ("location", rep.Location.Name), ("what", what)), Sight = Loc.En("more_seeds.is_weighing_a_handful_of_trinkets", ("cap", Cap(rep.ReferredToNames[0]))),
                First = new QuestStep
                {
                    Objective = "recover", SpeakerId = rep.ID,
                    Say = Loc.En("more_seeds.word_is_there_s_a_real", ("what", what), ("questLocate", QuestLocate.Where(best))),
                    Journal = Loc.En("more_seeds.recover_for_the_scavengers_of", ("what", what), ("questLocate", QuestLocate.Where(best)), ("location", rep.Location.Name)),
                    DoneLine = Loc.En("more_seeds.now_that_s_a_find"),
                }.Ent("item", best), Belongs = best };
        }

        // Isofractal: an artifact taken from them, still with the thief
        static QuestGen.Seeded Isofractal(World w)
        {
            var rep = RaceReps("isofractal").OrderBy(_ => w.rnd.Next()).FirstOrDefault();
            if (rep == null)
            {
                return null;
            }
            var item = w.AllArtifacts.Where(o => o?.Provenance != null && o.Name != null && QuestGen.Free(o) && o.Provenance.Any(p => (p.StartsWith("Taken") || p.StartsWith("Stolen")) && p.Contains(rep.Location.Name)) && QuestLocate.Item(o).At != null && o.Weight <= RecoverObjective.CarryLimit)
                                     .OrderBy(o => o.ID).FirstOrDefault();
            if (item == null)
            {
                return null;
            }
            var thief = BuiltInConnections.ThiefOf(item);
            return new QuestGen.Seeded { Asker = rep, Belongs = item, Seed = Loc.En("more_seeds.was_taken_from", ("item", item.Name), ("location", rep.Location.Name)), Sight = Loc.En("more_seeds.flickers_between_angles_as_if_missing", ("cap", Cap(rep.ReferredToNames[0]))),
                First = new QuestStep
                {
                    Objective = "recover", SpeakerId = rep.ID,
                    Say = Loc.En("more_seeds.was_ours_it_is_the_pattern", ("item", item.Name), ("T", (thief != null ? thief.Name + (" " + Loc.En("more_seeds.took_it") + " ") : "")), ("questLocate", QuestLocate.Where(item))),
                    Journal = Loc.En("more_seeds.recover_for_of", ("item", item.Name), ("rep", rep.Name), ("location", rep.Location.Name), ("questLocate", QuestLocate.Where(item))),
                    DoneLine = Loc.En("more_seeds.is_in_your_hands", ("item", item.Name)),
                }.Ent("item", item).Ent("thief", thief).Ent("holder", QuestLocate.Item(item).Holder) };
        }

        // Shade: talk a border town's captain into leaving the gate unwatched
        static QuestGen.Seeded Shade(World w)
        {
            var rep = RaceReps("shade").OrderBy(_ => w.rnd.Next()).FirstOrDefault();
            if (rep == null)
            {
                return null;
            }
            var garrisons = w.AllLocations.Where(l => l?.Type == "garrison").ToList();
            var town = w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type) && garrisons.Any(g => Dist(g, l) <= 8) && l.Government is Architect cap && QuestLocate.Reachable(cap) && QuestGen.Free(cap) && !QuestGen.InParty(cap))
                                     .OrderBy(l => Dist(l, rep.Location)).ThenBy(l => l.ID).FirstOrDefault();
            if (town == null)
            {
                return null;
            }
            var captain = (Architect)town.Government;
            return new QuestGen.Seeded { Asker = rep, Seed = Loc.En("more_seeds.the_shade_wants_s_gate_open", ("town", town.Name)), Sight = Loc.En("more_seeds.stands_very_still_in_the_shadows", ("cap", Cap(rep.ReferredToNames[0]))),
                First = new QuestStep
                {
                    Objective = "persuade", SpeakerId = rep.ID,
                    Say = Loc.En("more_seeds.keeps_the_gate_at_one_night", ("captain", captain.Name), ("town", town.Name)),
                    Journal = Loc.En("more_seeds.persuade_of_to_leave_the_gate", ("captain", captain.Name), ("town", town.Name)),
                    DoneLine = Loc.En("more_seeds.agrees_to_look_the_other_way", ("captain", captain.Name)),
                }.Ent("target", captain).Val("ask", "leave_gate") };
        }
    }
}
