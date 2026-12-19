using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace Lightrealm
{
    [Serializable]
    public class Division : Group
    {
        public int OtherSoldiers { get; set; }
        public Civilization HomeCivilization;
        [System.Runtime.Serialization.OptionalField] public Object Standard;
        [System.Runtime.Serialization.OptionalField] public int Raised;
        [NonSerialized] public int LastStrength;
        [NonSerialized] public List<Architect> Fallen = new List<Architect>();
        [NonSerialized] public int FallenOthers;

        public string Style { get; set; } = new List<string> { "aggressive", "defensive", "evasive", "balanced", "deceptive" }[Game1.GameWorld.rnd.Next(5)];

        public Division(Architect leader, EntityList<Architect> architects, int otherSoldiers, Civilization homeCiv)
        {
            Leader = leader;
            Architects = architects;
            OtherSoldiers = otherSoldiers;
            HomeCivilization = homeCiv;
            Raised = otherSoldiers + architects.Count;

            foreach(Architect a in architects)
            {
                a.Division = this;
            }

            Name = Naming.Unique(Game1.GameWorld, Naming.Kind.Squad, this, Game1.GameWorld.rnd);
            // its standard: a banner in the home civilization's cloth, carried by the leader
            if (leader != null)
            {
                var cloth = homeCiv?.CulturalCloth ?? Game1.GameWorld.Cloths.FirstOrDefault();
                if (cloth != null)
                {
                    Standard = new Object(null, "banner", new EntityList<Material>() { cloth }, leader) { Name = (Loc.En("division.standard_of") + " ") + Name };   // (a proper name: "the" goes in the sentence, not the name)
                    Standard.UpdateNames(true, null, false);
                    Standard.AddProvenance(Loc.En("division.raised_by_carried_by_of", ("homeCiv", homeCiv?.Name), ("leader", leader.Name), ("T", Name)));
                    leader.Inventory.Add(Standard);
                }
            }
        }

        public Division()
        {

        }

        public int CombatStrength()
        {
            int architectStrength = Architects.Where(a => a != null && a.IsAlive).Sum(architect => architect.Strength);
            int otherSoldierStrength = OtherSoldiers * 3;
            return architectStrength + otherSoldierStrength + (Leader != null && Leader.IsAlive ? Leader.Level * 3 : 0);
        }

        public List<string> Fight(Division u, Region r)
        {
            var results = new List<string>();

            static string Side(Division d) => $"{d.Name} ({d.Architects.Count(x => x != null && x.IsAlive && !x.Bound) + d.OtherSoldiers} {d.Style} soldiers"
                + (d.Leader != null && d.Leader.IsAlive && !d.Leader.Bound ? $" under {d.Leader.Name})" : ")");
            results.Add($"{Side(this)} met {Side(u)}.");

            // Define biome advantages and disadvantages
            var biomeAdvantages = new Dictionary<string, string>
    {
        { "aggressive", "plains" },
        { "defensive", "mountain" },
        { "balanced", "tundra" },
        { "deceptive", "taiga" },
        { "evasive", "forest" }
    };

            var biomeDisadvantages = new Dictionary<string, string>
    {
        { "aggressive", "forest" },
        { "defensive", "desert" },
        { "balanced", "ocean" },
        { "deceptive", "lightforest" },
        { "evasive", "snowpeak" }
    };

            // Determine combat strengths
            int thisStrength = this.CombatStrength();
            int opponentStrength = u.CombatStrength();

            // the fortunes of war (a smaller side can still win the day)
            thisStrength += Game1.GameWorld.rnd.Next(-10, 11);
            opponentStrength += Game1.GameWorld.rnd.Next(-10, 11);

            // Modify strength based on biome for this unit
            if (biomeAdvantages[this.Style] == r.Biome)
            {
                thisStrength += 10;
            }
            else if (biomeDisadvantages[this.Style] == r.Biome)
            {
                thisStrength -= 10;
            }

            // Modify strength based on biome for opponent unit
            if (biomeAdvantages[u.Style] == r.Biome)
            {
                opponentStrength += 10;
            }
            else if (biomeDisadvantages[u.Style] == r.Biome)
            {
                opponentStrength -= 10;
            }

            // Adjust strength based on fighting style advantage
            if (this.Style == "aggressive" && u.Style == "defensive" ||
                this.Style == "defensive" && u.Style == "balanced" ||
                this.Style == "balanced" && u.Style == "deceptive" ||
                this.Style == "deceptive" && u.Style == "evasive" ||
                this.Style == "evasive" && u.Style == "aggressive")
            {
                thisStrength += 5;
            }
            else if (u.Style == "aggressive" && this.Style == "defensive" ||
                     u.Style == "defensive" && this.Style == "balanced" ||
                     u.Style == "balanced" && this.Style == "deceptive" ||
                     u.Style == "deceptive" && this.Style == "evasive" ||
                     u.Style == "evasive" && this.Style == "aggressive")
            {
                opponentStrength += 5;
            }

            LastStrength = thisStrength; u.LastStrength = opponentStrength;
            // Determine the outcome and losses in a single narrative sentence
            if (thisStrength > opponentStrength)
            {
                results.Add(Outcome(this, u, thisStrength - opponentStrength));
                CalculateLosses(opponentStrength, thisStrength, u, results);
            }
            else if (thisStrength < opponentStrength)
            {
                results.Add(Outcome(u, this, opponentStrength - thisStrength));
                CalculateLosses(thisStrength, opponentStrength, this, results);
            }
            else
            {
                results.Add(Loc.En("division.neither_side_gave_way_both_bled"));
                CalculateLosses(thisStrength, opponentStrength, this, results);
                CalculateLosses(opponentStrength, thisStrength, u, results);
            }
            // nobody wins a battle for free: the winner buries a few of its own too
            if (thisStrength != opponentStrength)
            {
                WinnerLosses(thisStrength > opponentStrength ? this : u, results);
            }

            return results;
        }

        static string Outcome(Division winner, Division loser, int margin) => margin > 20
            ? $"{winner.Name} routed {loser.Name}."
            : margin > 10 ? Loc.En("division.drove_from_the_field", ("winner", winner.Name), ("loser", loser.Name))
            : Loc.En("division.held_the_field_barely_and_pulled", ("winner", winner.Name), ("loser", loser.Name));

        private string DetermineVictoryType(int winnerStrength, int loserStrength)
        {
            int strengthDifference = winnerStrength - loserStrength;

            if (strengthDifference > 20)
            {
                return Loc.En("division.major_victory");
            }
            else if (strengthDifference > 10)
            {
                return Loc.En("division.minor_victory");
            }
            else if (strengthDifference > 5)
            {
                return Loc.En("division.relative_draw_with_a_slight_edge");
            }
            else if (strengthDifference > 0)
            {
                return Loc.En("division.minor_loss_but_fought_valiantly");
            }
            else
            {
                return Loc.En("division.major_loss_and_was_heavily_outmatched");
            }
        }

        private string DetermineLossType(int winnerStrength, int loserStrength)
        {
            int strengthDifference = loserStrength - winnerStrength;

            if (strengthDifference > 20)
            {
                return Loc.En("division.major_loss_and_was_heavily_outmatched");
            }
            else if (strengthDifference > 10)
            {
                return Loc.En("division.minor_loss");
            }
            else if (strengthDifference > 5)
            {
                return Loc.En("division.relative_draw_with_a_slight_edge");
            }
            else if (strengthDifference > 0)
            {
                return Loc.En("division.minor_victory_but_struggled");
            }
            else
            {
                return Loc.En("division.major_victory");
            }
        }

        private void CalculateLosses(int loserStrength, int winnerStrength, Division loser, List<string> results)
        {
            int strengthDifference = winnerStrength - loserStrength;
            var fit = loser.Architects.Where(a => a != null && a.IsAlive && !a.Bound).ToList();
            int architectLosses = Math.Min(strengthDifference / 10, fit.Count);
            // a battle always costs the side that gave way (or both, in a draw) a few at least
            int soldierLosses = Math.Min(Math.Max(1 + Game1.GameWorld.rnd.Next(2), (strengthDifference - (architectLosses * 10)) / 3), loser.OtherSoldiers);
            if (soldierLosses <= 0 && architectLosses == 0 && fit.Count > 1 && Game1.GameWorld.rnd.Next(2) == 0)
            {
                architectLosses = 1; // all named: one of them
            }

            // the fallen leave the ranks and are buried by WarSim
            var order = fit.Where(a => a != loser.Leader).Concat(fit.Where(a => a == loser.Leader)).ToList();
            foreach (var a in order.Take(Math.Max(0, architectLosses)).ToList())
            {
                loser.Architects.Remove(a);
                loser.Fallen.Add(a);
            }
            if (architectLosses > 0)
            {
                results.Add($"{loser.Name} lost {Game1.FormatAndList(loser.Fallen.Select(a => a.Name).ToList())}.");
            }

            if (soldierLosses > 0)
            {
                loser.OtherSoldiers -= soldierLosses;
                loser.FallenOthers += soldierLosses;
                results.Add(Loc.En("division.more_of_were_killed", ("soldierLosses", soldierLosses), ("loser", loser.Name)));
            }
        }

        static void WinnerLosses(Division winner, List<string> results)
        {
            var rnd = Game1.GameWorld.rnd;
            int n = Math.Min(rnd.Next(0, 3), winner.OtherSoldiers);
            if (n > 0)
            {
                winner.OtherSoldiers -= n;
                winner.FallenOthers += n;
            }
            Architect named = null;
            var fit = winner.Architects.Where(a => a != null && a.IsAlive && !a.Bound && a != winner.Leader).OrderBy(a => a.ID).ToList();
            if (fit.Count > 0 && rnd.Next(5) == 0)
            {
                named = fit[rnd.Next(fit.Count)];
                winner.Architects.Remove(named);
                winner.Fallen.Add(named);
            }
            if (named != null)
            {
                results.Add(Loc.En("division.lost_in_the_victory", ("winner", winner.Name), ("named", named.Name), ("T", (n > 0 ? (" " + Loc.En("division.and_more", ("n", n))) : ""))));
            }
            else if (n > 0)
            {
                results.Add(Loc.En("division.lost_in_the_victory_2", ("winner", winner.Name), ("n", n)));
            }
        }
    }
}
