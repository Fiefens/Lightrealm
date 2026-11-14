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



        /// <summary>The most recent roll: action, effectiveness (incl. the 0-100 random), difficulty. For diagnostics.</summary>
        public static (string Action, int Effectiveness, int Difficulty) LastRoll;

        /// <summary>Debug tally of every roll this session: "action result" -> count, plus "action by-calamity" etc.</summary>
        public static readonly Dictionary<string, int> Tally = new Dictionary<string, int>();
        static void Count(string k) => Tally[k] = (Tally.TryGetValue(k, out var v) ? v : 0) + 1;

        /// <summary>The most recent contested roll in full (forces, result, casualties), or null for an uncontested action.</summary>
        public static Contest LastContest;

        /// <summary>Who joined on the most recent recruitment (null if nobody did).</summary>
        public static Architect LastRecruit;

        /// <summary>Debug: LIGHTREALM_LEGACYROLLS=1 decides every action with the old flat roll, for comparing world generation.</summary>
        public static readonly bool LegacyRolls = Environment.GetEnvironmentVariable("LIGHTREALM_LEGACYROLLS") == "1";

        /// <summary>Actions decided by strength against strength (see <see cref="Power"/>).</summary>
        public static readonly HashSet<string> ContestedActions = new HashSet<string>
        {
            "takeover", "genericattack", "razebuilding", "killassorted", "kidnapassorted", "harvest",
            "killtarget", "kidnaptarget", "free",
            "theft", "artifacttheft", "embezzlement", "corrupt", "diplomance", "spreaddisease", "incite",
        };

        /// <summary>One contested action: who brought what, what met them, how it went, and who it cost.</summary>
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

        /// <summary>Where an action happens and on whom, whatever order the caller listed them in.</summary>
        public static (Location L, District D, Architect T) Scene(EntityList<Entity> ents)
        {
            Location l = ents.OfType<Location>().FirstOrDefault();
            District d = ents.OfType<District>().FirstOrDefault();
            Structure s = ents.OfType<Structure>().FirstOrDefault();
            Architect t = ents.OfType<Architect>().FirstOrDefault();
            if (d == null && s != null) d = s.Block?.District;
            if (l == null) l = d?.Location ?? t?.Location;
            if (d == null && t != null && t.Location == l) d = t.District;
            return (l, d, t);
        }

        /// <summary>
        /// Measures both sides of a contested action without rolling. "choose" actions (assassination, abduction,
        /// rescue) are attempted whichever way, open force or stealth, gives the better chance.
        /// </summary>
        public static Contest MeasureContest(string action, Entity initiator, EntityList<Entity> ents, bool presentOnly, ICollection<Architect> notToTarget)
        {
            var (l, d, t) = Scene(ents);
            // A world group whose members are still on their way is assumed to arrive in force (the old roll gave
            // them a chance regardless); only the player's squads must actually be there.
            if (presentOnly && !Game1.GameWorld.IsPlayerSquad(initiator as Group) && Power.Members(initiator, l, true).Count == 0)
                presentOnly = false;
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
                    // Without a government nobody organises the defence, but the townsfolk still won't simply hand it over.
                    if (l != null && l.Government == null) c.Defense.Strength *= 0.5;
                    break;
                case "genericattack":
                case "killassorted":
                case "harvest":
                    Direct("raid");
                    break;
                // Arson and snatching people can be done by night as well as by force; so can murder and rescue.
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
                        { c.Mode = "stealth"; c.Attack = sn; c.Defense = snDef; }
                        else
                        { c.Mode = "direct"; c.Attack = dir; c.Defense = dirDef; }
                        break;
                    }
                default:   // theft, embezzlement, artifact theft, corruption, diplomancy, disease, incitement
                    Sneak();
                    break;
            }
            return c;
        }

        /// <summary>The chance (0-1) an initiator would succeed at an action right now, for the UI.</summary>
        public static double EstimateChance(string action, Entity initiator, EntityList<Entity> ents, bool presentOnly, ICollection<Architect> notToTarget)
        {
            if (!ContestedActions.Contains(action)) return 1;
            var c = MeasureContest(action, initiator, ents, presentOnly, notToTarget);
            if (c.Attack.Strength <= 0) return 0;
            return c.WinChance;
        }

        /// <summary>Holds someone captive where they were caught, so they can be found and freed later.</summary>
        public static void TakeCaptive(Architect a, Location l, District d, Entity captor)
        {
            if (a == null || l == null || !a.IsAlive) return;
            d ??= l.Districts.FirstOrDefault();
            if (d == null) return;
            if (a.District != null && a.District != d) { a.District.DistrictArchitects.Remove(a); }
            if (!d.DistrictArchitects.Contains(a)) d.DistrictArchitects.Add(a);
            a.Location = l;
            a.District = d;
            a.Bound = true;
            a.Master = captor as Architect ?? (captor as Group)?.Leader;
            a.NextMigrationLocation = null;
            a.MigrationReason = "I am being held captive in " + l.Name + ".";
        }

        /// <summary>
        /// Bloodshed after a contested action. In an open fight both sides take losses, heavier for the loser and
        /// for whoever was outmatched; armour saves lives. A botched stealth job gets operatives caught or killed.
        /// Calamities and colossi always escape with their lives. Reported as one event.
        /// </summary>
        static void ApplyCasualties(Contest c, Entity initiator, Action<string, Region, EntityList<Entity>> log)
        {
            if (c?.Location == null || c.Result == null) return;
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
                if (!a.IsAlive || a.Bound || a.IsCalamity || a.IsColossal) continue;
                double armor = direct ? Power.ArmorFactor(a) : 1;
                double roll = rnd.NextDouble();
                if (roll < pd / armor) { a.IsAlive = false; c.AttackersLost.Add(a); }
                else if (roll < (pd / armor) + pc) { TakeCaptive(a, c.Location, c.District, captor); c.AttackersCaptured.Add(a); }
            }
            if (direct && initiator is Division dv && dv.OtherSoldiers > 0)
            {
                c.SoldiersLost = Math.Min(dv.OtherSoldiers, (int)Math.Round(dv.OtherSoldiers * dieDirect[ri] * (0.5 + intensity)));
                dv.OtherSoldiers -= c.SoldiersLost;
            }

            // Defenders' losses: only where the action doesn't already count its own dead (a massacre, a harvest
            // and a mass abduction report their victims themselves; counting a fight on top doubled the toll).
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
                    if (toKill <= 0) break;
                    int k = Math.Min(toKill, dd.UnplacedPopulation);
                    dd.UnplacedPopulation -= k;
                    toKill -= k;
                    c.MilitiaLost += k;
                }
                Architect killer = initiator as Architect ?? (initiator as Group)?.Leader;
                foreach (var a in c.Defense.Named)
                {
                    if (c.DefendersLost.Count >= namedCap) break;
                    if (!a.IsAlive || a.Bound || a.IsCalamity || a == c.Target) continue;
                    if (rnd.NextDouble() < namedDie[ri] * push / Power.ArmorFactor(a))
                    {
                        a.IsAlive = false;
                        c.DefendersLost.Add(a);
                        killer?.KilledPeopleWhoActuallyMatter.Add(a);
                    }
                }
            }

            if (c.AttackersLost.Count + c.AttackersCaptured.Count + c.DefendersLost.Count + c.MilitiaLost + c.SoldiersLost == 0) return;

            var parts = new List<string>();
            if (c.AttackersLost.Count > 0) parts.Add($"{initiator.Name} lost {Game1.FormatAndList(c.AttackersLost.Select(a => a.Name).ToList())}");
            if (c.SoldiersLost > 0) parts.Add($"{c.SoldiersLost} of {initiator.Name}'s soldiers fell");
            if (c.AttackersCaptured.Count > 0) parts.Add($"{Game1.FormatAndList(c.AttackersCaptured.Select(a => a.Name).ToList())} {(c.AttackersCaptured.Count == 1 ? "was" : "were")} taken captive in {c.Location.Name}");
            var defLoss = new List<string>();
            if (c.DefendersLost.Count > 0) defLoss.Add(Game1.FormatAndList(c.DefendersLost.Select(a => a.Name).ToList()));
            if (c.MilitiaLost > 0) defLoss.Add($"{c.MilitiaLost} of its people");
            if (defLoss.Count > 0) parts.Add($"{c.Location.Name} lost {string.Join(" and ", defLoss)}");

            var ents = new EntityList<Entity> { initiator, c.Location };
            foreach (var a in c.AttackersLost.Concat(c.AttackersCaptured).Concat(c.DefendersLost)) ents.Add(a);
            log((c.Mode == "direct" ? "In the fighting at " : "After the attempt at ") + c.Location.Name + ", " + string.Join("; ", parts) + ".", c.Location.Region, ents);
        }

        public static int InitiateAction(World GameWorld, string Action, Entity Initiator, EntityList<Entity> RelatedEntities, bool AccountForFactionArrival)
        {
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
                // Contested actions: the acting side's strength against what the place (or person) can muster,
                // decided by the ratio of the two (see Power). Only people actually involved count.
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
                // Uncontested or special actions (adventures, hunts, ruptures, simple deeds) keep the old roll.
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
                        FinalEffectiveness += 50;
                }

                Difficulty = ActionDifficulty[Action];

                if (RelatedEntities[0] is Location locatione
                    && locatione.Districts.SelectMany(d => d.DistrictArchitects).All(a => ArchitectsNotToTarget.Contains(a) || a.IsAlive == false || a.Bound))
                {
                    Difficulty = -50;   // everyone there is on your side or dead
                }

                if (RelatedEntities.Any(e => e != null && e.Expertise))
                    Difficulty += 25;

                // The old flat defence of a location (kept as it was for these actions).
                if (RelatedEntities[0] is Location loc && Difficulty != 0)
                {
                    int Strength = loc.Districts.Sum(d => d.UnplacedPopulation) / 5;
                    foreach (District d in loc.Districts)
                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (!a.IsAlive || a.Bound) continue;
                            if (a.Expertise) Strength += 50;
                            Strength += a.Level / 2;
                            if (a.MainHeldObject != null && a.MainHeldObject.IsWeapon) Strength += a.MainHeldObject.Materials[0].Toughness >= 8 ? 2 : 1;
                            if (a.OffHeldObject != null && a.OffHeldObject.IsWeapon) Strength += a.OffHeldObject.Materials[0].Toughness >= 8 ? 2 : 1;
                        }
                    Difficulty += Strength + loc.GuardiansInNetwork * 5;
                    Difficulty += loc.Type switch { "stronghold" => 40, "monument" => 30, "sanctum" => 40, "fortress" => 20, "commune" => 10, _ => 0 };
                }

                int Difference = FinalEffectiveness - Difficulty;
                LastRoll = (Action, FinalEffectiveness, Difficulty);
                LastContest = null;

                if (Difference > 40) Result = "MaV";
                else if (Difference > 0) Result = "MiV";
                else if (Difference > -40) Result = "MiD";
                else Result = "MaD";
            }


            void LogEvent(string data, Region r, EntityList<Entity> e)
            {
                string eventText = $"{Date} {data}";
                if (Initiator is Architect a && GameWorld.Calamity.Contains(a) && a.Level <= 4)
                {
                    GameWorld.HistoricalEvents.Add(new Event(eventText, r, e));
                }
                else
                {
                    GameWorld.HistoricalEvents.Add(new Event(eventText, r, e));
                }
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
                        LogEvent(Initiator.Name + " easily spread the " + ((Architect)Initiator).BlightManipulated.Name + " to " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }
                    else if (Result == "MiV")
                    {
                        LogEvent(Initiator.Name + " successfully spread the " + ((Architect)Initiator).BlightManipulated.Name + " to " + location.Name + " with some effort.", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }
                    else if (Result == "MiD")
                    {
                        LogEvent(Initiator.Name + " encountered difficulty but managed to spread the " + ((Architect)Initiator).BlightManipulated.Name + " to " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                    }
                    else // Result == "MaD"
                    {
                        LogEvent(Initiator.Name + " faced great hardship and struggled to spread the " + ((Architect)Initiator).BlightManipulated.Name + " effectively in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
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
                        LogEvent(Initiator.Name + " fully established a terrible presence of " + ((Architect)Initiator).BlightManipulated.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, ((Architect)Initiator).BlightManipulated, location });
                        Initiator.Reputation -= 25;
                    }
                }

                int GrievanceChance = 3;

                foreach (Architect a in district.DistrictArchitects)
                {
                    if (Game1.GameWorld.rnd.Next(GrievanceChance) == 1 && a != Initiator)
                    {
                        a.Grievances.Add((Initiator.ID, " plagued your town, " + a.Location.Name + "."));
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

                foreach(Architect a in district.DistrictArchitects)
                {
                    if(a.IsCalamity == false && a.Group == null && a.IsAlive && a.Bound == false && !ArchitectsNotToTarget.Contains(a) && a != Initiator)
                    {
                        Recruit = a;
                        break;
                    }
                }

                // Not everyone wants to sign on: a charismatic leader helps, a bad name in town hurts.
                Architect recruiter = Initiator as Architect ?? (Initiator as Group)?.Leader;
                double willing = recruiter != null ? 0.35 + 0.07 * Math.Min(recruiter.Charisma, 8) : 0.6;
                var playerAssoc = Game1.GameWorld.GamePlayerAssociation;
                bool hated = location.Enemies.Contains(Initiator)
                    || (location.Government != null && location.Government.Enemies.Contains(Initiator))
                    || (playerAssoc != null && Initiator is Party rp && playerAssoc.Parties.Contains(rp)
                        && (location.Enemies.Contains(playerAssoc) || (location.Government != null && location.Government.Enemies.Contains(playerAssoc))));
                if (hated) willing -= 0.35;

                if (Recruit != null && Game1.GameWorld.rnd.NextDouble() > willing)
                {
                    LogEvent(Initiator.Name + " made an offer to " + Recruit.Name + " in " + location.Name + ", but " + Recruit.Pronoun + " turned it down" + (hated ? ", wanting nothing to do with them." : "."), location.Region, new EntityList<Entity>() { Initiator, Recruit, location });
                }
                else if(Recruit != null)
                {
                    LastRecruit = Recruit;
                    LogEvent(Initiator.Name + " interviewed several, and found a perfect recruit named " + Recruit.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, Recruit, location });

                    if (Initiator is Group g)
                    {
                        if (!g.Architects.Contains(Recruit)) g.Architects.Add(Recruit);

                        if(Game1.GameWorld.GamePlayerAssociation.Parties.Contains(g))
                        {
                            Game1.GameWorld.GamePlayerAssociation.Associates.Add(Recruit);
                        }
                    }
                }
                else
                {
                    LogEvent(Initiator.Name + " interviewed several, but could not find a worthwhile candidate for recruitment in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
                }
            }
            else if (Action == "free")
            {
                // Callers list the captive in different places; take the bound person wherever they are.
                Architect targetArchitect = RelatedEntities.OfType<Architect>().FirstOrDefault(a => a.Bound) ?? RelatedEntities.OfType<Architect>().FirstOrDefault();
                Location heldAt = targetArchitect?.Location ?? RelatedEntities.OfType<Location>().FirstOrDefault();

                if (targetArchitect != null && targetArchitect.Bound && targetArchitect.IsAlive && heldAt != null)
                {
                    var rescuers = Game1.GameWorld.GamePlayerAssociation;
                    bool ourOwn = rescuers != null && Initiator is Party rescuer && rescuers.Parties.Contains(rescuer) && rescuers.Associates.Contains(targetArchitect);

                    if (Result == "MaV" || Result == "MiV")
                    {
                        targetArchitect.Bound = false;
                        targetArchitect.Master = null;

                        if (Result == "MaV")
                            LogEvent($"{Initiator.Name} heroically freed {targetArchitect.Name} in {heldAt.Name}.", heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        else
                            LogEvent($"{Initiator.Name} managed to free {targetArchitect.Name} in {heldAt.Name} after a struggle.", heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });

                        Initiator.PissOffEntityOrPlace(heldAt, false);

                        if (ourOwn)
                        {
                            // An associate freed by their own squad simply rejoins it.
                            var squad = (Party)Initiator;
                            if (!squad.Architects.Contains(targetArchitect)) squad.Architects.Add(targetArchitect);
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
                                LogEvent($"{targetArchitect.Name} set off home to {targetArchitect.NextMigrationLocation.Name}", heldAt.Region, new EntityList<Entity>() { targetArchitect, targetArchitect.NextMigrationLocation });
                                targetArchitect.MigrationReason = "I have escaped bondage and I am fleeing to " + targetArchitect.NextMigrationLocation.Name + ".";
                            }
                        }
                    }
                    else if (Result == "MiD")
                    {
                        LogEvent($"{Initiator.Name} attempted to free {targetArchitect.Name} in {heldAt.Name} but did not succeed and had to retreat.", heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        Initiator.PissOffEntityOrPlace(heldAt, false);
                    }
                    else
                    {
                        LogEvent($"{Initiator.Name} completely failed in an attempt to free {targetArchitect.Name} in {heldAt.Name}.", heldAt.Region, new EntityList<Entity>() { Initiator, targetArchitect, heldAt });
                        Initiator.PissOffEntityOrPlace(heldAt, false);
                    }
                }
            }

            else if (Action == "genericattack")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];

                // Define possible sub-actions
                List<string> subActions = new List<string> { "razebuilding", "killassorted", "kidnapassorted", "theft" };
                List<string> executedActions = new List<string>();

                // Randomly decide how many actions to perform (1 to 3)
                int actionsToPerform = Game1.GameWorld.rnd.Next(1, 4);

                // Prepare the text for the hiring civilization if applicable
                string hiredByText = Initiator.HahaCivHiredMe != null ? $", backed by {Initiator.HahaCivHiredMe.Name}" : "";

                // Log the initial attack event
                LogEvent($"{Initiator.Name}{hiredByText} began an assault on a declared enemy base, {location.Name}.", location.Region, new EntityList<Entity>() { Initiator, location });

                for (int i = 0; i < actionsToPerform; i++)
                {
                    string selectedAction = subActions[Game1.GameWorld.rnd.Next(subActions.Count)];
                    executedActions.Add(selectedAction);

                    // Call the corresponding action logic
                    switch (selectedAction)
                    {
                        case "razebuilding":
                            // Call the razebuilding logic here
                            // For simplicity, assume the first structure in the district is targeted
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
                    LogEvent($"{Initiator.Name} and {Initiator.HahaCivHiredMe.Name}'s attack managed to initiate {actionResult} of its planned goals.", location.Region, new EntityList<Entity>() { Initiator, location, Initiator.HahaCivHiredMe });
                }
                else
                {
                    LogEvent($"{Initiator.Name}'s attack managed to initiate {actionResult} of its planned goals.", location.Region, new EntityList<Entity>() { Initiator, location });
                }
            }
            else if (Action == "takeover")
            {
                Location location = (Location)RelatedEntities[0];
                District district = (District)RelatedEntities[1];
                Architect taker = Initiator is Architect ? (Architect)Initiator : ((Group)Initiator).Leader;

                // The player's association never seizes a settlement it already rules (that used to kill its own leaders).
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
                        LogEvent(Initiator.Name + " has taken control of " + location.Name + ", as there was no governing body to organise any opposition.", location.Region, new EntityList<Entity>() { Initiator, location });

                        taker?.TakenLocations.Add(location);
                        location.Government = Initiator;

                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != Initiator)
                            {
                                a.Grievances.Add((Initiator.ID, " unjustly took control of your town, " + location.Name + "."));
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }
                    }
                    else
                    {
                        LogEvent(Initiator.Name + " tried to take control of " + location.Name + ", but its people, leaderless as they were, drove them off.", location.Region, new EntityList<Entity>() { Initiator, location });
                        Initiator.PissOffEntityOrPlace(location, false);
                    }
                }
                else if (Result == "MaV" || Result == "MiV")
                {
                    Entity oldGovernment = location.Government;
                    if (Result == "MaV")
                        LogEvent(Initiator.Name + " overwhelmed the defenders of " + location.Name + " and took control from " + oldGovernment.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location, oldGovernment });
                    else
                        LogEvent(Initiator.Name + " took control of " + location.Name + " from " + oldGovernment.Name + " after a hard fight.", location.Region, new EntityList<Entity>() { Initiator, location, oldGovernment });

                    var rulers = oldGovernment is Architect ruler ? new List<Architect> { ruler } : oldGovernment is Group rg ? rg.Architects.ToList() : new List<Architect>();
                    var away = new List<string>();
                    foreach (Architect a in rulers)
                    {
                        if (a == null || !a.IsAlive) continue;
                        if (a.IsCalamity)
                        {
                            // A calamity is not cut down in a skirmish: if it was home, it is driven out.
                            if (a.Location == location || a.HomeLocation == location)
                                LogEvent(a.Name + " was driven out of " + location.Name + ", but escaped with " + a.PossessivePronoun + " life.", location.Region, new EntityList<Entity>() { Initiator, a, location });
                            else
                                away.Add(a.Name);
                        }
                        else if (a.Location != location || a.Bound || ArchitectsNotToTarget.Contains(a))
                        {
                            away.Add(a.Name);
                        }
                        else
                        {
                            a.IsAlive = false;
                            LogEvent(Initiator.Name + " killed " + a.Name + " as they were part of " + oldGovernment.Name + ".", location.Region, new EntityList<Entity>() { Initiator, a, oldGovernment });
                            taker?.KilledPeopleWhoActuallyMatter.Add(a);
                        }
                    }
                    if (away.Count > 0)
                        LogEvent(Game1.FormatAndList(away) + (away.Count == 1 ? " was" : " were") + " away from " + location.Name + " and unharmed.", location.Region, new EntityList<Entity>() { Initiator, location, oldGovernment });

                    foreach (Architect a in Game1.GameWorld.AllHistoricalArchitects)
                    {
                        if (a != Initiator && a.HomeLocation == location && Game1.GameWorld.rnd.Next(2) == 0)
                        {
                            a.Grievances.Add((Initiator.ID, " unjustly took control of your town, " + location.Name + "."));
                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                        }
                    }

                    taker?.TakenLocations.Add(location);
                    location.Government = Initiator;
                }
                else if (Result == "MiD")
                {
                    LogEvent(Initiator.Name + " attempted to take control of " + location.Name + " but faced strong resistance from " + location.Government.Name + " and ultimately failed.", location.Region, new EntityList<Entity>() { Initiator, location, location.Government });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
                else // Result == "MaD"
                {
                    LogEvent(Initiator.Name + " suffered a humiliating defeat while trying to take control of " + location.Name + " from " + location.Government.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location, location.Government });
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
                    LogEvent(Initiator.Name + " orchestrated a highly effective massacre in " + location.Name + ", leaving a trail of devastation.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiV")
                {
                    peopleKilled = Game1.GameWorld.rnd.Next(2, 5);
                    LogEvent(Initiator.Name + " managed to kill several people in " + location.Name + ", but the impact was less significant.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiD")
                {
                    peopleKilled = Game1.GameWorld.rnd.Next(1, 3); // Minor Defeat: Kill 1 to 2 people
                    LogEvent(Initiator.Name + " attempted to kill in " + location.Name + ", but the effort was largely thwarted.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
                else if (Result == "MaD")
                {
                    peopleKilled = 0; // Major Defeat: No one killed
                    LogEvent(Initiator.Name + " faced great hardship while trying to kill in " + location.Name + ", failing entirely.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }

                if (district.UnplacedPopulation > 0 && peopleKilled > 0)
                {
                    int InitialPop = district.UnplacedPopulation;
                    district.UnplacedPopulation = Math.Max(0, district.UnplacedPopulation - peopleKilled);
                    int killed = InitialPop - district.UnplacedPopulation;

                    LogEvent(Initiator.Name + " killed " + killed.ToString() + " people in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });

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
                            a.Grievances.Add((Initiator.ID, $" was responsible for a massacre that took place in {location.Name}."));
                            location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                        }
                    }
                }


                EntityList<Architect> shuffledArchitects = district.DistrictArchitects.Where(a => !(ArchitectsNotToTarget.Contains(a))).ToEntityList();
                if (shuffledArchitects.Count > 0 && (Result == "MaV" || Result == "MiV"))
                {
                    double assassinationChance = Result == "MaV" ? 0.20 : 0.10;
                    Game1.Shuffle(shuffledArchitects);


                    foreach (Architect target in shuffledArchitects)
                    {
                        if (GameWorld.Calamity.Contains(target) || !target.IsAlive)
                            continue;

                        if (Game1.GameWorld.rnd.NextDouble() <= assassinationChance)
                        {
                            district.ArchitectsToRemove.Add(target);
                            LogEvent(Initiator.Name + " assassinated " + target.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, target, location });

                            foreach (Architect a in district.DistrictArchitects)
                            {
                                if (a != target && Game1.GameWorld.rnd.Next(4) == 1)
                                {
                                    a.Grievances.Add((Initiator.ID, " murdered a friend of yours, " + target.Name + "."));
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
                    architectsKidnapped = Game1.GameWorld.rnd.Next(1, 3); // Major Victory: Kidnap 1 to 2 architects (was 2-3: it gutted the people who found new towns)
                    LogEvent(Initiator.Name + " executed a highly effective kidnapping operation in " + location.Name + ", causing significant unrest.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiV")
                {
                    peopleKidnapped = Game1.GameWorld.rnd.Next(1, 3); // Minor Victory: Kidnap 1 to 2 people
                    architectsKidnapped = Game1.GameWorld.rnd.Next(0, 2); // Minor Victory: Kidnap 0 or 1 architect
                    LogEvent(Initiator.Name + " successfully kidnapped some people in " + location.Name + ", though the impact was moderate.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiD")
                {
                    peopleKidnapped = Game1.GameWorld.rnd.Next(0, 2); // Minor Defeat: Kidnap 0 to 1 person
                    architectsKidnapped = 0; // Minor Defeat: No architects kidnapped
                    LogEvent(Initiator.Name + " attempted a kidnapping in " + location.Name + ", but the operation was mostly foiled.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }
                else if (Result == "MaD")
                {
                    peopleKidnapped = 0; // Major Defeat: No one kidnapped
                    architectsKidnapped = 0; // Major Defeat: No architects kidnapped
                    LogEvent(Initiator.Name + " faced significant resistance while attempting to kidnap in " + location.Name + ", failing entirely.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, false);
                }

                // Apply the calculated effects based on the Result
                if (district.UnplacedPopulation > 0 && peopleKidnapped > 0)
                {
                    int InitialPop = district.UnplacedPopulation;
                    district.UnplacedPopulation = Math.Max(0, district.UnplacedPopulation - peopleKidnapped);
                    LogEvent(Initiator.Name + " kidnapped " + (InitialPop - district.UnplacedPopulation).ToString() + " person(s) in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });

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

                EntityList<Architect> shuffledArchitects = district.DistrictArchitects.Where(a => !(ArchitectsNotToTarget.Contains(a))).ToEntityList();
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
                        affectedArchitect.MigrationReason = "If I tell you, they'll kill me.";

                        LogEvent(Initiator.Name + " captured " + affectedArchitect.Name + " in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, affectedArchitect, location });

                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader)
                            .KidnappedPeopleWhoActuallyMatter.Add(affectedArchitect);

                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != affectedArchitect)
                            {
                                a.Grievances.Add((Initiator.ID, " captured " + affectedArchitect.Name + ", a valued member of your community"));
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
                        LogEvent(Initiator.Name + " flawlessly executed the capturing of " + targetArchitect.Name + " in " + location.Name + ", leaving no trace behind.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiV")
                    {
                        LogEvent(Initiator.Name + " successfully captured " + targetArchitect.Name + " in " + location.Name + ", though there were some complications.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiD")
                    {
                        LogEvent(Initiator.Name + " attempted to capture " + targetArchitect.Name + " in " + location.Name + ", but faced resistance and ultimately failed.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        LogEvent(Initiator.Name + " failed miserably in the attempt to capture " + targetArchitect.Name + " in " + location.Name + ". The operation was a disaster.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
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
                                a.Grievances.Add((Initiator.ID, " captured " + targetArchitect.Name + ", a friend of yours"));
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
                        LogEvent(Initiator.Name + " expertly corrupted " + targetArchitect.Name + "'s values in " + location.Name + ", deeply influencing them towards evil.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiV")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(15, 30); // Minor Victory: Moderate influence
                        LogEvent(Initiator.Name + " successfully influenced " + targetArchitect.Name + "'s values towards evil in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(5, 15); // Minor Defeat: Slight influence
                        LogEvent(Initiator.Name + " attempted to influence " + targetArchitect.Name + " towards evil in " + location.Name + ", but only managed to make a slight impact.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(0, 5); // Major Defeat: Almost no influence
                        LogEvent(Initiator.Name + " failed to corrupt " + targetArchitect.Name + "'s values in " + location.Name + ". The attempt was almost entirely ineffective.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }

                    targetArchitect.MoralCompass -= moralChange;

                    foreach (Architect a in district.DistrictArchitects)
                    {
                        if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                        {
                            a.Grievances.Add((Initiator.ID, " began to sway your friend " + targetArchitect.Name + " towards evil"));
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
                        LogEvent(Initiator.Name + " deeply corrupted " + targetArchitect.Name + "'s moral and stability values in " + location.Name + ", leaving a lasting impact.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiV")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(10, 20); // Minor Victory: Moderate corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(10, 20);
                        LogEvent(Initiator.Name + " successfully corrupted " + targetArchitect.Name + "'s moral and stability values in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MiD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(5, 10); // Minor Defeat: Slight corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(5, 10);
                        LogEvent(Initiator.Name + " attempted to corrupt " + targetArchitect.Name + " in " + location.Name + ", but only managed to cause minor changes.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        moralChange = Game1.GameWorld.rnd.Next(0, 5); // Major Defeat: Almost no corruption
                        stabilityChange = Game1.GameWorld.rnd.Next(0, 5);
                        LogEvent(Initiator.Name + " failed to corrupt " + targetArchitect.Name + " in " + location.Name + ". The attempt was largely ineffective.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }

                    targetArchitect.MoralCompass -= moralChange;
                    targetArchitect.StabilityCompass -= stabilityChange;

                    foreach (Architect a in district.DistrictArchitects)
                    {
                        if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                        {
                            if (a == targetArchitect)
                            {
                                a.Grievances.Add((Initiator.ID, " attempted to corrupt your psychology"));
                            }
                            else
                            {
                                a.Grievances.Add((Initiator.ID, " attempted to corrupt the psychology of your friend " + targetArchitect.Name));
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
            "cautiously stalked the target from a distance",
            "moved in silently for the kill",
            "set up a trap using the surrounding environment",
            "patiently observed the target, waiting for the perfect moment to strike"
                    };
                    string[] fightDetails = new string[]
                    {
            "The confrontation was intense and brutal",
            "The target fought back fiercely",
            "The attempt was swift and efficient",
            "The struggle lasted for a long time"
                    };

                    string approach = approaches[Game1.GameWorld.rnd.Next(approaches.Length)];
                    string fightDetail = fightDetails[Game1.GameWorld.rnd.Next(fightDetails.Length)];
                    string outcome;

                    if (Result == "MaV" || Result == "MiV")
                    {
                        outcome = "In the end, the assassin completed their mission successfully.";
                        targetArchitect.IsAlive = false;
                        LogEvent($"{Initiator.Name} located {targetArchitect.Name}. {Initiator.Name} {approach}. {fightDetail}. {outcome} {Initiator.Name} assassinated {targetArchitect.Name} in {location.Name}.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });

                        foreach (Architect a in district.DistrictArchitects)
                        {
                            if (Game1.GameWorld.rnd.Next(4) == 1 && a != targetArchitect)
                            {
                                Initiator.PissOffEntityOrPlace(a, true);
                                a.Grievances.Add((Initiator.ID, " murdered a friend of yours, " + targetArchitect.Name + ""));
                                location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                            }
                        }

                        ((Initiator is Architect architectInitiator) ? architectInitiator : ((Group)Initiator).Leader).KilledPeopleWhoActuallyMatter.Add(targetArchitect);
                    }
                    else if (Result == "MiD")
                    {
                        outcome = "The assassin failed, but managed to escape alive.";
                        LogEvent($"{Initiator.Name} located {targetArchitect.Name}. {Initiator.Name} {approach}. {fightDetail}. {outcome} The attempt failed, but the assassin escaped.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                    }
                    else if (Result == "MaD")
                    {
                        if (Game1.GameWorld.rnd.Next(100) < 20 && Initiator is Architect a) // 20% chance of death
                        {
                            outcome = "Tragically, the assassin was killed.";
                            a.IsAlive = false;
                            LogEvent($"{Initiator.Name} located {targetArchitect.Name}. {Initiator.Name} {approach}. {fightDetail}. {outcome} Tragically, {a.Name} was killed in the attempt.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
                        }
                        else
                        {
                            outcome = "The assassin failed miserably and was forced to retreat.";
                            LogEvent($"{Initiator.Name} located {targetArchitect.Name}. {Initiator.Name} {approach}. {fightDetail}. {outcome} The assassin managed to escape, but the mission failed.", location.Region, new EntityList<Entity>() { Initiator, targetArchitect, location });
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
                    // Sanctums, strongholds and the like belong to no society: there is nobody to turn to violence.
                    LogEvent(Initiator.Name + " tried to incite unrest in " + location.Name + ", but there was no society there to stir.", location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MaV")
                {
                    location.HomeCivilization.WakeUpAndChooseViolencePoints += Game1.GameWorld.rnd.Next(15, 21); // Major Victory, significant increase
                    LogEvent(Initiator.Name + " successfully incited " + location.Name + " into a state of unrest, significantly increasing their aggression.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiV")
                {
                    location.HomeCivilization.WakeUpAndChooseViolencePoints += Game1.GameWorld.rnd.Next(5, 15); // Minor Victory, moderate increase
                    LogEvent(Initiator.Name + " managed to stir some unrest in " + location.Name + ", leading to a moderate increase in aggression.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MiD")
                {
                    location.HomeCivilization.WakeUpAndChooseViolencePoints += Game1.GameWorld.rnd.Next(0, 5); // Minor Defeat, slight increase
                    LogEvent(Initiator.Name + " attempted to incite unrest in " + location.Name + ", but had only a minimal effect.", location.Region, new EntityList<Entity>() { Initiator, location });
                    Initiator.PissOffEntityOrPlace(location, true);
                }
                else if (Result == "MaD")
                {
                    LogEvent(Initiator.Name + " failed to incite unrest in " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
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
                            .Where(c => !GameWorld.Wars.Any(war => (war.Civilization1 == location.HomeCivilization && war.Civilization2 == c) || (war.Civilization1 == c && war.Civilization2 == location.HomeCivilization))) // Filter out already at war civs
                            .OrderBy(c => Vector2.Distance(
                                new Vector2(homeCapitol.Region.X, homeCapitol.Region.Z),
                                new Vector2(c.Capitol.Region.X, c.Capitol.Region.Z))) // Sort by proximity
                            .FirstOrDefault(); // Get the closest one

                        if (closestCiv != null)
                        {
                            // Add new war if it's valid (double-check it's not the same civilization)
                            if (closestCiv != location.HomeCivilization)
                            {
                                GameWorld.Wars.Add(new War(closestCiv, location.HomeCivilization));

                                GameWorld.Wars[GameWorld.Wars.Count - 1].Causee = Initiator;   // the war just started, not the oldest one

                                GameWorld.HistoricalEvents.Add(new Event($"{Date} {location.HomeCivilization.Name}, a {location.HomeCivilization.Type} society, declared war on {closestCiv.Name}, a {closestCiv.Type} society.", closestCiv.Capitol.Region, new EntityList<Entity>() { location.HomeCivilization, closestCiv }));

                                // Add grievances and tragedy points for affected architects
                                foreach (Architect a in GameWorld.AllHistoricalArchitects)
                                {
                                    if (a.HomeLocation != null && (a.HomeLocation.HomeCivilization == closestCiv || a.HomeLocation.HomeCivilization == location.HomeCivilization))
                                    {
                                        if (Game1.GameWorld.rnd.Next(3) != 1)
                                        {
                                            a.Grievances.Add((Initiator.ID, " caused a war that ruined the stability of your life"));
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

                        LogEvent(Initiator.Name + " killed " + (InitialPop - district.UnplacedPopulation).ToString() + " people in " + location.Name + ", and harvested their energy.", location.Region, new EntityList<Entity>() { Initiator, location });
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
                                a.Grievances.Add((Initiator.ID, " harvested energy, causing the death of many in your town, " + location.Name + ""));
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

                            LogEvent(Initiator.Name + " assassinated " + affectedArchitect.Name + " in " + location.Name + ", and harvested their energy.", location.Region, new EntityList<Entity>() { Initiator, affectedArchitect, location });

                            ((Architect)Initiator).KilledPeopleWhoActuallyMatter.Add(affectedArchitect);
                            foreach (Architect a in district.DistrictArchitects)
                            {
                                if (Game1.GameWorld.rnd.Next(4) == 1 && a != affectedArchitect)
                                {
                                    a.Grievances.Add((Initiator.ID, " murdered and harvested energy from your friend " + affectedArchitect.Name + ""));
                                    location.Region.TragedyPoints.Add((Game1.GameWorld.rnd.Next(-10, 11), Game1.GameWorld.rnd.Next(-10, 11)));
                                }
                            }
                        }
                    }
                }
                else if (Result == "MiD")
                {
                    LogEvent(Initiator.Name + " attempted to harvest energy in " + location.Name + ", but only managed to cause a small disturbance.", location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MaD")
                {
                    LogEvent(Initiator.Name + " failed miserably in the attempt to harvest energy in " + location.Name + ", and was unable to claim any victims.", location.Region, new EntityList<Entity>() { Initiator, location });
                }

                // Check if they have gained enough power to learn new spells
                if (((Architect)Initiator).KilledChildren + ((Architect)Initiator).KilledMen + ((Architect)Initiator).KilledWomen + ((Architect)Initiator).KilledPeopleWhoActuallyMatter.Count() > 100 && ((Architect)Initiator).SpellsKnown.Count() < 3)
                {
                    ((Architect)Initiator).SpellsKnown = new EntityList<Entity>(GameWorld.AllSpells.Union(GameWorld.AllLegendarySpells));
                    ((Architect)Initiator).Focus = 15;
                    LogEvent("After harvesting enough energy and renouncing the deities of the land, " + Initiator.Name + " became infused with unfathomable power from an unknown origin, but continued on to tempt the universe further.", location.Region, new EntityList<Entity>() { Initiator, location });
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
                                                    architect.Grievances.Add((calamitizer.ID, " caused a cataclysmic rupture near your district"));
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        LogEvent(Initiator.Name + " successfully caused a catastrophic rupture, obliterating the area around " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
                    }
                }
                else if (Result == "MiV")
                {
                    LogEvent(Initiator.Name + " attempted to cause a rupture near " + location.Name + ", but the ritual was contained before it could cause significant damage.", location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MiD")
                {
                    LogEvent(Initiator.Name + " failed to cause a rupture near " + location.Name + ". The attempt caused a minor disturbance, but nothing catastrophic.", location.Region, new EntityList<Entity>() { Initiator, location });
                }
                else if (Result == "MaD")
                {
                    LogEvent(Initiator.Name + " completely failed in an attempt to cause a rupture near " + location.Name + ".", location.Region, new EntityList<Entity>() { Initiator, location });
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
            "carefully planned the heist",
            "moved in quietly, avoiding detection",
            "used the cover of night to approach the target",
            "waited patiently for the right moment to strike"
                    };
                    string[] theftDetails = new string[]
                    {
            "The attempt was tense and nerve-wracking",
            "The target location was well-guarded",
            "The theft was executed swiftly",
            "It was a long and risky operation"
                    };
                    string[] successes = new string[]
                    {
            $"In the end, the {rogueText} successfully stole the item",
            $"The {rogueText} made off with the treasure without a hitch",
            $"The {rogueText} completed the heist with great skill",
            $"Ultimately, the {rogueText} managed to secure the prize"
                    };
                    string[] failures = new string[]
                    {
            $"The {rogueText} were caught but managed to escape",
            $"The target was too heavily guarded, and the {rogueText} fled",
            $"The {rogueText} were forced to abandon the mission",
            $"Despite their efforts, the {rogueText} failed to steal the item"
                    };

                    string[] deaths;

                    if (targetStructure.Block.District.Location.Government != null)
                    {
                        deaths = new string[]
                        {
                $"The {rogueText} were caught and executed by " + targetStructure.Block.District.Location.Government.Name,
                $"The guards overpowered and killed the {rogueText}",
                $"The {rogueText} met their demise during the attempt",
                $"Tragically, the {rogueText} did not survive the heist"
                        };
                    }
                    else
                    {
                        deaths = new string[]
                        {
                $"The {rogueText} were caught and executed by the general population",
                $"The guards overpowered and killed the {rogueText}",
                $"The {rogueText} met their demise during the attempt",
                $"Tragically, the {rogueText} did not survive the heist"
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
                        LogEvent($"{initiatorName} found the treasure {targetObject.ReferredToNames[0]} at {location.Name}. {initiatorName} {approach}. {theftDetail}. {outcome}. The theft succeeded.", location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                    }
                    else if (Result == "MiV")
                    {
                        // Minor Victory: Partial success with escape
                        outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                        LogEvent($"{initiatorName} attempted to steal the treasure {targetObject.ReferredToNames[0]} from {location.Name}. {initiatorName} {approach}. {theftDetail}. {outcome}. The theft failed, but the {rogueText} escaped.", location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                    }
                    else if (Result == "MiD")
                    {
                        // Minor Defeat: Failure but with escape
                        outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                        LogEvent($"{initiatorName} attempted to steal the treasure {targetObject.ReferredToNames[0]} from {location.Name}. {initiatorName} {approach}. {theftDetail}. {outcome}. The {rogueText} failed to steal the item but managed to escape.", location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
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
                            LogEvent($"{initiatorName} attempted to steal the treasure {targetObject.ReferredToNames[0]} from {location.Name}. {initiatorName} {approach}. {theftDetail}. {outcome}. Tragically, the {rogueText} did not survive the heist.", location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                        }
                        else
                        {
                            outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                            LogEvent($"{initiatorName} attempted to steal the treasure {targetObject.ReferredToNames[0]} from {location.Name}. {initiatorName} {approach}. {theftDetail}. {outcome}. The {rogueText} failed and barely escaped with their life.", location.Region, new EntityList<Entity>() { Initiator, targetObject, location });
                        }
                    }

                    // Add grievances and reputation changes
                    if (location.Government is Group governmentGroup)
                    {
                        Initiator.PissOffEntityOrPlace(governmentGroup, true);
                        foreach (Architect a in governmentGroup.Architects)
                        {
                            a.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, $"{initiatorName} attempted to steal {targetObject.Name}, a treasured artifact, impacting the heritage and pride of {location.Name}."));
                        }
                    }
                    else if (location.Government is Architect governmentArchitect)
                    {
                        Initiator.PissOffEntityOrPlace(governmentArchitect, true);
                        governmentArchitect.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, $"{initiatorName} attempted to steal {targetObject.Name}, a treasured artifact, impacting the heritage and pride of {location.Name}."));
                    }

                    if (targetObject.Creator != null)
                    {
                        if (targetObject.Creator is Architect creatorArchitect)
                        {
                            Initiator.PissOffEntityOrPlace(creatorArchitect, true);
                            creatorArchitect.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, $"{initiatorName} stole {targetObject.Name}, a creation of great cultural significance."));
                        }
                        else if (targetObject.Creator is Group creatorGroup)
                        {
                            Initiator.PissOffEntityOrPlace(creatorGroup, true);
                            foreach (Architect member in creatorGroup.Architects)
                            {
                                member.Grievances.Add((initiatorArchitect?.ID ?? initiatorGroup.Leader.ID, $"{initiatorName} stole {targetObject.Name}, a creation of great cultural significance."));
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
        "cautiously stalked the target from the shadows",
        "moved in, hoping for a swift kill",
        "set up an ambush using the nearby terrain",
        "patiently waited for the perfect moment to strike"
                };
                string[] fightDetails = new string[]
                {
        "The battle was fierce and relentless",
        "The target put up a strong resistance",
        "The fight was over quickly",
        "The fight was a struggle that lasted for hours"
                };
                string[] victories = new string[]
                {
        "In the end, the hunter emerged victorious",
        "The hunter triumphed with ease",
        "The hunter claimed victory after a hard-fought battle",
        "Ultimately, the hunter stood victorious"
                };
                string[] failures = new string[]
                {
        "Unfortunately, the hunter was defeated, though still alive",
        "The target managed to escape",
        "The hunter was forced to retreat",
        "Despite their efforts, the hunter failed"
                };
                string[] deaths = new string[]
                {
        "Tragically, the hunter was slain",
        "The target overpowered and killed the hunter",
        "The hunter met their demise in the encounter",
        "Sadly, the hunter did not survive the battle"
                };

                string approach = approaches[Game1.GameWorld.rnd.Next(approaches.Length)];
                string fightDetail = fightDetails[Game1.GameWorld.rnd.Next(fightDetails.Length)];
                string outcome = "";

                if (Result == "MaV")
                {
                    // Major Victory: Successful kill
                    outcome = victories[Game1.GameWorld.rnd.Next(victories.Length)];
                    targetArchitect.IsAlive = false;
                    LogEvent($"{initiatorArchitect.Name} located {targetArchitect.Name}. {initiatorArchitect.Name} {approach}. {fightDetail}. {outcome}. {initiatorArchitect.Name} assassinated {targetArchitect.Name} in {targetArchitect.Location.Name}.", targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                }
                else if (Result == "MiV")
                {
                    // Minor Victory: Target escapes, but initiator survives
                    outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                    LogEvent($"{initiatorArchitect.Name} engaged in combat with {targetArchitect.Name}. {initiatorArchitect.Name} {approach}. {fightDetail}. {outcome}. The target managed to escape, but the hunter survived.", targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                }
                else if (Result == "MiD")
                {
                    // Minor Defeat: Initiator fails but escapes alive
                    outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                    LogEvent($"{initiatorArchitect.Name} attempted to take down {targetArchitect.Name}. {initiatorArchitect.Name} {approach}. {fightDetail}. {outcome}. The hunter failed but managed to escape with their life.", targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                }
                else if (Result == "MaD")
                {
                    // Major Defeat: Initiator might die, 20% chance of death
                    if (Game1.GameWorld.rnd.Next(5) == 0) // 20% chance of death
                    {
                        outcome = deaths[Game1.GameWorld.rnd.Next(deaths.Length)];
                        initiatorArchitect.IsAlive = false;
                        LogEvent($"{initiatorArchitect.Name} hunted {targetArchitect.Name}. {initiatorArchitect.Name} {approach}. {fightDetail}. {outcome}. Tragically, {initiatorArchitect.Name} was killed in the attempt.", targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
                    }
                    else
                    {
                        outcome = failures[Game1.GameWorld.rnd.Next(failures.Length)];
                        LogEvent($"{initiatorArchitect.Name} attempted to kill {targetArchitect.Name}. {initiatorArchitect.Name} {approach}. {fightDetail}. {outcome}. The hunter barely escaped with their life.", targetArchitect.Location != null ? targetArchitect.Location.Region : Game1.GameWorld.WorldMap[Game1.GameWorld.rnd.Next(Game1.GameWorld.WorldMap.Count())], new EntityList<Entity>() { initiatorArchitect, targetArchitect });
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
                    successMessage = $"{initiatorArchitect.Name} successfully negotiated with {initiatorArchitect.Location.Name} to promote peace. The negotiations were very productive.";
                    failureMessage = $"{initiatorArchitect.Name} attempted to negotiate peace with {initiatorArchitect.Location.Name}, but the efforts were not successful.";
                }
                else if (negotiationTopic == "trade")
                {
                    successMessage = $"{initiatorArchitect.Name} successfully negotiated with {initiatorArchitect.Location.Name} to promote trade. The negotiations were very productive.";
                    failureMessage = $"{initiatorArchitect.Name} attempted to promote trade with {initiatorArchitect.Location.Name}, but the negotiations were not successful.";
                }
                else if (negotiationTopic == "threat")
                {
                    string additionalInfo = "";

                    int threatType = Game1.GameWorld.rnd.Next(1, 4);
                    if (threatType == 1)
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
                        additionalInfo = $" and their gang of {Game1.CalamityIdeologicalObsessionMapping[GameWorld.CalamityIdeologicalObsession]}";
                    }

                    successMessage = $"{initiatorArchitect.Name} successfully negotiated with {initiatorArchitect.Location.Name} to deal with the threat of {threat.Name}{additionalInfo}. The negotiations were very productive.";
                    failureMessage = $"{initiatorArchitect.Name} attempted to negotiate a response to the threat of {threat.Name}{additionalInfo}, but the negotiations were not successful.";
                }
                else if (negotiationTopic == "relations")
                {
                    successMessage = $"{initiatorArchitect.Name} successfully negotiated with {initiatorArchitect.Location.Name} to establish better relations. The negotiations were very productive.";
                    failureMessage = $"{initiatorArchitect.Name} attempted to improve relations with {initiatorArchitect.Location.Name}, but the negotiations were not successful.";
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
        "diplomacy", "lockpicking", "animal taming", "herbalism", "herbs", "blacksmithing", "tailoring",
        "carpentry", "architecture", "history", "sailing", "farming", "brewing", "divination", "spellcasting",
        "negotiation", "investigation", "potions", "archery", "swordsmanship", "armor crafting", "thievery",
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
                            LogEvent($"{initiatorArchitect.Name} had a lovely chat about {shobeSubjects[Game1.GameWorld.rnd.Next(shobeSubjects.Length)]} in {initiatorArchitect.Location.Name} with {selectedArch.Name}.", initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location, selectedArch });
                        }
                    }
                    else if (decider < 7)
                    {
                        EntityList<Object> o = GameWorld.LootTableMachine("general", true, initiatorArchitect);
                        initiatorArchitect.Location.Wealth += Game1.GameWorld.rnd.Next(20, 50);
                        initiatorArchitect.Inventory.AddRange(o);
                        LogEvent($"{initiatorArchitect.Name} purchased some general items from {initiatorArchitect.Location.Name}.", initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });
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
                                LogEvent($"{initiatorArchitect.Name} took {selectedArtifact} from {selectedStructure.Name}.", initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });
                                initiatorArchitect.Inventory.Add(selectedArtifact);
                                selectedStructure.HistoricalObjects.Remove(selectedArtifact);

                                string[] options = {
                        $"I discovered a rare artifact in {selectedStructure.Name} and added it to my collection.",
                        $"In {selectedStructure.Name}, I stumbled upon a fascinating artifact and claimed it as my own.",
                        $"I explored {selectedStructure.Name} and came across an intriguing artifact, which I took with me."
                    };
                                adventureEvents.Add(options[Game1.GameWorld.rnd.Next(options.Length)]);
                            }
                        }
                        else if (decider < 20)
                        {
                            EntityList<Object> o = GameWorld.LootTableMachine("general", true, initiatorArchitect);
                            initiatorArchitect.Location.Wealth -= Game1.GameWorld.rnd.Next(50, 100);
                            initiatorArchitect.Inventory.AddRange(o);
                            LogEvent($"{initiatorArchitect.Name} stole some general items from {initiatorArchitect.Location.Name}.", initiatorArchitect.Location.Region, new EntityList<Entity>() { initiatorArchitect, initiatorArchitect.Location });

                            string[] options = {
                    $"I managed to acquire some valuable items from the area.",
                    $"I found and secured several useful items during my exploration.",
                    $"I successfully collected a few precious items while adventuring."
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
            "diplomacy", "lockpicking", "animal taming", "herbalism", "herbs", "blacksmithing", "tailoring",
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
                                LogEvent($"{initiatorArchitect.Name} had a lovely chat about {topic} in {initiatorArchitect.Location.Name} with {selectedArch.Name}.", selectedArch.Location.Region, new EntityList<Entity>() { Initiator, initiatorArchitect.Location, selectedArch });

                                string[] options = {
                        $"I had an engaging conversation about {topic} with {selectedArch.Name}.",
                        $"{selectedArch.Name} and I discussed {topic} in depth, and it was fascinating.",
                        $"I spent some time talking with {selectedArch.Name} about {topic}, and it was enlightening."
                    };
                                adventureEvents.Add(options[Game1.GameWorld.rnd.Next(options.Length)]);
                            }
                        }
                        else if (decider < 7)
                        {
                            EntityList<Object> o = GameWorld.LootTableMachine("general", true, initiatorArchitect);
                            initiatorArchitect.Location.Wealth += Game1.GameWorld.rnd.Next(20, 50);
                            initiatorArchitect.Inventory.AddRange(o);
                            LogEvent($"{initiatorArchitect.Name} purchased some general items from {initiatorArchitect.Location.Name}.", initiatorArchitect.Location.Region, new EntityList<Entity>() { Initiator, initiatorArchitect.Location });

                            string[] options = {
                    $"I purchased some much-needed supplies from the local merchants.",
                    $"I acquired a few handy items during my visit to the market.",
                    $"The marketplace provided just the tools and goods I was searching for."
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
                    List<string> transitions = new List<string>() { "Then,", "After that,", "Later on,", "Soon after," };
                    List<string> endingStatements = new List<string>()
                    {
                        "It was an unforgettable journey, and I am grateful for the experience.",
                        "This adventure taught me so much, and I look forward to the next one.",
                        "What a thrilling journey it has been! I can't wait to tell you more in person."
                    };

                    // Add transitions to adventure events
                    for (int i = 1; i < adventureEvents.Count; i++)
                    {
                        adventureEvents[i] = $"{transitions[Game1.GameWorld.rnd.Next(transitions.Count)]} {adventureEvents[i]}";
                    }

                    string[] openings = new string[]
                    {
    "Dear Friend,",
    "To Whom It May Concern,",
    "Greetings,",
    "Hello there,"
                    };

                    string[] closings = new string[]
                    {
    "Sincerely,",
    "Yours,",
    "With kind regards,",
    "Warm regards,"
                    };

                    string adventureLog = $"{openings[Game1.GameWorld.rnd.Next(openings.Length)]}{adventureEvents[0]}" +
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
                    industry += " supplies";
                }

                if (Result == "MaV" || Result == "MiV")
                {
                    int stolenWealth = Game1.GameWorld.rnd.Next(100, 300);
                    location.Wealth -= stolenWealth;

                    LogEvent($"{Initiator.Name} successfully stole {industry} from {location.Name}. This has significantly impacted the area's wealth.", location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -5;  // Higher penalty for successful thefts

                    foreach (District d in location.Districts)
                    {
                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (a.Profession == profession)
                            {
                                a.Grievances.Add((Initiator.ID, $" stole {industry}, impacting {a.PossessivePronoun} livelihood."));
                            }
                        }
                    }
                }
                else if (Result == "MiD")
                {
                    LogEvent($"{Initiator.Name} attempted to steal {industry} from {location.Name} but was caught in the act. However, they managed to escape.", location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -3;

                    // Minor impact on wealth due to the failure
                    location.Wealth -= Game1.GameWorld.rnd.Next(20, 100);
                }
                else if (Result == "MaD")
                {
                    LogEvent($"{Initiator.Name} attempted to steal {industry} from {location.Name} but failed miserably and was caught.", location.Region, new EntityList<Entity>() { Initiator, location });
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
                    LogEvent($"{Initiator.Name} successfully set up means to embezzle extra funding from {location.Name}'s governmental structure.", location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -2;  // Slightly higher penalty for a successful embezzlement

                    location.Embezzlements.Add(Initiator);

                    if (location.Government is Group governmentGroup)
                    {
                        foreach (Architect a in governmentGroup.Architects)
                        {
                            a.Grievances.Add((Initiator.ID, $" embezzled funds from the government, undermining {a.PossessivePronoun} authority and trust."));
                        }
                    }
                    else if (location.Government is Architect governmentArchitect)
                    {
                        governmentArchitect.Grievances.Add((Initiator.ID, " embezzled funds, undermining the governance."));
                    }
                }
                else if (Result == "MiD")
                {
                    LogEvent($"{Initiator.Name} attempted to embezzle funds from {location.Name}, but was discovered before succeeding.", location.Region, new EntityList<Entity>() { Initiator, location });
                    reputationChange = -3;
                }
                else if (Result == "MaD")
                {
                    LogEvent($"{Initiator.Name} made a disastrous attempt to embezzle funds from {location.Name}, resulting in a complete failure and loss of reputation.", location.Region, new EntityList<Entity>() { Initiator, location });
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
                craftedObject.Name = GameWorld.GenerateUniqueName("1W" + Game1.GameWorld.rnd.Next(4, 7) + "s", craftedObject, Game1.GameWorld.rnd);
                craftedObject.UpdateNames(true, null, false);

                int decision = Game1.GameWorld.rnd.Next(1, 4);
                string initiatorName = Initiator.Name;

                // Try selling to another architect if decision is 1 and someone else is in the district
                EntityHashSet<Architect> potentialBuyers = location.Districts[0].DistrictArchitects
                    .Where(a => a != creator);

                if (decision == 1 && potentialBuyers.Count > 0)
                {
                    Architect buyer = Game1.GetRandomItem<Architect>(potentialBuyers);
                    int price = craftedObject.Value();

                    buyer.Inventory.Add(craftedObject);
                    buyer.Wealth -= price;
                    creator.Wealth += price;

                    LogEvent($"{initiatorName} created the legendary {craftedObject.Type} {craftedObject.Name} in {location.Name}. They sold it to {buyer.Name} for {price}.",
                        location.Region, new EntityList<Entity>() { Initiator, craftedObject, location, buyer });

                    reputationChange = 5;
                }
                else if ((decision == 2 || bigObjectTypes.Contains(craftedObject.Type)) && location.Prism != null)
                {
                    location.Prism.HistoricalObjects.Add(craftedObject);

                    LogEvent($"{initiatorName} created the legendary {craftedObject.Type} {craftedObject.Name} in {location.Name}. It was stored in the prism of {location.Name} for safekeeping.",
                        location.Region, new EntityList<Entity>() { Initiator, craftedObject, location });

                    reputationChange = 5;
                }
                else
                {
                    creator.Inventory.Add(craftedObject);

                    LogEvent($"{initiatorName} created the legendary {craftedObject.Type} {craftedObject.Name} in {location.Name}. They held onto it for safekeeping.",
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

                foreach (Architect a in location.Districts[0].DistrictArchitects)
                {
                    if (a.Spouse != null || a == initiatorArchitect || a.Sex == initiatorArchitect.Sex) continue;


                    bool isRelative =
                        a == initiatorArchitect.Mother ||
                        a == initiatorArchitect.Father ||
                        a == initiatorArchitect.PaternalGrandMother ||
                        a == initiatorArchitect.PaternalGrandFather ||
                        a == initiatorArchitect.MaternalGrandMother ||
                        a == initiatorArchitect.MaternalGrandFather ||
                        initiatorArchitect.Siblings.Contains(a);

                    if (isRelative) continue;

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
                            LogEvent($"{initiatorArchitect.Name} and {a.Name} got married at {shrine.Name} in {location.Name}.", location.Region, new EntityList<Entity>() { initiatorArchitect, a, shrine, location });
                        }
                        else
                        {
                            LogEvent($"{initiatorArchitect.Name} and {a.Name} got married in {location.Name}.", location.Region, new EntityList<Entity>() { initiatorArchitect, a, location });
                        }

                        if (initiatorArchitect.IsNaturalWriter)
                        {
                            foreach (Architect A in initiatorArchitect.Contacts)
                            {
                                if (Game1.GameWorld.rnd.Next(3) != 1)
                                {
                                    string Content = new List<string>()
            {
    $"Dear {A.Name}, I wanted to share some wonderful news from my life. Recently, {a.Name} and I celebrated a special union together in {location.Name}. It was a meaningful moment, surrounded by the energy of the place and those close to us. I thought you'd appreciate hearing about this new chapter in my life. Warm regards, {initiatorArchitect.Name}",
    $"Hello {A.Name}, I'm thrilled to tell you that {a.Name} and I recently tied our lives together in {location.Name}. It was a day full of meaning and joy, and the memories of it will stay with me forever. I wanted to share this milestone with you, as someone who's been part of my journey. Yours, {initiatorArchitect.Name}",
    $"Dear {A.Name}, Life has brought me to an exciting and meaningful moment. {a.Name} and I were recently married in {location.Name}, a place that made the day feel even more special. I do hope I get to see you soon, I wish you well. Best, {initiatorArchitect.Name}"
}[Game1.GameWorld.rnd.Next(3)];


                                    Letter l = new Letter(initiatorArchitect, A, new TextStorage(Content, Color.LightBlue, new EntityList<Entity> { A, a, location }), false);
                                }
                            }
                        }

                        break;

                    }
                }

            }
            else if (Action == "razebuilding")
            {
                Structure targetStructure = RelatedEntities.OfType<Structure>().First();
                Location razedIn = targetStructure.Block.District.Location;

                if (targetStructure.Burned)
                {
                    LogEvent($"{Initiator.Name} came to raze {targetStructure.Name} in {razedIn.Name}, but found it already a burned-out shell.", razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure });
                }
                else if (Result == "MaV" || Result == "MiV")
                {
                    targetStructure.Burned = true;
                    targetStructure.BurnInterior();   // if its rooms exist right now; otherwise when the district next loads
                    LogEvent(Result == "MaV"
                        ? $"{Initiator.Name} burned {targetStructure.Name}, a {targetStructure.Type} in {razedIn.Name}, to the ground. Only charred timber and stone remain inside."
                        : $"{Initiator.Name} set {targetStructure.Name}, a {targetStructure.Type} in {razedIn.Name}, ablaze. By the time the fire was out, it was a gutted shell.",
                        razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure, razedIn });
                }
                else if (Result == "MiD")
                {
                    LogEvent($"{Initiator.Name} set fire to {targetStructure.Name} in {razedIn.Name}, but the blaze was put out before it took hold.", razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure });
                }
                else
                {
                    LogEvent($"{Initiator.Name} failed miserably in the attempt to raze {targetStructure.Name} in {razedIn.Name}. The building remains entirely intact.", razedIn.Region, new EntityList<Entity>() { Initiator, targetStructure });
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

                if (initiatorArchitect.Spouse != null && !initiatorArchitect.HadChildren)
                {
                    initiatorArchitect.HadChildren = true;
                    initiatorArchitect.Spouse.HadChildren = true;

                    static int GenerateChildrenNumber(SerializableRandom r)
                    {
                        double lambda = 0.2; // Adjust this parameter to tweak the distribution
                        double uniformRandom = Game1.GameWorld.rnd.NextDouble();
                        double skewedRandom = -Math.Log(1 - uniformRandom) / lambda;

                        int children = (int)Math.Floor(skewedRandom);
                        if (children > 30) children = 30; // Cap the result
                        if (children < 1) children = 1; // Ensure at least 1 child
                        return children;
                    }

                    int Children = GenerateChildrenNumber(GameWorld.rnd);
                    int ImportantChildren = Game1.GameWorld.rnd.Next(0, Children / 2);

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
                            if (father.Father != null) child.PaternalGrandFather = father.Father;
                            if (father.Mother != null) child.PaternalGrandMother = father.Mother;
                            if (mother.Father != null) child.MaternalGrandFather = mother.Father;
                            if (mother.Mother != null) child.MaternalGrandMother = mother.Mother;
                        }

                        // Assign siblings
                        foreach (var child in ImportantChildrenArchitects)
                        {
                            child.Siblings = new EntityList<Architect>(ImportantChildrenArchitects.Where(c => c != child));
                        }


                        // Pick one child for the letter
                        SpecificChildName = ImportantChildrenArchitects[Game1.GameWorld.rnd.Next(ImportantChildrenArchitects.Count)].Name;

                        initiatorArchitect.District.UnplacedPopulation += (Children - ImportantChildren);

                        LogEvent(
                            $"{initiatorArchitect.Name} and {initiatorArchitect.Spouse.Name} had {Children} children. The ones that actually matter are {Game1.FormatAndList(ImportantChildrenArchitects.Select(c => c.Name).ToList())}.",
                            initiatorArchitect.Location.Region,
                            new EntityList<Entity>().Union(new List<Entity> { initiatorArchitect, initiatorArchitect.Spouse }).Union(ImportantChildrenArchitects)
                        );

                    }
                    else
                    {
                        location.Districts[Game1.GameWorld.rnd.Next(location.Districts.Count())].UnplacedPopulation += Children;

                        LogEvent($"{initiatorArchitect.Name} and {initiatorArchitect.Spouse.Name} had {Children} children, but none of them actually matter.",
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
                                string Content;

                                if (SpecificChildName != null)
                                {
                                    // Letter with a specific child's name
                                    Content = new List<string>()
                        {
                            $"Dear {A.Name}, I wanted to share some life-changing news. {initiatorArchitect.Spouse.Name} and I recently welcomed our child, {SpecificChildName}, here in {location.Name}. It has been a joyful and transformative experience for us. Warm regards, {initiatorArchitect.Name}",
                            $"Hello {A.Name}, I am overjoyed to tell you that {initiatorArchitect.Spouse.Name} and I have become parents! Our child, {SpecificChildName}, was born recently in {location.Name}, and it's been a wonderful addition to our lives. Yours, {initiatorArchitect.Name}",
                            $"Dear {A.Name}, Exciting news! {initiatorArchitect.Spouse.Name} and I recently had a child, {SpecificChildName}, in {location.Name}. It's been an incredible journey so far, and I couldn't wait to share this with you. Best, {initiatorArchitect.Name}"
                        }[Game1.GameWorld.rnd.Next(3)];
                                }
                                else
                                {
                                    // General letter without mentioning a specific child
                                    Content = new List<string>()
                        {
                            $"Dear {A.Name}, I wanted to share some incredible news. {initiatorArchitect.Spouse.Name} and I have recently welcomed new life into the world here in {location.Name}. It has been a humbling and joyful experience to see this new chapter begin. Warm regards, {initiatorArchitect.Name}",
                            $"Hello {A.Name}, I'm thrilled to share that {initiatorArchitect.Spouse.Name} and I are now parents! It all happened recently in {location.Name}, and I can't express how grateful we feel. I wanted you to be among the first to know. Yours, {initiatorArchitect.Name}",
                            $"Dear {A.Name}, Life has taken an exciting turn for {initiatorArchitect.Spouse.Name} and me. We've had children here in {location.Name}, and it's been such a blessing. I look forward to catching up soon. Best, {initiatorArchitect.Name}"
                        }[Game1.GameWorld.rnd.Next(3)];
                                }

                                Letter l = new Letter(initiatorArchitect, A, new TextStorage(Content, Color.LightBlue, new EntityList<Entity> { A, location }), false);
                            }
                        }
                    }
                }
            }

            Count(Action + " " + Result + (Initiator is Architect ia && ia.IsCalamity ? " (calamity)" : Initiator is Group ? " (group)" : " (person)"));

            if (Fight != null && Action != "genericattack")   // a general assault's casualties come from its parts
                ApplyCasualties(Fight, Initiator, LogEvent);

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
                return 0; // Return 0 if the initiator is neither a Group nor an Architect
            }

            if(AccountForFactionArrival)
                architects.RemoveWhere(a => a.Location != location || a.Bound || a.IsAlive == false);

            if (architects.Count == 0)
                return 0;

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
