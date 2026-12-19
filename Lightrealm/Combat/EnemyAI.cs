using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class EnemyAI
    {
        // tuning
        public static class Tuning
        {
            // healing items: chance per item slot, by level
            public static int HealItemChance(int level) => Math.Min(90, 20 + level * 10);
            public static int MaxHealItems(int level) => level >= 7 ? 3 : level >= 4 ? 2 : 1;

            // skills (level 2+)
            public static readonly HashSet<string> SkilledProfessions = new() { "assassin", "rogue", "hunter", "adventurer", "scout" };
            public const int BaseSkillChance = 25, SkilledProfessionChance = 60, SecondSkillChance = 15;

            // paths (level 3+)
            public static int PathChance(int level) => level >= 5 ? 50 : level >= 3 ? 30 : 0;

            // invocations
            public const int CalamityInvocationChance = 8, CasterInvocationChance = 40, ColossalInvocationChance = 60;
            public static readonly string[] Invocations = { "shadows", "lightning", "mindreaving", "siphoning", "slashing", "abjuration" };

            // in a fight, per turn
            public const int HealBelowPercent = 35, HealTryChance = 60;
            public const int SkillTryChance = 30, PathTryChance = 55, MindreaveTryChance = 50;
            public const int LifeAllyChance = 60, DeathAllyChance = 40;
            public const int ShadowSlipChance = 45, ShadowStayTurns = 2, ShadowStealthCap = 75;
            public const int SecondBeastFrom = 5, EnemyThralls = 2;

            // throwers (kitted fighters only): how often, and who
            public const int ThrowerChance = 15, ThrowFromBeyond = 3;
            public static readonly HashSet<string> ThrowerProfessions = new HashSet<string> { "hunter", "scout", "thief", "rogue", "assassin", "bandit", "outlaw", "mercenary", "raider", "vagabond", "adventurer", "spy", "guard", "swashbuckler", "duelist" };
        }

        static readonly string[] PathNames = { "shadow", "life", "death", "stars", "heat", "body", "reality", "light", "time", "illusions", "ethereality", "void", "storms", "forge", "lore", "soul" };
        static SerializableRandom R => Game1.GameWorld.rnd;
        static bool InParty(Architect a) => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;

        // the kit
        public static void ArmFromPack(Architect a)
        {
            if (a == null || !a.IsAlive || InParty(a) || EnemyPaths.Unarmed(a))
            {
                return;
            }
            if (a.MainHeldObject == null)
            {
                var weapon = a.Inventory.Where(o => o != null && o.IsWeapon && o.Type != "shield" && !Game1.ToolLike(o)).OrderByDescending(o => o.IsTwoHanded ? 0 : 1).ThenBy(o => o.ID).FirstOrDefault();
                if (weapon != null && !(weapon.IsTwoHanded && a.OffHeldObject != null))
                {
                    a.Inventory.Remove(weapon);
                    a.MainHeldObject = weapon;
                }
            }
            if (a.OffHeldObject == null && !(a.MainHeldObject?.IsTwoHanded ?? false) && !a.IsThrower)   // (a thrower keeps a hand free)
            {
                var shield = a.Inventory.Where(o => o != null && o.Type == "shield").OrderBy(o => o.ID).FirstOrDefault();
                if (shield != null)
                {
                    a.Inventory.Remove(shield);
                    a.OffHeldObject = shield;
                }
            }
        }

        public static void RollKit(Architect a)
        {
            if (a != null && !InParty(a))
            {
                ArmFromPack(a);
            }
            if (a == null || a.KitRolled || InParty(a) || !a.IsAlive || a.Transient)
            {
                return;
            }
            a.KitRolled = true;
            var w = Game1.GameWorld;
            int lvl = a.Level;
            bool humanoid = w.HumanoidRaces.Contains(a.Race) || w.ExtraRaces.Contains(a.Race);
            if (!humanoid)
            {
                return; // beasts and constructs keep their own powers
            }

            // healing items
            for (int i = 0; i < Tuning.MaxHealItems(lvl); i++)
                if (R.Next(100) < Tuning.HealItemChance(lvl))
                {
                    a.Inventory.Add(HealingItem(a));
                }

            // skills
            if (lvl >= 2 && w.AllSkills.Count() > 0)
            {
                int n = 0;
                string p = a.Profession ?? "";
                if (p == "archduelist")
                {
                    n = 3;
                }
                else if (p == "duelist")
                {
                    n = R.Next(2, 4);
                }
                else if (Tuning.SkilledProfessions.Contains(p))
                {
                    n = (R.Next(100) < Tuning.SkilledProfessionChance ? 1 : 0) + (R.Next(100) < Tuning.SecondSkillChance ? 1 : 0);
                }
                else
                {
                    n = R.Next(100) < Tuning.BaseSkillChance ? 1 : 0;
                }
                var pool = w.AllSkills.Where(s => !a.SkillsKnown.Contains(s)).ToList();
                for (int i = 0; i < n && pool.Count > 0; i++) { var s = pool[R.Next(pool.Count)]; a.SkillsKnown.Add(s); pool.Remove(s); }
            }

            // one path, if they don't already walk one
            EnemyPaths.Give(a);
            Tomes.Carry(a);

            // now and then a fighter who'd carry knives is a thrower
            if (Tuning.ThrowerProfessions.Contains(a.Profession ?? "") && !EnemyPaths.Unarmed(a) && !(a.MainHeldObject?.IsTwoHanded ?? false) && R.Next(100) < Tuning.ThrowerChance)
            {
                a.IsThrower = true;
                var metal = a.FavoriteMetal ?? w.Metals.FirstOrDefault();
                int daggers = R.Next(4, 7);
                for (int i = 0; i < daggers && metal != null; i++) a.Inventory.Add(new Object(null, "dagger", new EntityList<Material> { metal }, null));
                if (a.OffHeldObject != null && a.MainHeldObject != null)
                {
                    a.Inventory.Add(a.OffHeldObject);
                    a.OffHeldObject = null;
                }
            }

            // an invocation
            if (a.Invocations.Count == 0)
            {
                int chance = 0;
                if (w.Colossals.Contains(a))
                {
                    chance = Tuning.ColossalInvocationChance;
                }
                else if (a.Profession == "warlock" || a.Profession == "sorcerer")
                {
                    chance = Tuning.CasterInvocationChance;
                }
                else if (lvl >= 6 && w.Calamity.Contains(a))
                {
                    chance = Tuning.CalamityInvocationChance;
                }
                if (chance > 0 && R.Next(100) < chance)
                {
                    a.Invocations.Add(Tuning.Invocations[R.Next(Tuning.Invocations.Length)]);
                }
            }
            CapGearToPlace(a);
            a.UpdateNames();
        }

        public static int MetalCap(Location l)
        {
            if (l == null)
            {
                return 16;
            }
            if (Clearings.Is(l))
            {
                return 4;
            }
            switch (l.Type)
            {
                case "keep": case "outpost": return 8;
                case "tower": return 10;
                case "fortress": return 12;
                case "monument": return 14;
            }
            return Game1.GameWorld.ProcgenStructures.Contains(l.Type) ? 8 : 16;
        }

        public static void CapGearToPlace(Architect a)
        {
            var w = Game1.GameWorld;
            int cap = MetalCap(a.HomeLocation ?? a.Location);
            if (cap >= 16 || w.Metals.Count == 0)
            {
                return;
            }
            var allowed = w.Metals.Where(m => m.Toughness <= cap).ToList();
            if (allowed.Count == 0)
            {
                return;
            }
            int best = allowed.Max(m => m.Toughness);
            var top = allowed.Where(m => m.Toughness == best).OrderBy(m => m.Name).ToList();
            if (a.FavoriteMetal != null && a.FavoriteMetal.Toughness > cap)
            {
                a.FavoriteMetal = top[R.Next(top.Count)];
            }

            void Cap(Object o)
            {
                if (o == null || o.IsBodyPart)
                {
                    return;
                }
                for (int i = 0; i < o.Materials.Count; i++)
                    if (o.Materials[i].Type == "metal" && o.Materials[i].Toughness > cap)
                    {
                        o.Materials[i] = a.FavoriteMetal != null && a.FavoriteMetal.Toughness <= cap ? a.FavoriteMetal : top[0];
                    }
                foreach (var c in o.ContainedObjects) Cap(c);
            }
            Cap(a.MainHeldObject);
            Cap(a.OffHeldObject);
            foreach (var o in a.Inventory) Cap(o);
            foreach (var o in a.Clothing) Cap(o);
        }

        static Object HealingItem(Architect a)
        {
            var w = Game1.GameWorld;
            switch (R.Next(3))
            {
                case 0: return new Object(null, "salve", new EntityList<Material> { a.Location?.Region?.HarvestableFiber ?? w.Fibers[0] }, null);
                case 1: return new Object(null, "bandage", new EntityList<Material> { a.Location?.HomeCivilization?.CulturalCloth ?? w.Fibers[0] }, null);
                default: return new Object(null, "vial", new EntityList<Material> { w.Glass, w.Vitalium }, null);
            }
        }

        // the path a character walks, as their name tag ("heatpather"), or null
        public static string PatherName(Architect a)
        {
            if (a == null)
            {
                return null;
            }
            int best = 0; string name = null;
            void Check(int lvl, string n)
            {
                if (lvl > best)
                {
                    best = lvl;
                    name = n;
                }
            }
            Check(a.PathOfShadowLevel, "shadow"); Check(a.PathOfLifeLevel, "life"); Check(a.PathOfDeathLevel, "death"); Check(a.PathOfStarsLevel, "stars");
            Check(a.PathOfHeatLevel, "heat"); Check(a.PathOfBodyLevel, "body"); Check(a.PathOfRealityLevel, "reality"); Check(a.PathOfLightLevel, "light");
            Check(a.PathOfTimeLevel, "time"); Check(a.PathOfIllusionsLevel, "illusions"); Check(a.PathOfEtherealityLevel, "ethereality"); Check(a.PathOfVoidLevel, "void");
            Check(a.PathOfStormsLevel, "storms"); Check(a.PathOfForgeLevel, "forge"); Check(a.PathOfLoreLevel, "lore"); Check(a.PathOfSoulLevel, "soul");
            return name == null ? null : name + Loc.En("enemy_ai.pather");
        }

        // district load
        public static void OnDistrictLoad(District d)
        {
            var w = Game1.GameWorld;
            if (w?.GamePlayerAssociation?.ActiveParty == null)
            {
                return;
            }
            var people = Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && !InParty(a) && !a.Transient && a.District == d).OrderBy(a => a.ID).ToList();
            foreach (var a in people)
            {
                RollKit(a);
                ClampPaths(a);
                a.UsedSkills = new EntityList<Entity>();
                a.ShadowTurns = 0;
                a.FollowUpWeapon = null;
                if (a.PathOfLifeLevel > 0 && (EnemyPaths.Free && EnemyPaths.Hostile(a) || R.Next(100) < Tuning.LifeAllyChance))
                {
                    SpawnCompanion(a, false);
                    if (a.PathOfLifeLevel >= Tuning.SecondBeastFrom && EnemyPaths.Hostile(a))
                    {
                        SpawnCompanion(a, false);
                    }
                }
                else if (a.PathOfDeathLevel >= 2 && R.Next(100) < Tuning.DeathAllyChance)
                {
                    SpawnCompanion(a, true);
                }
            }
        }

        public static void ClampPaths(Architect a)
        {
            if (a == null || InParty(a) || a.Level >= 9 || EnemyPaths.Free || Game1.GameWorld.Realm != null)
            {
                return; // (realms set their people by hand)
            }
            int max = Math.Max(1, a.Level - 1);
            a.PathOfShadowLevel = Math.Min(a.PathOfShadowLevel, max); a.PathOfLifeLevel = Math.Min(a.PathOfLifeLevel, max);
            a.PathOfDeathLevel = Math.Min(a.PathOfDeathLevel, max); a.PathOfStarsLevel = Math.Min(a.PathOfStarsLevel, max);
            a.PathOfHeatLevel = Math.Min(a.PathOfHeatLevel, max); a.PathOfBodyLevel = Math.Min(a.PathOfBodyLevel, max);
            a.PathOfRealityLevel = Math.Min(a.PathOfRealityLevel, max); a.PathOfLightLevel = Math.Min(a.PathOfLightLevel, max);
            a.PathOfTimeLevel = Math.Min(a.PathOfTimeLevel, max); a.PathOfIllusionsLevel = Math.Min(a.PathOfIllusionsLevel, max);
            a.PathOfEtherealityLevel = Math.Min(a.PathOfEtherealityLevel, max); a.PathOfVoidLevel = Math.Min(a.PathOfVoidLevel, max);
            a.PathOfStormsLevel = Math.Min(a.PathOfStormsLevel, max); a.PathOfForgeLevel = Math.Min(a.PathOfForgeLevel, max);
            a.PathOfLoreLevel = Math.Min(a.PathOfLoreLevel, max); a.PathOfSoulLevel = Math.Min(a.PathOfSoulLevel, max);
        }

        static void SpawnCompanion(Architect master, bool undead)
        {
            var w = Game1.GameWorld;
            Race race = master.Location?.AnimalRace ?? (w.WildRaces.Count > 0 ? w.WildRaces[R.Next(w.WildRaces.Count)] : null);
            if (race == null || master.Block == null)
            {
                return;
            }
            var a = new Architect("", Game1.Sexes[R.Next(2)], race, 10, "beast", new EntityList<Object>(), master.Location, master.District, master.Block, "", 2, false);
            a.Name = w.GenerateUniqueArchitectName(a);
            a.PopulateSelf(false);
            a.Block = master.Block;
            a.Room = master.Room;
            if (a.Room != null)
            {
                a.Room.Architects.Add(a);
            }
            else
            {
                a.Block.Architects.Add(a);
            }
            a.Transient = true;          // District.Unload removes it
            a.KitRolled = true;
            a.SummonerId = master.ID;
            if (undead)
            {
                a.IsUndead = true;
                a.UndeadCreator = master;
            }
            a.UpdateNames();
            Game1.LoadedArchitects.Add(a);
        }

        // the brain
        public static bool TryAct(Architect self, Architect target)
        {
            ArmFromPack(self);   // (going for someone: hands full first)
            if (self == null || target == null || InParty(self) || !self.IsAlive || self.CooldownCycles > 0)
            {
                return false;
            }
            if (self.UnconsciousCycles > 0 || self.HoldCycles > 0)
            {
                return false;
            }
            if (TimeFreeze.IsFrozen(self))
            {
                return false; // Path of Time "stop"
            }
            var w = Game1.GameWorld;
            bool humanoid = w.HumanoidRaces.Contains(self.Race) || w.ExtraRaces.Contains(self.Race);

            // my companions fight what I fight
            foreach (var ally in Area(self).Where(x => x != self && x.IsAlive && x.SummonerId == self.ID))
            {
                ally.Task = "killtarget"; ally.TargetArchitect = target; ally.CyclesLeftInTask = 1000;
                ally.Target = (target.Location, target.District, target.Block, target.Room);
            }
            if (!humanoid)
            {
                return false;
            }

            // shadow: circle unseen for a moment, then strike out of it (the strike gives them away)
            if (self.Invisible && self.PathOfShadowLevel >= 4)
            {
                if (self.ShadowTurns++ >= Tuning.ShadowStayTurns || self.Energy < self.MaxEnergy * 0.3m)
                {
                    self.ShadowTurns = 0;
                    bool reach = self.GetDistance(target) <= (self.MainHeldObject?.WeaponMaximumRange ?? 1);
                    return reach ? false : Run(self, "exit_invisibility", null, Loc.S("enemy_ai.steps_out_of_the_shadows"));
                }
                if (self.GetDistance(target) > 1)
                {
                    self.ModifyDistance(target, -2);
                }
                self.CooldownCycles += (int)Math.Round(10 / Math.Max(0.1, self.Speed));
                return true;
            }

            // heal when low
            if (self.Energy < self.MaxEnergy * Tuning.HealBelowPercent / 100m && self.HealStrikes < 3 && R.Next(100) < Tuning.HealTryChance)
            {
                var items = self.Inventory.Where(o => o.Type == "salve" || o.Type == "bandage" || o.Type == "vial").ToList();
                if (items.Count > 0)
                {
                    var pick = self.Bleeding > 4 ? items.FirstOrDefault(o => o.Type == "bandage") ?? items[0] : items.FirstOrDefault(o => o.Type == "vial") ?? items[0];
                    return Run(self, "consume", new List<Entity> { pick }, Loc.S("enemy_ai.uses_a", ("type", pick.Type)));
                }
            }

            // P1 (A6 void): a target whose void ate two of my attacks gets only melee
            bool meleeOnly = CombatBrain.MeleeOnly(self, target);

            // a thrower further than 3 away throws a dagger instead of closing in
            if (!meleeOnly && self.IsThrower && self.BlindCycles == 0 && self.GetDistance(target) > Tuning.ThrowFromBeyond && TryThrow(self, target))
            {
                return true;
            }

            // mindreaving (on its own cooldown)
            if (!meleeOnly && self.Invocations.Contains("mindreaving") && self.NextMindreavingCycle <= w.Cycle && R.Next(100) < Tuning.MindreaveTryChance)
            {
                return Run(self, "mindreave", new List<Entity> { target }, Loc.S("enemy_ai.reaves_s_mind", ("target", target.ReferredToNames[0])));
            }

            // skills (once each per load), used the way they're meant to be
            if (TrySkill(self, target))
            {
                return true;
            }

            // the path
            if (!meleeOnly && self.Energy > Math.Max(20, self.MaxEnergy / 5) && R.Next(100) < Tuning.PathTryChance && TryPath(self, target))
            {
                return true;
            }
            return false;
        }

        static bool TryThrow(Architect self, Architect target)
        {
            var dagger = self.Inventory.Where(o => o != null && o.Type == "dagger").OrderBy(o => o.ID).FirstOrDefault();
            if (dagger == null)
            {
                return false;
            }
            if (self.MainHeldObject != null && self.OffHeldObject != null)
            {
                return false; // no free hand (throw_item_at wields it first)
            }
            if (self.MainHeldObject?.IsTwoHanded ?? false)
            {
                return false;
            }
            return Run(self, "throw_item_at", new List<Entity> { dagger, target }, Loc.S("enemy_ai.throws_a_dagger", ("target", target.ReferredToNames[0])));
        }

        static bool TrySkill(Architect self, Architect target)
        {
            var unused = self.SkillsKnown.Where(s => !self.UsedSkills.Contains(s)).ToList();
            if (unused.Count == 0)
            {
                return false;
            }
            Entity Skill(string name) => unused.FirstOrDefault(s => s.Metadata == name);

            // situational ones first
            var deflect = Skill("deflect");
            var incoming = (self.Room != null ? self.Room.Objects : self.Block?.Objects)?.Any(o => o.AirborneTarget == self) == true;
            if (deflect != null && incoming)
            {
                return Run(self, "use_skill", new List<Entity> { deflect }, Loc.S("enemy_ai.enters_a_trance_to_deflect"));
            }
            var escape = Skill("escape");
            if (escape != null && self.Energy < self.MaxEnergy / 5)
            {
                return Run(self, "use_skill", new List<Entity> { escape }, Loc.S("enemy_ai.tries_to_escape"));
            }
            var dropkick = Skill("dropkick");
            if (dropkick != null && self.CyclesSinceJump <= 30)
            {
                self.FollowUpWeapon = "foot";
                return Run(self, "use_skill", new List<Entity> { dropkick }, Loc.S("enemy_ai.readies_a_dropkick"));
            }

            if (R.Next(100) >= Tuning.SkillTryChance)
            {
                return false;
            }
            var options = unused.Where(s => s.Metadata != "deflect" && s.Metadata != "escape" && s.Metadata != "dropkick").ToList();
            if (options.Count == 0)
            {
                return false;
            }
            var pick = options[R.Next(options.Count)];
            switch (pick.Metadata)
            {
                case "body slam": self.FollowUpWeapon = "torso"; break;   // the slam lands with the torso
                case "leg sweep": self.FollowUpWeapon = "leg"; break;
            }
            return Run(self, "use_skill", new List<Entity> { pick }, Loc.S("enemy_ai.prepares", ("metadata", pick.Metadata)));
        }

        static bool TryPath(Architect self, Architect target)
        {
            var w = Game1.GameWorld;
            var held = self.MainHeldObject ?? self.OffHeldObject;

            if (self.PathOfRealityLevel >= 2 && TryReality(self, target))
            {
                return true;
            }

            if (self.PathOfHeatLevel > 0)
            {
                if (self.PathOfHeatLevel >= 8 && self.FireSeconds <= 0 && R.Next(3) == 0)
                {
                    return Run(self, "inflame", null, Loc.S("enemy_ai.bursts_into_flame"));
                }
                if (self.PathOfHeatLevel >= 4 && held != null && held.HeatInCelsius < 60)
                {
                    return Run(self, "heat_object", new List<Entity> { held }, Loc.S("enemy_ai.sears_their", ("type", held.Type)));
                }
                if (self.PathOfHeatLevel >= 2)
                {
                    return Run(self, "flamestrike", new List<Entity> { target }, Loc.S("enemy_ai.flamestrikes", ("target", target.ReferredToNames[0])));
                }
            }
            if (self.PathOfStarsLevel >= 6)
            {
                if (self.PathOfStarsLevel >= 8 && R.Next(2) == 0)
                {
                    return Run(self, "starsmite", new List<Entity> { target }, Loc.S("enemy_ai.starsmites", ("target", target.ReferredToNames[0])));
                }
                return Run(self, "starstrike", new List<Entity> { target }, Loc.S("enemy_ai.starstrikes", ("target", target.ReferredToNames[0])));
            }
            if (self.PathOfLightLevel > 0)
            {
                self.Sparks.RemoveMissing();
                bool spark = self.Sparks.Any(o => (self.Room != null && o.Room == self.Room) || (self.Block != null && o.Block == self.Block && o.Room == null));
                if (!spark)
                {
                    return Run(self, "conjure_spark", null, Loc.S("enemy_ai.conjures_a_spark"));
                }
                var hurtFriend = Area(self).FirstOrDefault(x => x.IsAlive && x != self && SameSide(self, x) && x.Energy < x.MaxEnergy / 2);
                if (self.PathOfLightLevel >= 8 && R.Next(4) == 0)
                {
                    return Run(self, "evoke_nexus", null, Loc.S("enemy_ai.evokes_a_nexus"));
                }
                if (self.PathOfLightLevel >= 6 && hurtFriend != null)
                {
                    return Run(self, "evoke_healing", null, Loc.S("enemy_ai.evokes_healing_light"));
                }
                if (self.PathOfLightLevel >= 2 && R.Next(3) == 0)
                {
                    return Run(self, "evoke_blindness", null, Loc.S("enemy_ai.evokes_a_blinding_flash"));
                }
                if (self.PathOfLightLevel >= 4)
                {
                    return Run(self, "evoke_strike", new List<Entity> { target }, Loc.S("enemy_ai.evokes_a_strike_at", ("target", target.ReferredToNames[0])));
                }
            }
            if (self.PathOfDeathLevel > 0)
            {
                // (never the party's own fallen, nor the same corpse twice)
                var corpse = Area(self).FirstOrDefault(x => !x.IsAlive && x.BodyParts.Count > 0 && !x.IsUndead && !InParty(x));
                int thralls = Area(self).Count(x => x.IsAlive && x.IsUndead && x.UndeadCreator == self);
                if (self.PathOfDeathLevel >= 2 && corpse != null && thralls < Tuning.EnemyThralls)
                {
                    return Run(self, "raise_dead", new List<Entity> { corpse }, Loc.S("enemy_ai.raises_the_dead"));
                }
                if (self.PathOfDeathLevel >= 4)
                {
                    return Run(self, "fire_spectral_bolt", new List<Entity> { target }, Loc.S("enemy_ai.spectralizes", ("target", target.ReferredToNames[0])));
                }
            }
            if (self.PathOfLifeLevel >= 8)
            {
                var beast = Area(self).FirstOrDefault(x => x.IsAlive && x.SummonerId == self.ID && !x.HasBeenAugmented);
                if (beast != null)
                {
                    return Run(self, "augment_creature", new List<Entity> { beast }, Loc.S("enemy_ai.augments", ("beast", beast.ReferredToNames[0])));
                }
            }
            if (self.PathOfShadowLevel >= 4 && !self.Invisible && self.Energy > self.MaxEnergy * 0.4m && R.Next(100) < Tuning.ShadowSlipChance)
            {
                return Run(self, "become_shadow", null, Loc.S("enemy_ai.becomes_one_with_the_shadows"));
            }
            return TryNewPath(self, target);
        }

        // reality: hardens itself, then works on what you hold and wear
        static bool TryReality(Architect self, Architect target)
        {
            bool here = target.Block == self.Block && target.Room == self.Room;
            if (self.PathOfRealityLevel >= 8 && R.Next(2) == 0)
            {
                return Run(self, "blip", new List<Entity> { self.RealityBlipFocus as Architect ?? target }, Loc.S("enemy_ai.tears_at_reality"));
            }
            if (self.BodyParts.Any(p => p != null && !p.RealityAugmented && p.CanRestoreIntegrity))
            {
                return Run(self, "fortify_everything", null, Loc.S("enemy_ai.hardens_reality_around_themselves"));
            }
            if (!here)
            {
                return false;
            }

            var weapons = new[] { target.MainHeldObject, target.OffHeldObject }.Where(o => o != null && o.IsWeapon && !o.IsBodyPart).ToList();
            var hot = weapons.FirstOrDefault(o => o.HeatInCelsius < 40 && !o.RealityAugmented);
            if (hot != null && R.Next(2) == 0)
            {
                return Warp(self, target, "increase_temperature", hot, Loc.S("enemy_ai.makes_s_burn", ("target", target.ReferredToNames[0]), ("item", hot.Type)));
            }
            var worn = target.Clothing.Where(o => o != null && o.IsWearable && o.Integrity > 60 && !o.RealityAugmented).OrderByDescending(o => o.Materials.Count > 0 ? o.Materials[0].Toughness : 0).ThenBy(o => o.ID).FirstOrDefault();
            if (worn != null && R.Next(2) == 0)
            {
                return Warp(self, target, "decrease_integrity", worn, Loc.S("enemy_ai.unpicks_s", ("target", target.ReferredToNames[0]), ("item", worn.Type)));
            }
            return false;
        }

        // an enemy's warp doesn't use up the one change the party could make to its own things
        static bool Warp(Architect self, Architect target, string cmd, Object o, LocString what)
        {
            bool ok = Run(self, cmd, new List<Entity> { o }, what);
            if (InParty(target))
            {
                o.RealityAugmented = false;
            }
            return ok;
        }

        // the eight new paths (path rework P1)
        static bool TryNewPath(Architect self, Architect target)
        {
            var w = Game1.GameWorld;
            bool outnumbered = CombatBrain.Outnumbered(self);
            double frac = self.MaxEnergy > 0 ? (double)(self.Energy / self.MaxEnergy) : 1;
            bool Afford(decimal cost) => self.Energy > PathCosts.Adjusted(self, cost) + 10;
            bool here = target.Block == self.Block && target.Room == self.Room;
            bool weakFoe = here && target.Energy < target.MaxEnergy / 3 && !InParty(target) && !target.IsIllusion && !Fractal.IsFractal(target);

            if (self.PathOfStormsLevel >= 2)
            {
                if (self.PathOfStormsLevel >= 8 && self.StormformCycles == 0 && Afford(PathStorms.StormformCost) && (outnumbered || R.Next(3) == 0))
                {
                    return Run(self, "stormform", null, Loc.S("enemy_ai.becomes_the_storm"));
                }
                if (self.PathOfStormsLevel >= 4 && self.StormCharge >= PathStorms.ChannelMinCharge && Afford(PathStorms.ChannelCost))
                {
                    var hurt = Area(self).Where(x => x != self && x.IsAlive && !x.IsIllusion && SameSide(self, x) && x.Energy < x.MaxEnergy / 2).OrderBy(x => x.Energy).ThenBy(x => x.ID).FirstOrDefault();
                    if (hurt != null)
                    {
                        return Run(self, "channel_storm", new List<Entity> { hurt }, Loc.S("enemy_ai.pours_the_storm_into", ("hurt", hurt.ReferredToNames[0])));
                    }
                }
                if (here && self.StormCharge >= PathStorms.ThunderCharge && Afford(PathStorms.ThunderCost))
                {
                    return Run(self, "thunderstrike", new List<Entity> { target }, Loc.S("enemy_ai.calls_lightning_down_on", ("target", target.ReferredToNames[0])));
                }
            }
            if (self.PathOfTimeLevel >= 4)
            {
                if (self.PathOfTimeLevel >= 8 && !PathDaily.Used(self, "stop") && Afford(PathTime.StopCost) && (outnumbered || frac < 0.5))
                {
                    return Run(self, "stop_time", null, Loc.S("enemy_ai.stops_time"));
                }
                bool marked = self.TimeMarkCycle >= 0 && self.TimeMark.Item3 != null && w.Cycle - self.TimeMarkCycle <= PathTime.MarkCycles && self.TimeMark.Item2 == self.District;
                if (marked && frac < 0.35 && !PathDaily.Used(self, "rewind") && Afford(PathTime.RewindCost) && (self.TimeMark.Item3 != self.Block || self.TimeMark.Item5 != self.Room))
                {
                    return Run(self, "rewind", null, Loc.S("enemy_ai.folds_back_to_an_earlier_moment"));
                }
                if (self.PathOfTimeLevel >= 6 && here && Afford(PathTime.StallCost)
                    && !(self.PathDailyUses != null && self.PathDailyUses.TryGetValue("stall", out var st) && w.Cycle - st < PathTime.StallCooldown) && R.Next(2) == 0)
                {
                    return Run(self, "stall", new List<Entity> { target }, Loc.S("enemy_ai.stalls_s_moment", ("target", target.ReferredToNames[0])));
                }
                if (!marked && frac > 0.6 && !PathDaily.Used(self, "rewind") && Afford(PathTime.MarkCost) && R.Next(3) == 0)
                {
                    return Run(self, "mark_time", null, Loc.S("enemy_ai.marks_this_moment"));
                }
            }
            if (self.PathOfIllusionsLevel >= 2 && !self.IsIllusion && !self.IsProjecting && self.Block != null && !Fractal.IsFractal(self))
            {
                if (self.PathOfIllusionsLevel >= 6 && Afford(PathIllusions.PhantasmCost)
                    && !(self.PathDailyUses != null && self.PathDailyUses.TryGetValue("phantasm", out var ph) && w.Cycle - ph < PathIllusions.PhantasmCooldown))
                {
                    var before = PathIllusions.Of(self).Select(x => x.ID).ToList();
                    bool ok = Run(self, "phantasm", null, Loc.S("enemy_ai.shapes_a_phantasm_out_of_the"));
                    // the phantasm goes for my target (PathIllusions only aims it at a party caster's foes)
                    var p = PathIllusions.Of(self).FirstOrDefault(x => x.IllusionHasAI && !before.Contains(x.ID));
                    if (ok && p != null && target.IsAlive)
                    {
                        p.SetOpinion(target, -200, "none");
                        p.Task = "killtarget"; p.TargetArchitect = target; p.CyclesLeftInTask = 1000;
                        p.Target = (target.Location, target.District, target.Block, target.Room);
                    }
                    if (ok)
                    {
                        return true;
                    }
                }
                if (PathIllusions.Doubles(self).Count < PathIllusions.MaxDoubles(self) && Afford(PathIllusions.MirrorCost) && R.Next(3) == 0)
                {
                    return Run(self, "mirror", null, Loc.S("enemy_ai.splits_into_two"));
                }
            }
            if (self.PathOfEtherealityLevel >= 4 && self.Block != null && !Fractal.IsFractal(self))
            {
                if (frac < 0.25 && Afford(PathEthereality.PhaseCost) && R.Next(2) == 0)
                {
                    return Run(self, "phase", null, Loc.S("enemy_ai.slips_out_of_the_world"));
                }
            }
            if (self.PathOfVoidLevel >= 2 && self.Block != null && !Fractal.IsFractal(self))
            {
                bool voidHere = PathVoid.VoidHere(self) != null;
                if (!voidHere && Afford(PathVoid.OpenCost))
                {
                    return Run(self, "open_void", null, Loc.S("enemy_ai.tears_open_a_void"));
                }
                if (voidHere && self.PathOfVoidLevel >= 6 && weakFoe && Afford(PathVoid.DevourCost))
                {
                    return Run(self, "devour", new List<Entity> { target }, Loc.S("enemy_ai.drags_toward_the_void", ("target", target.ReferredToNames[0])));
                }
                if (voidHere && here && self.PathOfVoidLevel >= 4 && self.VoidOrder != null && self.VoidOrder.Count > 0 && Afford(PathVoid.EjectCost))
                {
                    return Run(self, "eject", new List<Entity> { target }, Loc.S("enemy_ai.makes_the_void_spit_at", ("target", target.ReferredToNames[0])));
                }
            }
            if (self.PathOfSoulLevel >= 4 && self.HarvestedSouls > 0 && self.SoulburnCycles == 0 && Afford(PathSoul.SoulburnCost))
            {
                return Run(self, "soulburn", null, Loc.S("enemy_ai.burns_a_soul_and_surges_with"));
            }
            if (self.PathOfForgeLevel >= 2)
            {
                var wpn = self.MainHeldObject?.IsWeapon == true && !self.MainHeldObject.IsBodyPart ? self.MainHeldObject
                        : self.OffHeldObject?.IsWeapon == true && !self.OffHeldObject.IsBodyPart ? self.OffHeldObject : null;
                if (wpn != null && !PathForge.Tempered(wpn) && Afford(PathForge.TemperCost))
                {
                    return Run(self, "temper", new List<Entity> { wpn }, Loc.S("enemy_ai.tempers_their", ("type", wpn.Type)));
                }
            }
            return false;
        }

        // too exposed: reposition, or retract the one limb that's far out (the player's own commands)
        public static bool TryFixStance(Architect self)
        {
            var parts = self.BodyParts.Where(p => p != null).ToList();
            var exposure = parts.Select(p => p.Exposure).ToList();
            int chance = CombatBrain.StanceChance(exposure);
            if (chance == 0 || R.Next(100) >= chance)
            {
                return false;
            }
            int limb = CombatBrain.LimbToRetract(exposure);
            if (limb >= 0)
            {
                return Run(self, "retract", new List<Entity> { parts[limb] }, Loc.S("enemy_ai.pulls_back_their", ("type", parts[limb].Type)), Color.MediumPurple);
            }
            return Run(self, "reposition", null, Loc.S("enemy_ai.repositions"), Color.MediumPurple);
        }

        // helpers
        static IEnumerable<Architect> Area(Architect self) =>
            (self.Room != null ? self.Room.Architects : self.Block?.Architects ?? new EntityList<Architect>()).ToList();

        public static bool Acting;

        public static Action<Architect, string, string> OnAction;

        static readonly Dictionary<string, (Func<Architect, int> path, int level)> Unlocks = new()
        {
            ["flamestrike"] = (a => a.PathOfHeatLevel, 2), ["heat_object"] = (a => a.PathOfHeatLevel, 4), ["inflame"] = (a => a.PathOfHeatLevel, 8),
            ["starstrike"] = (a => a.PathOfStarsLevel, 6), ["starsmite"] = (a => a.PathOfStarsLevel, 8),
            ["conjure_spark"] = (a => a.PathOfLightLevel, 1), ["evoke_blindness"] = (a => a.PathOfLightLevel, 2), ["evoke_strike"] = (a => a.PathOfLightLevel, 4),
            ["evoke_healing"] = (a => a.PathOfLightLevel, 6), ["evoke_nexus"] = (a => a.PathOfLightLevel, 8),
            ["raise_dead"] = (a => a.PathOfDeathLevel, 2), ["fire_spectral_bolt"] = (a => a.PathOfDeathLevel, 4),
            ["augment_creature"] = (a => a.PathOfLifeLevel, 8), ["become_shadow"] = (a => a.PathOfShadowLevel, 4), ["exit_invisibility"] = (a => a.PathOfShadowLevel, 4),
            ["blip"] = (a => a.PathOfRealityLevel, 8), ["fortify_everything"] = (a => a.PathOfRealityLevel, 2),
            ["increase_temperature"] = (a => a.PathOfRealityLevel, 2), ["decrease_integrity"] = (a => a.PathOfRealityLevel, 2),
            // path rework P1: the eight new paths
            ["thunderstrike"] = (a => a.PathOfStormsLevel, 2), ["channel_storm"] = (a => a.PathOfStormsLevel, 4), ["stormform"] = (a => a.PathOfStormsLevel, 8),
            ["mark_time"] = (a => a.PathOfTimeLevel, 4), ["rewind"] = (a => a.PathOfTimeLevel, 4), ["stall"] = (a => a.PathOfTimeLevel, 6), ["stop_time"] = (a => a.PathOfTimeLevel, 8),
            ["mirror"] = (a => a.PathOfIllusionsLevel, 2), ["phantasm"] = (a => a.PathOfIllusionsLevel, 6),
            ["phase"] = (a => a.PathOfEtherealityLevel, 4), ["veil"] = (a => a.PathOfEtherealityLevel, 6),
            ["open_void"] = (a => a.PathOfVoidLevel, 2), ["eject"] = (a => a.PathOfVoidLevel, 4), ["devour"] = (a => a.PathOfVoidLevel, 6),
            ["soulburn"] = (a => a.PathOfSoulLevel, 4), ["temper"] = (a => a.PathOfForgeLevel, 2),
        };

        public static string RuleBreak(Architect self, string cmd, List<Entity> subjects)
        {
            var first = subjects?.FirstOrDefault();
            if (Unlocks.TryGetValue(cmd, out var u) && u.path(self) < u.level)
            {
                return Loc.En("enemy_ai.needs_path_level_has", ("cmd", cmd), ("level", u.level), ("path", u.path(self)));
            }
            switch (cmd)
            {
                case "consume":
                    if (self.HealStrikes >= 3)
                    {
                        return Loc.En("enemy_ai.a_fourth_healing_item_without_moving");
                    }
                    if (!(first is Object o) || !(self.Inventory.Contains(o) || self.MainHeldObject == o || self.OffHeldObject == o))
                    {
                        return Loc.En("enemy_ai.consumed_something_they_don_t_have");
                    }
                    break;
                case "use_skill":
                    if (first == null || !self.SkillsKnown.Contains(first))
                    {
                        return Loc.En("enemy_ai.a_skill_they_don_t_know");
                    }
                    if (self.UsedSkills.Contains(first))
                    {
                        return Loc.En("enemy_ai.twice_in_one_load", ("metadata", first.Metadata));
                    }
                    break;
                case "veil":
                case "devour":
                    if (first is Architect pt && InParty(pt))
                    {
                        return Loc.En("enemy_ai.on_a_party_member_they_d", ("cmd", cmd));
                    }
                    break;
                case "mindreave":
                    if (!self.Invocations.Contains("mindreaving"))
                    {
                        return Loc.En("enemy_ai.mindreave_without_the_invocation");
                    }
                    if (self.NextMindreavingCycle > Game1.GameWorld.Cycle)
                    {
                        return Loc.En("enemy_ai.mindreave_on_cooldown");
                    }
                    break;
            }
            return null;
        }

        public static void TestEmpower(Architect a)
        {
            if (a == null || InParty(a))
            {
                return;
            }
            var w = Game1.GameWorld;
            a.Level = Math.Max(a.Level, 9);
            a.KitRolled = true;
            a.PathOfShadowLevel = a.PathOfLifeLevel = a.PathOfDeathLevel = a.PathOfStarsLevel = a.PathOfHeatLevel = a.PathOfBodyLevel = a.PathOfRealityLevel = a.PathOfLightLevel = 0;
            a.PathOfTimeLevel = a.PathOfIllusionsLevel = a.PathOfEtherealityLevel = a.PathOfVoidLevel = a.PathOfStormsLevel = a.PathOfForgeLevel = a.PathOfLoreLevel = a.PathOfSoulLevel = 0;
            switch (PathNames[R.Next(PathNames.Length)])
            {
                case "shadow": a.PathOfShadowLevel = 8; break; case "life": a.PathOfLifeLevel = 8; break; case "death": a.PathOfDeathLevel = 8; break;
                case "stars": a.PathOfStarsLevel = 8; break; case "heat": a.PathOfHeatLevel = 8; break; case "body": a.PathOfBodyLevel = 8; break;
                case "reality": a.PathOfRealityLevel = 8; break; case "light": a.PathOfLightLevel = 8; break;
                case "time": a.PathOfTimeLevel = 8; break; case "illusions": a.PathOfIllusionsLevel = 8; break; case "ethereality": a.PathOfEtherealityLevel = 8; break;
                case "void": a.PathOfVoidLevel = 8; break; case "storms": a.PathOfStormsLevel = 8; break; case "forge": a.PathOfForgeLevel = 8; break;
                case "lore": a.PathOfLoreLevel = 8; break; case "soul": a.PathOfSoulLevel = 8; break;
            }
            var pool = w.AllSkills.Where(s => !a.SkillsKnown.Contains(s)).ToList();
            for (int i = 0; i < 3 && pool.Count > 0; i++) { var s = pool[R.Next(pool.Count)]; a.SkillsKnown.Add(s); pool.Remove(s); }
            if (a.Invocations.Count == 0)
            {
                a.Invocations.Add(Tuning.Invocations[R.Next(Tuning.Invocations.Length)]);
            }
            for (int i = 0; i < 3; i++) a.Inventory.Add(HealingItem(a));
            a.UpdateNames();
        }

        static bool Run(Architect self, string cmd, List<Entity> subjects, LocString what, Color? color = null)
        {
            string broken = RuleBreak(self, cmd, subjects);
            if (broken != null)
            {
                OnAction?.Invoke(self, cmd, (Loc.En("enemy_ai.rule_break") + " ") + broken);
                return false;
            }
            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(p => p.Block == self.Block && p.Room == self.Room))
            {
                self.AnnounceToParty(Loc.Cat(Game1.Capitalize(self.ReferredToNames[0]), " ", what), color ?? Color.OrangeRed, new EntityList<Entity> { self });
            }
            int cdBefore = self.CooldownCycles;
            Acting = true;
            try { CommandProcessor.RunCommand(self, cmd, subjects ?? new List<Entity>(), Game1.LoadedArchitects, Game1.GameWorld, Game1.r, ""); }
            finally { Acting = false; }
            if (self.CooldownCycles <= cdBefore)
            {
                self.CooldownCycles = cdBefore + 2; // every action takes time
            }
            string after = cmd == "use_skill" && subjects?.FirstOrDefault() is Entity sk && !self.UsedSkills.Contains(sk) ? Loc.En("enemy_ai.rule_break_the_skill_wasn_t") : "ok";
            OnAction?.Invoke(self, cmd, after);
            return true;
        }

        public static bool SameSide(Architect executor, Architect other)
        {
            if (executor == null || other == null)
            {
                return false;
            }
            if (other == executor)
            {
                return true;
            }
            bool execParty = InParty(executor);
            if (execParty)
            {
                return InParty(other);
            }
            if (InParty(other))
            {
                return false;
            }
            if (other.SummonerId == executor.ID || executor.SummonerId == other.ID)
            {
                return true;
            }
            bool hostile = (other.Task == "killtarget" || other.Task == "disabletarget") && other.TargetArchitect == executor;
            return !hostile;
        }

        public static void JoinSide(Architect maker, Architect a)
        {
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
            if (InParty(maker))
            {
                if (!party.Contains(a))
                {
                    party.Add(a);
                }
                PartyFollow.JoinFollowing(a);
                return;
            } // (single player: follows by itself)
            a.SummonerId = maker.ID;
            a.KitRolled = true;
            if (maker.TargetArchitect != null)
            {
                a.Task = "killtarget"; a.TargetArchitect = maker.TargetArchitect; a.CyclesLeftInTask = 1000;
                a.Target = (maker.TargetArchitect.Location, maker.TargetArchitect.District, maker.TargetArchitect.Block, maker.TargetArchitect.Room);
            }
        }
    }

    public static class EnemyScaling
    {
        public const double PerExtraPlayer = 0.45;

        public static double For(int players, bool on) => on ? 1 + PerExtraPlayer * Math.Max(0, players - 1) : 1;

        public static double Current
        {
            get
            {
                var w = Game1.GameWorld;
                if (w == null)
                {
                    return 1;
                }
                if (w.Campaign != null && w.Campaign.EnemyScale > 0)
                {
                    return w.Campaign.EnemyScale;
                }
                return w.EnemyScale > 0 ? w.EnemyScale : 1;
            }
        }

        public static double Of(Architect a)
        {
            double m = Current;
            if (m == 1 || a == null)
            {
                return 1;
            }
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            return party != null && party.Contains(a) ? 1 : m;
        }

        public static void Begin(World w, int players, bool on)
        {
            double m = For(players, on);
            w.EnemyScale = m;
            if (w.Campaign != null)
            {
                w.Campaign.EnemyScale = m;
            }
            FillUp(w);
        }

        public static void FillUp(World w)
        {
            double m = Current;
            if (m == 1 || w == null)
            {
                return;
            }
            var party = w.GamePlayerAssociation?.ActiveParty?.Architects;
            // each character changes on its own, so the set's order doesn't matter
            foreach (var a in w.AllHistoricalArchitects)
            {
                if (a == null || !a.IsAlive || (party != null && party.Contains(a)))
                {
                    continue;
                }
                a.Energy = Math.Min(a.MaxEnergy, a.Energy * (decimal)m);
            }
        }

        // the lobby checkbox's hover text: the exact math
        public static readonly string[] Explanation =
        {
            Loc.En("enemy_scaling.with_more_players_everyone_outside_your"),
            ("  " + Loc.En("enemy_scaling.m_1_0_45_x_players")),
            ("  " + Loc.En("enemy_scaling.max_energy_x_m")),
            ("  " + Loc.En("enemy_scaling.passes_out_above_100_10_x")),
            ("  " + Loc.En("enemy_scaling.chance_to_falter_each_tick_pain")),
            ("  " + Loc.En("enemy_scaling.pain_wears_off_m_times_faster")),
            ("  " + Loc.En("enemy_scaling.bleeding_wears_off_m_times_faster")),
            Loc.En("enemy_scaling.fixed_when_the_game_starts_players"),
        };
    }
}
