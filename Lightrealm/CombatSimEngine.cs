using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    // ============================================================================================================
    // TEMPORARY COMBAT TEST TOOL (engine). Remove together with CombatSim.cs and the three hook lines in Game1.cs
    // (search for "CombatSim").
    //
    // A standalone model of one-on-one melee in a single block. It needs no generated world, so it can run from the
    // title screen. Every rule here mirrors a specific piece of the game's real code, cited as [file: what]:
    //   [Game1.CalculateAttack]                exposure, reactions, cooldown
    //   [Game1.CalculatePowerButAlsoDoAttack]  Power, ready-skills
    //   [Object.TakeDamageFromObject]          pain / integrity / bleeding / energy loss, armour, natural armour
    //   [Architect.CalculateSuccessChances]    parry / block / duck / jump / roll / disarm chances
    //   [Architect.UpdateSelfActionsAndSuch]   AI body-part choice, bleeding, pain, dropping weapons, falling down,
    //                                          broken necessary parts, blindness
    //   [Architect.GetSpeed], [Architect.MaxEnergy], [Architect.CastSpell] (water bolt, chaos flare, ice shock, flash flame)
    // If those change, this file has to be updated by hand. "Legacy rules" reproduces the behaviour from before the
    // targeting fixes made alongside this tool, so the two can be compared.
    // ============================================================================================================

    public enum SimLog { Info, Attack, Avoid, Damage, Status, Death, Spell }

    public class SimRace
    {
        public string Name, Size;
        public string[] Parts;
        public string[] Necessary;
        public int NaturalArmor;
        public string Main, Off;
        public int PartStrength;    // Object.FindObjectGenericStrength() of the body-part material (unarmed "weapon")
        public SimRace(string name, string size, string[] parts, string[] nec, int na, string main, string off, int partStrength)
        { Name = name; Size = size; Parts = parts; Necessary = nec; NaturalArmor = na; Main = main; Off = off; PartStrength = partStrength; }
    }

    public class SimMaterial
    {
        public string Name, Type; public int Toughness;
        public SimMaterial(string n, string t, int tough) { Name = n; Type = t; Toughness = tough; }
        // Object.FindObjectGenericStrength
        public int GenericStrength => (Type == "metal" ? 5 : Type == "gemstone" ? 4 : Type == "stone" ? 3 : Type == "glass" ? 3 : Type == "wood" ? 2 : Type == "cloth" ? 1 : 3) + Toughness;
        // Architect: GetMaterialCoverageMultiplier
        public double CoverageMult => Type == "metal" ? 1.0 : Type == "cloth" ? 0.9 : Type == "wood" ? 0.8 : Type == "stone" ? 0.7 : Type == "glass" ? 0.5 : 1.0;
    }

    public class SimWeaponType
    {
        public string Type, DamageType; public int Range, Weight; public bool TwoHanded;
        public SimWeaponType(string t, string d, int range, int weight, bool twoHanded) { Type = t; DamageType = d; Range = range; Weight = weight; TwoHanded = twoHanded; }
    }

    public class SimConfig
    {
        public int Race = 0, Armor = 0, Shield = 0, Weapon = 3, WeaponMat = 2, Strategy = 0, Reaction = 0;
        public int Str = 5, Dex = 5, Agi = 5, End = 5, Focus = 5;
        public int WeaponSkill = 2, DefenseSkill = 2, SpellPower = 1;
        public HashSet<string> Spells = new HashSet<string>();
        public HashSet<string> Invocations = new HashSet<string>();
        public HashSet<string> Skills = new HashSet<string>();
        public SimConfig Clone()
        {
            var c = (SimConfig)MemberwiseClone();
            c.Spells = new HashSet<string>(Spells); c.Invocations = new HashSet<string>(Invocations); c.Skills = new HashSet<string>(Skills);
            return c;
        }
    }

    public class SimResult
    {
        public int Winner = -1;          // 0 = A, 1 = B, -1 = draw / time out
        public double Seconds;
        public int[] Swings = new int[2], Landed = new int[2];
        public string[] Cause = new string[2];
        public double[] EnergyLeft = new double[2];
        public List<(string text, SimLog kind)> Log;
    }

    public static class CombatSimEngine
    {
        // ------------------------------------------------------------------------------------------------ data
        static readonly string[] Humanoid = { "head", "left eye", "right eye", "neck", "left shoulder", "right shoulder", "left arm", "right arm",
                                              "left hand", "right hand", "left leg", "right leg", "left foot", "right foot", "torso" };
        static readonly string[] Shiba = { "head", "left eye", "right eye", "neck", "left front leg", "right front leg", "left back leg", "right back leg", "torso", "tail" };

        // World.cs race table (membrane = organic 1 -> strength 4; glass 3 -> 6; steel 16 -> 21; shade sludge organic 3 -> 6)
        public static readonly SimRace[] Races =
        {
            new SimRace("luminarch", "average", Humanoid, new[]{"head","torso","neck"}, 0, "right hand", "left hand", 4),
            new SimRace("nightfell", "average", Humanoid, new[]{"head","torso","neck"}, 0, "right hand", "left hand", 4),
            new SimRace("archaix",   "average", Humanoid, new[]{"head","torso","neck"}, 0, "right hand", "left hand", 4),
            new SimRace("moari", "large", new[]{"head","eye","neck","left front leg","right front leg","left back leg","right back leg","torso"}, new[]{"head","torso","neck"}, 30, "right front leg", "left front leg", 4),
            new SimRace("felae", "small", Shiba, new[]{"head","torso"}, 1337, "right front leg", "left front leg", 4),
            new SimRace("isofractal", "average", new[]{"core","shard 1","shard 2","shard 3","shard 4","shard 5","shard 6","shard 7","shard 8","shard 9"}, new[]{"core"}, 15, "shard 1", "shard 2", 6),
            new SimRace("photonexus", "small", new[]{"core","sphere 1","sphere 2","sphere 3","sphere 4","sphere 5","sphere 6"}, new[]{"core"}, 25, "sphere 1", "sphere 2", 21),
            new SimRace("shade", "average", new[]{"sludge 1","sludge 2","sludge 3","sludge 4"}, new[]{"sludge"}, 5, "sludge 1", "sludge 2", 6),
        };

        public static readonly SimMaterial[] Materials =
        {
            new SimMaterial("oak", "wood", 3), new SimMaterial("copper", "metal", 4), new SimMaterial("iron", "metal", 8),
            new SimMaterial("bronze", "metal", 10), new SimMaterial("steel", "metal", 16),
        };
        static readonly SimMaterial Linen = new SimMaterial("linen", "cloth", 3);

        public static readonly string[] ArmorNames = { "nothing", "clothing (linen)", "full armor: iron", "full armor: bronze", "full armor: steel" };
        public static readonly string[] ShieldNames = { "none", "iron shield", "steel shield" };

        // Object.cs weapon cases (WeaponMaximumRange defaults to 0)
        public static readonly SimWeaponType[] Weapons =
        {
            new SimWeaponType("unarmed", "bashing", 0, 0, false),
            new SimWeaponType("knife", "slashing", 0, 300, false),
            new SimWeaponType("dagger", "piercing", 0, 150, false),
            new SimWeaponType("shortsword", "slashing", 0, 1200, false),
            new SimWeaponType("battle axe", "slashing", 0, 1200, false),
            new SimWeaponType("longsword", "slashing", 0, 1800, true),
            new SimWeaponType("greataxe", "slashing", 1, 1800, true),
            new SimWeaponType("rapier", "piercing", 0, 1200, false),
            new SimWeaponType("spear", "piercing", 1, 1200, false),
            new SimWeaponType("pike", "piercing", 2, 1800, false),
            new SimWeaponType("mace", "bashing", 0, 1200, false),
            new SimWeaponType("war hammer", "bashing", 0, 1200, false),
            new SimWeaponType("staff", "bashing", 0, 800, false),
            new SimWeaponType("whip", "thrashing", 0, 1200, false),
            new SimWeaponType("flail", "thrashing", 0, 1200, false),
            new SimWeaponType("chain", "thrashing", 1, 1200, false),
        };

        public static readonly string[] Strategies =
        {
            "NPC default (exposure-weighted)", "head", "torso", "neck", "necessary parts (weakest first)",
            "weapon hand, then head", "legs, then head", "eyes, then head", "least armored part", "uniform random",
        };
        public static readonly string[] Reactions = { "NPC (random)", "best odds (smart player)", "always sustain" };
        public static readonly string[] SpellList = { "water bolt", "chaos flare", "ice shock", "flash flame" };
        public static readonly string[] InvocationList = { "lightning", "abjuration" };
        public static readonly string[] SkillList = { "double strike", "quick strike", "severing strike", "body slam", "leg sweep", "finale", "concentration" };

        // ------------------------------------------------------------------------------------------------ runtime model
        class Part
        {
            public string Type; public int Integrity = 100, Exposure, Coverage; public string CoverageName;
        }

        class Weapon
        {
            public string Type, DamageType; public int Range, Weight, Integrity = 100, Strength; public bool TwoHanded, IsWeapon, IsBodyPart, IsShield;
            public int MatTough; public string Name;
        }

        class Fighter
        {
            public int Index; public string Name; public SimConfig Cfg; public SimRace Race;
            public List<Part> Parts = new List<Part>();
            public Weapon Main, Off;                     // held objects
            public List<(string item, int weight, (string part, int cov)[] cov, SimMaterial mat)> Clothing = new();
            public double Energy, MaxEnergy; public int Bleeding, Pain, Cooldown, Unconscious, Blind, Destabilized, Fire, ExtraFocusTicks, CyclesSinceJump = 999, NaturalArmor;
            public bool OnGround, Alive = true, Abjured, DoubleStrikeReady, QuickStrikeReady, SeveringStrikeReady, BodySlamReady, LegSweepReady, FinaleReady;
            public double Speed = 1.0;
            public string DeathCause;
            public int Focus => Cfg.Focus + (ExtraFocusTicks > 0 ? 1 : 0);
            public Part Find(string t) => Parts.FirstOrDefault(p => p.Type == t);
            public Part MainApp => Find(Race.Main);
            public Part OffApp => Find(Race.Off);
            public int TotalWeight => Clothing.Sum(c => c.weight) + (Main?.Weight ?? 0) + (Off?.Weight ?? 0);
        }

        // ------------------------------------------------------------------------------------------------ fight state
        class Fight
        {
            public Random R; public bool Legacy; public List<(string, SimLog)> Log; public int ReactionSeed; public int Cycle;
            public void Say(string s, SimLog k) { Log?.Add((s, k)); }
        }

        // ================================================================================================ public API
        public static SimResult Run(SimConfig a, SimConfig b, int seed, bool legacy, bool keepLog)
        {
            var f = new Fight { R = new Random(seed), Legacy = legacy, Log = keepLog ? new List<(string, SimLog)>() : null };
            f.ReactionSeed = f.R.Next(1, 100000);     // World.ReactionModifierInt: a per-world constant
            var A = Build(a, 0, "A"); var B = Build(b, 1, "B");
            var res = new SimResult();
            f.Say($"A: {Describe(a)}", SimLog.Info);
            f.Say($"B: {Describe(b)}", SimLog.Info);
            f.Say(legacy ? "Rules: LEGACY (before the targeting fixes)" : "Rules: current (with the targeting fixes)", SimLog.Info);
            var fs = new[] { A, B };
            const int MaxCycles = 6000;   // 10 minutes of game time
            for (f.Cycle = 1; f.Cycle <= MaxCycles; f.Cycle++)
            {
                int first = f.R.Next(2);
                for (int k = 0; k < 2; k++)
                {
                    var me = fs[(first + k) % 2]; var foe = fs[(first + k + 1) % 2];
                    if (!me.Alive || !foe.Alive) continue;
                    Tick(f, me);
                    if (!me.Alive) continue;
                    if (me.Cooldown > 0 || me.Unconscious > 0) continue;
                    Act(f, me, foe, res);
                }
                if (!A.Alive || !B.Alive) break;
            }
            res.Seconds = Math.Min(f.Cycle, MaxCycles) / 10.0;
            res.EnergyLeft[0] = Math.Max(0, A.Energy); res.EnergyLeft[1] = Math.Max(0, B.Energy);
            res.Cause[0] = A.Alive ? null : A.DeathCause; res.Cause[1] = B.Alive ? null : B.DeathCause;
            res.Winner = A.Alive && !B.Alive ? 0 : B.Alive && !A.Alive ? 1 : -1;
            f.Say(res.Winner == -1 ? (A.Alive ? $"Time out after {res.Seconds:0.0}s: a draw." : "Both fell: a draw.")
                                   : $"{fs[res.Winner].Name} wins after {res.Seconds:0.0}s. ({fs[1 - res.Winner].Name} {fs[1 - res.Winner].DeathCause})", SimLog.Death);
            res.Log = f.Log;
            return res;
        }

        public static string Describe(SimConfig c)
        {
            var sb = new StringBuilder();
            sb.Append(Races[c.Race].Name).Append(", ").Append(ArmorNames[c.Armor]);
            if (c.Shield > 0) sb.Append(", ").Append(ShieldNames[c.Shield]);
            sb.Append(", ").Append(c.Weapon == 0 ? "unarmed" : Materials[c.WeaponMat].Name + " " + Weapons[c.Weapon].Type);
            sb.Append($", STR{c.Str} DEX{c.Dex} AGI{c.Agi} END{c.End} FOC{c.Focus}, wpn lv{c.WeaponSkill} def lv{c.DefenseSkill}");
            if (c.Spells.Count > 0) sb.Append($", spell power {c.SpellPower}");
            sb.Append(", aims: ").Append(Strategies[c.Strategy]);
            var extra = c.Spells.Concat(c.Invocations).Concat(c.Skills).ToList();
            if (extra.Count > 0) sb.Append(" [").Append(string.Join(", ", extra)).Append(']');
            return sb.ToString();
        }

        // ================================================================================================ setup
        static Fighter Build(SimConfig c, int index, string name)
        {
            var me = new Fighter { Index = index, Name = name, Cfg = c, Race = Races[c.Race] };
            foreach (var p in me.Race.Parts) me.Parts.Add(new Part { Type = p });
            me.NaturalArmor = me.Race.NaturalArmor;

            // armour / clothing (Object.cs coverage tables)
            void Wear(string item, int weight, SimMaterial m, params (string, int)[] cov) => me.Clothing.Add((item, weight, cov, m));
            if (c.Armor == 1)
            {
                Wear("longsleeve shirt", 250, Linen, ("torso", 7), ("left arm", 7), ("right arm", 7));
                Wear("pants", 400, Linen, ("left leg", 9), ("right leg", 9));
                Wear("left shoe", 250, Linen, ("left foot", 7)); Wear("right shoe", 250, Linen, ("right foot", 7));
                Wear("hood", 150, Linen, ("head", 5), ("neck", 6), ("left eye", 8), ("right eye", 8));
            }
            else if (c.Armor >= 2)
            {
                var m = c.Armor == 2 ? Materials[2] : c.Armor == 3 ? Materials[3] : Materials[4];
                Wear("helmet", 1500, m, ("head", 7), ("left eye", 7), ("right eye", 7));
                Wear("chestplate", 3000, m, ("torso", 8), ("left shoulder", 8), ("right shoulder", 8), ("neck", 6));
                Wear("left gauntlet", 500, m, ("left hand", 7), ("left arm", 7)); Wear("right gauntlet", 500, m, ("right hand", 7), ("right arm", 7));
                Wear("leggings", 2000, m, ("left leg", 8), ("right leg", 8));
                Wear("left boot", 250, m, ("left foot", 9)); Wear("right boot", 250, m, ("right foot", 9));
            }
            // Architect: highest coverage per body part, (toughness/2) * material multiplier * coverage
            foreach (var cl in me.Clothing)
                foreach (var (part, cov) in cl.cov)
                {
                    int adj = (int)((cl.mat.Toughness / 2.0) * cl.mat.CoverageMult * cov);
                    var bp = me.Find(part);
                    if (bp != null && adj > bp.Coverage) { bp.Coverage = adj; bp.CoverageName = cl.mat.Name + " " + cl.item; }
                }

            if (c.Weapon > 0)
            {
                var wt = Weapons[c.Weapon]; var m = Materials[c.WeaponMat];
                me.Main = new Weapon { Type = wt.Type, DamageType = wt.DamageType, Range = wt.Range, Weight = wt.Weight, TwoHanded = wt.TwoHanded, IsWeapon = true, Strength = m.GenericStrength, MatTough = m.Toughness, Name = m.Name + " " + wt.Type };
            }
            if (c.Shield > 0 && !(me.Main?.TwoHanded ?? false))
            {
                var m = c.Shield == 1 ? Materials[2] : Materials[4];
                me.Off = new Weapon { Type = "shield", DamageType = "bashing", Weight = 1200, IsWeapon = true, IsShield = true, Strength = m.GenericStrength, MatTough = m.Toughness, Name = m.Name + " shield" };
            }

            // Architect.MaxEnergy
            int max = c.End * 4 + 100;
            if (me.Race.Name == "luminarch") max += (int)(max * 0.1); else if (me.Race.Name == "nightfell") max -= (int)(max * 0.1);
            var sizeMult = new Dictionary<string, double> { { "smaller", 0.5 }, { "small", 0.75 }, { "medium", 0.9 }, { "average", 1.0 }, { "large", 1.5 } };
            if (sizeMult.TryGetValue(me.Race.Size, out var sm)) max = (int)(max * sm);
            me.MaxEnergy = me.Energy = max;

            // ready-skills are usable once per district visit: arm them all for the fight
            me.DoubleStrikeReady = c.Skills.Contains("double strike");
            me.QuickStrikeReady = c.Skills.Contains("quick strike");
            me.SeveringStrikeReady = c.Skills.Contains("severing strike");
            me.BodySlamReady = c.Skills.Contains("body slam");
            me.LegSweepReady = c.Skills.Contains("leg sweep");
            me.FinaleReady = c.Skills.Contains("finale");
            if (c.Skills.Contains("concentration")) me.ExtraFocusTicks = 300;
            return me;
        }

        // ================================================================================================ per-cycle upkeep
        static bool IsLegLike(string t) => new[] { "leg", "tentacle", "wing", "fin", "sludge", "sphere", "shard" }.Any(t.Contains);

        static void Tick(Fight f, Fighter me)
        {
            // Architect.GetSpeed(false)
            int legs = me.Parts.Count(p => IsLegLike(p.Type));
            double legMod = legs == 0 ? 0.1 : legs == 1 ? 0.6 : legs == 2 ? 1.0 : 1.0 + Math.Min(0.1 * (legs - 2), 0.5);
            double raw = legMod * (0.9 + me.Cfg.Agi * 0.05);
            if (me.OnGround) raw /= (2.0 - me.Focus * 0.05);
            me.Speed = Math.Max(0.1, Math.Round(raw, 2));

            // fall down / get back up (Architect.CanStand: two leg-like parts at 30+ integrity)
            bool canStand = me.Parts.Where(p => IsLegLike(p.Type) && p.Integrity >= 30).Take(2).Count() == 2;
            if (!me.OnGround && !canStand) { me.OnGround = true; f.Say($"{me.Name} has fallen on the ground.", SimLog.Status); }
            else if (canStand && me.OnGround) { me.OnGround = false; me.Cooldown += (int)Math.Round((20 - me.Cfg.Agi) * me.Speed); f.Say($"{me.Name} gets back up.", SimLog.Status); }

            if (me.Energy <= 0) { Die(f, me); return; }

            int c = f.Cycle;
            // broken necessary parts: +10 bleeding every 2 seconds
            if (c % 20 == 0)
            {
                bool intact = me.Race.Necessary.All(req => me.Parts.Any(bp => Normalize(bp.Type) == req && bp.Integrity > 0));
                if (!intact) { me.Bleeding += 10; f.Say($"{me.Name} is critically wounded and bleeding heavily!", SimLog.Status); }
            }
            // pain
            if (me.Pain > 100) { me.Unconscious = Math.Max(50, me.Unconscious); me.Pain = 50; f.Say($"{me.Name} goes unconscious in pain.", SimLog.Status); }
            else if (f.R.Next(1, 1000) < (me.Pain - me.Focus * 10) && !me.Race.Name.StartsWith("shade")) { me.Cooldown += 5; f.Say($"{me.Name} falters in pain!", SimLog.Status); }
            if (me.Pain > 0 && f.R.Next(10) == 0) me.Pain--;

            // drop what you can't hold (Architect: hand < 60/50, arm < 60 / 50 - focus*3)
            DropCheck(f, me, true); DropCheck(f, me, false);

            // bleeding and fire, every second
            if (me.Bleeding > 0 && c % 10 == 0) { me.Energy -= me.Bleeding; if (me.Energy <= 0) me.DeathCause = "bled to death"; me.Bleeding--; }
            if (me.Fire > 0 && c % 10 == 0) { me.Energy -= Math.Min(5, me.Fire); if (me.Energy <= 0) me.DeathCause = "burned to death"; me.Fire--; }

            // blindness from damaged eyes
            var eyes = me.Parts.Where(p => p.Type.Contains("eye")).ToList();
            if (!f.Legacy && eyes.Count > 0 && eyes.All(e => e.Integrity < 70) && me.Blind == 0)
            {
                me.Blind = 500; f.Say($"{me.Name} has been struck blind!", SimLog.Status);
            }
            // (legacy: Architect.Eyes was never filled in, so eye damage never blinded anyone)

            if (me.Blind > 0) me.Blind--;
            if (me.Destabilized > 0) me.Destabilized--;
            if (me.Unconscious > 0) me.Unconscious--;
            if (me.ExtraFocusTicks > 0) me.ExtraFocusTicks--;
            me.CyclesSinceJump++;
            if (me.Cooldown > 0) me.Cooldown--;
            if (me.Energy <= 0) Die(f, me);
        }

        static string Normalize(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"\s*\d+$", "");   // Game1.typeNormalizer

        static void DropCheck(Fight f, Fighter me, bool main)
        {
            var held = main ? me.Main : me.Off; if (held == null) return;
            var app = main ? me.MainApp : me.OffApp; if (app == null) return;
            int threshold = main ? 60 : 50;
            bool drop = app.Integrity < threshold;
            string appName = main ? me.Race.Main : me.Race.Off;
            if (appName.EndsWith("hand"))
            {
                var arm = me.Find(appName.Replace("hand", "arm"));
                int t = main ? threshold : threshold - me.Focus * 3;
                if (arm != null && arm.Integrity < t) drop = true;
            }
            if (held.TwoHanded)
            {
                bool l = (me.OffApp?.Integrity ?? 100) < 50 || (me.Find("left arm")?.Integrity ?? 100) < 50;
                bool r = (me.MainApp?.Integrity ?? 100) < 60 || (me.Find("right arm")?.Integrity ?? 100) < 60;
                drop = l && r;
            }
            if (!drop) return;
            f.Say($"{me.Name} can no longer hold the {held.Name} with their {appName}.", SimLog.Status);
            if (main) me.Main = null; else me.Off = null;
        }

        static void Die(Fight f, Fighter me)
        {
            if (!me.Alive) return;
            me.Alive = false; me.DeathCause ??= "ran out of energy";
            f.Say($"{me.Name} has fallen! ({me.DeathCause})", SimLog.Death);
        }

        // ================================================================================================ actions
        static void Act(Fight f, Fighter me, Fighter foe, SimResult res)
        {
            // Architect AI: 1 in 50 chance to reposition (all exposure drops)
            if (f.R.Next(50) == 1)
            {
                me.Cooldown += (int)Math.Round(3 * me.Speed);
                foreach (var p in me.Parts) Expose(me, p, -(25 + me.Cfg.Dex));
                f.Say($"{me.Name} repositions!", SimLog.Info);
            }
            // Architect AI: knowing offensive spells, half the time cast SpellcastingPower of them instead of swinging
            if (me.Cfg.Spells.Count > 0 && me.Cfg.SpellPower > 0 && f.R.Next(2) == 0)
            {
                int cost = Math.Max(1, 10 - (me.Cfg.SpellPower + me.Focus / 2));
                var spells = me.Cfg.Spells.ToList();
                for (int i = 0; i < me.Cfg.SpellPower && foe.Alive; i++)
                    Cast(f, me, foe, spells[f.R.Next(spells.Count)], cost);
                return;
            }

            // weapon choice (Architect AI): one of two weapons, the one weapon, or a random body part
            Weapon w;
            bool mainW = me.Main != null && me.Main.IsWeapon, offW = me.Off != null && me.Off.IsWeapon;   // shields count as weapons in the game
            if (mainW && offW) w = f.R.Next(2) == 0 ? me.Main : me.Off;
            else if (mainW) w = me.Main;
            else if (offW) w = me.Off;
            else
            {
                var bp = me.Parts[f.R.Next(me.Parts.Count)];
                w = new Weapon { Type = bp.Type, DamageType = "bashing", Range = 0, Weight = 0, IsBodyPart = true, Strength = me.Race.PartStrength, Name = bp.Type, Integrity = bp.Integrity };
            }

            var target = ChooseTarget(f, me, foe, w);
            Attack(f, me, foe, target, w, res);
            if (me.DoubleStrikeReady && foe.Alive)
            {
                me.DoubleStrikeReady = false; f.Say($"{me.Name} double strikes!", SimLog.Attack);
                Attack(f, me, foe, ChooseTarget(f, me, foe, w), w, res);
            }
        }

        // ------------------------------------------------------------------------------------------------ targeting
        static Part ChooseTarget(Fight f, Fighter me, Fighter foe, Weapon w)
        {
            var parts = foe.Parts;
            Part Necessary() => parts.Where(p => foe.Race.Necessary.Contains(Normalize(p.Type))).OrderBy(p => p.Integrity).ThenBy(p => p.Coverage).FirstOrDefault() ?? parts[0];
            Part Head() => foe.Find("head") ?? foe.Find("core") ?? Necessary();
            switch (me.Cfg.Strategy)
            {
                case 1: return Head();
                case 2: return foe.Find("torso") ?? Necessary();
                case 3: return foe.Find("neck") ?? Necessary();
                case 4: return Necessary();
                case 5:
                    {
                        // the appendage holding a weapon (and, once it is weak, its arm), until nothing is held
                        foreach (var (held, app, name) in new[] { (foe.Main, foe.MainApp, foe.Race.Main), (foe.Off, foe.OffApp, foe.Race.Off) })
                        {
                            if (held == null || app == null) continue;
                            return app;
                        }
                        return Head();
                    }
                case 6:
                    {
                        if (foe.OnGround) return Head();
                        var legs = parts.Where(p => IsLegLike(p.Type) && p.Integrity >= 30).OrderBy(p => p.Integrity).ToList();
                        return legs.Count > 0 ? legs[0] : Head();
                    }
                case 7:
                    {
                        if (foe.Blind > 0) return Head();
                        var eyes = parts.Where(p => p.Type.Contains("eye") && p.Integrity >= 70).OrderBy(p => p.Integrity).ToList();
                        return eyes.Count > 0 ? eyes[0] : Head();
                    }
                case 8: return parts.OrderBy(p => p.Coverage).ThenBy(p => p.Integrity).First();
                case 9: return parts[f.R.Next(parts.Count)];
                default:
                    {
                        // Architect AI: 25 + exposure (+ (100 - integrity)/2 for piercing/bashing)
                        bool pb = w.DamageType == "piercing" || w.DamageType == "bashing";
                        var chances = parts.Select(p => (p, 25 + p.Exposure + (pb ? (100 - p.Integrity) / 2 : 0))).ToList();
                        int total = chances.Sum(c => c.Item2), roll = f.R.Next(total), cum = 0;
                        foreach (var (p, l) in chances) { cum += l; if (roll < cum) return p; }
                        return parts[0];
                    }
            }
        }

        // ------------------------------------------------------------------------------------------------ exposure
        static void Expose(Fighter me, Part p, int delta)
        {
            if (p == null) return;
            p.Exposure = Math.Max(0, p.Exposure + delta);
            void Rel(string other, double mult) { var o = me.Find(other); if (o != null) o.Exposure = Math.Max(0, o.Exposure + (int)(delta * mult)); }
            switch (p.Type)
            {
                case "left arm": Rel("left hand", 0.5); break;
                case "right arm": Rel("right hand", 0.5); break;
                case "left leg": Rel("left foot", 0.5); break;
                case "right leg": Rel("right foot", 0.5); break;
                case "left hand": Rel("left arm", 2); break;
                case "right hand": Rel("right arm", 2); break;
                case "left foot": Rel("left leg", 2); break;
                case "right foot": Rel("right leg", 2); break;
            }
        }

        static int RandomAdjust(int seed, int baseChance, int actionIndex) => Math.Clamp(baseChance + new Random(seed + actionIndex * 1000).Next(-15, 16), 0, 100);

        // ------------------------------------------------------------------------------------------------ one swing
        static void Attack(Fight f, Fighter att, Fighter def, Part target, Weapon w, SimResult res)
        {
            res.Swings[att.Index]++;
            int dex = att.Cfg.Dex;
            // attacker exposure
            if (w.IsBodyPart) Expose(att, att.Find(w.Type), 25 - dex);
            else if (w.TwoHanded && att.Off == null)
            { int s = (25 - dex) / 2; Expose(att, att.Find("left hand"), s); Expose(att, att.Find("left arm"), s); Expose(att, att.Find("right hand"), s); Expose(att, att.Find("right arm"), s); }
            else if (w == att.Off) { Expose(att, att.Find("left hand"), 25 - dex); Expose(att, att.Find("left arm"), 25 - dex); }
            else { Expose(att, att.Find("right hand"), 25 - dex); Expose(att, att.Find("right arm"), 25 - dex); }

            // proficiency
            int prof = !w.IsBodyPart ? att.Cfg.WeaponSkill : (int)Math.Round((double)(att.Cfg.WeaponSkill / 2), 0, MidpointRounding.ToNegativeInfinity);

            // defender's weapons
            bool hasShield = (def.Main?.IsShield ?? false) || (def.Off?.IsShield ?? false);
            bool hasParryWeapon = (def.Main?.IsWeapon ?? false) || (def.Off?.IsWeapon ?? false);
            bool noWeapons = !hasParryWeapon, bothWeapons = (def.Main?.IsWeapon ?? false) && (def.Off?.IsWeapon ?? false);
            // "disarm" is offered when the defender's weapon or sidearm slot falls back to a bare hand
            bool emptyHand = (noWeapons && def.Race.Main.EndsWith(" hand")) || (!bothWeapons && def.Race.Off.EndsWith(" hand"));

            var ch = Chances(f, def, att, target, w, prof);
            bool canDuck = !CantDuck(f, target.Type), canJump = !new[] { "head", "neck", "torso" }.Contains(target.Type);

            // defender's reaction
            string action;
            if (def.Unconscious > 0) action = "sustain";
            else if (def.Cfg.Reaction == 2) action = "sustain";
            else if (def.Cfg.Reaction == 1)
            {
                var opts = new List<(string, int)> { ("sustain", 0), ("duck", canDuck ? ch.duck : 0), ("jump", canJump ? ch.jump : 0), ("roll", ch.roll) };
                if (hasShield) opts.Add(("block", ch.block + def.Cfg.DefenseSkill * 4));
                if (hasParryWeapon) opts.Add(("parry", ch.parry));
                action = opts.OrderByDescending(o => o.Item2).First().Item1;
            }
            else
            {
                var opts = new List<string> { "sustain", "duck", "jump", "roll" };
                if (hasShield) opts.Add("block");
                if (emptyHand) opts.Add("disarm");
                if (hasParryWeapon) opts.Add("parry");
                action = opts[f.R.Next(opts.Count)];
            }

            f.Say($"{att.Name} swings {w.Name} at {def.Name}'s {target.Type}; {def.Name} tries to {action}.", SimLog.Attack);

            bool avoided = false;
            if (def.Cfg.Invocations.Contains("abjuration") && !def.Abjured)
            {
                def.Abjured = true; avoided = true; f.Say("A divine abjuration occurs!", SimLog.Avoid);
            }
            else
            {
                int roll = f.R.Next(0, 101);
                switch (action)
                {
                    case "parry":
                        if (hasParryWeapon && roll < ch.parry) { avoided = true; f.Say("  parried!", SimLog.Avoid); }
                        break;
                    case "block":
                        if (roll < ch.block + def.Cfg.DefenseSkill * 4)
                        {
                            avoided = true; f.Say("  blocked!", SimLog.Avoid);
                            foreach (var p in def.Parts) if (p != target) Expose(def, p, 15 - def.Cfg.Dex / 2);
                        }
                        break;
                    case "duck":
                        if (roll < ch.duck && canDuck)
                        {
                            avoided = true; f.Say("  ducked under it!", SimLog.Avoid);
                            Expose(def, def.Find("head"), 15 - def.Cfg.Dex); Expose(def, def.Find("neck"), 10 - def.Cfg.Dex); Expose(def, def.Find("torso"), 5 - def.Cfg.Dex);
                            foreach (var p in def.Parts) if (p.Type.EndsWith("shoulder")) Expose(def, p, 12 - def.Cfg.Dex);
                        }
                        break;
                    case "jump":
                        if (roll < ch.jump && canJump) { avoided = true; f.Say("  jumped over it!", SimLog.Avoid); }
                        foreach (var p in def.Parts)
                            if (p.Type.Contains("foot")) Expose(def, p, Math.Max(10 - def.Cfg.Dex, 1));
                            else if (p.Type.Contains("leg")) Expose(def, p, Math.Max(5 - def.Cfg.Dex / 2, 1));
                        def.CyclesSinceJump = 0;
                        break;
                    case "roll":
                        if (roll < ch.roll) { avoided = true; f.Say("  rolled away!", SimLog.Avoid); }
                        foreach (var p in def.Parts) Expose(def, p, -Math.Max(3, def.Cfg.Dex) * 6);
                        break;
                    case "disarm":
                        if (roll < ch.disarm && !w.IsBodyPart && (att.Main == w || att.Off == w))
                        {
                            f.Say($"  {def.Name}, while hit, disarms {att.Name}!", SimLog.Avoid);
                            if (att.Main == w) att.Main = null; else att.Off = null;
                        }
                        break;
                }
            }

            if (!avoided) { Damage(f, att, def, target, w, prof, res); }

            // cooldown
            if (att.QuickStrikeReady) { att.QuickStrikeReady = false; f.Say($"{att.Name} strikes faster than light!", SimLog.Attack); }
            else
            {
                double baseCd = 20.0 + (w.Weight / 1000) * Math.Max(0, 1 - 0.1 * (att.Cfg.Str - 1));
                double cd = f.Legacy ? baseCd * att.Speed : baseCd / att.Speed;
                att.Cooldown += (int)Math.Round(Math.Max(1, cd));
            }
        }

        static bool CantDuck(Fight f, string t)
        {
            if (f.Legacy) return new[] { "left lower leg", "right lower leg", "left upper leg", "right upper leg", "left foot", "right foot" }.Contains(t);
            return t.Contains("leg") || t.Contains("foot");
        }

        // Architect.CalculateSuccessChances
        static (int parry, int block, int duck, int jump, int roll, int disarm) Chances(Fight f, Fighter def, Fighter att, Part target, Weapon w, int attProf)
        {
            if (def.Unconscious > 0) return (0, 0, 0, 0, 0, 0);
            int lv = def.Cfg.DefenseSkill;
            int Calc(double prof, int b, int m) => (int)Math.Round(b + prof * m);
            int seed = f.ReactionSeed;
            string t = target.Type;
            bool affectsJump = t.Contains("head") || t.Contains("neck") || t.Contains("eye") || t.Contains("tooth") || t.Contains("core") || t.Contains("shoulder");
            bool affectsDuck = t.Contains("shard") || t.Contains("leg") || t.Contains("foot");
            float necMult = def.Race.Necessary.Contains(t) ? 1.15f : 1.0f;

            int parry = RandomAdjust(seed, Calc(lv, 50, 4), 1);
            string[] parryTypes = { "shortsword", "longsword", "battle axe", "rapier", "mace" };
            if (!(def.Off != null && parryTypes.Contains(def.Off.Type))) parry = (int)(parry * 0.9f);
            if (!(def.Main != null && parryTypes.Contains(def.Main.Type))) parry = (int)(parry * 0.9f);
            int block = 0;
            if ((def.Main?.IsShield ?? false) || (def.Off?.IsShield ?? false))
            {
                int tough = (def.Off?.IsShield ?? false ? def.Off.MatTough : 0) + (def.Main?.IsShield ?? false ? def.Main.MatTough : 0);
                block = RandomAdjust(seed, Calc(lv, 50 + tough, 4), 2);
            }
            int duck = Calc(lv, 50, 4), jump = Calc(lv, 50, 4);
            if (affectsDuck) duck = (int)(duck * 0.8f);
            if (affectsJump) jump = (int)(jump * 0.8f);
            int roll = RandomAdjust(seed, Calc(lv, 30, 4), 5);
            int disarm = RandomAdjust(seed, Calc(lv, 15, 6), 6);

            float mult = 1.0f;
            if (def.Destabilized > 0) mult *= 0.5f;
            float attProfImpact = 1.0f - attProf * 0.03f;
            float blind = def.Blind > 0 ? 0.5f : 1f;
            mult *= 1.0f - (def.TotalWeight / 1000f * 0.02f);
            mult *= Math.Clamp(1.0f - target.Exposure / 200f, 0f, 1f);
            float fin = mult * attProfImpact * necMult * blind;
            int C(int v) => Math.Clamp((int)(v * fin), 0, 100);
            return (C(parry), C(block), C(duck), C(jump), C(roll), C(disarm));
        }

        // Game1.CalculatePowerButAlsoDoAttack + Object.TakeDamageFromObject
        static void Damage(Fight f, Fighter att, Fighter def, Part target, Weapon w, int prof, SimResult res)
        {
            int power = (int)Math.Round((1.0 + 0.08 * att.Cfg.Str) * prof);
            if (att.SeveringStrikeReady) { def.Bleeding += 6; att.SeveringStrikeReady = false; f.Say("  The attack severs many critical veins!", SimLog.Damage); }

            Expose(def, target, -(15 * def.Cfg.Dex));
            double pm = 1, im = 1, bm = 1, em = 1;
            switch (w.DamageType)
            {
                case "piercing": pm = 1.0; im = 2.0; bm = 0.6; em = 1.5; break;
                case "slashing": pm = 1.1; im = 0.9; bm = 1.2; em = 1.3; break;
                case "thrashing": pm = 1.5; im = 0.3; bm = 1.5; em = 0.3; break;
                case "bashing": pm = 1.4; im = 1.8; bm = 0.3; em = 1.5; break;
            }
            double PF = 1 + power * 0.05, WF = 1 + w.Strength * 0.05, focusMod = 1 - 0.1 * def.Focus;
            int pain = (int)(20 * pm * PF * WF * focusMod), integ = (int)(20 * im * WF * PF), bleed = (int)(2 * bm * PF * WF), energy = (int)(10 * em * PF * WF);

            if (f.R.Next(100) < target.Coverage)
            {
                if (f.R.Next(100) < 20) { f.Say($"  fully deflected by {target.CoverageName}!", SimLog.Avoid); return; }
                pain /= 2; integ /= 2; bleed /= 2; energy /= 2;
                f.Say($"  stifled by {target.CoverageName}.", SimLog.Avoid);
            }
            int armorDamage = f.R.Next(3, Math.Max(power, 1) + 4);
            if (f.R.Next(100) < def.NaturalArmor) { def.NaturalArmor -= armorDamage; f.Say("  breaks through natural armor!", SimLog.Damage); }
            else if (def.NaturalArmor > 0) { def.NaturalArmor -= armorDamage; f.Say("  damages, but does not pierce, natural armor.", SimLog.Avoid); return; }

            res.Landed[att.Index]++;
            int before = target.Integrity;
            target.Integrity = f.Legacy ? Math.Max(0, w.Integrity - integ) : Math.Max(0, target.Integrity - integ);
            def.Bleeding += bleed; def.Pain += pain; def.Energy -= energy;
            f.Say($"  HIT {target.Type}: -{energy} energy, +{pain} pain, +{bleed} bleeding, integrity {before}->{target.Integrity}. ({def.Name}: {Math.Max(0, def.Energy):0}/{def.MaxEnergy:0})", SimLog.Damage);
            if (def.Energy <= 0) def.DeathCause = $"was struck down by {att.Name}'s {w.Name}";

            if (w.Type == "torso" && att.BodySlamReady)
            {
                att.BodySlamReady = false; def.Destabilized += (int)Math.Round(att.Energy / 2); def.Energy -= f.R.Next(5, 10);
                f.Say("  The attack is a destabilizing body slam!", SimLog.Damage);
            }
            else if ((w.Type.EndsWith("leg") || w.Type.EndsWith("foot")) && att.LegSweepReady)
            {
                att.LegSweepReady = false; def.Destabilized += (int)Math.Round(att.Energy / 2);
                f.Say("  The attack is a swift leg sweep!", SimLog.Damage);
            }
            if (def.Energy < 1 && att.FinaleReady) f.Say($"  {def.Name} radiates energy in a grand finale!", SimLog.Damage);
            att.FinaleReady = false;
            if (def.Cfg.Invocations.Contains("lightning")) { att.Energy -= 4; f.Say($"  Lightning arcs towards {att.Name}!", SimLog.Spell); if (att.Energy <= 0) att.DeathCause = "was struck by lightning"; }
        }

        // ------------------------------------------------------------------------------------------------ spells
        static void Cast(Fight f, Fighter me, Fighter foe, string spell, int cost)
        {
            me.Energy -= cost;
            me.Cooldown += (int)Math.Round(15 / me.Speed);
            int fo = me.Focus;
            switch (spell)
            {
                case "water bolt":
                    {
                        int e = f.R.Next(3, 6 + fo); foe.Energy -= e; foe.Destabilized += f.R.Next(0, 50); foe.Blind += f.R.Next(20, 40 + fo * 5);
                        foreach (var p in foe.Parts) p.Integrity -= 2;
                        f.Say($"{me.Name} casts water bolt: -{e} energy, {foe.Name} destabilized and blinded.", SimLog.Spell);
                        break;
                    }
                case "chaos flare":
                    {
                        foe.Fire += f.R.Next(2, 4); int e = f.R.Next(4, 8 + fo * 2); foe.Energy -= e; foe.Destabilized += f.R.Next(0, 50);
                        foreach (var p in foe.Parts) if (f.R.Next(0, 2) == 0) p.Integrity = f.Legacy ? p.Integrity - 10 + fo * 2 : p.Integrity - (10 + fo * 2);
                        f.Say($"{me.Name} casts chaos flare: -{e} energy, {foe.Name} set alight.", SimLog.Spell);
                        break;
                    }
                case "ice shock":
                    {
                        foe.Destabilized += f.R.Next(50, 101 + fo * 10);
                        foreach (var p in foe.Parts) if (f.R.Next(0, 2) == 0) p.Integrity = f.Legacy ? p.Integrity - 10 + fo : p.Integrity - (10 + fo);
                        f.Say($"{me.Name} casts ice shock: {foe.Name} destabilized.", SimLog.Spell);
                        break;
                    }
                case "flash flame":
                    foe.Fire += f.R.Next(3, 6);
                    f.Say($"{me.Name} casts flash flame: {foe.Name} set alight.", SimLog.Spell);
                    break;
            }
            foreach (var p in foe.Parts) p.Integrity = Math.Clamp(p.Integrity, 0, 100);
            if (foe.Energy <= 0) foe.DeathCause = $"was killed by {me.Name}'s {spell}";
        }

        // ================================================================================================ batches
        public class BatchStats
        {
            public int N, WinsA, WinsB, Draws; public double AvgSeconds, AvgSwingsA, AvgSwingsB, AvgLandedA, AvgLandedB;
            public Dictionary<string, int> CausesB = new(), CausesA = new();
            public double WinRateA => N == 0 ? 0 : 100.0 * WinsA / N;
        }

        public static BatchStats Batch(SimConfig a, SimConfig b, int n, int seed, bool legacy)
        {
            var s = new BatchStats { N = n };
            for (int i = 0; i < n; i++)
            {
                var r = Run(a, b, seed + i * 7919, legacy, false);
                if (r.Winner == 0) s.WinsA++; else if (r.Winner == 1) s.WinsB++; else s.Draws++;
                s.AvgSeconds += r.Seconds; s.AvgSwingsA += r.Swings[0]; s.AvgSwingsB += r.Swings[1]; s.AvgLandedA += r.Landed[0]; s.AvgLandedB += r.Landed[1];
                void Count(Dictionary<string, int> d, string c) { if (c == null) return; c = c.Contains("struck down") ? "struck down" : c; d[c] = d.TryGetValue(c, out var v) ? v + 1 : 1; }
                Count(s.CausesB, r.Cause[1]); Count(s.CausesA, r.Cause[0]);
            }
            if (n > 0) { s.AvgSeconds /= n; s.AvgSwingsA /= n; s.AvgSwingsB /= n; s.AvgLandedA /= n; s.AvgLandedB /= n; }
            return s;
        }

        /// <summary>A's win rate with each targeting strategy against B as configured (B keeps its own strategy).</summary>
        public static List<(string strategy, BatchStats stats)> CompareStrategies(SimConfig a, SimConfig b, int n, int seed, bool legacy)
        {
            var list = new List<(string, BatchStats)>();
            for (int s = 0; s < Strategies.Length; s++)
            {
                var ac = a.Clone(); ac.Strategy = s;
                list.Add((Strategies[s], Batch(ac, b, n, seed, legacy)));
            }
            return list;
        }
    }
}
