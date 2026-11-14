using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    /// <summary>
    /// What an Ascendant association can do to the world. Everything here goes through the same objects and
    /// events world generation uses (Location, Structure, Party, Enemies, War, HistoricalEvents), so the
    /// simulation picks up the results on the next time skip like anything it made itself.
    ///
    /// Money: vitalium fragments are the currency. Unnamed vitalium prisms count too: each one is worth
    /// <see cref="PrismValue"/> fragments and is broken (with change returned as fragments) when spent.
    /// Fragments and prisms are counted both in the association's resource stock and on its associates.
    /// </summary>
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
            ("house", 20, "Homes for new residents."),
            ("tavern", 60, "A place to gather and recruit."),
            ("market", 80, "Trade for the location."),
            ("forge", 70, "Metalwork and arms."),
            ("shrine", 60, "Faith and worship."),
            ("library", 90, "Learning and records."),
            ("watchtower", 50, "Guards the district."),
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

        // ------------------------------------------------------------------ money

        static bool IsFragment(Object o) => o != null && o.Type == "fragment" && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;
        static bool IsPrism(Object o) => o != null && o.Type == "prism" && o.Name == null && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;

        /// <summary>Every list that can hold the association's money: the stock first, then each associate.</summary>
        static IEnumerable<EntityList<Object>> Purses()
        {
            yield return A.Resources;
            foreach (var a in A.Associates)
                if (a != null && a.IsAlive) yield return a.Inventory;
        }

        public static int Fragments() => Purses().Sum(p => p.Count(IsFragment));
        public static int Prisms() => Purses().Sum(p => p.Count(IsPrism));
        public static int Wealth() => Fragments() + Prisms() * PrismValue;
        /// <summary>Upkeep for every associate who is free (captives cost nothing until they're back).</summary>
        public static int UpkeepPerDay() => A.Associates.Count(a => a != null && a.IsAlive && !a.Bound) * UpkeepPerAssociatePerDay;

        /// <summary>
        /// What the settlements you govern bring in each day before the cap: a little tax per resident, plus
        /// trade from working markets and taverns, plus tribute from a capital. Burned buildings earn nothing.
        /// </summary>
        public static double RawIncomePerDay()
        {
            double sum = 0;
            foreach (var l in W.AllLocations)
            {
                if (!Controls(l)) continue;
                int pop = 0;
                try { pop = l.TruePopulation(); } catch { }
                sum += pop / 250.0;
                sum += 2 * l.AllStructures.Count(st => st.Type == "market" && !st.Burned);
                sum += 1 * l.AllStructures.Count(st => st.Type == "tavern" && !st.Burned);
                if (l.IsCapitol) sum += 3;
            }
            return sum;
        }

        /// <summary>Passive income per day: real, but capped below upkeep, so the association still has to go out and earn.</summary>
        public static double IncomePerDay() => Math.Min(RawIncomePerDay(), UpkeepPerDay() * IncomeCapShare);

        public static bool CanAfford(int cost) => Wealth() >= cost;

        /// <summary>
        /// Pays up to <paramref name="amount"/> fragments' worth. Fragments go first; then prisms are broken one at
        /// a time and any change is returned to the stock as fragments. Returns how much was actually paid.
        /// </summary>
        public static int Pay(int amount)
        {
            int paid = 0;
            foreach (var purse in Purses())
            {
                if (paid >= amount) break;
                var frags = purse.Where(IsFragment).Take(amount - paid).ToList();
                foreach (var f in frags) purse.Remove(f);
                paid += frags.Count;
            }
            while (paid < amount)
            {
                EntityList<Object> purse = Purses().FirstOrDefault(p => p.Any(IsPrism));
                if (purse == null) break;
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

        /// <summary>Pays down instability (debt) with fragments and prisms. Returns the amount paid off.</summary>
        public static int PayDebt(int max = int.MaxValue)
        {
            int owed = Math.Min(A.AscendantInstability, max);
            if (owed <= 0) return 0;
            int paid = Pay(owed);
            A.AscendantInstability -= paid;
            return paid;
        }

        /// <summary>Skips time and charges upkeep. Anything that can't be paid is added to the debt.</summary>
        public static void SkipDays(int days, int repeats = 1)
        {
            if (!Tidy()) return;   // nobody free to act: time stands still (the game is over)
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
                if (!Tidy() || A.AscendantInstability >= CollapseAt) break;   // nobody left, or collapsed: stop the clock
            }
        }

        /// <summary>Sacrifices objects from the stock for fragments (value / 10, rounded down). Returns fragments gained.</summary>
        public static int Sacrifice(IEnumerable<Object> objects)
        {
            int value = 0;
            foreach (var o in objects.ToList())
            {
                if (IsFragment(o) || IsPrism(o)) continue;   // money stays money
                A.Resources.Remove(o);
                value += o.Value();
            }
            int gained = value / 10;
            for (int i = 0; i < gained; i++) A.Resources.Add(NewFragment());
            return gained;
        }

        // ------------------------------------------------------------------ upkeep of the roster

        /// <summary>
        /// Keeps the roster honest: drops dead and duplicate members from squads and associates, gives leaderless
        /// squads a living leader, and dissolves empty squads (anything they governed passes to another squad).
        /// Returns false when the association has nobody left alive.
        /// </summary>
        public static bool Tidy()
        {
            if (A == null) return false;
            static bool Alive(Architect a) => a != null && a.IsAlive;

            var assoc = A.Associates.Where(Alive).Distinct().ToList();
            if (assoc.Count != A.Associates.Count) { A.Associates.Clear(); A.Associates.AddRange(assoc); }

            // Someone in two squads stays only in the first.
            var seen = new HashSet<Architect>();
            foreach (var p in A.Parties)
                foreach (var a in p.Architects.ToList())
                    if (!seen.Add(a)) p.Architects.Remove(a);

            foreach (var p in A.Parties.ToList())
            {
                // Captives are out of action: they leave the squad and wait to be rescued (see Captives()).
                var members = p.Architects.Where(a => Alive(a) && !a.Bound).Distinct().ToList();
                foreach (var m in members) m.Group = p;   // marks them as taken, so world groups don't recruit them
                if (members.Count != p.Architects.Count) { p.Architects.Clear(); p.Architects.AddRange(members); }
                if (p.Leader == null || !members.Contains(p.Leader)) p.Leader = members.FirstOrDefault();
            }

            var living = A.Parties.Where(p => p.Architects.Count > 0).ToList();
            foreach (var p in A.Parties.Where(p => p.Architects.Count == 0).ToList())
            {
                var heir = living.FirstOrDefault();
                // With no squad left to inherit, a surviving associate rules in person so the settlement stays ours.
                Entity heirGov = (Entity)heir ?? A.Associates.FirstOrDefault();
                foreach (var l in W.AllLocations) if (l.Government == p) l.Government = heirGov;
                A.Parties.Remove(p);
                W.Groups.Remove(p);
                if (heir != null) Log($"{p.Name} was lost; none of its members survived.", heir.Leader?.Location?.Region, heir, A);
            }
            if (A.ActiveParty == null || !A.Parties.Contains(A.ActiveParty)) A.ActiveParty = A.Parties.FirstOrDefault();

            // Living associates who fell out of every squad get one to belong to.
            var loose = A.Associates.Where(a => !a.Bound && !A.Parties.Any(p => p.Architects.Contains(a))).ToList();
            if (loose.Count > 0)
            {
                if (A.Parties.Count > 0) foreach (var a in loose) A.Parties[0].Architects.Add(a);
                else A.Parties.Add(new Party(new EntityList<Architect>(loose), "political", loose[0], loose[0].HomeLocation ?? loose[0].Location));
                foreach (var p in A.Parties) if (p.Leader == null) p.Leader = p.Architects.FirstOrDefault();
            }

            return A.Associates.Any(a => !a.Bound);   // all dead or all captive: nobody left to act
        }

        /// <summary>Associates held captive somewhere, waiting for a rescue.</summary>
        public static List<Architect> Captives() => A.Associates.Where(a => a != null && a.IsAlive && a.Bound).ToList();

        // ------------------------------------------------------------------ missions

        /// <summary>Members of a squad actually at a location (only they take part).</summary>
        public static int Present(Party p, Location l) => p == null || l == null ? 0 : p.Architects.Count(a => a.IsAlive && !a.Bound && a.Location == l);

        /// <summary>Supplies, bribes and travel money a mission burns, by how many take part.</summary>
        public static int MissionCost(string action, int present) => action switch
        {
            "recruitment" => 5,
            "takeover" or "assault" => 10 + 2 * present,
            "killtarget" or "kidnaptarget" or "artifacttheft" => 8 + present,
            "rescue" => 5 + present,
            _ => 6 + present,
        };

        public static string CannotRun(Party p, string action, Location l)
        {
            if (p == null) return "Pick a squad.";
            if (l == null) return "Choose a place.";
            int here = Present(p, l);
            if (here == 0) return $"Nobody from {p.Name} is in {l.Name} yet.";
            int cost = MissionCost(action, here);
            if (action == "recruitment") cost += RecruitSignOn;
            if (!CanAfford(cost)) return $"Needs {cost} fragments.";
            if (action == "takeover" && Controls(l)) return "Already yours.";
            if (action == "recruitment" && !l.Districts.Any(d => d.DistrictArchitects.Any(a => a.IsAlive && !a.Bound && !a.IsCalamity && a.Group == null && !A.Associates.Contains(a))))
                return "Nobody in " + l.Name + " is looking to sign on.";
            if (action == "assault" && !IsEnemyLocation(l)) return "You are not at war with " + l.Name + ".";
            return null;
        }

        /// <summary>The chance a mission would succeed right now (0-1), and the two sides, for the UI.</summary>
        public static WorldActionInitiator.Contest Preview(Party p, string action, EntityList<Entity> ents)
        {
            string act = action == "assault" ? "genericattack" : action == "rescue" ? "free" : action;
            if (p == null || !WorldActionInitiator.ContestedActions.Contains(act)) return null;
            return WorldActionInitiator.MeasureContest(act, p, ents, true, A.Associates.ToList());
        }

        /// <summary>
        /// Runs a squad's mission: pays for it, rolls it through the world's own action system, pays a sign-on
        /// bonus for a recruit, records the grudge it leaves, and tidies away anyone lost. Returns a summary.
        /// </summary>
        public static string RunMission(Party p, string action, EntityList<Entity> ents)
        {
            var (l, _, _) = WorldActionInitiator.Scene(ents);
            string why = CannotRun(p, action, l);
            if (why != null) return why;

            Pay(MissionCost(action, Present(p, l)));
            int before = W.HistoricalEvents.Count;
            string act = action == "assault" ? "genericattack" : action == "rescue" ? "free" : action;
            WorldActionInitiator.LastContest = null;
            WorldActionInitiator.InitiateAction(W, act, p, ents, true);   // only members actually there count
            var c = WorldActionInitiator.LastContest;

            if (action == "recruitment" && WorldActionInitiator.LastRecruit != null)
            {
                Pay(RecruitSignOn);
                Log($"{WorldActionInitiator.LastRecruit.Name} took a signing bonus of {RecruitSignOn} fragments to join {A.Name}.", l.Region, WorldActionInitiator.LastRecruit, p, A);
            }
            AscendantResponse.OnMission(l, action, c);
            Tidy();   // anyone killed or captured leaves the squad now, not later

            var said = W.HistoricalEvents.Skip(before).Select(e => StripDate(e.EventData)).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (said.Count == 0) return "Done.";
            // The outcome first, then any losses.
            var losses = said.LastOrDefault(t => t.StartsWith("In the fighting") || t.StartsWith("After the attempt"));
            string main = said.FirstOrDefault(t => t != losses && !t.Contains("signing bonus")) ?? said[0];
            return losses != null && losses != main ? main + " " + losses : main;
        }

        static string StripDate(string s)
        {
            if (s == null) return "";
            int i = s.IndexOf(") ");
            return s.StartsWith("(") && i > 0 && i < 12 ? s.Substring(i + 2) : s;
        }

        // ------------------------------------------------------------------ squads (parties)

        public static Party Band(IList<Architect> members, string name = null)
        {
            members = members.Where(a => a != null).Distinct().ToList();
            if (members.Count == 0) return null;
            foreach (var p in A.Parties) foreach (var a in members) p.Architects.Remove(a);
            var party = new Party(new EntityList<Architect>(members), "political", members[0], A.Parties.FirstOrDefault()?.Base);
            if (!string.IsNullOrWhiteSpace(name)) party.Name = name;
            A.Parties.Add(party);
            PruneEmptyParties(party);
            Log($"{members[0].Name} banded together a new squad, {party.Name}, under {A.Name}.", members[0].Location?.Region, party, A);
            return party;
        }

        /// <summary>Disbands a squad: its members, and anything it governed, go to <paramref name="into"/>.</summary>
        public static bool Disband(Party party, Party into)
        {
            if (party == null || into == null || party == into || !A.Parties.Contains(party) || !A.Parties.Contains(into)) return false;
            foreach (var a in party.Architects.ToList())
                if (!into.Architects.Contains(a)) into.Architects.Add(a);
            party.Architects.Clear();
            foreach (var l in W.AllLocations)
                if (l.Government == party) l.Government = into;
            A.Parties.Remove(party);
            W.Groups.Remove(party);
            if (A.ActiveParty == party) A.ActiveParty = into;
            Log($"{party.Name} disbanded, and its members joined {into.Name}.", into.Leader?.Location?.Region, into, A);
            return true;
        }

        public static void MoveMember(Architect a, Party to)
        {
            if (a == null || to == null) return;
            Party from = A.Parties.FirstOrDefault(p => p.Architects.Contains(a));
            if (from == to) return;
            from?.Architects.Remove(a);
            to.Architects.Add(a);
            if (from != null && from.Leader == a && from.Architects.Count > 0) from.Leader = from.Architects[0];
            PruneEmptyParties(to);
        }

        public static void SetLeader(Party p, Architect a)
        {
            if (p != null && a != null && p.Architects.Contains(a)) p.Leader = a;
        }

        static void PruneEmptyParties(Party keep)
        {
            foreach (var p in A.Parties.Where(p => p != keep && p.Architects.Count == 0).ToList())
            {
                foreach (var l in W.AllLocations) if (l.Government == p) l.Government = keep;
                A.Parties.Remove(p);
                W.Groups.Remove(p);
                if (A.ActiveParty == p) A.ActiveParty = keep;
            }
            foreach (var p in A.Parties)
                if (p.Leader == null || !p.Architects.Contains(p.Leader)) p.Leader = p.Architects.FirstOrDefault();
        }

        /// <summary>Orders a squad to travel to a location (they move as the world simulates).</summary>
        public static void Deploy(Party p, Location to)
        {
            if (p == null || to == null) return;
            foreach (var a in p.Architects)
            {
                a.NextMigrationLocation = to;
                a.MigrationReason = "I was told by my association to travel to " + to.Name + ".";
            }
        }

        // ------------------------------------------------------------------ founding

        public static Civilization PlayerCivilization()
        {
            var civ = W.Civilizations.FirstOrDefault(c => c.Alpha != null && A.Associates.Contains(c.Alpha));
            return civ ?? A.Parties.Select(p => p.Leader?.Location?.HomeCivilization).FirstOrDefault(c => c != null)
                       ?? W.Civilizations.FirstOrDefault();
        }

        /// <summary>Why a settlement can't be founded on this tile, or null if it can.</summary>
        public static string CannotFound(Party p, Region r)
        {
            if (p == null || p.Architects.Count == 0) return "Choose a squad to lead the settlers.";
            if (r == null || !r.Explored) return "That land is unexplored.";
            if (r.Location != null) return "Someone already lives there.";
            if (r.Biome == "void" || r.Biome == "ocean") return "Nobody can settle " + (r.Biome == "ocean" ? "open water." : "the void.");
            if (!CanAfford(FoundingCost)) return $"Needs {FoundingCost} fragments.";
            return null;
        }

        /// <summary>Founds a new settlement (a camp, like world generation's colonies) governed by the squad.</summary>
        public static Location Found(Party p, Region r)
        {
            if (CannotFound(p, r) != null) return null;
            Pay(FoundingCost);

            var civ = PlayerCivilization();
            // Settlers are a humanoid people: a colossal or construct leader can't be a town's primary race
            // (there are no map tiles for, say, a quetzal village, and it crashed the map once it grew).
            var race = p.Leader?.Race != null && W.HumanoidRaces.Contains(p.Leader.Race) ? p.Leader.Race
                     : civ?.PrimaryInhabitantRace ?? W.HumanoidRaces.FirstOrDefault() ?? W.GetRace("");
            var loc = new Location("camp", race, W.rnd.Next(4, 10), W.rnd.Next(1000, 4000), 0, r.X, r.Z, civ, r, "none");
            W.AllLocations.Add(loc);
            loc.Government = p;
            loc.Explored = true;
            r.Location = loc;
            r.Units = new EntityList<Unit>();
            loc.GroupsAtThisLocation.Add(p);
            if (civ != null) W.ClaimSwathOfTerritory(civ, r.X, r.Z, 2);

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
            Log($"{p.Name} of {A.Name} founded {loc.Name}, staking a claim in the {r.Biome}.", r, p, A, loc);
            return loc;
        }

        // ------------------------------------------------------------------ building

        /// <summary>True for your squads and your associates (an alpha who rules in person counts).</summary>
        public static bool IsOurs(Entity e) => (e is Party p && A.Parties.Contains(p)) || (e is Architect ar && A.Associates.Contains(ar));

        /// <summary>
        /// A settlement is yours if one of your squads or associates governs it, or if it's the capital of the
        /// civilization whose alpha is one of your associates (the Ascendant founder's own capital).
        /// </summary>
        public static bool Controls(Location l) => l != null && (IsOurs(l.Government)
            || (l.IsCapitol && l.HomeCivilization?.Alpha != null && A.Associates.Contains(l.HomeCivilization.Alpha) && (l.Government == null || !(l.Government is Party || l.Government is Architect))));

        public static string CannotBuild(Location l, District d, int cost)
        {
            if (l == null || d == null) return "Choose a location.";
            if (!Controls(l)) return "You don't govern " + l.Name + ".";
            if (!CanAfford(cost)) return $"Needs {cost} fragments.";
            return null;
        }

        public static Structure Build(Location l, District d, string type, int cost)
        {
            if (CannotBuild(l, d, cost) != null) return null;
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
            if (type == "tavern") d.Taverns.Add(s);
            else if (type == "market") l.Market = s;
            else if (type == "library") l.Library = s;
            block.Structures.Add(s);
            A.Residences.Add(s);

            Log($"{s.Name}, a {type}, was founded by {builder.Name} in {l.Name}.", l.Region, s, builder, l);
            return s;
        }

        // ------------------------------------------------------------------ war

        public static bool AtWarWith(Entity e) => e != null && A.Enemies.Contains(e);

        /// <summary>The things on a tile you could go to war with: its civilization and whoever governs it.</summary>
        public static List<Entity> WarTargets(Location l)
        {
            var list = new List<Entity>();
            if (l == null) return list;
            var mine = PlayerCivilization();
            if (l.HomeCivilization != null && l.HomeCivilization != mine) list.Add(l.HomeCivilization);
            if (l.Government != null && !IsOurs(l.Government) && !list.Contains(l.Government)) list.Add(l.Government);
            return list;
        }

        public static void DeclareWar(Entity target)
        {
            if (target == null || AtWarWith(target)) return;
            A.Enemies.Add(target);
            (A.WarBegan ??= new Dictionary<int, int>())[target.ID] = A.AscendantDay;
            if (target is Civilization wc) AscendantResponse.AddGrudge(wc, 30);
            if (!target.Enemies.Contains(A)) target.Enemies.Add(A);

            // Civilizations also get a real War, so frontlines and territory behave as in world generation.
            var mine = PlayerCivilization();
            if (target is Civilization tc && mine != null && mine != tc && mine.Capitol != null && tc.Capitol != null
                && !W.Wars.Any(w => (w.Civilization1 == mine && w.Civilization2 == tc) || (w.Civilization1 == tc && w.Civilization2 == mine)))
            {
                var war = new War(mine, tc) { Causee = A };
                W.Wars.Add(war);
            }
            Region r = (target as Civilization)?.Capitol?.Region ?? (target as Location)?.Region ?? A.Parties.FirstOrDefault()?.Leader?.Location?.Region;
            Log($"{A.Name} declared war on {target.Name}.", r, A, target);
        }

        public const int MinWarDays = 30;

        /// <summary>Why peace isn't possible yet, or null. A war has to run its course for a while first.</summary>
        public static string CannotMakePeace(Entity target)
        {
            if (target == null || !AtWarWith(target)) return "You are not at war.";
            if (A.WarBegan != null && A.WarBegan.TryGetValue(target.ID, out int began) && A.AscendantDay - began < MinWarDays)
                return $"{target.Name} won't talk peace for another {MinWarDays - (A.AscendantDay - began)} days.";
            return null;
        }

        public static void MakePeace(Entity target)
        {
            if (CannotMakePeace(target) != null) return;
            A.WarBegan?.Remove(target.ID);
            if (target is Civilization pc) AscendantResponse.AddGrudge(pc, -25);
            A.Enemies.Remove(target);
            target.Enemies.Remove(A);
            var mine = PlayerCivilization();
            if (target is Civilization tc)
                W.Wars.RemoveAll(w => w.Causee == A && ((w.Civilization1 == mine && w.Civilization2 == tc) || (w.Civilization1 == tc && w.Civilization2 == mine)));
            Log($"{A.Name} made peace with {target.Name}.", A.Parties.FirstOrDefault()?.Leader?.Location?.Region, A, target);
        }

        /// <summary>True if attacking this location is an act of war you've declared.</summary>
        public static bool IsEnemyLocation(Location l) => l != null && (AtWarWith(l.HomeCivilization) || AtWarWith(l.Government) || AtWarWith(l));

        /// <summary>A squad assaults an enemy location (the same raid world-generation mercenaries carry out).</summary>
        public static string Assault(Party p, Location l, District d)
        {
            if (p == null || l == null || d == null) return "Nothing to assault.";
            return RunMission(p, "assault", new EntityList<Entity> { l, d });
        }
    }
}
