using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class ArenaBooks
    {
        public static readonly (string Title, string Text)[] Books =
        {
            (Loc.En("arena_books.a_primer_on_potions"),
             (Loc.En("arena_books.potions_are_small_glass_vials_each") + " ") +
             (Loc.En("arena_books.drinking_a_kind_that_is_already") + " ") +
             (Loc.En("arena_books.each_one_shows_as_a_coloured") + " ") +
             string.Join(" ", Potion.Kinds.Select(k => $"{char.ToUpper(k[0]) + k.Substring(1)}: {Potion.Effect(k).ToLower()}."))),

            (Loc.En("arena_books.mending_in_the_thick_of_it"),
             (Loc.En("arena_books.salves_ease_35_pain_slow_bleeding") + " ") +
             (Loc.En("arena_books.vitalium_vials_restore_energy_50_at") + " ") +
             Loc.En("arena_books.exposes_the_hand_and_arm_that")),

            (Loc.En("arena_books.on_reactions"),
             (Loc.En("arena_books.when_you_are_attacked_you_choose") + " ") +
             (Loc.En("arena_books.redirect_turns_it_aside_disarm_tries") + " ") +
             Loc.En("arena_books.your_weapon_your_stats_and_some")),

            (Loc.En("arena_books.exposure_and_the_strike"),
             (Loc.En("arena_books.every_body_part_has_an_exposure") + " ") +
             (Loc.En("arena_books.and_the_exposure_chart_below_your") + " ") +
             Loc.En("arena_books.onto_the_body_part_you_want")),

            (Loc.En("arena_books.conditions"),
             (Loc.En("arena_books.bleeding_drains_energy_until_it_stops") + " ") +
             (Loc.En("arena_books.poorly_on_fire_you_don_t") + " ") +
             Loc.En("arena_books.basic_attacks_at_a_random_body")),

            (Loc.En("arena_books.shoving_and_throwing"),
             (Loc.En("arena_books.a_shove_costs_4_energy_and") + " ") +
             (Loc.En("arena_books.2_places_3_with_strength_6") + " ") +
             Loc.En("arena_books.at_range_and_can_be_dodged")),

            (Loc.En("arena_books.grenades"),
             (Loc.En("arena_books.a_lightning_grenade_knocks_everyone_where") + " ") +
             (Loc.En("arena_books.portal_that_swallows_everyone_and_everything") + " ") +
             Loc.En("arena_books.throw_like_any_other_item_they")),

            (Loc.En("arena_books.mercy"),
             (Loc.En("arena_books.a_beaten_foe_may_offer_to") + " ") +
             (Loc.En("arena_books.someone_who_yields_throws_down_their") + " ") +
             Loc.En("arena_books.no_second_surrender_pick_things_up")),

            (Loc.En("arena_books.imbuements"),
             (Loc.En("arena_books.imbued_items_carry_powers_only_so") + " ") +
             Loc.En("arena_books.you_want_on_from_the_item")),

            (Loc.En("arena_books.invocation_consoles"),
             (Loc.En("arena_books.an_invocation_console_holds_one_invocation") + " ") +
             Loc.En("arena_books.and_guarded")),
        };

        // the books, ready to put on a block
        public static IEnumerable<Object> Make(World w)
        {
            foreach (var (title, text) in Books)
            {
                var o = new Object(title, "book", new EntityList<Material>() { w.Cloths[0] }, null);
                o.LetterContent = new Letter(null, null, new TextStorage(text, Color.LightBlue, new EntityList<Entity>()), false);
                yield return o;
            }
        }

        // every potion kind
        public static IEnumerable<Object> Potions(World w, int each) => Potion.Kinds.SelectMany(k => Enumerable.Range(0, each).Select(_ => Potion.Make(w, k)));
    }
}
