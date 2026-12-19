using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    public static partial class CombatBalance
    {
        class ThreatSample { public List<(int Lv, double Gear)> Party = new(), Foes = new(); public double Win; }

        static void ThreatReport(string file)
        {
            _out = new StringBuilder();
            int n = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_BALANCE_N"), out var nn) ? nn : 1500;
            var r = new Random(1234);
            var samples = new List<ThreatSample>();
            var t0 = DateTime.Now;
            for (int i = 0; i < n; i++)
            {
                var s = new ThreatSample();
                int pc = 1 + r.Next(3), plv = 1 + r.Next(8);
                var pa = new List<SimConfig>(); var fo = new List<SimConfig>();
                for (int k = 0; k < pc; k++) { int lv = Math.Max(1, plv - r.Next(2)); var c = LevelConfig(r, lv, true); pa.Add(c); s.Party.Add((lv, CfgGear(c))); }
                int fc = 1 + r.Next(8);
                int flv = Math.Max(1, plv - 3 + r.Next(10));
                for (int k = 0; k < fc; k++) { int lv = Math.Max(1, flv - r.Next(4)); var c = LevelConfig(r, lv, false); fo.Add(c); s.Foes.Add((lv, CfgGear(c))); }
                int w = CombatSimEngine.RunGroup(pa, fo, r.Next());
                s.Win = w == 0 ? 1 : w == -1 ? 0.5 : 0;
                samples.Add(s);
            }
            Line(Loc.En("combat_balance_threat.threat_calibration_group_fights_in_s", ("n", n), ("totalSeconds", $"{(DateTime.Now - t0).TotalSeconds:0}")));
            Line(Loc.En("combat_balance_threat.targets_party_win_rate_easy_90"));
            Line();

            var best = (Off: Threat.LevelOffset, Sec: Threat.SecondWeight, Rst: Threat.RestWeight, Score: double.MaxValue);
            Line(Loc.En("combat_balance_threat.current_constants")); Table(samples, Threat.LevelOffset, Threat.SecondWeight, Threat.RestWeight, true);
            foreach (double off in new[] { 0.0, 0.5, 1, 1.5, 2, 3, 4, 6 })
                foreach (double sec in new[] { 0.45, 0.6, 0.7, 0.8, 0.9, 1.0, 1.1, 1.2 })
                    foreach (double rest in new[] { 0.25, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.1, 1.2 })
                    {
                        if (rest > sec)
                        {
                            continue;
                        }
                        double sc = Table(samples, off, sec, rest, false);
                        if (sc < best.Score)
                        {
                            best = (off, sec, rest, sc);
                        }
                    }
            Line();
            Line(Loc.En("combat_balance_threat.best_level_offset_second_x_rest", ("off", best.Off), ("sec", best.Sec), ("rst", best.Rst), ("score", $"{best.Score:0.000}")));
            Table(samples, best.Off, best.Sec, best.Rst, true);
            Line();
            Line(Loc.En("combat_balance_threat.party_win_rate_by_ratio_best"));
            Curve(samples, best.Off, best.Sec, best.Rst);
            // LIGHTREALM_THREAT_TRY="off,sec,rest;off,sec,rest": extra candidates to compare
            foreach (var t in (Environment.GetEnvironmentVariable("LIGHTREALM_THREAT_TRY") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var v = t.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Line(Loc.En("combat_balance_threat.try_level_offset_second_x_rest", ("v", v[0]), ("vB", v[1]), ("vC", v[2]), ("table", $"{Table(samples, v[0], v[1], v[2], false):0.000}")));
                Table(samples, v[0], v[1], v[2], true);
            }
            Line(Loc.En("combat_balance_threat.party_win_rate_by_ratio_current"));
            Curve(samples, Threat.LevelOffset, Threat.SecondWeight, Threat.RestWeight);
            File.WriteAllText(file, _out.ToString());
        }

        static void Curve(List<ThreatSample> samples, double off, double sec, double rest)
        {
            double P(int lv, double gear) => (lv + off) * (1 + gear);
            double G(IEnumerable<double> ps) { double sum = 0; int i = 0; foreach (var p in ps.OrderByDescending(x => x)) { sum += p * (i == 0 ? 1 : i == 1 ? sec : rest); i++; } return sum; }
            double[] edges = { 0, 0.4, 0.6, 0.8, 1.0, 1.2, 1.5, 2.0, 2.5, 3.5, 99 };
            for (int b = 0; b + 1 < edges.Length; b++)
            {
                var inb = samples.Where(s => { double q = G(s.Foes.Select(x => P(x.Lv, x.Gear))) / G(s.Party.Select(x => P(x.Lv, x.Gear))); return q >= edges[b] && q < edges[b + 1]; }).ToList();
                if (inb.Count > 0)
                {
                    Line(("  " + Loc.En("combat_balance_threat.ratio_fights", ("edges", $"{edges[b],4:0.0}"), ("edgesB", $"{edges[b + 1],-4:0.0}"), ("inb", $"{inb.Count,5}"), ("average", $"{inb.Average(s => s.Win) * 100,5:0.0}"))));
                }
            }
        }

        static readonly (double Lo, double Hi)[] TierTargets = { (0.90, 1.0), (0.65, 0.85), (0.40, 0.60), (0.15, 0.35), (0.0, 0.10) };

        static double Table(List<ThreatSample> samples, double off, double sec, double rest, bool print)
        {
            double P(int lv, double gear) => (lv + off) * (1 + gear);
            double G(IEnumerable<double> ps) { double sum = 0; int i = 0; foreach (var p in ps.OrderByDescending(x => x)) { sum += p * (i == 0 ? 1 : i == 1 ? sec : rest); i++; } return sum; }
            var win = new double[5]; var cnt = new int[5];
            foreach (var s in samples)
            {
                double ratio = G(s.Foes.Select(x => P(x.Lv, x.Gear))) / G(s.Party.Select(x => P(x.Lv, x.Gear)));
                int t = (int)Threat.TierOf(ratio);
                win[t] += s.Win; cnt[t]++;
            }
            double score = 0;
            for (int t = 0; t < 5; t++)
            {
                if (cnt[t] == 0)
                {
                    score += 0.2;
                    continue;
                }
                double rate = win[t] / cnt[t];
                double miss = rate < TierTargets[t].Lo ? TierTargets[t].Lo - rate : rate > TierTargets[t].Hi ? rate - TierTargets[t].Hi : 0;
                score += miss * Math.Sqrt(cnt[t] / (double)samples.Count);
                if (print)
                {
                    Line(("  " + Loc.En("combat_balance_threat.fights_party_wins_target", ("t", $"{(ThreatTier)t,-7}"), ("cnt", $"{cnt[t],5}"), ("rate", $"{rate * 100,5:0.0}"), ("lo", $"{TierTargets[t].Lo * 100:0}"), ("hi", $"{TierTargets[t].Hi * 100:0}"), ("T", (miss > 0 ? "   MISS" : "")))));
                }
            }
            return score;
        }

        static SimConfig LevelConfig(Random r, int lv, bool player)
        {
            var c = new SimConfig
            {
                Race = r.Next(3),
                Weapon = 1 + r.Next(CombatSimEngine.Weapons.Length - 1),
                WeaponMat = Math.Min(4, r.Next(1 + lv / 2 + 1)),
                Armor = Math.Min(4, r.Next(2 + lv / 2)),
                Reaction = player ? 1 : 0,
                WeaponSkill = Math.Min(6, 1 + lv / 2), DefenseSkill = Math.Min(6, 1 + lv / 2),
                Str = 3 + r.Next(5), Dex = 3 + r.Next(5), Agi = 3 + r.Next(5), End = 3 + r.Next(5), Focus = 3 + r.Next(5),
            };
            for (int k = 0; k < lv / 2; k++)
                switch (r.Next(5)) { case 0: c.Str++; break; case 1: c.Dex++; break; case 2: c.Agi++; break; case 3: c.End++; break; default: c.Focus++; break; }
            return c;
        }

        static double CfgGear(SimConfig c)
        {
            double w = c.Weapon == 0 ? 0 : Threat.WeaponMax * (0.35 + 0.65 * Math.Min(1.0, CombatSimEngine.Materials[c.WeaponMat].Toughness / 16.0));
            double cover = c.Armor switch { 0 => 0, 1 => 60 * 3, 2 => 110 * 8, 3 => 110 * 10, _ => 110 * 16 };
            return w + Threat.ArmorMax * Math.Min(1.0, cover / 1800.0);
        }
    }
}
