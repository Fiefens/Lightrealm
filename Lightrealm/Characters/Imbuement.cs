using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Imbuement
    {
        public bool IsTrigger { get; set; }
        public string ConditionOrTrigger { get; set; }
        public string BuffOrResult { get; set; }
        public int FirstPower { get; set; }
        public int SecondPower { get; set; }
        public bool IsSatisfied { get; set; }
        public bool IsActive { get; set; } = false;

        public Object Source;

        public Imbuement(bool isTrigger, string conditionOrTrigger, string buffOrResult, int firstPower, int secondPower, Object source)
        {
            IsTrigger = isTrigger;
            ConditionOrTrigger = conditionOrTrigger;
            BuffOrResult = buffOrResult;
            FirstPower = firstPower;
            SecondPower = secondPower;
            Source = source;
        }
        public Imbuement()
        {

        }

        public string GetDescription()
        {
            if (IsStrike)
            {
                string who = StrikeState switch
                {
                    "burning" => Loc.En("imbuement.a_burning_enemy"), "wet" => Loc.En("imbuement.a_soaked_enemy"), "blinded" => Loc.En("imbuement.a_blinded_enemy"), "staggered" => Loc.En("imbuement.a_destabilized_enemy"),
                    "bleeding" => Loc.En("imbuement.a_bleeding_enemy"), "downed" => Loc.En("imbuement.an_enemy_on_the_ground"), "held" => Loc.En("imbuement.a_held_enemy"), "hurting" => Loc.En("imbuement.an_enemy_in_heavy_pain"),
                    _ => Loc.En("imbuement.an_enemy"),
                };
                string what = BuffOrResult switch
                {
                    "+strike" => Loc.En("imbuement.the_strike_is_more_powerful", ("firstPower", FirstPower)),
                    "destabilize" => Loc.En("imbuement.it_destabilizes_them"),
                    "ignite" => Loc.En("imbuement.it_sets_them_alight"),
                    "bleed" => Loc.En("imbuement.it_opens_a_deeper_wound"),
                    "blind" => Loc.En("imbuement.it_dazzles_their_eyes"),
                    "drain" => Loc.En("imbuement.it_drains_energy_into_you", ("firstPower", FirstPower)),
                    "topple" => Loc.En("imbuement.it_knocks_them_off_their_feet"),
                    "barrier" => Loc.En("imbuement.you_gain_a_barrier_stack"),
                    _ => Loc.En("imbuement.something_happens"),
                };
                return $"Strike {who}: {what}.";
            }
            string conditionDescription = GetConditionDescription();
            string buffDescription = GetBuffDescription();
            if (!IsTrigger && buffDescription.Length > 0)
            {
                buffDescription = char.ToUpper(buffDescription[0]) + buffDescription.Substring(1); // (passives: no "When..." any more)
            }

            return conditionDescription + buffDescription;
        }

        // rework (2026-11-27)
        // passives no longer have conditions
        public static double Stack(IEnumerable<int> powers)
        {
            double left = 1;
            foreach (int p in powers.OrderByDescending(p => p)) left *= 1 - Math.Clamp(p, 0, 100) / 100.0;
            return (1 - left) * 100;
        }

        // the number a passive actually gives (old conditional ones halved)
        public const int RegenScale = 4;
        public static int EffectivePower(Imbuement i)
        {
            if (i == null)
            {
                return 0;
            }
            // regen: the rolled 1-2 is scaled x4
            if (i.BuffOrResult == "+regen")
            {
                return i.ConditionOrTrigger == "always" ? i.SecondPower * RegenScale : RegenScale;
            }
            if (i.ConditionOrTrigger == "always")
            {
                return i.SecondPower;
            }
            return Math.Max(1, i.SecondPower / 2);
        }

        // Strike imbuements
        public bool IsStrike => IsTrigger && ConditionOrTrigger != null && ConditionOrTrigger.StartsWith(Loc.En("object.strike"));
        public string StrikeState => IsStrike ? ConditionOrTrigger.Substring(7) : null;

        // only states one spell or move puts someone in
        public static readonly string[] StrikeStates = { "burning", "wet", "blinded", "staggered", "bleeding", "downed", "held" };
        public static readonly string[] StrikeEffects = { "+strike", "destabilize", "ignite", "bleed", "blind", "drain", "topple", "barrier" };

        // Is the struck character in this state right now?
        public static bool StateHolds(string state, Architect t) => t != null && state switch
        {
            "burning" => t.FireSeconds > 0,
            "wet" => t.WetCycles > 0,
            "blinded" => t.BlindCycles > 0,
            "staggered" => t.DestabilizedCycles > 0,
            "bleeding" => t.Bleeding > 0,   // any wound (one cut is enough)
            "downed" => t.OnGround,
            "held" => t.HoldCycles > 0,
            "hurting" => t.Pain >= 40,
            _ => false,
        };

        // A sensible strength for a strike effect (FirstPower)
        public static int RollStrikePower(string effect, SerializableRandom r) => effect switch
        {
            "+strike" => r.Next(40, 61),      // % more attack power on that strike
            "destabilize" => r.Next(50, 81),  // cycles
            "ignite" => r.Next(5, 8),         // fire seconds
            "bleed" => r.Next(6, 11),         // bleeding
            "blind" => r.Next(40, 61),        // cycles
            "drain" => r.Next(12, 21),        // energy taken (and given to you)
            _ => 1,
        };

        public string GetConditionDescription()
        {
            string description = "";
            if (IsTrigger)
            {
                // Logic for triggers
                switch (ConditionOrTrigger)
                {
                    case "onjump":
                        description = (Loc.En("imbuement.when_you_jump_over_an_attack") + " ");
                        break;
                    case "onduck":
                        description = (Loc.En("imbuement.when_you_duck_under_an_attack") + " ");
                        break;
                    case "onroll":
                        description = (Loc.En("imbuement.when_you_roll_away_from_an") + " ");
                        break;
                    case "onblock":
                        description = (Loc.En("imbuement.when_you_block_an_attack_with") + " ");
                        break;
                    case "onparry":
                        description = (Loc.En("imbuement.when_you_parry_an_attack") + " ");
                        break;
                    case "onredirect":
                        description = (Loc.En("imbuement.when_you_redirect_an_attack") + " ");
                        break;
                    case "oncast":
                        description = (Loc.En("imbuement.when_you_cast_a_spell") + " ");
                        break;
                    case "ondamage":
                        description = (Loc.En("imbuement.when_you_are_successfully_attacked") + " ");
                        break;
                    case "onattack":
                        description = (Loc.En("imbuement.when_you_successfully_attack") + " ");
                        break;
                }
            }
            else if (false)   // passives have no conditions any more
            {
                // Logic for conditions
                switch (ConditionOrTrigger)
                {
                    case "multipleenemies":
                        description = (Loc.En("imbuement.when_fighting_multiple_enemies") + " ");
                        break;
                    case "grounded":
                        description = (Loc.En("imbuement.when_on_the_ground") + " ");
                        break;
                    case "diminished":
                        description = (Loc.En("imbuement.when_energy_is_below", ("firstPower", FirstPower)) + " ");
                        break;
                    case "lowlight":
                        description = (Loc.En("imbuement.when_in_low_light") + " ");
                        break;
                    case "stagnant":
                        description = (Loc.En("imbuement.when_you_have_spent_5_seconds") + " ");
                        break;
                    case "maxenergy":
                        description = (Loc.En("imbuement.when_energy_is_maxed") + " ");
                        break;
                }
            }
            return description;
        }

        private string GetBuffDescription()
        {
            string description = "";
            if (IsTrigger)
            {
                switch (BuffOrResult)
                {
                    case "barrier":
                        description = Loc.En("imbuement.generate_a_barrier_stack");
                        break;
                    case "projectile":
                        description = Loc.En("imbuement.fire_a_bolt_at_the_nearest");
                        break;
                    case "ignite":
                        description = Loc.En("imbuement.ignite_the_nearest_hostile");
                        break;
                    case "destabilize":
                        description = Loc.En("imbuement.destabilize_the_nearest_hostile");
                        break;
                    case "dismiss":
                        description = Loc.En("imbuement.gain_dismissal_for_three_seconds");
                        break;
                }
            }
            else
            {
                switch (BuffOrResult)
                {
                    case "+attack":
                        description = Loc.En("imbuement.increase_attack_power_by", ("effectivePower", EffectivePower(this)));
                        break;
                    case "+shield":
                        description = Loc.En("imbuement.increase_shield_effectiveness_by", ("effectivePower", EffectivePower(this)));
                        break;
                    case "+dodge":
                        description = Loc.En("imbuement.increase_duck_jump_and_roll_chance", ("effectivePower", EffectivePower(this)));
                        break;
                    case "+weaponreaction":
                        description = Loc.En("imbuement.increase_parry_and_redirection_chance_by", ("effectivePower", EffectivePower(this)));
                        break;
                    case "+bashpierce":
                        description = Loc.En("imbuement.increase_bashing_and_piercing_resistance_by", ("effectivePower", EffectivePower(this)));
                        break;
                    case "+slashthrash":
                        description = Loc.En("imbuement.increase_slashing_and_thrashing_resistance_by", ("effectivePower", EffectivePower(this)));
                        break;
                    case "+stealth":
                        description = Loc.En("imbuement.become_slightly_harder_to_see_and");
                        break;
                    case "+regen":
                        description = Loc.En("imbuement.regenerate_energy_every_3_seconds", ("effectivePower", EffectivePower(this)));
                        break;
                }
            }
            return description;
        }
    }
}
