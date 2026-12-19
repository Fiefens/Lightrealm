using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    // Path rework P8
    public static partial class CombatSimEngine
    {
        partial class Fighter
        {
            public Fighter Foe;
            public bool Escaped;
            // path state
            public double StormCharge; public int StormformCycles, SoulburnCycles, Souls, TemperCycles, Radiant, WeaponHeat = 20;
            public int FrozenUntil, StallReady, PhantasmReady, DisplaceReady, DisplaceUses, BlipTries, Revives, PhylacteryIntegrity = 100;
            public bool StopUsed, Invisible, Spark, VoidOpen, MeleeOnly; public int VoidStock, Eaten; public List<string> VoidSpells = new();
            public double FireSec;   // the game's own fire
            public List<(bool phantasm, int until)> Decoys = new();
            public int P(string name) => Cfg.Path == name ? Cfg.PathLevel : 0;
        }

        public static SimConfig WithPath(SimConfig c, string path, int level, bool statsOnly = false)
        {
            var x = c.Clone();
            var info = PathScreen.Paths.First(p => p.Name == path);
            int raises = (level + 1) / 2;   // levels 1, 3, 5, 7
            for (int i = 0; i < raises; i++) RaiseSim(x, info.Stat);
            if (statsOnly)
            {
                return x;
            }
            x.Path = path; x.PathLevel = level;
            if (path == "Body" && level >= 2)
            {
                x.Str++;
                x.Dex++;
                x.Agi++;
                x.Focus++;
            }
            if (path == "Body" && level >= 4)
            {
                x.Agi += 2;
            }
            if (path == "Soul" && level >= 2)
            {
                x.Focus++;
            }
            if (path == Loc.En("path_screen.lore"))
            {
                // two picks a draw
                int[] order = { PathLore.Photonexus, PathLore.Night, PathLore.Felae, PathLore.Calamity, PathLore.Cnidriarch, PathLore.Prism, PathLore.Serpent, PathLore.Day };
                foreach (int id in order.Take(2 * (level / 2))) x.Lore.Add(id);
            }
            return x;
        }

        static void RaiseSim(SimConfig c, string stat)
        {
            switch (stat) { case "STR": c.Str++; break; case "DEX": c.Dex++; break; case "AGL": c.Agi++; break; case "END": c.End++; break; case "FOC": c.Focus++; break; }   // CHA / CRE: no duel effect
        }

        static double PathPower(Fighter att, Weapon w, double powerD)
        {
            if (att.SoulburnCycles > 0)
            {
                powerD *= 1.1; // soulburn
            }
            if (!w.IsBodyPart && att.P("Forge") >= 2)
            {
                if (att.TemperCycles > 0)
                {
                    powerD *= 1 + PathForge.TemperBonus; // temper
                }
                if (att.P("Forge") >= 4)
                {
                    powerD *= 1 + PathForge.LevelBonus * BlessedLevel; // Artisan's Blessing
                }
            }
            if (w.IsBodyPart && att.P("Body") >= 4)
            {
                powerD += 3; // Body LVL 4
            }
            return powerD;
        }

        public const int BlessedLevel = 3;

        static int PathOnLanded(Fight f, Fighter att, Fighter def, Weapon w)
        {
            int extra = 0;
            if (!w.IsBodyPart && w == att.Main && att.WeaponHeat > 50)
            {
                extra += 8;
                f.Say("  The weapon sears!", SimLog.Damage);
            } // Object: HeatInCelsius > 50
            if (w.IsBodyPart && att.P("Body") >= 6)
            {
                def.Radiant += f.R.Next(40, 80);
            }
            if (def.P("Storms") >= 1)
            {
                def.StormCharge = Math.Min(MaxCharge(def), def.StormCharge + 5); // PathStorms.OnHit
            }
            return extra;
        }

        static double MaxCharge(Fighter me) => me.P("Storms") >= 6 ? 150 : 100;

        static bool PathPreRoll(Fight f, Fighter att, Fighter def)
        {
            def.Decoys.RemoveAll(d => d.until <= f.Cycle);
            // illusions
            if (def.Decoys.Count > 0 && f.R.Next(def.Decoys.Count + 1) > 0)
            {
                def.Decoys.RemoveAt(0); f.Say($"  the blow passes through {def.Name}'s illusion!", SimLog.Avoid); return true;
            }
            if (def.Invisible)
            {
                f.Say($"  slices through a shadow of {def.Name}!", SimLog.Avoid);
                return true;
            }
            if (def.P("Illusions") >= 4 && f.R.Next(100) < PathAvoid.ShiftPercent)
            {
                f.Say("  the body shifts: the blow finds nothing.", SimLog.Avoid);
                return true;
            }
            if (def.P("Ethereality") >= 2 && f.R.Next(100) < PathAvoid.ThinPercent)
            {
                f.Say("  the strike passes through.", SimLog.Avoid);
                return true;
            }
            if (def.P("Shadow") >= 2 && f.R.Next(100) < 10)
            {
                f.Say("  slices through a shadow of their past self!", SimLog.Avoid);
                return true;
            } // ExtraStealth 10
            // Displacement (PathIllusions.React, NPC: 1 in 3 when it can)
            if (def.P("Illusions") >= 8 && def.Decoys.Count > 0 && def.DisplaceUses < PathIllusions.DisplacePerFight && f.Cycle >= def.DisplaceReady
                && def.Energy >= (double)PathIllusions.DisplaceCost && f.R.Next(3) == 0)
            {
                def.Energy -= (double)PathIllusions.DisplaceCost; def.DisplaceUses++; def.DisplaceReady = f.Cycle + PathIllusions.DisplaceCooldown;
                def.Decoys.RemoveAt(0); f.Say($"  {def.Name} displaces the blow onto an illusion!", SimLog.Avoid); return true;
            }
            return false;
        }

        // per cycle
        static void PathTick(Fight f, Fighter me)
        {
            int c = f.Cycle; var foe = me.Foe;
            if (me.SoulburnCycles > 0)
            {
                me.SoulburnCycles--;
            }
            if (me.TemperCycles > 0)
            {
                me.TemperCycles--;
            }
            if (me.Radiant > 0)
            {
                me.Radiant--;
            }
            if (me.WeaponHeat > 20 && c % 10 == 0)
            {
                me.WeaponHeat = Math.Max(20, me.WeaponHeat - 3);
            }
            if (me.Invisible)
            {
                me.Energy -= me.P("Shadow") >= 8 ? 0.2 : 0.4;
            }
            // the game's fire
            if (me.FireSec > 0 && c % 2 == 0)
            {
                if (me.P("Heat") < 8)
                {
                    me.Energy -= 0.3 * Math.Sqrt(me.FireSec); me.Pain += (int)Math.Round(0.5 * Math.Sqrt(me.FireSec) * Math.Max(0.1, 1 - 0.1 * me.Focus));
                    if (me.Energy <= 0)
                    {
                        me.DeathCause = Loc.En("architect.burned_to_death");
                    }
                }
                me.FireSec--;
            }
            // Path of Storms (PathStorms.Tick)
            int s = me.P("Storms");
            if (s >= 1 && foe != null)
            {
                if (c == 1)
                {
                    me.StormCharge = f.R.Next(0, (int)MaxCharge(me)); // charge carried in from outside the fight (+1/s idle)
                }
                bool second = c % 10 == 0;
                double gain = 3 * (s >= 6 ? 1.5 : 1);   // in combat
                if (me.StormformCycles > 0)
                {
                    me.OnGround = false; me.Unconscious = 0;   // immune to prone and stun
                    me.StormformCycles--;
                    if (c % 20 == 0 && foe.Alive)
                    {
                        StormHit(f, me, foe, true);
                    }
                    if (me.StormformCycles == 0)
                    {
                        me.StormCharge = 0;
                        me.Energy = Math.Max(1, me.Energy - me.MaxEnergy * 0.2);
                        f.Say($"{me.Name} is spent.", SimLog.Status);
                    }
                    else if (second)
                    {
                        me.StormCharge = Math.Min(MaxCharge(me), me.StormCharge + gain);
                    }
                    return;
                }
                if (second)
                {
                    me.StormCharge = Math.Min(MaxCharge(me), me.StormCharge + gain);
                }
                if (me.StormCharge >= MaxCharge(me))
                {
                    f.Say($"{me.Name}'s storm charge breaks loose!", SimLog.Spell);
                    if (foe.Alive)
                    {
                        StormHit(f, me, foe, false); // (a second chain target needs a second foe)
                    }
                    me.Energy -= 4 + s; me.StormCharge = 0;
                    if (me.Energy <= 0)
                    {
                        me.DeathCause = "struck by their own storm";
                    }
                }
            }
        }

        static void StormHit(Fight f, Fighter me, Fighter t, bool fromStormform)
        {
            if (PathAvoidBolt(f, me, t))
            {
                return;
            }
            double dmg = 10 + me.Cfg.Str;
            if (me.P("Storms") >= 6)
            {
                dmg *= 1.25;
            }
            t.Energy -= dmg;
            if (t.StormformCycles == 0)
            {
                t.Unconscious = Math.Max(t.Unconscious, 15);
            }
            if (t.Energy <= 0)
            {
                t.DeathCause = $"was struck by {me.Name}'s lightning";
            }
            f.Say($"  lightning arcs into {t.Name}: -{dmg:0}{(fromStormform ? "" : ", stunned")}", SimLog.Spell);
        }

        static bool PathEatSpell(Fight f, Fighter caster, Fighter t, string spell)
        {
            if (t.P("Void") < 2 || !t.VoidOpen || f.R.Next(100) >= PathVoid.EatPercent)
            {
                return false;
            }
            t.VoidSpells.Add(spell);
            if (++caster.Eaten >= 2)
            {
                caster.MeleeOnly = true;
            }
            f.Say($"  {t.Name}'s void swallows the {spell}!", SimLog.Avoid);
            return true;
        }

        static bool PathAvoidBolt(Fight f, Fighter att, Fighter def)
        {
            def.Decoys.RemoveAll(d => d.until <= f.Cycle);
            if (def.Decoys.Count > 0 && f.R.Next(def.Decoys.Count + 1) > 0)
            {
                def.Decoys.RemoveAt(0);
                f.Say("  it strikes an illusion!", SimLog.Avoid);
                return true;
            }
            if (def.P("Illusions") >= 4 && f.R.Next(100) < PathAvoid.ShiftPercent)
            {
                f.Say("  the body shifts: it finds nothing.", SimLog.Avoid);
                return true;
            }
            return false;
        }

        static bool PathRevive(Fight f, Fighter me)
        {
            if (me.Out)
            {
                return false;
            }
            if (me.P("Death") >= 8 && me.Revives == 0)
            {
                me.Revives++; me.Energy = 30; me.DeathCause = null; f.Say($"{me.Name} revives (Death LVL 8)!", SimLog.Status); return true;
            }
            if (me.P("Soul") >= 8 && me.PhylacteryIntegrity > 0)
            {
                // PathSoul.Sustains / Tick
                if (me.PhylacteryIntegrity == 100 && me.Energy <= 0 && f.Cycle % PathSoul.SustainDrainEvery == 0)
                {
                    f.Say($"{me.Name}'s phylactery holds their soul!", SimLog.Status);
                }
                me.Energy = Math.Max(me.Energy, -me.MaxEnergy);
                if (f.Cycle % PathSoul.SustainDrainEvery == 0)
                {
                    me.PhylacteryIntegrity--;
                }
                if (me.PhylacteryIntegrity <= 0)
                {
                    f.Say($"{me.Name}'s phylactery cracks apart.", SimLog.Status);
                    return false;
                }
                me.DeathCause = null; return true;
            }
            return false;
        }

        // hits from things
        static void ObjHit(Fight f, Fighter att, Fighter def, double hitPower, string dmgType, int objStrength, bool half, string what)
        {
            var target = def.Parts[f.R.Next(def.Parts.Count)];
            hitPower *= LoreDealt(att, def);
            Expose(def, target, -(15 * def.Cfg.Dex));
            double pm = 1, im = 1, bm = 1, em = 1;
            switch (dmgType)
            {
                case "piercing": pm = 1.0; im = 2.0; bm = 0.6; em = 1.5; break;
                case "slashing": pm = 1.1; im = 0.9; bm = 1.2; em = 1.3; break;
                case "bashing": pm = 1.4; im = 1.8; bm = 0.3; em = 1.5; break;
            }
            double PF = 1 + hitPower * 0.05, WF = 1 + objStrength * 0.05, focusMod = Math.Max(0.1, 1 - 0.1 * def.Focus);
            int pain = (int)(20 * pm * PF * WF * focusMod), integ = (int)(20 * im * WF * PF), bleed = (int)(2 * bm * PF * WF), energy = (int)(10 * em * PF * WF);
            if (half)
            {
                pain /= 2;
                integ /= 2;
                bleed /= 2;
                energy /= 2;
            }
            if (f.R.Next(100) < target.Coverage)
            {
                if (f.R.Next(100) < 20)
                {
                    f.Say($"  {what} fully deflected by {target.CoverageName}!", SimLog.Avoid);
                    return;
                }
                pain /= 2; integ /= 2; bleed /= 2; energy /= 2;
            }
            int armorDamage = f.R.Next(3, Math.Max((int)hitPower, 1) + 4);
            if (f.R.Next(100) < def.NaturalArmor)
            {
                def.NaturalArmor -= armorDamage;
            }
            else if (def.NaturalArmor > 0)
            {
                def.NaturalArmor -= armorDamage;
                return;
            }
            if (def.Lore(PathLore.Photonexus))
            {
                integ = (int)(integ * 0.8);
            }
            target.Integrity = Math.Max(0, target.Integrity - integ);
            def.Bleeding += bleed; def.Pain += pain; def.Energy -= energy;
            if (def.P("Storms") >= 1)
            {
                def.StormCharge = Math.Min(MaxCharge(def), def.StormCharge + 5);
            }
            f.Say($"  {what} HITS {target.Type}: -{energy} energy, +{pain} pain, +{bleed} bleeding. ({def.Name}: {Math.Max(0, def.Energy):0}/{def.MaxEnergy:0})", SimLog.Damage);
            if (def.Energy <= 0)
            {
                def.DeathCause = $"was killed by {att.Name}'s {what}";
            }
        }

        static bool Dodged(Fight f, Fighter def, int casterPath) => def.Unconscious == 0 && f.R.Next(100) < Game1.ConjuredDodgeChance(def.Cfg.Dex, casterPath);

        static void Star(Fight f, Fighter att, Fighter def, int stars)
        {
            if (Dodged(f, def, stars) || PathAvoidBolt(f, att, def))
            {
                f.Say("  the star misses.", SimLog.Avoid);
                return;
            }
            ObjHit(f, att, def, 1 + stars, "bashing", 5, true, "star");
            if (stars >= 4)
            {
                def.Destabilized += f.R.Next(8, 20);
            }
        }

        static void AddFire(Fighter t, int amount)
        {
            if (amount <= 0)
            {
                return;
            }
            int add = (int)Math.Round(amount * 40.0 / (40 + Math.Max(0, t.FireSec)));
            t.FireSec = Math.Min(Architect.FireCap, t.FireSec + Math.Max(1, add));
        }

        // the kit
        static int Cd(Fighter me, double cycles) => (int)Math.Round(cycles / Math.Max(0.1, me.Speed));
        public static int PathTryPercent = 40;
        public static int FlamestrikesCast;   // counter for the fire report

        static bool PathAct(Fight f, Fighter me, Fighter foe)
        {
            if (me.Cfg.Path == null || me.PathLevelZero())
            {
                return false;
            }
            // shadow: slip back out (EnemyAI: after 2 turns); here the next swing ends it anyway
            if (!(me.Energy > Math.Max(20, me.MaxEnergy / 5) && f.R.Next(100) < PathTryPercent))
            {
                return false;
            }
            return TryPathSim(f, me, foe);
        }

        partial class Fighter { public bool PathLevelZero() => Cfg.PathLevel <= 0; }

        static bool Spend(Fighter me, double cost)
        {
            cost = me.Lore(PathLore.Archancient) ? cost * 0.75 : cost;
            if (me.Energy < cost)
            {
                return false;
            }
            me.Energy -= cost;
            return true;
        }
        static bool Afford(Fighter me, decimal cost) => me.Energy > (double)cost * (me.Lore(PathLore.Archancient) ? 0.75 : 1) + 10;

        static bool TryPathSim(Fight f, Fighter me, Fighter foe)
        {
            int L = me.Cfg.PathLevel; double frac = me.MaxEnergy > 0 ? me.Energy / me.MaxEnergy : 1;
            bool weakFoe = foe.Energy < foe.MaxEnergy / 3;
            switch (me.Cfg.Path)
            {
                case "Reality":
                    if (L < 8)
                    {
                        return false;
                    }
                    me.Cooldown += Cd(me, 40); me.Energy -= 20 - L;
                    if (++me.BlipTries >= 3)
                    {
                        foe.Energy = -1000;
                        foe.DeathCause = Loc.En("command_processor.was_blipped_from_reality");
                        f.Say($"{me.Name} blips {foe.Name} from reality!", SimLog.Spell);
                        Die(f, foe);
                    }
                    else
                    {
                        f.Say($"{me.Name} tears at reality ({me.BlipTries}/3)...", SimLog.Spell);
                    }
                    return true;
                case "Heat":
                    if (L >= 8 && me.FireSec <= 0 && f.R.Next(3) == 0)
                    {
                        me.Cooldown += Cd(me, 15);
                        me.Energy -= 15 - L;
                        me.FireSec += 2500;
                        f.Say($"{me.Name} bursts into flame!", SimLog.Spell);
                        return true;
                    }
                    if (L >= 4 && me.Main != null && me.WeaponHeat < 100 && f.R.Next(3) == 0)
                    {
                        me.Cooldown += Cd(me, 15);
                        me.Energy -= 10 - L;
                        me.WeaponHeat += 50;
                        f.Say($"{me.Name} sears their weapon!", SimLog.Spell);
                        return true;
                    }
                    if (L >= 2)
                    {
                        me.Cooldown += Cd(me, 15); me.Energy -= Math.Max(0, 15 - L);
                        f.Say($"{me.Name} flamestrikes!", SimLog.Spell); FlamestrikesCast++;
                        if (Dodged(f, foe, L) || PathAvoidBolt(f, me, foe))
                        {
                            f.Say("  the wave misses.", SimLog.Avoid);
                            return true;
                        }
                        ObjHit(f, me, foe, Architect.WaveHitPower(L), "bashing", 5, false, "wave of flame");
                        AddFire(foe, Architect.WaveFire(L, me.FireSec > 0, f.R.Next));
                        return true;
                    }
                    return false;
                case "Stars":
                    if (L < 6)
                    {
                        return false;
                    }
                    if (L >= 8 && f.R.Next(2) == 0)
                    {
                        me.Cooldown += Cd(me, 15); me.Energy -= Math.Max(0, 25 - L);
                        f.Say($"{me.Name} starsmites!", SimLog.Spell);
                        for (int i = 0; i < 3; i++) { var p = foe.Parts[f.R.Next(foe.Parts.Count)]; p.Integrity = Math.Max(0, p.Integrity - f.R.Next(10, 15 + L)); }
                        foe.Bleeding += f.R.Next(2, 2 + L); foe.Energy -= f.R.Next(4, 8 + L) * LoreDealt(me, foe);
                        if (foe.Energy <= 0)
                        {
                            foe.DeathCause = $"was killed by {me.Name}'s starsmite";
                        }
                        return true;
                    }
                    me.Cooldown += Cd(me, 15); me.Energy -= Math.Max(0, 12 - L);
                    f.Say($"{me.Name} starstrikes!", SimLog.Spell);
                    for (int i = f.R.Next(2, 4); i > 0 && foe.Alive; i--) Star(f, me, foe, L);
                    return true;
                case "Light":
                    if (!me.Spark)
                    {
                        me.Cooldown += Cd(me, 5);
                        me.Energy -= Math.Max(0, 5 - L);
                        me.Spark = true;
                        f.Say($"{me.Name} conjures a spark.", SimLog.Spell);
                        return true;
                    }
                    if (L >= 2 && f.R.Next(3) == 0)
                    {
                        me.Cooldown += Cd(me, 15); me.Energy -= Math.Max(0, 10 - L); me.Spark = false;
                        foe.Blind = Math.Max(foe.Blind, Blind(foe, 100)); f.Say($"{me.Name}'s spark blinds {foe.Name}!", SimLog.Spell); return true;
                    }
                    if (L >= 4)
                    {
                        me.Cooldown += Cd(me, 15); me.Energy -= Math.Max(0, 10 - L); me.Spark = false;
                        var p = foe.Parts[f.R.Next(foe.Parts.Count)];
                        p.Integrity = Math.Max(0, p.Integrity - f.R.Next(10, Math.Max(10, L * 4 - 1) + 1));
                        foe.Bleeding += f.R.Next(4, 5 + L); foe.Pain += f.R.Next(5, 6 + L);
                        f.Say($"{me.Name} evokes a strike at {foe.Name}'s {p.Type}.", SimLog.Spell); return true;
                    }
                    return false;
                case "Death":
                    if (L < 4)
                    {
                        return false;
                    }
                    me.Cooldown += Cd(me, 15); me.Energy -= Math.Max(0, 15 - L);
                    f.Say($"{me.Name} fires a spectral bolt!", SimLog.Spell);
                    if (Dodged(f, foe, L) || PathAvoidBolt(f, me, foe))
                    {
                        f.Say("  it misses.", SimLog.Avoid);
                        return true;
                    }
                    foe.Energy -= (15 + 2 * me.Focus) * LoreDealt(me, foe);
                    if (foe.Energy <= 0)
                    {
                        foe.DeathCause = $"was killed by {me.Name}'s spectral bolt";
                    }
                    return true;
                case "Shadow":
                    if (L >= 4 && !me.Invisible && f.R.Next(100) < 4)
                    {
                        me.Invisible = true;
                        f.Say($"{me.Name} becomes one with the shadows!", SimLog.Spell);
                        return true;
                    }
                    return false;
                case "Storms":
                    if (L < 2)
                    {
                        return false;
                    }
                    if (L >= 8 && me.StormformCycles == 0 && Afford(me, PathStorms.StormformCost) && f.R.Next(3) == 0)
                    {
                        Spend(me, (double)PathStorms.StormformCost); me.StormformCycles = PathStorms.StormformLength; me.OnGround = false; me.Cooldown += Cd(me, 5);
                        f.Say($"{me.Name} becomes the storm!", SimLog.Spell); return true;
                    }
                    if (me.StormCharge >= (double)PathStorms.ThunderCharge && Afford(me, PathStorms.ThunderCost))
                    {
                        Spend(me, (double)PathStorms.ThunderCost); me.StormCharge -= (double)PathStorms.ThunderCharge; me.Cooldown += Cd(me, 15);
                        f.Say($"{me.Name} calls the storm down...", SimLog.Spell);
                        if (PathAvoidBolt(f, me, foe))
                        {
                            return true;
                        }
                        double dmg = 12 + me.Cfg.Str * 1.5;
                        if (L >= 6)
                        {
                            dmg *= 1.25;
                        }
                        if (me.SoulburnCycles > 0)
                        {
                            dmg *= 1.1;
                        }
                        foe.Energy -= dmg;
                        if (foe.P("Storms") >= 1)
                        {
                            foe.StormCharge = Math.Min(MaxCharge(foe), foe.StormCharge + 5);
                        }
                        if (foe.Energy <= 0)
                        {
                            foe.DeathCause = $"was struck down by {me.Name}'s thunderstrike";
                        }
                        f.Say($"  lightning strikes {foe.Name}: -{dmg:0}", SimLog.Spell); return true;
                    }
                    return false;   // (channel: only into someone else hurt - a duel has no ally)
                case "Time":
                    if (L >= 8 && !me.StopUsed && Afford(me, PathTime.StopCost) && frac < 0.5)
                    {
                        Spend(me, (double)PathTime.StopCost); me.StopUsed = true; foe.FrozenUntil = f.Cycle + PathTime.StopCycles; me.Cooldown += Cd(me, 3);
                        f.Say($"{me.Name} stops time!", SimLog.Spell); return true;
                    }
                    if (L >= 6 && Afford(me, PathTime.StallCost) && f.Cycle >= me.StallReady && f.R.Next(2) == 0)
                    {
                        Spend(me, (double)PathTime.StallCost); me.StallReady = f.Cycle + PathTime.StallCooldown; me.Cooldown += Cd(me, 10);
                        foe.Cooldown += PathTime.StallBase + me.Focus; f.Say($"{me.Name} stalls {foe.Name}'s moment (+{PathTime.StallBase + me.Focus} cycles).", SimLog.Spell); return true;
                    }
                    return false;
                case "Illusions":
                    me.Decoys.RemoveAll(d => d.until <= f.Cycle);
                    if (L >= 6 && Afford(me, PathIllusions.PhantasmCost) && f.Cycle >= me.PhantasmReady)
                    {
                        Spend(me, (double)PathIllusions.PhantasmCost); me.PhantasmReady = f.Cycle + PathIllusions.PhantasmCooldown; me.Cooldown += Cd(me, 15);
                        me.Decoys.Add((true, f.Cycle + PathIllusions.PhantasmLife)); f.Say($"{me.Name} shapes a phantasm!", SimLog.Spell); return true;
                    }
                    if (L >= 2 && me.Decoys.Count(d => !d.phantasm) < (L >= 4 ? 2 : 1) && Afford(me, PathIllusions.MirrorCost) && f.R.Next(3) == 0)
                    {
                        Spend(me, (double)PathIllusions.MirrorCost); me.Cooldown += Cd(me, 15);
                        me.Decoys.Add((false, f.Cycle + PathIllusions.MirrorLife)); f.Say($"{me.Name} splits into two!", SimLog.Spell); return true;
                    }
                    return false;
                case "Ethereality":
                    if (L >= 6 && weakFoe && Afford(me, PathEthereality.VeilCost))
                    {
                        Spend(me, (double)PathEthereality.VeilCost); me.Cooldown += Cd(me, 20);
                        foe.Out = true; foe.DeathCause = "veiled into the fractal realm"; f.Say($"{me.Name} veils {foe.Name}!", SimLog.Death); return true;
                    }
                    if (L >= 4 && frac < 0.25 && Afford(me, PathEthereality.PhaseCost) && f.R.Next(2) == 0)
                    {
                        Spend(me, (double)PathEthereality.PhaseCost); me.Out = true; me.Escaped = true; me.DeathCause = "phased out";
                        f.Say($"{me.Name} phases out of the fight!", SimLog.Death); return true;
                    }
                    return false;
                case "Void":
                    if (L < 2)
                    {
                        return false;
                    }
                    if (!me.VoidOpen && Afford(me, PathVoid.OpenCost))
                    {
                        Spend(me, (double)PathVoid.OpenCost); me.VoidOpen = true; me.VoidStock = L >= 4 ? VoidStockRocks : 0; me.Cooldown += Cd(me, 15);
                        f.Say($"{me.Name} tears open a void.", SimLog.Spell); return true;
                    }
                    if (me.VoidOpen && L >= 6 && weakFoe && Afford(me, PathVoid.DevourCost))
                    {
                        Spend(me, (double)PathVoid.DevourCost); me.Cooldown += Cd(me, 20);
                        int mine = me.Cfg.Str + me.Cfg.End + f.R.Next(1, 21), theirs = foe.Cfg.Str + foe.Cfg.End + f.R.Next(1, 21);
                        if (mine > theirs)
                        {
                            foe.Out = true;
                            foe.DeathCause = "devoured by the void";
                            f.Say($"The void pulls {foe.Name} in.", SimLog.Death);
                        }
                        else
                        {
                            f.Say($"{foe.Name} struggles free of the void.", SimLog.Spell);
                        }
                        return true;
                    }
                    if (me.VoidOpen && L >= 4 && me.VoidSpells.Count > 0 && Afford(me, PathVoid.EjectCost))
                    {
                        Spend(me, (double)PathVoid.EjectCost); var sp = me.VoidSpells[0]; me.VoidSpells.RemoveAt(0);
                        f.Say($"The void spits the swallowed {sp} back out!", SimLog.Spell);
                        Cast(f, me, foe, sp, 0);   // re-cast as yours (free: the energy was the caster's)
                        return true;
                    }
                    if (me.VoidOpen && L >= 4 && me.VoidStock > 0 && Afford(me, PathVoid.EjectCost))
                    {
                        Spend(me, (double)PathVoid.EjectCost); me.VoidStock--; me.Cooldown += Cd(me, 10);
                        f.Say($"The void spits a rock at {foe.Name}!", SimLog.Spell);
                        if (Dodged(f, foe, 0) || PathAvoidBolt(f, me, foe))
                        {
                            f.Say("  it misses.", SimLog.Avoid);
                            return true;
                        }
                        ObjHit(f, me, foe, me.Cfg.Dex + 1.5 * 1 + VoidRockWeight / 250.0, "bashing", 3, false, "ejected rock");
                        return true;
                    }
                    return false;
                case "Soul":
                    if (L >= 4 && me.Souls > 0 && me.SoulburnCycles == 0 && Afford(me, PathSoul.SoulburnCost))
                    {
                        Spend(me, (double)PathSoul.SoulburnCost); me.Souls--; me.SoulburnCycles = PathSoul.SoulburnLength; me.Cooldown += Cd(me, 5);
                        f.Say($"{me.Name} burns a soul!", SimLog.Spell); return true;
                    }
                    return false;
                case "Forge":
                    if (L >= 2 && me.Main != null && me.TemperCycles == 0 && Afford(me, PathForge.TemperCost))
                    {
                        Spend(me, (double)PathForge.TemperCost); me.TemperCycles = PathForge.TemperCycles; me.Cooldown += Cd(me, 15);
                        f.Say($"{me.Name} tempers their weapon.", SimLog.Spell); return true;
                    }
                    return false;
            }
            return false;   // Life, Lore, Body: nothing to activate in a duel
        }

        public const int VoidStockRocks = 3, VoidRockWeight = 1000;

        public const int SimSoulsHeld = 3;
    }
}
