using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void PathTests()
        {
            Test("paths: 16 paths registered, unique keys, 8 per ring", () =>
            {
                var ps = PathScreen.Paths;
                Expect(ps.Length == 16, $"{ps.Length} paths");
                Expect(ps.Select(p => p.Key).Distinct().Count() == 16, "duplicate keys: " + string.Join(",", ps.GroupBy(p => p.Key).Where(g => g.Count() > 1).Select(g => g.Key)));
                Expect(ps.Select(p => p.Name).Distinct().Count() == 16, "duplicate names");
                Expect(ps.Count(p => p.Ring == 0) == 8 && ps.Count(p => p.Ring == 1) == 8, $"rings {ps.Count(p => p.Ring == 0)}/{ps.Count(p => p.Ring == 1)}");
                Expect(ps.Take(8).All(p => p.Ring == 0), "the original eight aren't first / inner");
                foreach (var p in ps) Expect(PathScreen.LadderFor(p.Name).Select(r => r.Level).Distinct().Count() == 9,$"{p.Name} ladder has {PathScreen.LadderFor(p.Name).Count()} rows");
                // nodes stay inside the panel and left of the detail pane
                foreach (var p in ps) { var c = PathScreen.NodeCenter(p.Name); Expect(c.X - 54 >= 250 && c.X + 54 < 1360 && c.Y - 54 >= 120 && c.Y + 54 <= 1320, $"{p.Name} node at {c}"); }
                // P8: a click on any node's centre
                foreach (var p in ps)
                    foreach (var q in ps.Where(q => q != p))
                        Expect(Microsoft.Xna.Framework.Vector2.Distance(PathScreen.NodeCenter(p.Name).ToVector2(), PathScreen.NodeCenter(q.Name).ToVector2()) >= 124, $"{p.Name} and {q.Name} nodes overlap");
            });

            Test("paths: Channel on each new path raises level, stat on odd levels", () =>
            {
                foreach (var p in PathScreen.Paths.Where(pp => pp.Ring == 1))
                {
                    int saveLv = p.Get(Me), saveSouls = Me.SpendableLevels;
                    var stats = new[] { Me.Strength, Me.Dexterity, Me.Agility, Me.Focus, Me.Endurance, Me.Charisma, Me.Creativity };
                    try
                    {
                        p.Set(Me, 0);
                        Me.SpendableLevels = 3;
                        int Stat() => p.Stat switch { "STR" => Me.Strength, "DEX" => Me.Dexterity, "AGL" => Me.Agility, "FOC" => Me.Focus, "END" => Me.Endurance, "CHA" => Me.Charisma, _ => Me.Creativity };
                        int s0 = Stat();
                        Expect(PathScreen.Channel(Me, p), p.Name + ": channel refused");
                        Expect(p.Get(Me) == 1 && Stat() == s0 + 1 && Me.SpendableLevels == 2, $"{p.Name} LVL1: level {p.Get(Me)}, {p.Stat} {s0}->{Stat()}, souls {Me.SpendableLevels}");
                        Expect(PathScreen.Channel(Me, p), p.Name + ": second channel refused");
                        Expect(p.Get(Me) == 2 && Stat() == s0 + 1, $"{p.Name} LVL2: level {p.Get(Me)}, {p.Stat} {s0}->{Stat()}");
                        Me.SpendableLevels = 0;
                        Expect(!PathScreen.Channel(Me, p) && p.Get(Me) == 2, p.Name + ": channelled with no souls");
                    }
                    finally
                    {
                        p.Set(Me, saveLv); Me.SpendableLevels = saveSouls;
                        Me.Strength = stats[0]; Me.Dexterity = stats[1]; Me.Agility = stats[2]; Me.Focus = stats[3]; Me.Endurance = stats[4]; Me.Charisma = stats[5]; Me.Creativity = stats[6];
                    }
                }
            });

            Test("paths: /learn path all 8 sets all 16", () =>
            {
                var save = PathScreen.Paths.Select(p => p.Get(Me)).ToArray();
                W.ConsoleEnabled = true;
                try
                {
                    Expect(ConsoleCommands.TryHandle(Me, "/learn path all 8"), "not taken");
                    var low = PathScreen.Paths.Where(p => p.Get(Me) != 8).Select(p => p.Name + "=" + p.Get(Me)).ToList();
                    Expect(low.Count == 0, "not at 8: " + string.Join(", ", low));
                    Expect(Me.GetNonZeroPathLevels().Contains("Soul LVL 8"), "summary misses the new paths");
                    Expect(Game1.GetUnlockedPathAbilities(Me).Any(s => s.Contains("stormform")), "ability list misses the new paths");
                }
                finally
                {
                    W.ConsoleEnabled = false;
                    for (int i = 0; i < save.Length; i++) PathScreen.Paths[i].Set(Me, save[i]);
                }
            });

            Test("paths: PathCosts.Spend with and without the Archancient, refuses when short", () =>
            {
                decimal e0 = Me.Energy; var lore = Me.LoreConstellations.ToList();
                try
                {
                    Me.LoreConstellations.Clear();
                    Me.Energy = 100;
                    Expect(PathCosts.Spend(Me, 20) && Me.Energy == 80, $"plain spend left {Me.Energy}");
                    Me.LoreConstellations.Add(18);
                    Expect(Me.HasLore(18), "HasLore(18) false");
                    Expect(PathCosts.Spend(Me, 20) && Me.Energy == 65, $"Archancient spend left {Me.Energy} (want 65)");
                    Me.LoreConstellations.Clear();
                    Me.Energy = 10;
                    int ann = Game1.Announcements.Count;
                    Expect(!PathCosts.Spend(Me, 20) && Me.Energy == 10, $"short spend went through ({Me.Energy})");
                    Expect(Game1.Announcements.Skip(ann).Any(a => (a.Data ?? "").Contains("Not enough energy")), "no refusal message");
                }
                finally { Me.Energy = e0; Me.LoreConstellations.Clear(); Me.LoreConstellations.AddRange(lore); }
            });

            Test("paths: PathDaily refuses the same day, allows the next", () =>
            {
                double c0 = W.Cycle;
                try
                {
                    Me.PathDailyUses.Remove("ut_test");
                    Expect(!PathDaily.Used(Me, "ut_test"), "used before marking");
                    PathDaily.Mark(Me, "ut_test");
                    Expect(PathDaily.Used(Me, "ut_test"), "not used right after marking");
                    W.Cycle = (System.Math.Floor(c0 / PathDaily.DayCycles) + 1) * PathDaily.DayCycles - 1;   // last cycle of the same day
                    Expect(PathDaily.Used(Me, "ut_test"), "allowed again later the same day");
                    W.Cycle += 2;   // next day
                    Expect(!PathDaily.Used(Me, "ut_test"), "still refused the next day");
                }
                finally { W.Cycle = c0; Me.PathDailyUses.Remove("ut_test"); }
            });

            P3Tests();
            P2Tests();   // fractal, LocationTransfer, Ethereality (below)
            P5Tests();   // Void (below)
            P4Tests();   // Illusions, Displacement, Soul project (UnitTestsPathsP4.cs)
            P6Tests();   // Forge: temper, Artisan's Blessing, reforge
            P7Tests();   // Lore: draws, picks, every constellation at its hook
        }

        // P3: avoidance, freeze, Time, Storms, Soul
        static (Block Block, Room Room)? EmptySpot()
        {
            var blocks = new List<Block> { Me.Block }.Concat(Me.District?.DistrictMap ?? Enumerable.Empty<Block>()).Where(b => b != null).Distinct().ToList();
            foreach (var b in blocks)
                foreach (var r in b.Structures.SelectMany(s => s.Rooms))
                    if (r != null && r.Architects.Count == 0)
                    {
                        return (b, r);
                    }
            var empty = blocks.FirstOrDefault(b => b != Me.Block && b.Architects.Count == 0);
            return empty == null ? null : (empty, null);
        }

        // A living loaded non-party architect (prefers one beside the player)
        static Architect OtherLoaded(Func<Architect, bool> also = null)
        {
            var party = W.GamePlayerAssociation.ActiveParty.Architects;
            var a = Game1.LoadedArchitects.Where(x => x != null && x.IsAlive && !x.IsIllusion && !party.Contains(x) && x.Block != null && x.District == Me.District && (also == null || also(x)))
                .OrderBy(x => x.Block == Me.Block && x.Room == Me.Room ? 0 : 1).ThenBy(x => x.ID).FirstOrDefault();
            Need(a != null, "no other living architect loaded");
            return a;
        }

        static void P3Tests()
        {
            Test("paths: avoidance rolls are deterministic with a seeded rnd", () =>
            {
                var other = Game1.LoadedArchitects.FirstOrDefault(x => x != Me && x.IsAlive);
                Need(other != null, "no other architect loaded");
                var rnd0 = W.rnd; int il = Me.PathOfIllusionsLevel, el = Me.PathOfEtherealityLevel;
                try
                {
                    List<bool> Roll(int seed, bool physical)
                    {
                        W.rnd = new SerializableRandom(seed);
                        return Enumerable.Range(0, 400).Select(_ => PathAvoid.Check(other, Me, physical)).ToList();
                    }
                    Me.PathOfIllusionsLevel = 4; Me.PathOfEtherealityLevel = 2;
                    var a = Roll(77, true); var b = Roll(77, true);
                    Expect(a.SequenceEqual(b), "same seed, different rolls");
                    int n = a.Count(x => x);
                    Expect(n > 30 && n < 120, $"{n}/400 physical strikes avoided (want ~17%)");
                    Me.PathOfIllusionsLevel = 0;
                    Expect(!Roll(78, false).Any(x => x), "thinning let a spell pass through");
                    Me.PathOfEtherealityLevel = 0;
                    W.rnd = new SerializableRandom(79); int before = W.rnd.Next(1000);
                    W.rnd = new SerializableRandom(79); PathAvoid.Check(other, Me, true);
                    Expect(W.rnd.Next(1000) == before, "rolled dice for a target with neither path");
                }
                finally { W.rnd = rnd0; Me.PathOfIllusionsLevel = il; Me.PathOfEtherealityLevel = el; }
            });

            Test("paths: a frozen block skips UpdateSelfActionsAndSuch (the exempt caster still ticks)", () =>
            {
                var b = Me.Block; Need(b != null && Me.Room == null, "player not outside");
                int cd0 = Me.CooldownCycles;
                try
                {
                    Me.CooldownCycles = 50;
                    b.FrozenUntilCycle = W.Cycle + 30; b.FreezeExemptId = -424242;
                    Expect(TimeFreeze.IsFrozen(Me), "not frozen");
                    Me.UpdateSelfActionsAndSuch();
                    Expect(Me.CooldownCycles == 50, $"cooldown ticked while frozen ({Me.CooldownCycles})");
                    b.FreezeExemptId = Me.ID;
                    Expect(!TimeFreeze.IsFrozen(Me) && TimeFreeze.SceneFrozen(Me), "exempt caster frozen / scene not frozen");
                    Me.UpdateSelfActionsAndSuch();
                    Expect(Me.CooldownCycles == 49, $"exempt caster's cooldown didn't tick ({Me.CooldownCycles})");
                    b.FrozenUntilCycle = W.Cycle;   // lapsed
                    b.FreezeExemptId = -424242;
                    Expect(!TimeFreeze.IsFrozen(Me), "still frozen after it lapsed");
                }
                finally { b.FrozenUntilCycle = 0; b.FreezeExemptId = 0; Me.CooldownCycles = cd0; }
            });

            Test("paths: rewind restores position only, once a day, and a party death breaks it", () =>
            {
                var spot = EmptySpot(); Need(spot != null, "no empty place in the player's district");
                var (away, room) = spot.Value;
                var home = Me.Block; var homeRoom = Me.Room;
                int lv = Me.PathOfTimeLevel; decimal e0 = Me.Energy, bl0 = Me.Bleeding;
                var other = Game1.LoadedArchitects.FirstOrDefault(x => x != Me && x.IsAlive);
                try
                {
                    Me.PathOfTimeLevel = 4; Me.PathDailyUses.Remove("rewind");
                    Me.Energy = 100;
                    Run("mark_time");
                    Expect(Me.TimeMarkCycle >= 0 && Me.TimeMark.Item3 == home && Me.TimeMark.Item5 == homeRoom, "no mark made");
                    PathTime.MoveTo(Me, away, room);
                    Expect(Me.Room == room && Me.Block == away && (room != null ? room.Architects : away.Architects).Contains(Me) && !home.Architects.Contains(Me), "test move failed");
                    Me.Energy = 50; Me.Bleeding = 3;
                    Run("rewind");
                    Expect(Me.Room == homeRoom && Me.Block == home && home.Architects.Contains(Me) && !(room != null ? room.Architects : away.Architects).Contains(Me), "not back at the mark");
                    Expect(Me.Energy == 40 && Me.Bleeding == 3, $"rewind restored more than position (energy {Me.Energy}, bleeding {Me.Bleeding})");
                    Expect(Me.TimeMarkCycle < 0, "mark not cleared");

                    // once a day
                    Me.Energy = 100;
                    Run("mark_time"); PathTime.MoveTo(Me, away, room);
                    var said = Run("rewind");
                    Expect(Me.Room == room && Me.Block == away && Me.Energy == 95, $"rewound twice in a day (room {Me.Room?.ID}, energy {Me.Energy})");
                    Expect(Said(said, "already rewound"), "no once-a-day message");
                    PathTime.MoveTo(Me, home, homeRoom);

                    // a party death after the mark
                    Me.PathDailyUses.Remove("rewind"); PathTime.ClearMark(Me);
                    Run("mark_time"); PathTime.MoveTo(Me, away, room);
                    Need(other != null, "no other architect to stand in for a fallen party member");
                    Me.TimeMarkPartyIds.Add(other.ID);
                    other.IsAlive = false;
                    try { said = Run("rewind"); } finally { other.IsAlive = true; }
                    Expect(Me.Room == room && Me.Block == away && Said(said, "thread snaps") && Me.TimeMarkCycle < 0, "a party death didn't break the mark");
                }
                finally
                {
                    PathTime.MoveTo(Me, home, homeRoom); PathTime.ClearMark(Me);
                    Me.PathOfTimeLevel = lv; Me.Energy = e0; Me.Bleeding = bl0; Me.PathDailyUses.Remove("rewind");
                }
            });

            Test("paths: channel refuses yourself and spends nothing", () =>
            {
                int lv = Me.PathOfStormsLevel; decimal c0 = Me.StormCharge, e0 = Me.Energy;
                try
                {
                    Me.PathOfStormsLevel = 4; Me.StormCharge = 50; Me.Energy = 100;
                    var said = Run("channel_storm", Me);
                    Expect(Me.StormCharge == 50 && Me.Energy == 100, $"spent on self (charge {Me.StormCharge}, energy {Me.Energy})");
                    Expect(Said(said, "yourself"), "no refusal message");
                }
                finally { Me.PathOfStormsLevel = lv; Me.StormCharge = c0; Me.Energy = e0; }
            });

            Test("paths: out-of-combat storm discharges never net negative against regen over 60 s", () =>
            {
                var spot = EmptySpot(); Need(spot != null, "no empty place in the player's district");
                var (away, room) = spot.Value;
                var home = Me.Block; var homeRoom = Me.Room;
                int lv = Me.PathOfStormsLevel, cc = Me.CombatCycles, fire = Me.FireSeconds; decimal c0 = Me.StormCharge, e0 = Me.Energy, bl0 = Me.Bleeding; double last0 = Me.LastStormDischargeCycle, cy0 = W.Cycle;
                try
                {
                    PathTime.MoveTo(Me, away, room);
                    foreach (int level in new[] { 1, 8 })
                    {
                        Me.PathOfStormsLevel = level; Me.CombatCycles = 0; Me.Bleeding = 0; Me.FireSeconds = 0;
                        Me.Energy = Me.MaxEnergy / 2; Me.LastStormDischargeCycle = W.Cycle;
                        decimal start = Me.Energy; int discharges = 0;
                        for (int i = 0; i < 600; i++)
                        {
                            if (Me.StormCharge < PathStorms.MaxCharge(Me) - 1)
                            {
                                Me.StormCharge = PathStorms.MaxCharge(Me) - 0.5m; // worst case: a discharge every second
                            }
                            double before = Me.LastStormDischargeCycle;
                            W.Cycle += 1;
                            Me.CombatCycles = 0;
                            Me.UpdateSelfActionsAndSuch();
                            if (Me.LastStormDischargeCycle != before)
                            {
                                discharges++;
                            }
                        }
                        Expect(discharges >= 30, $"LVL {level}: only {discharges} discharges");
                        Expect(Me.Energy >= start, $"LVL {level}: energy {start:0.##} -> {Me.Energy:0.##} after {discharges} discharges");
                    }
                }
                finally
                {
                    PathTime.MoveTo(Me, home, homeRoom);
                    W.Cycle = cy0; Me.PathOfStormsLevel = lv; Me.CombatCycles = cc; Me.FireSeconds = fire; Me.StormCharge = c0; Me.Energy = e0; Me.Bleeding = bl0; Me.LastStormDischargeCycle = last0;
                }
            });

            Test("paths: soul harvest caps at 3", () =>
            {
                // someone loaded
                var dead = OtherLoaded();
                var (deadBlock, deadRoom) = (dead.Block, dead.Room);
                int lv = Me.PathOfSoulLevel, s0 = Me.HarvestedSouls;
                try
                {
                    if (dead.Block != Me.Block || dead.Room != Me.Room)
                    {
                        PathTime.MoveTo(dead, Me.Block, Me.Room);
                    }
                    Me.PathOfSoulLevel = 4; Me.HarvestedSouls = 1;
                    PathSoul.Harvest(dead);
                    Expect(Me.HarvestedSouls == 2, $"souls {Me.HarvestedSouls} after one death");
                    PathSoul.Harvest(dead); PathSoul.Harvest(dead); PathSoul.Harvest(dead);
                    Expect(Me.HarvestedSouls == 3, $"souls {Me.HarvestedSouls} (cap 3)");
                    Me.PathOfSoulLevel = 2; Me.HarvestedSouls = 0;
                    PathSoul.Harvest(dead);
                    Expect(Me.HarvestedSouls == 0, "harvested below LVL 4");
                }
                finally { Me.PathOfSoulLevel = lv; Me.HarvestedSouls = s0; if (dead.Block != deadBlock || dead.Room != deadRoom) PathTime.MoveTo(dead, deadBlock, deadRoom); }
            });

            Test("paths: a phylactery can't be mended by any repair path", () =>
            {
                int soul = Me.PathOfSoulLevel, real = Me.PathOfRealityLevel; decimal e0 = Me.Energy; var main0 = Me.MainHeldObject;
                var things = new List<Object>(Me.BodyParts); if (Me.OffHeldObject != null) things.Add(Me.OffHeldObject); if (main0 != null) things.Add(main0);
                things.AddRange(Me.Clothing); things.AddRange(Me.Inventory);
                var snap = things.Where(t => t != null).Distinct().Select(t => (t, t.Integrity, t.RealityAugmented)).ToList();
                Object o = null, spare = null;
                try
                {
                    Me.PathOfSoulLevel = 8; Me.PathOfRealityLevel = 2; Me.Energy = 100;
                    o = new Object(null, "knife", new EntityList<Material>() { W.Stones[0] }, null);
                    Me.MainHeldObject = o;
                    Run("phylactery", o);
                    Expect(o.PhylacteryOf == Me.ID && Me.PhylacteryId == o.ID && !o.CanRestoreIntegrity, "soul not bound");
                    o.Integrity = 50;
                    Me.MainHeldObject = null; Me.Inventory.Add(o);
                    spare = Item("knife");
                    Run("repair", o, spare);
                    Expect(o.Integrity == 50, $"repair mended it ({o.Integrity})");
                    Expect(Me.Inventory.Contains(spare), "repair used up the spare anyway");
                    Run("increase_integrity", o);
                    Expect(o.Integrity == 50 && !o.RealityAugmented, $"increase integrity raised it ({o.Integrity})");
                    Run("fortify_everything");
                    Expect(o.Integrity == 50 && !o.RealityAugmented, $"fortify everything raised it ({o.Integrity})");
                }
                finally
                {
                    if (o != null)
                    {
                        Me.Inventory.Remove(o);
                        o.PhylacteryOf = 0;
                    }
                    if (spare != null)
                    {
                        Me.Inventory.Remove(spare);
                    }
                    Me.PhylacteryId = 0; Me.PhylacteryObject = null; Me.PhylacteryMade = false; Me.MainHeldObject = main0;
                    foreach (var (t, integ, aug) in snap) { t.Integrity = integ; t.RealityAugmented = aug; }
                    Me.PathOfSoulLevel = soul; Me.PathOfRealityLevel = real; Me.Energy = e0;
                }
            });

            Test("paths: phylactery holds you below 0 energy while it drains (~20 s), then breaking it kills", () =>
            {
                var npc = OtherLoaded();
                int soul = npc.PathOfSoulLevel, death = npc.PathOfDeathLevel; decimal e0 = npc.Energy; var main0 = npc.MainHeldObject;
                var dcField = typeof(Architect).GetField("_deathCause", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var dc0 = dcField?.GetValue(npc);
                Object o = null, o2 = null;
                try
                {
                    npc.PathOfSoulLevel = 8; npc.PathOfDeathLevel = 0; npc.Energy = 100;
                    o = new Object(null, "knife", new EntityList<Material>() { W.Stones[0] }, null);
                    o.Integrity = 60;
                    npc.MainHeldObject = o;
                    Expect(PathSoul.Bind(npc, o) && npc.PhylacteryId == o.ID, "bind refused");
                    npc.Energy = -5;
                    npc.UpdateSelfActionsAndSuch();   // the death branch: the phylactery holds the soul
                    Expect(npc.IsAlive && npc.Energy < 0 && npc.PhylacterySustaining, $"not held (alive {npc.IsAlive}, energy {npc.Energy})");
                    npc.Energy = -999;
                    Expect(PathSoul.Sustains(npc) && npc.Energy == -npc.MaxEnergy, $"energy {npc.Energy} (floor -max)");
                    for (int i = 0; i < 2 * PathSoul.SustainDrainEvery; i++) { PathSoul.Tick(npc); W.Cycle++; }
                    Expect(o.Integrity < 60, "the phylactery didn't drain while held below 0");
                    int ticks = 0;
                    while (npc.PhylacteryId != 0 && ticks++ < 1000) { PathSoul.Tick(npc); W.Cycle++; }
                    Expect(ticks <= 60 * PathSoul.SustainDrainEvery + 2, $"took {ticks} cycles to drain 60 integrity");
                    Expect(o.Integrity <= 0 && npc.PhylacteryId == 0 && o.PhylacteryOf == 0 && !PathSoul.Sustains(npc), "the broken phylactery still holds the soul");

                    // only one, ever
                    o2 = new Object(null, "knife", new EntityList<Material>() { W.Stones[0] }, null);
                    npc.MainHeldObject = o2; npc.Energy = 100;
                    Expect(!PathSoul.Bind(npc, o2) && npc.PhylacteryId == 0, "a second phylactery was made");

                    // a phylactery that breaks while you live (above 0) takes you with it
                    npc.PhylacteryMade = false;
                    Expect(PathSoul.Bind(npc, o2), "bind refused after reset");
                    o2.Integrity = 0;
                    PathSoul.Tick(npc);
                    Expect(npc.Energy <= 0 && npc.PhylacteryId == 0, $"breaking the phylactery didn't kill (energy {npc.Energy})");
                }
                finally
                {
                    npc.IsAlive = true; npc.Energy = e0; npc.MainHeldObject = main0;
                    npc.PathOfSoulLevel = soul; npc.PathOfDeathLevel = death; npc.PhylacteryId = 0; npc.PhylacteryObject = null; npc.PhylacteryMade = false; npc.PhylacterySustaining = false;
                    if (o != null)
                    {
                        o.PhylacteryOf = 0;
                    } if (o2 != null) o2.PhylacteryOf = 0;
                    dcField?.SetValue(npc, dc0);
                }
            });
        }
    }

    public static partial class UnitTests
    {
        static void Unfractal(Architect a)
        {
            if (a == null)
            {
                return;
            }
            bool listed = W.FractalArchitects.Contains(a);
            W.FractalArchitects.Remove(a);
            Game1.LoadedArchitectsToRemove.Remove(a);
            if (listed && a.RematerializeLocation.Item3 != null)
            {
                Fractal.Rematerialize(a);
            }
            a.FractalCycles = 0; a.VeiledById = 0; a.PhaseReturnPending = false; a.PhaseChoicePending = false;
            if (!Game1.LoadedArchitects.Contains(a))
            {
                Game1.LoadedArchitects.Add(a);
            }
        }

        // the party's state a location change touches, put back afterwards
        sealed class PartySnap
        {
            public Architect Turn; public List<(Architect A, decimal E, decimal Pain, decimal Bleed)> Vitals;
            public string AfterSave; public bool DontSave;
            public static PartySnap Take() => new PartySnap
            {
                Turn = Game1.MostRecentPartyTurnArchitect,
                Vitals = W.GamePlayerAssociation.ActiveParty.Architects.Select(a => (a, a.Energy, (decimal)a.Pain, a.Bleeding)).ToList(),
                AfterSave = Game1.StateToSwitchToAfterSave, DontSave = Game1.DontSaveGameBecauseWeJustDid,
            };
            public void Restore()
            {
                Game1.MostRecentPartyTurnArchitect = Turn;
                foreach (var (a, e, p, b) in Vitals) { a.Energy = e; a.Pain = (int)p; a.Bleeding = b; }
                Game1.StateToSwitchToAfterSave = AfterSave; Game1.DontSaveGameBecauseWeJustDid = DontSave;
                Game1.GameStateSwitchTicks = 250;
                LocationTransfer.PendingArrival = null; LocationTransfer.PendingDest = null; LocationTransfer.PendingReason = null;
                LocationTransfer.Busy = false; LocationTransfer.QueuedTransfer = null;
            }
        }

        static void ArriveAt(Location l, District d, Block b, Room r)
        {
            var party = W.GamePlayerAssociation.ActiveParty;
            foreach (var m in party.Architects) { m.Room?.Architects.Remove(m); m.Block?.Architects.Remove(m); m.Room = null; }
            party.MapCursorX = l.X; party.MapCursorZ = l.Z; party.MapCursorDistrict = System.Math.Max(0, l.Districts.IndexOf(d));
            LocationTransfer.PendingDest = l;
            LocationTransfer.PendingArrival = (b, r?.Structure, r);
            LocationTransfer.Arrive();
        }

        static void P2Tests()
        {
            Test("paths: Fractal.State for present, returning, stranded, veiled and dead", () =>
            {
                var npc = OtherLoaded();
                var e0 = npc.Energy;
                try
                {
                    Expect(Fractal.State(npc) == Fractal.States.Present, "a loaded architect isn't present");
                    npc.Fractallize(50, keepInventory: true);
                    Expect(Fractal.State(npc) == Fractal.States.Returning, $"a timed fractal is {Fractal.State(npc)}");
                    npc.FractalCycles = Fractal.Permanent;
                    Expect(Fractal.State(npc) == Fractal.States.Stranded, $"a permanent fractal is {Fractal.State(npc)}");
                    npc.VeiledById = Me.ID;
                    Expect(Fractal.State(npc) == Fractal.States.Returning, "veiled by someone present isn't returning");
                    Me.IsAlive = false;
                    try { Expect(Fractal.State(npc) == Fractal.States.Stranded, "veiled by someone dead isn't stranded"); } finally { Me.IsAlive = true; }
                    // the permanent fractal never counts down (a veil would lapse otherwise)
                    Game1.UpdateNonPlayerWorld();
                    Expect(npc.FractalCycles == Fractal.Permanent, $"the permanent fractal counted down ({npc.FractalCycles})");
                    npc.IsAlive = false;
                    try { Expect(Fractal.State(npc) == Fractal.States.Dead, "dead isn't dead"); } finally { npc.IsAlive = true; }
                }
                finally { Unfractal(npc); npc.Energy = e0; }
            });

            Test("paths: loss rule: all stranded loses, one returning doesn't", () =>
            {
                var party = W.GamePlayerAssociation.ActiveParty.Architects.Where(a => a.IsAlive).ToList();
                Need(party.Count > 0, "no living party");
                try
                {
                    Expect(!Fractal.PartyLost(), "lost with the party present");
                    foreach (var m in party) { W.FractalArchitects.Add(m); m.FractalCycles = Fractal.Permanent; }
                    Expect(Fractal.PartyLost() && Fractal.LostToFractal(), "the whole party stranded isn't a loss");
                    party[0].FractalCycles = 40;
                    Expect(!Fractal.PartyLost(), "lost while one of them is returning");
                }
                finally { foreach (var m in party) { W.FractalArchitects.Remove(m); m.FractalCycles = 0; } }
            });

            Test("paths: rematerializing into a room that's gone falls back to its block", () =>
            {
                var npc = OtherLoaded();
                var spot = EmptySpot(); Need(spot?.Room != null, "no empty room in the district");
                var room = spot.Value.Room; var s = room.Structure; int idx = s.Rooms.IndexOf(room);
                var (b0, r0) = (npc.Block, npc.Room);
                try
                {
                    PathTime.MoveTo(npc, room.Structure.Block, room);
                    npc.Fractallize(1, keepInventory: true);
                    s.Rooms.Remove(room);
                    Game1.UpdateNonPlayerWorld();
                    Expect(!Fractal.IsFractal(npc), "didn't rematerialize");
                    Expect(npc.Room == null && npc.Block == s.Block && s.Block.Architects.Contains(npc), $"not on the block (room {npc.Room?.ID}, block {npc.Block?.ID})");
                }
                finally
                {
                    if (!s.Rooms.Contains(room))
                    {
                        s.Rooms.Insert(System.Math.Max(0, idx), room);
                    }
                    Unfractal(npc); PathTime.MoveTo(npc, b0, r0);
                }
            });

            Test("paths: fractallize keeps the inventory for phase/veil/crossing, hostile expel drops it", () =>
            {
                var npc = OtherLoaded();
                var floor = npc.Room != null ? npc.Room.Objects : npc.Block.Objects;
                var clothes = npc.Clothing.ToList(); var inv = npc.Inventory.ToList(); var (m0, o0) = (npc.MainHeldObject, npc.OffHeldObject);
                var token = new Object(null, "knife", new EntityList<Material>() { W.Stones[0] }, null);
                try
                {
                    npc.Inventory.Add(token);
                    npc.Fractallize(30, keepInventory: true);
                    Expect(npc.Inventory.Contains(token) && npc.Clothing.Count == clothes.Count, "keepInventory dropped things");
                    Unfractal(npc);
                    npc.Fractallize(Fractal.Permanent);
                    Expect(!npc.Inventory.Contains(token) && floor.Contains(token), "hostile fractallize kept the inventory");
                }
                finally
                {
                    Unfractal(npc);
                    foreach (var o in clothes.Concat(inv).Append(token).Append(m0).Append(o0).Where(o => o != null)) floor.Remove(o);
                    npc.Clothing.Clear(); foreach (var c in clothes) npc.Clothing.Add(c);
                    npc.Inventory.Clear(); foreach (var i in inv) npc.Inventory.Add(i);
                    npc.MainHeldObject = m0; npc.OffHeldObject = o0;
                }
            });

            Test("paths: phase returns with the Phase choice; options outside and inside; a pick escapes combat", () =>
            {
                Need(Me.Block != null && Me.Room == null, "player not outside");
                var start = Me.Block; int lv = Me.PathOfEtherealityLevel; decimal e0 = Me.Energy; int cd0 = Me.CooldownCycles;
                // stand by a building (the test needs one to phase into)
                var home = start.Structures.Any(s => s.Rooms.Count > 0) ? start : Me.District.DistrictMap.Where(b => b != null && b.Structures.Any(s => s.Rooms.Count > 0)).OrderBy(b => b.ID).FirstOrDefault();
                Need(home != null, "no building in the district");
                try
                {
                    PathTime.MoveTo(Me, home, null);
                    Me.PathOfEtherealityLevel = 4; Me.Energy = 100;
                    // outside: every structure here and next door, every adjacent block, stay
                    var outside = PathEthereality.PhaseOptions(Me);
                    int adj = new[] { (0, -1), (1, 0), (0, 1), (-1, 0) }.Count(d => home.District.DistrictMap.Any(x => x != null && x.X == home.X + d.Item1 && x.Z == home.Z + d.Item2));
                    Expect(outside.Count(o => o.Label.StartsWith(Loc.En("path_ethereality.go_to_the_block"))) == adj, $"{outside.Count(o => o.Label.StartsWith(Loc.En("path_ethereality.go_to_the_block")))} block moves, {adj} adjacent blocks");
                    Expect(outside.Count(o => o.Label.StartsWith("Enter")) == home.Structures.Count(s => s.Rooms.Count > 0) + home.District.DistrictMap.Where(x => x != null && System.Math.Abs(x.X - home.X) + System.Math.Abs(x.Z - home.Z) == 1).Sum(x => x.Structures.Count(s => s.Rooms.Count > 0)), "structure entries don't match the nearby structures");
                    Expect(outside.Last().Label == Loc.En("path_ethereality.stay_here"), "no stay");

                    // the phase itself: out of the world, back with the choice pending
                    Run("phase");
                    Expect(Fractal.IsFractal(Me) && Me.PhaseReturnPending && Me.Energy == 85, $"phase didn't take you out (fractal {Fractal.IsFractal(Me)}, energy {Me.Energy})");
                    Me.FractalCycles = 1;
                    Game1.UpdateNonPlayerWorld();
                    Expect(!Fractal.IsFractal(Me) && Me.PhaseChoicePending && Me.Block == home, "not back with the Phase choice");
                    Expect(PhaseScreen.Visible(Me), "the Phase screen isn't showing");
                    var enter = PathEthereality.PhaseOptions(Me).FindIndex(o => o.Label.StartsWith("Enter"));
                    Need(enter >= 0, "no structure nearby to phase into");
                    var target = PathEthereality.PhaseOptions(Me)[enter];
                    Me.CombatCycles = 40;
                    PhaseScreen.Pick(Me, enter);
                    Expect(Me.Room == target.R && Me.Room.Architects.Contains(Me) && !home.Architects.Contains(Me), "the pick didn't put you in the structure");
                    Expect(Me.CombatCycles == 0 && !Me.PhaseChoicePending, "the pick didn't escape combat / close the choice");

                    // inside: stay, plus the exit and doors this room has
                    var inside = PathEthereality.PhaseOptions(Me);
                    int doors = Me.Room.Objects.OfType<Door>().Count(d => d.DestinationRoom != null && d.DestinationRoom != Me.Room && d.DestinationRoom.Structure == Me.Room.Structure);
                    bool exit = Me.Room.Objects.Any(o => o.Type == "exit door");
                    Expect(inside.Count == doors + (exit ? 1 : 0) + 1 && inside.Last().Label == Loc.En("path_ethereality.stay_here"), $"inside options {inside.Count} (doors {doors}, exit {exit})");
                    if (exit)
                    {
                        PathEthereality.ApplyPhase(Me, inside.FindIndex(o => o.Label.StartsWith("Leave")));
                        Expect(Me.Room == null && Me.Block == target.R.Structure.Block, "leaving through the exit didn't put you outside");
                    }
                }
                finally
                {
                    Unfractal(Me); PathTime.MoveTo(Me, start, null);
                    Me.PathOfEtherealityLevel = lv; Me.Energy = e0; Me.CooldownCycles = cd0;
                }
            });

            Test("paths: a veil is asked: someone under 50 energy and not hostile accepts, others refuse; unveil brings them back", () =>
            {
                var npc = OtherLoaded();
                var (b0, r0) = (npc.Block, npc.Room);
                int lv = Me.PathOfEtherealityLevel; decimal e0 = Me.Energy, ne0 = npc.Energy;
                try
                {
                    if (npc.Block != Me.Block || npc.Room != Me.Room)
                    {
                        PathTime.MoveTo(npc, Me.Block, Me.Room);
                    }
                    Me.PathOfEtherealityLevel = 6; Me.Energy = 100;
                    npc.Energy = 60; npc.SetOpinion(Me, 0, "none"); if (npc.TargetArchitect == Me) npc.TargetArchitect = null;
                    var said = Run("veil", npc);
                    Expect(!Fractal.IsFractal(npc) && Said(said, "resists") && Me.Energy == 100, "someone at 60 energy accepted (or it cost energy)");
                    npc.Energy = 40; npc.SetOpinion(Me, -200, "anger");
                    Me.CooldownCycles = 0;
                    said = Run("veil", npc);
                    Expect(!Fractal.IsFractal(npc) && Said(said, "resists"), "a hostile one accepted");
                    npc.SetOpinion(Me, 0, "none"); Me.CooldownCycles = 0;
                    Run("veil", npc);
                    Expect(Fractal.IsFractal(npc) && npc.VeiledById == Me.ID && Fractal.State(npc) == Fractal.States.Returning, "not veiled");
                    Expect(Candidates("veiled_target").Contains(npc), "the unveil list doesn't offer them");
                    Run("unveil", npc);
                    Expect(!Fractal.IsFractal(npc) && npc.VeiledById == 0 && npc.Block == Me.Block && npc.Room == Me.Room
                        && (Me.Room != null ? Me.Room.Architects : Me.Block.Architects).Contains(npc) && Game1.LoadedArchitects.Contains(npc), "not unveiled beside you");
                    Expect(Me.Energy == 70, $"energy {Me.Energy} (want 100 - 20 veil - 10 unveil)");
                }
                finally { Unfractal(npc); PathTime.MoveTo(npc, b0, r0); npc.Energy = ne0; Me.PathOfEtherealityLevel = lv; Me.Energy = e0; }
            });

            Test("paths: crossing is once a day and queues a plain party transfer to the destination", () =>
            {
                Need(W.GameMode == "chronicle", "not a chronicle game");
                int lv = Me.PathOfEtherealityLevel; decimal e0 = Me.Energy;
                var party = W.GamePlayerAssociation.ActiveParty.Architects.Where(a => a.IsAlive).ToList();
                var spots = party.Select(a => (a, a.Block, a.Room)).ToList();
                var explored = W.AllLocations.Where(l => l != null && l != Me.Location && l.Districts.Count > 0).ToList();
                Need(explored.Count > 0, "no other location");
                var dest = explored[0]; bool ex0 = dest.Explored;
                try
                {
                    Me.PathOfEtherealityLevel = 8; Me.Energy = 100; Me.PathDailyUses.Remove("crossing"); dest.Explored = true;
                    Expect(PathEthereality.Destinations(Me).Contains(dest), "an explored location isn't offered");
                    Expect(PathEthereality.BeginCrossing(Me, dest), "the crossing was refused");
                    Expect(LocationTransfer.QueuedTransfer?.L == dest && LocationTransfer.QueuedTransfer?.Reason == "crossing", "no transfer to the destination was queued");
                    Expect(party.All(m => !Fractal.IsFractal(m)), "the crossing still sends the party into the fractal realm");
                    LocationTransfer.QueuedTransfer = null;
                    Expect(Me.Energy == 65 && PathDaily.Used(Me, "crossing"), $"energy {Me.Energy} / daily not marked");
                    foreach (var m in party) Unfractal(m);
                    foreach (var (a, b, r) in spots) PathTime.MoveTo(a, b, r);
                    Me.Energy = 100;
                    var said = Run("crossing");
                    Expect(Said(said, "already crossed") && Me.Energy == 100 && !Fractal.IsFractal(Me), "crossed twice in a day");
                    Expect(!PathEthereality.BeginCrossing(Me, dest) && !Fractal.IsFractal(Me), "BeginCrossing ignored the daily limit");
                }
                finally
                {
                    foreach (var m in party) Unfractal(m);
                    foreach (var (a, b, r) in spots) PathTime.MoveTo(a, b, r);
                    LocationTransfer.QueuedTransfer = null;
                    dest.Explored = ex0; Me.PathOfEtherealityLevel = lv; Me.Energy = e0; Me.PathDailyUses.Remove("crossing");
                    CrossingScreen.Close();
                }
            });

            Test("paths: walking off the district edge still leaves to the travel map and unloads (LocationTransfer)", () =>
            {
                Need(W.GameMode == "chronicle", "not a chronicle game");
                var party = W.GamePlayerAssociation.ActiveParty.Architects;
                Need(party.All(a => a.IsAlive && a.PartyActive && !Fractal.IsFractal(a)), "party not all alive, active and present");
                var me = Me; var home = me.Block; var homeRoom = me.Room; var dist = me.District; var loc = me.Location;
                var snap = PartySnap.Take();
                var spots = party.Select(a => (a, a.Block, a.Room)).ToList();
                var edge = dist.DistrictMap.FirstOrDefault(b => b != null && b.Z == 0);
                Need(edge != null, "no edge block");
                bool left = false;
                try
                {
                    foreach (var m in party) { PathTime.MoveTo(m, edge, null); m.TryingToTravel = true; m.YLevelInFeet = 0; }
                    me.CurrentlyMovingPlace = "north";
                    me.Move("north");
                    left = !dist.IsLoaded;
                    Expect(left, "the district is still loaded");
                    Expect(Game1.StateToSwitchTo == "travelmenu" || (Game1.StateToSwitchTo == "savinggame" && Game1.StateToSwitchToAfterSave == "travelmenu"), $"not on the way to the travel map ({Game1.StateToSwitchTo} / {Game1.StateToSwitchToAfterSave})");
                    Expect(party.All(m => m.Energy == m.MaxEnergy && m.CurrentlyMovingPlace == "none"), "the leave sequence didn't run on the party");
                    Expect(loc.Explored, "the location wasn't marked explored");
                }
                finally
                {
                    if (left)
                    {
                        ArriveAt(loc, dist, home, homeRoom);
                    }
                    snap.Restore();
                    foreach (var (a, b, r) in spots) PathTime.MoveTo(a, b, r);
                    foreach (var m in party) m.TryingToTravel = false;
                }
                Expect(dist.IsLoaded && me.Block == home && me.Room == homeRoom, "couldn't come back after the test");
            });

            Test("paths: TransferParty unloads the old district, loads the new one, lands the party where asked", () =>
            {
                Need(W.GameMode == "chronicle", "not a chronicle game");
                var party = W.GamePlayerAssociation.ActiveParty.Architects;
                Need(party.All(a => a.IsAlive && !Fractal.IsFractal(a)), "party not all alive and present");
                var me = Me; var home = me.Block; var homeRoom = me.Room; var dist = me.District; var loc = me.Location;
                var snap = PartySnap.Take();
                var spots = party.Select(a => (a, a.Block, a.Room)).ToList();
                // the nearest other location (one with a building, if any has one before it's loaded)
                var dest = W.AllLocations.Where(l => l != null && l != loc && l.Districts.Count > 0 && l.Districts[0].DistrictMap.Count == 49)
                    .OrderBy(l => l.Districts[0].DistrictMap.Any(b => b.Structures.Any(x => x.Rooms.Count > 0)) ? 0 : 1)
                    .ThenBy(l => System.Math.Abs(l.X - loc.X) + System.Math.Abs(l.Z - loc.Z)).ThenBy(l => l.ID).FirstOrDefault();
                Need(dest != null, "no other location");
                var d = dest.Districts[0];
                var s = d.DistrictMap.SelectMany(b => b.Structures).FirstOrDefault(x => x.Rooms.Count > 0);
                var room = s?.Rooms[0];
                var block = s?.Block ?? d.DistrictMap[24];   // a building's room, else the middle block
                bool away = false;
                try
                {
                    LocationTransfer.TransferParty(dest, d, block, s, room, "test");
                    away = true;
                    Expect(!dist.IsLoaded, "the old district is still loaded");
                    Expect(Game1.StateToSwitchTo == "switchtotravelexposition" || (Game1.StateToSwitchTo == "savinggame" && Game1.StateToSwitchToAfterSave == "switchtotravelexposition"), $"not on the way to the arrival ({Game1.StateToSwitchTo})");
                    Expect(LocationTransfer.Busy, "the turn loop isn't held during the transfer");
                    LocationTransfer.Arrive();   // the state the switch lands on
                    Expect(d.IsLoaded && !dist.IsLoaded, $"new district loaded {d.IsLoaded}, old {dist.IsLoaded}");
                    Expect(party.All(m => m.Location == dest && m.District == d && m.Room == room && m.Block == block && (room != null ? room.Architects : block.Architects).Contains(m)), $"the party isn't where asked ({(room != null ? "a room" : "a block")})");
                    Expect(party.All(m => Game1.LoadedArchitects.Contains(m)), "the party isn't loaded");
                    Expect(!LocationTransfer.Busy && LocationTransfer.PendingArrival == null, "the transfer didn't finish");
                    Expect(Game1.Exposition.Any(t => (t.Data ?? "").Contains(dest.Name)), "no arrival text");
                }
                finally
                {
                    if (away)
                    {
                        LocationTransfer.TransferParty(loc, dist, home, homeRoom?.Structure, homeRoom, "test");
                        LocationTransfer.Arrive();
                    }
                    snap.Restore();
                    foreach (var (a, b, r) in spots) PathTime.MoveTo(a, b, r);
                }
                Expect(dist.IsLoaded && !d.IsLoaded && me.Block == home && me.Room == homeRoom, "couldn't come back after the test");
            });
        }
    }

    // Path rework P5 (Docs/path-impl-specs.md): Path of Void
    public static partial class UnitTests
    {
        static void ClearVoid(Architect a)
        {
            foreach (var v in PathVoid.VoidsOf(a)) PathVoid.Close(v, spill: false);
            a.VoidItems?.Clear(); a.VoidCharges?.Clear(); a.VoidHeldIds?.Clear(); a.VoidOrder?.Clear();
        }

        static void P5Tests()
        {
            Test("paths: a void opens where you stand, holds what you put in, and can't be picked up or swept away", () =>
            {
                int lv = Me.PathOfVoidLevel; decimal e0 = Me.Energy;
                Object knife = null;
                try
                {
                    Me.PathOfVoidLevel = 2; Me.Energy = 100;
                    Expect(Game1.ItemIndex.ContainsKey("void"), "no item sheet cell for the void");
                    Run("open_void");
                    var v = PathVoid.VoidHere(Me);
                    Need(v != null, "no void opened");
                    var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                    Expect(floor.Contains(v) && v.VoidOwnerId == Me.ID && Me.Energy == 100 - PathVoid.OpenCost, $"void not on the floor / energy {Me.Energy}");
                    Expect(v.VoidExpiresCycle == W.Cycle + PathVoid.Lifetime || v.VoidExpiresCycle > W.Cycle, "a LVL 2 void doesn't expire");
                    knife = Item("knife");
                    Run("put_in_void", knife);
                    Expect(Me.VoidItems.Contains(knife) && !Me.Inventory.Contains(knife) && !floor.Contains(knife), "the knife didn't go into the void");
                    Expect(Candidates("void_store").Contains(knife), "the take list doesn't offer the stored knife");
                    // "pick up void" and "take void" are refused; so is any sweep that deletes it
                    Run("pick_up_item", v);
                    Run("take_item_from", knife, v);   // rerouted: takes the knife back out of the void
                    Expect(floor.Contains(v) && !Me.Inventory.Contains(v), "the void was picked up");
                    Expect(Me.Inventory.Contains(knife) && !Me.VoidItems.Contains(knife), "take X from void didn't hand the knife back");
                    v.Delete();
                    Expect(Entity.EntityGetOrNull<Object>(v.ID) == v && floor.Contains(v), "a Delete() sweep removed the void");
                    // opening a second one before The Deep closes the first
                    Me.Energy = 100;
                    var other = Me.Block.District.DistrictMap.FirstOrDefault(b => b != null && b != Me.Block);
                    Need(other != null, "no second block");
                    var (b0, r0) = (Me.Block, Me.Room);
                    PathTime.MoveTo(Me, other, null);
                    Run("open_void");
                    PathTime.MoveTo(Me, b0, r0);
                    Expect(PathVoid.VoidsOf(Me).Count == 1 && Entity.EntityGetOrNull<Object>(v.ID) == null && !floor.Contains(v), "the old void stayed open");
                }
                finally
                {
                    ClearVoid(Me);
                    if (knife != null)
                    {
                        Me.Inventory.Remove(knife);
                    }
                    Me.PathOfVoidLevel = lv; Me.Energy = e0;
                }
            });

            Test("paths: a void eats ~EatPercent (30%) of what's aimed at its owner (seeded), spells too, and melee never asks", () =>
            {
                var npc = OtherLoaded();
                int lv = Me.PathOfVoidLevel; decimal e0 = Me.Energy; var rnd0 = W.rnd;
                try
                {
                    Me.PathOfVoidLevel = 2; Me.Energy = 100;
                    Need(PathVoid.Open(Me), "couldn't open a void");
                    W.rnd = new SerializableRandom(501);
                    int eaten = Enumerable.Range(0, 500).Count(_ => PathVoid.TryEat(Me, "ability", "thunderstrike", npc, null));
                    Expect(System.Math.Abs(eaten - 5 * PathVoid.EatPercent) <= 30, $"{eaten}/500 eaten (want ~{5 * PathVoid.EatPercent})");
                    Expect(Me.VoidCharges.Count == eaten && Me.VoidOrder.Count == eaten, "eaten things weren't all stored");
                    // no void where the target stands: nothing is rolled
                    ClearVoid(Me);
                    W.rnd = new SerializableRandom(9); int before = W.rnd.Next(1000);
                    W.rnd = new SerializableRandom(9); PathVoid.TryEat(Me, "spell", "flash flame", npc, null);
                    Expect(W.rnd.Next(1000) == before, "rolled dice for a target with no void here");
                }
                finally { W.rnd = rnd0; ClearVoid(Me); Me.PathOfVoidLevel = lv; Me.Energy = e0; }
            });

            Test("paths: a non-projectile spell (flash flame) is swallowed, and eject re-casts it free", () =>
            {
                var npc = OtherLoaded();
                var (nb, nr) = (npc.Block, npc.Room);
                int lv = Me.PathOfVoidLevel, nlv = npc.PathOfVoidLevel; decimal e0 = Me.Energy, ne0 = npc.Energy; int cd0 = Me.CooldownCycles;
                var parts = npc.BodyParts.Select(bp => (bp, bp.Integrity)).ToList(); int fire0 = npc.FireSeconds; decimal bleed0 = npc.Bleeding;
                var (m0, o0) = (Me.MainHeldObject, Me.OffHeldObject);
                try
                {
                    if (npc.Block != Me.Block || npc.Room != Me.Room)
                    {
                        PathTime.MoveTo(npc, Me.Block, Me.Room);
                    }
                    Me.PinDistance(npc);
                    // npc owns a void; Me casts flash flame at them until it's swallowed
                    npc.PathOfVoidLevel = 2; npc.Energy = 100;
                    Need(PathVoid.Open(npc), "npc couldn't open a void");
                    bool swallowed = false;
                    for (int i = 0; i < 60 && !swallowed; i++)
                    {
                        Me.Energy = 100;
                        Me.CastSpell("flash flame", new EntityList<Entity>() { npc });
                        swallowed = npc.VoidCharges?.Contains("spell:flash flame") == true;
                        foreach (var (bp, integ) in parts) bp.Integrity = integ;
                        npc.FireSeconds = fire0; npc.Energy = 100; npc.Bleeding = bleed0;
                    }
                    Expect(swallowed, "60 flash flames and the void never swallowed one");
                    ClearVoid(npc);

                    // eject: Me's void spits a stored flash flame back out, as Me's, for the eject's cost only
                    Me.PathOfVoidLevel = 4; Me.Energy = 100;
                    Need(PathVoid.Open(Me), "couldn't open a void");
                    Me.VoidCharges.Add("spell:flash flame"); Me.VoidOrder.Add("spell:flash flame");
                    Me.Energy = 100;
                    var said = Run("eject", npc);
                    Expect(Said(said, "spits") && !Me.VoidCharges.Contains("spell:flash flame") && Me.VoidOrder.Count == 0, "the stored spell wasn't ejected");
                    Expect(Me.Energy == 100 - PathVoid.EjectCost, $"energy {Me.Energy} (want 100 - {PathVoid.EjectCost}: the spell itself costs nothing)");
                    // a stored item flies out like a throw, its weight its force
                    var rock = Item("stone");
                    PathVoid.Put(Me, new List<Entity> { rock });
                    Me.Energy = 100;
                    Run("eject", npc);
                    var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                    Expect(!Me.VoidItems.Contains(rock) && rock.Thrower == Me && rock.VoidEjected && rock.AirborneTarget != null && floor.Contains(rock), "the stored stone wasn't thrown out");
                    floor.Remove(rock); rock.AirborneTarget = null;
                }
                finally
                {
                    Me.UnpinDistance(npc);
                    ClearVoid(Me); ClearVoid(npc);
                    foreach (var (bp, integ) in parts) bp.Integrity = integ;
                    npc.FireSeconds = fire0; npc.Bleeding = bleed0; npc.Energy = ne0; npc.PathOfVoidLevel = nlv;
                    PathTime.MoveTo(npc, nb, nr);
                    Me.MainHeldObject = m0; Me.OffHeldObject = o0;
                    Me.PathOfVoidLevel = lv; Me.Energy = e0; Me.CooldownCycles = cd0;
                }
            });

            Test("paths: devour a weakened foe; disgorge leaves them prone and unconscious 200 cycles", () =>
            {
                var npc = OtherLoaded();
                var (nb, nr) = (npc.Block, npc.Room);
                int lv = Me.PathOfVoidLevel, str = Me.Strength; decimal e0 = Me.Energy, ne0 = npc.Energy; int uc0 = npc.UnconsciousCycles; bool g0 = npc.OnGround;
                try
                {
                    if (npc.Block != Me.Block || npc.Room != Me.Room)
                    {
                        PathTime.MoveTo(npc, Me.Block, Me.Room);
                    }
                    // the contest is won whatever the target
                    Me.PathOfVoidLevel = 6; Me.Energy = 100; Me.Strength = System.Math.Max(200, npc.Strength + npc.Endurance - System.Math.Max(0, Me.Endurance) + 21);
                    Need(PathVoid.Open(Me), "couldn't open a void");
                    npc.Energy = npc.MaxEnergy;
                    var said = Run("devour", npc);
                    Expect(!Fractal.IsFractal(npc) && (Said(said, "too strong") || Said(said, "weaken them first")), "devoured someone at full strength");
                    npc.Energy = npc.MaxEnergy * 0.2m;
                    Run("devour", npc);
                    Expect(Fractal.IsFractal(npc) && npc.HeldByVoidOwnerId == Me.ID && PathVoid.Held(Me).Contains(npc), "not devoured");
                    Expect(Fractal.State(npc) == Fractal.States.Returning, $"a devoured creature is {Fractal.State(npc)} (the owner can disgorge them)");
                    Expect(Candidates("void_held").Contains(npc), "the disgorge list doesn't offer them");
                    Run("disgorge", npc);
                    Expect(!Fractal.IsFractal(npc) && npc.HeldByVoidOwnerId == 0 && npc.Block == Me.Block && npc.Room == Me.Room
                        && (Me.Room != null ? Me.Room.Architects : Me.Block.Architects).Contains(npc) && Game1.LoadedArchitects.Contains(npc), "not disgorged beside you");
                    Expect(npc.OnGround && npc.UnconsciousCycles >= 200, $"disgorged: prone {npc.OnGround}, unconscious {npc.UnconsciousCycles}");
                    Expect(Me.Energy == 100 - PathVoid.OpenCost - PathVoid.DevourCost - PathVoid.DisgorgeCost, $"energy {Me.Energy} (want 100 - {PathVoid.OpenCost} open - {PathVoid.DevourCost} devour - {PathVoid.DisgorgeCost} disgorge)");
                }
                finally
                {
                    Unfractal(npc); npc.HeldByVoidOwnerId = 0; ClearVoid(Me);
                    PathTime.MoveTo(npc, nb, nr);
                    npc.Energy = ne0; npc.UnconsciousCycles = uc0; npc.OnGround = g0;
                    Me.PathOfVoidLevel = lv; Me.Strength = str; Me.Energy = e0;
                }
            });

            Test("paths: a void survives its district's unload + load; The Deep travels to another void's room (full unload/load)", () =>
            {
                Need(W.GameMode == "chronicle", "not a chronicle game");
                var party = W.GamePlayerAssociation.ActiveParty.Architects;
                Need(party.All(a => a.IsAlive && !Fractal.IsFractal(a)), "party not all alive and present");
                var me = Me; var home = me.Block; var homeRoom = me.Room; var dist = me.District; var loc = me.Location;
                var snap = PartySnap.Take();
                var spots = party.Select(a => (a, a.Block, a.Room)).ToList();
                int lv = me.PathOfVoidLevel;
                var dest = W.AllLocations.Where(l => l != null && l != loc && l.Districts.Count > 0 && l.Districts[0].DistrictMap.Count == 49)
                    .OrderBy(l => l.Districts[0].DistrictMap.Any(b => b.Structures.Any(x => x.Rooms.Count > 0)) ? 0 : 1)
                    .ThenBy(l => System.Math.Abs(l.X - loc.X) + System.Math.Abs(l.Z - loc.Z)).ThenBy(l => l.ID).FirstOrDefault();
                Need(dest != null, "no other location");
                var d = dest.Districts[0];
                var s = d.DistrictMap.SelectMany(b => b.Structures).FirstOrDefault(x => x.Rooms.Count > 0);
                var room = s?.Rooms[0];
                var block = s?.Block ?? d.DistrictMap[24];
                Object knife = null;
                try
                {
                    me.PathOfVoidLevel = 8; me.Energy = me.MaxEnergy;
                    Need(PathVoid.Open(me), "couldn't open the home void");
                    var A = PathVoid.VoidHere(me);
                    Expect(A.VoidExpiresCycle == 0, "a Deep void isn't permanent");
                    var homeFloor = A.Room != null ? A.Room.Objects : A.Block.Objects;
                    knife = Item("knife");
                    PathVoid.Put(me, new List<Entity> { knife });

                    LocationTransfer.TransferParty(dest, d, block, s, room, "test");
                    LocationTransfer.Arrive();
                    Expect(!dist.IsLoaded && d.IsLoaded, "the transfer didn't swap districts");
                    Expect(Entity.EntityGetOrNull<Object>(A.ID) == A && homeFloor.Contains(A) && me.VoidItems.Contains(knife), "the home void (or its store) was lost when its district unloaded");
                    me.Energy = me.MaxEnergy;
                    Need(PathVoid.Open(me), "couldn't open the far void");
                    var B = PathVoid.VoidHere(me);
                    Expect(B.Room == room && PathVoid.VoidsOf(me).Count == 2, "the far void isn't in the arrival room / the home void closed");

                    // home again: the void lies where it was left, with the store
                    LocationTransfer.TransferParty(loc, dist, PathVoid.BlockOf(A), A.Room?.Structure, A.Room, "test");
                    LocationTransfer.Arrive();
                    Expect(dist.IsLoaded && !d.IsLoaded && homeFloor.Contains(A) && PathVoid.VoidHere(me) == A && me.VoidItems.Contains(knife), "the home void didn't survive unload + load in place");
                    var bFloor = B.Room != null ? B.Room.Objects : B.Block.Objects;
                    Expect(Entity.EntityGetOrNull<Object>(B.ID) == B && bFloor.Contains(B), "the far void was lost when its district unloaded");

                    // the Deep
                    me.Energy = me.MaxEnergy;
                    Expect(PathVoid.Destinations(me).SequenceEqual(new[] { B }), "the void list isn't just the far void");
                    Expect(PathVoid.Travel(me, B), "void travel refused");
                    Expect(LocationTransfer.QueuedTransfer != null && dist.IsLoaded, "the transfer didn't wait for the turn loop's safe point");
                    Expect(LocationTransfer.HoldTurnLoop() && !dist.IsLoaded, "the safe point didn't leave / unload");
                    LocationTransfer.Arrive();
                    Expect(d.IsLoaded && !dist.IsLoaded, $"new district loaded {d.IsLoaded}, old {dist.IsLoaded}");
                    Expect(me.Location == dest && me.Block == PathVoid.BlockOf(B) && me.Room == B.Room && (B.Room != null ? B.Room.Architects : B.Block.Architects).Contains(me), "not at the far void");
                    Expect(Game1.Exposition.Any(t => (t.Data ?? "").Contains("void")), "no void arrival text");
                }
                finally
                {
                    LocationTransfer.QueuedTransfer = null;
                    if (me.District != dist || !dist.IsLoaded)
                    {
                        LocationTransfer.TransferParty(loc, dist, home, homeRoom?.Structure, homeRoom, "test");
                        LocationTransfer.Arrive();
                    }
                    ClearVoid(me);
                    if (knife != null)
                    {
                        me.Inventory.Remove(knife);
                    }
                    me.PathOfVoidLevel = lv;
                    snap.Restore();
                    foreach (var (a, b, r) in spots) PathTime.MoveTo(a, b, r);
                }
                Expect(dist.IsLoaded && !d.IsLoaded && me.Block == home && me.Room == homeRoom, "couldn't come back after the test");
            });

            Test("paths: while the Phase / crossing / void list is up, typed commands are blocked", () =>
            {
                try
                {
                    Expect(!PhaseScreen.AnyModalOpen(Me), "a modal is open before the test");
                    CrossingScreen.Open(Me);
                    Expect(PhaseScreen.AnyModalOpen(Me), "the crossing list doesn't block typing");
                    CrossingScreen.Close();
                    VoidScreen.Open(Me);
                    Expect(PhaseScreen.AnyModalOpen(Me), "the void list doesn't block typing");
                }
                finally { CrossingScreen.Close(); VoidScreen.Close(); }
            });
        }
    }
}
