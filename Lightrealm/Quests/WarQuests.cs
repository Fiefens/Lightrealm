using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Quests
{
    public static class WarQuests
    {
        static World W => Game1.GameWorld;
        static int Dist(Region a, Region b) => a == null || b == null ? 999 : Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);

        // A side's town nearest the war's front
        static Location FrontTown(War w, Civilization c) =>
            W.AllLocations.Where(l => l != null && l.HomeCivilization == c && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0 && l.Region != null)
                          .OrderBy(l => w.Frontline.Count == 0 ? Dist(l.Region, EnemyCapital(w, c)?.Region) : w.Frontline.Min(f => Dist(f, l.Region))).ThenBy(l => l.ID).FirstOrDefault();
        static Location EnemyCapital(War w, Civilization c) => WarSim.EnemyIn(w, c)?.Capitol;

        // the enemy's commanders (division leaders) that could be gone after
        public static IEnumerable<(Division D, Location Home)> Officers(War w, Civilization side)
        {
            var enemy = WarSim.EnemyIn(w, side);
            return W.AllLocations.Where(l => l != null && l.HomeCivilization == enemy).OrderBy(l => l.ID)
                    .SelectMany(l => l.Divisions.Where(d => d?.Leader != null && d.Leader.IsAlive && QuestLocate.Reachable(d.Leader) && QuestGen.Free(d.Leader) && !QuestGen.InParty(d.Leader)).Select(d => (d, l)));
        }

        public static Object LostStandard(War w, Civilization side)
        {
            var enemy = WarSim.EnemyIn(w, side);
            return W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.HomeLocation?.HomeCivilization == enemy && QuestLocate.Reachable(a))
                    .SelectMany(a => a.Inventory.Where(o => o?.Type == "banner" && o.Provenance != null && o.Provenance.Any(p => p.StartsWith("Raised by " + side.Name)) && o.Provenance.Any(p => p.StartsWith("Taken by")) && QuestGen.Free(o)))
                    .OrderBy(o => o.ID).FirstOrDefault();
        }

        static QuestStep Mark(QuestStep st, War w, Civilization side) => st.Val("war", w.ID).Val("side", side.ID);

        // A side's towns, nearest the front first, with someone free to ask
        static IEnumerable<(Location Town, Architect Voice)> Voices(War w, Civilization c) =>
            W.AllLocations.Where(l => l != null && l.HomeCivilization == c && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0 && l.Region != null)
                          .OrderBy(l => w.Frontline.Count == 0 ? Dist(l.Region, EnemyCapital(w, c)?.Region) : w.Frontline.Min(f => Dist(f, l.Region))).ThenBy(l => l.ID)
                          .Select(l => (l, MoreSeeds.Voice(l))).Where(x => x.Item2 != null);

        public static QuestGen.Seeded Warfront(World w)
        {
            var sides = w.Wars.Where(x => !x.Ended).OrderBy(x => x.ID).SelectMany(x => new[] { (x, x.Civilization1), (x, x.Civilization2) }).OrderBy(_ => w.rnd.Next()).ToList();
            foreach (var (wa, sd) in sides)
            {
                var (tw, vo) = Voices(wa, sd).FirstOrDefault();
                if (vo == null)
                {
                    continue;
                }
                var enemy = WarSim.EnemyIn(wa, sd);
                string sight = Loc.En("war_quests.keeps_looking_toward_s_border_jaw", ("T", Game1.Capitalize(vo.ReferredToNames[0])), ("enemy", enemy.Name));
                foreach (int kind in new[] { 0, 1, 2 }.OrderBy(_ => w.rnd.Next()))
                {
                    var made = Make(kind, wa, sd, enemy, tw, vo, sight, w);
                    if (made != null)
                    {
                        return made;
                    }
                }
            }
            return null;
        }

        static QuestGen.Seeded Make(int kind, War wa, Civilization sd, Civilization enemy, Location tw, Architect vo, string sight, World w)
        {
            if (kind == 0)
            {
                // our standard, carried off: take it back
                var std = LostStandard(wa, sd);
                if (std == null || !(QuestLocate.Holder(std) is Architect holder))
                {
                    return null;
                }
                return new QuestGen.Seeded { Asker = vo, Seed = Loc.En("war_quests.was_lost_in", ("std", std.Name), ("wa", wa.Name)), Sight = sight,
                    First = Mark(new QuestStep
                    {
                        Objective = "recover", SpeakerId = vo.ID,
                        Say = Loc.En("war_quests.took_from_us_of_carries_it", ("T", Game1.Capitalize(wa.Name)), ("std", std.Name), ("holder", holder.Name), ("enemy", enemy.Name), ("location", holder.Location.Name)),
                        Journal = Loc.En("war_quests.take_back_from_in_for", ("std", std.Name), ("holder", holder.Name), ("location", holder.Location.Name), ("sd", sd.Name), ("wa", wa.Name)),
                        DoneLine = Loc.En("war_quests.is_back_in_friendly_hands", ("std", std.Name)),
                    }.Ent("item", std).Ent("holder", holder), wa, sd) };
            }
            if (kind == 1)
            {
                // their commander
                var officers = Officers(wa, sd).ToList();
                if (officers.Count == 0)
                {
                    return null;
                }
                var (div, home) = officers[w.rnd.Next(officers.Count)];
                bool alive = w.rnd.Next(2) == 0;
                return new QuestGen.Seeded { Asker = vo, Seed = Loc.En("war_quests.leads_in", ("leader", div.Leader.Name), ("div", div.Name), ("wa", wa.Name)), Sight = sight,
                    First = Mark(new QuestStep
                    {
                        Objective = alive ? "capture" : "kill", SpeakerId = vo.ID,
                        Say = Loc.En("war_quests.leads_against_us_without_them_s", ("leader", div.Leader.Name), ("div", div.Name), ("enemy", enemy.Name), ("home", home.Name), ("T", (alive ? Loc.En("war_quests.bring_them_here_alive") : Loc.En("war_quests.end_them")))),
                        Journal = Loc.En("war_quests.commander_of_in_for", ("T", (alive ? "Capture" : "Kill")), ("leader", div.Leader.Name), ("div", div.Name), ("home", home.Name), ("sd", sd.Name), ("wa", wa.Name)),
                        DoneLine = Loc.En("war_quests.has_lost_its_commander", ("div", div.Name)),
                    }.Ent("target", div.Leader).Ent("bring", alive ? vo : null), wa, sd) };
            }
            // hold the town against their nearest division
            var hall = tw.AllStructures.Where(s => s != null && !s.Burned && s.Block != null && QuestGen.Free(s)).OrderBy(s => s.Type switch { "prism" => 0, "tavern" => 1, "market" => 2, _ => 9 }).ThenBy(s => s.ID).FirstOrDefault();
            var ed = W.AllLocations.Where(l => l != null && l.HomeCivilization == enemy && l.Divisions.Count > 0).OrderBy(l => Dist(l.Region, tw.Region)).ThenBy(l => l.ID)
                      .SelectMany(l => l.Divisions.Where(d => d.Leader != null && d.Leader.IsAlive).Select(d => (L: l, D: d))).FirstOrDefault();
            if (hall == null || ed.D == null)
            {
                return null;
            }
            var st = Mark(new QuestStep
            {
                Objective = "hold", SpeakerId = vo.ID,
                Say = Loc.En("war_quests.out_of_is_coming_for_stand", ("D", ed.D.Name), ("L", ed.L.Name), ("tw", tw.Name), ("T", Where.Name(hall))),
                Journal = Loc.En("war_quests.hold_in_against_of", ("T", Where.Name(hall)), ("tw", tw.Name), ("D", ed.D.Name), ("enemy", enemy.Name), ("wa", wa.Name)),
                DoneLine = Loc.En("war_quests.falls_back_from", ("D", ed.D.Name), ("tw", tw.Name)),
            }.Ent("structure", hall).Ent("raider", ed.D.Leader).Val("cycles", 1200).Val("waves", 3), wa, sd);
            st.Guard("waves", ("count", "3")); st.Obstacles.Last().Ents["sender"] = ed.D.Leader.ID;
            st.Vals["preset"] = "1";
            return new QuestGen.Seeded { Asker = vo, First = st, Seed = Loc.En("war_quests.threatens_in", ("D", ed.D.Name), ("tw", tw.Name), ("wa", wa.Name)), Sight = sight };
        }

        public static void RegisterLinks()
        {
            // from the one who asked: their side's war goes on
            QuestModules.Register(new Link("war.officer", "asker", (c, e) =>
            {
                var a = e as Architect; var side = a?.Location?.HomeCivilization;
                var war = side == null ? null : WarSim.WarsOf(side).OrderBy(x => x.ID).FirstOrDefault();
                if (war == null)
                {
                    return null;
                }
                var officers = Officers(war, side).ToList();
                if (officers.Count == 0)
                {
                    return null;
                }
                var (div, home) = officers[W.rnd.Next(officers.Count)];
                return new[] { Mark(new QuestStep
                {
                    Objective = "kill", SpeakerId = a.ID,
                    Say = Loc.En("war_quests.there_s_still_leads_out_of", ("war", war.Name), ("leader", div.Leader.Name), ("div", div.Name), ("home", home.Name)),
                    Journal = Loc.En("war_quests.kill_commander_of_in", ("leader", div.Leader.Name), ("div", div.Name), ("home", home.Name), ("war", war.Name)),
                    DoneLine = Loc.En("war_quests.has_lost_its_commander", ("div", div.Name)),
                }.Ent("target", div.Leader), war, side) };
            }));
            // from an enemy commander dealt with: what they carried off
            QuestModules.Register(new Link("war.standard", "target", (c, e) =>
            {
                var t = e as Architect;
                var std = t?.Inventory.FirstOrDefault(o => o?.Type == "banner" && o.Provenance != null && o.Provenance.Any(p => p.StartsWith("Taken by " + t.Name)) && QuestGen.Free(o));
                if (std == null)
                {
                    return null;
                }
                return new[] { new QuestStep
                {
                    Objective = "recover", SpeakerId = c.Asker?.ID ?? 0,
                    Say = Loc.En("war_quests.still_has_taken_in_battle_take", ("split", t.Name.Split(' ')[0]), ("std", std.Name)),
                    Journal = Loc.En("war_quests.take_from", ("std", std.Name), ("t", t.Name)),
                    DoneLine = Loc.En("war_quests.is_yours", ("std", std.Name)),
                }.Ent("item", std).Ent("holder", t) };
            }));
            // prisoners of war held by a commander
            QuestModules.Register(new Link("war.prisoners", "target", (c, e) =>
            {
                var t = e as Architect;
                var held = t?.KidnappedPeopleWhoActuallyMatter.Where(p => p != null && p.IsAlive && p.Bound && QuestLocate.Reachable(p) && QuestGen.Free(p) && p.District != null && p.District.DistrictArchitects.Contains(p)).OrderBy(p => p.ID).FirstOrDefault();
                if (held == null)
                {
                    return null;
                }
                return new[] { new QuestStep
                {
                    Objective = "free", SpeakerId = t.ID,
                    Say = Loc.En("war_quests.take_then_a_prisoner_of_war", ("held", held.Name), ("location", held.Location.Name)),
                    Journal = Loc.En("war_quests.free_a_prisoner_of_war_held", ("held", held.Name), ("location", held.Location.Name)),
                    DoneLine = Loc.En("built_in_connections.is_free", ("held", held.Name)),
                }.Ent("captive", held) };
            }));
        }

        public static void StepDone(Quest q, QuestStep st, Architect by)
        {
            if (!(int.TryParse(st.V("war"), out int wid) && QuestLocate.Live(wid) is War war) || war.Ended)
            {
                return;
            }
            if (!(int.TryParse(st.V("side"), out int sid) && QuestLocate.Live(sid) is Civilization side))
            {
                return;
            }
            int gain = st.Objective is "kill" or "capture" ? 3 : 2;
            war.Score += side == war.Civilization1 ? gain : -gain;
            var t = st.Ents.TryGetValue("target", out int tid) ? QuestLocate.Live(tid) as Architect : null;
            if (t?.Division != null)
            {
                var div = t.Division;
                div.Architects.Remove(t);
                if (div.Leader == t)
                {
                    div.Leader = div.Architects.FirstOrDefault(x => x != null && x.IsAlive);
                }
                t.Division = null;
                if (div.Leader == null)
                {
                    foreach (var l in W.AllLocations.Where(l => l?.Divisions != null && l.Divisions.Contains(div))) l.Divisions.Remove(div);
                }
            }
            string month = Event.Stamp();
            W.HistoricalEvents.Add(new Event(Loc.En("war_quests.fought_for_in", ("month", month), ("by", by?.Name ?? Loc.En("war_quests.adventurers")), ("side", side.Name), ("war", war.Name), ("doneLine", st.DoneLine)), side.Capitol?.Region, new EntityList<Entity>(new Entity[] { war, side, by }.Where(x => x != null))).Typed("battle", by));
            by?.AnnounceToParty(Loc.S("war_quests.gains_ground_in", ("side", side.Name), ("war", war.Name)), Color.Gold, new EntityList<Entity>() { war });
            // a war tipped far enough by the party ends now
            if (Math.Abs(war.Score) >= WarSim.VictoryScore)
            {
                var winner = war.Score > 0 ? war.Civilization1 : war.Civilization2;
                WarSim.End(war, winner, WarSim.EnemyIn(war, winner), month);
                by?.AnnounceToParty(Loc.S("war_quests.is_over_has_won", ("war", Game1.Capitalize(war.Name)), ("winner", winner.Name)), Color.Gold, new EntityList<Entity>() { war });
            }
        }
    }
}
