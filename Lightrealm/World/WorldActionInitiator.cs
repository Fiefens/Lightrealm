using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;

namespace Lightrealm
{
    public class WorldActionInitiator
    {

        public static Dictionary<string, int> ActionDifficulty = new Dictionary<string, int>
{
    // Stealth Actions
    { "spreaddisease", 50 },
    { "diplomance", 40 },
    { "corrupt", 35 },
    { "artifacttheft", 65 },
    { "theft", 25 },
    { "embezzlement", 45 },

    // Direct Actions
    { "harvest", 55 },
    { "razebuilding", 35 },
    { "rupture", 80 },
    { "raid", 55 },

    // Actions Using Higher of Stealth or Direct
    { "takeover", 90 },
    { "killassorted", 40 },
    { "kidnapassorted", 45 },
    { "kidnaptarget", 55 },
    { "killtarget", 60 },
    { "incite", 70 },
    { "hunterfight", 45 },
    { "adventure", 30 },
    { "genericattack", 50 },
    { "free", 50 },

    // Simple Actions
    { "negotiate", 0 },
    { "visitation", 0 },
    { "craftsmanship", 0 },
    { "marriage", 0 },
    { "childbirth", 0 },
    { "recruitment", 0 }
};


        public static Dictionary<string, string> ActionSkillType = new Dictionary<string, string>
        {
            // Stealth Actions
            { "spreaddisease", "stealth" },
            { "diplomance", "stealth" },
            { "corrupt", "stealth" },
            { "artifacttheft", "stealth" },
            { "theft", "stealth" },
            { "embezzlement", "stealth" },

            // Direct Actions
            { "harvest", "direct" },
            { "razebuilding", "direct" },
            { "rupture", "direct" },

            // Actions Using Higher of Stealth or Direct
            { "takeover", "choose" },
            { "killassorted", "choose" },
            { "kidnapassorted", "choose" },
            { "kidnaptarget", "choose" },
            { "killtarget", "choose" },
            { "incite", "choose" },
            { "hunterfight", "choose" },
            { "adventure", "choose" },
            { "genericattack", "choose" },
            { "free", "choose" },

            // Simple Actions
            { "negotiate", "simple" },
            { "visitation", "simple" },
            { "craftsmanship", "simple" },
            { "recruitment", "simple" },
            { "marriage", "simple" },
            { "childbirth", "simple" }
        };



        public static (string Action, int Effectiveness, int Difficulty) LastRoll;

        public static readonly Dictionary<string, int> Tally = new Dictionary<string, int>();
        static void Count(string k) => Tally[k] = (Tally.TryGetValue(k, out var v) ? v : 0) + 1;

        public static Contest LastContest;

        // Who joined on the most recent recruitment (null if nobody did)
        public static Architect LastRecruit;
        public static (double Willing, int Charisma, bool Hated) LastRecruitOdds;

        public static readonly bool LegacyRolls = Environment.GetEnvironmentVariable("LIGHTREALM_LEGACYROLLS") == "1";

        // Actions decided by strength against strength (see Power)
        public static readonly HashSet<string> ContestedActions = new HashSet<string>
        {
            "takeover", "genericattack", "razebuilding", "killassorted", "kidnapassorted", "harvest",
            "killtarget", "kidnaptarget", "free",
            "theft", "artifacttheft", "embezzlement", "corrupt", "diplomance", "spreaddisease", "incite",
        };

        public class Contest
        {
            public string Action, Mode, Result;   // Mode: the way it was fought, "direct" or "stealth"
            public double Margin;
            public Power.Force Attack = new Power.Force(), Defense = new Power.Force();
            public Location Location;
            public District District;
            public Architect Target;
            public readonly List<Architect> AttackersLost = new List<Architect>(), AttackersCaptured = new List<Architect>(), DefendersLost = new List<Architect>();
            public int MilitiaLost, SoldiersLost;
            public double WinChance => Power.WinChance(Attack.Strength, Defense.Strength);
        }

        public static (Location L, District D, Architect T) Scene(EntityList<Entity> ents)
        {
            Location l = ents.OfType<Location>().FirstOrDefault();
            District d = ents.OfType<District>().FirstOrDefault();
            Structure s = ents.OfType<Structure>().FirstOrDefault();
            Architect t = ents.OfType<Architect>().FirstOrDefault();
            if (d == null && s != null)
            {
                d = s.Block?.District;
            }
            if (l == null)
            {
                l = d?.Location ?? t?.Location;
            }
            if (d == null && t != null && t.Location == l)
            {
                d = t.District;
            }
            return (l, d, t);
        }

        public static Contest MeasureContest(string action, Entity initiator, EntityList<Entity> ents, bool presentOnly, ICollection<Architect> notToTarget)
        {
            var (l, d, t) = Scene(ents);
            // A world group whose members are still on their way is assumed to arrive in force
            if (presentOnly && !Game1.GameWorld.IsPlayerSquad(initiator as Group) && Power.Members(initiator, l, true).Count == 0)
            {
                presentOnly = false;
            }
            var c = new Contest { Action = action, Location = l, District = d, Target = action == "killtarget" || action == "kidnaptarget" ? t : null };
            notToTarget ??= new List<Architect>();

            Contest Direct(string mode)
            {
                c.Mode = "direct";
                c.Attack = Power.Attack(initiator, l, presentOnly);
                c.Defense = Power.Defense(l, d, notToTarget, mode, mode == "personal" ? t : null);
                return c;
            }
            Contest Sneak()
            {
                c.Mode = "stealth";
                c.Attack = Power.Stealth(initiator, l, presentOnly);
                c.Defense = Power.Vigilance(l, d, notToTarget, action == "free" ? null : t);
                return c;
            }

            switch (action)
            {
                case "takeover":
                    Direct("battle");
                    // without a government nobody organises the defence
                    if (l != null && l.Government == null)
                    {
                        c.Defense.Strength *= 0.5;
                    }
                    break;
                case "genericattack":
                case "killassorted":
                case "harvest":
                    Direct("raid");
                    break;
                // arson and snatching people can be done by night as well as by force
                case "razebuilding":
                case "kidnapassorted":
                case "killtarget":
                case "kidnaptarget":
                case "free":
                    {
                        bool onePerson = action == "killtarget" || action == "kidnaptarget";
                        var dir = Power.Attack(initiator, l, presentOnly);
                        var dirDef = Power.Defense(l, d, notToTarget, onePerson ? "personal" : "raid", onePerson ? t : null);
                        var sn = Power.Stealth(initiator, l, presentOnly);
                        var snDef = Power.Vigilance(l, d, notToTarget, onePerson ? t : null);
                        if (Power.WinChance(sn.Strength, snDef.Strength) > Power.WinChance(dir.Strength, dirDef.Strength))
                        {
                            c.Mode = "stealth";
                            c.Attack = sn;
                            c.Defense = snDef;
                        }
                        else
                        {
                            c.Mode = "direct";
                            c.Attack = dir;
                            c.Defense = dirDef;
                        }
                        break;
                    }
                default:
                    Sneak();
                    break;
            }
            return c;
        }

        public static double EstimateChance(string action, Entity initiator, EntityList<Entity> ents, bool presentOnly, ICollection<Architect> notToTarget)
        {
            if (!ContestedActions.Contains(action))
            {
                return 1;
            }
            var c = MeasureContest(action, initiator, ents, presentOnly, notToTarget);
            if (c.Attack.Strength <= 0)
            {
                return 0;
            }
            return c.WinChance;
        }

        public static void TakeCaptive(Architect a, Location l, District d, Entity captor)
        {
            if (a == null || l == null || !a.IsAlive)
            {
                return;
            }
            d ??= l.Districts.FirstOrDefault();
            if (d == null)
            {
                return;
            }
            if (a.District != null && a.District != d)
            {
                a.District.DistrictArchitects.Remove(a);
            }
            if (!d.DistrictArchitects.Contains(a))
            {
                d.DistrictArchitects.Add(a);
            }
            a.Location = l;
            a.District = d;
            a.Bound = true;
            a.Master = captor as Architect ?? (captor as Group)?.Leader;
            a.NextMigrationLocation = null;
            a.MigrationReason = (Loc.En("world_action_initiator.i_am_being_held_captive_in") + " ") + l.Name + ".";
        }

        static void ApplyCasualties(Contest c, Entity initiator, Action<string, Region, EntityList<Entity>> log)
        {
            if (c?.Location == null || c.Result == null)
            {
                return;
            }
            var rnd = Game1.GameWorld.rnd;
            bool direct = c.Mode == "direct";
            double att = Math.Max(0.1, c.Attack.Strength), def = Math.Max(0.1, c.Defense.Strength);
            double intensity = def / (att + def);   // 0: a walkover, 1: hopelessly outmatched
            int ri = c.Result == "MaV" ? 0 : c.Result == "MiV" ? 1 : c.Result == "MiD" ? 2 : 3;

            double[] dieDirect = { 0.02, 0.06, 0.12, 0.22 }, capDirect = { 0, 0, 0.02, 0.06 };
            double[] dieStealth = { 0, 0, 0.03, 0.10 }, capStealth = { 0, 0.01, 0.06, 0.20 };
            double pd = (direct ? dieDirect : dieStealth)[ri] * (0.5 + intensity);
            double pc = (direct ? capDirect : capStealth)[ri] * (0.5 + intensity);
            Entity captor = c.Location.Government;

            foreach (var a in c.Attack.Named)
            {
                if (!a.IsAlive || a.Bound || a.IsCalamity || a.IsColossal)
                {
                    continue;
                }
                double armor = direct ? Power.ArmorFactor(a) : 1;
                double roll = rnd.NextDouble();
                if (roll < pd / armor)
                {
                    a.IsAlive = false;
                    c.AttackersLost.Add(a);
                }
                else if (roll < (pd / armor) + pc)
                {
                    TakeCaptive(a, c.Location, c.District, captor);
                    c.AttackersCaptured.Add(a);
                }
            }
            if (direct && initiator is Division dv && dv.OtherSoldiers > 0)
            {
                c.SoldiersLost = Math.Min(dv.OtherSoldiers, (int)Math.Round(dv.OtherSoldiers * dieDirect[ri] * (0.5 + intensity)));
                dv.OtherSoldiers -= c.SoldiersLost;
            }

            // defenders' losses
            bool ownToll = c.Action == "killassorted" || c.Action == "kidnapassorted" || c.Action == "harvest";
            if (direct && !ownToll)
            {
                double[] milDie = { 0.25, 0.15, 0.06, 0.02 }, namedDie = { 0.20, 0.12, 0.05, 0.02 };
                double push = 0.5 + (1 - intensity);
                // A force can only cut down so many: losses are capped by how many attackers there were.
                double hands = c.Attack.People + c.Attack.Militia * 0.5;
                double[] perHand = { 3, 2, 1, 0.3 }, namedPerHand = { 0.5, 0.3, 0.15, 0.05 };
                int toKill = (int)Math.Min(Math.Round(c.Defense.Militia * milDie[ri] * push), Math.Ceiling(hands * perHand[ri]));
                int namedCap = (int)Math.Max(1, Math.Ceiling(hands * namedPerHand[ri]));
                foreach (var dd in new[] { c.District }.Concat(c.Location.Districts).Where(x => x != null).Distinct())
                {
                    if (toKill <= 0)
                    {
                        break;
                    }
                    int k = Math.Min(toKill, dd.UnplacedPopulation);
                    dd.UnplacedPopulation -= k;
                    toKill -= k;
                    c.MilitiaLost += k;
                }
                Architect killer = initiator as Architect ?? (initiator as Group)?.Leader;
                foreach (var a in c.Defense.Named)
                {
                    if (c.DefendersLost.Count >= namedCap)
                    {
                        break;
                    }
                    if (!a.IsAlive || a.Bound || a.IsCalamity || a == c.Target)
                    {
                        continue;
                    }
                    if (rnd.NextDouble() < namedDie[ri] * push / Power.ArmorFactor(a))
                    {
                        a.IsAlive = false;
                        c.DefendersLost.Add(a);
                        killer?.KilledPeopleWhoActuallyMatter.Add(a);
                    }
                }
            }

            if (c.AttackersLost.Count + c.AttackersCaptured.Count + c.DefendersLost.Count + c.MilitiaLost + c.SoldiersLost == 0)
            {
                return;
            }

            var parts = new List<string>();
            if (c.AttackersLost.Count > 0)
            {
                parts.Add($"{initiator.Name} lost {Game1.FormatAndList(c.AttackersLost.Select(a => a.Name).ToList())}");
            }
            if (c.SoldiersLost > 0)
            {
                parts.Add(Loc.En("world_action_initiator.of_s_soldiers_fell", ("soldiersLost", c.SoldiersLost), ("initiator", initiator.Name)));
            }
            if (c.AttackersCaptured.Count > 0)
            {
                parts.Add(Loc.En("world_action_initiator.taken_captive_in", ("formatAndList", Game1.FormatAndList(c.AttackersCaptured.Select(a => a.Name).ToList())), ("T", (c.AttackersCaptured.Count == 1 ? "was" : "were")), ("location", c.Location.Name)));
            }
            var defLoss = new List<string>();
            if (c.DefendersLost.Count > 0)
            {
                defLoss.Add(Game1.FormatAndList(c.DefendersLost.Select(a => a.Name).ToList()));
            }
            if (c.MilitiaLost > 0)
            {
                defLoss.Add(Loc.En("world_action_initiator.of_its_people", ("militiaLost", c.MilitiaLost)));
            }
            if (defLoss.Count > 0)
            {
                parts.Add($"{c.Location.Name} lost {string.Join(" and ", defLoss)}");
            }

            var ents = new EntityList<Entity> { initiator, c.Location };
            foreach (var a in c.AttackersLost.Concat(c.AttackersCaptured).Concat(c.DefendersLost)) ents.Add(a);
            log((c.Mode == "direct" ? (Loc.En("world_action_initiator.in_the_fighting_at") + " ") : (Loc.En("world_action_initiator.after_the_attempt_at") + " ")) + c.Location.Name + ", " + string.Join("; ", parts) + ".", c.Location.Region, ents);
        }

        public static bool CanStillAct(string action, Entity initiator, EntityList<Entity> related)
        {
            if (initiator is Architect a && (!a.IsAlive || a.Bound))
            {
                return false;
            }
            if (initiator is Group g && !(initiator is Party) && g.Architects.Count > 0 && !g.Architects.Any(m => m != null && m.IsAlive && !m.Bound))
            {
                return false;
            }
            if (related == null)
            {
                return true;
            }
            if (action == "free")
            {
                // a rescue needs a living captive
                bool player = initiator is Party p && Game1.GameWorld?.GamePlayerAssociation?.Parties.Contains(p) == true;
                return related.OfType<Architect>().Any(t => t.IsAlive && t.Bound
                    && (player || (!t.RescueAbandoned && (t.LastRescueCycle == 0 || Game1.GameWorld.Cycle - t.LastRescueCycle >= 24192000d * 6))));
            }
            foreach (var t in related.OfType<Architect>())
            {
                if (!t.IsAlive)
                {
                    return false;
                }
                if ((action == "kidnaptarget" || action == "corrupt") && t.Bound)
                {
                    return false;
                }
            }
            return true;
        }

