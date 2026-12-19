using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Lightrealm
{
    public static class StressCommon
    {
        static readonly Dictionary<Type, FieldInfo[]> _listFields = new();
        static readonly Dictionary<int, string> _seen = new();          // id -> "Type Name" as last seen in the ledger
        static readonly Dictionary<string, int> _danglingFirstSeen = new();
        public static readonly List<string> LedgerReports = new();

        static FieldInfo[] ListFields(Type t)
        {
            if (_listFields.TryGetValue(t, out var f))
            {
                return f;
            }
            var list = new List<FieldInfo>();
            for (var tt = t; tt != null && tt != typeof(object); tt = tt.BaseType)
                foreach (var fi in tt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (fi.FieldType.GetField("_entityIds") != null)
                    {
                        list.Add(fi);
                    }
            return _listFields[t] = list.ToArray();
        }

        static IEnumerable<int> Ids(object entityList)
        {
            var f = entityList.GetType().GetField("_entityIds");
            return f?.GetValue(entityList) as IEnumerable<int> ?? Enumerable.Empty<int>();
        }

        static string Describe(Entity e)
        {
            string n; try { n = e.Name; } catch { n = "?"; }
            return e.GetType().Name + " '" + n + "'";
        }

        static bool InLedger(int id) => Game1.GameWorld.EntityLedger.ContainsKey(id) || Game1.TemporaryEntityLedger.ContainsKey(id);

        static readonly Dictionary<Type, FieldInfo[]> _allFields = new();

        public static Dictionary<int, List<string>> HoldersOf(ICollection<int> ids)
        {
            var res = ids.ToDictionary(i => i, i => new List<string>());
            var w = Game1.GameWorld;
            if (w == null || ids.Count == 0)
            {
                return res;
            }
            void Look(object owner, Func<string> desc)
            {
                var t = owner.GetType();
                if (!_allFields.TryGetValue(t, out var fields))
                {
                    var l = new List<FieldInfo>();
                    for (var tt = t; tt != null && tt != typeof(object); tt = tt.BaseType)
                        foreach (var fi in tt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                            if (typeof(Entity).IsAssignableFrom(fi.FieldType) || fi.FieldType.GetField("_entityIds") != null)
                            {
                                l.Add(fi);
                            }
                    _allFields[t] = fields = l.ToArray();
                }
                foreach (var fi in fields)
                {
                    object v; try { v = fi.GetValue(owner); } catch { continue; }
                    if (v == null)
                    {
                        continue;
                    }
                    string field = fi.Name.Replace("<", "").Replace(">k__BackingField", "");
                    if (v is Entity e)
                    {
                        if (!ReferenceEquals(e, owner) && res.TryGetValue(e.ID, out var hl))
                        {
                            hl.Add(desc() + "." + field);
                        }
                    }
                    else
                    {
                        foreach (int id in Ids(v))
                            if (res.TryGetValue(id, out var hl))
                            {
                                hl.Add(desc() + "." + field);
                            }
                    }
                }
            }
            Look(w, () => "World");
            foreach (var e in w.EntityLedger.Values.ToList())
                if (e != null)
                {
                    Look(e, () => Describe(e));
                }
            return res;
        }

        public static List<string> ScanLedger(string when)
        {
            var w = Game1.GameWorld;
            var found = new List<string>();
            if (w == null)
            {
                return found;
            }
            var groups = new Dictionary<string, (int count, string example)>();

            void ScanObject(object owner, string ownerDesc)
            {
                foreach (var fi in ListFields(owner.GetType()))
                {
                    object list;
                    try { list = fi.GetValue(owner); } catch { continue; }
                    if (list == null)
                    {
                        continue;
                    }
                    foreach (int id in Ids(list))
                    {
                        if (InLedger(id))
                        {
                            continue;
                        }
                        string prev = _seen.TryGetValue(id, out var p) ? p : "never seen";
                        string prevType = prev.Split(' ')[0];
                        string field = fi.Name.Replace("<", "").Replace(">k__BackingField", "");
                        string key = owner.GetType().Name + "." + field + " -> missing " + prevType;
                        groups.TryGetValue(key, out var g);
                        groups[key] = (g.count + 1, g.example ?? $"{ownerDesc} holds ID {id} (was {prev})");
                    }
                }
            }

            ScanObject(w, "World");
            foreach (var e in w.EntityLedger.Values.ToList())
            {
                if (e == null)
                {
                    continue;
                }
                ScanObject(e, Describe(e));
            }

            foreach (var kv in groups.OrderByDescending(k => k.Value.count))
            {
                string line = $"{kv.Key}: {kv.Value.count} (e.g. {kv.Value.example})";
                if (!_danglingFirstSeen.ContainsKey(kv.Key))
                {
                    _danglingFirstSeen[kv.Key] = kv.Value.count;
                    found.Add(line);
                    LedgerReports.Add($"[{when}] NEW {line}");
                }
            }

            // Note what was deleted since last time, by type (only the important kinds).
            var deletedByType = new Dictionary<string, List<string>>();
            var counts = new Dictionary<string, int>();
            foreach (var kv in _seen.ToList())
                if (!kv.Value.EndsWith("[deleted]") && !InLedger(kv.Key))
                {
                    string t = kv.Value.Split(' ')[0];
                    if (t is "Faction" or "District" or "Location" or "Civilization" or "Group" or "Party" or "Structure" or "Association" or "Division")
                    {
                        if (!deletedByType.TryGetValue(t, out var l))
                        {
                            deletedByType[t] = l = new List<string>();
                        }
                        if (l.Count < 5)
                        {
                            l.Add($"{kv.Key} {kv.Value}");
                        }
                    }
                    counts[t] = (counts.TryGetValue(t, out var c) ? c : 0) + 1;
                    _seen[kv.Key] = kv.Value + " [deleted]";
                }
            foreach (var kv in deletedByType)
                LedgerReports.Add($"[{when}] DELETED {counts[kv.Key]} {kv.Key}(s): {string.Join("; ", kv.Value)}");

            foreach (var kv in w.EntityLedger)
                if (!_seen.ContainsKey(kv.Key) || _seen[kv.Key].EndsWith("[deleted]"))
                {
                    if (kv.Value != null)
                    {
                        _seen[kv.Key] = kv.Value.GetType().Name + " " + SafeName(kv.Value);
                    }
                }
            return found;
        }

        static string SafeName(Entity e) { try { return e.Name ?? ""; } catch { return ""; } }

        // Logs unhandled exceptions (they end the process) with harness context
        public static void InstallCrashLogger(string logPath, Func<string> context)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try
                {
                    var ex = e.ExceptionObject as Exception;
                    File.AppendAllText(logPath, $"\nCRASH (unhandled, process ends): {ex?.GetType().Name}: {ex?.Message}\n{ex?.StackTrace}\nCONTEXT: {context()}\nLAST COMMAND: {Game1.LastRanCommand} | {string.Join(" | ", Game1.ReferredToNamesOfLastCommandEntities ?? new List<string>())}\nSTATE: {Game1.GameState}\n");
                    if (LedgerReports.Count > 0)
                    {
                        File.AppendAllText(logPath, "LEDGER REPORTS SO FAR:\n" + string.Join("\n", LedgerReports) + "\n");
                    }
                }
                catch { }
            };
        }

        static readonly string[] CalamityActs = { "killassorted", "kidnapassorted", "razebuilding", "corrupt", "takeover", "genericattack", "killtarget", "kidnaptarget", "harvest" };
        static readonly string[] GroupActs = { "takeover", "genericattack", "killassorted", "kidnapassorted", "killtarget", "kidnaptarget", "incite", "recruitment", "razebuilding", "artifacttheft", "free" };
        static readonly string[] PersonActs = { "killtarget", "kidnaptarget", "incite", "recruitment", "corrupt", "diplomance", "theft", "embezzlement", "free", "razebuilding" };

        public static string FuzzWorldAction(Random r)
        {
            var w = Game1.GameWorld;
            var locs = w.AllLocations.Where(l => l.Districts.Count > 0 && l.Region != null).ToList();
            if (locs.Count == 0)
            {
                return "no locations";
            }
            var loc = locs[r.Next(locs.Count)];
            var d = loc.Districts[r.Next(loc.Districts.Count)];
            int kind = r.Next(3);
            Entity init; string act;
            var player = w.GamePlayerAssociation;
            if (kind == 0)
            {
                var cals = w.Calamity.Where(c => c != null && c.IsAlive).ToList();
                if (cals.Count == 0)
                {
                    return "no calamity";
                }
                init = cals[r.Next(cals.Count)]; act = CalamityActs[r.Next(CalamityActs.Length)];
            }
            else if (kind == 1)
            {
                var gs = w.Groups.Where(g => g.Architects.Count > 0 && (player == null || !player.Parties.Contains(g))).ToList();
                if (gs.Count == 0)
                {
                    return "no groups";
                }
                init = gs[r.Next(gs.Count)]; act = GroupActs[r.Next(GroupActs.Length)];
            }
            else
            {
                var ps = w.AllHistoricalArchitects.Where(a => a.IsAlive && !a.Bound && a.Location != null && !a.IsCalamity && (player == null || !player.Associates.Contains(a))).ToList();
                if (ps.Count == 0)
                {
                    return "no people";
                }
                init = ps[r.Next(ps.Count)]; act = PersonActs[r.Next(PersonActs.Length)];
            }

            var ents = new EntityList<Entity> { loc, d };
            if (act is "killtarget" or "kidnaptarget" or "corrupt" or "diplomance")
            {
                var ts = d.DistrictArchitects.Where(t => t.IsAlive && t != init).ToList();
                if (ts.Count == 0)
                {
                    return $"{act}: nobody in {d.Name}";
                }
                ents.Add(ts[r.Next(ts.Count)]);
            }
            else if (act == "free")
            {
                var bound = w.AllHistoricalArchitects.Where(a => a.Bound && a.IsAlive && a.Location == loc).ToList();
                if (bound.Count == 0)
                {
                    return $"free: no captives in {loc.Name}";
                }
                ents.Add(bound[r.Next(bound.Count)]);
            }
            else if (act == "razebuilding")
            {
                var ss = loc.AllStructures.Where(s => s.Block?.District == d).ToList();
                if (ss.Count == 0)
                {
                    return $"raze: no structures in {d.Name}";
                }
                ents.RemoveAt(1); ents.Add(ss[r.Next(ss.Count)]);
            }
            else if (act == "artifacttheft")
            {
                var objs = loc.AllStructures.SelectMany(s => s.HistoricalObjects.Select(o => (s, o))).ToList();
                if (objs.Count == 0)
                {
                    return $"artifacttheft: no artifacts in {loc.Name}";
                }
                var (s, o) = objs[r.Next(objs.Count)];
                o.TemporaryStructureStorage = s; ents.Add(s); ents.Add(o);
            }
            int res = WorldActionInitiator.InitiateAction(w, act, init, ents, false);
            return $"{init.GetType().Name} {SafeName(init)} -> {act} at {loc.Name} ({loc.Type}) = {res}";
        }
    }
}
