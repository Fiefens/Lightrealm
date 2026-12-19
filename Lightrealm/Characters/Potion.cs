using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class Potion
    {
        public static readonly string[] Kinds =
        {
            "potion of might",       // +25% attack power
            "potion of stoneskin",   // +20% resistance to every kind of damage
            "potion of swiftness",   // +25% duck, jump and roll chance
            "potion of vigor",       // +2 energy every 3 seconds
            "potion of shadows",     // much harder to see and target
            "potion of mending",     // bleeding slows and stops
            "potion of deflection",  // +25% parry and redirection chance
        };

        public static bool Is(Object o) => o != null && IsKind(o.Type);
        public static bool IsKind(string type) => type != null && (Array.IndexOf(Kinds, type) >= 0 || Array.IndexOf(ExtraPlaces.CultKinds, type) >= 0 || type == ExtraPlaces.GroveKind);
        public static IEnumerable<string> AllKinds => Kinds.Concat(ExtraPlaces.CultKinds).Append(ExtraPlaces.GroveKind);

        static readonly Dictionary<string, (string Id, string En)> Effects = new()
        {
            ["potion of might"] = ("potion.effect_might", Loc.En("potion.effect_might")),
            ["potion of stoneskin"] = ("potion.effect_stoneskin", Loc.En("potion.effect_stoneskin")),
            ["potion of swiftness"] = ("potion.effect_swiftness", Loc.En("potion.effect_swiftness")),
            ["potion of vigor"] = ("potion.effect_vigor", Loc.En("potion.effect_vigor")),
            ["potion of shadows"] = ("potion.effect_shadows", Loc.En("potion.effect_shadows")),
            ["potion of mending"] = ("potion.effect_mending", Loc.En("potion.effect_mending")),
            ["potion of deflection"] = ("potion.effect_deflection", Loc.En("potion.effect_deflection")),
            ["elixir of fervor"] = ("potion.effect_fervor", Loc.En("potion.effect_fervor")),
            ["elixir of the unseen"] = ("potion.effect_unseen", Loc.En("potion.effect_unseen")),
            ["elixir of iron faith"] = ("potion.effect_ironfaith", Loc.En("potion.effect_ironfaith")),
            ["potion of the grove"] = ("potion.effect_grove", Loc.En("potion.effect_grove")),
        };

        public static string Effect(string kind) => Effects.TryGetValue(kind ?? "", out var e) ? e.En : Loc.En("potion.effect_unknown");
        // What it does, translated (the HUD's hover text)
        public static string EffectText(string kind) => Effects.TryGetValue(kind ?? "", out var e) ? Loc.T(e.Id) : Loc.T("potion.effect_unknown");

        // each kind's colour for the active-potion marks on the HUD (PathHud)
        public static Color Tint(string kind) => kind switch
        {
            "potion of might" => new Color(230, 90, 70),
            "potion of stoneskin" => new Color(170, 160, 140),
            "potion of swiftness" => new Color(120, 230, 140),
            "potion of vigor" => new Color(250, 210, 90),
            "potion of shadows" => new Color(130, 100, 200),
            "potion of mending" => new Color(240, 130, 170),
            "potion of deflection" => new Color(110, 180, 250),
            "elixir of fervor" => new Color(255, 120, 40),
            "elixir of the unseen" => new Color(80, 60, 140),
            "elixir of iron faith" => new Color(220, 220, 240),
            "potion of the grove" => new Color(90, 200, 80),
            _ => Color.MediumPurple,
        };

        public static LocString EffectS(string kind) => Effects.TryGetValue(kind ?? "", out var e) ? Loc.S(e.Id) : Loc.S("potion.effect_unknown");

        public static string Description(string kind) => Loc.En("potion.a_small_glass_potion_until_you", ("effect", Effect(kind)));

        public static Object Make(World w, string kind = null)
        {
            kind ??= Kinds[w.rnd.Next(Kinds.Length)];
            return new Object(null, kind, new EntityList<Material> { w.Glass }, null);
        }

        // Drink it: the power lasts until the drinker leaves this district
        public static void Drink(Architect a, Object potion)
        {
            if (a == null || potion == null)
            {
                return;
            }
            a.PotionEffects ??= new List<string>();
            if (a.District != null && a.PotionDistrictId != a.District.ID)
            {
                a.PotionEffects.Clear();
            }
            a.PotionDistrictId = a.District?.ID ?? -1;
            a.CooldownCycles += (int)Math.Round(10 * a.Speed);
            a.Animate("consume");
            Game1.SFX.Add(Game1.Apply);
            if (a.PotionEffects.Contains(potion.Type))
            {
                a.AnnounceToParty(Loc.S("potion.already_active", ("name", Game1.Capitalize(a.ReferredToNames[0])), ("type", potion.Type)), Color.Yellow, new EntityList<Entity>() { a });
                return;
            }
            a.PotionEffects.Add(potion.Type);
            FightLog.Drank(a, potion.Type);   // death recap: drunk at the door or not
            a.AnnounceToParty(Loc.S("potion.drink", ("name", Game1.Capitalize(a.ReferredToNames[0])), ("type", potion.Type), ("effect", EffectS(potion.Type))), Color.MediumPurple, new EntityList<Entity>() { a });
            Fx.DiamondFx.Passive("abjuration", a);
        }

        public static void Apply(Architect a)
        {
            if (a.PotionEffects == null || a.PotionEffects.Count == 0)
            {
                return;
            }
            if (a.District == null || a.District.ID != a.PotionDistrictId || !a.IsAlive)
            {
                a.PotionEffects.Clear();
                a.PotionDistrictId = -1;
                if (a.IsAlive)
                {
                    a.AnnounceToParty(Loc.S("potion.wears_off", ("name", Game1.Capitalize(a.ReferredToNames[0]))), Color.Gray, new EntityList<Entity>() { a });
                }
                return;
            }
            foreach (var k in a.PotionEffects)
            {
                switch (k)
                {
                    case "potion of might": a.ExtraAttackPowerPercentage *= 1.25; break;
                    case "potion of stoneskin":
                        a.ExtraBashingResistancePercentage *= 1.2; a.ExtraPiercingResistancePercentage *= 1.2;
                        a.ExtraSlashingResistancePercentage *= 1.2; a.ExtraThrashingResistancePercentage *= 1.2;
                        break;
                    case "potion of swiftness": a.ExtraDodgeChancePercentage *= 1.25; break;
                    case "potion of vigor": a.PassiveRegen += 2; break;   // (was 3: playtest 11-29)
                    case "potion of shadows": a.ExtraStealth += 10; break;
                    case "potion of mending":
                        // a point of bleeding closes every 2 seconds
                        if (a.Bleeding > 0 && ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 20 == 0)
                        {
                            a.Bleeding = Math.Max(0, a.Bleeding - 1);
                        }
                        break;
                    case "potion of deflection": a.ExtraWeaponReactionChancePercentage *= 1.25; break;
                    default: ExtraPlaces.ApplyPotion(a, k); break;   // the monastery elixirs, the grove potion
                }
            }
        }

    }
}
