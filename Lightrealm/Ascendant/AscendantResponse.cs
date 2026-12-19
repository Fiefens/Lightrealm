using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    // an army a civilization has sent against the association
    [Serializable]
    public class Expedition
    {
        public Civilization Civ;
        public Architect Commander;
        public string Name;
        public int Soldiers;
        public Division Source;      // the standing division the soldiers were detached from
        public Location Target;
        public int DaysLeft;
    }

    public static class AscendantResponse
    {
        public const int GrudgeForHire = 25;
        public const int GrudgeForArmy = 50;
        public const int WarGrudgeFloor = 50;
        public const int ArmyCooldownDays = 90;
        public const int MaxArmies = 2;
        public const int GlobalArmyGapDays = 30;
        public const int HireGapDays = 20;

        static World W => Game1.GameWorld;
        static Association A => Game1.GameWorld.GamePlayerAssociation;
        static Dictionary<int, int> Grudges => A.Grudges ??= new Dictionary<int, int>();
        static Dictionary<int, int> LastSent => A.LastExpedition ??= new Dictionary<int, int>();
        public static List<Expedition> Armies => A.Expeditions ??= new List<Expedition>();

        static void Log(string text, Region region, params Entity[] entities) =>
            W.HistoricalEvents.Add(new Event(AscendantOps.Date() + " " + text, region, new EntityList<Entity>(entities.Where(e => e != null))));

        // grudges

        public static int Grudge(Civilization c) => c != null && Grudges.TryGetValue(c.ID, out var g) ? g : 0;

        public static void AddGrudge(Civilization c, int amount)
        {
            if (c == null || amount == 0 || c == AscendantOps.PlayerCivilization())
            {
                return;
            }
            Grudges[c.ID] = Math.Clamp(Grudge(c) + amount, 0, 200);
        }

        public static string Mood(int g) => (g >= 90 ? Loc.T("ascendant_response.vengeful") : (g >= GrudgeForArmy ? Loc.T("ascendant_response.hostile") : (g >= GrudgeForHire ? Loc.T("ascendant_response.angry") : (g >= 10 ? Loc.T("ascendant_response.wary") : Loc.T("ascendant_response.indifferent")))));

        public static void OnMission(Location l, string action, WorldActionInitiator.Contest c)
        {
            if (l?.HomeCivilization == null)
            {
                return;
            }
            int sev = action switch
            {
                "takeover" => 18,
                "assault" => 14,
                "killassorted" or "kidnapassorted" => 10,
                "razebuilding" => 8,
                "killtarget" or "kidnaptarget" => 6,
                "incite" => 5,
                "artifacttheft" => 4,
                "rescue" => 3,
                _ => 0,
            };
            if (sev == 0)
            {
                return;
            }
            string result = c?.Result;
            if (c != null && c.Mode == "stealth" && result == "MaV")
            {
                return; // nobody saw a thing
            }
            if (result != "MaV" && result != "MiV")
            {
                sev = (sev + 1) / 2;
            }
            AddGrudge(l.HomeCivilization, sev);
        }

        // the daily tick

        public static void Tick(int days)
        {
            if (A == null || days <= 0)
            {
                return;
            }
            A.AscendantDay += days;
            var mine = AscendantOps.PlayerCivilization();

            foreach (var id in Grudges.Keys.ToList())
            {
                var civ = W.Civilizations.FirstOrDefault(c => c.ID == id);
                if (civ == null || civ == mine)
                {
                    Grudges.Remove(id);
                    continue;
                }
                int g = Grudges[id];
                if (AscendantOps.AtWarWith(civ))
                {
                    g = Math.Max(g, WarGrudgeFloor); // war keeps it burning
                }
                else
                {
                    g -= days / 5 + (W.rnd.Next(5) < days % 5 ? 1 : 0); // peace lets it fade
                }
                Grudges[id] = Math.Max(0, g);
            }
            foreach (var civ in W.Civilizations)
                if (AscendantOps.AtWarWith(civ) && civ != mine && Grudge(civ) < WarGrudgeFloor)
                {
                    Grudges[civ.ID] = WarGrudgeFloor;
                }

            Advance(days);
            Dispatch(days);
            Hire(days);
        }

        static double OverDays(double perDay, int days) => 1 - Math.Pow(1 - Math.Clamp(perDay, 0, 1), days);

        // armies

        static bool Marchable(Location l) => l != null && l.Region != null && l.Districts.Count > 0 && AscendantOps.Controls(l)
            && !W.CalamityStructures.Contains(l.Type) && l.Type != "sanctum" && !l.IsCapitol;

        static void Dispatch(int days)
        {
            var mine = AscendantOps.PlayerCivilization();
            // However many enemies you have made, at most one new army takes the field each month.
            if (LastSent.Count > 0 && A.AscendantDay - LastSent.Values.Max() < GlobalArmyGapDays)
            {
                return;
            }
            foreach (var civ in W.Civilizations.ToList())
            {
                if (Armies.Count >= MaxArmies)
                {
                    return;
                }
                if (civ == mine || civ.Capitol?.Region == null)
                {
                    continue;
                }
                int g = Grudge(civ);
                if (g < GrudgeForArmy)
                {
                    continue;
                }
                if (Armies.Any(e => e.Civ == civ))
                {
                    continue;
                }
                if (LastSent.TryGetValue(civ.ID, out int last) && A.AscendantDay - last < ArmyCooldownDays)
                {
                    continue;
                }
                if (W.rnd.NextDouble() >= OverDays(Math.Min(0.06, 0.01 * (g - 30) / 10.0), days))
                {
                    continue;
                }

                // Retake its own towns first; otherwise hit the nearest place the association holds.
                var cap = civ.Capitol.Region;
                var held = W.AllLocations.Where(Marchable).ToList();
                var target = held.Where(l => l.HomeCivilization == civ).OrderBy(l => W.CalculateDistance(cap.X, cap.Z, l.Region.X, l.Region.Z)).FirstOrDefault()
                          ?? held.Where(l => W.CalculateDistance(cap.X, cap.Z, l.Region.X, l.Region.Z) <= 30).OrderBy(l => W.CalculateDistance(cap.X, cap.Z, l.Region.X, l.Region.Z)).FirstOrDefault();
                if (target == null)
                {
                    continue;
                }

                // Soldiers: more the angrier they are, drawn from a standing division if there is one.
                int want = Math.Min(80, 10 + g / 2);
                var source = civ.MillitaryDivisions.Where(dv => dv.OtherSoldiers > 0).OrderByDescending(dv => dv.OtherSoldiers).FirstOrDefault();
                int soldiers = source != null ? Math.Max(Math.Min(want, source.OtherSoldiers / 2), Math.Min(want, 10)) : want;
                if (source != null)
                {
                    source.OtherSoldiers = Math.Max(0, source.OtherSoldiers - soldiers);
                }
                var commander = source?.Leader != null && source.Leader.IsAlive && !source.Leader.Bound ? source.Leader
                    : civ.Citizens.Where(a => a.IsAlive && !a.Bound && !a.IsCalamity && !A.Associates.Contains(a)).OrderByDescending(Power.Fighter).FirstOrDefault();

                int dist = W.CalculateDistance(cap.X, cap.Z, target.Region.X, target.Region.Z);
                var ex = new Expedition
                {
                    Civ = civ,
                    Commander = commander,
                    Name = source?.Name ?? (civ.Name + Loc.En("ascendant_response.s_levy")),
                    Soldiers = soldiers,
                    Source = source,
                    Target = target,
                    DaysLeft = Math.Clamp(3 + dist * 3 / 2, 4, 40),
                };
                Armies.Add(ex);
                LastSent[civ.ID] = A.AscendantDay;
                return;   // one per tick
                Log(Loc.En("ascendant_response.sent_soldiers_marching_on_to_take", ("civ", civ.Name), ("ex", ex.Name), ("soldiers", soldiers), ("T", (commander != null ? " under " + commander.Name : "")), ("target", target.Name), ("A", A.Name), ("daysLeft", ex.DaysLeft)),
                    target.Region, civ, target, A, commander);
            }
        }

        static void Advance(int days)
        {
            foreach (var ex in Armies.ToList())
            {
                ex.DaysLeft -= days;
                if (ex.DaysLeft > 0)
                {
                    continue;
                }
                Armies.Remove(ex);
                Arrive(ex);
            }
        }

        public static Power.Force Garrison(Location l)
        {
            var f = new Power.Force();
            foreach (var a in A.Associates.Where(a => a.IsAlive && !a.Bound && a.Location == l))
            {
                f.Strength += Power.Fighter(a);
                f.Named.Add(a);
            }
            f.People = f.Named.Count;
            // People conquered by force defend their new rulers grudgingly
            double loyalty = l.HomeCivilization != null && l.HomeCivilization == AscendantOps.PlayerCivilization() ? 0.8 : 0.4;
            double militia = l.Districts.Sum(d => d.UnplacedPopulation) * Power.Mobilization(l) * loyalty;
            f.Militia = (int)Math.Round(militia);
            f.Strength += militia * Power.MilitiaQuality(l) + l.GuardiansInNetwork * 8;
            f.Strength *= Power.Fortification(l) * Power.Terrain(l.Region);
            return f;
        }

        static string Army(Expedition ex) => ex.Name.Contains(ex.Civ.Name) ? ex.Name : ex.Name + " of " + ex.Civ.Name;

        public static double ArmyStrength(Expedition ex) => ex.Soldiers * 2.5 + (ex.Commander != null ? Power.Fighter(ex.Commander) : 0);

        static void Arrive(Expedition ex)
        {
            var l = ex.Target;
            if (l == null || !W.AllLocations.Contains(l) || !AscendantOps.Controls(l))
            {
                if (l != null)
                {
                    Log(Loc.En("ascendant_response.reached_found_it_no_longer_held", ("ex", ex.Name), ("l", l.Name), ("A", A.Name)), l.Region, ex.Civ, l, A);
                }
                AddGrudge(ex.Civ, -5);
                Return(ex, ex.Soldiers);
                return;
            }

            var def = Garrison(l);
            double att = ArmyStrength(ex);
            string res = Power.Resolve(att, def.Strength, out _);
            int ri = res == "MaV" ? 0 : res == "MiV" ? 1 : res == "MiD" ? 2 : 3;
            double intensity = def.Strength / Math.Max(0.1, att + def.Strength);
            bool won = ri <= 1;

            // Losses on both sides.
            double[] armyLoss = { 0.05, 0.12, 0.25, 0.45 };
            int soldiersLost = Math.Min(ex.Soldiers, (int)Math.Round(ex.Soldiers * armyLoss[ri] * (0.5 + intensity)));
            double[] defDie = { 0.25, 0.15, 0.06, 0.03 }, defCap = { 0.10, 0.06, 0.0, 0.0 };
            var dead = new List<Architect>();
            var taken = new List<Architect>();
            var district = l.Districts[0];
            foreach (var a in def.Named)
            {
                double roll = W.rnd.NextDouble(), pd = defDie[ri] * (0.5 + (1 - intensity)) / Power.ArmorFactor(a);
                if (roll < pd)
                {
                    a.IsAlive = false;
                    dead.Add(a);
                }
                else if (roll < pd + defCap[ri])
                {
                    WorldActionInitiator.TakeCaptive(a, l, a.District ?? district, ex.Commander);
                    taken.Add(a);
                }
            }
            double[] milDie = { 0.2, 0.12, 0.05, 0.02 };
            int militiaLost = 0, toKill = (int)Math.Round(def.Militia * milDie[ri]);
            foreach (var d in l.Districts)
            {
                int k = Math.Min(toKill, d.UnplacedPopulation);
                d.UnplacedPopulation -= k;
                toKill -= k;
                militiaLost += k;
                if (toKill <= 0)
                {
                    break;
                }
            }

            // Fire: a victorious army torches several buildings
            int burn = res == "MaV" ? W.rnd.Next(2, 4) : res == "MiV" ? W.rnd.Next(1, 3) : res == "MiD" ? 1 : 0;
            var burned = new List<string>();
            foreach (var s in l.AllStructures.Where(s => !s.Burned && s.Type != "prism" && s.Type != "sanctum").OrderBy(_ => W.rnd.Next()).Take(burn).ToList())
            {
                s.Burned = true;
                s.BurnInterior();
                burned.Add(s.Name);
            }

            string losses = "";
            if (dead.Count > 0)
            {
                losses += (" " + Loc.En("ascendant_response.of_fell", ("formatAndList", Game1.FormatAndList(dead.Select(a => a.Name).ToList())), ("A", A.Name)));
            }
            if (taken.Count > 0)
            {
                losses += (" " + Loc.En("ascendant_response.taken_captive_and_held_in", ("formatAndList", Game1.FormatAndList(taken.Select(a => a.Name).ToList())), ("T", (taken.Count == 1 ? "was" : "were")), ("l", l.Name)));
            }
            if (militiaLost > 0)
            {
                losses += (" " + Loc.En("ascendant_response.townsfolk_died", ("militiaLost", militiaLost)));
            }
            if (soldiersLost > 0)
            {
                losses += (" " + Loc.En("ascendant_response.lost_soldiers", ("ex", ex.Name), ("soldiersLost", soldiersLost)));
            }
            string fire = burned.Count > 0 ? (" " + Loc.En("ascendant_response.they_burned", ("formatAndList", Game1.FormatAndList(burned)))) : "";

            var ents = new List<Entity> { ex.Civ, l, A, ex.Commander };
            ents.AddRange(dead); ents.AddRange(taken);
            if (won)
            {
                l.Government = ex.Commander != null && ex.Commander.IsAlive ? ex.Commander : null;
                Log(Loc.En("ascendant_response.stormed_and_took_it_back_from", ("army", Army(ex)), ("l", l.Name), ("A", A.Name), ("fire", fire), ("losses", losses)), l.Region, ents.ToArray());
                Grudges[ex.Civ.ID] = Grudge(ex.Civ) / 2;   // honour satisfied, for now
            }
            else
            {
                Log(res == "MiD"
                    ? Loc.En("ascendant_response.attacked_but_could_not_break_its", ("army", Army(ex)), ("l", l.Name), ("fire", fire), ("losses", losses))
                    : Loc.En("ascendant_response.was_routed_at_by_its_defenders", ("army", Army(ex)), ("l", l.Name), ("losses", losses)), l.Region, ents.ToArray());
                AddGrudge(ex.Civ, res == "MiD" ? -10 : -15);
            }
            Return(ex, ex.Soldiers - soldiersLost);
        }

        static void Return(Expedition ex, int survivors)
        {
            if (ex.Source != null && survivors > 0)
            {
                ex.Source.OtherSoldiers += survivors;
            }
        }

        // hired blades

        static void Hire(int days)
        {
            if (A.LastHireDay > 0 && A.AscendantDay - A.LastHireDay < HireGapDays)
            {
                return; // one contract at a time, world-wide
            }
            var targets = A.Associates.Where(a => a.IsAlive && !a.Bound && a.Location != null && a.District != null).ToList();
            if (targets.Count == 0 || W.Hireables.Count == 0)
            {
                return;
            }
            var mine = AscendantOps.PlayerCivilization();
            foreach (var civ in W.Civilizations.ToList())
            {
                int g = Grudge(civ);
                if (civ == mine || g < GrudgeForHire)
                {
                    continue;
                }
                if (W.rnd.NextDouble() >= OverDays(Math.Min(0.02, 0.004 * g / GrudgeForHire), days))
                {
                    continue;
                }

                Entity blade = W.Hireables[W.rnd.Next(W.Hireables.Count)];
                if (blade == null || A.Associates.Contains(blade as Architect) || (blade is Party bp && A.Parties.Contains(bp)))
                {
                    continue;
                }
                var victim = targets[W.rnd.Next(targets.Count)];
                string act = W.rnd.Next(2) == 0 ? "killtarget" : "kidnaptarget";
                Log(Loc.En("ascendant_response.hired_to_of", ("civ", civ.Name), ("blade", blade.Name), ("T", (act == "killtarget" ? "kill" : "seize")), ("victim", victim.Name), ("A", A.Name)), victim.Location.Region, civ, blade, victim, A);
                WorldActionInitiator.InitiateAction(W, act, blade, new EntityList<Entity> { victim.Location, victim.District, victim }, false);
                AddGrudge(civ, -8);
                A.LastHireDay = A.AscendantDay;
                return;   // at most one contract per tick
            }
        }
    }
}
