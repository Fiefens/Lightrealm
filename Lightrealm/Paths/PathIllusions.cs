using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class PathIllusions
    {
        public const decimal MirrorCost = 12, PhantasmCost = 20, DisplaceCost = 10, ProjectCost = 15;
        public const int MirrorLife = 300, PhantasmLife = 450, PhantasmCooldown = 450, ProjectLife = 200;
        public const int DisplaceCooldown = 30, DisplacePerFight = 3;
        public const float Alpha = 0.55f;
        static Color Pink => new Color(220, 130, 230);
        static Color Cyan => new Color(110, 230, 240);
        static World W => Game1.GameWorld;

        public static int MaxDoubles(Architect a) => a.PathOfIllusionsLevel >= 4 ? 2 : 1;

        static bool IsConstruct(Architect a) => a?.Race != null && W?.ConstructRaces?.Contains(a.Race) == true;
        public static Architect Owner(Architect ill) => ill == null || ill.IllusionOwnerId == 0 ? null : Entity.EntityGetOrNull<Architect>(ill.IllusionOwnerId);
        static bool Live(Architect x) => x != null && x.IsIllusion && !x.IllusionGone;

        public static List<Architect> Of(Architect owner, bool soulBody = false)
        {
            if (owner == null)
            {
                return new List<Architect>();
            }
            return Game1.LoadedArchitects.Where(x => Live(x) && x.IllusionOwnerId == owner.ID && (soulBody || !x.IsSoulBody)).OrderBy(x => x.ID).ToList();
        }
        public static List<Architect> Doubles(Architect owner) => Of(owner).Where(x => !x.IllusionHasAI).ToList();

        // AI: who sees through what
        // the target scan / target drop: true if
        public static bool Hidden(Architect viewer, Architect a)
        {
            if (viewer == null || a == null || viewer == a)
            {
                return false;
            }
            if (a.IsProjecting)
            {
                return true;
            }
            if (!a.IsIllusion)
            {
                return false;
            }
            if (a.IllusionGone)
            {
                return true;
            }
            if (viewer.IsIllusion && viewer.IllusionOwnerId == a.IllusionOwnerId)
            {
                return true;
            }
            if (IsConstruct(viewer))
            {
                return true;
            }
            return a.SeenThroughBy?.Contains(viewer.ID) == true;
        }

        static List<Architect> Fooled(Architect ill)
            => PathUtil.Area(ill).Where(x => x != ill && x.IsAlive && !x.IsIllusion && x.ID != ill.IllusionOwnerId && !PathUtil.InParty(x) && !IsConstruct(x)
                    && (x.GetOpinion(ill.ArchitectILookLike ?? ill) < -50 || x.TargetArchitect == ill)).ToList();

        static bool AllSeenThrough(Architect ill)
        {
            var h = Fooled(ill);
            return h.Count > 0 && h.All(x => ill.SeenThroughBy.Contains(x.ID));
        }

        // strikes on / by illusions
        public static bool Intercept(Architect attacker, Architect target)
        {
            if (Live(target))
            {
                OnStruck(attacker, target, "blow");
                return true;
            }
            if (attacker != null && attacker.IsIllusion && target != null)
            {
                PathUtil.Tell(attacker, Loc.S("path_illusions.s_blow_lands_on_and_leaves", ("value", Game1.Capitalize(PathUtil.N(attacker))), ("value2", PathUtil.N(target))), Pink, attacker, target);
                Fx.DiamondFx.Passive("illusionswing", attacker, target);
                return true;
            }
            return false;
        }

        public static void OnStruck(Architect by, Architect ill, string what)
        {
            if (!Live(ill))
            {
                return;
            }
            if (ill.IsSoulBody)
            {
                var soul = Owner(ill);
                if (soul != null && soul.IsProjecting)
                {
                    SnapBack(soul, "struck");
                }
                else
                {
                    Dissolve(ill, shatter: false);
                }
                return;
            }
            var owner = Owner(ill);
            if (by != null && by != owner && !by.IsIllusion)
            {
                ill.SeenThroughBy.Add(by.ID);
                PathUtil.Tell(by, Loc.S("path_illusions.s_passes_straight_through_an_illusion", ("value", Game1.Capitalize(PathUtil.N(by))), ("what", what), ("value2", PathUtil.N(ill))), Pink, by, ill);
                Fx.DiamondFx.Passive("illusionreveal", ill, by);
                if (by.TargetArchitect == ill)
                {
                    by.TargetArchitect = null;
                    by.Task = "";
                }
            }
            if (AllSeenThrough(ill))
            {
                Dissolve(ill, shatter: true);
            }
        }

        public static void Dissolve(Architect ill, bool shatter, bool quiet = false)
        {
            if (!Live(ill))
            {
                return;
            }
            var owner = Owner(ill);
            if (!quiet)
            {
                var who = owner ?? ill;
                if (shatter)
                {
                    who.AnnounceToParty(Loc.S("path_illusions.shatters_into_motes_of_light", ("value", Game1.Capitalize(PathUtil.N(ill)))), Pink, new EntityList<Entity>() { ill });
                }
                else if (!ill.IsSoulBody)
                {
                    who.AnnounceToParty(Loc.S("path_illusions.fades_away", ("value", Game1.Capitalize(PathUtil.N(ill)))), Pink, new EntityList<Entity>() { ill });
                }
                Fx.DiamondFx.Passive(shatter ? "illusionshatter" : "illusiondissolve", ill, owner);
            }
            ill.IllusionGone = true;
            ill.IsAlive = false;
            ill.Room?.Architects.Remove(ill);
            ill.Block?.Architects.Remove(ill);
            foreach (var x in Game1.LoadedArchitects.Where(x => x != null && x != ill).ToList())
            {
                if (x.TargetArchitect == ill)
                {
                    x.TargetArchitect = null;
                    if (Hunting(x))
                    {
                        x.Task = "";
                    }
                }
                if (x.ArchitectsForOpinions.Contains(ill))
                {
                    x.RemoveOpinion(ill); // (a phantasm's foes had an opinion of it)
                }
            }
            W.SubjectsToWriteAbout.Remove(ill);
            if (Game1.LoadedArchitects.Contains(ill) && !Game1.LoadedArchitectsToRemove.Contains(ill))
            {
                Game1.LoadedArchitectsToRemove.Add(ill);
            }
            ill.Delete();
        }

        // per cycle
        public static bool Tick(Architect ill)
        {
            if (ill.IllusionGone)
            {
                return true;
            }
            var owner = Owner(ill);
            bool ownerGone = owner == null || !owner.IsAlive || owner.District != ill.District || Fractal.IsFractal(owner) && !ill.IsSoulBody;
            if (!ill.IsAlive || ownerGone || (ill.IllusionExpiresCycle > 0 && W.Cycle >= ill.IllusionExpiresCycle) || (ill.IsSoulBody && owner?.IsProjecting != true))
            {
                if (ill.IsSoulBody && owner != null && owner.IsProjecting)
                {
                    SnapBack(owner, "time");
                }
                else
                {
                    Dissolve(ill, shatter: false);
                }
                return true;
            }
            // no physical effect: nothing wears it down
            ill.Energy = ill.MaxEnergy; ill.Bleeding = 0; ill.FireSeconds = 0; ill.UnconsciousCycles = 0; ill.Pain = 0;
            if (AllSeenThrough(ill))
            {
                Dissolve(ill, shatter: true);
                return true;
            }
            return !ill.IllusionHasAI;
        }

        public static void OwnerTick(Architect a)
        {
            if (a.CombatCycles == 0 && a.DisplaceUses > 0)
            {
                a.DisplaceUses = 0;
            }
            if (!a.IsProjecting)
            {
                return;
            }
            var body = Entity.EntityGetOrNull<Architect>(a.ProjectBodyId);
            if (W.Cycle >= a.ProjectEndCycle || !Live(body) || !a.IsAlive)
            {
                SnapBack(a, "time");
            }
        }

        // making illusions
        static Architect Make(Architect owner, Race race, string name, string role, bool ai, int life)
        {
            var x = new Architect(name, owner.Sex, race, Math.Max(1, owner.Age), role, new EntityList<Object>(), owner.Location, owner.District, owner.Block, "none", Math.Max(1, owner.Level), false);
            x.Name = name;
            W.SubjectsToWriteAbout.Remove(x);   // nobody writes about an illusion
            x.PopulateSelf(false);
            x.Block = owner.Block; x.Room = owner.Room; x.District = owner.District; x.Location = owner.Location;
            x.Transient = true; x.KitRolled = true;
            x.IsIllusion = true; x.IllusionOwnerId = owner.ID; x.IllusionHasAI = ai;
            x.IllusionExpiresCycle = W.Cycle + life;
            x.SeenThroughBy = new HashSet<int>();
            x.OppositionTags = new List<string>();   // it fights for its maker, whatever its race would do
            x.Energy = x.MaxEnergy;
            (owner.Room != null ? owner.Room.Architects : owner.Block.Architects).Add(x);
            x.UpdateNames();
            Game1.LoadedArchitects.Add(x);
            return x;
        }

        static bool CanMakeHere(Architect a)
        {
            if (a.Block == null || Fractal.IsFractal(a) || a.IsIllusion)
            {
                PathUtil.Say(Loc.S("path_illusions.there_s_nowhere_here_to_cast"), Color.Yellow);
                return false;
            }
            if (a.IsProjecting)
            {
                PathUtil.Say(Loc.S("path_illusions.your_soul_is_out_of_your"), Color.Yellow);
                return false;
            }
            return true;
        }

        public static bool Mirror(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfIllusionsLevel, 2) || !CanMakeHere(a))
            {
                return false;
            }
            if (!PathCosts.Spend(a, MirrorCost))
            {
                return false;
            }
            var d = Make(a, a.Race, a.Name + "'s double", a.Profession, false, MirrorLife);
            d.ArchitectILookLike = a;   // drawn as you; whoever hates you goes for it
            var mine = Doubles(a);
            while (mine.Count > MaxDoubles(a)) { Dissolve(mine[0], shatter: false); mine.RemoveAt(0); }
            PathUtil.Cooldown(a, 10);
            PathUtil.Tell(a, Loc.S("path_illusions.the_air_folds_and_a_second", ("value", PathUtil.N(a))), Pink, a, d);
            Fx.DiamondFx.Passive("mirror", a, d);
            return true;
        }

        static Race BeastFor(Architect a)
        {
            var wild = W.WildRaces?.Where(r => r != null && r.BodyPartNames.Count > 0).OrderBy(r => r.Name).ToList() ?? new List<Race>();
            if (wild.Count == 0)
            {
                return a.Race;
            }
            int Diff(Race r) { try { return Math.Abs(Game1.SizeDifference(r.Size ?? "medium", a.Race?.Size ?? "medium")); } catch { return 99; } }
            int best = wild.Min(Diff);
            var near = wild.Where(r => Diff(r) <= best + 1).ToList();
            return near[W.rnd.Next(near.Count)];
        }

        static bool Hunting(Architect x) => x.Task == "killtarget" || x.Task == "disabletarget";

        // Someone in the room who's against the caster (or the caster's party)
        static bool HostileTo(Architect x, Architect a)
            => x != a && x.IsAlive && !x.IsIllusion && !PathUtil.InParty(x) && x.ID != a.ID
               && (x.GetOpinion(a) < -50 || (Hunting(x) && x.TargetArchitect != null && (x.TargetArchitect == a || x.TargetArchitect.IllusionOwnerId == a.ID || (PathUtil.InParty(a) && PathUtil.InParty(x.TargetArchitect)))));

        public static bool Phantasm(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfIllusionsLevel, 6) || !CanMakeHere(a))
            {
                return false;
            }
            if (!PathDaily.Ready(a, "phantasm", PhantasmCooldown))   // own clock (timed abilities)
            {
                PathUtil.Say(Loc.S("path_illusions.you_can_t_shape_another_phantasm", ("value", string.Format("{0:0}", PathDaily.Left(a, "phantasm", PhantasmCooldown) / 10))), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, PhantasmCost))
            {
                return false;
            }
            PathDaily.Mark(a, "phantasm");
            var race = BeastFor(a);
            var p = Make(a, race, "phantasm " + (race?.Name ?? "beast"), "beast", true, PhantasmLife);
            p.SetOpinion(a, 500, "none");
            var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party != null && party.Contains(a))
            {
                foreach (var m in party.Where(m => m != a)) p.SetOpinion(m, 500, "none");
            }
            var foes = PathUtil.Area(a).Where(x => HostileTo(x, a)).OrderBy(x => x.ID).ToList();
            foreach (var f in foes) { f.SetOpinion(p, -200, "none"); p.SetOpinion(f, -200, "none"); }
            if (foes.Count > 0)
            {
                var t = foes[W.rnd.Next(foes.Count)];
                p.Task = "killtarget"; p.TargetArchitect = t; p.CyclesLeftInTask = 1000;
                p.Target = (t.Location, t.District, t.Block, t.Room);
            }
            PathUtil.Cooldown(a, 15);
            PathUtil.Tell(a, Loc.S("path_illusions.colour_bleeds_out_of_the_air", ("value", race?.Name ?? "beast"), ("value2", PathUtil.N(a))), Pink, a, p);
            Fx.DiamondFx.Passive("phantasm", a, p);
            return true;
        }

        // S8 Displacement (LVL 8)
        static Architect Displaceable(Architect a) => Of(a).FirstOrDefault(x => (x != null && a != null && x.Block == a.Block && x.Room == a.Room));

        public static bool CanDisplace(Architect a)
            => a != null && a.IsAlive && a.PathOfIllusionsLevel >= 8 && Displaceable(a) != null && a.DisplaceUses < DisplacePerFight
               && PathDaily.Now(a) >= a.DisplaceReadyCycle && a.Energy >= PathCosts.Adjusted(a, DisplaceCost);

        public static string DisplaceLeftText(Architect a) => (a == null ? "" : Loc.T("path_illusions.left_this_fight_energy", ("value", DisplacePerFight - a.DisplaceUses), ("adjusted", string.Format("{0:0}", PathCosts.Adjusted(a, DisplaceCost)))));

        public static bool Displace(Architect a, Architect attacker)
        {
            if (!CanDisplace(a) || !PathCosts.Spend(a, DisplaceCost))
            {
                return false;
            }
            var ill = Displaceable(a);
            a.DisplaceUses++;
            a.DisplaceReadyCycle = PathDaily.Now(a) + DisplaceCooldown;
            a.Animate("roll");   // the roll's frames, tinted pink while it plays (DrawTint)
            PinkUntil[a.ID] = Game1.FrameTick + 45;
            PathUtil.Tell(a, Loc.S("path_illusions.was_never_there_s_blow_takes", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(attacker)), ("value3", PathUtil.N(ill))), Pink, a, attacker, ill);
            Fx.DiamondFx.Passive("displace", a, ill);
            Dissolve(ill, shatter: true);
            return true;
        }

        public static bool React(Architect attacker, Architect defender, ref string defenderAction)
        {
            if (defenderAction == "displace")
            {
                if (Displace(defender, attacker))
                {
                    return true;
                }
                defenderAction = "sustain";
                return false;
            }
            if (defenderAction == "decideforme" && !PathUtil.InParty(defender) && CanDisplace(defender) && W.rnd.Next(3) == 0)
            {
                return Displace(defender, attacker);
            }
            return false;
        }

        // soul LVL 6 "project"
        public static bool Project(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfSoulLevel, 6))
            {
                return false;
            }
            if (a.IsProjecting)
            {
                PathUtil.Say(Loc.S("path_illusions.your_soul_is_already_out_of"), Color.Yellow);
                return false;
            }
            if (a.Block == null || Fractal.IsFractal(a) || a.IsIllusion)
            {
                PathUtil.Say(Loc.S("path_illusions.your_soul_has_nowhere_to_go"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, ProjectCost))
            {
                return false;
            }
            var body = Make(a, a.Race, a.Name + "'s body", a.Profession, false, ProjectLife + 50);
            body.IsSoulBody = true;
            body.ArchitectILookLike = a;
            a.IsProjecting = true;
            a.ProjectBodyId = body.ID;
            a.ProjectEndCycle = W.Cycle + ProjectLife;
            // whoever was after you is after your body now
            foreach (var x in Game1.LoadedArchitects.Where(x => x != null && x.TargetArchitect == a).ToList()) x.TargetArchitect = body;
            PathUtil.Cooldown(a, 5);
            PathUtil.Tell(a, Loc.S("path_illusions.s_soul_slips_out_of_their", ("value", Game1.Capitalize(PathUtil.N(a)))), Cyan, a);
            Fx.DiamondFx.Passive("projectout", a, body);
            return true;
        }

        public static bool Return(Architect a)
        {
            if (!a.IsProjecting)
            {
                PathUtil.Say(Loc.S("path_illusions.your_soul_is_already_in_your"), Color.Yellow);
                return false;
            }
            SnapBack(a, "return");
            return true;
        }

        public static void SnapBack(Architect a, string why)
        {
            if (a == null || !a.IsProjecting)
            {
                return;
            }
            var body = Entity.EntityGetOrNull<Architect>(a.ProjectBodyId);
            a.IsProjecting = false;
            a.ProjectBodyId = 0; a.ProjectEndCycle = 0;
            if (Live(body) && body.Block != null && body.District == a.District)
            {
                Relocation.MoveWithin(a, body.Block, body.Room?.Structure, body.Room);
            }
            if (body != null)
            {
                foreach (var x in Game1.LoadedArchitects.Where(x => x != null && x.TargetArchitect == body).ToList()) x.TargetArchitect = a;
                Dissolve(body, shatter: false, quiet: true);
            }
            LocString text = why switch
            {
                "struck" => Loc.En("path_illusions.s_body_is_struck_and_their", ("T", Game1.Capitalize(PathUtil.N(a)))),
                "return" => Loc.En("path_illusions.s_soul_returns_to_their_body", ("T", Game1.Capitalize(PathUtil.N(a)))),
                _ => Loc.En("path_illusions.s_soul_is_drawn_back_into", ("T", Game1.Capitalize(PathUtil.N(a)))),
            };
            PathUtil.Tell(a, text, Cyan, a);
            Fx.DiamondFx.Passive("projectin", a);
        }

        // commands
        // What a projected soul may still do
        static readonly HashSet<string> SoulAllowed = new HashSet<string> { "move_direction", "enter", "leave_structure", "examine", "walk", "sprint", "sneak", "wait", "return_to_body", "project_soul" };
        static readonly HashSet<string> StrikeAllowed = new HashSet<string> { "basic_attack", "attack_with_weapon", "attack_specific_body_part", "attack_body_part_with_item", "throw_item_at", "examine", "approach_target", "distance_from_target" };

        public static bool Gate(Architect ex, string id, List<Entity> subjects)
        {
            if (ex == null || id == null)
            {
                return false;
            }
            if (ex.IsProjecting && !SoulAllowed.Contains(id))
            {
                PathUtil.Say(Loc.S("path_illusions.your_soul_can_only_move_and"), Cyan);
                return true;
            }
            var ill = subjects?.OfType<Architect>().FirstOrDefault(x => x != ex && x.IsIllusion);
            if (ill == null || StrikeAllowed.Contains(id) || id.StartsWith("cast_spell"))
            {
                return false;
            }
            bool ability = Game1.categoryActions.TryGetValue("abilities", out var abil) && abil.Any(s => s.Replace(" ", "_") == id);
            if (ability && ex != Owner(ill))
            {
                PathUtil.Cooldown(ex, 10);
                OnStruck(ex, ill, "power");
                return true;
            }
            if (ex.IsIllusion)
            {
                return true;
            }
            PathUtil.Say(Loc.S("path_illusions.your_hand_passes_straight_through_it", ("value", PathUtil.N(ill))), Pink);
            return true;
        }

        // drawing
        static readonly Dictionary<int, long> PinkUntil = new Dictionary<int, long>();

        public static (Color, float) DrawTint(Architect a)
        {
            if (a == null)
            {
                return (Color.White, 1f);
            }
            if (a.IsProjecting)
            {
                return (Cyan, 0.6f);
            }
            if (a.IsIllusion && !a.IsSoulBody)
            {
                return (Color.White, Alpha);
            }
            if (PinkUntil.TryGetValue(a.ID, out long until))
            {
                if (Game1.FrameTick < until)
                {
                    return (Pink, 0.8f);
                }
                PinkUntil.Remove(a.ID);
            }
            return (Color.White, 1f);
        }
    }
}
