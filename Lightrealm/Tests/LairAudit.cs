using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Lightrealm
{
    public static class LairAudit
    {
        static readonly string[] Lairs = { "keep", "tower", "fortress", "monument", "stronghold", "spire" };

        public static void Write(World w, string path)
        {
            var sb = new StringBuilder();
            int year = (int)Math.Round(w.Cycle / 290304000);
            sb.AppendLine($"world age {year}, locations {w.AllLocations.Count}, historical people {w.AllHistoricalArchitects.Count}");

            // the lairs now
            sb.AppendLine("\n== lairs now ==");
            foreach (var t in Lairs)
            {
                var ls = w.AllLocations.Where(l => l != null && l.Type == t).ToList();
                if (ls.Count == 0)
                {
                    continue;
                }
                int ruled = ls.Count(l => l.Government is Architect g && g.IsAlive);
                int calRuled = ls.Count(l => l.Government is Architect g && g.IsAlive && g.IsCalamity);
                int govDead = ls.Count(l => l.Government is Architect g && !g.IsAlive);
                int govNone = ls.Count(l => l.Government == null);
                int govOther = ls.Count(l => l.Government != null && !(l.Government is Architect));
                int Alive(Location l) => l.Districts.Sum(d => d.DistrictArchitects.Count(a => a != null && a.IsAlive) + d.UnplacedPopulation);
                int empty = ls.Count(l => Alive(l) == 0);
                sb.AppendLine($"{t,-10} {ls.Count,4}: ruler alive {ruled} (calamity {calRuled}), ruler dead {govDead}, no ruler {govNone}, ruled by a group/other {govOther}; " +
                              $"empty {empty}, people avg {ls.Average(Alive):0.0}, median {Median(ls.Select(Alive))}");
            }

            // rulers of empty lairs: where are they?
            sb.AppendLine("\n== lairs with a living ruler but nobody home: where the ruler is ==");
            var whereAbouts = new Dictionary<string, int>();
            foreach (var l in w.AllLocations.Where(l => l != null && Lairs.Contains(l.Type) && l.Government is Architect g && g.IsAlive))
            {
                var g = (Architect)l.Government;
                int home = l.Districts.Sum(d => d.DistrictArchitects.Count(a => a != null && a.IsAlive) + d.UnplacedPopulation);
                if (home > 0)
                {
                    continue;
                }
                string why = g.Bound ? "bound (a captive)" : g.Location == null ? "no location" : g.Location == l ? "listed here but not in a district list"
                    : g.Unit != null ? "travelling in a unit" : g.Division != null ? "in a division" : g.NextMigrationLocation != null ? "migrating to " + g.NextMigrationLocation.Type
                    : "living at a " + g.Location.Type + (g.HomeLocation == l ? " (home still this lair)" : g.HomeLocation != null ? $" (home a {g.HomeLocation.Type})" : "");
                whereAbouts[why] = whereAbouts.TryGetValue(why, out int c0) ? c0 + 1 : 1;
            }
            foreach (var kv in whereAbouts.OrderByDescending(k => k.Value)) sb.AppendLine($"{kv.Value,5}  {kv.Key}");
            // rulers who hold more than one lair
            var multi = w.AllLocations.Where(l => l != null && Lairs.Contains(l.Type) && l.Government is Architect).GroupBy(l => l.Government).Where(gr => gr.Count() > 1).ToList();
            sb.AppendLine($"rulers holding more than one lair: {multi.Count} (lairs involved {multi.Sum(gr => gr.Count())})");
            // lairs with no ruler: does history say how they lost it?
            var lost = w.AllLocations.Where(l => l != null && Lairs.Contains(l.Type) && l.Government == null).ToList();
            var lostHow = new Dictionary<string, int>();
            foreach (var l in lost)
            {
                var ev = w.HistoricalEvents.LastOrDefault(e => e?.EventData != null && e.EventData.Contains(l.Name) && (e.EventData.Contains("lost their government") || e.EventData.Contains(Loc.En("chronicle_view.took_control")) || e.EventData.Contains("driven out") || e.EventData.Contains("captive") || e.EventData.Contains("kidnap") || e.EventData.Contains("abduct")));
                string k = ev == null ? "(no event)" : Regex.Replace(ev.EventData, @"^\(\d+/\d+\) ", "");
                k = Norm(k);
                lostHow[k] = lostHow.TryGetValue(k, out int c1) ? c1 + 1 : 1;
            }
            sb.AppendLine($"lairs with no ruler ({lost.Count}), last relevant event:");
            foreach (var kv in lostHow.OrderByDescending(k => k.Value).Take(12)) sb.AppendLine($"{kv.Value,5}  {kv.Key}");

            // how the calamity's people died
            var calDead = w.AllHistoricalArchitects.Where(a => a != null && !a.IsAlive && (a.IsCalamity || (a.HomeLocation != null && Lairs.Contains(a.HomeLocation.Type)))).ToList();
            sb.AppendLine($"\n== calamity people / lair residents who died: {calDead.Count} (alive: {w.AllHistoricalArchitects.Count(a => a != null && a.IsAlive && a.IsCalamity)} calamity) ==");
            foreach (var g in calDead.GroupBy(a => Norm(a.DeathCause)).OrderByDescending(g => g.Count()).Take(30))
                sb.AppendLine($"{g.Count(),5}  {g.Key}   (e.g. {g.First().Name}, {g.First().Profession}, home {g.First().HomeLocation?.Type})");

            // rulers specifically
            var rulersDead = w.AllLocations.Where(l => l != null && Lairs.Contains(l.Type) && l.Government is Architect g && !g.IsAlive).Select(l => (Architect)l.Government).ToList();
            sb.AppendLine($"\n== dead lair rulers still listed as ruler: {rulersDead.Count} ==");
            foreach (var g in rulersDead.GroupBy(a => Norm(a.DeathCause)).OrderByDescending(g => g.Count()).Take(15))
                sb.AppendLine($"{g.Count(),5}  {g.Key}");

            // what history says at the lairs
            var lairNames = new HashSet<string>(w.AllLocations.Where(l => l != null && Lairs.Contains(l.Type)).Select(l => l.Name));
            var kinds = new Dictionary<string, int>();
            var words = new Dictionary<string, int>();
            string[] keys = { "council", "mercenar", "hunt", "slain", Loc.En("world_action_initiator.killed"), "defeated", "razed", "raid", "died", "starv", "old age", "assassin", Loc.En("world_action_initiator.captured"), "fled", "abandon", "recruit", Loc.En("world.joined"), "replace", "took over", "claimed", "siege", "adventur", "bounty" };
            int lairEvents = 0;
            foreach (var e in w.HistoricalEvents)
            {
                if (e?.EventData == null)
                {
                    continue;
                }
                bool about = e.Entities != null && e.Entities.Any(x => x is Location l && Lairs.Contains(l.Type)) || lairNames.Any(n => e.EventData.Contains(n));
                if (!about)
                {
                    continue;
                }
                lairEvents++;
                string k = e.Kind ?? "(untyped)";
                kinds[k] = kinds.TryGetValue(k, out int c) ? c + 1 : 1;
                foreach (var key in keys)
                {
                    if (e.EventData.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        words[key] = words.TryGetValue(key, out int c2) ? c2 + 1 : 1;
                    }
                }
            }
            sb.AppendLine($"\n== history events about lairs: {lairEvents} ==");
            foreach (var kv in kinds.OrderByDescending(k => k.Value)) sb.AppendLine($"{kv.Value,6}  kind {kv.Key}");
            foreach (var kv in words.OrderByDescending(k => k.Value)) sb.AppendLine($"{kv.Value,6}  mentions '{kv.Key}'");
            sb.AppendLine("\nsample lair events (last 40):");
            foreach (var e in w.HistoricalEvents.Where(e => e?.EventData != null && (e.Entities != null && e.Entities.Any(x => x is Location l && Lairs.Contains(l.Type)) || lairNames.Any(n => e.EventData.Contains(n)))).TakeLast(40))
                sb.AppendLine("  " + e.EventData);

            // standards (division banners)
            var carriers = w.AllHistoricalArchitects.Where(a => a != null).Select(a => (a, n: a.Inventory.Count(o => o?.Type == "banner" && o.Name != null && o.Name.StartsWith(Loc.En("division.standard_of"))))).Where(x => x.n > 0).OrderByDescending(x => x.n).ToList();
            sb.AppendLine($"\n== standards: {carriers.Sum(x => x.n)} carried by {carriers.Count} people; most by one person {(carriers.Count > 0 ? carriers[0].n : 0)} ==");
            foreach (var (a, n) in carriers.Take(5)) sb.AppendLine($"  {n} x  {a.Name} ({a.Profession}, alive {a.IsAlive})  value each {a.Inventory.First(o => o.Type == "banner").Value()}");

            File.WriteAllText(path, sb.ToString());
        }

        static string Norm(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
            {
                return "(no cause recorded)";
            }
            s = Regex.Replace(s, @"\b[A-Z][a-z]+(?:\s+[A-Z][a-z']+)*", "X");   // names out
            s = Regex.Replace(s, @"\d+", "N");
            return s.Length > 90 ? s.Substring(0, 90) : s;
        }

        static double Median(IEnumerable<int> xs) { var l = xs.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : l[l.Count / 2]; }
    }
}
