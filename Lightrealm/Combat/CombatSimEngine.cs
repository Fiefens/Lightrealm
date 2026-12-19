using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    // TEMPORARY COMBAT TEST TOOL

    public enum SimLog { Info, Attack, Avoid, Damage, Status, Death, Spell }

    public class SimRace
    {
        public string Name, Size;
        public string[] Parts;
        public string[] Necessary;
        public int NaturalArmor;
        public string Main, Off;
        public int PartStrength;    // Object.FindObjectGenericStrength() of the body-part material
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
        public HashSet<int> Lore = new HashSet<int>();
        public bool Construct, LowLight;
        public string Path; public int PathLevel;
        public SimConfig Clone()
        {
            var c = (SimConfig)MemberwiseClone();
            c.Spells = new HashSet<string>(Spells); c.Invocations = new HashSet<string>(Invocations); c.Skills = new HashSet<string>(Skills);
            c.Lore = new HashSet<int>(Lore);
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

    public static partial class CombatSimEngine
    {
        public static bool Proposed;

        public static Dictionary<string, (double Energy, double Power, double Speed)> RaceMods = new()
        {
            { "luminarch", (1.1, 1.0, 0.96) }, { "nightfell", (0.96, 1.12, 1.0) },   // as the game, 2026-11-20
        };
        static (double Energy, double Power, double Speed) Mods(string race) => RaceMods.TryGetValue(race, out var m) ? m : (1.0, 1.0, 1.0);
        // data
        static readonly string[] Humanoid = { "head", Loc.En("object.left_eye"), Loc.En("object.right_eye"), "neck", "left shoulder", "right shoulder", "left arm", "right arm",
                                              "left hand", "right hand", "left leg", "right leg", "left foot", "right foot", "torso" };
        static readonly string[] Shiba = { "head", Loc.En("object.left_eye"), Loc.En("object.right_eye"), "neck", Loc.En("game1.left_front_leg"), Loc.En("game1.right_front_leg"), Loc.En("creature_matrix.left_back_leg"), Loc.En("creature_matrix.right_back_leg"), "torso", "tail" };

        // World.cs race table
        public static readonly SimRace[] Races =
        {
            new SimRace("luminarch", "average", Humanoid, new[]{"head","torso","neck"}, 0, "right hand", "left hand", 4),
            new SimRace("nightfell", "average", Humanoid, new[]{"head","torso","neck"}, 0, "right hand", "left hand", 4),
            new SimRace("archaix",   "average", Humanoid, new[]{"head","torso","neck"}, 0, "right hand", "left hand", 4),
            new SimRace("moari", "large", new[]{"head","eye","neck",Loc.En("game1.left_front_leg"),Loc.En("game1.right_front_leg"),Loc.En("creature_matrix.left_back_leg"),Loc.En("creature_matrix.right_back_leg"),"torso"}, new[]{"head","torso","neck"}, 30, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), 4),
            new SimRace("felae", "small", Shiba, new[]{"head","torso"}, 1337, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), 4),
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
            new SimWeaponType("pike", "piercing", 2, 1800, true),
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
        public static readonly string[] InvocationList = { "lightning", "abjuration", "slashing" };
        public static readonly string[] SkillList = { Loc.En("fight_log.double_strike"), Loc.En("fight_log.quick_strike"), Loc.En("fight_log.severing_strike"), "body slam", "leg sweep", "finale", "concentration" };

        // runtime model
        class Part
        {
            public string Type; public int Integrity = 100, Exposure, Coverage; public string CoverageName;
        }

        class Weapon
        {
            public string Type, DamageType; public int Range, Weight, Integrity = 100, Strength; public bool TwoHanded, IsWeapon, IsBodyPart, IsShield;
            public int MatTough; public string Name;
        }

        partial class Fighter
        {
            public int Index; public string Name; public SimConfig Cfg; public SimRace Race;
            public List<Part> Parts = new List<Part>();
            public Weapon Main, Off;                     // held objects
            public List<(string item, int weight, (string part, int cov)[] cov, SimMaterial mat)> Clothing = new();
            public double Energy, MaxEnergy; public int Bleeding, Pain, Cooldown, Unconscious, Blind, Destabilized, Fire, ExtraFocusTicks, CyclesSinceJump = 999, NaturalArmor;
            public bool OnGround, Alive = true, Abjured, DoubleStrikeReady, QuickStrikeReady, SeveringStrikeReady, BodySlamReady, LegSweepReady, FinaleReady;
            public double Speed = 1.0;
            public double AttackMult = 1.0;              // Architect.ExtraAttackPowerPercentage
            public string DeathCause;
            // path rework P1
            public string Morale = "hold"; public int Band = 2; public bool Checked, SurrenderTried, Out;
            public List<double> SampleCycle = new(), SampleEnergy = new();
            public int Focus => Cfg.Focus + (ExtraFocusTicks > 0 ? 1 : 0);
            public bool Lore(int id) => Cfg.Lore.Contains(id);
            public Part Find(string t) => Parts.FirstOrDefault(p => p.Type == t);
            public Part MainApp => Find(Race.Main);
            public Part OffApp => Find(Race.Off);
            public int TotalWeight => Clothing.Sum(c => c.weight) + (Main?.Weight ?? 0) + (Off?.Weight ?? 0);
        }

        // fight state
        class Fight
        {
            public Random R; public bool Legacy; public List<(string, SimLog)> Log; public int ReactionSeed; public int Cycle;
            public void Say(string s, SimLog k) { Log?.Add((s, k)); }
        }

        // public API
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
            A.Foe = B; B.Foe = A;
            const int MaxCycles = 6000;   // 10 minutes of game time
            for (f.Cycle = 1; f.Cycle <= MaxCycles; f.Cycle++)
            {
                int first = f.R.Next(2);
                for (int k = 0; k < 2; k++)
                {
                    var me = fs[(first + k) % 2]; var foe = fs[(first + k + 1) % 2];
                    if (!me.Alive || !foe.Alive || me.Out || foe.Out)
                    {
                        continue;
                    }
                    if (me.FrozenUntil > f.Cycle)
                    {
                        continue; // Path of Time "stop": no upkeep, no turn (TimeFreeze)
                    }
                    Tick(f, me);
                    if (!me.Alive)
                    {
                        continue;
                    }
                    if (me.Cooldown > 0 || me.Unconscious > 0)
                    {
                        continue;
                    }
                    Act(f, me, foe, res);
                }
                if (!A.Alive || !B.Alive || A.Out || B.Out)
                {
                    break;
                }
            }
            res.Seconds = Math.Min(f.Cycle, MaxCycles) / 10.0;
            res.EnergyLeft[0] = Math.Max(0, A.Energy); res.EnergyLeft[1] = Math.Max(0, B.Energy);
            res.Cause[0] = A.Alive && !A.Out ? null : A.DeathCause; res.Cause[1] = B.Alive && !B.Out ? null : B.DeathCause;
            bool aUp = A.Alive && !A.Out, bUp = B.Alive && !B.Out;
            res.Winner = aUp && !bUp ? 0 : bUp && !aUp ? 1 : -1;
            if (A.Escaped || B.Escaped)
            {
                res.Winner = -1; // phased out of the fight: neither side won
            }
            f.Say(res.Winner == -1 ? (A.Alive ? $"Time out after {res.Seconds:0.0}s: a draw." : "Both fell: a draw.")
                                   : $"{fs[res.Winner].Name} wins after {res.Seconds:0.0}s. ({fs[1 - res.Winner].Name} {fs[1 - res.Winner].DeathCause})", SimLog.Death);
            res.Log = f.Log;
            return res;
        }

        public static string Describe(SimConfig c)
        {
            var sb = new StringBuilder();
            sb.Append(Races[c.Race].Name).Append(", ").Append(ArmorNames[c.Armor]);
            if (c.Shield > 0)
            {
                sb.Append(", ").Append(ShieldNames[c.Shield]);
            }
            sb.Append(", ").Append(c.Weapon == 0 ? "unarmed" : Materials[c.WeaponMat].Name + " " + Weapons[c.Weapon].Type);
            sb.Append($", STR{c.Str} DEX{c.Dex} AGI{c.Agi} END{c.End} FOC{c.Focus}, wpn lv{c.WeaponSkill} def lv{c.DefenseSkill}");
            if (c.Spells.Count > 0)
            {
                sb.Append($", spell power {c.SpellPower}");
            }
            sb.Append(", aims: ").Append(Strategies[c.Strategy]);
            var extra = c.Spells.Concat(c.Invocations).Concat(c.Skills).ToList();
            if (extra.Count > 0)
            {
                sb.Append(" [").Append(string.Join(", ", extra)).Append(']');
            }
            return sb.ToString();
        }

        // setup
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
                Wear("hood", 150, Linen, ("head", 5), ("neck", 6), (Loc.En("object.left_eye"), 8), (Loc.En("object.right_eye"), 8));
            }
            else if (c.Armor >= 2)
            {
                var m = c.Armor == 2 ? Materials[2] : c.Armor == 3 ? Materials[3] : Materials[4];
                Wear("helmet", 1500, m, ("head", 7), (Loc.En("object.left_eye"), 7), (Loc.En("object.right_eye"), 7));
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
                    if (bp != null && adj > bp.Coverage)
                    {
                        bp.Coverage = adj;
                        bp.CoverageName = cl.mat.Name + " " + cl.item;
                    }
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
            max = (int)(max * Mods(me.Race.Name).Energy);
            var sizeMult = new Dictionary<string, double> { { "smaller", 0.5 }, { "small", 0.75 }, { "medium", 0.9 }, { "average", 1.0 }, { "large", 1.5 } };
            if (sizeMult.TryGetValue(me.Race.Size, out var sm))
            {
                max = (int)(max * sm);
            }
            // PathLore.MaxEnergyMult: The Prism +5%, The Day +5%, The Night -2%
            double lm = 1 + (c.Lore.Contains(PathLore.Prism) ? .05 : 0) + (c.Lore.Contains(PathLore.Day) ? .05 : 0) - (c.Lore.Contains(PathLore.Night) ? .02 : 0);
            if (lm != 1)
            {
                max = (int)(max * lm);
            }
            me.MaxEnergy = me.Energy = max;

            // Architect.UpdateSelfActionsAndSuch "racial benefits"
            me.AttackMult = Mods(me.Race.Name).Power != 1.0 ? Mods(me.Race.Name).Power : c.Invocations.Contains("slashing") ? 6.0 : 1.0;
            if (Proposed)
            {
                me.AttackMult = Mods(me.Race.Name).Power * (c.Invocations.Contains("slashing") ? 1.25 : 1.0);
            }
            if (c.Lore.Contains(PathLore.Night))
            {
                me.AttackMult *= 1.06; // PathLore.AttackPowerMult
            }

            // ready-skills are usable once per district visit: arm them all for the fight
            me.DoubleStrikeReady = c.Skills.Contains(Loc.En("fight_log.double_strike"));
            me.QuickStrikeReady = c.Skills.Contains(Loc.En("fight_log.quick_strike"));
            me.SeveringStrikeReady = c.Skills.Contains(Loc.En("fight_log.severing_strike"));
            me.BodySlamReady = c.Skills.Contains("body slam");
            me.LegSweepReady = c.Skills.Contains("leg sweep");
            me.FinaleReady = c.Skills.Contains("finale");
            if (c.Skills.Contains("concentration"))
            {
                me.ExtraFocusTicks = 300;
            }
            if (me.P("Soul") >= 4)
            {
                me.Souls = SimSoulsHeld;
            }
            return me;
        }

        // per-cycle upkeep
        static bool IsLegLike(string t) => new[] { "leg", "tentacle", "wing", "fin", "sludge", "sphere", "shard" }.Any(t.Contains);

        static void Tick(Fight f, Fighter me)
        {
            // Architect.GetSpeed(false)
            int legs = me.Parts.Count(p => IsLegLike(p.Type));
            double legMod = legs == 0 ? 0.1 : legs == 1 ? 0.6 : legs == 2 ? 1.0 : 1.0 + Math.Min(0.1 * (legs - 2), 0.5);
            double raw = legMod * (f.Legacy ? 0.9 + me.Cfg.Agi * 0.05 : 0.95 + me.Cfg.Agi * 0.03);   // Architect.CalculateAgilityModifier
            // Architect.CalculateWeightPenaltyModifier
            if (!f.Legacy)
            {
                double worn = me.Clothing.Sum(cl => cl.weight) * 0.4;   // worn things count 0.4 of their weight (Architect.GetSpeed)
                double penalty = Math.Max(0, worn - 1000) / 10000 * (1 - 0.025 * (me.Cfg.End - 1)) * 0.5;
                raw *= Math.Max(0.3, 1 - penalty);
            }
            if (me.OnGround)
            {
                raw /= (2.0 - me.Focus * 0.05);
            }
            raw *= (me.Lore(PathLore.Quetzal) ? 1.05 : 1) * (me.Lore(PathLore.Day) ? 0.99 : 1);   // PathLore.SpeedMult
            raw *= ((me.P("Time") >= 2 ? 1.05 : 1) * (me.P("Body") >= 8 ? 1.3 : 1) * (me.Radiant > 0 ? 0.8 : 1));   // Time Quickened, Body LVL 8, radiant (Architect.GetSpeed)
            me.Speed = Math.Max(0.1, Math.Round(raw * Mods(me.Race.Name).Speed, 2));

            // fall down / get back up
            int standAt = me.Lore(PathLore.Moari) ? 15 : 30;
            bool canStand = me.Parts.Where(p => IsLegLike(p.Type) && p.Integrity >= standAt).Take(2).Count() == 2;
            if (!me.OnGround && !canStand)
            {
                me.OnGround = true;
                f.Say($"{me.Name} has fallen on the ground.", SimLog.Status);
            }
            else if (canStand && me.OnGround)
            {
                me.OnGround = false;
                me.Cooldown += (int)Math.Round((20 - me.Cfg.Agi) * me.Speed);
                f.Say($"{me.Name} gets back up.", SimLog.Status);
            }

            if (me.Energy <= 0)
            {
                Die(f, me);
                return;
            }

            int c = f.Cycle;
            if (Morale && !f.Legacy && c % 10 == 0)
            {
                CombatBrain.AddSample(me.SampleCycle, me.SampleEnergy, c, me.Energy); // CombatBrain.Tick
            }
            // broken necessary parts: +10 bleeding every 2 seconds
            if (c % 20 == 0)
            {
                bool intact = me.Race.Necessary.All(req => me.Parts.Any(bp => Normalize(bp.Type) == req && bp.Integrity > 0));
                if (!intact)
                {
                    me.Bleeding += 10;
                    f.Say($"{me.Name} is critically wounded and bleeding heavily!", SimLog.Status);
                }
            }
            // pain
            if (me.Pain > (f.Legacy ? 100 : 100 + 10 * Math.Max(0, me.Focus)))
            {
                me.Unconscious = Math.Max(50, me.Unconscious);
                me.Pain = 50;
                f.Say($"{me.Name} goes unconscious in pain.", SimLog.Status);
            }
            else if (f.R.Next(1, 1000) < (me.Pain - me.Focus * 10) && !me.Race.Name.StartsWith("shade"))
            {
                me.Cooldown += 5;
                f.Say($"{me.Name} falters in pain!", SimLog.Status);
            }
            if (me.Pain > 0 && f.R.Next(10) == 0)
            {
                me.Pain--;
            }

            // drop what you can't hold (Architect: hand < 60/50, arm < 60 / 50 - focus*3)
            DropCheck(f, me, true); DropCheck(f, me, false);

            // bleeding and fire, every second
            if (me.Bleeding > 0 && c % 10 == 0)
            {
                me.Energy -= me.Bleeding * (me.Lore(PathLore.Serpent) ? 0.7 : 1);
                if (me.Energy <= 0)
                {
                    me.DeathCause = Loc.En("architect.bled_to_death");
                }
                me.Bleeding--;
            }
            // Architect regen tick (every 10 cycles, not while burning): The Shobe +3 energy a second
            if (c % 20 == 0 && me.Fire <= 0 && me.Lore(PathLore.Shobe) && me.Energy > 0)
            {
                me.Energy = Math.Min(me.MaxEnergy, me.Energy + 3);
            }
            PathTick(f, me);
            if (me.Energy <= 0)
            {
                Die(f, me);
                return;
            }
            if (me.Fire > 0 && c % 10 == 0)
            {
                me.Energy -= Math.Min(5, me.Fire);
                if (me.Energy <= 0)
                {
                    me.DeathCause = Loc.En("architect.burned_to_death");
                }
                me.Fire--;
            }

            // blindness from damaged eyes
            var eyes = me.Parts.Where(p => p.Type.Contains("eye")).ToList();
            if (!f.Legacy && eyes.Count > 0 && eyes.All(e => e.Integrity < 70) && me.Blind == 0)
            {
                me.Blind = Blind(me, 500); f.Say($"{me.Name} has been struck blind!", SimLog.Status);
            }

            if (me.Blind > 0)
            {
                me.Blind--;
            }
            if (me.Destabilized > 0)
            {
                me.Destabilized--;
            }
            if (me.Unconscious > 0)
            {
                me.Unconscious--;
            }
            if (me.ExtraFocusTicks > 0)
            {
                me.ExtraFocusTicks--;
            }
            me.CyclesSinceJump++;
            if (me.Cooldown > 0)
            {
                me.Cooldown--;
            }
            if (me.Energy <= 0)
            {
                Die(f, me);
            }
        }

        static string Normalize(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"\s*\d+$", "");   // Game1.typeNormalizer

        // Architect.InflictBlind: The Nightfell halves blindness (rounded up)
        static int Blind(Fighter me, int cycles) => me.Lore(PathLore.Nightfell) && cycles > 0 ? (cycles + 1) / 2 : cycles;

        static readonly string[] SizeOrder = { "ethereal", "miniscule", "smaller", "small", "medium", "average", "large", "huge", "colossal", "archancient" };
        static double LoreDealt(Fighter att, Fighter def)
        {
            double m = 1;
            if (att.Lore(PathLore.Wyrm) && Array.IndexOf(SizeOrder, def.Race.Size) > Array.IndexOf(SizeOrder, att.Race.Size))
            {
                m *= 1.15;
            }
            if (att.Lore(PathLore.Calamity) && att.Energy < att.MaxEnergy / 2)
            {
                m *= 1.10;
            }
            return m;
        }

        static void DropCheck(Fight f, Fighter me, bool main)
        {
            var held = main ? me.Main : me.Off;
            if (held == null)
            {
                return;
            }
            var app = main ? me.MainApp : me.OffApp;
            if (app == null)
            {
                return;
            }
            int threshold = main ? 60 : 50;
            if (me.Lore(PathLore.Cassartrae))
            {
                threshold /= 2; // PathLore.HoldThresholdMult
            }
            bool drop = app.Integrity < threshold;
            string appName = main ? me.Race.Main : me.Race.Off;
            if (appName.EndsWith("hand"))
            {
                var arm = me.Find(appName.Replace("hand", "arm"));
                int t = main ? threshold : threshold - me.Focus * 3;
                if (arm != null && arm.Integrity < t)
                {
                    drop = true;
                }
            }
            if (held.TwoHanded)
            {
                int lt = me.Lore(PathLore.Cassartrae) ? 25 : 50, rt = me.Lore(PathLore.Cassartrae) ? 30 : 60;
                bool l = (me.OffApp?.Integrity ?? 100) < lt || (me.Find("left arm")?.Integrity ?? 100) < lt;
                bool r = (me.MainApp?.Integrity ?? 100) < rt || (me.Find("right arm")?.Integrity ?? 100) < rt;
                drop = l && r;
            }
            if (!drop)
            {
                return;
            }
            f.Say($"{me.Name} can no longer hold the {held.Name} with their {appName}.", SimLog.Status);
            if (main)
            {
                me.Main = null;
            }
            else
            {
                me.Off = null;
            }
        }

        static void Die(Fight f, Fighter me)
        {
            if (!me.Alive)
            {
                return;
            }
            if (PathRevive(f, me))
            {
                return; // Death LVL 8 / Soul phylactery
            }
            me.Alive = false; me.DeathCause ??= "ran out of energy";
            f.Say($"{me.Name} has fallen! ({me.DeathCause})", SimLog.Death);
        }

        // actions
        public static bool Morale = true;
        const double SimCourage = 1.5 * 0.1 + 2 * 0.03;

        static void MoraleCheck(Fight f, Fighter me)
        {
            if (!Morale || f.Legacy || me.Cfg.Construct)
            {
                return;
            }
            double frac = me.MaxEnergy > 0 ? Math.Clamp(me.Energy / me.MaxEnergy, 0, 1) : 1;
            double loss = CombatBrain.LossFrom(me.SampleCycle, me.SampleEnergy, f.Cycle, me.Energy, me.MaxEnergy);
            int band = frac >= 0.5 ? 2 : frac >= 0.3 ? 1 : 0;
            bool trigger = !me.Checked || band < me.Band;
            me.Checked = true; me.Band = band;
            if (!trigger)
            {
                return;
            }
            double m = CombatBrain.MoraleValue(SimCourage, 1, 1, frac, loss);
            me.Morale = CombatBrain.Breakpoint(m, !me.SurrenderTried, false, frac);
            if (me.Morale == "surrender")
            {
                me.SurrenderTried = true;
                me.Out = true;
                me.DeathCause = "surrendered";
                f.Say($"{me.Name} surrenders!", SimLog.Death);
            }
            else if (me.Morale == "flee")
            {
                me.Out = true;
                me.DeathCause = "fled";
                f.Say($"{me.Name}'s nerve breaks: they flee!", SimLog.Death);
            }
        }

        static void Act(Fight f, Fighter me, Fighter foe, SimResult res)
        {
            MoraleCheck(f, me);
            if (me.Out)
            {
                return;
            }
            // backing off: some turns on guard instead of attacking (CombatBrain.GuardThisTurn)
            if (me.Morale == "backoff" && f.R.Next(100) < CombatBrain.BackOffSkipPercent)
            {
                me.Cooldown += (int)Math.Round(5 / Math.Max(0.1, me.Speed));
                f.Say($"{me.Name} keeps their guard up.", SimLog.Info);
                return;
            }
            if (PathAct(f, me, foe))
            {
                return; // the path kit (EnemyAI.TryPath / TryNewPath, mirrored)
            }
            // EnemyAI.TryFixStance: reposition, or retract one limb, instead of attacking
            var exposure = me.Parts.Select(p => p.Exposure).ToList();
            if (f.R.Next(100) < CombatBrain.StanceChance(exposure))
            {
                me.Cooldown += Math.Max(1, (int)Math.Round(3 * me.Speed));
                int limb = CombatBrain.LimbToRetract(exposure);
                if (limb >= 0)
                {
                    Expose(me, me.Parts[limb], -100);
                    f.Say($"{me.Name} pulls back their {me.Parts[limb].Type}!", SimLog.Info);
                }
                else
                {
                    foreach (var p in me.Parts)
                    {
                        Expose(me, p, -(15 + me.Cfg.Dex));
                    }
                    f.Say($"{me.Name} repositions!", SimLog.Info);
                }
                return;
            }
            // Architect AI
            if (me.Cfg.Spells.Count > 0 && me.Cfg.SpellPower > 0 && !me.MeleeOnly && f.R.Next(2) == 0)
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
            if (mainW && offW)
            {
                w = f.R.Next(2) == 0 ? me.Main : me.Off;
            }
            else if (mainW)
            {
                w = me.Main;
            }
            else if (offW)
            {
                w = me.Off;
            }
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

        // targeting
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
                            if (held == null || app == null)
                            {
                                continue;
                            }
                            return app;
                        }
                        return Head();
                    }
                case 6:
                    {
                        if (foe.OnGround)
                        {
                            return Head();
                        }
                        var legs = parts.Where(p => IsLegLike(p.Type) && p.Integrity >= 30).OrderBy(p => p.Integrity).ToList();
                        return legs.Count > 0 ? legs[0] : Head();
                    }
                case 7:
                    {
                        if (foe.Blind > 0)
                        {
                            return Head();
                        }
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
                        foreach (var (p, l) in chances)
                        {
                            cum += l;
                            if (roll < cum)
                            {
                                return p;
                            }
                        }
                        return parts[0];
                    }
            }
        }

        // exposure
        static void Expose(Fighter me, Part p, int delta)
        {
            if (p == null)
            {
                return;
            }
            p.Exposure = Math.Max(0, p.Exposure + delta);
            void Rel(string other, double mult)
            {
                var o = me.Find(other);
                if (o != null)
                {
                    o.Exposure = Math.Max(0, o.Exposure + (int)(delta * mult));
                }
            }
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

        // one swing
        static void Attack(Fight f, Fighter att, Fighter def, Part target, Weapon w, SimResult res)
        {
            res.Swings[att.Index]++;
            int dex = att.Cfg.Dex;
            // attacker exposure
            if (w.IsBodyPart)
            {
                Expose(att, att.Find(w.Type), 25 - dex);
            }
            else if (w.TwoHanded && att.Off == null)
            {
                int s = (25 - dex) / 2;
                Expose(att, att.Find("left hand"), s);
                Expose(att, att.Find("left arm"), s);
                Expose(att, att.Find("right hand"), s);
                Expose(att, att.Find("right arm"), s);
            }
            else if (w == att.Off)
            {
                Expose(att, att.Find("left hand"), 25 - dex);
                Expose(att, att.Find("left arm"), 25 - dex);
            }
            else
            {
                Expose(att, att.Find("right hand"), 25 - dex);
                Expose(att, att.Find("right arm"), 25 - dex);
            }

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
            if (def.Unconscious > 0)
            {
                action = "sustain";
            }
            else if (def.Cfg.Reaction == 2)
            {
                action = "sustain";
            }
            else if (def.Cfg.Reaction == 1)
            {
                var opts = new List<(string, int)> { ("sustain", 0), ("duck", canDuck ? ch.duck : 0), ("jump", canJump ? ch.jump : 0), ("roll", ch.roll) };
                if (hasShield)
                {
                    opts.Add(("block", ch.block + def.Cfg.DefenseSkill * 4));
                }
                if (hasParryWeapon)
                {
                    opts.Add(("parry", ch.parry));
                }
                action = opts.OrderByDescending(o => o.Item2).First().Item1;
            }
            else
            {
                var opts = new List<string> { "sustain", "duck", "jump", "roll" };
                if (hasShield)
                {
                    opts.Add("block");
                }
                if (emptyHand)
                {
                    opts.Add("disarm");
                }
                if (hasParryWeapon)
                {
                    opts.Add("parry");
                }
                action = opts[f.R.Next(opts.Count)];
            }

            f.Say($"{att.Name} swings {w.Name} at {def.Name}'s {target.Type}; {def.Name} tries to {action}.", SimLog.Attack);

            bool avoided = PathPreRoll(f, att, def);   // decoys, S5 avoidance, shadow, Displacement
            if (avoided)
            {
            }
            else if (def.Cfg.Invocations.Contains("abjuration") && !def.Abjured)
            {
                def.Abjured = true; avoided = true; f.Say("A divine abjuration occurs!", SimLog.Avoid);
            }
            else
            {
                int roll = f.R.Next(0, 101);
                switch (action)
                {
                    case "parry":
                        if (hasParryWeapon && roll < ch.parry)
                        {
                            avoided = true;
                            f.Say("  parried!", SimLog.Avoid);
                        }
                        break;
                    case "block":
                        if (roll < ch.block + def.Cfg.DefenseSkill * 4)
                        {
                            avoided = true; f.Say("  blocked!", SimLog.Avoid);
                            foreach (var p in def.Parts)
                            {
                                if (p != target)
                                {
                                    Expose(def, p, 15 - def.Cfg.Dex / 2);
                                }
                            }
                        }
                        break;
                    case "duck":
                        if (roll < ch.duck && canDuck)
                        {
                            avoided = true; f.Say("  ducked under it!", SimLog.Avoid);
                            Expose(def, def.Find("head"), 15 - def.Cfg.Dex); Expose(def, def.Find("neck"), 10 - def.Cfg.Dex); Expose(def, def.Find("torso"), 5 - def.Cfg.Dex);
                            foreach (var p in def.Parts)
                            {
                                if (p.Type.EndsWith("shoulder"))
                                {
                                    Expose(def, p, 12 - def.Cfg.Dex);
                                }
                            }
                        }
                        break;
                    case "jump":
                        if (roll < ch.jump && canJump)
                        {
                            avoided = true;
                            f.Say("  jumped over it!", SimLog.Avoid);
                        }
                        foreach (var p in def.Parts)
                            if (p.Type.Contains("foot"))
                            {
                                Expose(def, p, Math.Max(10 - def.Cfg.Dex, 1));
                            }
                            else if (p.Type.Contains("leg"))
                            {
                                Expose(def, p, Math.Max(5 - def.Cfg.Dex / 2, 1));
                            }
                        def.CyclesSinceJump = 0;
                        break;
                    case "roll":
                        if (roll < ch.roll)
                        {
                            avoided = true;
                            f.Say("  rolled away!", SimLog.Avoid);
                        }
                        foreach (var p in def.Parts) Expose(def, p, -Math.Max(3, def.Cfg.Dex) * 6);
                        break;
                    case "disarm":
                        if (roll < ch.disarm && !w.IsBodyPart && (att.Main == w || att.Off == w))
                        {
                            f.Say($"  {def.Name}, while hit, disarms {att.Name}!", SimLog.Avoid);
                            if (att.Main == w)
                            {
                                att.Main = null;
                            }
                            else
                            {
                                att.Off = null;
                            }
                        }
                        break;
                }
            }

            if (!avoided)
            {
                Damage(f, att, def, target, w, prof, res);
            }
            if (att.Invisible)
            {
                att.Invisible = false; // attacking makes you visible (RuinInvisibility)
            }
            int st = att.P("Stars");
            if (st >= 2 && def.Alive && f.R.Next(100) < Math.Min(60, 30 + 5 * (st - 2)))   // Game1: falling star
            {
                f.Say("A star falls from the heavens!", SimLog.Spell);
                Star(f, att, def, st);
            }   // Stars: falling star; Shadow: attacking ruins invisibility

            // cooldown
            if (att.QuickStrikeReady)
            {
                att.QuickStrikeReady = false;
                f.Say($"{att.Name} strikes faster than light!", SimLog.Attack);
            }
            else
            {
                double baseCd = 20.0 + (Proposed ? w.Weight / 500.0 : w.Weight / 1000.0) * Math.Max(0, 1 - 0.1 * (att.Cfg.Str - 1));
                double cd = f.Legacy ? baseCd * att.Speed : baseCd / att.Speed;
                att.Cooldown += (int)Math.Round(Math.Max(1, cd));
            }
        }

        static bool CantDuck(Fight f, string t)
        {
            if (f.Legacy)
            {
                return new[] { Loc.En("game1.left_lower_leg"), Loc.En("game1.right_lower_leg"), Loc.En("game1.left_upper_leg"), Loc.En("game1.right_upper_leg"), "left foot", "right foot" }.Contains(t);
            }
            return t.Contains("leg") || t.Contains("foot");
        }

        // Architect.CalculateSuccessChances
        static (int parry, int block, int duck, int jump, int roll, int disarm) Chances(Fight f, Fighter def, Fighter att, Part target, Weapon w, int attProf)
        {
            if (def.Unconscious > 0)
            {
                return (0, 0, 0, 0, 0, 0);
            }
            int lv = def.Cfg.DefenseSkill;
            int Calc(double prof, int b, int m) => (int)Math.Round(b + prof * m);
            int seed = f.ReactionSeed;
            string t = target.Type;
            bool affectsJump = t.Contains("head") || t.Contains("neck") || t.Contains("eye") || t.Contains("tooth") || t.Contains("core") || t.Contains("shoulder");
            bool affectsDuck = t.Contains("shard") || t.Contains("leg") || t.Contains("foot");
            float necMult = def.Race.Necessary.Contains(t) ? 1.15f : 1.0f;

            int parry = RandomAdjust(seed, Calc(lv, 50, 4), 1);
            string[] parryTypes = { "shortsword", "longsword", "battle axe", "rapier", "mace" };
            if (!(def.Off != null && parryTypes.Contains(def.Off.Type)))
            {
                parry = (int)(parry * 0.9f);
            }
            if (!(def.Main != null && parryTypes.Contains(def.Main.Type)))
            {
                parry = (int)(parry * 0.9f);
            }
            int block = 0;
            if ((def.Main?.IsShield ?? false) || (def.Off?.IsShield ?? false))
            {
                int tough = (def.Off?.IsShield ?? false ? def.Off.MatTough : 0) + (def.Main?.IsShield ?? false ? def.Main.MatTough : 0);
                block = RandomAdjust(seed, Calc(lv, 50 + tough, 4), 2);
            }
            int duck = Calc(lv, 50, 4), jump = Calc(lv, 50, 4);
            if (Proposed)
            {
                int agi = (int)Math.Round(def.Cfg.Agi * 1.5), foc = (int)Math.Round(def.Focus * 1.5);
                duck += agi;
                jump += agi;
                parry += foc;
                if (block > 0)
                {
                    block += foc;
                }
            }
            if (affectsDuck)
            {
                duck = (int)(duck * 0.8f);
            }
            if (affectsJump)
            {
                jump = (int)(jump * 0.8f);
            }
            int roll = RandomAdjust(seed, Calc(lv, 30, 4), 5) + (Proposed ? (int)Math.Round(def.Cfg.Agi * 1.5) : 0);
            int disarm = RandomAdjust(seed, Calc(lv, 15, 6), 6);

            float mult = 1.0f;
            if (def.Destabilized > 0)
            {
                mult *= 0.5f;
            }
            float attProfImpact = 1.0f - attProf * 0.03f;
            float blind = def.Blind > 0 ? 0.5f : 1f;
            mult *= 1.0f - (def.TotalWeight / 1000f * 0.02f);
            mult *= Math.Clamp(1.0f - target.Exposure / 200f, 0f, 1f);
            float fin = mult * attProfImpact * necMult * blind;
            if (def.Lore(PathLore.Shade) && def.Cfg.LowLight)
            {
                fin *= 1.15f; // PathLore.ReactionMult
            }
            if (def.SoulburnCycles > 0)
            {
                fin *= 1.1f; // Path of Soul: soulburn +10% reaction chance
            }
            int fel = def.Lore(PathLore.Felae) ? 5 : 0;                        // PathLore.FelaeBonus
            int C(int v, int plus = 0) => Math.Clamp((int)(v * fin) + plus, 0, 100);
            return (C(parry), C(block), C(duck, fel), C(jump), C(roll, fel), C(disarm));
        }

        // Game1.CalculatePowerButAlsoDoAttack + Object.TakeDamageFromObject
        static void Damage(Fight f, Fighter att, Fighter def, Part target, Weapon w, int prof, SimResult res)
        {
            double powerD = (1.0 + 0.08 * att.Cfg.Str) * prof * (f.Legacy ? 1.0 : att.AttackMult);
            powerD *= LoreDealt(att, def);                                                 // PathLore.DealtMult
            if (def.Lore(PathLore.Guardian) && att.Cfg.Construct)
            {
                powerD *= 0.85; // PathLore.TakenPowerMult
            }
            powerD = PathPower(att, w, powerD);                                             // soulburn, temper/blessed, Body LVL 4
            int power = (int)Math.Round(powerD);
            if (att.SeveringStrikeReady)
            {
                def.Bleeding += 6;
                att.SeveringStrikeReady = false;
                f.Say("  The attack severs many critical veins!", SimLog.Damage);
            }

            Expose(def, target, -(15 * def.Cfg.Dex));
            double pm = 1, im = 1, bm = 1, em = 1;
            switch (w.DamageType)
            {
                case "piercing": pm = 1.0; im = 2.0; bm = 0.6; em = 1.5; break;
                case "slashing": pm = 1.1; im = 0.9; bm = 1.2; em = 1.3; break;
                case "thrashing": pm = 1.5; im = Proposed ? 0.45 : 0.3; bm = 1.5; em = Proposed ? 0.6 : 0.3; break;
                case "bashing": pm = 1.4; im = 1.8; bm = 0.3; em = 1.5; break;
            }
            double PF = 1 + (f.Legacy ? power : powerD) * 0.05, WF = 1 + w.Strength * 0.05, focusMod = f.Legacy ? 1 - 0.1 * def.Focus : Math.Max(0.1, 1 - 0.1 * def.Focus);
            int pain = (int)(20 * pm * PF * WF * focusMod), integ = (int)(20 * im * WF * PF), bleed = (int)(2 * bm * PF * WF), energy = (int)(10 * em * PF * WF);

            if (f.R.Next(100) < target.Coverage)
            {
                if (f.R.Next(100) < 20)
                {
                    f.Say($"  fully deflected by {target.CoverageName}!", SimLog.Avoid);
                    return;
                }
                pain /= 2; integ /= 2; bleed /= 2; energy /= 2;
                f.Say($"  stifled by {target.CoverageName}.", SimLog.Avoid);
            }
            int armorDamage = f.R.Next(3, Math.Max(power, 1) + 4);
            if (f.R.Next(100) < def.NaturalArmor)
            {
                def.NaturalArmor -= armorDamage;
                f.Say("  breaks through natural armor!", SimLog.Damage);
            }
            else if (def.NaturalArmor > 0)
            {
                def.NaturalArmor -= armorDamage;
                f.Say("  damages, but does not pierce, natural armor.", SimLog.Avoid);
                return;
            }

            res.Landed[att.Index]++;
            int before = target.Integrity;
            if (def.Lore(PathLore.Photonexus))
            {
                integ = (int)(integ * 0.8); // PathLore.IntegrityTaken
            }
            target.Integrity = f.Legacy ? Math.Max(0, w.Integrity - integ) : Math.Max(0, target.Integrity - integ);
            energy += PathOnLanded(f, att, def, w);   // seared weapon +8, Body radiant, Storms +5 charge
            def.Bleeding += bleed; def.Pain += pain; def.Energy -= energy;
            f.Say($"  HIT {target.Type}: -{energy} energy, +{pain} pain, +{bleed} bleeding, integrity {before}->{target.Integrity}. ({def.Name}: {Math.Max(0, def.Energy):0}/{def.MaxEnergy:0})", SimLog.Damage);
            if (def.Energy <= 0)
            {
                def.DeathCause = $"was struck down by {att.Name}'s {w.Name}";
            }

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
            if (def.Energy < 1 && att.FinaleReady)
            {
                f.Say($"  {def.Name} radiates energy in a grand finale!", SimLog.Damage);
            }
            att.FinaleReady = false;
            if (def.Cfg.Invocations.Contains("lightning"))
            {
                att.Energy -= 4;
                f.Say($"  Lightning arcs towards {att.Name}!", SimLog.Spell);
                if (att.Energy <= 0)
                {
                    att.DeathCause = "was struck by lightning";
                }
            }
            // PathLore.OnMeleeHitTaken: The Cnidriarch, 5% to stun the attacker for 15 cycles
            if (def.Lore(PathLore.Cnidriarch) && f.R.Next(100) < 5)
            {
                att.Unconscious = Math.Max(att.Unconscious, 15);
                f.Say($"  {att.Name} is stung by starlight and stunned!", SimLog.Status);
            }
        }

        // spells
        static void Cast(Fight f, Fighter me, Fighter foe, string spell, int cost)
        {
            me.Energy -= cost;
            me.Cooldown += (int)Math.Round(15 / me.Speed);
            if (PathEatSpell(f, me, foe, spell))
            {
                return; // Path of Void: the void swallows it
            }
            int fo = me.Focus;
            switch (spell)
            {
                case "water bolt":
                    {
                        int e = f.R.Next(3, 6 + fo); e = (int)(e * LoreDealt(me, foe)); foe.Energy -= e; foe.Destabilized += f.R.Next(0, 50); foe.Blind += Blind(foe, f.R.Next(20, 40 + fo * 5));
                        foreach (var p in foe.Parts) p.Integrity -= 2;
                        f.Say($"{me.Name} casts water bolt: -{e} energy, {foe.Name} destabilized and blinded.", SimLog.Spell);
                        break;
                    }
                case "chaos flare":
                    {
                        foe.Fire += f.R.Next(2, 4); int e = f.R.Next(4, 8 + fo * 2); e = (int)(e * LoreDealt(me, foe)); foe.Energy -= e; foe.Destabilized += f.R.Next(0, 50);
                        foreach (var p in foe.Parts)
                        {
                            if (f.R.Next(0, 2) == 0)
                            {
                                p.Integrity = f.Legacy ? p.Integrity - 10 + fo * 2 : p.Integrity - (10 + fo * 2);
                            }
                        }
                        f.Say($"{me.Name} casts chaos flare: -{e} energy, {foe.Name} set alight.", SimLog.Spell);
                        break;
                    }
                case "ice shock":
                    {
                        foe.Destabilized += f.R.Next(50, 101 + fo * 10);
                        foreach (var p in foe.Parts)
                        {
                            if (f.R.Next(0, 2) == 0)
                            {
                                p.Integrity = f.Legacy ? p.Integrity - 10 + fo : p.Integrity - (10 + fo);
                            }
                        }
                        f.Say($"{me.Name} casts ice shock: {foe.Name} destabilized.", SimLog.Spell);
                        break;
                    }
                case "flash flame":
                    if (f.Legacy)
                    {
                        foe.Fire += f.R.Next(3, 6);
                        f.Say($"{me.Name} casts flash flame: {foe.Name} set alight.", SimLog.Spell);
                        break;
                    }
                    {
                        // Architect.CastSpell: they catch fire and the heat saps their energy
                        foe.Fire += f.R.Next(6, 10 + fo / 2); int e = f.R.Next(4, 8 + fo); e = (int)(e * LoreDealt(me, foe)); foe.Energy -= e;

                        f.Say($"{me.Name} casts flash flame: -{e} energy, {foe.Name} set alight.", SimLog.Spell);
                    }
                    break;
            }
            foreach (var p in foe.Parts) p.Integrity = Math.Clamp(p.Integrity, 0, 100);
            if (foe.Energy <= 0)
            {
                foe.DeathCause = $"was killed by {me.Name}'s {spell}";
            }
        }

        // batches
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
                if (r.Winner == 0)
                {
                    s.WinsA++;
                }
                else if (r.Winner == 1)
                {
                    s.WinsB++;
                }
                else
                {
                    s.Draws++;
                }
                s.AvgSeconds += r.Seconds; s.AvgSwingsA += r.Swings[0]; s.AvgSwingsB += r.Swings[1]; s.AvgLandedA += r.Landed[0]; s.AvgLandedB += r.Landed[1];
                void Count(Dictionary<string, int> d, string c)
                {
                    if (c == null)
                    {
                        return;
                    }
                    c = c.Contains("struck down") ? "struck down" : c;
                    d[c] = d.TryGetValue(c, out var v) ? v + 1 : 1;
                }
                Count(s.CausesB, r.Cause[1]); Count(s.CausesA, r.Cause[0]);
            }
            if (n > 0)
            {
                s.AvgSeconds /= n;
                s.AvgSwingsA /= n;
                s.AvgSwingsB /= n;
                s.AvgLandedA /= n;
                s.AvgLandedB /= n;
            }
            return s;
        }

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

        public static int RunGroup(List<SimConfig> a, List<SimConfig> b, int seed)
        {
            var f = new Fight { R = new Random(seed) };
            f.ReactionSeed = f.R.Next(1, 100000);
            var A = a.Select((c, i) => Build(c, 0, "A" + i)).ToList();
            var B = b.Select((c, i) => Build(c, 1, "B" + i)).ToList();
            var res = new SimResult();
            static bool Up(Fighter x) => x.Alive && !x.Out && !x.Escaped;
            var all = A.Concat(B).ToList();
            const int MaxCycles = 6000;
            for (f.Cycle = 1; f.Cycle <= MaxCycles; f.Cycle++)
            {
                for (int i = all.Count - 1; i > 0; i--) { int j = f.R.Next(i + 1); (all[i], all[j]) = (all[j], all[i]); }
                foreach (var me in all)
                {
                    if (!Up(me))
                    {
                        continue;
                    }
                    var foes = me.Index == 0 ? B : A;
                    if (me.Foe == null || !Up(me.Foe))
                    {
                        var live = foes.Where(Up).ToList();
                        if (live.Count == 0)
                        {
                            break;
                        }
                        me.Foe = live[f.R.Next(live.Count)];
                    }
                    if (me.FrozenUntil > f.Cycle)
                    {
                        continue;
                    }
                    Tick(f, me);
                    if (!me.Alive)
                    {
                        continue;
                    }
                    if (me.Cooldown > 0 || me.Unconscious > 0)
                    {
                        continue;
                    }
                    Act(f, me, me.Foe, res);
                }
                bool aUp = A.Any(Up), bUp = B.Any(Up);
                if (!aUp || !bUp)
                {
                    return aUp ? 0 : bUp ? 1 : -1;
                }
            }
            return -1;
        }
    }
}
