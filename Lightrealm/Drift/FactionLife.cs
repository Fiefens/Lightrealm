using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class FactionLife
    {
        static World W => Game1.GameWorld;

        // below this many living members, a faction recruits every month or two
        public const int MinMembers = 5;

        public static readonly string[] Agendas = { "order", "resistance", "enlightenment", "rogue", "vengeance", "dominion", "restoration" };

        public static IEnumerable<Architect> Members(Faction f) =>
            f?.SatelliteGroups == null ? Enumerable.Empty<Architect>()
            : f.SatelliteGroups.Where(g => g != null).SelectMany(g => g.Architects).Where(a => a != null && a.IsAlive).Distinct().OrderBy(a => a.ID);

        public static Faction FactionOf(Architect a)
        {
            if (a == null || W?.AllFactions == null)
            {
                return null;
            }
            foreach (var f in W.AllFactions)
                if (f != null && !f.Dissolved && f.SatelliteGroups.Any(g => g != null && g.Architects.Contains(a)))
                {
                    return f;
                }
            return null;
        }

        public static Architect Leader(Faction f)
        {
            var g = f?.SatelliteGroups?.FirstOrDefault(x => x != null);
            return g?.Leader != null && g.Leader.IsAlive ? g.Leader : Members(f).FirstOrDefault();
        }

        public static Location Core(Faction f)
        {
            if (f == null)
            {
                return null;
            }
            if (f.Organized)
            {
                return f.SatelliteGroups.FirstOrDefault(g => g?.Base != null)?.Base ?? f.Base;
            }
            return f.Base;
        }

        public static Structure CoreStructure(Faction f)
        {
            if (f == null)
            {
                return null;
            }
            if (!f.Organized)
            {
                return f.House != null && !f.House.Burned && f.House.Block != null ? f.House : null;
            }
            var l = Core(f);
            return l?.AllStructures?.Where(s => s != null && !s.Burned && s.Block != null).OrderBy(s => s.Type == l.Type ? 0 : 1).ThenBy(s => s.ID).FirstOrDefault();
        }

        public static Structure HouseOf(Architect a)
        {
            if (a == null || a.HomeStructure == null)
            {
                return null;
            }
            var f = FactionOf(a);
            return f != null && !f.Organized && f.House == a.HomeStructure ? f.House : null;
        }

        public static bool Positive(Faction f) => f.CoreValue == "order" || f.CoreValue == "resistance";

        public static Faction Rival(Faction f)
        {
            if (f == null || f.RivalId == 0)
            {
                return null;
            }
            var r = Entity.EntityGetOrNull<Faction>(f.RivalId);
            return r != null && !r.Dissolved ? r : null;
        }

        static int Dist(Location a, Location b) => a?.Region == null || b?.Region == null ? 9999 : Math.Max(Math.Abs(a.Region.X - b.Region.X), Math.Abs(a.Region.Z - b.Region.Z));
        public static int Tiles(Location a, Location b) => Dist(a, b);

        public static bool NoRecruitTest;

        public static void Tend(World w, Faction f, Action<string, Region, EntityList<Entity>> log)
        {
            if (f == null || f.Dissolved)
            {
                return;
            }
            int month = (int)(w.Cycle / 24192000);
            if (f.LifeMonth == month)
            {
                return;
            }
            f.LifeMonth = month;

            // the dead are let go; a group whose leader is gone gets the most senior of the rest
            foreach (var g in f.SatelliteGroups.Where(g => g != null).ToList())
            {
                g.Architects.RemoveWhere(a => a == null || !a.IsAlive);
                if (g.Leader == null || !g.Leader.IsAlive)
                {
                    var old = g.Leader;
                    var next = g.Architects.Where(a => a.IsAlive && !a.Bound).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (next != null)
                    {
                        g.Leader = next;
                        log(old != null ? Loc.En("faction_life.took_up_the_leadership_of_of", ("next", next.Name), ("g", g.Name), ("f", f.Name), ("old", old.Name)) : Loc.En("faction_life.took_up_the_leadership_of_of_2", ("next", next.Name), ("g", g.Name), ("f", f.Name)),
                            next.Location?.Region ?? Core(f)?.Region, new EntityList<Entity>() { next, g, f });
                    }
                }
            }
            if (f.SatelliteGroups.Count > 1)
            {
                f.SatelliteGroups.RemoveWhere(g => g == null || (g != f.SatelliteGroups[0] && g.Architects.Count == 0));
            }

            var members = Members(f).ToList();
            if (members.Count == 0)
            {
                f.Dissolved = true;
                if (f.CurrentPlan != null)
                {
                    f.CurrentPlan = null;
                }
                log(Loc.En("faction_life.with_the_last_of_its_members", ("f", f.Name)), Core(f)?.Region, new EntityList<Entity>() { f });
                return;
            }

            EnsureAgenda(w, f);
            if (!f.Organized)
            {
                Settle(w, f, members, log);
            }
            else if (Core(f) is Location c && CoreStructure(f) == null && c.AllStructures?.FirstOrDefault(x => x != null && x.Burned && x.Block != null && x.Type == c.Type) is Structure burnt && w.rnd.Next(100) < 20)
            {
                // a razed bastion is rebuilt
                burnt.Burned = false;
                log(Loc.En("faction_life.rebuilt_in_from_its_ashes", ("f", f.Name), ("burnt", burnt.Name), ("c", c.Name)), c.Region, new EntityList<Entity>() { f, burnt, c });
            }
            if (members.Count < MinMembers && !NoRecruitTest && w.rnd.Next(100) < 55)
            {
                RecruitNear(w, f, log);
            }
        }

        // home

        static readonly HashSet<string> HouseTypes = new() { "house", "big house" };

        static void Settle(World w, Faction f, List<Architect> members, Action<string, Region, EntityList<Entity>> log)
        {
            var leader = Leader(f);
            if (f.Base == null || !w.SettlementTypes.Contains(f.Base.Type))
            {
                var home = leader?.HomeLocation != null && w.SettlementTypes.Contains(leader.HomeLocation.Type) ? leader.HomeLocation
                         : members.Select(m => m.HomeLocation).FirstOrDefault(l => l != null && w.SettlementTypes.Contains(l.Type))
                         ?? w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0).OrderBy(l => Dist(l, f.Base ?? leader?.Location)).ThenBy(l => l.ID).FirstOrDefault();
                if (home == null)
                {
                    return;
                }
                f.Base = home;
            }
            if (f.House == null || f.House.Burned || f.House.Block == null || f.House.Owner != f || !(f.Base.AllStructures?.Contains(f.House) ?? false))
            {
                var h = f.Base.AllStructures?.Where(s => s != null && HouseTypes.Contains(s.Type) && !s.Burned && s.Block != null
                                                        && (s.Owner == null || s.Owner == f || (s.Owner is Architect o && !o.IsAlive)))
                                             .OrderBy(s => s.Type == "house" ? 0 : 1).ThenBy(s => s.ID).FirstOrDefault();
                if (h == null)
                {
                    return;
                }
                f.House = h;
                h.Owner = f;
                log(Loc.En("faction_life.bought_in_as_their_house", ("f", f.Name), ("base", Homes.Base(h)), ("baseB", f.Base.Name)), f.Base.Region, new EntityList<Entity>() { f, h, f.Base });
            }
            foreach (var a in members)
            {
                // the governing of a town keeps its own house; the party's and those held stay as they are
                if (a.Bound || a.Transient || a.IsCalamity || InParty(a) || a.Unit != null)
                {
                    continue;
                }
                if (a.Location?.Government == a || a.HomeLocation?.Government == a)
                {
                    continue;
                }
                if (f.CurrentPlan != null && f.CurrentPlan.PlanInitiators.Contains(a))
                {
                    continue; // (off on the plan; they come back when it's done)
                }
                a.HomeLocation = f.Base;
                if (a.HomeStructure != f.House)
                {
                    if (a.HomeStructure != null && a.HomeStructure.Owner == a)
                    {
                        a.HomeStructure.Owner = null;
                    }
                    a.HomeStructure = f.House;
                }
                if (a.Location != f.Base && a.NextMigrationLocation == null)
                {
                    a.NextMigrationLocation = f.Base;
                    a.MigrationReason = Loc.En("faction_life.i_m_going_home_to_s", ("f", f.Name), ("base", f.Base.Name));
                }
            }
        }

        static bool InParty(Architect a) => W?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true || W?.GamePlayerAssociation?.Associates?.Contains(a) == true;

        // people

        public static Architect RecruitNear(World w, Faction f, Action<string, Region, EntityList<Entity>> log)
        {
            var core = Core(f) ?? Leader(f)?.Location;
            if (core == null || f.SatelliteGroups.Count == 0)
            {
                return null;
            }
            var taken = new HashSet<int>(w.AllFactions.Where(x => x != null && !x.Dissolved).SelectMany(x => x.SatelliteGroups).Where(g => g != null).SelectMany(g => g.Architects).Where(a => a != null).Select(a => a.ID));
            bool Ok(Architect a) => a != null && a.IsAlive && !a.Bound && !a.IsCalamity && !a.Transient && a.Unit == null && a.Location != null
                                    && w.HumanoidRaces.Contains(a.Race) && a.Profession != "warlock" && a.Profession != "sorcerer" && a.Profession != "trader" && a.Profession != "guard"
                                    && !taken.Contains(a.ID) && !InParty(a) && a.Location.Government != a && !(a.Location.Government is Group lg && lg.Architects.Contains(a))
                                    && a.Age >= Architect.AdultAge;
            var pool = w.AllHistoricalArchitects.Where(Ok).Select(a => (a, d: Dist(a.Location, core))).Where(x => x.d <= 12).OrderBy(x => x.d).ThenBy(x => x.a.ID).Take(12).Select(x => x.a).ToList();
            if (pool.Count == 0)
            {
                pool = w.AllHistoricalArchitects.Where(Ok).OrderBy(a => Dist(a.Location, core)).ThenBy(a => a.ID).Take(12).ToList();
            }
            if (pool.Count == 0)
            {
                return null;
            }
            var pick = pool[w.rnd.Next(pool.Count)];
            var g = f.SatelliteGroups[0];
            g.Architects.Add(pick);
            if (g.Leader == null || !g.Leader.IsAlive)
            {
                g.Leader = pick;
            }
            pick.NextMigrationLocation = core;
            pick.MigrationReason = Loc.En("faction_life.i_am_headed_to_to_join", ("core", core.Name), ("f", f.Name));
            if (pick.Level < 3)
            {
                pick.Level = 3;
                pick.UpdateProficienciesToCurrentLevel();
            }
            log(Loc.En("faction_life.was_recruited_to_of", ("pick", pick.Name), ("g", g.Name), ("f", f.Name)), core.Region, new EntityList<Entity>() { pick, g, f });
            return pick;
        }

        // plans

        public static void FoilNow(World w, Faction f)
        {
            var p = f?.CurrentPlan;
            if (p == null)
            {
                return;
            }
            var (foiled, why) = p.Foiled();
            if (!foiled)
            {
                why = p.SabotageReason ?? Loc.En("faction_life.unknown_circumstances");
            }
            var by = p.SabotagedById > 0 ? Entity.EntityGetOrNull<Entity>(p.SabotagedById) : null;
            var ents = new EntityList<Entity>() { p, f };
            if (by != null)
            {
                ents.Add(by);
            }
            if (p.PlanLocation != null)
            {
                ents.Add(p.PlanLocation);
            }
            string text = by != null ? Loc.En("faction_life.the_plan_of_was_foiled_by", ("p", p.Name), ("f", f.Name), ("by", by.Name), ("why", why)) : Loc.En("faction_life.the_plan_was_foiled_due_to", ("p", p.Name), ("why", why));
            w.HistoricalEvents.Add(new Event($"{Event.Stamp()} {text}", p.PlanLocation?.Region ?? Core(f)?.Region, ents).Typed("plan_foiled", by));
            f.PlansFoiled++;
            foreach (var a in p.PlanInitiators.Where(a => a != null && a.IsAlive && !a.Bound))
                if (a.HomeLocation != null && a.Location != a.HomeLocation)
                {
                    a.NextMigrationLocation = a.HomeLocation;
                    a.MigrationReason = Loc.En("faction_life.it_came_to_nothing_i_m");
                }
            f.CurrentPlan = null;
        }

        // agenda and rival

        public static void EnsureAgenda(World w, Faction f)
        {
            if (string.IsNullOrEmpty(f.Agenda))
            {
                string[] from = f.CoreValue switch
                {
                    "order" => new[] { "order", "order", "dominion" },
                    "resistance" => new[] { "resistance", "resistance", "vengeance" },
                    "enlightenment" => new[] { "enlightenment", "enlightenment", "restoration" },
                    _ => new[] { "rogue", "rogue", "dominion" },
                };
                f.Agenda = from[w.rnd.Next(from.Length)];
            }
            if (Rival(f) == null)
            {
                var core = Core(f);
                var others = w.AllFactions.Where(x => x != null && x != f && !x.Dissolved && Members(x).Any()).ToList();
                var pick = others.Where(x => Positive(x) != Positive(f)).OrderBy(x => Dist(Core(x), core)).ThenBy(x => x.ID).FirstOrDefault()
                        ?? others.OrderBy(x => Dist(Core(x), core)).ThenBy(x => x.ID).FirstOrDefault();
                f.RivalId = pick?.ID ?? 0;
            }
        }

        public static HashSet<Location> AgendaTargets(Faction f)
        {
            var set = new HashSet<Location>();
            var r = Rival(f);
            if (r == null)
            {
                return set;
            }
            if (Core(r) is Location c)
            {
                set.Add(c);
            }
            foreach (var o in r.Outposts)
            {
                if (o != null)
                {
                    set.Add(o);
                }
            }
            foreach (var m in Members(r))
            {
                if (m.Location != null)
                {
                    set.Add(m.Location);
                }
            }
            return set;
        }

        // the agenda in one sentence, for the Drift synopsis and the job giver
        public static string AgendaLine(Faction f)
        {
            var r = Rival(f);
            string rn = r?.Name ?? Loc.En("faction_life.those_who_stand_against_us");
            string home = Core(f)?.Name ?? Loc.En("faction_life.our_lands");
            return f.Agenda switch
            {
                "order" => Loc.En("faction_life.keeps_order_around_outlaws_thieves_and", ("f", f.Name), ("home", home), ("rn", rn)),
                "resistance" => Loc.En("faction_life.resists_would_rule_the_lands_around", ("f", f.Name), ("rn", rn), ("home", home)),
                "enlightenment" => Loc.En("faction_life.seeks_what_was_lost_relics_writings", ("f", f.Name), ("rn", rn)),
                "rogue" => Loc.En("faction_life.answers_to_no_one_it_takes", ("f", f.Name), ("rn", rn)),
                "vengeance" => Loc.En("faction_life.wants_vengeance_on_for_what_was", ("f", f.Name), ("rn", rn)),
                "dominion" => Loc.En("faction_life.means_to_rule_the_lands_around", ("f", f.Name), ("home", home), ("rn", rn)),
                "restoration" => Loc.En("faction_life.sets_right_what_was_taken_stolen", ("f", f.Name), ("rn", rn)),
                _ => Loc.En("faction_life.has_its_own_ends", ("f", f.Name)),
            };
        }
    }
}
