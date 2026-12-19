using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class PathForge
    {
        public const decimal TemperCost = 8, MoveCost = 5;
        public const int TemperCycles = 600, CopyFragments = 10, ReforgeCap = 3, MaxColumns = 15, HitMemoryCycles = 600;
        public const double TemperBonus = 0.05, LevelBonus = 0.015;
        public static readonly Color ForgeColor = new Color(235, 130, 60);
        static World W => Game1.GameWorld;

        // damage (Game1.CalculatePowerButAlsoDoAttack)
        public static bool Tempered(Object o) => o != null && o.TemperUntilCycle > 0 && W != null && W.Cycle < o.TemperUntilCycle;

        public static double DamageMultiplier(Object weapon)
        {
            if (weapon == null)
            {
                return 1;
            }
            double m = 1;
            if (Tempered(weapon))
            {
                m *= 1 + TemperBonus;
            }
            if (weapon.ItemLevel > 0)
            {
                m *= 1 + LevelBonus * weapon.ItemLevel;
            }
            return m;
        }

        // A blow landed on
        public static void NoteHit(Architect target, Architect attacker, Object weapon)
        {
            if (target == null || weapon == null || W == null)
            {
                return;
            }
            target.ForgeLastWeaponId = weapon.ID;
            target.ForgeLastAttackerId = attacker?.ID ?? 0;
            target.ForgeLastHitCycle = W.Cycle;
        }

        // LVL 2 temper
        public static Object ForgeHere(Architect a) => (a?.Room != null ? a.Room.Objects : a?.Block?.Objects)?.FirstOrDefault(o => o != null && o.Type == "forge");

        public static bool Temper(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfForgeLevel, 2))
            {
                return false;
            }
            Object w = subject as Object;
            if (w == null)
            {
                w = a.MainHeldObject?.IsWeapon == true ? a.MainHeldObject : a.OffHeldObject?.IsWeapon == true ? a.OffHeldObject : null;
            }
            if (w == null || w.IsBodyPart || !w.IsWeapon || (w != a.MainHeldObject && w != a.OffHeldObject))
            {
                PathUtil.Say(Loc.S("path_forge.you_need_a_weapon_in_your"), Color.Yellow);
                return false;
            }
            var forge = ForgeHere(a);
            if (!PathCosts.Spend(a, TemperCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 10);
            w.TemperUntilCycle = W.Cycle + TemperCycles;
            bool mend = false;
            PathUtil.Tell(a, Loc.S("path_forge.works_the_edge_of_sparks_fly", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(w))), ForgeColor, a, w);
            if (forge != null)
            {
                if (!w.CanRestoreIntegrity)
                {
                    PathUtil.Tell(a, Loc.S("path_forge.the_forge_s_heat_slides_off", ("value", PathUtil.N(w))), Color.LightSteelBlue, w);
                }
                else
                {
                    mend = true;
                    if (w.Integrity < 100)
                    {
                        w.Integrity = 100;
                        PathUtil.Tell(a, Loc.S("path_forge.at_the_forge_is_made_whole", ("value", PathUtil.N(w))), ForgeColor, w);
                    }
                }
            }
            Fx.DiamondFx.Passive(mend ? "tempermend" : "temper", a, forge);
            return true;
        }

        // LVL 4 Artisan's Blessing
        public static void OnCrafted(Architect who, Object o)
        {
            if (who == null || o == null || who.PathOfForgeLevel < 4 || !o.IsWeapon)
            {
                return;
            }
            o.ItemLevel = 1;
            o.BlessedById = who.ID;
            o.BlessedByName = who.Name;
            PathUtil.Tell(who, Loc.S("path_forge.sets_a_maker_s_mark_into", ("value", Game1.Capitalize(PathUtil.N(who))), ("value2", PathUtil.N(o))), ForgeColor, who, o);
            Fx.DiamondFx.Passive("forgebless", who, o);
        }

        // examine / item card line for a blessed item (null if it isn't)
        public static string BlessLine(Object o)
        {
            if (o == null || o.ItemLevel <= 0)
            {
                return null;
            }
            string by = o.BlessedByName ?? Entity.EntityGetOrNull<Architect>(o.BlessedById)?.Name ?? Loc.En("path_forge.an_unknown_smith");
            return Loc.En("path_forge.blessed_level_made_by", ("itemLevel", o.ItemLevel), ("by", by));
        }

        public static void OnKilled(Architect dead)
        {
            if (dead == null || W == null || dead.IsIllusion || dead.ForgeLastWeaponId == 0)
            {
                return;
            }
            int wid = dead.ForgeLastWeaponId;
            dead.ForgeLastWeaponId = 0;
            if (W.Cycle - dead.ForgeLastHitCycle > HitMemoryCycles)
            {
                return;
            }
            var w = Entity.EntityGetOrNull<Object>(wid);
            if (w == null || w.ItemLevel <= 0 || dead.Level <= w.ItemLevel)
            {
                return;
            }
            w.ItemLevel++;
            var by = Entity.EntityGetOrNull<Architect>(dead.ForgeLastAttackerId);
            var teller = by ?? dead;
            PathUtil.Tell(teller, Loc.S("path_forge.flares_in_the_forge_light_of", ("value", Game1.Capitalize(PathUtil.N(w))), ("item_level", w.ItemLevel)), ForgeColor, w);
            Fx.DiamondFx.Passive("forgelevel", teller, w);
        }

        // LVL 6/8 reforge
        // everything the architect carries: pack, worn, held (no body parts)
        public static List<Object> Carried(Architect a)
        {
            if (a == null)
            {
                return new List<Object>();
            }
            return a.Inventory.Concat(a.Clothing).Concat(new[] { a.MainHeldObject, a.OffHeldObject })
                .Where(o => o != null && !o.IsBodyPart).Distinct().ToList();
        }

        public static bool Carries(Architect a, Object o) => o != null && (o == a?.ImbuementStore || Carried(a).Contains(o));

        // LVL 6 imbuement store (planning doc)
        // How many imbuements the forger's store holds
        public const int StoreCap = 5;
        public static bool IsStore(Architect a, Object o) => o != null && a?.ImbuementStore == o;
        // Room for
        public static int CapOf(Architect a, Object dst) => IsStore(a, dst) ? StoreCap : ReforgeCap;

        public static Object EnsureStore(Architect a)
        {
            if (a == null || a.PathOfForgeLevel < 6)
            {
                return null;
            }
            if (a.ImbuementStore == null)
            {
                a.ImbuementStore = new Object("imbuement store", "imbuement store", new EntityList<Material> { W.Energy }, a);
            }
            return a.ImbuementStore;
        }

        public static List<Object> Imbued(Architect a) => Carried(a).Where(o => o.Imbuements.Count > 0).Take(MaxColumns).ToList();

        public static bool Reforge(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfForgeLevel, 6))
            {
                return false;
            }
            var store = EnsureStore(a);
            if (Imbued(a).Count == 0 && (store == null || store.Imbuements.Count == 0))
            {
                PathUtil.Say(Loc.S("path_forge.nothing_you_carry_is_imbued"), Color.Yellow);
                return false;
            }
            if (MultiplayerGame.IsMine(a))
            {
                ReforgeScreen.Open(a);
            }
            return true;
        }
        static bool IsFragment(Object o) => o != null && o.Type == "fragment" && o.Name == null && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;
        static bool IsPrism(Object o) => o != null && o.Type == "prism" && o.Name == null && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;
        public static int FragmentWorth(Architect a) => a.Inventory.Count(IsFragment) + a.Inventory.Count(IsPrism) * 50;

        public static string Refusal(Architect a, string op, Object src, int index, Object dst)
        {
            if (a == null || !a.IsAlive)
            {
                return Loc.En("path_forge.you_can_t_do_that_now");
            }
            int need = op == "move" ? 6 : 8;
            if (a.PathOfForgeLevel < need)
            {
                return Loc.En("path_forge.you_don_t_know_how_to");
            }
            if (!Carries(a, src) || index < 0 || index >= src.Imbuements.Count)
            {
                return Loc.En("path_forge.you_don_t_have_that_imbuement");
            }
            if (op == "delete")
            {
                return null;
            }
            if (!Carries(a, dst))
            {
                return Loc.En("path_forge.you_must_hold_the_item_yourself");
            }
            if (dst == src)
            {
                return Loc.En("path_forge.it_s_already_there");
            }
            if (IsStore(a, dst) && op == "copy")
            {
                return Loc.En("path_forge.only_moved_imbuements_go_into_your");
            }
            if (dst.Imbuements.Count >= CapOf(a, dst))
            {
                return IsStore(a, dst) ? Loc.En("path_forge.your_store_holds_imbuements", ("storeCap", StoreCap)) : Loc.En("path_forge.a_reforger_can_t_give_an", ("reforgeCap", ReforgeCap));
            }
            if (op == "move" && a.Energy < PathCosts.Adjusted(a, MoveCost))
            {
                return Loc.En("path_forge.not_enough_energy");
            }
            if (op == "copy" && FragmentWorth(a) < CopyFragments)
            {
                return Loc.En("path_forge.copying_costs_fragments_2", ("copyFragments", CopyFragments));
            }
            return null;
        }

        public static bool ApplyOp(Architect a, string op, int fromId, int index, int toId)
        {
            var src = a?.ImbuementStore != null && fromId == a.ImbuementStore.ID ? a.ImbuementStore : Entity.EntityGetOrNull<Object>(fromId);
            var dst = a?.ImbuementStore != null && toId == a.ImbuementStore.ID ? a.ImbuementStore : Entity.EntityGetOrNull<Object>(toId);
            return op switch
            {
                "move" => Move(a, src, index, dst),
                "copy" => Copy(a, src, index, dst),
                "delete" => Delete(a, src, index),
                _ => false,
            };
        }

        public static bool Move(Architect a, Object src, int index, Object dst)
        {
            if (Refusal(a, "move", src, index, dst) is string why)
            {
                PathUtil.Say(why, Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, MoveCost))
            {
                return false;
            }
            var imb = src.Imbuements[index];
            src.Imbuements.RemoveAt(index);
            imb.Source = dst;
            if (IsStore(a, dst))
            {
                imb.IsActive = false; // stored: inert until it's moved onto an item
            }
            dst.Imbuements.Add(imb);
            Changed(a);
            PathUtil.Tell(a, Loc.S("path_forge.draws_an_imbuement_out_of_and", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(src)), ("value3", PathUtil.N(dst))), ForgeColor, src, dst);
            return true;
        }

        public static bool Copy(Architect a, Object src, int index, Object dst)
        {
            if (Refusal(a, "copy", src, index, dst) is string why)
            {
                PathUtil.Say(why, Color.Yellow);
                return false;
            }
            a.RunFragmentCheck();   // prisms break into fragments if needed
            var pay = a.Inventory.Where(IsFragment).Take(CopyFragments).ToList();
            if (pay.Count < CopyFragments)
            {
                PathUtil.Say(Loc.S("path_forge.copying_costs_fragments", ("copy_fragments", CopyFragments)), Color.Yellow);
                return false;
            }
            foreach (var f in pay) { a.Inventory.Remove(f); Game1.ObjectsToDeleteOnUnload.Add(f); }
            var s = src.Imbuements[index];
            dst.Imbuements.Add(new Imbuement(s.IsTrigger, s.ConditionOrTrigger, s.BuffOrResult, s.FirstPower, s.SecondPower, dst) { IsActive = false });
            Changed(a);
            PathUtil.Tell(a, Loc.S("path_forge.spends_fragments_and_casts_a_copy", ("value", Game1.Capitalize(PathUtil.N(a))), ("copy_fragments", CopyFragments), ("value2", PathUtil.N(src)), ("value3", PathUtil.N(dst))), ForgeColor, src, dst);
            return true;
        }

        public static bool Delete(Architect a, Object src, int index)
        {
            if (Refusal(a, "delete", src, index, null) is string why)
            {
                PathUtil.Say(why, Color.Yellow);
                return false;
            }
            src.Imbuements.RemoveAt(index);
            Changed(a);
            PathUtil.Tell(a, Loc.S("path_forge.breaks_an_imbuement_out_of_it", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(src))), ForgeColor, src);
            return true;
        }

        static void Changed(Architect a)
        {
            a.ImbueEdits++;
            Refresh(a);
        }

        public static void Refresh(Architect a)
        {
            var all = new List<Imbuement>();
            foreach (var o in a.Clothing)
            {
                if (o != null)
                {
                    all.AddRange(o.Imbuements);
                }
            }
            foreach (var o in a.Inventory)
            {
                if (o != null && !o.IsWearable)
                {
                    all.AddRange(o.Imbuements);
                }
            }
            if (a.OffHeldObject != null)
            {
                all.AddRange(a.OffHeldObject.Imbuements);
            }
            if (a.MainHeldObject != null)
            {
                all.AddRange(a.MainHeldObject.Imbuements);
            }
            a.AllImbuements = all;
            a.RememberImbuedItems();
            a.ApplyImbuementCap();
        }
    }
}