        public static int InitiateAction(World GameWorld, string Action, Entity Initiator, EntityList<Entity> RelatedEntities, bool AccountForFactionArrival)
        {
            if (!CanStillAct(Action, Initiator, RelatedEntities))
            {
                return 0;
            }
            int StealthEffectiveness = 0;
            int DirectEffectiveness = 0;
            int FinalEffectiveness = 0;
            string Result = ""; // The result string: "MaV", "MiV", "MiD", or "MaD"



            List<Architect> ArchitectsNotToTarget = new List<Architect>();

            if(Initiator is Architect AAA)
            {
                if(AAA.Group != null && AAA.Group.HomeFaction != null)
                {
                    ArchitectsNotToTarget.AddRange(AAA.Group.HomeFaction.SatelliteGroups.SelectMany(f => f.Architects));
                }
                if(AAA.Group != null)
                {
                    ArchitectsNotToTarget.AddRange(AAA.Group.Architects);
                }
            }
            else if (Initiator is Group g)
            {
                if(Game1.GameWorld.GamePlayerAssociation != null && Game1.GameWorld.GamePlayerAssociation.Parties.Contains(g))
                {
                    ArchitectsNotToTarget.AddRange(Game1.GameWorld.GamePlayerAssociation.Parties.SelectMany(p => p.Architects));
                    ArchitectsNotToTarget.AddRange(Game1.GameWorld.GamePlayerAssociation.Associates);   // incl. an alpha ruling in person
                }
                else if (g.HomeFaction != null)
                {
                    ArchitectsNotToTarget.AddRange(g.HomeFaction.SatelliteGroups.SelectMany(f => f.Architects));
                }
                else
                {
                    ArchitectsNotToTarget.AddRange(g.Architects);
                }
            }


            int Month = ((int)Math.Round((decimal)(GameWorld.Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(GameWorld.Cycle / 290304000), MidpointRounding.ToZero);

            string Date = "(" + Month + "/" + Year + ")";

            // Get the type of action (stealth, direct, choose, simple)
            string ActionType = ActionSkillType[Action];
            int Difficulty = 0;
            Contest Fight = null;

            if (ContestedActions.Contains(Action) && !LegacyRolls)
            {
                // contested actions
                Fight = MeasureContest(Action, Initiator, RelatedEntities, AccountForFactionArrival, ArchitectsNotToTarget);
                Result = Power.Resolve(Fight.Attack.Strength, Fight.Defense.Strength, out double margin);
                Fight.Result = Result;
                Fight.Margin = margin;
                FinalEffectiveness = (int)Math.Round(Math.Clamp(50 + margin * 50, 0, 150));
                Difficulty = (int)Math.Round(Fight.Defense.Strength);
                LastRoll = (Action, (int)Math.Round(Fight.Attack.Strength), Difficulty);
                LastContest = Fight;
            }
            else
            {
                // uncontested or special actions
                if (ActionType == "stealth")
                {
                    StealthEffectiveness = GetEntityEffectiveness("stealth", Initiator, AccountForFactionArrival, RelatedEntities[0] as Location);
                    FinalEffectiveness = StealthEffectiveness;
                }
                else if (ActionType == "direct")
                {
                    DirectEffectiveness = GetEntityEffectiveness("direct", Initiator, AccountForFactionArrival, RelatedEntities[0] as Location);
                    FinalEffectiveness = DirectEffectiveness;
                }
                else if (ActionType == "choose")
                {
                    StealthEffectiveness = GetEntityEffectiveness("stealth", Initiator, AccountForFactionArrival, RelatedEntities[0] as Location);
                    DirectEffectiveness = GetEntityEffectiveness("direct", Initiator, AccountForFactionArrival, RelatedEntities[0] as Location);
                    FinalEffectiveness = Math.Max(StealthEffectiveness, DirectEffectiveness);
                }
                else if (ActionType == "simple")
                {
                    FinalEffectiveness = 1000; // Automatically successful for simple actions
                }

                FinalEffectiveness += Game1.GameWorld.rnd.Next(0, 101);

                if (Initiator.Expertise)
                {
                    FinalEffectiveness += 50;
                    if (Action == "rupture" || Action == "takeover" || Action == "incite")
                    {
                        FinalEffectiveness += 50;
                    }
                }

                Difficulty = ActionDifficulty[Action];

                if (RelatedEntities[0] is Location locatione
                    && locatione.Districts.SelectMany(d => d.DistrictArchitects).All(a => ArchitectsNotToTarget.Contains(a) || a.IsAlive == false || a.Bound))
                {
                    Difficulty = -50;   // everyone there is on your side or dead
                }

                if (RelatedEntities.Any(e => e != null && e.Expertise))
                {
                    Difficulty += 25;
                }

                // The old flat defence of a location (kept as it was for these actions).
                if (RelatedEntities[0] is Location loc && Difficulty != 0)
                {
                    int Strength = loc.Districts.Sum(d => d.UnplacedPopulation) / 5;
                    foreach (District d in loc.Districts)
                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (!a.IsAlive || a.Bound)
                            {
                                continue;
                            }
                            if (a.Expertise)
                            {
                                Strength += 50;
                            }
                            Strength += a.Level / 2;
                            if (a.MainHeldObject != null && a.MainHeldObject.IsWeapon)
                            {
                                Strength += a.MainHeldObject.Materials[0].Toughness >= 8 ? 2 : 1;
                            }
                            if (a.OffHeldObject != null && a.OffHeldObject.IsWeapon)
                            {
                                Strength += a.OffHeldObject.Materials[0].Toughness >= 8 ? 2 : 1;
                            }
                        }
                    Difficulty += Strength + loc.GuardiansInNetwork * 5;
                    Difficulty += loc.Type switch { "stronghold" => 40, "monument" => 30, "sanctum" => 40, "fortress" => 20, "commune" => 10, _ => 0 };
                }

                int Difference = FinalEffectiveness - Difficulty;
                LastRoll = (Action, FinalEffectiveness, Difficulty);
                LastContest = null;

                if (Difference > 40)
                {
                    Result = "MaV";
                }
                else if (Difference > 0)
                {
                    Result = "MiV";
                }
                else if (Difference > -40)
                {
                    Result = "MiD";
                }
                else
                {
                    Result = "MaD";
                }
            }


            void LogEvent(string data, Region r, EntityList<Entity> e)
            {
                string eventText = $"{Date} {data}";
                // the same line already written this month (the same deed twice in one month) is told once
                var hist = GameWorld.HistoricalEvents;
                for (int k = hist.Count - 1, seen = 0; k >= 0 && seen < 400; k--, seen++)
                {
                    if (!hist[k].EventData.StartsWith(Date))
                    {
                        break;
                    }
                    if (hist[k].EventData == eventText)
                    {
                        return;
                    }
                }
                // typed: the action and who did it
                Entity actor = Initiator is Group g ? (Entity)g.Leader ?? g : Initiator;
                GameWorld.HistoricalEvents.Add(new Event(eventText, r, e).Typed(Action, actor));
            }

            if (Action == "spreaddisease")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                if (location.Region.Blight != ((Architect)Initiator).BlightManipulated)
                {
                    // Log different messages based on the result of the action
                    if (Result == "MaV")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.easily_spread_the") + " ") + ((Architect)Initiator).BlightManipulated.Name + " to " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }
                    else if (Result == "MiV")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_spread_the") + " ") + ((Architect)Initiator).BlightManipulated.Name + " to " + location.Name + (" " + Loc.En("world_action_initiator.with_some_effort")), location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }
                    else if (Result == "MiD")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.encountered_difficulty_but_managed_to_spread") + " ") + ((Architect)Initiator).BlightManipulated.Name + " to " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }
                    else // Result == "MaD"
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.faced_great_hardship_and_struggled_to") + " ") + ((Architect)Initiator).BlightManipulated.Name + (" " + Loc.En("world_action_initiator.effectively_in") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }

                    // Adjust the chance of success based on the result
                    int successChance;
                    if (Result == "MaV")
                    {
                        successChance = 5; // Higher chance for major victory
                    }
                    else if (Result == "MiV")
                    {
                        successChance = 30; // Standard chance for minor victory
                    }
                    else if (Result == "MiD")
                    {
                        successChance = 60; // Lower chance for minor defeat
                        Initiator.PissOffEntityOrPlace(location, false);
                        Initiator.Reputation -= 1;
                    }
                    else // Result == "MaD"
                    {
                        successChance = 100; // Very low chance for major defeat
                        Initiator.PissOffEntityOrPlace(location, false);
                        Initiator.Reputation -= 1;

                    }

                    if (Game1.GameWorld.rnd.Next(successChance) == 1)
                    {
                        location.Region.Blight = ((Architect)Initiator).BlightManipulated;
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.fully_established_a_terrible_presence_of") + " ") + ((Architect)Initiator).BlightManipulated.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                        Initiator.Reputation -= 25;
                    }
                }

                int GrievanceChance = 3;

                foreach (Architect a in district.DistrictArchitects)
                {
                    if (Game1.GameWorld.rnd.Next(GrievanceChance) == 1 && a != Initiator)
                    {
                        a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.plagued_your_town") + " ") + a.Location.Name + "."));
                        location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                    }
                }
            }
            else if (Action == "recruitment")
            { 
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                Architect Recruit = null;
                LastRecruit = null;

                bool Free(Architect a) => a.IsCalamity == false && a.Group == null && a.IsAlive && a.Bound == false && !ArchitectsNotToTarget.Contains(a) && a != Initiator;
                var playerSquad = Initiator is Party ip && Game1.GameWorld.GamePlayerAssociation != null && Game1.GameWorld.GamePlayerAssociation.Parties.Contains(ip);
                if (playerSquad)
                {
                    // the player's squads
                    var pool = district.DistrictArchitects.Where(Free).ToList();
                    if (pool.Count == 0)
                    {
                        pool = location.Districts.SelectMany(dd => dd.DistrictArchitects).Where(Free).ToList();
                    }
                    if (pool.Count > 0)
                    {
                        Recruit = pool[Game1.GameWorld.rnd.Next(pool.Count)];
                    }
                    else
                    {
                        Recruit = AscendantOps.ElevateCommoner(location, district);
                    }
                }
                else
                {
                    foreach(Architect a in district.DistrictArchitects)
                {
                    if(Free(a))
                    {
                        Recruit = a;
                        break;
                    }
                }
                }

                // Not everyone wants to sign on: a charismatic leader helps, a bad name in town hurts.
                Architect recruiter = Initiator as Architect ?? (Initiator as Group)?.Leader;
                double willing = recruiter != null ? 0.35 + 0.07 * Math.Min(recruiter.Charisma, 8) : 0.6;
                if (playerSquad)
                {
                    willing += 0.15; // the player's squads pay a signing bonus
                }
                var playerAssoc = Game1.GameWorld.GamePlayerAssociation;
                bool hated = location.Enemies.Contains(Initiator)
                    || (location.Government != null && location.Government.Enemies.Contains(Initiator))
                    || (playerAssoc != null && Initiator is Party rp && playerAssoc.Parties.Contains(rp)
                        && (location.Enemies.Contains(playerAssoc) || (location.Government != null && location.Government.Enemies.Contains(playerAssoc))));
                if (hated)
                {
                    willing -= 0.35;
                }
                LastRecruitOdds = (willing, recruiter?.Charisma ?? -1, hated);

                if (Recruit != null && Game1.GameWorld.rnd.NextDouble() > willing)
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.made_an_offer_to") + " ") + Recruit.Name + " in " + location.Name + (Loc.En("world_action_initiator.but") + " ") + Recruit.Pronoun + (" " + Loc.En("world_action_initiator.turned_it_down")) + (hated ? Loc.En("world_action_initiator.wanting_nothing_to_do_with_them") : "."), location.Region, new EntityList<Entity>() { Initiator, Recruit, location });
                }
                else if(Recruit != null)
                {
                    LastRecruit = Recruit;
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.interviewed_several_and_found_a_perfect") + " ") + Recruit.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, Recruit, location });

                    if (Initiator is Group g)
                    {
                        if (!g.Architects.Contains(Recruit))
                        {
                            g.Architects.Add(Recruit);
                        }

                        if(Game1.GameWorld.GamePlayerAssociation.Parties.Contains(g))
                        {
                            Game1.GameWorld.GamePlayerAssociation.Associates.Add(Recruit);
                        }
                    }
                }
                else
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.interviewed_several_but_could_not_find") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
                }
            }
            else if (Action == "free")
            {
                // Callers list the captive in different places; take the bound person wherever they are.
                Architect targetArchitect = RelatedEntities.OfType<Architect>().FirstOrDefault(a => a.Bound) ?? RelatedEntities.OfType<Architect>().FirstOrDefault();
                Location heldAt = targetArchitect?.Location ?? RelatedEntities.OfType<Location>().FirstOrDefault();

                if (targetArchitect != null && targetArchitect.Bound && targetArchitect.IsAlive && heldAt != null)
                {
                    targetArchitect.LastRescueCycle = GameWorld.Cycle;
                    var rescuers = Game1.GameWorld.GamePlayerAssociation;
                    bool ourOwn = rescuers != null && Initiator is Party rescuer && rescuers.Parties.Contains(rescuer) && rescuers.Associates.Contains(targetArchitect);

                    if (Result == "MaV" || Result == "MiV")
                    {
                        targetArchitect.Bound = false;
                        targetArchitect.Master = null;
                        targetArchitect.RescueAttempts = 0;
                        targetArchitect.RescueAbandoned = false;

                        if (Result == "MaV")
                        {
                            LogEvent(Loc.En("world_action_initiator.heroically_freed_in", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("heldAt", heldAt.Name)), heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        }
                        else
                        {
                            LogEvent(Loc.En("world_action_initiator.managed_to_free_in_after_a", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("heldAt", heldAt.Name)), heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        }

                        Initiator.PissOffEntityOrPlace(heldAt, false);

                        if (ourOwn)
                        {
                            // An associate freed by their own squad simply rejoins it.
                            var squad = (Party)Initiator;
                            if (!squad.Architects.Contains(targetArchitect))
                            {
                                squad.Architects.Add(targetArchitect);
                            }
                            targetArchitect.Group = squad;
                            targetArchitect.NextMigrationLocation = null;
                            targetArchitect.MigrationReason = "";
                        }
                        else
                        {
                            List<Location> leavetohere = Game1.GameWorld.AllLocations.Where(l => Game1.GameWorld.SettlementTypes.Contains(l.Type)).ToList();
                            targetArchitect.NextMigrationLocation = targetArchitect.HomeLocation ?? (leavetohere.Count > 0 ? leavetohere[Game1.GameWorld.rnd.Next(leavetohere.Count)] : null);

                            if (targetArchitect.NextMigrationLocation != null && heldAt != targetArchitect.NextMigrationLocation)
                            {
                                LogEvent(Loc.En("world_action_initiator.set_off_home_to", ("targetArchitect", targetArchitect.Name), ("nextMigrationLocatio", targetArchitect.NextMigrationLocation.Name)), heldAt.Region, new EntityList<Entity>() { targetArchitect, targetArchitect.NextMigrationLocation });
                                targetArchitect.MigrationReason = (Loc.En("world_action_initiator.i_have_escaped_bondage_and_i") + " ") + targetArchitect.NextMigrationLocation.Name + ".";
                            }
                        }
                    }
                    else if (Result == "MiD")
                    {
                        LogEvent(Loc.En("world_action_initiator.attempted_to_free_in_but_did", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("heldAt", heldAt.Name)), heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        Initiator.PissOffEntityOrPlace(heldAt, false);
                    }
                    else
                    {
                        LogEvent(Loc.En("world_action_initiator.completely_failed_in_an_attempt_to_2", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("heldAt", heldAt.Name)), heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        Initiator.PissOffEntityOrPlace(heldAt, false);
                    }
                    if (targetArchitect.Bound && !(Initiator is Party pp && GameWorld.GamePlayerAssociation?.Parties.Contains(pp) == true))
                    {
                        // each failure makes giving up likelier: after 1 failure 1 in 5, after 4 or more always
                        targetArchitect.RescueAttempts++;
                        if (GameWorld.rnd.Next(5) < targetArchitect.RescueAttempts)
                        {
                            targetArchitect.RescueAbandoned = true;
                            LogEvent(Loc.En("world_action_initiator.after_failed_gave_up_on_freeing", ("rescueAttempts", targetArchitect.RescueAttempts), ("T", (targetArchitect.RescueAttempts == 1 ? "attempt" : "attempts")), ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name)), heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        }
                    }
                }
            }

            else if (Action == "genericattack")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                // define possible sub-actions
                List<string> subActions = new List<string> { "razebuilding", "killassorted", "killassorted", "kidnapassorted", "theft", "theft" };
                List<string> executedActions = new List<string>();

                // Randomly decide how many actions to perform (1 to 3)
                int actionsToPerform = Game1.GameWorld.rnd.Next(1, 4);

                // Prepare the text for the hiring civilization if applicable
                string hiredByText = Initiator.HahaCivHiredMe != null ? Loc.En("world_action_initiator.backed_by", ("hahaCivHiredMe", Initiator.HahaCivHiredMe.Name)) : "";

                // Log the initial attack event
                LogEvent(Loc.En("world_action_initiator.began_an_assault_on_a_declared", ("initiator", Initiator.Name), ("hiredByText", hiredByText), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });

                // each part of the assault once (the same raid twice logged the same line twice)
                var partsLeft = subActions.ToList();
                actionsToPerform = Math.Min(actionsToPerform, partsLeft.Count);
                for (int i = 0; i < actionsToPerform; i++)
                {
                    string selectedAction = partsLeft[Game1.GameWorld.rnd.Next(partsLeft.Count)];
                    partsLeft.Remove(selectedAction);
                    executedActions.Add(selectedAction);

                    // Call the corresponding action logic
                    switch (selectedAction)
                    {
                        case "razebuilding":
                            // Call the razebuilding logic here For simplicity
                            if (location.AllStructures.Count > 0)
                            {
                                EntityList<Entity> TemporaryEntities = new EntityList<Entity>(RelatedEntities);

                                TemporaryEntities.RemoveAt(1);

                                TemporaryEntities.Add(location.AllStructures[Game1.GameWorld.rnd.Next(location.AllStructures.Count)]);
                                InitiateAction(GameWorld, "razebuilding", Initiator, TemporaryEntities, AccountForFactionArrival);
                            }
                            break;

                        case "killassorted":
                            // Call the killassorted logic here
                            InitiateAction(GameWorld, "killassorted", Initiator, RelatedEntities, AccountForFactionArrival);
                            break;

                        case "kidnapassorted":
                            // Call the kidnapassorted logic here
                            InitiateAction(GameWorld, "kidnapassorted", Initiator, RelatedEntities, AccountForFactionArrival);
                            break;

                        case "theft":
                            // Call the theft logic here
                            InitiateAction(GameWorld, "theft", Initiator, RelatedEntities, AccountForFactionArrival);
                            break;
                    }
                }

                // Determine the result of the attack based on how many actions were executed
                string actionResult = executedActions.Count == actionsToPerform ? "all" : executedActions.Count > 0 ? "some" : "none";

                if (Initiator.HahaCivHiredMe != null)
                {
                    LogEvent(Loc.En("world_action_initiator.and_s_attack_managed_to_initiate", ("initiator", Initiator.Name), ("hahaCivHiredMe", Initiator.HahaCivHiredMe.Name), ("actionResult", actionResult)), location.Region, new EntityList<Entity>() { Initiator, location, Initiator.HahaCivHiredMe });
                }
                else
                {
                    LogEvent(Loc.En("world_action_initiator.s_attack_managed_to_initiate_of", ("initiator", Initiator.Name), ("actionResult", actionResult)), location.Region, new EntityList<Entity>() { Initiator, location });
                }
            }
            else if (Action == "takeover")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];
                Architect taker = Initiator is Architect ? (Architect)Initiator : ((Group)Initiator).Leader;

                // the player's association never seizes a settlement it already rules
                var assoc = Game1.GameWorld.GamePlayerAssociation;
                if (assoc != null && Initiator is Party ip && assoc.Parties.Contains(ip)
                    && location.Government != null
                    && ((location.Government is Party gp && assoc.Parties.Contains(gp)) || (location.Government is Architect ga && assoc.Associates.Contains(ga))))
                {
                    // Nothing to take: it's already ours.
                }
                else if (location.Government == null)
                {
                    if (Result == "MaV" || Result == "MiV")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.has_taken_control_of") + " ") + location.Name + Loc.En("world_action_initiator.as_there_was_no_governing_body"), location.Region, new EntityList<Entity>() { Initiator, location });

                        taker?.TakenLocations.Add(location);
                        location.Government = Initiator;

                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != Initiator)
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.unjustly_took_control_of_your_town") + " ") + location.Name + "."));
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }
                    }
                    else
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.tried_to_take_control_of") + " ") + location.Name + Loc.En("world_action_initiator.but_its_people_leaderless_as_they"), location.Region, new EntityList<Entity>() { Initiator, location });
                        Initiator.PissOffEntityOrPlace(location, false);
                    }
                }
                else if (Result == "MaV" || Result == "MiV")
                {
                    Entity oldGovernment = location.Government;
                    if (Result == "MaV")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.overwhelmed_the_defenders_of") + " ") + location.Name + (" " + Loc.En("world_action_initiator.and_took_control_from") + " ") + oldGovernment.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location, oldGovernment });
                    }
                    else
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.took_control_of") + " ") + location.Name + " from " + oldGovernment.Name + (" " + Loc.En("world_action_initiator.after_a_hard_fight")), location.Region, new EntityList<Entity>() { Initiator, location, oldGovernment });
                    }

                    var rulers = oldGovernment is Architect ruler ? new List<Architect> { ruler } : oldGovernment is Group rg ? rg.Architects.ToList() : new List<Architect>();
                    var away = new List<string>();
                    foreach (Architect a in rulers)
                    {
                        if (a == null || !a.IsAlive)
                        {
                            continue;
                        }
                        if (a.IsCalamity)
                        {
                            // A calamity is not cut down in a skirmish: if it was home, it is driven out.
                            if (a.Location == location || a.HomeLocation == location)
                            {
                                LogEvent(a.Name + (" " + Loc.En("world_action_initiator.was_driven_out_of") + " ") + location.Name + (Loc.En("world_action_initiator.but_escaped_with") + " ") + a.PossessivePronoun + (" " + Loc.En("world_action_initiator.life")), location.Region, new EntityList<Entity>() { Initiator, a, location });
                            }
                            else
                            {
                                away.Add(a.Name);
                            }
                        }
                        else if (a.Location != location || a.Bound || ArchitectsNotToTarget.Contains(a))
                        {
                            away.Add(a.Name);
                        }
                        else
                        {
                            a.IsAlive = false;
                            LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.killed") + " ") + a.Name + (" " + Loc.En("world_action_initiator.as_they_were_part_of") + " ") + oldGovernment.Name + ".", location.Region, new EntityList<Entity>() { Initiator, a, oldGovernment });
                            taker?.KilledPeopleWhoActuallyMatter.Add(a);
                        }
                    }
                    if (away.Count > 0)
                    {
                        LogEvent(Game1.FormatAndList(away) + (away.Count == 1 ? " was" : " were") + (" " + Loc.En("world_action_initiator.away_from") + " ") + location.Name + (" " + Loc.En("world_action_initiator.and_unharmed")), location.Region, new EntityList<Entity>() { Initiator, location, oldGovernment });
                    }

                    foreach (Architect a in Game1.GameWorld.AllHistoricalArchitects)
                    {
                        if (a != Initiator && a.HomeLocation == location && Game1.GameWorld.rnd.Next(2) == 0)
                        {
                            a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.unjustly_took_control_of_your_town") + " ") + location.Name + "."));
                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                        }
                    }

                    taker?.TakenLocations.Add(location);
                    location.Government = Initiator;
                }
                else if (Result == "MiD")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_take_control_of") + " ") + location.Name + (" " + Loc.En("world_action_initiator.but_faced_strong_resistance_from") + " ") + location.Government.Name + (" " + Loc.En("world_action_initiator.and_ultimately_failed")), location.Region, new EntityList<Entity>() { Initiator, location, location.Government });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
                else // Result == "MaD"
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.suffered_a_humiliating_defeat_while_trying") + " ") + location.Name + " from " + location.Government.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location, location.Government });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
            }
            else if (Action == "killassorted")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                int peopleKilled = 0;

                if (Result == "MaV")
                {
                    peopleKilled = Game1.GameWorld.rnd.Next(4, 6); 
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.orchestrated_a_highly_effective_massacre_in") + " ") + location.Name + Loc.En("world_action_initiator.leaving_a_trail_of_devastation"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiV")
                {
                    peopleKilled = Game1.GameWorld.rnd.Next(2, 5);
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.managed_to_kill_several_people_in") + " ") + location.Name + Loc.En("world_action_initiator.but_the_impact_was_less_significant"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiD")
                {
                    peopleKilled = Game1.GameWorld.rnd.Next(1, 3); // Minor Defeat: Kill 1 to 2 people
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_kill_in") + " ") + location.Name + Loc.En("world_action_initiator.but_the_effort_was_largely_thwarted"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
                else if (Result == "MaD")
                {
                    peopleKilled = 0; // Major Defeat: No one killed
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.faced_great_hardship_while_trying_to") + " ") + location.Name + Loc.En("world_action_initiator.failing_entirely"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }

                if (district.UnplacedPopulation > 0 && peopleKilled > 0)
                {
                    int InitialPop = district.UnplacedPopulation;
                    district.UnplacedPopulation = Math.Max(0, district.UnplacedPopulation - peopleKilled);
                    int killed = InitialPop - district.UnplacedPopulation;

                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.killed") + " ") + killed.ToString() + (" " + Loc.En("world_action_initiator.people_in") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });

                    int DecideAge = Game1.GameWorld.rnd.Next(1, 6);
                    var killer = (Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader;

                    if (DecideAge == 1)
                    {
                        killer.KilledChildren += killed;
                    }
                    else if (DecideAge < 4)
                    {
                        killer.KilledMen += killed;
                    }
                    else
                    {
                        killer.KilledWomen += killed;
                    }

                    // NEW: Chance for grief among architects in the district
                    foreach (Architect a in district.DistrictArchitects)
                    {
                        if (Game1.GameWorld.rnd.Next(4) == 0)
                        {
                            a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.was_responsible_for_a_massacre_that", ("location", location.Name)))));
                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                        }
                    }
                }


                EntityList<Architect> shuffledArchitects = district.DistrictArchitects.Where(a => a.IsAlive && !(ArchitectsNotToTarget.Contains(a))).ToEntityList();
                if (shuffledArchitects.Count > 0 && (Result == "MaV" || Result == "MiV"))
                {
                    double assassinationChance = Result == "MaV" ? 0.20 : 0.10;
                    Game1.Shuffle(shuffledArchitects);


                    foreach (Architect target in shuffledArchitects)
                    {
                        if (GameWorld.Calamity.Contains(target) || !target.IsAlive)
                        {
                            continue;
                        }

                        if (Game1.GameWorld.rnd.NextDouble() <= assassinationChance)
                        {
                            district.ArchitectsToRemove.Add(target);
                            LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.assassinated") + " ") + target.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, target, location });

                            foreach (Architect a in district.DistrictArchitects)
                            {
                                if (a != target && Game1.GameWorld.rnd.Next(4) == 1)
                                {
                                    a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.murdered_a_friend_of_yours") + " ") + target.Name + "."));
                                    location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                                }
                            }

                            ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KilledPeopleWhoActuallyMatter.Add(target);
                        }
                    }
                }
            }

            else if (Action == "kidnapassorted")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                int peopleKidnapped = 0;
                int architectsKidnapped = 0;

                if (Result == "MaV")
                {
                    peopleKidnapped = Game1.GameWorld.rnd.Next(3, 6); // Major Victory: Kidnap 3 to 5 people
                    architectsKidnapped = Game1.GameWorld.rnd.Next(1, 3); // major Victory
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.executed_a_highly_effective_kidnapping_operation") + " ") + location.Name + Loc.En("world_action_initiator.causing_significant_unrest"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiV")
                {
                    peopleKidnapped = Game1.GameWorld.rnd.Next(1, 3); // Minor Victory: Kidnap 1 to 2 people
                    architectsKidnapped = Game1.GameWorld.rnd.Next(0, 2); // Minor Victory: Kidnap 0 or 1 architect
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_kidnapped_some_people_in") + " ") + location.Name + Loc.En("world_action_initiator.though_the_impact_was_moderate"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiD")
                {
                    peopleKidnapped = Game1.GameWorld.rnd.Next(0, 2); // Minor Defeat: Kidnap 0 to 1 person
                    architectsKidnapped = 0; // Minor Defeat: No architects kidnapped
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_a_kidnapping_in") + " ") + location.Name + Loc.En("world_action_initiator.but_the_operation_was_mostly_foiled"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
                else if (Result == "MaD")
                {
                    peopleKidnapped = 0; // Major Defeat: No one kidnapped
                    architectsKidnapped = 0; // Major Defeat: No architects kidnapped
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.faced_significant_resistance_while_attempting_to") + " ") + location.Name + Loc.En("world_action_initiator.failing_entirely"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }

                // Apply the calculated effects based on the Result
                if (district.UnplacedPopulation > 0 && peopleKidnapped > 0)
                {
                    int InitialPop = district.UnplacedPopulation;
                    district.UnplacedPopulation = Math.Max(0, district.UnplacedPopulation - peopleKidnapped);
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.kidnapped") + " ") + (InitialPop - district.UnplacedPopulation).ToString() + (" " + Loc.En("world_action_initiator.person_s_in") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });

                    int DecideAge = Game1.GameWorld.rnd.Next(1, 6);
                    if (DecideAge == 1)
                    {
                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KidnappedChildren += (InitialPop - district.UnplacedPopulation);
                    }
                    else if (DecideAge < 4)
                    {
                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KidnappedMen += (InitialPop - district.UnplacedPopulation);
                    }
                    else
                    {
                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KidnappedWomen += (InitialPop - district.UnplacedPopulation);
                    }
                }

                EntityList<Architect> shuffledArchitects = district.DistrictArchitects.Where(a => a.IsAlive && !a.Bound && !(ArchitectsNotToTarget.Contains(a))).ToEntityList();
                if (shuffledArchitects.Count > 0 && architectsKidnapped > 0)
                {
                    Game1.Shuffle(shuffledArchitects);

                    for (int i = 0; i < architectsKidnapped && shuffledArchitects.Count > 0; i++)
                    {
                        Architect affectedArchitect = shuffledArchitects.First();
                        shuffledArchitects.RemoveAt(0); // Prevent duplicate captures

                        district.ArchitectsToRemove.Add(affectedArchitect);

                        // Update Architect's properties to reflect kidnapping
                        affectedArchitect.NextMigrationLocation = (Initiator is Architect architect) ? architect.HomeLocation
                            : (Initiator is Group group) ? group.Leader.HomeLocation : null;
                        affectedArchitect.Bound = true;
                        affectedArchitect.MigrationReason = Loc.En("world_action_initiator.if_i_tell_you_they_ll");

                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.captured") + " ") + affectedArchitect.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, affectedArchitect, location });

                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader)
                            .KidnappedPeopleWhoActuallyMatter.Add(affectedArchitect);

                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != affectedArchitect)
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.captured") + " ") + affectedArchitect.Name + Loc.En("world_action_initiator.a_valued_member_of_your_community")));
                                Initiator.PissOffEntityOrPlace(affectedArchitect, false);
                                Initiator.PissOffEntityOrPlace(a, true);
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }
                    }

                }
            }


            else if (Action == "kidnaptarget")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];
                Architect targetArchitect = (Architect)RelatedEntities[2];


                if(Game1.GameWorld.ColossalTypes.Contains(targetArchitect.Race))
                {
                    if(Game1.GameWorld.rnd.Next(15) != 1)
                    {
                        Result = "MaD"; //pls dont capture my shiba
                    }
                }

                if (targetArchitect != null && district.DistrictArchitects.Contains(targetArchitect))
                {
                    if (Result == "MaV")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.flawlessly_executed_the_capturing_of") + " ") + targetArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.leaving_no_trace_behind"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiV")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_captured") + " ") + targetArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.though_there_were_some_complications"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiD")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_capture") + " ") + targetArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.but_faced_resistance_and_ultimately_failed"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.failed_miserably_in_the_attempt_to") + " ") + targetArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.the_operation_was_a_disaster"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }

                    if(Result != "MaD" && Result != "MiD")
                    {
                        // Kidnap and bind the target architect
                        district.DistrictArchitects.Remove(targetArchitect);
                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KidnappedPeopleWhoActuallyMatter.Add(targetArchitect);
                        
                        
                        Location LocationToGoTo = ((Initiator is Architect architect) ? architect.HomeLocation : (Initiator is Group group) ? group.Leader?.HomeLocation : null) ?? location;
                        targetArchitect.Bound = true;


                        //immediate transfer for avoidance of idiocies

                        targetArchitect.District.DistrictArchitects.Remove(targetArchitect);
                        targetArchitect.District = LocationToGoTo.Districts[0];
                        targetArchitect.Location = LocationToGoTo;
                        targetArchitect.District.DistrictArchitects.Add(targetArchitect);


                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.captured") + " ") + targetArchitect.Name + Loc.En("world_action_initiator.a_friend_of_yours")));
                                Initiator.PissOffEntityOrPlace(targetArchitect, false);
                                Initiator.PissOffEntityOrPlace(a, true);
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }
                    }
                }
            }

            else if (Action == "diplomance")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];
                Architect targetArchitect = (Architect)RelatedEntities[2];

                if (targetArchitect != null && district.DistrictArchitects.Contains(targetArchitect))
                {
                    int moralChange = 0;

                    if (Result == "MaV")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(30, 50); // Major Victory: Significant influence
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.expertly_corrupted") + " ") + targetArchitect.Name + (Loc.En("world_action_initiator.s_values_in") + " ") + location.Name + Loc.En("world_action_initiator.deeply_influencing_them_towards_evil"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiV")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(15, 30); // Minor Victory: Moderate influence
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_influenced") + " ") + targetArchitect.Name + (Loc.En("world_action_initiator.s_values_towards_evil_in") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(5, 15); // Minor Defeat: Slight influence
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_influence") + " ") + targetArchitect.Name + (" " + Loc.En("world_action_initiator.towards_evil_in") + " ") + location.Name + Loc.En("world_action_initiator.but_only_managed_to_make_a"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(0, 5); // Major Defeat: Almost no influence
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.failed_to_corrupt") + " ") + targetArchitect.Name + (Loc.En("world_action_initiator.s_values_in") + " ") + location.Name + Loc.En("world_action_initiator.the_attempt_was_almost_entirely_ineffective"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }

                    targetArchitect.MoralCompass -= moralChange;

                    foreach (Architect a in district.DistrictArchitects)
                    {
                        if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                        {
                            a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.began_to_sway_your_friend") + " ") + targetArchitect.Name + (" " + Loc.En("world_action_initiator.towards_evil"))));
                            Initiator.PissOffEntityOrPlace(a, true);
                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                        }
                    }
                }
            }


            else if (Action == "corrupt")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];
                Architect targetArchitect = (Architect)RelatedEntities[2];

                if (targetArchitect != null && district.DistrictArchitects.Contains(targetArchitect))
                {
                    int moralChange = 0;
                    int stabilityChange = 0;

                    if (Result == "MaV")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(20, 40); // Major Victory: Significant corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(20, 40);
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.deeply_corrupted") + " ") + targetArchitect.Name + (Loc.En("world_action_initiator.s_moral_and_stability_values_in") + " ") + location.Name + Loc.En("world_action_initiator.leaving_a_lasting_impact"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiV")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(10, 20); // Minor Victory: Moderate corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(10, 20);
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_corrupted") + " ") + targetArchitect.Name + (Loc.En("world_action_initiator.s_moral_and_stability_values_in") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(5, 10); // Minor Defeat: Slight corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(5, 10);
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_corrupt") + " ") + targetArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.but_only_managed_to_cause_minor"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(0, 5); // Major Defeat: Almost no corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(0, 5);
                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.failed_to_corrupt") + " ") + targetArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.the_attempt_was_largely_ineffective"), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }

                    targetArchitect.MoralCompass -= moralChange;
                    targetArchitect.StabilityCompass -= stabilityChange;

                    foreach (Architect a in district.DistrictArchitects)
                    {
                        if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                        {
                            if (a == targetArchitect)
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.attempted_to_corrupt_your_psychology"))));
                            }
                            else
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.attempted_to_corrupt_the_psychology_of") + " ") + targetArchitect.Name));
                                Initiator.PissOffEntityOrPlace(a, true);
                            }

                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                        }
                    }
                }
            }

            else if (Action == "killtarget")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];
                Architect targetArchitect = (Architect)RelatedEntities[2];

                if (targetArchitect != null && district.DistrictArchitects.Contains(targetArchitect))
                {
                    string[] approaches = new string[]
                    {
            Loc.En("world_action_initiator.cautiously_stalked_the_target_from_a"),
            Loc.En("world_action_initiator.moved_in_silently_for_the_kill"),
            Loc.En("world_action_initiator.set_up_a_trap_using_the"),
            Loc.En("world_action_initiator.patiently_observed_the_target_waiting_for")
                    };
                    string[] fightDetails = new string[]
                    {
            Loc.En("world_action_initiator.the_confrontation_was_intense_and_brutal"),
            Loc.En("world_action_initiator.the_target_fought_back_fiercely"),
            Loc.En("world_action_initiator.the_attempt_was_swift_and_efficient"),
            Loc.En("world_action_initiator.the_struggle_lasted_for_a_long")
                    };

                    string approach = approaches[Game1.GameWorld.rnd.Next(approaches.Length)];
                    string fightDetail = fightDetails[Game1.GameWorld.rnd.Next(fightDetails.Length)];
                    string outcome;

                    if (Result == "MaV" || Result == "MiV")
                    {
                        outcome = Loc.En("world_action_initiator.in_the_end_the_assassin_completed");
                        targetArchitect.IsAlive = false;
                        LogEvent(Loc.En("world_action_initiator.located_assassinated_in", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("initiatorB", Initiator.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome), ("initiatorC", Initiator.Name), ("targetArchitectB", targetArchitect.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });

                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                            {
                                Initiator.PissOffEntityOrPlace(a, true);
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.murdered_a_friend_of_yours") + " ") + targetArchitect.Name + ""));
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }

                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KilledPeopleWhoActuallyMatter.Add(targetArchitect);
                    }
                    else if (Result == "MiD")
                    {
                        outcome = Loc.En("world_action_initiator.the_assassin_failed_but_managed_to");
                        LogEvent(Loc.En("world_action_initiator.located_the_attempt_failed_but_the", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("initiatorB", Initiator.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome)), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        if (Game1.GameWorld.rnd.Next(100) < 20 && Initiator is Architect a) // 20% chance of death
                        {
                            outcome = Loc.En("world_action_initiator.tragically_the_assassin_was_killed");
                            a.IsAlive = false;
                            LogEvent(Loc.En("world_action_initiator.located_tragically_was_killed_in_the", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("initiatorB", Initiator.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome), ("a", a.Name)), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                        }
                        else
                        {
                            outcome = Loc.En("world_action_initiator.the_assassin_failed_miserably_and_was");
                            LogEvent(Loc.En("world_action_initiator.located_the_assassin_managed_to_escape", ("initiator", Initiator.Name), ("targetArchitect", targetArchitect.Name), ("initiatorB", Initiator.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome)), location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                        }
                    }

                }
            }
            else if (Action == "incite")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                // Adjust WUACVP based on the result
                if (location.HomeCivilization == null)
                {
                    // sanctums, strongholds and the like belong to no society
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.tried_to_incite_unrest_in") + " ") + location.Name + Loc.En("world_action_initiator.but_there_was_no_society_there"), location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MaV")
                {
                    location.HomeCivilization.WakeUpAndChooseViolencePoints += Game1.GameWorld.rnd.Next(15, 21); // Major Victory, significant increase
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_incited") + " ") + location.Name + (" " + Loc.En("world_action_initiator.into_a_state_of_unrest_significantly")), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiV")
                {
                    location.HomeCivilization.WakeUpAndChooseViolencePoints += Game1.GameWorld.rnd.Next(5, 15); // Minor Victory, moderate increase
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.managed_to_stir_some_unrest_in") + " ") + location.Name + Loc.En("world_action_initiator.leading_to_a_moderate_increase_in"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiD")
                {
                    location.HomeCivilization.WakeUpAndChooseViolencePoints += Game1.GameWorld.rnd.Next(0, 5); // Minor Defeat, slight increase
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_incite_unrest_in") + " ") + location.Name + Loc.En("world_action_initiator.but_had_only_a_minimal_effect"), location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MaD")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.failed_to_incite_unrest_in") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }

                // Check if WUACVP exceeds 100 and trigger a war if so
                if (location.HomeCivilization != null && location.HomeCivilization.WakeUpAndChooseViolencePoints > 100)
                {
                    Location homeCapitol = location.HomeCivilization.Capitol;
                    if (homeCapitol != null)
                    {
                        // Find the closest civilization not already at war and not the same civilization
                        var closestCiv = GameWorld.Civilizations
                            .Where(c => c.Capitol != null) // Ensure the civilization has a capitol
                            .Where(c => c != location.HomeCivilization) // Ensure it's not the same civilization
                            .Where(c => WarSim.CanDeclare(location.HomeCivilization, c)) // not already at war (and nobody fighting two wars already)
                            .OrderBy(c => Vector2.Distance(
                                new Vector2(homeCapitol.Region.X, homeCapitol.Region.Z),
                                new Vector2(c.Capitol.Region.X, c.Capitol.Region.Z))) // Sort by proximity
                            .FirstOrDefault(); // Get the closest one

                        if (closestCiv != null)
                        {
                            // Add new war if it's valid (double-check it's not the same civilization)
                            if (closestCiv != location.HomeCivilization)
                            {
                                var started = WarSim.Declare(closestCiv, location.HomeCivilization, Initiator, Date);

                                GameWorld.HistoricalEvents.Add(new Event(Loc.En("world_action_initiator.a_society_declared_war_on_a", ("date", Date), ("homeCivilization", location.HomeCivilization.Name), ("type", location.HomeCivilization.Type), ("closestCiv", closestCiv.Name), ("typeB", closestCiv.Type), ("started", started.Name), ("initiator", Initiator.Name)), closestCiv.Capitol.Region, new EntityList<Entity>() { location.HomeCivilization, closestCiv, started, Initiator }).Typed("war", Initiator));

                                // Add grievances and tragedy points for affected architects
                                foreach (Architect a in GameWorld.AllHistoricalArchitects)
                                {
                                    if (a.HomeLocation != null && (a.HomeLocation.HomeCivilization == closestCiv || a.HomeLocation.HomeCivilization == location.HomeCivilization))
                                    {
                                        if (Game1.GameWorld.rnd.Next(3) != 1)
                                        {
                                            a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.caused_a_war_that_ruined_the"))));
                                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                                        }
                                    }
                                }

                                // Reset WUACVP
                                location.HomeCivilization.WakeUpAndChooseViolencePoints = 0;
                            }
                        }
                    }
                }


                // Decrease MoralCompass and StabilityCompass for Architects in the district
                foreach (Architect a in district.DistrictArchitects)
                {
                    a.MoralCompass -= Game1.GameWorld.rnd.Next(1, 3);
                    a.StabilityCompass -= Game1.GameWorld.rnd.Next(1, 3);
                }
            }

            else if (Action == "harvest")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                // Adjust the number of people or architects harvested based on effectiveness
                if (Result == "MaV" || Result == "MiV")
                {
                    int numberOfVictims = Result == "MaV" ? Game1.GameWorld.rnd.Next(3, 6) : Game1.GameWorld.rnd.Next(1, 3); // Major Victory harvests more, Minor Victory less

                    // Harvest unplaced population
                    if (district.UnplacedPopulation > 0)
                    {
                        int InitialPop = district.UnplacedPopulation;
                        district.UnplacedPopulation = Math.Max(0, district.UnplacedPopulation - numberOfVictims);

                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.killed") + " ") + (InitialPop - district.UnplacedPopulation).ToString() + (" " + Loc.En("world_action_initiator.people_in") + " ") + location.Name + Loc.En("world_action_initiator.and_harvested_their_energy"), location.Region, new EntityList<Entity>() { Initiator, location });
                        Initiator.PissOffEntityOrPlace(location, true);

                        int DecideAge = Game1.GameWorld.rnd.Next(1, 6);
                        if (DecideAge == 1)
                        {
                            ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KilledChildren += (InitialPop - district.UnplacedPopulation);
                        }
                        else if (DecideAge < 4)
                        {
                            ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KilledMen += (InitialPop - district.UnplacedPopulation);
                        }
                        else
                        {
                            ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KilledWomen += (InitialPop - district.UnplacedPopulation);
                        }
                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != Initiator)
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.harvested_energy_causing_the_death_of") + " ") + location.Name + ""));
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }
                    }
                    else if (district.DistrictArchitects.Count() > 0 && district.UnplacedPopulation == 0)
                    {
                        EntityList<Architect> architectsList = district.DistrictArchitects.ToEntityList();
                        Game1.Shuffle(architectsList);

                        for (int i = 0; i < numberOfVictims && architectsList.Count > 0; i++)
                        {
                            Architect affectedArchitect = architectsList.First();
                            architectsList.Remove(affectedArchitect);

                            if (affectedArchitect == Initiator || !affectedArchitect.IsAlive)
                            {
                                continue;
                            }

                            affectedArchitect.IsAlive = false;

                            district.ArchitectsToRemove.Add(affectedArchitect);

                            LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.assassinated") + " ") + affectedArchitect.Name + " in " + location.Name + Loc.En("world_action_initiator.and_harvested_their_energy"), location.Region, new EntityList<Entity>() { Initiator, affectedArchitect, location });

                            ((Architect)Initiator).KilledPeopleWhoActuallyMatter.Add(affectedArchitect);
                            foreach (Architect a in district.DistrictArchitects)
                            {
                                if (Game1.GameWorld.rnd.Next(4) == 1 && a != affectedArchitect)
                                {
                                    a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.murdered_and_harvested_energy_from_your") + " ") + affectedArchitect.Name + ""));
                                    location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                                }
                            }
                        }
                    }
                }
                else if (Result == "MiD")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_harvest_energy_in") + " ") + location.Name + Loc.En("world_action_initiator.but_only_managed_to_cause_a"), location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MaD")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.failed_miserably_in_the_attempt_to_2") + " ") + location.Name + Loc.En("world_action_initiator.and_was_unable_to_claim_any"), location.Region, new EntityList<Entity>() { Initiator, location });
                }

                // Check if they have gained enough power to learn new spells
                if (((Architect)Initiator).KilledChildren + ((Architect)Initiator).KilledMen + ((Architect)Initiator).KilledWomen + ((Architect)Initiator).KilledPeopleWhoActuallyMatter.Count() > 100 && ((Architect)Initiator).SpellsKnown.Count() < 3)
                {
                    ((Architect)Initiator).SpellsKnown = new EntityList<Entity>(GameWorld.AllSpells.Union(GameWorld.AllLegendarySpells));
                    ((Architect)Initiator).Focus = 15;
                    LogEvent((Loc.En("world_action_initiator.after_harvesting_enough_energy_and_renouncing") + " ") + Initiator.Name + (" " + Loc.En("world_action_initiator.became_infused_with_unfathomable_power_from")), location.Region, new EntityList<Entity>() { Initiator, location });
                }
            }

            else if (Action == "rupture")
            {
                Location location = (Location)RelatedEntities[0];
                Architect calamitizer = (Architect)Initiator;

                if (Result == "MaV")
                {
                    List<(int x, int z)> validRegions = new List<(int, int)>();

                    for (int x = 0; x < GameWorld.Width; x++)
                    {
                        for (int z = 0; z < GameWorld.Length; z++)
                        {
                            Region region = GameWorld.WorldMap[x + z * GameWorld.Width];
                            if (region.Biome == "void" || region.Biome == "ethereal")
                            {
                                validRegions.Add((x, z));
                            }
                        }
                    }

                    if (validRegions.Count() > 0)
                    {
                        var (ruptureX, ruptureZ) = validRegions[Game1.GameWorld.rnd.Next(validRegions.Count())];

                        GameWorld.TriggerRupture(ruptureX, ruptureZ, calamitizer, Game1.GameWorld.rnd.Next(1, 6));

                        int scanRadius = 8;
                        for (int x = Math.Max(0, ruptureX - scanRadius); x <= Math.Min(GameWorld.Width - 1, ruptureX + scanRadius); x++)
                        {
                            for (int z = Math.Max(0, ruptureZ - scanRadius); z <= Math.Min(GameWorld.Length - 1, ruptureZ + scanRadius); z++)
                            {
                                if (GameWorld.CalculateDistance(ruptureX, ruptureZ, x, z) > 3 && GameWorld.CalculateDistance(ruptureX, ruptureZ, x, z) <= scanRadius)
                                {
                                    Location nearbyLocation = GameWorld.WorldMap[x + z * GameWorld.Width].Location;
                                    if (nearbyLocation != null)
                                    {
                                        Initiator.PissOffEntityOrPlace(location, false);

                                        foreach (District district in nearbyLocation.Districts)
                                        {
                                            foreach (Architect architect in district.DistrictArchitects)
                                            {
                                                if (Game1.GameWorld.rnd.Next(4) == 1 && architect != calamitizer)
                                                {
                                                    architect.Grievances.Add((calamitizer.ID, (" " + Loc.En("world_action_initiator.caused_a_cataclysmic_rupture_near_your"))));
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.successfully_caused_a_catastrophic_rupture_obliterating") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
                    }
                }
                else if (Result == "MiV")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.attempted_to_cause_a_rupture_near") + " ") + location.Name + Loc.En("world_action_initiator.but_the_ritual_was_contained_before"), location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MiD")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.failed_to_cause_a_rupture_near") + " ") + location.Name + Loc.En("world_action_initiator.the_attempt_caused_a_minor_disturbance"), location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MaD")
                {
                    LogEvent(Initiator.Name + (" " + Loc.En("world_action_initiator.completely_failed_in_an_attempt_to") + " ") + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
                }
            }

            else if (Action == "artifacttheft")
            {
                Location location = (Location)RelatedEntities[0];
                Structure targetStructure = (Structure)RelatedEntities[2];
                Object targetObject = (Object)RelatedEntities[3];

                // Cast initiator as an Architect or Group
                Architect initiatorArchitect = Initiator as Architect;
                Group initiatorGroup = Initiator as Group;

                string initiatorName = initiatorArchitect?.Name ?? initiatorGroup?.Name;
                string rogueText = initiatorGroup != null ? "rogues" : "rogue";

                if (targetStructure.HistoricalObjects.Contains(targetObject))
                {
                    string[] approaches = new string[]
                    {
            Loc.En("world_action_initiator.carefully_planned_the_heist"),
            Loc.En("world_action_initiator.moved_in_quietly_avoiding_detection"),
            Loc.En("world_action_initiator.used_the_cover_of_night_to"),
            Loc.En("world_action_initiator.waited_patiently_for_the_right_moment")
                    };
                    string[] theftDetails = new string[]
                    {
            Loc.En("world_action_initiator.the_attempt_was_tense_and_nerve"),
            Loc.En("world_action_initiator.the_target_location_was_well_guarded"),
            Loc.En("world_action_initiator.the_theft_was_executed_swiftly"),
            Loc.En("world_action_initiator.it_was_a_long_and_risky")
                    };
                    string[] successes = new string[]
                    {
            Loc.En("world_action_initiator.in_the_end_the_successfully_stole", ("rogueText", rogueText)),
            Loc.En("world_action_initiator.the_made_off_with_the_treasure", ("rogueText", rogueText)),
            Loc.En("world_action_initiator.the_completed_the_heist_with_great", ("rogueText", rogueText)),
            Loc.En("world_action_initiator.ultimately_the_managed_to_secure_the", ("rogueText", rogueText))
                    };
                    string[] failures = new string[]
                    {
            Loc.En("world_action_initiator.the_were_caught_but_managed_to", ("rogueText", rogueText)),
            Loc.En("world_action_initiator.the_target_was_too_heavily_guarded", ("rogueText", rogueText)),
            Loc.En("world_action_initiator.the_were_forced_to_abandon_the", ("rogueText", rogueText)),
            Loc.En("world_action_initiator.despite_their_efforts_the_failed_to", ("rogueText", rogueText))
                    };

                    string[] deaths;

                    if (targetStructure.Block.District.Location.Government != null)
                    {
                        deaths = new string[]
                        {
                (Loc.En("world_action_initiator.the_were_caught_and_executed_by", ("rogueText", rogueText)) + " ") + targetStructure.Block.District.Location.Government.Name,
                Loc.En("world_action_initiator.the_guards_overpowered_and_killed_the", ("rogueText", rogueText)),
                Loc.En("world_action_initiator.the_met_their_demise_during_the", ("rogueText", rogueText)),
                Loc.En("world_action_initiator.tragically_the_did_not_survive_the", ("rogueText", rogueText))
                        };
                    }
                    else
                    {
                        deaths = new string[]
                        {
                Loc.En("world_action_initiator.the_were_caught_and_executed_by_2", ("rogueText", rogueText)),
                Loc.En("world_action_initiator.the_guards_overpowered_and_killed_the", ("rogueText", rogueText)),
                Loc.En("world_action_initiator.the_met_their_demise_during_the", ("rogueText", rogueText)),
                Loc.En("world_action_initiator.tragically_the_did_not_survive_the", ("rogueText", rogueText))
                        };
                    }

                    string approach = approaches[Game1.GameWorld.rnd.Next(approaches.Length)];
                    string theftDetail = theftDetails[Game1.GameWorld.rnd.Next(theftDetails.Length)];
                    string outcome = "";

                    if (Result == "MaV")
                    {
                        // Major Victory: Successful theft
                        outcome = successes[Game1.GameWorld.rnd.Next(successes.Length)];
                        if (initiatorArchitect != null)
                        {
                            initiatorArchitect.Inventory.Add(targetObject);
                        }
                        else if (initiatorGroup != null)
                        {
                            initiatorGroup.Leader.Inventory.Add(targetObject);
                        }
                        targetStructure.HistoricalObjects.Remove(targetObject);
                        // the piece remembers it, and whoever it belonged to wants it back
                        {
                            int thiefId = initiatorArchitect?.ID ?? initiatorGroup?.Leader?.ID ?? 0;
                            targetObject.AddProvenance(Loc.En("world_action_initiator.stolen_from_in_by_year", ("targetStructure", targetStructure.Name), ("location", location.Name), ("initiatorName", initiatorName), ("T", (int)Math.Round(GameWorld.Cycle / 290304000))));
                            var wronged = targetStructure.Owner as Architect ?? (targetStructure.Owner as Group)?.Leader ?? location.Government as Architect ?? (location.Government as Group)?.Leader;
                            if (wronged != null && wronged.IsAlive && thiefId != 0 && wronged.ID != thiefId)
                            {
                                wronged.Grievances.Add((thiefId, Loc.En("world_action_initiator.stole_from", ("initiatorName", initiatorName), ("targetObject", targetObject.Name), ("targetStructure", targetStructure.Name))));
                            }
                        }
                        LogEvent(Loc.En("world_action_initiator.found_the_treasure_at_the_theft", ("initiatorName", initiatorName), ("targetObject", targetObject.ReferredToNames[0]), ("location", location.Name), ("initiatorNameB", initiatorName), ("approach", approach), ("theftDetail", theftDetail), ("outcome", outcome)), location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                    }
                    else if (Result == "MiV")
                    {
                        // Minor Victory: Partial success with escape
                        outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                        LogEvent(Loc.En("world_action_initiator.attempted_to_steal_the_treasure_from", ("initiatorName", initiatorName), ("targetObject", targetObject.ReferredToNames[0]), ("location", location.Name), ("initiatorNameB", initiatorName), ("approach", approach), ("theftDetail", theftDetail), ("outcome", outcome), ("rogueText", rogueText)), location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                    }
                    else if (Result == "MiD")
                    {
                        // Minor Defeat: Failure but with escape
                        outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                        LogEvent(Loc.En("world_action_initiator.attempted_to_steal_the_treasure_from_2", ("initiatorName", initiatorName), ("targetObject", targetObject.ReferredToNames[0]), ("location", location.Name), ("initiatorNameB", initiatorName), ("approach", approach), ("theftDetail", theftDetail), ("outcome", outcome), ("rogueText", rogueText)), location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                    }
                    else if (Result == "MaD")
                    {
                        // Major Defeat: Failure with a 20% chance of death
                        if (Game1.GameWorld.rnd.Next(5) == 0)  // 20% chance of death
                        {
                            outcome = deaths[Game1.GameWorld.rnd.Next(deaths.Length)];
                            if (initiatorArchitect != null)
                            {
                                initiatorArchitect.IsAlive = false;
                            }
                            else if (initiatorGroup != null)
                            {
                                initiatorGroup.Leader.IsAlive = false;
                            }
                            LogEvent(Loc.En("world_action_initiator.attempted_to_steal_the_treasure_from_3", ("initiatorName", initiatorName), ("targetObject", targetObject.ReferredToNames[0]), ("location", location.Name), ("initiatorNameB", initiatorName), ("approach", approach), ("theftDetail", theftDetail), ("outcome", outcome), ("rogueText", rogueText)), location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                        }
                        else
                        {
                            outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                            LogEvent(Loc.En("world_action_initiator.attempted_to_steal_the_treasure_from_4", ("initiatorName", initiatorName), ("targetObject", targetObject.ReferredToNames[0]), ("location", location.Name), ("initiatorNameB", initiatorName), ("approach", approach), ("theftDetail", theftDetail), ("outcome", outcome), ("rogueText", rogueText)), location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                        }
                    }

                    // Add grievances and reputation changes
                    if (location.Government is Group governmentGroup)
                    {
                        Initiator.PissOffEntityOrPlace(governmentGroup, true);
                        foreach (Architect a in governmentGroup.Architects)
                        {
                            a.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, Loc.En("world_action_initiator.attempted_to_steal_a_treasured_artifact", ("initiatorName", initiatorName), ("targetObject", targetObject.Name), ("location", location.Name))));
                        }
                    }
                    else if (location.Government is Architect governmentArchitect)
                    {
                        Initiator.PissOffEntityOrPlace(governmentArchitect, true);
                        governmentArchitect.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, Loc.En("world_action_initiator.attempted_to_steal_a_treasured_artifact", ("initiatorName", initiatorName), ("targetObject", targetObject.Name), ("location", location.Name))));
                    }

                    if (targetObject.Creator != null)
                    {
                        if (targetObject.Creator is Architect creatorArchitect)
                        {
                            Initiator.PissOffEntityOrPlace(creatorArchitect, true);
                            creatorArchitect.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, Loc.En("world_action_initiator.stole_a_creation_of_great_cultural", ("initiatorName", initiatorName), ("targetObject", targetObject.Name))));
                        }
                        else if (targetObject.Creator is Group creatorGroup)
                        {
                            Initiator.PissOffEntityOrPlace(creatorGroup, true);
                            foreach (Architect member in creatorGroup.Architects)
                            {
                                member.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, Loc.En("world_action_initiator.stole_a_creation_of_great_cultural", ("initiatorName", initiatorName), ("targetObject", targetObject.Name))));
                            }
                        }
                    }
                }
            }



            else if (Action == "hunterfight")
            {
                Architect targetArchitect = (Architect)RelatedEntities[2];
                Architect initiatorArchitect = (Architect)Initiator;

                string[] approaches = new string[]
                {
        Loc.En("world_action_initiator.cautiously_stalked_the_target_from_the"),
        Loc.En("world_action_initiator.moved_in_hoping_for_a_swift"),
        Loc.En("world_action_initiator.set_up_an_ambush_using_the"),
        Loc.En("world_action_initiator.patiently_waited_for_the_perfect_moment")
                };
                string[] fightDetails = new string[]
                {
        Loc.En("world_action_initiator.the_battle_was_fierce_and_relentless"),
        Loc.En("world_action_initiator.the_target_put_up_a_strong"),
        Loc.En("world_action_initiator.the_fight_was_over_quickly"),
        Loc.En("world_action_initiator.the_fight_was_a_struggle_that")
                };
                string[] victories = new string[]
                {
        Loc.En("world_action_initiator.in_the_end_the_hunter_emerged"),
        Loc.En("world_action_initiator.the_hunter_triumphed_with_ease"),
        Loc.En("world_action_initiator.the_hunter_claimed_victory_after_a"),
        Loc.En("world_action_initiator.ultimately_the_hunter_stood_victorious")
                };
                string[] failures = new string[]
                {
        Loc.En("world_action_initiator.unfortunately_the_hunter_was_defeated_though"),
        Loc.En("world_action_initiator.the_target_managed_to_escape"),
        Loc.En("world_action_initiator.the_hunter_was_forced_to_retreat"),
        Loc.En("world_action_initiator.despite_their_efforts_the_hunter_failed")
                };
                string[] deaths = new string[]
                {
        Loc.En("world_action_initiator.tragically_the_hunter_was_slain"),
        Loc.En("world_action_initiator.the_target_overpowered_and_killed_the"),
        Loc.En("world_action_initiator.the_hunter_met_their_demise_in"),
        Loc.En("world_action_initiator.sadly_the_hunter_did_not_survive")
                };

                string approach = approaches[Game1.GameWorld.rnd.Next(approaches.Length)];
                string fightDetail = fightDetails[Game1.GameWorld.rnd.Next(fightDetails.Length)];
                string outcome = "";

                if (Result == "MaV")
                {
                    // Major Victory: Successful kill
                    outcome = victories[Game1.GameWorld.rnd.Next(victories.Length)];
                    targetArchitect.IsAlive = false;
                    LogEvent(Loc.En("world_action_initiator.located_assassinated_in_2", ("initiatorArchitect", initiatorArchitect.Name), ("targetArchitect", targetArchitect.Name), ("initiatorArchitectB", initiatorArchitect.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome), ("initiatorArchitectC", initiatorArchitect.Name), ("targetArchitectB", targetArchitect.Name), ("location", targetArchitect.Location?.Name ?? Loc.En("world_action_initiator.the_wilds"))), targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                }
                else if (Result == "MiV")
                {
                    // Minor Victory: Target escapes, but initiator survives
                    outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                    LogEvent(Loc.En("world_action_initiator.engaged_in_combat_with_the_target", ("initiatorArchitect", initiatorArchitect.Name), ("targetArchitect", targetArchitect.Name), ("initiatorArchitectB", initiatorArchitect.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome)), targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                }
                else if (Result == "MiD")
                {
                    // Minor Defeat: Initiator fails but escapes alive
                    outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                    LogEvent(Loc.En("world_action_initiator.attempted_to_take_down_the_hunter", ("initiatorArchitect", initiatorArchitect.Name), ("targetArchitect", targetArchitect.Name), ("initiatorArchitectB", initiatorArchitect.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome)), targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                }
                else if (Result == "MaD")
                {
                    // Major Defeat: Initiator might die, 20% chance of death
                    if (Game1.GameWorld.rnd.Next(5) == 0) // 20% chance of death
                    {
                        outcome = deaths[Game1.GameWorld.rnd.Next(deaths.Length)];
                        initiatorArchitect.IsAlive = false;
                        LogEvent(Loc.En("world_action_initiator.hunted_tragically_was_killed_in_the", ("initiatorArchitect", initiatorArchitect.Name), ("targetArchitect", targetArchitect.Name), ("initiatorArchitectB", initiatorArchitect.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome), ("initiatorArchitectC", initiatorArchitect.Name)), targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                    }
                    else
                    {
                        outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                        LogEvent(Loc.En("world_action_initiator.attempted_to_kill_the_hunter_barely", ("initiatorArchitect", initiatorArchitect.Name), ("targetArchitect", targetArchitect.Name), ("initiatorArchitectB", initiatorArchitect.Name), ("approach", approach), ("fightDetail", fightDetail), ("outcome", outcome)), targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                    }
                }
            }


            else if (Action == "negotiate")
            {
                Architect initiatorArchitect = (Architect)Initiator;

                // Randomly select the negotiation topic
                string[] topics = { "peace", "trade", "threat", "relations" };
                string negotiationTopic = topics[Game1.GameWorld.rnd.Next(topics.Length)];

                string successMessage = "";
                string failureMessage = "";
                Entity threat = null;

                if (negotiationTopic == "peace")
                {
                    successMessage = Loc.En("world_action_initiator.successfully_negotiated_with_to_promote_peace", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name));
                    failureMessage = Loc.En("world_action_initiator.attempted_to_negotiate_peace_with_but", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name));
                }
                else if (negotiationTopic == "trade")
                {
                    successMessage = Loc.En("world_action_initiator.successfully_negotiated_with_to_promote_trade", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name));
                    failureMessage = Loc.En("world_action_initiator.attempted_to_promote_trade_with_but", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name));
                }
                else if (negotiationTopic == "threat")
                {
                    string additionalInfo = "";

                    int threatType = Game1.GameWorld.rnd.Next(1, 4);
                    // a young world may have no calamity yet, and realms have no colossals or blights
                    bool Has(int t) => t == 1 ? GameWorld.Colossals.Count() > 0 : t == 2 ? GameWorld.Blights.Count() > 0 : GameWorld.Calamity.Count > 0;
                    if (!Has(threatType))
                    {
                        threatType = new[] { 1, 2, 3 }.FirstOrDefault(Has);
                    }
                    if (threatType == 0)
                    {
                        threat = initiatorArchitect.Location;
                        additionalInfo = Loc.En("world_action_initiator.s_many_dangers");
                    }
                    else if (threatType == 1)
                    {
                        threat = GameWorld.Colossals[Game1.GameWorld.rnd.Next(GameWorld.Colossals.Count())];
                    }
                    else if (threatType == 2)
                    {
                        threat = GameWorld.Blights[Game1.GameWorld.rnd.Next(GameWorld.Blights.Count())];
                    }
                    else
                    {
                        threat = GameWorld.Calamity[0];
                        additionalInfo = (" " + Loc.En("world_action_initiator.and_their_gang_of", ("calamityIdeologicalO", Game1.CalamityIdeologicalObsessionMapping[GameWorld.CalamityIdeologicalObsession])));
                    }

                    successMessage = Loc.En("world_action_initiator.successfully_negotiated_with_to_deal_with", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name), ("threat", threat.Name), ("additionalInfo", additionalInfo));
                    failureMessage = Loc.En("world_action_initiator.attempted_to_negotiate_a_response_to", ("initiatorArchitect", initiatorArchitect.Name), ("threat", threat.Name), ("additionalInfo", additionalInfo));
                }
                else if (negotiationTopic == "relations")
                {
                    successMessage = Loc.En("world_action_initiator.successfully_negotiated_with_to_establish_better", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name));
                    failureMessage = Loc.En("world_action_initiator.attempted_to_improve_relations_with_but", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name));
                }

                if (Result == "MaV" || Result == "MiV")
                {
                    if (negotiationTopic == "threat")
                    {
                        LogEvent(successMessage, initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location, threat });
                    }
                    else
                    {
                        LogEvent(successMessage, initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });
                    }
                }
                else
                {
                    if (negotiationTopic == "threat")
                    {
                        LogEvent(failureMessage, initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location, threat });
                    }
                    else
                    {
                        LogEvent(failureMessage, initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });
                    }
                }
            }

            else if (Action == "visitation")
            {
                Architect initiatorArchitect = (Architect)Initiator;
                District selectedDistrict = (District)RelatedEntities[1];

                string[] shobeSubjects = new string[]
                {
        "relationships", "mining", "combat", "crafting", "trading", "stealth", "alchemy", "cooking", "fishing",
        "hunting", "quests", "gathering", "imbuement", "healing", "navigation", "tactics", "survival",
        "diplomacy", "lockpicking", Loc.En("world_action_initiator.animal_taming"), "herbalism", "herbs", "blacksmithing", "tailoring",
        "carpentry", "architecture", "history", "sailing", "farming", "brewing", "divination", "spellcasting",
        "negotiation", "investigation", "potions", "archery", "swordsmanship", Loc.En("world_action_initiator.armor_crafting"), "thievery",
        "mountaineering", "cartography", "astronomy", "necromancy", "spatiomancy", "conjuromancy", "fractalmancy",
        "perceptomancy", "beasts", "divinity", "illusion", "mechanics", "engineering"
                };

                bool pillagingStill = true;
                int diminishingReturnCounter = 0;

                while (pillagingStill)
                {
                    int decider = Game1.GameWorld.rnd.Next(100);

                    if (decider < 5)
                    {
                        if (selectedDistrict.DistrictArchitects.Count() > 0)
                        {
                            Architect selectedArch = Game1.GetRandomItem<Architect>(selectedDistrict.DistrictArchitects);
                            LogEvent(Loc.En("world_action_initiator.had_a_lovely_chat_about_in", ("initiatorArchitect", initiatorArchitect.Name), ("shobeSubjects", shobeSubjects[Game1.GameWorld.rnd.Next(shobeSubjects.Length)]), ("location", initiatorArchitect.Location.Name), ("selectedArch", selectedArch.Name)), initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location, selectedArch });
                        }
                    }
                    else if (decider < 7)
                    {
                        EntityList<Object> o = GameWorld.LootTableMachine("general", true, initiatorArchitect);
                        initiatorArchitect.Location.Wealth += Game1.GameWorld.rnd.Next(20, 50);
                        initiatorArchitect.Inventory.AddRange(o);
                        LogEvent(Loc.En("world_action_initiator.purchased_some_general_items_from", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name)), initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });
                    }
                    else if (decider < 20)
                    {
                        pillagingStill = false;
                    }

                    if (diminishingReturnCounter > 1)
                    {
                        pillagingStill = false;
                    }

                    diminishingReturnCounter++;
                }

                initiatorArchitect.AdventureCooldown = Game1.GameWorld.rnd.Next(50, 100 + initiatorArchitect.Age);
            }

            else if (Action == "adventure")
            {
                Architect initiatorArchitect = (Architect)Initiator;

                bool pillagingStill = true;
                int diminishingReturnCounter = 0;

                // Store adventure events
                List<string> adventureEvents = new List<string>();

                if (WorldSubgroupManager.AdventuringLocations.Contains(initiatorArchitect.Location.Type))
                {
                    while (pillagingStill)
                    {
                        int decider = Game1.GameWorld.rnd.Next(100);

                        if (decider < 5)
                        {
                            pillagingStill = false;
                        }
                        else if (decider < 7)
                        {
                            EntityList<Structure> structures = Game1.ShuffleNewEL(initiatorArchitect.Location.AllStructures);
                            Structure selectedStructure = null;
                            Object selectedArtifact = null;

                            foreach (var structure in structures)
                            {
                                if (structure.HistoricalObjects != null && structure.HistoricalObjects.Count() > 0)
                                {
                                    selectedArtifact = structure.HistoricalObjects[Game1.GameWorld.rnd.Next(structure.HistoricalObjects.Count())];
                                    selectedStructure = structure;
                                    break;
                                }
                            }

                            if (selectedStructure != null && selectedArtifact != null)
                            {
                                LogEvent(Loc.En("world_action_initiator.took_from", ("initiatorArchitect", initiatorArchitect.Name), ("selectedArtifact", selectedArtifact), ("selectedStructure", selectedStructure.Name)), initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });
                                initiatorArchitect.Inventory.Add(selectedArtifact);
                                selectedStructure.HistoricalObjects.Remove(selectedArtifact);

                                string[] options = {
                        Loc.En("world_action_initiator.i_discovered_a_rare_artifact_in", ("selectedStructure", selectedStructure.Name)),
                        Loc.En("world_action_initiator.in_i_stumbled_upon_a_fascinating", ("selectedStructure", selectedStructure.Name)),
                        Loc.En("world_action_initiator.i_explored_and_came_across_an", ("selectedStructure", selectedStructure.Name))
                    };
                                adventureEvents.Add(options[Game1.GameWorld.rnd.Next(options.Length)]);
                            }
                        }
                        else if (decider < 20)
                        {
                            EntityList<Object> o = GameWorld.LootTableMachine("general", true, initiatorArchitect);
                            initiatorArchitect.Location.Wealth -= Game1.GameWorld.rnd.Next(50, 100);
                            initiatorArchitect.Inventory.AddRange(o);
                            LogEvent(Loc.En("world_action_initiator.stole_some_general_items_from", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name)), initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });

                            string[] options = {
                    Loc.En("world_action_initiator.i_managed_to_acquire_some_valuable"),
                    Loc.En("world_action_initiator.i_found_and_secured_several_useful"),
                    Loc.En("world_action_initiator.i_successfully_collected_a_few_precious")
                };
                            adventureEvents.Add(options[Game1.GameWorld.rnd.Next(options.Length)]);
                            diminishingReturnCounter++;
                            pillagingStill = false;
                        }

                        if (diminishingReturnCounter > 1)
                        {
                            pillagingStill = false;
                        }
                    }
                }
                else if (WorldSubgroupManager.VisitationLocations.Contains(initiatorArchitect.Location.Type))
                {
                    string[] shobeSubjects = new string[]
                    {
            "relationships", "mining", "combat", "crafting", "trading", "stealth", "alchemy", "cooking", "fishing",
            "hunting", "quests", "gathering", "imbuement", "healing", "navigation", "tactics", "survival",
            "diplomacy", "lockpicking", Loc.En("world_action_initiator.animal_taming"), "herbalism", "herbs", "blacksmithing", "tailoring",
            "carpentry", "architecture", "history", "sailing", "farming", "brewing", "divination", "spellcasting",
            "negotiation", "investigation", "swordsmanship", "thievery",
            "cartography", "astronomy", "necromancy", "spatiomancy", "conjuromancy", "fractalmancy",
            "perceptomancy", "beasts", "divinity", "illusion", "mechanics", "engineering"
                    };

                    while (pillagingStill)
                    {
                        int decider = Game1.GameWorld.rnd.Next(100);

                        if (decider < 5)
                        {
                            District selectedDistrict = initiatorArchitect.Location.Districts[Game1.GameWorld.rnd.Next(initiatorArchitect.Location.Districts.Count())];

                            if (selectedDistrict.DistrictArchitects.Count() > 0)
                            {
                                Architect selectedArch = Game1.GetRandomItem<Architect>(selectedDistrict.DistrictArchitects);

                                string topic = shobeSubjects[Game1.GameWorld.rnd.Next(shobeSubjects.Length)];
                                LogEvent(Loc.En("world_action_initiator.had_a_lovely_chat_about_in_2", ("initiatorArchitect", initiatorArchitect.Name), ("topic", topic), ("location", initiatorArchitect.Location.Name), ("selectedArch", selectedArch.Name)), selectedArch.Location.Region, new EntityList<Entity>() { Initiator, initiatorArchitect.Location, selectedArch });

                                string[] options = {
                        Loc.En("world_action_initiator.i_had_an_engaging_conversation_about", ("topic", topic), ("selectedArch", selectedArch.Name)),
                        Loc.En("world_action_initiator.and_i_discussed_in_depth_and", ("selectedArch", selectedArch.Name), ("topic", topic)),
                        Loc.En("world_action_initiator.i_spent_some_time_talking_with", ("selectedArch", selectedArch.Name), ("topic", topic))
                    };
                                adventureEvents.Add(options[Game1.GameWorld.rnd.Next(options.Length)]);
                            }
                        }
                        else if (decider < 7)
                        {
                            EntityList<Object> o = GameWorld.LootTableMachine("general", true, initiatorArchitect);
                            initiatorArchitect.Location.Wealth += Game1.GameWorld.rnd.Next(20, 50);
                            initiatorArchitect.Inventory.AddRange(o);
                            LogEvent(Loc.En("world_action_initiator.purchased_some_general_items_from", ("initiatorArchitect", initiatorArchitect.Name), ("location", initiatorArchitect.Location.Name)), initiatorArchitect.Location.Region, new EntityList<Entity>() { Initiator, initiatorArchitect.Location });

                            string[] options = {
                    Loc.En("world_action_initiator.i_purchased_some_much_needed_supplies"),
                    Loc.En("world_action_initiator.i_acquired_a_few_handy_items"),
                    Loc.En("world_action_initiator.the_marketplace_provided_just_the_tools")
                };
                            adventureEvents.Add(options[Game1.GameWorld.rnd.Next(options.Length)]);
                        }
                        else if (decider < 20)
                        {
                            pillagingStill = false;
                        }
                    }
                }

                // Compose the adventure log letter
                if (Game1.GameWorld.rnd.Next(5) == 0 && adventureEvents.Count > 1) // 20% chance to write the letter
                {
                    List<string> transitions = new List<string>() { "Then,", Loc.En("world_action_initiator.after_that"), Loc.En("world_action_initiator.later_on"), Loc.En("world_action_initiator.soon_after") };
                    List<string> endingStatements = new List<string>()
                    {
                        Loc.En("world_action_initiator.it_was_an_unforgettable_journey_and"),
                        Loc.En("world_action_initiator.this_adventure_taught_me_so_much"),
                        Loc.En("world_action_initiator.what_a_thrilling_journey_it_has")
                    };

                    // Add transitions to adventure events
                    for (int i = 1; i < adventureEvents.Count; i++)
                    {
                        adventureEvents[i] = $"{transitions[Game1.GameWorld.rnd.Next(transitions.Count)]} {adventureEvents[i]}";
                    }

                    string[] openings = new string[]
                    {
    Loc.En("world_action_initiator.dear_friend"),
    Loc.En("world_action_initiator.to_whom_it_may_concern"),
    "Greetings,",
    Loc.En("world_action_initiator.hello_there")
                    };

                    string[] closings = new string[]
                    {
    "Sincerely,",
    "Yours,",
    Loc.En("world_action_initiator.with_kind_regards"),
    Loc.En("world_action_initiator.warm_regards")
                    };

                    LocString adventureLog = $"{openings[Game1.GameWorld.rnd.Next(openings.Length)]}{adventureEvents[0]}" +
                                          $"{string.Join("", adventureEvents.Skip(1))}" +
                                          $"{endingStatements[Game1.GameWorld.rnd.Next(endingStatements.Count)]}" +
                                          $"{closings[Game1.GameWorld.rnd.Next(closings.Length)]} {initiatorArchitect.Name}";


                    if(initiatorArchitect.Contacts.Count > 0)
                    {
                        // Create and store the letter
                        Letter adventureLetter = new Letter(
                            initiatorArchitect,
                            (initiatorArchitect.Contacts)[Game1.GameWorld.rnd.Next(initiatorArchitect.Contacts.Count)],
                            new TextStorage(adventureLog, Color.LightGreen, new EntityList<Entity>()),
                            false
                        );
                    }
                }
            }


            else if (Action == "theft")
            {
                Location location = (Location)RelatedEntities[0];
                int reputationChange = 0;

                string industry = location.Districts[Game1.GameWorld.rnd.Next(location.Districts.Count())].Industry;
                string profession = Game1.IndustryToProfession[industry];

                if (industry == "military" || industry == "waspkeeping")
                {
                    industry += (" " + Loc.En("world_action_initiator.supplies"));
                }

                if (Result == "MaV" || Result == "MiV")
                {
                    int stolenWealth = Game1.GameWorld.rnd.Next(100, 300);
                    location.Wealth -= stolenWealth;

                    LogEvent(Loc.En("world_action_initiator.successfully_stole_from_this_has_significantly", ("initiator", Initiator.Name), ("industry", industry), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -5;  // Higher penalty for successful thefts

                    foreach (District d in location.Districts)
                    {
                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (a.Profession == profession)
                            {
                                a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.stole_impacting_livelihood", ("industry", industry), ("possessivePronoun", a.PossessivePronoun)))));
                            }
                        }
                    }
                }
                else if (Result == "MiD")
                {
                    LogEvent(Loc.En("world_action_initiator.attempted_to_steal_from_but_was", ("initiator", Initiator.Name), ("industry", industry), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -3;

                    // Minor impact on wealth due to the failure
                    location.Wealth -= Game1.GameWorld.rnd.Next(20, 100);
                }
                else if (Result == "MaD")
                {
                    LogEvent(Loc.En("world_action_initiator.attempted_to_steal_from_but_failed", ("initiator", Initiator.Name), ("industry", industry), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -10;  // Higher penalty for being caught in a major failure

                    // Very minor or no impact on wealth due to the failure
                    location.Wealth -= Game1.GameWorld.rnd.Next(0, 50);
                }

                // Apply the reputation change based on the initiator type
                if (Initiator is Architect architectInitiator)
                {
                    architectInitiator.Reputation += reputationChange;
                }
                else if (Initiator is Group groupInitiator)
                {
                    groupInitiator.Reputation += reputationChange;
                }

                Initiator.PissOffEntityOrPlace(location, true);
            }

            else if (Action == "embezzlement")
            {
                Location location = (Location)RelatedEntities[0];
                int reputationChange = 0;

                if (Result == "MaV" || Result == "MiV")
                {
                    LogEvent(Loc.En("world_action_initiator.successfully_set_up_means_to_embezzle", ("initiator", Initiator.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -2;  // Slightly higher penalty for a successful embezzlement

                    location.Embezzlements.Add(Initiator);

                    if (location.Government is Group governmentGroup)
                    {
                        foreach (Architect a in governmentGroup.Architects)
                        {
                            a.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.embezzled_funds_from_the_government_undermining", ("possessivePronoun", a.PossessivePronoun)))));
                        }
                    }
                    else if (location.Government is Architect governmentArchitect)
                    {
                        governmentArchitect.Grievances.Add((Initiator.ID, (" " + Loc.En("world_action_initiator.embezzled_funds_undermining_the_governance"))));
                    }
                }
                else if (Result == "MiD")
                {
                    LogEvent(Loc.En("world_action_initiator.attempted_to_embezzle_funds_from_but", ("initiator", Initiator.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -3;
                }
                else if (Result == "MaD")
                {
                    LogEvent(Loc.En("world_action_initiator.made_a_disastrous_attempt_to_embezzle", ("initiator", Initiator.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -5;
                }

                // Apply the reputation change based on the initiator type
                if (Initiator is Architect architectInitiator)
                {
                    architectInitiator.Reputation += reputationChange;
                }
                else if (Initiator is Group groupInitiator)
                {
                    groupInitiator.Reputation += reputationChange;
                }

                Initiator.PissOffEntityOrPlace(location, true);
            }


            else if (Action == "craftsmanship")
            {
                Location location = (Location)RelatedEntities[0];
                int reputationChange = 0;

                Material Metal = GameWorld.Metals[Game1.GameWorld.rnd.Next(GameWorld.Metals.Count / 2)];

                List<string> metalObjects = new List<string>
    {
        "shortsword", "knife", "longsword", "battle axe", "work axe", "greataxe", "rapier", "spear", "pike",
        "pickaxe", "mace", "war hammer", "shield", "whip", "scourge", "flail", "chain", "urn",
        "helmet", "forge", "jar", "bottle", "keg", "chest", "barrel", "bin",
        "door", "small chalice", "big chalice", "altar", "table", "chair"
    };

                List<string> bigObjectTypes = new List<string>
    {
        "urn", "forge", "keg", "chest", "barrel", "bin", "door", "altar", "table", "chair"
    };

                Architect creator = (Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader;

                Object craftedObject = new Object(
                    "",
                    metalObjects[Game1.GameWorld.rnd.Next(metalObjects.Count)],
                    new EntityList<Material>() { Metal },
                    creator
                );
                craftedObject.Name = Naming.Unique(GameWorld, Naming.Kind.Item, craftedObject, Game1.GameWorld.rnd);
                craftedObject.UpdateNames(true, null, false);
                craftedObject.AddProvenance(Loc.En("world_action_initiator.made_by_in_year", ("creator", creator.Name), ("location", location.Name), ("T", (int)Math.Round(GameWorld.Cycle / 290304000))));

                int decision = Game1.GameWorld.rnd.Next(1, 4);
                string initiatorName = Initiator.Name;

                // Try selling to another architect if decision is 1 and someone else is in the district
                EntityHashSet<Architect> potentialBuyers = location.Districts[0].DistrictArchitects
                    .Where(a => a != creator);

                if (decision == 1 && potentialBuyers.Count > 0)
                {
                    Architect buyer = Game1.GetRandomItem<Architect>(potentialBuyers);
                    int price = craftedObject.Value();

                    // something big
                    bool big = bigObjectTypes.Contains(craftedObject.Type);
                    var keepAt = big ? (buyer.HomeStructure ?? location.Prism) : null;
                    if (keepAt != null)
                    {
                        keepAt.HistoricalObjects.Add(craftedObject);
                    }
                    else
                    {
                        buyer.Inventory.Add(craftedObject);
                    }
                    // bought beyond their means: the rest is owed (Relations.cs remembers it)
                    if (buyer.Wealth < price)
                    {
                        int owed = price - Math.Max(0, buyer.Wealth);
                        buyer.Debts.Add((creator.ID, owed, (int)Math.Round(GameWorld.Cycle / 290304000), $"for {craftedObject.Name}"));
                    }
                    buyer.Wealth -= price;
                    creator.Wealth += price;
                    craftedObject.AddProvenance(Loc.En("world_action_initiator.sold_to_for", ("buyer", buyer.Name), ("price", price)));

                    LogEvent(Loc.En("world_action_initiator.created_the_legendary_in_they_sold", ("initiatorName", initiatorName), ("type", craftedObject.Type), ("craftedObject", craftedObject.Name), ("location", location.Name), ("buyer", buyer.Name), ("price", price)),
                        location.Region, new EntityList<Entity>() { Initiator, craftedObject, location, buyer });

                    reputationChange = 5;
                }
                else if ((decision == 2 || bigObjectTypes.Contains(craftedObject.Type)) && location.Prism != null)
                {
                    location.Prism.HistoricalObjects.Add(craftedObject);

                    LogEvent(Loc.En("world_action_initiator.created_the_legendary_in_it_was", ("initiatorName", initiatorName), ("type", craftedObject.Type), ("craftedObject", craftedObject.Name), ("location", location.Name), ("locationB", location.Name)),
                        location.Region, new EntityList<Entity>() { Initiator, craftedObject, location });

                    reputationChange = 5;
                }
                else
                {
                    if (bigObjectTypes.Contains(craftedObject.Type) && creator.HomeStructure != null)
                    {
                        creator.HomeStructure.HistoricalObjects.Add(craftedObject);
                    }
                    else
                    {
                        creator.Inventory.Add(craftedObject);
                    }

                    LogEvent(Loc.En("world_action_initiator.created_the_legendary_in_they_held", ("initiatorName", initiatorName), ("type", craftedObject.Type), ("craftedObject", craftedObject.Name), ("location", location.Name)),
                        location.Region, new EntityList<Entity>() { Initiator, craftedObject, location });

                    reputationChange = 5;
                }

                creator.Reputation += reputationChange;
            }

            else if (Action == "marriage")
            {
                Architect initiatorArchitect = (Architect)Initiator;
                Location location = (Location)RelatedEntities[0];

                bool CaresAboutMarriageRace = Game1.GameWorld.rnd.Next(15) != 1;

                if (initiatorArchitect.Spouse != null && initiatorArchitect.Spouse.IsAlive)
                {
                    goto MarriageDone;
                }
                foreach (Architect a in location.Districts[0].DistrictArchitects)
                {
                    if ((a.Spouse != null && a.Spouse.IsAlive) || a == initiatorArchitect || a.Sex == initiatorArchitect.Sex)
                    {
                        continue;
                    }
                    if (!a.IsAlive || a.Bound || a.Age < Architect.AdultAge || a.IsCalamity)
                    {
                        continue; // the living, free and grown only
                    }


                    bool isRelative =
                        a == initiatorArchitect.Mother ||
                        a == initiatorArchitect.Father ||
                        a == initiatorArchitect.PaternalGrandMother ||
                        a == initiatorArchitect.PaternalGrandFather ||
                        a == initiatorArchitect.MaternalGrandMother ||
                        a == initiatorArchitect.MaternalGrandFather ||
                        initiatorArchitect.Siblings.Contains(a);

                    if (isRelative)
                    {
                        continue;
                    }

                    bool similarCompasses = Math.Abs(a.MoralCompass - initiatorArchitect.MoralCompass) < 40 &&
                                            Math.Abs(a.StabilityCompass - initiatorArchitect.StabilityCompass) < 40;

                    int similarValuesCount = 0;
                    similarValuesCount += Math.Abs(a.PropertyValue - initiatorArchitect.PropertyValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.FamilyValue - initiatorArchitect.FamilyValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.PowerValue - initiatorArchitect.PowerValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.MoneyValue - initiatorArchitect.MoneyValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.KnowledgeValue - initiatorArchitect.KnowledgeValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.SpiritualityValue - initiatorArchitect.SpiritualityValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.ProwessValue - initiatorArchitect.ProwessValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.PatriotismValue - initiatorArchitect.PatriotismValue) < 4 ? 1 : 0;
                    similarValuesCount += Math.Abs(a.CourageValue - initiatorArchitect.CourageValue) < 4 ? 1 : 0;

                    bool raceConsideration = CaresAboutMarriageRace ? a.Race == initiatorArchitect.Race : true;

                    if (similarCompasses && similarValuesCount >= 3 && raceConsideration)
                    {
                        a.Spouse = initiatorArchitect;
                        initiatorArchitect.Spouse = a;

                        Structure shrine = location.AllStructures.FirstOrDefault(structure => structure.Type == "shrine");

                        if (shrine != null)
                        {
                            LogEvent(Loc.En("world_action_initiator.and_got_married_at_in", ("initiatorArchitect", initiatorArchitect.Name), ("a", a.Name), ("shrine", shrine.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { initiatorArchitect, a, shrine, location });
                        }
                        else
                        {
                            LogEvent(Loc.En("world_action_initiator.and_got_married_in", ("initiatorArchitect", initiatorArchitect.Name), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { initiatorArchitect, a, location });
                        }

                        if (initiatorArchitect.IsNaturalWriter)
                        {
                            foreach (Architect A in initiatorArchitect.Contacts)
                            {
                                if (Game1.GameWorld.rnd.Next(3) != 1)
                                {
                                    LocString Content = new List<string>()
            {
    Loc.En("world_action_initiator.dear_i_wanted_to_share_some", ("A", A.Name), ("a", a.Name), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name)),
    Loc.En("world_action_initiator.hello_i_m_thrilled_to_tell", ("A", A.Name), ("a", a.Name), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name)),
    Loc.En("world_action_initiator.dear_life_has_brought_me_to", ("A", A.Name), ("a", a.Name), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name))
}[Game1.GameWorld.rnd.Next(3)];


                                    Letter l = new Letter(initiatorArchitect, A, new TextStorage(Content, Color.LightBlue, new EntityList<Entity> { A, a, location }), false);
                                }
                            }
                        }

                        break;

                    }
                }
                MarriageDone:;
            }
            else if (Action == "razebuilding")
            {
                Structure targetStructure = RelatedEntities.OfType<Structure>().First();
                Location razedIn = targetStructure.Block.District.Location;

                if (targetStructure.Burned)
                {
                    LogEvent(Loc.En("world_action_initiator.came_to_raze_in_but_found", ("initiator", Initiator.Name), ("targetStructure", targetStructure.Name), ("razedIn", razedIn.Name)), razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure });
                }
                else if (Result == "MaV")
                {
                    // only a decisive success burns a building out
                    targetStructure.Burned = true;
                    targetStructure.BurnInterior();   // if its rooms exist right now; otherwise when the district next loads
                    LogEvent(Loc.En("world_action_initiator.burned_a_in_to_the_ground", ("initiator", Initiator.Name), ("targetStructure", targetStructure.Name), ("type", targetStructure.Type), ("razedIn", razedIn.Name)),
                        razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure, razedIn });
                }
                else if (Result == "MiV")
                {
                    LogEvent(Loc.En("world_action_initiator.set_a_in_ablaze_but_its", ("initiator", Initiator.Name), ("targetStructure", targetStructure.Name), ("type", targetStructure.Type), ("razedIn", razedIn.Name)), razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure, razedIn });
                }
                else if (Result == "MiD")
                {
                    LogEvent(Loc.En("world_action_initiator.set_fire_to_in_but_the", ("initiator", Initiator.Name), ("targetStructure", targetStructure.Name), ("razedIn", razedIn.Name)), razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure });
                }
                else
                {
                    LogEvent(Loc.En("world_action_initiator.failed_miserably_in_the_attempt_to_3", ("initiator", Initiator.Name), ("targetStructure", targetStructure.Name), ("razedIn", razedIn.Name)), razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure });
                }

                if (targetStructure.Owner != null)
                {
                    Initiator.PissOffEntityOrPlace(targetStructure.Owner, false);
                }

                Initiator.PissOffEntityOrPlace(razedIn, false);
            }
            else if (Action == "childbirth")
            {
                Architect initiatorArchitect = (Architect)Initiator;
                Location location = (Location)RelatedEntities[0];

                if (initiatorArchitect.Spouse != null && initiatorArchitect.Spouse.IsAlive && !initiatorArchitect.Spouse.Bound)
                {
                    initiatorArchitect.HadChildren = true;
                    initiatorArchitect.Spouse.HadChildren = true;
                    initiatorArchitect.BirthsHad++;
                    initiatorArchitect.Spouse.BirthsHad++;

                    // one child a birth; now and then twins, rarely triplets (it used to be up to 30 at once)
                    int roll = Game1.GameWorld.rnd.Next(200);
                    int Children = roll == 0 ? 3 : roll < 14 ? 2 : 1;
                    // about a third grow up to be someone history follows; the rest join the town's people
                    int ImportantChildren = 0;
                    for (int c = 0; c < Children; c++)
                    {
                        if (Game1.GameWorld.rnd.Next(3) == 0)
                        {
                            ImportantChildren++;
                        }
                    }

                    List<Architect> ImportantChildrenArchitects = new List<Architect>();
                    string SpecificChildName = null;

                    if (ImportantChildren > 0)
                    {
                        Race ChildRace = initiatorArchitect.Race == initiatorArchitect.Spouse.Race
                            ? initiatorArchitect.Race
                            : GameWorld.GetRace("archaix");

                        // Determine parents
                        Architect mother = initiatorArchitect.Sex == "female" ? initiatorArchitect : initiatorArchitect.Spouse;
                        Architect father = initiatorArchitect.Sex == "male" ? initiatorArchitect : initiatorArchitect.Spouse;

                        // Create children
                        for (int i = 0; i < ImportantChildren; i++)
                        {
                            Architect child = new Architect(
                                "",
                                Game1.Sexes[Game1.GameWorld.rnd.Next(2)],
                                initiatorArchitect.Race == initiatorArchitect.Spouse.Race ? initiatorArchitect.Race : GameWorld.GetRace("archaix"),
                                0,
                                "indolent",
                                new EntityList<Object>(),
                                initiatorArchitect.Location,
                                initiatorArchitect.District,
                                initiatorArchitect.Block,
                                "",
                                0,
                                true
                            );

                            child.Name = GameWorld.GenerateUniqueArchitectName(child);
                            initiatorArchitect.District.DistrictArchitects.Add(child);
                            ImportantChildrenArchitects.Add(child);

                            // Assign parents
                            child.Mother = mother;
                            child.Father = father;

                            // Assign grandparents (if known)
                            if (father.Father != null)
                            {
                                child.PaternalGrandFather = father.Father;
                            }
                            if (father.Mother != null)
                            {
                                child.PaternalGrandMother = father.Mother;
                            }
                            if (mother.Father != null)
                            {
                                child.MaternalGrandFather = mother.Father;
                            }
                            if (mother.Mother != null)
                            {
                                child.MaternalGrandMother = mother.Mother;
                            }
                        }

                        // Assign siblings
                        foreach (var child in ImportantChildrenArchitects)
                        {
                            child.Siblings = new EntityList<Architect>(ImportantChildrenArchitects.Where(c => c != child));
                        }


                        // Pick one child for the letter
                        SpecificChildName = ImportantChildrenArchitects[Game1.GameWorld.rnd.Next(ImportantChildrenArchitects.Count)].Name;

                        initiatorArchitect.District.UnplacedPopulation += (Children - ImportantChildren);

                        string born = Children == 1 ? Loc.En("world_action_initiator.a_child") : Children == 2 ? "twins" : "triplets";
                        string rest = Children > ImportantChildren ? (Children - ImportantChildren == 1 ? (" " + Loc.En("world_action_initiator.and_one_more")) : (" " + Loc.En("world_action_initiator.and_more", ("importantChildren", Children - ImportantChildren)))) : "";
                        LogEvent(
                            Loc.En("world_action_initiator.and_had", ("initiatorArchitect", initiatorArchitect.Name), ("spouse", initiatorArchitect.Spouse.Name), ("born", born), ("formatAndList", Game1.FormatAndList(ImportantChildrenArchitects.Select(c => c.Name).ToList())), ("T", (Children > 1 ? rest : ""))),
                            initiatorArchitect.Location.Region,
                            new EntityList<Entity>().Union(new List<Entity> { initiatorArchitect, initiatorArchitect.Spouse }).Union(ImportantChildrenArchitects)
                        );

                    }
                    else
                    {
                        location.Districts[Game1.GameWorld.rnd.Next(location.Districts.Count())].UnplacedPopulation += Children;

                        LogEvent(Loc.En("world_action_initiator.and_had_2", ("initiatorArchitect", initiatorArchitect.Name), ("spouse", initiatorArchitect.Spouse.Name), ("T", (Children == 1 ? Loc.En("world_action_initiator.a_child") : Children == 2 ? "twins" : "triplets"))),
                                 initiatorArchitect.Location.Region,
                                 new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Spouse });
                    }

                    // Write letters if the initiator is a natural writer
                    if (initiatorArchitect.IsNaturalWriter && initiatorArchitect.Contacts.Count > 0)
                    {
                        foreach (Architect A in initiatorArchitect.Contacts)
                        {
                            if (Game1.GameWorld.rnd.Next(3) != 1)
                            {
                                LocString Content;

                                if (SpecificChildName != null)
                                {
                                    // Letter with a specific child's name
                                    Content = new List<string>()
                        {
                            Loc.En("world_action_initiator.dear_i_wanted_to_share_some_2", ("A", A.Name), ("spouse", initiatorArchitect.Spouse.Name), ("specificChildName", SpecificChildName), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name)),
                            Loc.En("world_action_initiator.hello_i_am_overjoyed_to_tell", ("A", A.Name), ("spouse", initiatorArchitect.Spouse.Name), ("specificChildName", SpecificChildName), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name)),
                            Loc.En("world_action_initiator.dear_exciting_news_and_i_recently", ("A", A.Name), ("spouse", initiatorArchitect.Spouse.Name), ("specificChildName", SpecificChildName), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name))
                        }[Game1.GameWorld.rnd.Next(3)];
                                }
                                else
                                {
                                    // General letter without mentioning a specific child
                                    Content = new List<string>()
                        {
                            Loc.En("world_action_initiator.dear_i_wanted_to_share_some_3", ("A", A.Name), ("spouse", initiatorArchitect.Spouse.Name), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name)),
                            Loc.En("world_action_initiator.hello_i_m_thrilled_to_share", ("A", A.Name), ("spouse", initiatorArchitect.Spouse.Name), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name)),
                            Loc.En("world_action_initiator.dear_life_has_taken_an_exciting", ("A", A.Name), ("spouse", initiatorArchitect.Spouse.Name), ("location", location.Name), ("initiatorArchitect", initiatorArchitect.Name))
                        }[Game1.GameWorld.rnd.Next(3)];
                                }

                                Letter l = new Letter(initiatorArchitect, A, new TextStorage(Content, Color.LightBlue, new EntityList<Entity> { A, location }), false);
                            }
                        }
                    }
                }
            }

            Count(Action + " " + Result + (Initiator is Architect ia && ia.IsCalamity ? (" " + Loc.En("world_action_initiator.calamity")) : Initiator is Group ? (" " + Loc.En("world_action_initiator.group")) : (" " + Loc.En("world_action_initiator.person"))));

            if (Fight != null && Action != "genericattack") // a general assault's casualties come from its parts
            {
                ApplyCasualties(Fight, Initiator, LogEvent);
            }

            return FinalEffectiveness;
        }


        public static int GetEntityEffectiveness(string type, Entity initiator, bool AccountForFactionArrival, Location location)
        {
            int effectiveness = 0;

            EntityList<Architect> architects = new EntityList<Architect>();

            if (initiator is Group g)
            {
                architects.AddRange(g.Architects);
            }
            else if (initiator is Architect a)
            {
                architects.Add(a);
            }
            else
            {
                return 0;
            }

            if(AccountForFactionArrival)
            {
                architects.RemoveWhere(a => a.Location != location || a.Bound || a.IsAlive == false);
            }

            if (architects.Count == 0)
            {
                return 0;
            }

            foreach (Architect a in architects)
            {
                if(a.Bound || a.IsAlive == false)
                {

                }
                else
                {
                    int statPoints = 0;
                    int equipmentPoints = 0;


                    // Calculate Stat Points
                    if (type == "stealth")
                    {
                        statPoints = (int)((a.Dexterity + a.Charisma + a.Creativity) * 4.0 / 3.0);
                    }
                    else if (type == "direct")
                    {
                        statPoints = a.Strength + a.Agility + a.Focus + a.Endurance;
                    }


                    if (type != "stealth")
                    {
                        foreach (Object o in a.Clothing)
                        {
                            // No points for armor in stealth missions

                            equipmentPoints += o.Materials[0].Toughness / 5;
                        }
                    }


                    // Calculate Equipment Points for Weapons
                    List<Object> weapons = new List<Object>();

                    if (a.MainHeldObject != null && a.MainHeldObject.IsWeapon)
                    {
                        weapons.Add(a.MainHeldObject);
                    }
                    if (a.OffHeldObject != null && a.OffHeldObject.IsWeapon)
                    {
                        weapons.Add(a.OffHeldObject);
                    }
                    if (a.Inventory != null)
                    {
                        weapons.AddRange(a.Inventory.Where(o => o.IsWeapon));
                    }

                    // Sort weapons by Toughness descending for the division calculation
                    weapons = weapons.OrderByDescending(o => o.Materials[0].Toughness).ToList();

                    for (int i = 0; i < weapons.Count; i++)
                    {
                        int weaponToughness = weapons[i].Materials[0].Toughness;
                        int dividedToughness = weaponToughness / (i + 1); // i + 1 ensures no division by zero

                        if (type == "stealth")
                        {
                            dividedToughness *= 2; // Double points for stealth missions
                        }

                        equipmentPoints += dividedToughness;
                    }

                    // Combine Stat Points and Equipment Points to calculate effectiveness
                    effectiveness += (statPoints + equipmentPoints);
                }
            }

            return effectiveness;
        }
    }
}
