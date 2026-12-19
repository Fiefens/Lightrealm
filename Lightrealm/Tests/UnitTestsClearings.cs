using System;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void ClearingTests()
        {
            Test("clearings: by every first settlement, near big ones, on open land; placing again adds none", () =>
            {
                int made = Clearings.Place(W);
                var all = W.AllLocations.Where(Clearings.Is).ToList();
                Need(all.Count > 0, "no clearings (no room near any settlement?)");
                int D(Location a, Location b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));
                var first = W.Civilizations.Select(c => W.WorldMap[c.StartX + c.StartZ * W.Width].Location)
                    .Where(l => l != null && W.SettlementTypes.Contains(l.Type)).Distinct().ToList();
                int firstOk = first.Count(t => all.Any(c => D(c, t) <= 2));
                Expect(firstOk >= first.Count * 0.8, $"only {firstOk} of {first.Count} first settlements have a clearing within 2 tiles");
                var big = W.AllLocations.Where(l => l != null && (l.Type == "town" || l.Type == "city")).ToList();
                int bigOk = big.Count(t => all.Count(c => D(c, t) <= 3) >= (t.Type == "city" ? 2 : 1));
                Expect(bigOk >= big.Count * 0.8, $"only {bigOk} of {big.Count} towns/cities have their clearings");
                foreach (var c in all)
                {
                    var r = W.WorldMap[c.X + c.Z * W.Width];
                    Expect(r.Location == c, $"{c.Name} isn't on its tile");
                    Expect(r.Biome != "ocean" && r.Biome != "void", $"{c.Name} is on {r.Biome}");
                    Expect(c.Districts.Count == 1 && c.AllStructures.Count == 0, $"{c.Name} has {c.Districts.Count} districts, {c.AllStructures.Count} structures");
                }
                Expect(Clearings.Place(W) == 0, "placing again made more");
                Expect(W.ClearingsLive || made > 0, "history ended without switching on the live top-up");
                _log.AppendLine($"INFO clearings: {all.Count} ({first.Count} first settlements, {big.Count} towns/cities, made {made} now); kinds beast/merc/empty = {all.Count(c => c.ClearingKind == 0)}/{all.Count(c => c.ClearingKind == 1)}/{all.Count(c => c.ClearingKind == 2)}");
            });

            Test("clearings: the camp has a potion and loot, and its holder is weak", () =>
            {
                var all = W.AllLocations.Where(Clearings.Is).ToList();
                Need(all.Count > 0, "no clearings");
                foreach (int kind in new[] { 0, 1, 2 })
                {
                    var c = all.FirstOrDefault(x => x.ClearingKind == kind && x.ClearingState == 0);
                    if (c == null)
                    {
                        continue;
                    }
                    var d = c.Districts[0];
                    Clearings.Ensure(d);
                    Expect(c.ClearingState == 1, "not set up");
                    var camp = Clearings.CampBlock(d);
                    var chest = camp.Objects.FirstOrDefault(o => o.Type == "chest");
                    Expect(chest != null && chest.ContainedObjects.Any(Potion.Is), "no chest with a potion");
                    Expect(chest.ContainedObjects.Count > 1, "the chest holds only the potion");
                    var holders = d.DistrictArchitects.Where(a => a.HomeLocation == c).ToList();
                    if (kind == 2)
                    {
                        Expect(holders.Count == 0, $"an empty clearing has {holders.Count} people");
                    }
                    else
                    {
                        Expect(holders.Count == 1, $"kind {kind}: {holders.Count} holders");
                        var h = holders[0];
                        Expect(h.Level <= 1 && h.OppositionTags.Contains("intruders"), $"holder level {h.Level}, tags {string.Join(",", h.OppositionTags)}");
                        if (kind == 1)
                        {
                            Expect(h.QuickYield && Surrender.Threshold(h) > 0.5 && Surrender.OfferChance(h, Me) >= 90, "the mercenary doesn't give up quickly");
                        }
                    }
                    int objs = camp.Objects.Count;
                    Clearings.Ensure(d);
                    Expect(camp.Objects.Count == objs, "a second load set the camp up again");
                }
            });

            Test("clearings: standing at an unheld camp claims it and gives the first level", () =>
            {
                var c = W.AllLocations.FirstOrDefault(x => Clearings.Is(x) && x.ClearingState == 1 && x.ClearingKind != 2)
                        ?? W.AllLocations.FirstOrDefault(x => Clearings.Is(x) && x.ClearingState == 0 && x.ClearingKind != 2);
                Need(c != null, "no held clearing");
                var d = c.Districts[0];
                Clearings.Ensure(d);
                var camp = Clearings.CampBlock(d);
                var holder = d.DistrictArchitects.First(a => a.HomeLocation == c);
                var (loc, dist, block, room, level, spend, loaded) = (Me.Location, Me.District, Me.Block, Me.Room, Me.Level, Me.SpendableLevels, d.IsLoaded);
                try
                {
                    Me.Location = c; Me.District = d; Me.Block = camp; Me.Room = null; Me.Level = 0; d.IsLoaded = true;
                    Clearings.Tick();
                    Expect(c.ClearingState == 1, "claimed while its holder still stands");
                    holder.IsAlive = false;
                    Clearings.Tick();
                    Expect(c.ClearingState == 2, "not claimed with its holder dead");
                    Expect(Me.Level == 1, $"level {Me.Level} after claiming");
                    Me.Level = 3;
                    c.ClearingState = 1;
                    Clearings.Tick();
                    Expect(Me.Level == 3, "a second claim gave a level past the first");
                }
                finally
                {
                    holder.IsAlive = true;
                    Me.Location = loc; Me.District = dist; Me.Block = block; Me.Room = room; Me.Level = level; Me.SpendableLevels = spend; d.IsLoaded = loaded;
                }
            });

            Test("potions: drinking one powers you until you leave the district, without a healing strike", () =>
            {
                Need(Me.District != null, "player has no district");
                var p = Potion.Make(W, "potion of might");
                Me.Inventory.Add(p);
                int strikes = Me.HealStrikes;
                Run("consume", p);
                Expect(!Me.Inventory.Contains(p), "the potion is still in the pack");
                Expect(Me.HealStrikes == strikes, "it counted as a healing item");
                Expect(Me.PotionEffects.Contains("potion of might") && Me.PotionDistrictId == Me.District.ID, "no effect recorded");
                Me.ExtraAttackPowerPercentage = 1.0;
                Potion.Apply(Me);
                Expect(Math.Abs(Me.ExtraAttackPowerPercentage - 1.25) < 1e-9, $"attack power x{Me.ExtraAttackPowerPercentage}");
                Me.PotionDistrictId = -5;   // as if in another district now
                Me.ExtraAttackPowerPercentage = 1.0;
                Potion.Apply(Me);
                Expect(Me.PotionEffects.Count == 0 && Me.ExtraAttackPowerPercentage == 1.0, "it lasted past the district");
                foreach (var k in Potion.Kinds)
                {
                    var o = Potion.Make(W, k);
                    Expect(o.IsConsumable && o.Description.Contains("until you leave the district") && Game1.ItemIndex.ContainsKey(k), $"{k} isn't set up as an item");
                }
            });

            Test("surrender: at an early place they demand it; yielding drops all gear, they stand down; picking up breaks it", () =>
            {
                Need(Me.Block != null && Me.District != null, "player isn't on a block");
                var early = W.AllLocations.FirstOrDefault(Clearings.Is);
                Need(early != null, "no clearing to stand in for an early place");
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                npc.Name = W.GenerateUniqueArchitectName(npc);
                npc.PopulateSelf(true);
                var here = Me.Room != null ? Me.Room.Architects : Me.Block.Architects;
                here.Add(npc); npc.Block = Me.Block; npc.Room = Me.Room;
                var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                var sword = new Object(null, "shortsword", new EntityList<Material> { W.Metals[0] }, null);
                var spare = new Object(null, "helmet", new EntityList<Material> { W.Metals[0] }, null);
                var worn = new Object(null, "chestplate", new EntityList<Material> { W.Metals[0] }, null);
                var oldMain = Me.MainHeldObject; Me.MainHeldObject = sword;
                Me.Inventory.Add(spare); Me.Clothing.Add(worn);
                if (oldMain != null)
                {
                    Me.Inventory.Add(oldMain);
                }
                decimal energy = Me.Energy;
                try
                {
                    npc.Location = early;   // (what makes it an early place)
                    Me.Energy = Me.MaxEnergy * 0.2m;
                    npc.Energy = npc.MaxEnergy;
                    npc.TargetArchitect = Me; npc.Task = "killtarget"; npc.CombatCycles = 100;
                    Me.MessagesNotRespondedTo.Clear();
                    for (int i = 0; i < 40 && !Me.MessagesNotRespondedTo.Any(m => m.MessageID == "demand_surrender"); i++)
                    {
                        npc.DemandedSurrenderOf.Clear();
                        Surrender.MaybeDemand(npc);
                    }
                    Expect(Me.MessagesNotRespondedTo.Any(m => m.MessageID == "demand_surrender"), "no demand to surrender reached the player in 40 tries");
                    npc.DemandedSurrenderOf.Clear();
                    npc.Location = Me.Location;
                    Surrender.MaybeDemand(npc);
                    Expect(npc.DemandedSurrenderOf.Count == 0, "someone outside an early place demanded it");
                    npc.Location = early;

                    Game1.MessageWorldEdit(npc, Me, "demand_surrender", new EntityList<Entity>(), Loc.En("game1.i_yield"), new EntityList<Location>(), new EntityList<Architect>());
                    Expect(Me.MainHeldObject == null || !Me.MainHeldObject.IsWeapon, "still holding a weapon");
                    Expect(!Me.Inventory.Any(o => o.IsWeapon || o.Type == "helmet"), "weapons or armour still carried");
                    Expect(!Me.Clothing.Contains(worn), "armour still worn");
                    Expect(floor.Contains(sword) && floor.Contains(spare) && floor.Contains(worn), "the gear isn't on the floor");
                    Expect(npc.ArchitectsWhoSurrenderedToMe.Contains(Me) && Me.ArchitectsWhoISurrenderedTo.Contains(npc), "the surrender isn't recorded both ways");
                    Expect(npc.TargetArchitect != Me && !CombatBrain.Candidate(npc, Me, false), "they still mean to fight");

                    Surrender.BrokeTerms(Me);
                    Expect(!npc.ArchitectsWhoSurrenderedToMe.Contains(Me) && npc.TargetArchitect == Me && npc.GetOpinion(Me) < -200, "picking something up in front of them didn't break the terms");

                    Surrender.Yield(Me, npc);
                    Surrender.LeftPlace(early);
                    Expect(!npc.ArchitectsWhoSurrenderedToMe.Contains(Me) && !Me.ArchitectsWhoISurrenderedTo.Contains(npc), "leaving didn't end the surrender");
                }
                finally
                {
                    foreach (var o in new[] { sword, spare, worn, oldMain }) if (o != null) { floor.Remove(o); Me.Inventory.Remove(o); Me.Clothing.Remove(o); }
                    if (Me.MainHeldObject == sword)
                    {
                        Me.MainHeldObject = null;
                    }
                    if (oldMain != null && Me.MainHeldObject == null)
                    {
                        Me.MainHeldObject = oldMain;
                    }
                    Me.Energy = energy;
                    Me.MessagesNotRespondedTo.Clear();
                    Me.ArchitectsWhoISurrenderedTo.Remove(npc); Me.ArchitectsWhoSurrenderedToMe.Remove(npc);
                    npc.TargetArchitect = null; npc.Task = ""; npc.IsAlive = false;
                    here.Remove(npc); npc.Block = null; npc.Room = null;
                    Me.District.DistrictArchitects.Remove(npc); Game1.LoadedArchitects.Remove(npc);
                }
            });

            Test("clearings: threat: a level 2 clearing is no worse than Deadly for a level 1; a level 7 holder makes it Deadly or worse", () =>
            {
                var c = W.AllLocations.FirstOrDefault(x => Clearings.Is(x) && x.Districts[0].DistrictArchitects.Any(a => a.IsAlive && a.HomeLocation == x));
                Need(c != null, "no held clearing");
                var holder = c.Districts[0].DistrictArchitects.First(a => a.IsAlive && a.HomeLocation == c);
                int lv = holder.Level, mine = Me.Level;
                try
                {
                    Me.Level = 1; holder.Level = 2;
                    Expect(Threat.LocationLevel(c) >= 2 && Threat.Assess(c) < ThreatTier.Beyond, $"level {Threat.LocationLevel(c)} vs party 1 read as {Threat.Assess(c)}");
                    holder.Level = 7;
                    Expect(Threat.Dangerous(c), $"a level 7 holder vs a level 1 party read as {Threat.Assess(c)}");
                }
                finally { holder.Level = lv; Me.Level = mine; }
            });

            Test("clearings: the world keeps turning with them in it", () =>
            {
                Need(W.AllLocations.Any(Clearings.Is), "no clearings");
                for (int i = 0; i < 3; i++) W.ProgressDays(1, true);
                Expect(W.AllLocations.Any(Clearings.Is), "the clearings vanished");
            });
        }
    }
}
