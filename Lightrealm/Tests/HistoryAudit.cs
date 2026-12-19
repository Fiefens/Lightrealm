using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Lightrealm
{
    public static class HistoryAudit
    {
        public static readonly bool On = Environment.GetEnvironmentVariable("LIGHTREALM_UITEST") == "historyaudit";
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") is { Length: > 0 } p ? p : "historyaudit.txt";
        static World W => Game1.GameWorld;

        static readonly Dictionary<string, int> _deadSubject = new(), _boundSubject = new(), _deadOther = new();
        static readonly Dictionary<string, string> _example = new();
        static int _seen;
        static readonly List<string> _noCapEx = new();
        static int _phase, _frames;

        static void Bump(Dictionary<string, int> d, string k, string example)
        {
            d[k] = d.TryGetValue(k, out var v) ? v + 1 : 1;
            _example.TryAdd(k, example);
        }

        static readonly Regex DateRx = new(@"^\((\d{1,2})/(\d+)\) ", RegexOptions.Compiled);

        public static string Template(Event e)
        {
            string t = DateRx.Replace(e.EventData ?? "", "");
            foreach (var x in e.Entities.Where(x => x != null && !string.IsNullOrEmpty(x.Name)).OrderByDescending(x => x.Name.Length))
                t = t.Replace(x.Name, "<" + x.GetType().Name + ">");
            t = Regex.Replace(t, @"\d+", "#");
            return t.Length > 90 ? t.Substring(0, 90) : t;
        }

        static string Where()
        {
            foreach (var f in new System.Diagnostics.StackTrace(2, true).GetFrames())
            {
                string file = Path.GetFileName(f.GetFileName() ?? "");
                if (file == "" || file == "Event.cs" || file == "HistoryAudit.cs")
                {
                    continue;
                }
                return $"[{file}:{f.GetFileLineNumber()}]";
            }
            return "[?]";
        }

        public static void Saw(Event e)
        {
            if (!On || W == null || e.Entities == null)
            {
                return;
            }
            _seen++;
            string body = DateRx.Replace(e.EventData ?? "", "");
            foreach (var x in e.Entities)
            {
                if (x is not Architect a || string.IsNullOrEmpty(a.Name))
                {
                    continue;
                }
                bool subject = body.StartsWith(a.Name) || body.StartsWith("The " + a.Name);
                bool deadBefore = !a.IsAlive && a.DeathCycle < W.Cycle - 24192000;   // more than a month after (aftermath lines are fine)
                if (deadBefore)
                {
                    Bump(subject ? _deadSubject : _deadOther, Where() + " " + Template(e), e.EventData);
                }
                else if (a.IsAlive && a.Bound && subject)
                {
                    Bump(_boundSubject, Where() + " " + Template(e), e.EventData);
                }
            }
        }

        public static void Tick(Game1 game)
        {
            _frames++;
            if (_phase == 0)
            {
                if (Game1.GameState != "mainscreen")
                {
                    return;
                }
                try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out var age) ? age : 100;
                Game1.CurrentlySelectedWorldSize = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_SIZE"), out var size) ? size : Game1.CurrentlySelectedWorldSize;   // 2 = small
                Game1.NumberOfCivilizations = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_CIVS"), out var civs) ? civs : Game1.NumberOfCivilizations;
                if (Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") is { Length: > 0 } seed)
                {
                    Game1.SeedPrompt = seed;
                }
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                _phase = 1;
                return;
            }
            if (_phase == 1 && Game1.GameState == "choosegamemode" && W != null)
            {
                _phase = 2;
                try { File.WriteAllText(LogPath, Report()); }
                catch (Exception ex) { File.WriteAllText(LogPath, "report threw " + ex); }
                game.Exit();
            }
        }

        static void Top(StringBuilder sb, string title, Dictionary<string, int> d, int n = 40)
        {
            sb.AppendLine($"== {title}: {d.Values.Sum()} lines, {d.Count} kinds");
            foreach (var kv in d.OrderByDescending(k => k.Value).Take(n))
                sb.AppendLine($"  {kv.Value,5}  {kv.Key}\n         e.g. {_example.GetValueOrDefault(kv.Key)}");
            sb.AppendLine();
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            var ev = W.HistoricalEvents;
            sb.AppendLine($"History audit: seed {Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED")}, age {Game1.CurrentlySelectedWorldAge}, {ev.Count} events ({_seen} made in total)");
            sb.AppendLine();

            // dates
            var badDate = new Dictionary<string, int>();
            foreach (var e in ev)
            {
                var m = DateRx.Match(e.EventData ?? "");
                if (!m.Success || int.Parse(m.Groups[1].Value) < 1 || int.Parse(m.Groups[1].Value) > 12)
                {
                    Bump(badDate, Template(e).Substring(0, Math.Min(50, Template(e).Length)), e.EventData);
                }
            }
            Top(sb, "lines without a (month/year) date", badDate, 20);

            // spire lords: who rules each spire and would they fight an intruder
            foreach (var l in W.AllLocations.Where(l => l?.Type == "spire"))
            {
                string who = l.Government is Architect g ? $"{g.Name} ({g.Race?.Name} {g.Profession}, alive {g.IsAlive}, home {(g.HomeLocation == l ? "here" : g.HomeLocation?.Name)}, at {(g.Location == l ? "here" : g.Location?.Name)}, tags [{string.Join(",", g.OppositionTags)}])" : l.Government?.GetType().Name ?? "none";
                sb.AppendLine($"spire {l.Name}: {who}");
            }
            if (Environment.GetEnvironmentVariable("LIGHTREALM_FIND") is { Length: > 0 } find)
            {
                foreach (var a in W.EntityLedger.Values.OfType<Architect>().Where(a => a.Name != null && a.Name.Contains(find)))
                {
                    sb.AppendLine($"found {a.Name}: {a.Race?.Name} {a.Profession} lv{a.Level} alive {a.IsAlive} home {a.HomeLocation?.Name}({a.HomeLocation?.Type}) at {a.Location?.Name}({a.Location?.Type}) group {a.Group?.Name} tags [{string.Join(",", a.OppositionTags)}] calamity {a.IsCalamity}");
                }
            }
            sb.AppendLine();

            // duplicates: the same line twice in the same month
            var dup = ev.GroupBy(e => e.EventData).Where(g => g.Count() > 1).ToList();
            var dupKinds = new Dictionary<string, int>();
            foreach (var g in dup) Bump(dupKinds, Template(g.First()), $"x{g.Count()} {g.Key}");
            sb.AppendLine($"== duplicate lines: {dup.Count} lines repeated, {dup.Sum(g => g.Count() - 1)} extra copies, worst x{(dup.Count > 0 ? dup.Max(g => g.Count()) : 0)}");
            foreach (var kv in dupKinds.OrderByDescending(k => k.Value).Take(15))
                sb.AppendLine($"  {kv.Value,5}  {kv.Key}\n         e.g. {_example.GetValueOrDefault(kv.Key)}");
            sb.AppendLine();

            Top(sb, Loc.En("history_audit.dead_people_doing_things_subject_of"), _deadSubject);
            Top(sb, Loc.En("history_audit.captives_doing_things_subject_of_the"), _boundSubject);
            Top(sb, Loc.En("history_audit.dead_people_named_in_a_line"), _deadOther, 25);

            // people
            var all = W.EntityLedger.Values.OfType<Architect>().Where(a => !a.IsCalamity).ToList();
            var oldAgeLines = ev.Select(e => (e, m: Regex.Match(e.EventData ?? "", @"died of old age at (\d+)"))).Where(x => x.m.Success).ToList();
            var oldAge = oldAgeLines.Select(x => int.Parse(x.m.Groups[1].Value)).OrderBy(x => x).ToList();
            sb.AppendLine($"== old-age deaths: {oldAge.Count}" + (oldAge.Count > 0 ? $", ages {oldAge.First()}-{oldAge.Last()}, median {oldAge[oldAge.Count / 2]}" : ""));
            foreach (var g in oldAgeLines.GroupBy(x => x.e.Entities.OfType<Architect>().FirstOrDefault()?.Race?.Name ?? "?"))
            {
                var ages = g.Select(x => int.Parse(x.m.Groups[1].Value)).OrderBy(x => x).ToList();
                sb.AppendLine($"  {g.Key}: {ages.Count}, {ages.First()}-{ages.Last()}, median {ages[ages.Count / 2]}");
            }
            sb.AppendLine();

            var births = ev.Where(e => e.EventData.Contains(" had ") && e.EventData.Contains(" child")).ToList();
            var marriages = ev.Where(e => e.EventData.Contains(" got married")).ToList();
            sb.AppendLine($"== marriages {marriages.Count}, birth lines {births.Count}");
            var gaps = new List<int>();
            foreach (var b in births)
            {
                var parents = b.Entities.OfType<Architect>().Take(2).ToList();
                var wed = marriages.Where(m => m.Cycle <= b.Cycle && parents.All(p => m.Entities.Contains(p))).OrderBy(m => m.Cycle).FirstOrDefault();
                if (wed != null)
                {
                    gaps.Add((int)((b.Cycle - wed.Cycle) / 24192000));
                }
            }
            gaps.Sort();
            if (gaps.Count > 0)
            {
                sb.AppendLine($"  months from wedding to a birth: min {gaps.First()}, median {gaps[gaps.Count / 2]}, max {gaps.Last()}; births without a wedding on record {births.Count - gaps.Count}");
            }
            var sizes = births.Select(b => Regex.Match(b.EventData, @" had (\d+) child")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).OrderBy(x => x).ToList();
            if (sizes.Count > 0)
            {
                sb.AppendLine($"  children per birth line: median {sizes[sizes.Count / 2]}, max {sizes.Last()}, over 5: {sizes.Count(s => s > 5)}");
            }
            var kids = all.Where(a => a.Mother != null || a.Father != null).ToList();
            var bornIn = kids.Select(k => (k, b: births.FirstOrDefault(b => b.Entities.Contains(k)))).Where(x => x.b != null).ToList();
            int ageWrong = bornIn.Count(x => Math.Abs(x.k.BirthdayCycle - x.b.Cycle) > 290304000 / 12);
            sb.AppendLine($"  named children {kids.Count}, birthday not at their birth line: {ageWrong}");
            var youngWed = marriages.SelectMany(m => m.Entities.OfType<Architect>().Take(2).Select(a => (a, m))).Where(x => (x.m.Cycle - x.a.BirthdayCycle) / 290304000 < 16).ToList();
            sb.AppendLine($"  married under 16: {youngWed.Count}" + (youngWed.Count > 0 ? "  e.g. " + youngWed[0].m.EventData : ""));
            sb.AppendLine();

            // captives and rescues
            var freeLines = ev.Where(e => e.Kind == "free" && (e.EventData.Contains(" free ") || e.EventData.Contains(" freed ") || e.EventData.Contains(" freeing "))).ToList();
            var perCaptive = new Dictionary<int, int>();
            int noCapture = 0;
            foreach (var f in freeLines)
            {
                foreach (var c in f.Entities.OfType<Architect>().Where(a => a.ID != f.ActorId).Take(1))
                {
                    perCaptive[c.ID] = perCaptive.GetValueOrDefault(c.ID) + 1;
                    bool captured = c.AssociatedEvents.Any(x => x.Cycle <= f.Cycle && x != f
                        && (x.EventData.Contains("captive") || x.EventData.Contains("kidnap") || x.EventData.Contains("captur") || x.EventData.Contains("imprison") || x.EventData.Contains((Loc.En("command_processor.took") + " "))));
                    if (!captured)
                    {
                        noCapture++;
                        if (noCapture <= 6)
                        {
                            _noCapEx.Add($"{f.EventData}  || their lines: " + string.Join(" | ", c.AssociatedEvents.Where(x => x.Cycle <= f.Cycle).Take(5).Select(x => x.EventData.Length > 110 ? x.EventData.Substring(0, 110) : x.EventData)));
                        }
                    }
                }
            }
            sb.AppendLine($"== rescue lines {freeLines.Count}; about people with no capture on record: {noCapture}; most attempts on one captive: {(perCaptive.Count > 0 ? perCaptive.Values.Max() : 0)}; captives with 5+ attempts: {perCaptive.Values.Count(v => v >= 5)}");
            foreach (var x in _noCapEx) sb.AppendLine(("  " + Loc.En("history_audit.no_capture") + " ") + x);
            var held = all.Where(a => a.IsAlive && a.Bound).ToList();
            sb.AppendLine($"  bound now: {held.Count}");
            sb.AppendLine();

            var carried = ev.Where(e => e.EventData.Contains(" carried the corpses of ")).SelectMany(e => e.Entities.OfType<Architect>().Skip(1)).GroupBy(a => a.ID).Select(g => g.Count()).ToList();
            sb.AppendLine($"== corpses carried to a tomb: {carried.Count} bodies, carried more than once: {carried.Count(c => c > 1)}, most times: {(carried.Count > 0 ? carried.Max() : 0)}");
            sb.AppendLine();

            int devised = ev.Count(e => e.EventData.Contains(" has devised a plan named "));
            var foiled = ev.Where(e => e.EventData.Contains((" " + Loc.En("world_subgroup_manager.was_foiled_due_to") + " "))).GroupBy(e => e.EventData.Substring(e.EventData.IndexOf((" " + Loc.En("world_subgroup_manager.was_foiled_due_to") + " ")) + 19)).OrderByDescending(g => g.Count()).ToList();
            sb.AppendLine($"== plans devised {devised}, foiled {foiled.Sum(g => g.Count())}, set out {ev.Count(e => e.EventData.Contains((Loc.En("world_subgroup_manager.for_the_execution_of") + " ")))}");
            foreach (var g in foiled.Take(8)) sb.AppendLine($"  {g.Count(),5}  {g.Key}");
            sb.AppendLine();

            // wars and battles
            var wars = W.EntityLedger.Values.OfType<War>().OrderBy(x => x.ID).ToList();
            sb.AppendLine($"== wars {wars.Count}: no battles {wars.Count(x => x.Battles == 0)}, no battles and no dead {wars.Count(x => x.Battles == 0 && x.Dead1 + x.Dead2 == 0)}, ended {wars.Count(x => x.Ended)}");
            var sameName = wars.GroupBy(x => x.Name).Where(g => g.Count() > 1).ToList();
            sb.AppendLine($"  repeated war names: {sameName.Count}" + (sameName.Count > 0 ? "  e.g. " + sameName[0].Key : ""));
            foreach (var x in wars.Take(8)) sb.AppendLine($"  {x.Name}: years {x.StartYear}-{(x.Ended ? x.EndYear.ToString() : "now")}, {x.Battles} battles, dead {x.Dead1}/{x.Dead2}, score {x.Score}");
            foreach (var kv in WarSim.Skipped.OrderByDescending(k => k.Value)) sb.AppendLine($"  months a battle roll found no fight: {kv.Value,5}  {kv.Key}");
            var sizes2 = ev.Select(e => Regex.Matches(e.EventData ?? "", @"\((\d+) \w+ soldiers")).Where(m => m.Count == 2)
                           .SelectMany(m => m.Cast<Match>().Select(x => int.Parse(x.Groups[1].Value))).OrderBy(x => x).ToList();
            if (sizes2.Count > 0)
            {
                sb.AppendLine($"  side sizes in {sizes2.Count / 2} battles: min {sizes2.First()}, median {sizes2[sizes2.Count / 2]}, max {sizes2.Last()}, under 4: {sizes2.Count(s => s < 4)}");
            }
            var battleDead = ev.Where(e => e.Kind == "battle" && e.EventData.Contains(" met ")).Select(e => Regex.Matches(e.EventData, @" lost |(\d+) more of ").Count).ToList();
            if (battleDead.Count > 0)
            {
                sb.AppendLine($"  battles with no losses at all: {battleDead.Count(c => c == 0)} of {battleDead.Count}");
            }
            sb.AppendLine();

            // the same person doing the same kind of thing again and again (garrisons, stolen things)
            var repeats = new Dictionary<string, int>();
            foreach (var e in ev)
            {
                var a = e.Entities.OfType<Architect>().FirstOrDefault(x => x?.Name != null && DateRx.Replace(e.EventData ?? "", "").StartsWith(x.Name));
                if (a == null)
                {
                    continue;
                }
                string k = a.Name + " | " + Template(e);
                repeats[k] = repeats.GetValueOrDefault(k) + 1;
            }
            sb.AppendLine(Loc.En("history_audit.same_person_same_kind_of_line"));
            foreach (var kv in repeats.Where(k => !k.Key.Contains(" began ") && !k.Key.Contains(" had ")).OrderByDescending(k => k.Value).Take(12)) sb.AppendLine($"  {kv.Value,5}  {kv.Key}");
            var tookArms = ev.Where(e => e.EventData.Contains(" took up arms in the garrison of ")).SelectMany(e => e.Entities.OfType<Architect>().Take(1)).GroupBy(a => a.ID).Select(g => g.Count()).ToList();
            sb.AppendLine($"  garrison postings {tookArms.Sum()}, people posted more than once {tookArms.Count(c => c > 1)}, most {(tookArms.Count > 0 ? tookArms.Max() : 0)}");
            var missing = ev.Where(e => e.EventData.Contains(" went missing. ")).SelectMany(e => e.Entities.OfType<Object>().Take(1)).GroupBy(o => o.ID).Select(g => g.Count()).ToList();
            sb.AppendLine($"  rival thefts {missing.Sum()}, taken back {ev.Count(e => e.EventData.Contains(" took back "))}, things stolen more than once {missing.Count(c => c > 1)}, most {(missing.Count > 0 ? missing.Max() : 0)}");
            var studyBurned = all.Count(a => a.IsAlive && a.IsStudying && a.StudyBuilding is Structure s && s.Burned);
            var burnedLibs = W.AllLocations.Where(l => l?.Library != null).Select(l => l.Library).Distinct().ToList();
            sb.AppendLine($"  studying at a burned library now: {studyBurned}; libraries {burnedLibs.Count}, burned {burnedLibs.Count(s => s.Burned)}; repairs {ev.Count(e => e.Kind == "repair")}");
            var burnedAll = W.AllLocations.Where(l => l != null).SelectMany(l => l.AllStructures).Where(s => s != null).ToList();
            sb.AppendLine($"  structures burned now {burnedAll.Count(s => s.Burned)} of {burnedAll.Count}");
            sb.AppendLine();

            sb.AppendLine(Loc.En("history_audit.action_tally"));
            foreach (var kv in WorldActionInitiator.Tally.OrderBy(k => k.Key)) sb.AppendLine($"  {kv.Value,6}  {kv.Key}");
            return sb.ToString();
        }
    }
}
