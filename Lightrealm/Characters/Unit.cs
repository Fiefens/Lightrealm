using Lightrealm;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Unit : Entity
    {
        [System.Runtime.Serialization.OptionalField] public int VesselDamage;
        private int _regionId;

        public bool AllowsReplacement = false;

        public Region Region;

        public static Dictionary<string, List<string>> BiomeToIntrigue = new Dictionary<string, List<string>>
                            {
                                {"desert", new List<string>
                                    {
                                        Loc.En("unit.shifting_shadows_catch_your_eye_in"),
                                        Loc.En("unit.faint_noises_carry_on_the_desert"),
                                        Loc.En("unit.an_unseen_presence_appears_across_the"),
                                        Loc.En("unit.someone_is_following_you_or_could"),
                                        Loc.En("unit.you_see_something_over_a_nearby")
                                    }
                                },
                                {"forest", new List<string>
                                    {
                                        Loc.En("unit.something_is_stirring_among_the_trees"),
                                        Loc.En("unit.something_is_passing_through_the_depths"),
                                        Loc.En("unit.a_rustle_in_the_leaves_hints"),
                                        Loc.En("unit.you_see_something_beyond_the_treeline"),
                                        Loc.En("unit.something_moves_beyond_the_forest")
                                    }
                                },
                                {"lightforest", new List<string>
                                    {
                                        Loc.En("unit.something_is_stirring_among_the_trees"),
                                        Loc.En("unit.something_is_passing_through_the_depths"),
                                        Loc.En("unit.a_rustle_in_the_leaves_hints"),
                                        Loc.En("unit.you_see_something_beyond_the_treeline"),
                                        Loc.En("unit.something_moves_beyond_the_forest")
                                    }
                                },
                                {"mountain", new List<string>
                                    {
                                        Loc.En("unit.echoes_of_distant_footsteps_reverberate_through"),
                                        Loc.En("unit.silhouettes_move_along_the_mountainous_horizon"),
                                        Loc.En("unit.you_hear_echoes_over_a_nearby"),
                                        Loc.En("unit.you_see_the_sun_reflect_off"),
                                        Loc.En("unit.you_spy_something_from_the_craggy")
                                    }
                                },
                                {"plains", new List<string>
                                    {
                                        Loc.En("unit.the_vast_fields_seem_alive_with"),
                                        Loc.En("unit.whispers_of_something_unseen_ride_on"),
                                        Loc.En("unit.a_distant_call_echoes_across_the"),
                                        Loc.En("unit.something_can_be_seen_from_afar"),
                                        Loc.En("unit.the_horizon_beckons_promising_secrets_yet")
                                    }
                                },
                                {"snowpeak", new List<string>
                                    {
                                        Loc.En("unit.shadows_dance_in_the_snow_capped"),
                                        Loc.En("unit.you_see_footprints_you_might_be"),
                                        Loc.En("unit.unnatural_noises_echo_through_the_frozen"),
                                        Loc.En("unit.the_icy_heights_conceal_something_from"),
                                        Loc.En("unit.the_wind_whispers_with_noise_of")
                                    }
                                },
                                {"taiga", new List<string>
                                    {
                                        Loc.En("unit.the_piney_air_whispers_of_hidden"),
                                        Loc.En("unit.tracks_lead_into_the_depths_of"),
                                        Loc.En("unit.distant_calls_hint_at_the_unknown"),
                                        Loc.En("unit.the_taiga_conceals_potential_friend_or"),
                                        Loc.En("unit.something_is_behind_you_breathing_from")
                                    }
                                },
                                {"tundra", new List<string>
                                    {
                                        Loc.En("unit.the_frozen_winds_carry_tales_of"),
                                        Loc.En("unit.footprints_in_the_snow_reveal_a"),
                                        Loc.En("unit.the_icy_plains_seem_to_conceal"),
                                        Loc.En("unit.the_silence_of_the_tundra_is"),
                                        Loc.En("unit.something_ahead_breaks_the_flatness_of")
                                    }
                                },
                                {"ocean", new List<string>
                                    {
                                        Loc.En("unit.a_dark_ship_looms_on_the"),
                                        Loc.En("unit.the_sound_of_creaking_wood_and"),
                                        Loc.En("unit.a_shadowy_vessel_cuts_through_the"),
                                        Loc.En("unit.distant_noises_echo_across_the_open"),
                                        Loc.En("unit.a_flag_is_spotted_in_the")
                                    }
                                },
                                {"ethereal", new List<string>
                                    {
                                        Loc.En("unit.something_is_hiding_in_this_disaster")
                                    }
                                }
                            };

        public string Type { get; set; }

        public Location TargetLocation = null;
        public Region WanderRegion = null;

        public int TravelPoints = 0;

        public string Info { get; set; }
        public string Intrigue { get; set; }

        public EntityList<Architect> UnitArchitects { get; set; } = new EntityList<Architect>();

        public int Luminosity { get; set; } = 0;

        public bool HasDestination = false;

        public Unit(Region region, bool HasDestinat, string type, EntityList<Architect> Architects, Location targetLocation = null)
        {
            Region = region;
            Name = Naming.Unique(Game1.GameWorld, Naming.Kind.Squad, this, Game1.GameWorld.rnd);
            Type = type;

            HasDestination = HasDestinat;

            foreach(Architect a in Architects)
            {
                a.Unit = this;
            }

            TargetLocation = targetLocation;

            UnitArchitects = Architects;

            switch (Type)
            {
                case Pirates.UnitType:
                    Info = new List<string>() { Loc.En("unit.pirate_ship_rides_the_swell"), Loc.En("unit.black_sails_on_the_water"), Loc.En("unit.pirate_crew_hails_you") }[Game1.GameWorld.rnd.Next(0, 3)];
                    break;
                case "bandits":
                    Info = new List<string>() { Loc.En("unit.you_happen_upon_a_group_of"), Loc.En("unit.you_spot_a_gang_of_bandits"), Loc.En("unit.you_hear_some_mumbling_and_sight") }[Game1.GameWorld.rnd.Next(0, 3)];
                    break;
                case "shadebeast":
                    Info = new List<string>() { Loc.En("unit.a_corrupted_hulk_of_rotting_matter"), Loc.En("unit.as_the_sun_sets_you_spy"), Loc.En("unit.ahead_of_you_stands_a_dark") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for shadebeast
                    break;
                case "construct":
                    Info = new List<string>() { Loc.En("unit.some_sort_of_powerful_mechanical_creature"), Loc.En("unit.some_magical_powerful_mysterious_construct_marches"), Loc.En("unit.before_you_is_a_mysterious_construct") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for construct
                    break;
                case "wildcreatures":
                    Info = new List<string>() { Loc.En("unit.you_hear_some_creatures_rustling_in"), Loc.En("unit.you_hear_a_distant_noise_sounds"), Loc.En("unit.you_hear_some_kind_of_wild") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for wildcreatures
                    break;
                case "traders":
                    Info = new List<string>() { Loc.En("unit.you_see_some_traders_traveling_a"), (Loc.En("unit.some_sort_of_merchant_or_maybe") + " ") + Door.OrthogonalDoorDirections[Game1.GameWorld.rnd.Next(4)] + ".", Loc.En("unit.a_group_of_traders_emerges_from") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for traders
                    break;
                case "vagabond":
                    Info = new List<string>() { Loc.En("unit.a_lonely_traveler_seems_to_be"), Loc.En("unit.a_vagabond_walks_alone_their_intentions"), Loc.En("unit.before_you_is_a_solitary_wanderer") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for vagabond
                    break;
                case "adventurer":
                    Info = new List<string>() { Loc.En("unit.you_cross_paths_with_someone_who"), Loc.En("unit.a_well_prepared_traveler_stands_before"), Loc.En("unit.you_see_a_traveler_who_appears") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for adventurer
                    break;
                case "shiba":
                    Info = new List<string>() { Loc.En("unit.a_fluffy_four_legged_creature_is"), Loc.En("unit.a_beautiful_creature_wanders_this_area"), Loc.En("unit.you_see_both_a_lovely_creature") }[Game1.GameWorld.rnd.Next(0, 3)];
                    // Code for adventurer
                    break;
                case "priest":
                    Info = new List<string>() { Loc.En("unit.a_lone_traveler_in_religious_clothing"), Loc.En("unit.a_priestly_figure_approaches_a_glint"), Loc.En("unit.in_religious_attire_a_lone_priest") }[Game1.GameWorld.rnd.Next(0, 3)];
                    break;
                // Code for priest
                case "colossal":
                    Info = new List<string>() { (Loc.En("unit.you_had_only_heard_of_the") + " ") + UnitArchitects[0].Race.Name + " " + UnitArchitects[0].Name + Loc.En("unit.but_it_stands_before_you_now"), (Loc.En("unit.that_that_is_a_big") + " ") + UnitArchitects[0].Race.Name + (Loc.En("unit.you_ve_heard_of") + " ") + UnitArchitects[0].Name + (" " + Loc.En("unit.before_but_seeing_it_is_different")), }[Game1.GameWorld.rnd.Next(0, 2)];
                    break;
                default:
                    Info = Loc.En("unit.an_unknown_traveler_stands_before_you");
                    break;
            }

            Intrigue = BiomeToIntrigue[region.Biome][Game1.GameWorld.rnd.Next(BiomeToIntrigue[region.Biome].Count())];
        }

        public Unit()
        {

        }
    }
}
