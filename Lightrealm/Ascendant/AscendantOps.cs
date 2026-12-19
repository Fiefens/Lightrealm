using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class AscendantOps
    {
        public const int PrismValue = 50;           // what "ascend" has always converted a prism into
        public const int UpkeepPerAssociatePerDay = 10;
        public const int CollapseAt = 256;
        public const int FoundingCost = 150;
        public const int RecruitSignOn = 25;          // a one-off bonus when someone signs on (upkeep follows)
        public const double IncomeCapShare = 0.6;     // passive income never covers more than this share of upkeep

        public static readonly (string Type, int Cost, string Blurb)[] Buildable =
        {
            ("house", 20, Loc.En("ascendant_ops.homes_for_new_residents")),
            ("tavern", 60, Loc.En("ascendant_ops.a_place_to_gather_and_recruit")),
            ("market", 80, Loc.En("ascendant_ops.trade_for_the_location")),
            ("forge", 70, Loc.En("ascendant_ops.metalwork_and_arms")),
            ("shrine", 60, Loc.En("ascendant_ops.faith_and_worship")),
            ("library", 90, Loc.En("ascendant_ops.learning_and_records")),
            ("watchtower", 50, Loc.En("ascendant_ops.guards_the_district")),
        };

        static World W => Game1.GameWorld;
        static Association A => Game1.GameWorld.GamePlayerAssociation;

        public static string Date()
        {
            int month = ((int)Math.Round((decimal)(W.Cycle / 24192000)) % 12) + 1;
            int year = (int)Math.Round((decimal)(W.Cycle / 290304000), MidpointRounding.ToZero);
            return "(" + month + "/" + year + ")";
        }

        static void Log(string text, Region region, params Entity[] entities)
            => W.HistoricalEvents.Add(new Event(Date() + " " + text, region, new EntityList<Entity>(entities.Where(e => e != null))));

        // money

        static bool IsFragment(Object o) => o != null && o.Type == "fragment" && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;
        static bool IsPrism(Object o) => o != null && o.Type == "prism" && o.Name == null && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;

        static IEnumerable<EntityList<Object>> Purses()
        {
            yield return A.Resources;
            foreach (var a in A.Associates)
                if (a != null && a.IsAlive)
                {
                    yield return a.Inventory;
                }
        }

        public static int Fragments() => Purses().Sum(p => p.Count(IsFragment));
        public static int Prisms() => Purses().Sum(p => p.Count(IsPrism));
        public static int Wealth() => Fragments() + Prisms() * PrismValue;
        public static int UpkeepPerDay() => A.Associates.Count(a => a != null && a.IsAlive && !a.Bound) * UpkeepPerAssociatePerDay;

        public static double RawIncomePerDay()
        {
            double sum = 0;
            foreach (var l in W.AllLocations)
            {
                if (!Controls(l))
                {
                    continue;
                }
                int pop = 0;
                try { pop = l.TruePopulation(); } catch { }
                sum += pop / 250.0;
                sum += 2 * l.AllStructures.Count(st => st.Type == "market" && !st.Burned);
                sum += 1 * l.AllStructures.Count(st => st.Type == "tavern" && !st.Burned);
                if (l.IsCapitol)
                {
                    sum += 3;
                }
            }
            return sum;
        }

        public static double IncomePerDay() => Math.Min(RawIncomePerDay(), UpkeepPerDay() * IncomeCapShare);

        public static bool CanAfford(int cost) => Wealth() >= cost;

        // pays up to
        public static int Pay(int amount)
        {
            int paid = 0;
            foreach (var purse in Purses())
            {
                if (paid >= amount)
                {
                    break;
                }
                var frags = purse.Where(IsFragment).Take(amount - paid).ToList();
                foreach (var f in frags) purse.Remove(f);
                paid += frags.Count;
            }
            while (paid < amount)
            {
                EntityList<Object> purse = Purses().FirstOrDefault(p => p.Any(IsPrism));
                if (purse == null)
                {
                    break;
                }
                var prism = purse.First(IsPrism);
                purse.Remove(prism);
                prism.Delete();
                int use = Math.Min(PrismValue, amount - paid);
                paid += use;
                for (int i = 0; i < PrismValue - use; i++) A.Resources.Add(NewFragment());
            }
            return paid;
        }

        public static Object NewFragment() => new Object(null, "fragment", new EntityList<Material>() { W.Vitalium }, null);

        public static int PayDebt(int max = int.MaxValue)
        {
            int owed = Math.Min(A.AscendantInstability, max);
            if (owed <= 0)
            {
                return 0;
            }
            int paid = Pay(owed);
            A.AscendantInstability -= paid;
            return paid;
        }

        public static void SkipDays(int days, int repeats = 1)
        {
            if (!Tidy())
            {
                return; // nobody free to act: time stands still (the game is over)
            }
            for (int i = 0; i < repeats; i++)
            {
                W.ProgressDays(days, true);

                A.IncomeCarry += IncomePerDay() * days;
                int income = (int)Math.Floor(A.IncomeCarry);
                A.IncomeCarry -= income;
                for (int k = 0; k < income; k++) A.Resources.Add(NewFragment());

                int cost = UpkeepPerDay() * days;
                int paid = Pay(cost);
                A.AscendantInstability += cost - paid;

                AscendantResponse.Tick(days);   // grudges fade or harden, armies march, blades get hired
                if (!Tidy() || A.AscendantInstability >= CollapseAt)
                {
                    break; // nobody left, or collapsed: stop the clock
                }
            }
        }

        public static int Sacrifice(IEnumerable<Object> objects)
        {
            int value = 0;
            foreach (var o in objects.ToList())
            {
                if (IsFragment(o) || IsPrism(o))
                {
                    continue; // money stays money
                }
                A.Resources.Remove(o);
                value += o.Value();
            }
            int gained = value / 10;
            for (int i = 0; i < gained; i++) A.Resources.Add(NewFragment());
            return gained;
        }

        // upkeep of the roster

        public static bool Tidy()
        {
            if (A == null)
            {
                return false;
            }
            static bool Alive(Architect a) => a != null && a.IsAlive;

            var assoc = A.Associates.Where(Alive).Distinct().ToList();
            if (assoc.Count != A.Associates.Count)
            {
                A.Associates.Clear();
                A.Associates.AddRange(assoc);
            }

            // Someone in two squads stays only in the first.
            var seen = new HashSet<Architect>();
            foreach (var p in A.Parties)
                foreach (var a in p.Architects.ToList())
                    if (!seen.Add(a))
                    {
                        p.Architects.Remove(a);
                    }

            foreach (var p in A.Parties.ToList())
            {
                // Captives are out of action: they leave the squad and wait to be rescued (see Captives()).
                var members = p.Architects.Where(a => Alive(a) && !a.Bound).Distinct().ToList();
                foreach (var m in members) m.Group = p;   // marks them as taken, so world groups don't recruit them
                if (members.Count != p.Architects.Count)
                {
                    p.Architects.Clear();
                    p.Architects.AddRange(members);
                }
                if (p.Leader == null || !members.Contains(p.Leader))
                {
                    p.Leader = members.FirstOrDefault();
                }
            }

            var living = A.Parties.Where(p => p.Architects.Count > 0).ToList();
            foreach (var p in A.Parties.Where(p => p.Architects.Count == 0).ToList())
            {
                var heir = living.FirstOrDefault();
                // With no squad left to inherit
                Entity heirGov = (Entity)heir ?? A.Associates.FirstOrDefault();
                foreach (var l in W.AllLocations)
                {
                    if (l.Government == p)
                    {
                        l.Government = heirGov;
                    }
                }
                A.Parties.Remove(p);
                W.Groups.Remove(p);
                if (heir != null)
                {
                    Log(Loc.En("ascendant_ops.was_lost_none_of_its_members", ("p", p.Name)), heir.Leader?.Location?.Region, heir, A);
                }
            }
            if (A.ActiveParty == null || !A.Parties.Contains(A.ActiveParty))
            {
                A.ActiveParty = A.Parties.FirstOrDefault();
            }

            // Living associates who fell out of every squad get one to belong to.
            var loose = A.Associates.Where(a => !a.Bound && !A.Parties.Any(p => p.Architects.Contains(a))).ToList();
            if (loose.Count > 0)
            {
                if (A.Parties.Count > 0)
                {
                    foreach (var a in loose) A.Parties[0].Architects.Add(a);
                }
                else
                {
                    A.Parties.Add(new Party(new EntityList<Architect>(loose), "political", loose[0], loose[0].HomeLocation ?? loose[0].Location));
                }
                foreach (var p in A.Parties)
                {
                    if (p.Leader == null)
                    {
                        p.Leader = p.Architects.FirstOrDefault();
                    }
                }
            }

            return A.Associates.Any(a => !a.Bound);   // all dead or all captive: nobody left to act
        }

        // Associates held captive somewhere, waiting for a rescue
        public static List<Architect> Captives() => A.Associates.Where(a => a != null && a.IsAlive && a.Bound).ToList();

        // missions

        // Members of a squad actually at a location (only they take part)
        public static int Present(Party p, Location l) => p == null || l == null ? 0 : p.Architects.Count(a => a.IsAlive && !a.Bound && a.Location == l);

        public static int MissionCost(string action, int present) => action switch
        {
            "recruitment" => 5,
            "takeover" or "assault" => 10 + 2 * present,
            "killtarget" or "kidnaptarget" or "artifacttheft" => 8 + present,
            "rescue" => 5 + present,
            _ => 6 + present,
        };

        public static Architect ElevateCommoner(Location l, District d)
        {
            var w = Game1.GameWorld;
            if (l == null)
            {
                return null;
            }
            if (d == null || d.UnplacedPopulation <= 0)
            {
                d = l.Districts.FirstOrDefault(x => x.UnplacedPopulation > 0);
            }
            if (d == null)
            {
                return null;
            }
            var race = l.PrimaryRace != null && w.HumanoidRaces.Contains(l.PrimaryRace) ? l.PrimaryRace : w.HumanoidRaces[w.rnd.Next(w.HumanoidRaces.Count)];
            string sex = w.rnd.Next(2) == 0 ? "male" : "female";
            string role = Game1.WeightedRandomArchitectProfessions[w.rnd.Next(Game1.WeightedRandomArchitectProfessions.Count())];
            if (role == "trader" || role == "guard")
            {
                role = "mercenary";
            }
            var a = new Architect("", sex, race, w.rnd.Next(18, 45), role, new EntityList<Object>(), l, d, null, "", 1, true);
            l.HomeCivilization?.Citizens.Add(a);
            a.Name = w.GenerateUniqueArchitectName(a);
            a.HomeLocation = l;
            d.DistrictArchitects.Add(a);
            d.UnplacedPopulation--;
            return a;
        }

        public static string CannotRun(Party p, string action, Location l)
        {
            if (p == null)
            {
                return Loc.En("ascendant_ops.pick_a_squad");
            }
            if (l == null)
            {
                return Loc.En("ascendant_ops.choose_a_place");
            }
            int here = Present(p, l);
            if (here == 0)
            {
                return Loc.En("ascendant_ops.nobody_from_is_in_yet", ("p", p.Name), ("l", l.Name));
            }
            int cost = MissionCost(action, here);
            if (action == "recruitment")
            {
                cost += RecruitSignOn;
            }
            if (!CanAfford(cost))
            {
                return Loc.En("ascendant_ops.needs_fragments", ("cost", cost));
            }
            if (action == "takeover" && Controls(l))
            {
                return Loc.En("ascendant_ops.already_yours");
            }
            if (action == "recruitment" && !l.Districts.Any(d => d.UnplacedPopulation > 0 || d.DistrictArchitects.Any(a => a.IsAlive && !a.Bound && !a.IsCalamity && a.Group == null && !A.Associates.Contains(a))))
            {
                return (Loc.En("ascendant_ops.nobody_in") + " ") + l.Name + (" " + Loc.En("ascendant_ops.is_looking_to_sign_on"));
            }
            if (action == "assault" && !IsEnemyLocation(l))
            {
                return (Loc.En("ascendant_ops.you_are_not_at_war_with") + " ") + l.Name + ".";
            }
            return null;
        }

        public static WorldActionInitiator.Contest Preview(Party p, string action, EntityList<Entity> ents)
        {
            string act = action == "assault" ? "genericattack" : action == "rescue" ? "free" : action;
            if (p == null || !WorldActionInitiator.ContestedActions.Contains(act))
            {
                return null;
            }
            return WorldActionInitiator.MeasureContest(act, p, ents, true, A.Associates.ToList());
        }

        public static string RunMission(Party p, string action, EntityList<Entity> ents)
        {
            var (l, _, _) = WorldActionInitiator.Scene(ents);
            string why = CannotRun(p, action, l);
            if (why != null)
            {
                return why;
            }

            Pay(MissionCost(action, Present(p, l)));
            int before = W.HistoricalEvents.Count;
            string act = action == "assault" ? "genericattack" : action == "rescue" ? "free" : action;
            WorldActionInitiator.LastContest = null;
            WorldActionInitiator.InitiateAction(W, act, p, ents, true);   // only members actually there count
            var c = WorldActionInitiator.LastContest;

            if (action == "recruitment" && WorldActionInitiator.LastRecruit != null)
            {
                Pay(RecruitSignOn);
                Log(Loc.En("ascendant_ops.took_a_signing_bonus_of_fragments", ("lastRecruit", WorldActionInitiator.LastRecruit.Name), ("recruitSignOn", RecruitSignOn), ("A", A.Name)), l.Region, WorldActionInitiator.LastRecruit, p, A);
            }
            AscendantResponse.OnMission(l, action, c);
            Tidy();   // anyone killed or captured leaves the squad now, not later

            var said = W.HistoricalEvents.Skip(before).Select(e => StripDate(e.EventData)).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (said.Count == 0)
            {
                return "Done.";
            }
            // The outcome first, then any losses.
            var losses = said.LastOrDefault(t => t.StartsWith("In the fighting") || t.StartsWith("After the attempt"));
            string main = said.FirstOrDefault(t => t != losses && !t.Contains("signing bonus")) ?? said[0];
            return losses != null && losses != main ? main + " " + losses : main;
        }

        static string StripDate(string s)
        {
            if (s == null)
            {
                return "";
            }
            int i = s.IndexOf(") ");
            return s.StartsWith("(") && i > 0 && i < 12 ? s.Substring(i + 2) : s;
        }

        // squads (parties)

        public static Party Band(IList<Architect> members, string name = null)
        {
            members = members.Where(a => a != null).Distinct().ToList();
            if (members.Count == 0)
            {
                return null;
            }
            foreach (var p in A.Parties) foreach (var a in members) p.Architects.Remove(a);
            var party = new Party(new EntityList<Architect>(members), "political", members[0], A.Parties.FirstOrDefault()?.Base);
            if (!string.IsNullOrWhiteSpace(name))
            {
                party.Name = name;
            }
            A.Parties.Add(party);
            PruneEmptyParties(party);
            Log(Loc.En("ascendant_ops.banded_together_a_new_squad_under", ("members", members[0].Name), ("party", party.Name), ("A", A.Name)), members[0].Location?.Region, party, A);
            return party;
        }

        // disbands a squad: its members, and anything it governed, go to
        public static bool Disband(Party party, Party into)
        {
            if (party == null || into == null || party == into || !A.Parties.Contains(party) || !A.Parties.Contains(into))
            {
                return false;
            }
            foreach (var a in party.Architects.ToList())
                if (!into.Architects.Contains(a))
                {
                    into.Architects.Add(a);
                }
            party.Architects.Clear();
            foreach (var l in W.AllLocations)
                if (l.Government == party)
                {
                    l.Government = into;
                }
            A.Parties.Remove(party);
            W.Groups.Remove(party);
            if (A.ActiveParty == party)
            {
                A.ActiveParty = into;
            }
            Log(Loc.En("ascendant_ops.disbanded_and_its_members_joined", ("party", party.Name), ("into", into.Name)), into.Leader?.Location?.Region, into, A);
            return true;
        }

        public static void MoveMember(Architect a, Party to)
        {
            if (a == null || to == null)
            {
                return;
            }
            Party from = A.Parties.FirstOrDefault(p => p.Architects.Contains(a));
            if (from == to)
            {
                return;
            }
            from?.Architects.Remove(a);
            to.Architects.Add(a);
            if (from != null && from.Leader == a && from.Architects.Count > 0)
            {
                from.Leader = from.Architects[0];
            }
            PruneEmptyParties(to);
        }

        public static void SetLeader(Party p, Architect a)
        {
            if (p != null && a != null && p.Architects.Contains(a))
            {
                p.Leader = a;
            }
        }

        static void PruneEmptyParties(Party keep)
        {
            foreach (var p in A.Parties.Where(p => p != keep && p.Architects.Count == 0).ToList())
            {
                foreach (var l in W.AllLocations)
                {
                    if (l.Government == p)
                    {
                        l.Government = keep;
                    }
                }
                A.Parties.Remove(p);
                W.Groups.Remove(p);
                if (A.ActiveParty == p)
                {
                    A.ActiveParty = keep;
                }
            }
            foreach (var p in A.Parties)
                if (p.Leader == null || !p.Architects.Contains(p.Leader))
                {
                    p.Leader = p.Architects.FirstOrDefault();
                }
        }

        public static void Deploy(Party p, Location to)
        {
            if (p == null || to == null)
            {
                return;
            }
            foreach (var a in p.Architects)
            {
                a.NextMigrationLocation = to;
                a.MigrationReason = (Loc.En("ascendant_ops.i_was_told_by_my_association") + " ") + to.Name + ".";
            }
        }

        // founding

        public static Civilization PlayerCivilization()
        {
            var civ = W.Civilizations.FirstOrDefault(c => c.Alpha != null && A.Associates.Contains(c.Alpha));
            return civ ?? A.Parties.Select(p => p.Leader?.Location?.HomeCivilization).FirstOrDefault(c => c != null)
                       ?? W.Civilizations.FirstOrDefault();
        }

        // Why a settlement can't be founded on this tile, or null if it can
        public static string CannotFound(Party p, Region r)
        {
            if (p == null || p.Architects.Count == 0)
            {
                return Loc.En("ascendant_ops.choose_a_squad_to_lead_the");
            }
            if (r == null || !r.Explored)
            {
                return Loc.En("ascendant_ops.that_land_is_unexplored");
            }
            if (r.Location != null)
            {
                return Loc.En("ascendant_ops.someone_already_lives_there");
            }
            if (r.Biome == "void" || r.Biome == "ocean")
            {
                return (Loc.En("ascendant_ops.nobody_can_settle") + " ") + (r.Biome == "ocean" ? Loc.En("ascendant_ops.open_water") : Loc.En("ascendant_ops.the_void"));
            }
            if (!CanAfford(FoundingCost))
            {
                return Loc.En("ascendant_ops.needs_fragments_2", ("foundingCost", FoundingCost));
            }
            return null;
        }

        public static Location Found(Party p, Region r)
        {
            if (CannotFound(p, r) != null)
            {
                return null;
            }
            Pay(FoundingCost);

            var civ = PlayerCivilization();
            // settlers are a humanoid people
            var race = p.Leader?.Race != null && W.HumanoidRaces.Contains(p.Leader.Race) ? p.Leader.Race
                     : civ?.PrimaryInhabitantRace ?? W.HumanoidRaces.FirstOrDefault() ?? W.GetRace("");
            var loc = new Location("camp", race, W.rnd.Next(4, 10), W.rnd.Next(1000, 4000), 0, r.X, r.Z, civ, r, "none");
            W.AllLocations.Add(loc);
            loc.Government = p;
            loc.Explored = true;
            r.Location = loc;
            r.Units = new EntityList<Unit>();
            loc.GroupsAtThisLocation.Add(p);
            if (civ != null)
            {
                W.ClaimSwathOfTerritory(civ, r.X, r.Z, 2);
            }

            // A camp starts with a well and a prism, as world generation's do.
            var d = loc.Districts[0];
            d.DistrictMap[W.rnd.Next(2, 5) + W.rnd.Next(2, 5) * 7].Objects.Add(new Object(null, "well",
                new EntityList<Material> { civ?.CulturalStone ?? W.Stones[0] }, true, true, null, null, 10000000, false, null, null, null, false));
            Block pb = d.DistrictMap[W.rnd.Next(0, 49)];
            var prism = new Structure("prism", new EntityList<Object>(), new EntityList<Room>(), pb,
                new EntityList<Material> { civ?.CulturalStone ?? W.Stones[0] }, new List<string>(),
                new List<string> { Game1.LightingStyles[W.rnd.Next(Game1.LightingStyles.Count())] }, W.rnd.Next(0, 5), W.rnd.Next(0, 4), (int)Math.Round(W.Cycle / 290304000));
            loc.Prism = prism;
            pb.Structures.Add(prism);

            Deploy(p, loc);
            Log(Loc.En("ascendant_ops.of_founded_staking_a_claim_in", ("p", p.Name), ("A", A.Name), ("loc", loc.Name), ("biome", r.Biome)), r, p, A, loc);
            return loc;
        }

        // building

        public static bool IsOurs(Entity e) => (e is Party p && A.Parties.Contains(p)) || (e is Architect ar && A.Associates.Contains(ar));

        public static bool Controls(Location l) => l != null && (IsOurs(l.Government)
            || (l.IsCapitol && l.HomeCivilization?.Alpha != null && A.Associates.Contains(l.HomeCivilization.Alpha) && (l.Government == null || !(l.Government is Party || l.Government is Architect))));

        public static string CannotBuild(Location l, District d, int cost)
        {
            if (l == null || d == null)
            {
                return Loc.En("ascendant_ops.choose_a_location");
            }
            if (!Controls(l))
            {
                return (Loc.En("ascendant_ops.you_don_t_govern") + " ") + l.Name + ".";
            }
            if (!CanAfford(cost))
            {
                return Loc.En("ascendant_ops.needs_fragments", ("cost", cost));
            }
            return null;
        }

        public static Structure Build(Location l, District d, string type, int cost)
        {
            if (CannotBuild(l, d, cost) != null)
            {
                return null;
            }
            Pay(cost);
            var civ = l.HomeCivilization ?? PlayerCivilization();
            Material wood = civ?.CulturalWood ?? W.Stones[0], stone = civ?.CulturalStone ?? W.Stones[0];
            var mats = type is "forge" or "shrine" ? new EntityList<Material> { stone }
                     : type == "watchtower" ? new EntityList<Material> { wood, stone }
                     : new EntityList<Material> { wood };

            // Prefer an empty block so new buildings spread out.
            var blocks = d.DistrictMap.Where(b => b.Structures.Count == 0).ToList();
            Block block = blocks.Count > 0 ? blocks[W.rnd.Next(blocks.Count)] : d.DistrictMap[W.rnd.Next(49)];

            var s = new Structure(type, new EntityList<Object>(), new EntityList<Room>(), block, mats,
                new List<string> { mats[0].Name }, new List<string>(l.PrimaryLightingStyles), W.rnd.Next(1, 5), W.rnd.Next(0, 3), (int)Math.Round(W.Cycle / 290304000));
            Entity builder = IsOurs(l.Government) ? l.Government : (Entity)A.Parties.FirstOrDefault(p => p.Leader?.Location == l) ?? A;
            s.Owner = builder;
            if (type == "tavern")
            {
                d.Taverns.Add(s);
            }
            else if (type == "market")
            {
                l.Market = s;
            }
            else if (type == "library")
            {
                l.Library = s;
            }
            block.Structures.Add(s);
            A.Residences.Add(s);

            Log(Loc.En("ascendant_ops.a_was_founded_by_in", ("s", s.Name), ("type", type), ("builder", builder.Name), ("l", l.Name)), l.Region, s, builder, l);
            return s;
        }

        // war

        public static bool AtWarWith(Entity e) => e != null && A.Enemies.Contains(e);

        public static List<Entity> WarTargets(Location l)
        {
            var list = new List<Entity>();
            if (l == null)
            {
                return list;
            }
            var mine = PlayerCivilization();
            if (l.HomeCivilization != null && l.HomeCivilization != mine)
            {
                list.Add(l.HomeCivilization);
            }
            if (l.Government != null && !IsOurs(l.Government) && !list.Contains(l.Government))
            {
                list.Add(l.Government);
            }
            return list;
        }

        public static void DeclareWar(Entity target)
        {
            if (target == null || AtWarWith(target))
            {
                return;
            }
            A.Enemies.Add(target);
            (A.WarBegan ??= new Dictionary<int, int>())[target.ID] = A.AscendantDay;
            if (target is Civilization wc)
            {
                AscendantResponse.AddGrudge(wc, 30);
            }
            if (!target.Enemies.Contains(A))
            {
                target.Enemies.Add(A);
            }

            // Civilizations also get a real War
            var mine = PlayerCivilization();
            if (target is Civilization tc && mine != null && mine != tc && mine.Capitol != null && tc.Capitol != null
                && !W.Wars.Any(w => (w.Civilization1 == mine && w.Civilization2 == tc) || (w.Civilization1 == tc && w.Civilization2 == mine)))
            {
                var war = new War(mine, tc) { Causee = A };
                W.Wars.Add(war);
            }
            Region r = (target as Civilization)?.Capitol?.Region ?? (target as Location)?.Region ?? A.Parties.FirstOrDefault()?.Leader?.Location?.Region;
            Log(Loc.En("ascendant_ops.declared_war_on", ("A", A.Name), ("target", target.Name)), r, A, target);
        }

        public const int MinWarDays = 30;

        public static string CannotMakePeace(Entity target)
        {
            if (target == null || !AtWarWith(target))
            {
                return Loc.En("ascendant_ops.you_are_not_at_war");
            }
            if (A.WarBegan != null && A.WarBegan.TryGetValue(target.ID, out int began) && A.AscendantDay - began < MinWarDays)
            {
                return Loc.En("ascendant_ops.won_t_talk_peace_for_another", ("target", target.Name), ("minWarDays", MinWarDays - (A.AscendantDay - began)));
            }
            return null;
        }

        public static void MakePeace(Entity target)
        {
            if (CannotMakePeace(target) != null)
            {
                return;
            }
            A.WarBegan?.Remove(target.ID);
            if (target is Civilization pc)
            {
                AscendantResponse.AddGrudge(pc, -25);
            }
            A.Enemies.Remove(target);
            target.Enemies.Remove(A);
            var mine = PlayerCivilization();
            if (target is Civilization tc)
            {
                W.Wars.RemoveAll(w => w.Causee == A && ((w.Civilization1 == mine && w.Civilization2 == tc) || (w.Civilization1 == tc && w.Civilization2 == mine)));
            }
            Log(Loc.En("ascendant_ops.made_peace_with", ("A", A.Name), ("target", target.Name)), A.Parties.FirstOrDefault()?.Leader?.Location?.Region, A, target);
        }

        // True if attacking this location is an act of war you've declared
        public static bool IsEnemyLocation(Location l) => l != null && (AtWarWith(l.HomeCivilization) || AtWarWith(l.Government) || AtWarWith(l));

        public static string Assault(Party p, Location l, District d)
        {
            if (p == null || l == null || d == null)
            {
                return Loc.En("ascendant_ops.nothing_to_assault");
            }
            return RunMission(p, "assault", new EntityList<Entity> { l, d });
        }
    }
}
