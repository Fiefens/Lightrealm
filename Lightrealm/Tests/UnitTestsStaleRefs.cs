using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static IEnumerable<(string field, int id)> DanglingSetIds(Entity e)
        {
            if (e == null)
            {
                yield break;
            }
            for (var t = e.GetType(); t != null && t != typeof(object); t = t.BaseType)
                foreach (var fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!fi.FieldType.IsGenericType || fi.FieldType.GetGenericTypeDefinition() != typeof(EntityHashSet<>))
                    {
                        continue;
                    }
                    var set = fi.GetValue(e);
                    if (set == null)
                    {
                        continue;
                    }
                    var ids = (HashSet<int>)fi.FieldType.GetField("_entityIds").GetValue(set);
                    foreach (var id in ids)
                        if (!W.EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id) && !(id < 0 && Entity.Transients.ContainsKey(id)))
                        {
                            yield return (fi.Name, id);
                        }
                }
        }

        static Architect StaleNpc(District d)
        {
            var b = d.DistrictMap[24];
            var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), d.Location, d, b, "", 1, false);
            if (!b.Architects.Contains(npc))
            {
                b.Architects.Add(npc);
            }
            if (!Game1.LoadedArchitects.Contains(npc))
            {
                Game1.LoadedArchitects.Add(npc);
            }
            return npc;
        }

        static void StaleRefTests()
        {
            Test("stale: a deleted entity in an EntityHashSet is stepped over (enumeration, Where, ToEntityList, Any)", () =>
            {
                var a = StaleNpc(Me.District);
                var b = StaleNpc(Me.District);
                var set = new EntityHashSet<Architect>();
                set.Add(a); set.Add(b);
                a.Delete();
                try
                {
                    Expect(set.Count(x => x != null) == 1, "enumeration didn't skip the deleted one");
                    Expect(set.Any(x => x == b) && !set.Any(x => x == null), "Any saw a null or missed the live one");
                    Expect(set.Where(x => true).Count == 1, "Where kept the deleted id");
                    Expect(set.ToEntityList().Count() == 1, "ToEntityList kept the deleted id");
                    Expect(set.RemoveMissing() == 1 && set.Count == 1, "RemoveMissing didn't drop exactly the deleted id");
                }
                finally
                {
                    foreach (var x in new[] { a, b }) { x.Block?.Architects.Remove(x); Game1.LoadedArchitects.Remove(x); }
                    if (W.EntityLedger.ContainsKey(b.ID))
                    {
                        b.Delete();
                    }
                }
            });

            Test("stale: someone who yielded to you is deleted with their district; the next tick doesn't crash (crash 4)", () =>
            {
                var here = Me.District; var loc = Me.Location; var (b0, r0) = (Me.Block, Me.Room);
                Need(here != null && here.IsLoaded, "player's district not loaded");
                var npc = StaleNpc(here);
                // they yielded on an earlier visit
                npc.ImportantThisLoad = false;
                Me.ArchitectsWhoSurrenderedToMe.Add(npc); npc.ArchitectsWhoISurrenderedTo.Add(Me);
                Me.ArchitectsIWillTellTruthTo.Add(npc);
                int id = npc.ID;
                try
                {
                    // the party leaves (as for the travel map): off the district's lists, then the unload
                    (r0 != null ? r0.Architects : b0.Architects).Remove(Me);
                    here.Unload();
                    Expect(!W.EntityLedger.ContainsKey(id), "the insignificant npc wasn't deleted (test assumption)");
                    Expect(!Me.ArchitectsWhoSurrenderedToMe._entityIds.Contains(id) && !Me.ArchitectsIWillTellTruthTo._entityIds.Contains(id), "the deleted npc is still in the party's sets");
                    here.Load();
                    Me.Location = loc; Me.District = here; Me.Block = b0; Me.Room = r0;
                    (r0 != null ? r0.Architects : b0.Architects).Add(Me);
                    Me.UpdateSelfActionsAndSuch();   // the crash site (companion "captive" check)
                }
                finally
                {
                    Me.ArchitectsWhoSurrenderedToMe._entityIds.Remove(id); Me.ArchitectsIWillTellTruthTo._entityIds.Remove(id);
                    if (!here.IsLoaded)
                    {
                        here.Load();
                    }
                    Game1.LastLoadedDistrict = here;
                    Me.Location = loc; Me.District = here; Me.Block = b0; Me.Room = r0;
                    var list = r0 != null ? r0.Architects : b0.Architects;
                    if (!list.Contains(Me))
                    {
                        list.Add(Me);
                    }
                }
            });

            Test("stale: even without the scrub, the companion check survives a dangling surrender id", () =>
            {
                var npc = StaleNpc(Me.District);
                Me.ArchitectsWhoSurrenderedToMe.Add(npc);
                int id = npc.ID;
                npc.Block.Architects.Remove(npc); Game1.LoadedArchitects.Remove(npc);
                npc.Delete();
                try { Me.UpdateSelfActionsAndSuch(); }
                finally { Me.ArchitectsWhoSurrenderedToMe._entityIds.Remove(id); }
            });

            Test("stale: stress - many load/unload rounds, survivors tangled with the deleted, no dangling set ids", () =>
            {
                var here = Me.District; var loc = Me.Location; var (b0, r0) = (Me.Block, Me.Room);
                Need(here != null && here.IsLoaded, "player's district not loaded");
                int rounds = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_STALE_ROUNDS"), out var n) ? n : 6;
                var places = W.AllLocations.Where(l => l.Districts.Count > 0).GroupBy(l => l.Type).SelectMany(g => g.Take(2)).Select(l => l.Districts[_r.Next(l.Districts.Count)]).Take(24).ToList();
                var party = W.GamePlayerAssociation.ActiveParty.Architects.ToList();
                var bad = new List<string>();
                int tangled = 0, deleted = 0;
                (r0 != null ? r0.Architects : b0.Architects).Remove(Me);
                here.Unload();
                try
                {
                    for (int round = 0; round < rounds; round++)
                        foreach (var d in places)
                        {
                            d.Load();
                            var loaded = Game1.LoadedArchitects.Where(a => a != null && !party.Contains(a)).ToList();
                            var keep = loaded.Where(a => a.Significant).ToList();
                            // tie the party and the significant ones to everyone here, every way the sets allow
                            foreach (var a in loaded)
                            {
                                var p = party[_r.Next(party.Count)];
                                p.ArchitectsWhoSurrenderedToMe.Add(a); a.ArchitectsWhoISurrenderedTo.Add(p);
                                p.ArchitectsWhoIAttemptedToSurrenderTo.Add(a); p.ArchitectsIWillTellTruthTo.Add(a);
                                p.ShieldTokens.Add(a);
                                if (keep.Count > 0)
                                {
                                    var k = keep[_r.Next(keep.Count)];
                                    k.ArchitectsWhoSurrenderedToMe.Add(a);
                                    k.ArchitectsIWillTellTruthTo.Add(a);
                                }
                                tangled++;
                            }
                            var ids = loaded.Select(a => a.ID).ToList();
                            d.Unload();
                            deleted += ids.Count(id => !W.EntityLedger.ContainsKey(id));
                            foreach (var s in party.Concat(keep))
                                foreach (var (f, id) in DanglingSetIds(s))
                                    bad.Add($"{s.Name}.{f} -> {id} (after {d.Location.Type} {d.Location.Name})");
                            // the loops that used to throw
                            foreach (var p in party) { _ = p.ArchitectsWhoSurrenderedToMe.Any(e => e.IsAlive); _ = p.ShieldTokens.Where(e => true); }
                            if (bad.Count > 20)
                            {
                                break;
                            }
                        }
                    Record("stale: stress (info)", "INFO", $"{rounds} rounds over {places.Count} districts, {tangled} ties, {deleted} of them deleted with their district, EntityList skips {EntityList<Architect>.DanglingSkipped}");
                    Expect(bad.Count == 0, $"{bad.Count} dangling: " + string.Join("; ", bad.Take(10)));
                    // the rest of the world (never loaded together with the deleted) - information only
                    int world = W.EntityLedger.Values.OfType<Architect>().Sum(a => DanglingSetIds(a).Count());
                    Record("stale: world-wide dangling set ids (info)", "INFO", world.ToString());
                }
                finally
                {
                    foreach (var p in party)
                    {
                        p.ArchitectsWhoSurrenderedToMe.Clear(); p.ArchitectsWhoIAttemptedToSurrenderTo.Clear(); p.ArchitectsIWillTellTruthTo.Clear(); p.ShieldTokens.Clear();
                    }
                    foreach (var d in places) if (d.IsLoaded) d.Unload();
                    here.Load(); Game1.LastLoadedDistrict = here;
                    Me.Location = loc; Me.District = here; Me.Block = b0; Me.Room = r0;
                    var list = r0 != null ? r0.Architects : b0.Architects;
                    if (!list.Contains(Me))
                    {
                        list.Add(Me);
                    }
                }
            });

            Test("stale: a save/load right after a tangled unload keeps no dangling ids", () =>
            {
                var here = Me.District; var loc = Me.Location; var (b0, r0) = (Me.Block, Me.Room);
                Need(here != null && here.IsLoaded, "player's district not loaded");
                var other = W.AllLocations.Where(l => l != loc && l.Districts.Count > 0 && l.Type == "keep").Select(l => l.Districts[0]).FirstOrDefault()
                            ?? W.AllLocations.Where(l => l != loc && l.Districts.Count > 0).Select(l => l.Districts[0]).First();
                (r0 != null ? r0.Architects : b0.Architects).Remove(Me);
                here.Unload();
                try
                {
                    other.Load();
                    foreach (var a in Game1.LoadedArchitects.Where(a => a != Me).ToList()) { Me.ArchitectsWhoSurrenderedToMe.Add(a); a.ArchitectsWhoISurrenderedTo.Add(Me); }
                    other.Unload();
                    other.Load();   // arriving at the keep again (crash 4 was on arrival)
                    var dangling = DanglingSetIds(Me).ToList();
                    Expect(dangling.Count == 0, $"{dangling.Count} dangling after the return: " + string.Join(", ", dangling.Take(5)));
                    _ = Me.ArchitectsWhoSurrenderedToMe.Any(e => e.IsAlive && !e.Bound);
                    other.Unload();
                }
                finally
                {
                    Me.ArchitectsWhoSurrenderedToMe.Clear();
                    if (other.IsLoaded)
                    {
                        other.Unload();
                    }
                    here.Load(); Game1.LastLoadedDistrict = here;
                    Me.Location = loc; Me.District = here; Me.Block = b0; Me.Room = r0;
                    var list = r0 != null ? r0.Architects : b0.Architects;
                    if (!list.Contains(Me))
                    {
                        list.Add(Me);
                    }
                }
            });

            Test("levelup: killing a higher-level foe beside you levels you up", () =>
            {
                var foe = StaleNpc(Me.District);
                if (Me.Room != null)
                {
                    foe.Block.Architects.Remove(foe);
                    Me.Room.Architects.Add(foe);
                    foe.Room = Me.Room;
                }
                else if (foe.Block != Me.Block)
                {
                    foe.Block.Architects.Remove(foe);
                    Me.Block.Architects.Add(foe);
                    foe.Block = Me.Block;
                }
                foe.Level = Me.Level + 2;
                int lv = Me.Level, souls = Me.SpendableLevels; string tag = Me.CombatTag; Me.CombatTag = "";
                try
                {
                    foe.Energy = -50;
                    foe.UpdateSelfActionsAndSuch();
                    Expect(!foe.IsAlive, "the foe didn't die");
                    Expect(Me.Level == lv + 1 && Me.SpendableLevels == souls + 1, $"level {lv} -> {Me.Level}, souls {souls} -> {Me.SpendableLevels}");
                }
                finally
                {
                    Me.Level = lv; Me.SpendableLevels = souls; Me.CombatTag = tag;
                    foe.Room?.Architects.Remove(foe); foe.Block?.Architects.Remove(foe); Game1.LoadedArchitects.Remove(foe);
                }
            });

            Test("rng: a saved generator carries on with the same numbers, without a draw history", () =>
            {
                var a = new SerializableRandom(424242);
                for (int i = 0; i < 5000; i++) { a.Next(); a.Next(7); a.Next(-3, 90); a.NextDouble(); a.NextLong(0, 1L << 40); }
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(a);
                Expect(a.OperationHistory.Count == 0, $"the draw history still grows ({a.OperationHistory.Count} entries)");
                Expect(json.Length < 2000, $"GameRandom.json is {json.Length} chars");
                var b = Newtonsoft.Json.JsonConvert.DeserializeObject<SerializableRandom>(json);
                b.Initialize();
                Expect(b.UsageCount == a.UsageCount, "the usage count didn't carry over");
                for (int i = 0; i < 200; i++)
                    Expect(a.Next(1000) == b.Next(1000) && a.NextDouble() == b.NextDouble() && a.NextLong(5, 1L << 50) == b.NextLong(5, 1L << 50), $"draw {i} after loading differs");
                // the world's own generator, through a JSON save and back, mid-game
                var w = W.rnd; long used = w.UsageCount;
                var c = Newtonsoft.Json.JsonConvert.DeserializeObject<SerializableRandom>(Newtonsoft.Json.JsonConvert.SerializeObject(w));
                c.Initialize();
                Expect(c.Next(100000) == w.Next(100000) && c.Next(100000) == w.Next(100000), "the world's generator came back different");
            });

            Test("rng: an old save (draw history, no snapshot) still replays to the right place", () =>
            {
                var a = new SerializableRandom(99);
                var hist = new List<SerializableRandom.RandomOp>();
                for (int i = 0; i < 300; i++) { a.Next(); hist.Add(SerializableRandom.RandomOp.Next); a.Next(10); hist.Add(SerializableRandom.RandomOp.NextMax); a.NextDouble(); hist.Add(SerializableRandom.RandomOp.NextDouble); }
                var old = new SerializableRandom(99) { OperationHistory = hist };
                old.Initialize();
                for (int i = 0; i < 50; i++) Expect(a.Next() == old.Next(), $"replayed draw {i} differs");
            });

            if (Environment.GetEnvironmentVariable("LIGHTREALM_LEVELCHECK") is { Length: > 0 } who)
            {
                Test("levelup: who could level whom (info)", () =>
            {
                var a = W.EntityLedger.Values.OfType<Architect>().FirstOrDefault(x => x.Name == who);
                string me = a == null ? $"no architect named {who}" : $"{a.Name}: level {a.Level}, souls {a.SpendableLevels}, {a.Profession}, {a.Race?.Name}, at {a.Location?.Name} ({a.Location?.Type}), alive {a.IsAlive}";
                var cons = W.EntityLedger.Values.OfType<Architect>().Where(x => W.ConstructRaces.Contains(x.Race)).GroupBy(x => x.Level).OrderBy(g => g.Key).Select(g => $"L{g.Key}x{g.Count()}");
                var fort = W.AllLocations.Where(l => l.Type == "fortress").SelectMany(l => l.Districts.SelectMany(d => d.DistrictArchitects)).Where(x => x != null && x.IsAlive)
                           .GroupBy(x => x.Level).OrderBy(g => g.Key).Select(g => $"L{g.Key}x{g.Count()}");
                var all = W.EntityLedger.Values.OfType<Architect>().Where(x => x.IsAlive).GroupBy(x => Math.Min(x.Level, 10)).OrderBy(g => g.Key).Select(g => $"L{g.Key}x{g.Count()}");
                Record("levelup: who could level whom (info)", "INFO", $"{me} | constructs {string.Join(" ", cons)} | fortress residents {string.Join(" ", fort)} | everyone alive {string.Join(" ", all)}");
            });
            }
        }
    }
}
