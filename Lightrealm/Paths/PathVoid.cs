using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class PathVoid
    {
        public const decimal OpenCost = 8, EjectCost = 6, DevourCost = 20, DisgorgeCost = 5, TravelCost = 15;
        public const int Lifetime = 1800, EatPercent = 30, DisgorgeUnconscious = 200;
        static Color VoidColor => new Color(150, 90, 220);
        static World W => Game1.GameWorld;

        public static bool Closing;
        static readonly List<Object> _expired = new List<Object>();

        public static bool IsVoid(Entity e) => e is Object o && o.Type == "void";

        public static List<Object> VoidsOf(Architect a)
        {
            if (a == null)
            {
                return new List<Object>();
            }
            a.Voids ??= new EntityList<Object>();
            a.Voids.RemoveMissing();
            return a.Voids.Where(v => v != null).ToList();
        }

        static void Init(Architect a)
        {
            a.VoidItems ??= new EntityList<Object>();
            a.VoidCharges ??= new List<string>();
            a.VoidHeldIds ??= new List<int>();
            a.VoidOrder ??= new List<string>();
        }

        public static Block BlockOf(Object v) => v?.Room?.Structure?.Block ?? v?.Block;

        public static Object VoidHere(Architect a)
        {
            if (a == null || a.Block == null)
            {
                return null;
            }
            return VoidsOf(a).FirstOrDefault(v => a.Room != null ? v.Room == a.Room : (v.Room == null && v.Block == a.Block));
        }

        public static string PlaceName(Object v)
        {
            var b = BlockOf(v);
            var loc = b?.District?.Location;
            string s = (loc?.Name ?? "somewhere") + (b?.District != null ? ", " + b.District.Name : "") + (b != null ? $" (block {b.X},{b.Z})" : "");
            if (v?.Room != null)
            {
                s += (Loc.En("journey_kit.in") + " ") + (v.Room.Structure?.Name ?? v.Room.Structure?.Type ?? Loc.En("path_void.a_building")) + (string.IsNullOrEmpty(v.Room.Name) ? "" : " - " + v.Room.Name);
            }
            return s;
        }

        static void Sfx(Architect a, Microsoft.Xna.Framework.Audio.SoundEffect s)
        {
            if (s != null && W.GamePlayerAssociation.ActiveParty.Architects.Any(p => p.Block == a.Block && p.Room == a.Room))
            {
                Game1.SFX.Add(s);
            }
        }

        static bool NeedVoidHere(Architect a, out Object v)
        {
            v = VoidHere(a);
            if (v != null)
            {
                return true;
            }
            PathUtil.Say(Loc.S("path_void.you_have_no_void_here"), Color.Yellow);
            return false;
        }

        // commands routed here
        public static string Reroute(Architect a, string id, List<Entity> subjects, string original)
        {
            if (id == null || subjects == null)
            {
                return id;
            }
            if (id == "consume" && (original ?? "").TrimStart().StartsWith("devour", StringComparison.OrdinalIgnoreCase) && subjects.FirstOrDefault() is Architect)
            {
                return "devour";
            }
            if (!subjects.Any(IsVoid))
            {
                return id;
            }
            switch (id)
            {
                case "place_item_in": return "put_in_void";
                case "take_item_from": return "take_from_void";
                case "pick_up_item": return subjects.Count(s => !IsVoid(s) && s is Object) > 0 && a != null && subjects.OfType<Object>().Any(o => a.VoidItems?.Contains(o) == true) ? "take_from_void" : "pick_up_void";
                case "enter": return "enter_void";
            }
            string low = id.Trim().ToLower();
            if (low == "open ~" || low == "open a ~" || low == "open the ~")
            {
                return "open_void";
            }
            return id;
        }

        // LVL 2 open void
        public static bool Open(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 2))
            {
                return false;
            }
            if (a.Block == null || Fractal.IsFractal(a))
            {
                PathUtil.Say(Loc.S("path_void.there_is_nowhere_here_to_open"), Color.Yellow);
                return false;
            }
            if (VoidHere(a) != null)
            {
                PathUtil.Say(Loc.S("path_void.your_void_is_already_open_here"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, OpenCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 10);
            Place(a);
            PathUtil.Tell(a, Loc.S("path_void.tears_a_hole_in_the_world", ("value", Game1.Capitalize(PathUtil.N(a)))), VoidColor, a);
            Sfx(a, Game1.Expel);
            return true;
        }

        public static Object Give(Architect a)
        {
            if (a == null || a.Block == null || Fractal.IsFractal(a))
            {
                return null;
            }
            return VoidHere(a) ?? Place(a);
        }

        // makes a void owned by
        static Object Place(Architect a)
        {
            var v = new Object(null, "void", new EntityList<Material>() { W.Void }, a);
            v.VoidOwnerId = a.ID;
            v.VoidExpiresCycle = a.PathOfVoidLevel >= 8 ? 0 : W.Cycle + Lifetime;
            if (a.Room != null)
            {
                v.Room = a.Room;
                a.Room.Objects.Add(v);
                if (a.Room.Structure != null)
                {
                    a.Room.Structure.Regenerate = false; // the room (and the void's place in it) stays
                }
            }
            else
            {
                v.Block = a.Block;
                a.Block.Objects.Add(v);
            }
            a.Voids ??= new EntityList<Object>();
            a.Voids.Add(v);
            // before The Deep
            var mine = VoidsOf(a);
            while (mine.Count > (a.PathOfVoidLevel >= 8 ? 4 : 1)) { Close(mine[0], spill: false); mine.RemoveAt(0); }
            Fx.DiamondFx.Passive("voidopen", a, v);
            return v;
        }

        public static void Close(Object v, bool spill)
        {
            if (v == null)
            {
                return;
            }
            var owner = Entity.EntityGetOrNull<Architect>(v.VoidOwnerId);
            var floor = v.Room != null ? v.Room.Objects : v.Block?.Objects;
            bool loaded = BlockOf(v)?.District?.IsLoaded == true;
            if (owner != null)
            {
                Init(owner);
                owner.Voids.Remove(v);
                // the store spills only when it has no other void to live in
                if (spill && loaded && floor != null && VoidsOf(owner).Count == 0 && owner.VoidItems.Count > 0)
                {
                    foreach (var o in owner.VoidItems.Where(o => o != null).ToList())
                    {
                        o.Room = v.Room; o.Block = v.Room == null ? v.Block : null;
                        if (!floor.Contains(o))
                        {
                            floor.Add(o);
                        }
                        owner.VoidOrder.Remove(Loc.En("path_void.item") + o.ID);
                    }
                    owner.VoidItems.Clear();
                    owner.AnnounceToParty(Loc.S("path_void.the_void_closes_and_what_it"), VoidColor, new EntityList<Entity>() { v });
                }
            }
            if (loaded)
            {
                Fx.DiamondFx.Passive("voidclose", owner ?? W.GamePlayerAssociation.ActiveParty.Architects.FirstOrDefault(), v);
            }
            floor?.Remove(v);
            Closing = true;
            try { v.Delete(); } finally { Closing = false; }
        }

        public static void Rescue(Object v)
        {
            var floor = v.Room != null ? v.Room.Objects : v.Block?.Objects;
            if (floor != null && !floor.Contains(v))
            {
                floor.Add(v);
            }
        }

        public static void ObjectTick(Object v)
        {
            var owner = Entity.EntityGetOrNull<Architect>(v.VoidOwnerId);
            if (owner != null && owner.PathOfVoidLevel >= 8 && v.VoidExpiresCycle > 0)
            {
                v.VoidExpiresCycle = 0; // The Deep: permanent
            }
            if (v.VoidExpiresCycle > 0 && W.Cycle >= v.VoidExpiresCycle && !_expired.Contains(v))
            {
                _expired.Add(v);
            }
        }

        public static void AfterObjectPass()
        {
            if (_expired.Count == 0)
            {
                return;
            }
            var list = _expired.ToList();
            _expired.Clear();
            foreach (var v in list)
            {
                if (Entity.EntityGetOrNull<Object>(v.ID) == v)
                {
                    Close(v, spill: true);
                }
            }
        }

        public static void Tick(Architect a)
        {
            if (((long)W.Cycle) % 20 == 0 && a.Block != null)
            {
                var floor = a.Room != null ? a.Room.Objects : a.Block.Objects;
                if (IsVoid(a.MainHeldObject))
                {
                    var v = a.MainHeldObject;
                    a.MainHeldObject = null;
                    v.Room = a.Room;
                    v.Block = a.Room == null ? a.Block : null;
                    if (!floor.Contains(v))
                    {
                        floor.Add(v);
                    }
                }
                if (IsVoid(a.OffHeldObject))
                {
                    var v = a.OffHeldObject;
                    a.OffHeldObject = null;
                    v.Room = a.Room;
                    v.Block = a.Room == null ? a.Block : null;
                    if (!floor.Contains(v))
                    {
                        floor.Add(v);
                    }
                }
                if (a.Inventory.Count > 0)
                {
                    foreach (var v in a.Inventory.Where(IsVoid).ToList())
                    {
                        a.Inventory.Remove(v);
                        v.Room = a.Room;
                        v.Block = a.Room == null ? a.Block : null;
                        if (!floor.Contains(v))
                        {
                            floor.Add(v);
                        }
                    }
                }
            }
            if (a.Voids == null || a.Voids.Count == 0)
            {
                return;
            }
            foreach (var v in VoidsOf(a))
                if (v.VoidExpiresCycle > 0 && a.PathOfVoidLevel < 8 && W.Cycle >= v.VoidExpiresCycle && BlockOf(v)?.District?.IsLoaded != true)
                {
                    Close(v, spill: false); // not loaded: the store keeps its things
                }
        }

        // the store
        static void Store(Architect owner, string kind, string id, Object item)
        {
            Init(owner);
            if (kind == "item" && item != null)
            {
                item.AirborneTarget = null;
                item.Room = null; item.Block = null;
                if (!owner.VoidItems.Contains(item))
                {
                    owner.VoidItems.Add(item);
                }
                owner.VoidOrder.Add(Loc.En("path_void.item") + item.ID);
            }
            else if (!string.IsNullOrEmpty(id))
            {
                owner.VoidCharges.Add(kind + ":" + id);
                owner.VoidOrder.Add(kind + ":" + id);
            }
        }

        public static string AbilityName(string id) => id switch
        {
            "starstrike" => "stars", "flamestrike" => Loc.En("path_void.flame_strike"), "fire_spectral_bolt" => Loc.En("path_void.spectral_bolt"),
            "starsmite" => Loc.En("path_void.star_smite"), "evoke_strike" => Loc.En("path_void.evoked_beam"), "thunderstrike" => "thunderstrike", _ => "power"
        };

        public static bool TryEat(Architect target, string kind, string id, Architect source, Object item)
        {
            if (target == null || source == target || target.PathOfVoidLevel < 2 || !target.IsAlive)
            {
                return false;
            }
            var v = VoidHere(target);
            if (v == null)
            {
                return false;
            }
            if (W.rnd.Next(100) >= EatPercent)
            {
                return false;
            }
            Store(target, kind, id, item);
            CombatBrain.OnEaten(source, target);   // P1 (A6): after two eaten
            LocString what = kind == "spell" ? id : kind == "ability" ? AbilityName(id) : PathUtil.N(item);
            target.AnnounceToParty(Loc.S("path_void.the_void_swallows_s_before_it", ("value", PathUtil.N(source)), ("what", what), ("value2", PathUtil.N(target))), VoidColor, new EntityList<Entity>(new Entity[] { source, target }.Where(e => e != null)));
            Fx.DiamondFx.Passive("voideat", target, source);
            return true;
        }

        public static bool TryEatThrown(Architect target, Object o)
        {
            if (o == null || IsVoid(o))
            {
                return false;
            }
            var src = o.Thrower ?? o.Creator as Architect;
            string kind = "ability", id = null;
            if (o.Type == "star")
            {
                id = "starstrike";
            }
            else if (o.Type == "wave")
            {
                id = "flamestrike";
            }
            else if (o.Materials.Contains(W.Spectre))
            {
                id = "fire_spectral_bolt";
            }
            else if (o.Materials.Count > 0 && o.Materials[0].Type == "metaphysic")
            {
                id = "metaphysic";
            }
            else
            {
                kind = "item";
            }
            if (!TryEat(target, kind, id, src, kind == "item" ? o : null))
            {
                return false;
            }
            o.AirborneTarget = null;
            if (kind != "item")
            {
                Game1.ObjectsToDeleteOnUnload.Add(o); // a conjured bolt is now a charge, not a thing
            }
            return true;
        }

        public static bool Put(Architect a, List<Entity> subjects)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 2))
            {
                return false;
            }
            if (!NeedVoidHere(a, out var v))
            {
                return false;
            }
            var item = subjects?.OfType<Object>().FirstOrDefault(o => !IsVoid(o));
            if (item == null || item.IsBodyPart || !PathUtil.Near(a, item))
            {
                PathUtil.Say(Loc.S("path_void.you_have_nothing_like_that_to"), Color.Yellow);
                return false;
            }
            if (a.MainHeldObject == item)
            {
                a.MainHeldObject = null;
            }
            if (a.OffHeldObject == item)
            {
                a.OffHeldObject = null;
            }
            a.Inventory.Remove(item);
            (a.Room != null ? a.Room.Objects : a.Block.Objects).Remove(item);
            Store(a, "item", null, item);
            PathUtil.Cooldown(a, 3);
            PathUtil.Tell(a, Loc.S("path_void.lets_fall_into_the_void", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(item))), VoidColor, a, item);
            Fx.DiamondFx.Passive("voidput", a, v);
            return true;
        }

        public static bool Take(Architect a, List<Entity> subjects)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 2))
            {
                return false;
            }
            if (!NeedVoidHere(a, out var v))
            {
                return false;
            }
            Init(a);
            var item = subjects?.OfType<Object>().FirstOrDefault(o => !IsVoid(o) && a.VoidItems.Contains(o));
            if (item == null)
            {
                PathUtil.Say(Loc.S("path_void.your_void_holds_nothing_like_that"), Color.Yellow);
                return false;
            }
            a.VoidItems.Remove(item);
            a.VoidOrder.Remove(Loc.En("path_void.item") + item.ID);
            a.Inventory.Add(item);
            PathUtil.Cooldown(a, 3);
            PathUtil.Tell(a, Loc.S("path_void.draws_back_out_of_the_void", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(item))), VoidColor, a, item);
            Fx.DiamondFx.Passive("voidtake", a, v);
            return true;
        }

        // LVL 4 eject
        public static bool Eject(Architect a, List<Entity> subjects)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 4))
            {
                return false;
            }
            if (!NeedVoidHere(a, out _))
            {
                return false;
            }
            Init(a);
            subjects ??= new List<Entity>();
            // the target: the last person (or thing) here that isn't from the store
            Entity target = subjects.LastOrDefault(s => (s is Architect t && t != a && t.IsAlive && PathUtil.Near(a, t))
                                                       || (s is Object o && !IsVoid(o) && !a.VoidItems.Contains(o) && PathUtil.Near(a, o) && !a.Inventory.Contains(o)));
            if (target == null)
            {
                PathUtil.Say(Loc.S("path_void.eject_it_at_whom"), Color.Yellow);
                return false;
            }
            if (a.VoidOrder.Count == 0)
            {
                PathUtil.Say(Loc.S("path_void.your_void_is_empty"), Color.Yellow);
                return false;
            }
            // what: a named stored item / spell / ability, else the oldest thing in
            string pick = null;
            foreach (var s in subjects)
            {
                if (s == target)
                {
                    continue;
                }
                if (s is Object so && a.VoidItems.Contains(so))
                {
                    pick = Loc.En("path_void.item") + so.ID;
                    break;
                }
                if (!string.IsNullOrEmpty(s?.Metadata) && a.VoidOrder.Contains(Loc.En("path_void.spell") + s.Metadata))
                {
                    pick = Loc.En("path_void.spell") + s.Metadata;
                    break;
                }
                if (!string.IsNullOrEmpty(s?.Metadata) && a.VoidOrder.Contains(Loc.En("path_void.ability") + s.Metadata))
                {
                    pick = Loc.En("path_void.ability") + s.Metadata;
                    break;
                }
            }
            pick ??= a.VoidOrder[0];
            if (!PathCosts.Spend(a, EjectCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 10);
            a.RuinInvisibility();
            a.VoidOrder.Remove(pick);
            Fx.DiamondFx.Passive("voideject", a, target);
            int colon = pick.IndexOf(':');
            string kind = pick.Substring(0, colon), id = pick.Substring(colon + 1);
            if (kind == "item")
            {
                var o = a.VoidItems.FirstOrDefault(x => x != null && x.ID.ToString() == id);
                if (o == null)
                {
                    PathUtil.Say(Loc.S("path_void.the_void_had_lost_it"), Color.Yellow);
                    return true;
                }
                a.VoidItems.Remove(o);
                ThrowOut(a, o, target);
                PathUtil.Tell(a, Loc.S("path_void.the_void_spits_at", ("value", PathUtil.N(o)), ("value2", PathUtil.N(target))), VoidColor, a, target, o);
            }
            else
            {
                a.VoidCharges.Remove(pick);
                if (kind == "spell")
                {
                    PathUtil.Tell(a, Loc.S("path_void.the_void_spits_s_swallowed_back", ("value", PathUtil.N(a)), ("id", id), ("value2", PathUtil.N(target))), VoidColor, a, target);
                    a.VoidEjecting = true;
                    try
                    {
                        foreach (var t in a.CastSpell(id, new EntityList<Entity>() { target }) ?? new List<TextStorage>())
                            a.AnnounceToParty(t.Data, t.Color, t.Entities);
                    }
                    finally { a.VoidEjecting = false; }
                }
                else
                {
                    PathUtil.Tell(a, Loc.S("path_void.the_void_spits_a_swallowed_back", ("ability_name", AbilityName(id)), ("value", PathUtil.N(target))), VoidColor, a, target);
                    EjectAbility(a, id, target);
                }
            }
            return true;
        }

        static void ThrowOut(Architect a, Object o, Entity target)
        {
            o.AirborneTarget = target is Architect t && t.BodyParts.Count > 0 ? t.BodyParts[W.rnd.Next(t.BodyParts.Count)] : target;
            o.AirborneCyclesToHitTarget = 4;
            o.Thrower = a;
            o.AirbornePower = a.Dexterity + 3 + (int)(o.Weight / 500);
            o.VoidEjected = true;
            Place(a, o);
        }

        static void Place(Architect a, Object o)
        {
            if (a.Room != null)
            {
                o.Room = a.Room;
                o.Block = null;
                if (!a.Room.Objects.Contains(o))
                {
                    a.Room.Objects.Add(o);
                }
            }
            else
            {
                o.Block = a.Block;
                o.Room = null;
                if (!a.Block.Objects.Contains(o))
                {
                    a.Block.Objects.Add(o);
                }
            }
        }

        static void EjectAbility(Architect a, string id, Entity target)
        {
            var t = target as Architect;
            Object Bolt(string type, Material m, int cycles)
            {
                var o = new Object(null, type, new EntityList<Material>() { m }, a) { Thrower = a, Owner = a, AirborneTarget = target, AirborneCyclesToHitTarget = cycles };
                Place(a, o);
                return o;
            }
            switch (id)
            {
                case "starstrike": for (int i = 0; i < 2; i++) Bolt("star", W.Energy, 0); break;
                case "flamestrike": Bolt("wave", W.Flame, 15); break;
                case "fire_spectral_bolt": Bolt("bolt", W.Spectre, 8); break;
                case "thunderstrike":
                    if (t != null)
                    {
                        PathStorms.Strike(a, t);
                    }
                    break;
                case "starsmite":
                case "evoke_strike":
                    if (t != null)
                    {
                        bool smite = id == "starsmite";
                        var parts = t.BodyParts.Where(bp => bp != null && bp.Integrity > 0).OrderBy(bp => bp.ID).ToList();
                        for (int hit = 0; hit < (smite ? 3 : 1) && parts.Count > 0; hit++)
                        {
                            var bp = parts[W.rnd.Next(parts.Count)];
                            parts.Remove(bp);
                            bp.Integrity -= smite ? W.rnd.Next(10, 23) : W.rnd.Next(10, 20);
                        }
                        t.Bleeding += W.rnd.Next(2, 10);
                        if (smite)
                        {
                            t.Energy -= W.rnd.Next(4, 16);
                        }
                        else
                        {
                            t.Pain += W.rnd.Next(5, 10);
                        }
                        t.ChangeOpinion(a, -300, "shock");
                    }
                    else if (target is Object to)
                    {
                        to.Integrity -= W.rnd.Next(10, 30);
                    }
                    break;
                default:   // a conjured bolt of something the void can't name: raw force
                    if (t != null)
                    {
                        t.Energy -= 8;
                    }
                    else if (target is Object oo)
                    {
                        oo.Integrity -= 10;
                    }
                    break;
            }
            if (t != null)
            {
                t.CombatCycles = Math.Max(t.CombatCycles, 100);
                a.CombatCycles = Math.Max(a.CombatCycles, 100);
            }
        }

        // LVL 6 devour / disgorge
        public static List<Architect> Held(Architect a)
        {
            Init(a);
            return a.VoidHeldIds.Select(id => Entity.EntityGetOrNull<Architect>(id)).Where(x => x != null && x.HeldByVoidOwnerId == a.ID).ToList();
        }

        public static bool Devour(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 6))
            {
                return false;
            }
            if (!NeedVoidHere(a, out var v))
            {
                return false;
            }
            if (subject == a)
            {
                PathUtil.Say(Loc.S("path_void.cant_devour_yourself"), Color.Yellow);
                return false;
            }
            if (!(subject is Architect t) || t == a || !t.IsAlive || !PathUtil.Near(a, t) || Fractal.IsFractal(t))
            {
                PathUtil.Say(Loc.S("path_void.there_s_no_one_like_that"), Color.Yellow);
                return false;
            }
            if (!(t.Energy < t.MaxEnergy / 3))
            {
                PathUtil.Say(Loc.S("path_void.is_too_strong_to_be_pulled", ("value", Game1.Capitalize(PathUtil.N(t)))), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, DevourCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 20);
            a.RuinInvisibility();
            int mine = a.Strength + a.Endurance + W.rnd.Next(1, 21);
            int theirs = t.Strength + t.Endurance + W.rnd.Next(1, 21);
            if (!PathUtil.InParty(t))
            {
                t.ChangeOpinion(a, -1900, "shock");
            }
            if (mine <= theirs)
            {
                PathUtil.Tell(a, Loc.S("path_void.the_void_drags_at_but_they", ("value", PathUtil.N(t))), VoidColor, a, t);
                Fx.DiamondFx.Passive("voideat", a, t);
                return true;
            }
            PathUtil.Tell(a, Loc.S("path_void.the_void_pulls_in_they_are", ("value", PathUtil.N(t))), VoidColor, a, t);
            Fx.DiamondFx.Passive("voiddevour", a, t);
            Sfx(a, Game1.Expel);
            t.CombatCycles = 0;
            t.TargetArchitect = null;
            foreach (var x in Game1.LoadedArchitects.Where(x => x != null && x.TargetArchitect == t)) x.TargetArchitect = null;
            if (t.DraggedBy != null || t.Bound)
            {
                Captives.LetGo(t);
                t.Bound = false;
            }
            t.ImportantThisLoad = true;
            t.Fractallize(Fractal.Permanent, keepInventory: true);
            t.HeldByVoidOwnerId = a.ID;
            Init(a);
            a.VoidHeldIds.Add(t.ID);
            return true;
        }

        public static bool Disgorge(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 6))
            {
                return false;
            }
            if (!NeedVoidHere(a, out var v))
            {
                return false;
            }
            var held = Held(a);
            if (held.Count == 0)
            {
                PathUtil.Say(Loc.S("path_void.your_void_holds_no_one"), Color.Yellow);
                return false;
            }
            var t = subject as Architect;
            if (t != null && !held.Contains(t))
            {
                PathUtil.Say(Loc.S("path_void.your_void_holds_no_one_like"), Color.Yellow);
                return false;
            }
            t ??= held[0];
            if (!PathCosts.Spend(a, DisgorgeCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 10);
            t.RematerializeLocation = (a.Location, a.District, a.Block, a.Structure, a.Room);
            Fractal.Rematerialize(t);
            W.FractalArchitects.Remove(t);
            if (!Game1.LoadedArchitects.Contains(t))
            {
                Game1.LoadedArchitects.Add(t);
            }
            Game1.LoadedArchitectsToRemove.Remove(t);
            a.VoidHeldIds.Remove(t.ID);
            // spat out: flat on the ground and senseless for a while
            t.OnGround = true;
            t.UnconsciousCycles = Math.Max(t.UnconsciousCycles, DisgorgeUnconscious);
            PathUtil.Tell(a, Loc.S("path_void.the_void_spits_back_out_they", ("value", PathUtil.N(t))), VoidColor, a, t);
            Fx.DiamondFx.Passive("voiddisgorge", a, t);
            Sfx(a, Game1.Extract);
            return true;
        }

        // LVL 8 The Deep: void travel
        // your other voids (not the one you stand at)
        public static List<Object> Destinations(Architect a)
        {
            var here = VoidHere(a);
            return VoidsOf(a).Where(v => v != here && BlockOf(v) != null).OrderBy(v => v.ID).ToList();
        }

        public const int EnterMinEnergy = 50;

        public static bool EnterVoid(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 8))
            {
                return false;
            }
            if (!NeedVoidHere(a, out _))
            {
                return false;
            }
            if (Destinations(a).Count == 0)
            {
                PathUtil.Say(Loc.S("path_void.you_have_no_other_void_to"), Color.Yellow);
                return false;
            }
            if (a.Energy < EnterMinEnergy)
            {
                PathUtil.Say(Loc.S("path_void.need_energy_to_enter", ("value", EnterMinEnergy)), Color.Orange);
                return false;
            } // a threshold, not spent
            if (a.Energy < PathCosts.Adjusted(a, TravelCost))
            {
                PathUtil.Say(Loc.S("path_void.not_enough_energy"), Color.Orange);
                return false;
            }
            if (MultiplayerGame.IsMine(a))
            {
                VoidScreen.Open(a);
            }
            return true;
        }

        public static void Choose(Architect a, Object dest)
        {
            if (Multiplayer.Active)
            {
                GroupTravel.RequestVoid(dest.ID);
            }
            else
            {
                Travel(a, dest);
            }
        }

        public static bool Travel(Architect a, Object dest)
        {
            if (a == null || dest == null || !VoidsOf(a).Contains(dest))
            {
                return false;
            }
            if (PathUtil.Unknown(a, a.PathOfVoidLevel, 8))
            {
                return false;
            }
            if (!NeedVoidHere(a, out var here) || here == dest)
            {
                return false;
            }
            var b = BlockOf(dest);
            if (b?.District?.Location == null)
            {
                return false;
            }
            if (b.District != a.District && PathSoul.BlockLeaving(a))
            {
                return false; // a phylactery left in this district
            }
            if (!PathCosts.Spend(a, TravelCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 5);
            Fx.DiamondFx.Passive("voidtravel", a, dest);
            Sfx(a, Game1.EtherealRupture);
            var goers = W.GamePlayerAssociation.ActiveParty.Architects.Where(m => m.IsAlive && !Fractal.IsFractal(m) && m.Block == a.Block && m.Room == a.Room).ToList();
            if (!goers.Contains(a))
            {
                goers.Add(a);
            }
            PathUtil.Tell(a, Loc.S("path_void.steps_into_the_void_toward", ("value", Game1.Capitalize(PathUtil.N(a))), ("choice", (goers.Count > 1 ? Loc.S("path_void.and_the_party_follows") : "")), ("place_name", PlaceName(dest))), VoidColor, a);
            if (b.District == a.District)
            {
                foreach (var g in goers) Relocation.MoveWithin(g, b, dest.Room?.Structure, dest.Room);
                Fx.DiamondFx.Passive("voidopen", a, dest);
            }
            else
            {
                LocationTransfer.QueuedTransfer = (b.District.Location, b.District, b, dest.Room?.Structure, dest.Room, "void");
            }
            return true;
        }
    }

    public static class VoidScreen
    {
        const int RowH = 52, W = 1000, MaxRows = 8;
        static Architect _who;
        static bool _prevDown;

        public static bool IsOpen => _who != null;
        public static void Open(Architect a) { _who = a; }
        public static void Close() => _who = null;

        static Rectangle Panel(int n) { int h = 170 + Math.Min(n, MaxRows) * (RowH + 6); return new Rectangle(1280 - W / 2, 720 - h / 2, W, h); }
        static Rectangle Row(Rectangle p, int i) => new Rectangle(p.X + 40, p.Y + 80 + i * (RowH + 6), p.Width - 80, RowH);
        static Rectangle CancelBtn(Rectangle p) => new Rectangle(p.Center.X - 140, p.Bottom - 74, 280, 56);

        public static void Update(Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown;
            _prevDown = down;
            if (_who == null)
            {
                return;
            }
            if (Game1.GameWorld == null || !_who.IsAlive || Game1.GameState != "partyturn")
            {
                Close();
                return;
            }
            var list = PathVoid.Destinations(_who);
            var p = Panel(list.Count);
            if (click)
            {
                if (CancelBtn(p).Contains(m))
                {
                    Close();
                }
                else
                {
                    for (int i = 0; i < Math.Min(MaxRows, list.Count); i++)
                        if (Row(p, i).Contains(m))
                        {
                            var who = _who;
                            Close();
                            PathVoid.Choose(who, list[i]);
                            break;
                        }
                }
            }
            if (down)
            {
                var c = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            }
        }

        public static void Draw(SpriteBatch sb, Point m)
        {
            if (_who == null || Game1.GameWorld == null)
            {
                return;
            }
            var list = PathVoid.Destinations(_who);
            var p = Panel(list.Count);
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), new Color(6, 2, 12) * 0.6f);
            UITheme.Panel(sb, p, Loc.En("path_void.step_out_of_which_void"), true, new Color(150, 90, 220));
            for (int i = 0; i < Math.Min(MaxRows, list.Count); i++)
            {
                var r = Row(p, i);
                UITheme.ButtonFrame(sb, r, r.Contains(m), false);
                string t = PathVoid.PlaceName(list[i]);
                var sz = UITheme.Small.MeasureString(Loc.Show(t));
                sb.DrawString(UITheme.Small, Loc.Show(t), new Vector2(r.X + 20, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
            var cb = CancelBtn(p);
            UITheme.ButtonFrame(sb, cb, cb.Contains(m), false);
            var cs = UITheme.Large.MeasureString(Loc.T("path_void.cancel"));
            sb.DrawString(UITheme.Large, Loc.T("path_void.cancel"), new Vector2(cb.Center.X - cs.X / 2, cb.Center.Y - cs.Y / 2), UITheme.Text);
        }
    }
}
