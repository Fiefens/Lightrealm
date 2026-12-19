using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    public static partial class CombatBalance
    {
        static readonly int N = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_BALANCE_N"), out int n) ? n : 400; const int Seed = 12345;
        static StringBuilder _out;

        static SimConfig Base() => new SimConfig { Race = 2, Armor = 1, Weapon = 3, WeaponMat = 2, Str = 5, Dex = 5, Agi = 5, End = 5, Focus = 5, WeaponSkill = 2, DefenseSkill = 2 };

        static void Line(string s = "") => _out.AppendLine(s);
        static string Pct(double v) => $"{v,5:0.0}%";

        static (double win, double draws, double secs, CombatSimEngine.BatchStats s) Duel(SimConfig a, SimConfig b, int n = 0)
        {
            if (n <= 0)
            {
                n = N;
            }
            var s1 = CombatSimEngine.Batch(a, b, n / 2, Seed, false);
            var s2 = CombatSimEngine.Batch(b, a, n / 2, Seed + 1, false);
            double wins = s1.WinsA + s2.WinsB, draws = s1.Draws + s2.Draws;
            double win = 100.0 * (wins + draws / 2) / (s1.N + s2.N);
            return (win, 100.0 * draws / (s1.N + s2.N), (s1.AvgSeconds + s2.AvgSeconds) / 2, s1);
        }

        static string Causes(CombatSimEngine.BatchStats s) =>
            string.Join(", ", s.CausesB.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {100 * kv.Value / Math.Max(1, s.N)}%"));

        static void RaceTuning(string file)
        {
            _out = new StringBuilder();
            var designs = new (string, (double, double, double) L, (double, double, double) Nf)[]
            {
                ("L +10% energy -3% speed | N +12% power -3% energy", (1.1, 1.0, 0.97), (0.97, 1.12, 1.0)),
                ("L +8% energy -3% speed | N +10% power -3% energy", (1.08, 1.0, 0.97), (0.97, 1.1, 1.0)),
                ("L +10% energy -4% speed | N +12% power -4% energy", (1.1, 1.0, 0.96), (0.96, 1.12, 1.0)),
                ("L +8% energy -2% speed | N +10% power -2% energy", (1.08, 1.0, 0.98), (0.98, 1.1, 1.0)),
            };
            foreach (var (name, l, nf) in designs)
            {
                CombatSimEngine.RaceMods["luminarch"] = l; CombatSimEngine.RaceMods["nightfell"] = nf;
                double Rate(int ra, int rb, Action<SimConfig> mod = null) { var a = Base(); a.Race = ra; mod?.Invoke(a); var b = Base(); b.Race = rb; mod?.Invoke(b); return Duel(a, b).win; }
                double nl = Rate(1, 0), na = Rate(1, 2), la = Rate(0, 2);
                double nlSteel = Rate(1, 0, c => { c.Armor = 4; c.WeaponMat = 4; }), nlSkill = Rate(1, 0, c => { c.WeaponSkill = 6; c.DefenseSkill = 5; c.Str = 9; });
                Line($"{name}");
                Line($"   N vs L {Pct(nl)}   N vs A {Pct(na)}   L vs A {Pct(la)}   | late game N vs L: steel {Pct(nlSteel)}, veterans {Pct(nlSkill)}");
            }
            File.WriteAllText(file, _out.ToString());
        }

        static void LoreReport(string file)
        {
            _out = new StringBuilder();
            var t0 = DateTime.Now;
            Line("PATH OF LORE: constellations in a duel (CombatSimEngine). Win% of A (draws half), mirrored sides, " + N + " fights each.");
            Line($"Baseline B: {CombatSimEngine.Describe(Base())}");
            Line($"Noise check (identical): {Pct(Duel(Base(), Base()).win)}");
            Line();
            Line("== A has one constellation, B none (same build otherwise) ==");
            var ids = new[] { PathLore.Prism, PathLore.Photonexus, PathLore.Serpent, PathLore.Nightfell, PathLore.Quetzal, PathLore.Cnidriarch, PathLore.Moari,
                              PathLore.Cassartrae, PathLore.Felae, PathLore.Shobe, PathLore.Calamity, PathLore.Day, PathLore.Night };
            foreach (int id in ids)
            {
                var a = Base(); a.Lore.Add(id); var r = Duel(a, Base());
                Line($"{PathLore.Name(id),-16} {Pct(r.win)}   fight {r.secs,5:0.0}s");
            }
            { var a = Base(); a.Lore.Add(PathLore.Shade); a.LowLight = true; var b = Base(); b.LowLight = true; Line($"{Loc.En("path_lore.the_shade"),-16} {Pct(Duel(a, b).win)}   (a dark room: both LowLight)"); }
            { var b = Base(); b.Race = 3; var a0 = Base(); var a1 = Base(); a1.Lore.Add(PathLore.Wyrm); Line($"{Loc.En("path_lore.the_wyrm"),-16} {Pct(Duel(a1, b).win)}   vs a moari (large): without {Pct(Duel(a0, b).win)}"); }
            { var b = Base(); b.Construct = true; var a1 = Base(); a1.Lore.Add(PathLore.Guardian); Line($"{Loc.En("path_lore.the_guardian"),-16} {Pct(Duel(a1, b).win)}   vs a construct-flagged baseline (without: {Pct(Duel(Base(), b).win)})"); }
            { var a = Base(); a.WeaponSkill++; a.DefenseSkill++; Line($"{Loc.En("path_lore.the_archancient"),-16} {Pct(Duel(a, Base()).win)}   (+1 every proficiency, as weapon +1 / defence +1; its path discount needs a path)"); }
            Line("(Not in a duel: The Resistant needs allies, the rest are out of combat.)");
            Line();

            Line("== The Shobe (+3 energy a second): A with vs A without, against the same B ==");
            Line("matchup                                   without   with    delta   fight(with)");
            foreach (var (label, mod, bmod) in new (string, Action<SimConfig>, Action<SimConfig>)[]
            {
                ("baseline vs baseline", c => { }, c => { }),
                ("both steel armour", c => c.Armor = 4, c => c.Armor = 4),
                ("both veterans (wpn 6, def 5, STR 9)", c => { c.WeaponSkill = 6; c.DefenseSkill = 5; c.Str = 9; }, c => { c.WeaponSkill = 6; c.DefenseSkill = 5; c.Str = 9; }),
                ("both smart reactions", c => c.Reaction = 1, c => c.Reaction = 1),
                ("both unarmed", c => c.Weapon = 0, c => c.Weapon = 0),
                ("A archaix vs B nightfell", c => { }, c => c.Race = 1),
                ("A END 3 vs B END 9", c => c.End = 3, c => c.End = 9),
                ("A with flail (slow thrashing)", c => c.Weapon = 14, c => { }),
                ("both spellcasters (flash flame 2)", c => { c.Spells.Add("flash flame"); c.SpellPower = 2; }, c => { c.Spells.Add("flash flame"); c.SpellPower = 2; }),
            })
            {
                var a0 = Base(); mod(a0); var b = Base(); bmod(b);
                var a1 = a0.Clone(); a1.Lore.Add(PathLore.Shobe);
                var r0 = Duel(a0, b); var r1 = Duel(a1, b);
                Line($"{label,-41} {Pct(r0.win)}  {Pct(r1.win)}  {r1.win - r0.win,+6:+0.0;-0.0}   {r1.secs,6:0.0}s");
            }
            Line();
            Line("Shobe vs other energy constellations (A has it, B baseline): " +
                 string.Join("   ", new[] { PathLore.Prism, PathLore.Day, PathLore.Shobe }.Select(id => { var a = Base(); a.Lore.Add(id); return $"{PathLore.Name(id)} {Pct(Duel(a, Base()).win)}"; })));
            { var a = Base(); a.Lore.Add(PathLore.Shobe); var b = Base(); b.Lore.Add(PathLore.Shobe); Line($"Both have The Shobe: {Pct(Duel(a, b).win)}   avg fight {Duel(a, b).secs:0.0}s (baseline {Duel(Base(), Base()).secs:0.0}s)"); }
            Line($"(ran in {(DateTime.Now - t0).TotalSeconds:0}s)");
            File.WriteAllText(file, _out.ToString());
        }

        static void PathsReport(string file)
        {
            _out = new StringBuilder();
            var t0 = DateTime.Now;
            Line("PATHS IN A DUEL (CombatSimEngine + CombatSimPaths). Win% of A (draws half), mirrored sides, " + N + " fights each.");
            Line($"Baseline B: {CombatSimEngine.Describe(Base())}");
            Line("A = the baseline with the path at that level (its odd-level stat raises included) using the NPC path kit");
            Line("(EnemyAI.TryPath/TryNewPath: 40% try a turn while energy > max(20, max/5)). 'vs plain' = B as above;");
            Line("'vs stats' = B also gets the path's stat raises, so it measures the abilities alone. Phasing out counts as a draw.");
            Line($"Noise check (identical): {Pct(Duel(Base(), Base()).win)}");
            Line();
            Line("path         stat |  LVL 2 plain/stats |  LVL 4 plain/stats |  LVL 6 plain/stats |  LVL 8 plain/stats | fight s (L8)");
            foreach (var p in PathScreen.Paths)
            {
                var cells = new List<string>(); double secs = 0;
                foreach (int lv in new[] { 2, 4, 6, 8 })
                {
                    var a = CombatSimEngine.WithPath(Base(), p.Name, lv);
                    var r1 = Duel(a, Base()); var r2 = Duel(a, CombatSimEngine.WithPath(Base(), p.Name, lv, statsOnly: true));
                    cells.Add($"{Pct(r1.win)} {Pct(r2.win)}");
                    if (lv == 8)
                    {
                        secs = r2.secs;
                    }
                }
                Line($"{p.Name,-12} {p.Stat,-4} | {string.Join(" | ", cells)} | {secs,5:0.0}");
            }
            Line();
            Line("LVL 8, 'vs stats', other conditions (longer fights show what buffs are worth):");
            Line("path         | fight to the end (no morale) | both steel armour | both smart reactions");
            foreach (var p in PathScreen.Paths)
            {
                var a = CombatSimEngine.WithPath(Base(), p.Name, 8); var b = CombatSimEngine.WithPath(Base(), p.Name, 8, statsOnly: true);
                CombatSimEngine.Morale = false; double nm = Duel(a, b).win; CombatSimEngine.Morale = true;
                var a2 = a.Clone(); a2.Armor = 4; var b2 = b.Clone(); b2.Armor = 4;
                var a3 = a.Clone(); a3.Reaction = 1; var b3 = b.Clone(); b3.Reaction = 1;
                Line($"{p.Name,-12} | {Pct(nm),28} | {Pct(Duel(a2, b2).win),17} | {Pct(Duel(a3, b3).win),20}");
            }
            Line();
            Line("Against a spellcaster B (flash flame + chaos flare, spell power 2; same stat raises), where the void has something to eat:");
            foreach (var p in new[] { "Void", "Ethereality", "Illusions", "Storms" })
            {
                var row = new List<string>();
                foreach (int lv in new[] { 2, 4, 6, 8 })
                {
                    var b = CombatSimEngine.WithPath(Base(), p, lv, statsOnly: true); b.Spells.Add("flash flame"); b.Spells.Add("chaos flare"); b.SpellPower = 2;
                    var b0 = b.Clone(); var a0 = CombatSimEngine.WithPath(Base(), p, lv, statsOnly: true);
                    row.Add($"LVL {lv} {Pct(Duel(CombatSimEngine.WithPath(Base(), p, lv), b).win)} (no path {Pct(Duel(a0, b0).win)})");
                }
                Line($"{p,-12} {string.Join("   ", row)}");
            }
            Line();
            Line("Path vs path at LVL 8 (row = A, column = B, both with their own path):");
            var names = PathScreen.Paths.Select(p => p.Name).ToList();
            Line("             " + string.Join(" ", names.Select(n => n.Substring(0, Math.Min(5, n.Length)).PadLeft(5))));
            foreach (var pa in names)
            {
                var row = new List<string>();
                foreach (var pb in names)
                    row.Add(pa == pb ? "  -  " : $"{Duel(CombatSimEngine.WithPath(Base(), pa, 8), CombatSimEngine.WithPath(Base(), pb, 8), N / 4).win,5:0}");
                Line($"{pa,-12} {string.Join(" ", row)}");
            }
            Line();
            Line("Assumptions: Soul holds 3 harvested souls going in; Soul LVL 8 has a phylactery at 100 integrity bound already; Forge's");
            Line($"weapon is its own blessed one at item level {CombatSimEngine.BlessedLevel} (LVL 4+); Void LVL 4+ starts with {CombatSimEngine.VoidStockRocks} rocks ({CombatSimEngine.VoidRockWeight} g) stored;");
            Line("Lore takes the best duel picks in a fixed order (Photonexus, Night, Felae, Calamity, Cnidriarch, Prism, Serpent, Day; no Shobe).");
            Line("Not representable in a 1v1 duel: Life (tamed animals), Light LVL 6 healing / LVL 8 nexus, Death LVL 2/6 undead,");
            Line("Storms channel (heals only someone else) and chain discharge (needs a 2nd foe), Time mark/rewind (position only),");
            Line("Ethereality crossing, Void eating (B casts nothing; melee is never eaten) / The Deep, Soul project, Forge reforge,");
            Line("Reality LVL 2-6 (object edits), Shadow stealth outside the fight, Lore out-of-combat constellations, The Shobe.");
            Line($"(ran in {(DateTime.Now - t0).TotalSeconds:0}s)");
            File.WriteAllText(file, _out.ToString());
        }

        static void FireReport(string file)
        {
            _out = new StringBuilder();
            Line("PATH OF HEAT, used every turn (path try 100%), no morale. " + N + " fights each, mirrored.");
            Line($"Baseline foe: {CombatSimEngine.Describe(Base())}");
            var vet = Base(); vet.Armor = 4; vet.End = 8; vet.WeaponSkill = 5; vet.DefenseSkill = 5;
            Line($"Veteran foe: {CombatSimEngine.Describe(vet)}");
            Line();
            CombatSimEngine.Morale = false;
            foreach (var (name, foe) in new[] { ("baseline", Base()), ("veteran", vet) })
            {
                Line($"vs {name}:   LVL | win%  | fight s | strikes/fight | (NPC kit 40%: win%, s)");
                foreach (int lv in new[] { 2, 4, 6, 8 })
                {
                    var a = CombatSimEngine.WithPath(Base(), "Heat", lv);
                    CombatSimEngine.PathTryPercent = 100; CombatSimEngine.FlamestrikesCast = 0;
                    var r = Duel(a, foe); double strikes = CombatSimEngine.FlamestrikesCast / (double)N;
                    CombatSimEngine.PathTryPercent = 40;
                    var k = Duel(a, foe);
                    Line($"              {lv}  | {Pct(r.win)} | {r.secs,7:0.0} | {strikes,13:0.0} | {Pct(k.win)}, {k.secs:0.0}");
                }
                Line();
            }
            CombatSimEngine.Morale = true; CombatSimEngine.PathTryPercent = 40;
            File.WriteAllText(file, _out.ToString());
        }

        public static void Run(string file)
        {
            if (file.StartsWith("fire:"))
            {
                FireReport(file.Substring(5));
                return;
            }
            if (file.StartsWith("paths:"))
            {
                PathsReport(file.Substring(6));
                return;
            }
            if (file.StartsWith("races:"))
            {
                RaceTuning(file.Substring(6));
                return;
            }
            if (file.StartsWith("lore:"))
            {
                LoreReport(file.Substring(5));
                return;
            }
            if (file.StartsWith("threat:"))
            {
                ThreatReport(file.Substring(7));
                return;
            } // Threat.cs tier calibration

            if (file.StartsWith("spells:"))
            {
                _out = new StringBuilder();
                foreach (var sp in CombatSimEngine.SpellList)
                    foreach (int pw in new[] { 1, 3 }) { var a = Base(); a.Spells.Add(sp); a.SpellPower = pw; Line($"spell {sp,-12} power {pw}: {Pct(Duel(a, Base()).win)}"); }
                File.WriteAllText(file.Substring(7), _out.ToString());
                return;
            }
            _out = new StringBuilder();
            CombatSimEngine.Proposed = Environment.GetEnvironmentVariable("LIGHTREALM_BALANCE_PROPOSED") == "1";
            if (CombatSimEngine.Proposed)
            {
                Line("*** PROPOSED RULES (sim only) ***");
            }
            var t0 = DateTime.Now;
            Line("LIGHTREALM COMBAT BALANCE REPORT (CombatSimEngine, current rules)");
            Line($"{N} fights per matchup, mirrored sides. Win% counts draws as half. Baseline B: {CombatSimEngine.Describe(Base())}");
            Line($"Noise check - identical builds (should be 50%): {Pct(Duel(Base(), Base()).win)}");
            Line();

            // stats
            Line("== 1. STATS: A gets +k in one stat (B all 5) ==");
            Line("stat         +2      +4      +8     avg fight (+4)");
            foreach (var (name, set) in new (string, Action<SimConfig, int>)[]
            {
                ("Strength", (c, v) => c.Str = v), ("Dexterity", (c, v) => c.Dex = v), ("Agility", (c, v) => c.Agi = v),
                ("Endurance", (c, v) => c.End = v), ("Focus", (c, v) => c.Focus = v),
            })
            {
                var row = new List<string>(); double secs = 0;
                foreach (int k in new[] { 2, 4, 8 })
                {
                    var a = Base(); set(a, 5 + k); var r = Duel(a, Base());
                    row.Add(Pct(r.win));
                    if (k == 4)
                    {
                        secs = r.secs;
                    }
                }
                Line($"{name,-11} {string.Join("  ", row)}   {secs:0.0}s");
            }
            Line("(Charisma and Creativity have no effect in a fight: they're social / crafting stats.)");
            Line();

            Line("== 2. STAT BUILDS: 10 extra points, all in one stat vs spread (2 each), round robin ==");
            var builds = new (string, Action<SimConfig>)[]
            {
                ("all STR", c => c.Str += 10), ("all DEX", c => c.Dex += 10), ("all AGI", c => c.Agi += 10),
                ("all END", c => c.End += 10), ("all FOC", c => c.Focus += 10), ("spread", c => { c.Str += 2; c.Dex += 2; c.Agi += 2; c.End += 2; c.Focus += 2; }),
            };
            foreach (var (an, af) in builds)
            {
                var res = new List<double>();
                foreach (var (bn, bf) in builds)
                {
                    if (an == bn)
                    {
                        continue;
                    }
                    var a = Base();
                    af(a);
                    var b = Base();
                    bf(b);
                    res.Add(Duel(a, b, N / 2).win);
                }
                Line($"{an,-9} average win {Pct(res.Average())}   vs each: {string.Join(" ", res.Select(v => $"{v:0}"))}");
            }
            Line();

            // races
            Line("== 3. RACES (same gear and stats) ==");
            var raceIdx = new[] { 0, 1, 2 };
            foreach (int ra in raceIdx)
            {
                var res = raceIdx.Where(rb => rb != ra).Select(rb => { var a = Base(); a.Race = ra; var b = Base(); b.Race = rb; return (CombatSimEngine.Races[rb].Name, Duel(a, b).win); }).ToList();
                Line($"{CombatSimEngine.Races[ra].Name,-10} " + string.Join("   ", res.Select(r => $"vs {r.Name}: {Pct(r.Item2)}")));
            }
            foreach (var (label, mod) in new (string, Action<SimConfig>)[] { ("unarmed", c => c.Weapon = 0), ("steel armour", c => c.Armor = 4), ("weapon skill 6", c => c.WeaponSkill = 6), ("strength 10", c => c.Str = 10) })
            {
                var a = Base(); a.Race = 1; mod(a); var b = Base(); b.Race = 0; mod(b);
                Line($"nightfell vs luminarch, both {label}: {Pct(Duel(a, b).win)}");
            }
            Line();

            // weapons
            Line("== 4. WEAPONS: round robin, iron, same stats (average win% vs every other weapon) ==");
            var wins = new Dictionary<int, List<double>>();
            for (int wa = 0; wa < CombatSimEngine.Weapons.Length; wa++) wins[wa] = new List<double>();
            for (int wa = 0; wa < CombatSimEngine.Weapons.Length; wa++)
                for (int wb = wa + 1; wb < CombatSimEngine.Weapons.Length; wb++)
                {
                    var a = Base(); a.Weapon = wa; var b = Base(); b.Weapon = wb;
                    double w = Duel(a, b, N / 2).win; wins[wa].Add(w); wins[wb].Add(100 - w);
                }
            foreach (var kv in wins.OrderByDescending(kv => kv.Value.Average()))
            {
                var wt = CombatSimEngine.Weapons[kv.Key];
                Line($"{wt.Type,-11} {wt.DamageType,-9} {wt.Weight,5}g{(wt.TwoHanded ? " 2H" : "   ")}  {Pct(kv.Value.Average())}");
            }
            Line("Same, against steel full armour on both sides:");
            var wins2 = CombatSimEngine.Weapons.Select((wt, i) => { var a = Base(); a.Weapon = i; a.Armor = 4; var b = Base(); b.Armor = 4; return (wt, Duel(a, b, N / 2).win); }).OrderByDescending(x => x.Item2);
            foreach (var (wt, w) in wins2) Line($"  {wt.Type,-11} vs armoured shortsword: {Pct(w)}");
            Line("Weapon material (shortsword vs iron shortsword):");
            for (int m = 0; m < CombatSimEngine.Materials.Length; m++) { var a = Base(); a.WeaponMat = m; Line($"  {CombatSimEngine.Materials[m].Name,-7} {Pct(Duel(a, Base()).win)}"); }
            Line();

            // armour and shields
            Line("== 5. ARMOUR AND SHIELDS ==");
            for (int ar = 0; ar < CombatSimEngine.ArmorNames.Length; ar++)
            {
                var a = Base(); a.Armor = ar; var r = Duel(a, Base());
                var a2 = Base(); a2.Armor = ar; a2.End = 12; var r2 = Duel(a2, Base());
                Line($"{CombatSimEngine.ArmorNames[ar],-20} {Pct(r.win)}   (with END 12: {Pct(r2.win)})   fight {r.secs:0.0}s");
            }
            for (int sh = 1; sh < CombatSimEngine.ShieldNames.Length; sh++)
            {
                var a = Base(); a.Shield = sh; var r = Duel(a, Base());
                var a2 = Base(); a2.Shield = sh; a2.Reaction = 1; var b2 = Base(); b2.Reaction = 1; var r2 = Duel(a2, b2);
                Line($"{CombatSimEngine.ShieldNames[sh],-20} {Pct(r.win)}   (both smart reactions: {Pct(r2.win)})");
            }
            Line();

            // targeting
            Line("== 6. BODY-PART TARGETING (A's strategy; B uses the NPC default) ==");
            foreach (var (label, mod) in new (string, Action<SimConfig>)[] { ("B in linen", c => { }), ("B in steel armour", c => c.Armor = 4), ("B with a shield", c => c.Shield = 2) })
            {
                Line($"-- {label}");
                var b = Base(); mod(b);
                var list = Enumerable.Range(0, CombatSimEngine.Strategies.Length).Select(st => { var a = Base(); a.Strategy = st; var r = Duel(a, b); return (CombatSimEngine.Strategies[st], r); }).OrderByDescending(x => x.r.win);
                foreach (var (st, r) in list) Line($"   {st,-34} {Pct(r.win)}  {r.secs,5:0.0}s  B died: {Causes(r.s)}");
            }
            Line();

            // reactions and proficiency
            Line("== 7. REACTIONS AND PROFICIENCY ==");
            foreach (int rx in new[] { 1, 2 }) { var a = Base(); a.Reaction = rx; Line($"A reacts '{CombatSimEngine.Reactions[rx]}' vs NPC random: {Pct(Duel(a, Base()).win)}"); }
            foreach (int lv in new[] { 1, 3, 4, 6 }) { var a = Base(); a.WeaponSkill = lv; Line($"weapon proficiency {lv} (B 2): {Pct(Duel(a, Base()).win)}"); }
            foreach (int lv in new[] { 1, 3, 4, 6 }) { var a = Base(); a.DefenseSkill = lv; Line($"defence proficiency {lv} (B 2): {Pct(Duel(a, Base()).win)}"); }
            Line();

            // skills, invocations, spells
            Line("== 8. SKILLS, INVOCATIONS, SPELLS (A gets one, B none) ==");
            foreach (var sk in CombatSimEngine.SkillList) { var a = Base(); a.Skills.Add(sk); Line($"skill {sk,-16} {Pct(Duel(a, Base()).win)}"); }
            foreach (var inv in CombatSimEngine.InvocationList)
            {
                var a = Base(); a.Invocations.Add(inv);
                var an = Base(); an.Race = 1; an.Invocations.Add(inv); var bn = Base(); bn.Race = 1;
                Line($"invocation {inv,-11} archaix {Pct(Duel(a, Base()).win)}   nightfell (vs nightfell) {Pct(Duel(an, bn).win)}");
            }
            foreach (var sp in CombatSimEngine.SpellList)
                foreach (int pw in new[] { 1, 3 }) { var a = Base(); a.Spells.Add(sp); a.SpellPower = pw; Line($"spell {sp,-12} power {pw}: {Pct(Duel(a, Base()).win)}"); }
            Line();

            Line($"(ran in {(DateTime.Now - t0).TotalSeconds:0}s)");
            File.WriteAllText(file, _out.ToString());
        }
    }
}
