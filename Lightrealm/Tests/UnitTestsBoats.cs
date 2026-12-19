using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static Party PP => W.GamePlayerAssociation.ActiveParty;
        static bool Wet(Block b) => b != null && (b.Biome == "ocean" || b.Biome == "water");

        static (Location L, District D, Action Restore) Coast()
        {
            var here = Me.Location;
            var cove = W.AllLocations.Where(l => l != null && l != here && l.Type == "cove" && l.Districts.Count > 0
                                                 && l.Districts[0].DistrictMap.Any(Wet) && l.Districts[0].DistrictMap.Any(b => !Wet(b)))
                                     .OrderBy(l => l.ID).FirstOrDefault();
            if (cove != null)
            {
                return (cove, cove.Districts[0], () => { });
            }
            var l = W.AllLocations.Where(x => x != null && x != here && x.Districts.Count > 0 && x.Districts[0].DistrictMap.Count == 49 && !x.Districts[0].IsLoaded)
                                  .OrderBy(x => Math.Abs(x.X - here.X) + Math.Abs(x.Z - here.Z)).ThenBy(x => x.ID).First();
            var d = l.Districts[0];
            var was = d.DistrictMap.Select(b => b.Biome).ToList();
            foreach (var b in d.DistrictMap.Where(b => b.X >= 4)) b.Biome = "ocean";
            return (l, d, () => { for (int i = 0; i < 49; i++) d.DistrictMap[i].Biome = was[i]; });
        }

        static void SailInto(Location l, District d, Block arrival)
        {
            PP.Vessel = new Vessel { Active = true, X = l.X, Z = l.Z };
            LocationTransfer.TransferParty(l, d, arrival, null, null, "test");
            LocationTransfer.Arrive();
            ResetState();
        }

        static void StepTo(Architect a, Block to)
        {
            int dx = Math.Sign(to.X - a.Block.X), dz = Math.Sign(to.Z - a.Block.Z);
            string dir = (dz < 0 ? "north" : dz > 0 ? "south" : "") + (dx > 0 ? "east" : dx < 0 ? "west" : "");
            a.CombatCycles = 0; a.CurrentlyMovingPlace = "none"; a.CooldownCycles = 0;
            a.Move(dir); a.Move(dir);
        }

        static Block Next(Block b, Func<Block, bool> ok) => b.District.DistrictMap
            .Where(n => n != b && Math.Max(Math.Abs(n.X - b.X), Math.Abs(n.Z - b.Z)) == 1 && ok(n)).OrderBy(n => n.Z * 7 + n.X).FirstOrDefault();

        static bool _inFrames;

        static void Frames(int updates = 0)
        {
            _inFrames = true;
            ResetState();
            var gt = new GameTime(TimeSpan.FromSeconds(_frames / 60.0), TimeSpan.FromSeconds(1 / 60.0));
            var draw = typeof(Game1).GetMethod("Draw", BindingFlags.NonPublic | BindingFlags.Instance);
            var update = typeof(Game1).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
            try
            {
                for (int i = 0; i < updates; i++) { update.Invoke(_game, new object[] { gt }); ResetState(); }
                draw.Invoke(_game, new object[] { gt });
            }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
            finally { ResetState(); _inFrames = false; }
        }

        static void DrawWith(Action<SpriteBatch, Texture2D> body)
        {
            var gd = _game.GraphicsDevice;
            using var sb = new SpriteBatch(gd);
            using var tex = new Texture2D(gd, 1, 1);
            tex.SetData(new[] { Color.White });
            sb.Begin();
            try { body(sb, tex); } finally { sb.End(); }
        }

        static void AtSea(string name, Action<Location, District> body)
        {
            Test(name, () =>
            {
                Need(W.GameMode == "chronicle", "not a chronicle game");
                Need(PP.Architects.All(a => a.IsAlive && !Fractal.IsFractal(a)), "party not all alive and present");
                var me = Me; var home = me.Block; var homeRoom = me.Room; var dist = me.District; var loc = me.Location;
                var v0 = PP.Vessel; int cx = PP.MapCursorX, cz = PP.MapCursorZ;
                var snap = PartySnap.Take();
                var spots = PP.Architects.Select(a => (a, a.Block, a.Room)).ToList();
                var (l, d, restore) = Coast();
                try { body(l, d); }
                finally
                {
                    if (me.District != dist || !dist.IsLoaded)
                    {
                        LocationTransfer.TransferParty(loc, dist, home, homeRoom?.Structure, homeRoom, "test");
                        LocationTransfer.Arrive();
                    }
                    restore();
                    snap.Restore();
                    foreach (var (a, b, r) in spots) PathTime.MoveTo(a, b, r);
                    PP.Vessel = v0; PP.MapCursorX = cx; PP.MapCursorZ = cz;
                    ResetState();
                }
            });
        }

        static void BoatTests()
        {
            AtSea("boats: arriving by sea onto water, the party is aboard and the boat is where they are", (l, d) =>
            {
                var water = d.DistrictMap.Where(Wet).OrderBy(b => b.Z * 7 + b.X).First();
                SailInto(l, d, water);
                Expect(d.IsLoaded && Me.District == d && Me.Block == water, "not landed where asked");
                Expect(Pirates.VesselBlock(d) == water, "the vessel isn't on the arrival block");
                Expect(PP.Architects.Where(a => a.IsAlive).All(Pirates.OnBoat), "not everyone is aboard");
                Expect(Pirates.CanFireCannon(Me) && Game1.AbilitiesFor(Me).Contains(Loc.En("cannon_game.fire_cannon")), "no cannon aboard");
                Expect(Pirates.Aboard(PP), "the travel map doesn't count them aboard");
                Frames(updates: 3);   // a real frame with the boat in the district
                Expect(Pirates.VesselBlock(d) == water, "the vessel moved by itself over a few frames");
            });

            AtSea("boats: arriving on land, the vessel waits moored on the nearest water and the party can board it", (l, d) =>
            {
                var land = d.DistrictMap.Where(b => !Wet(b) && Next(b, Wet) != null).OrderBy(b => b.Z * 7 + b.X).FirstOrDefault();
                Need(land != null, "no shore block");
                SailInto(l, d, land);
                var vb = Pirates.VesselBlock(d);
                Expect(vb != null && Wet(vb), "the vessel isn't moored on water");
                Expect(Me.Block == land, $"landed at {Me.Block?.X},{Me.Block?.Z}, not {land.X},{land.Z}");
                Expect(Math.Max(Math.Abs(vb.X - land.X), Math.Abs(vb.Z - land.Z)) == 1, $"moored {vb.X},{vb.Z}, not beside the landing {land.X},{land.Z}; map: "
                       + string.Join("/", Enumerable.Range(0, 7).Select(z => string.Concat(Enumerable.Range(0, 7).Select(x => Wet(d.DistrictMap[x + z * 7]) ? "~" : "#")))));
                Expect(!Pirates.OnBoat(Me) && !Pirates.CanFireCannon(Me), "aboard while standing on land");
                Expect(Game1.AbilitiesFor(Me).Contains(Loc.En("game1.board_vessel")), "no 'board vessel' beside it");
                var said = Run("board_vessel");
                Expect(Pirates.OnBoat(Me) && Me.Block == vb, "the board command didn't put them aboard: " + string.Join(" | ", said));
                said = Run("board_vessel");
                Expect(said.Any(s => s.Contains("already")), "boarding twice said nothing");
                Frames();
            });

            AtSea("boats: aboard, the vessel sails only over water and the crew aboard come along", (l, d) =>
            {
                var water = d.DistrictMap.Where(b => Wet(b) && Next(b, Wet) != null).OrderBy(b => b.Z * 7 + b.X).First();
                SailInto(l, d, water);
                // a shipmate (the test world's party is one person): a second member aboard for the voyage
                Architect mate = null;
                if (PP.Architects.Count(a => a.IsAlive) < 2)
                {
                    mate = new Architect("", "female", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, d, water, "", 2, false);
                    PP.Architects.Add(mate);
                    if (!water.Architects.Contains(mate))
                    {
                        water.Architects.Add(mate);
                    }
                    if (!Game1.LoadedArchitects.Contains(mate))
                    {
                        Game1.LoadedArchitects.Add(mate);
                    }
                }
                try {
                var crew = PP.Architects.Where(a => a != Me && a.IsAlive && a.Block == water && a.Room == null).ToList();
                var to = Next(water, Wet);
                StepTo(Me, to);
                Expect(Me.Block == to, "the step didn't happen");
                Expect(Pirates.VesselBlock(d) == to && Pirates.OnBoat(Me), "the vessel didn't sail along");
                Expect(crew.All(c => c.Block == to && to.Architects.Contains(c) && !water.Architects.Contains(c)), $"the crew aboard were left behind ({crew.Count} crew)");
                // a long voyage over every water block reachable: the vessel is never on land
                var seen = new HashSet<Block> { to };
                for (int i = 0; i < 30; i++)
                {
                    var n = Next(Me.Block, b => Wet(b) && !seen.Contains(b)) ?? Next(Me.Block, Wet);
                    if (n == null)
                    {
                        break;
                    }
                    seen.Add(n);
                    StepTo(Me, n);
                    Expect(Wet(Pirates.VesselBlock(d)) && Pirates.VesselBlock(d) == Me.Block, $"the vessel fell behind or onto land at step {i}");
                }
                Expect(crew.All(c => c.Block == Me.Block), "a shipmate was left in the water on the way");
                Record("boats: voyage (info)", "INFO", $"sailed over {seen.Count} water blocks with {crew.Count} crew");
                // a shipmate stepping ashore leaves the vessel with the one still aboard
                if (mate != null && Next(Me.Block, x => !Wet(x)) is Block shore)
                {
                    var at = Me.Block;
                    StepTo(mate, shore);
                    Expect(mate.Block == shore && Pirates.VesselBlock(d) == at && Pirates.OnBoat(Me) && !Pirates.OnBoat(mate), "the shipmate going ashore took the vessel (or the captain) along");
                }
                }
                finally
                {
                    if (mate != null)
                    {
                        PP.Architects.Remove(mate); mate.Room?.Architects.Remove(mate); mate.Block?.Architects.Remove(mate);
                        Game1.LoadedArchitects.Remove(mate); d.DistrictArchitects.Remove(mate); W.SubjectsToWriteAbout.Remove(mate); mate.Delete();
                    }
                }
            });

            AtSea("boats: stepping onto land steps off the vessel; it never follows onto land", (l, d) =>
            {
                var shore = d.DistrictMap.Where(b => Wet(b) && Next(b, x => !Wet(x)) != null).OrderBy(b => b.Z * 7 + b.X).FirstOrDefault();
                Need(shore != null, "no water beside land");
                SailInto(l, d, shore);
                var land = Next(shore, x => !Wet(x));
                int ann = Game1.Announcements.Count;
                StepTo(Me, land);
                Expect(Me.Block == land && !Pirates.OnBoat(Me), "still aboard on land");
                Expect(Pirates.VesselBlock(d) == shore, "the vessel came onto the land (or vanished)");
                Expect(Game1.Announcements.Skip(ann).Any(a => (a.Data ?? "").Contains("steps off")), "stepping ashore said nothing");
                // walk about on land: the vessel stays put
                for (int i = 0; i < 6; i++)
                {
                    var n = Next(Me.Block, x => !Wet(x));
                    if (n == null)
                    {
                        break;
                    }
                    StepTo(Me, n);
                }
                Expect(Pirates.VesselBlock(d) == shore, "the vessel moved while nobody was aboard");
                // and back to it: climbing aboard by walking onto its block
                PathTime.MoveTo(Me, land, null);
                StepTo(Me, shore);
                Expect(Pirates.OnBoat(Me), "walking onto the vessel's block didn't put them aboard");
            });

            AtSea("boats: entering a structure steps off the vessel; leaving it, you're aboard again", (l, d) =>
            {
                // a building on the water
                if (!d.DistrictMap.Any(x => x.Structures.Any(s => s.Rooms.Count > 0)))
                {
                    d = Me.District;
                }
                else
                {
                    SailInto(l, d, d.DistrictMap.Where(Wet).OrderBy(x => x.Z * 7 + x.X).First());
                }
                var b = d.DistrictMap.FirstOrDefault(x => x.Structures.Any(s => s.Rooms.Count > 0) && Wet(x))
                        ?? d.DistrictMap.FirstOrDefault(x => x.Structures.Any(s => s.Rooms.Count > 0));
                Need(b != null, "no building in the coastal district or the town");
                if (PP.Vessel == null || !Pirates.AtPlace(d.Location))
                {
                    PP.Vessel = new Vessel { Active = true, X = d.Location.X, Z = d.Location.Z };
                }
                string biome0 = b.Biome; b.Biome = "ocean";
                try
                {
                    foreach (var m in PP.Architects.Where(m => m.IsAlive)) PathTime.MoveTo(m, b, null);
                    PP.Vessel.BlockId = b.ID;
                    Expect(Pirates.VesselBlock(d) == b && Pirates.OnBoat(Me), "not aboard on the building's block");
                    var s = b.Structures.First(x => x.Rooms.Count > 0);
                    Me.Enter(s, false); ResetState();
                    Need(Me.Room != null, "couldn't get into the building (locked?)");
                    Expect(!Pirates.OnBoat(Me) && !Pirates.CanFireCannon(Me), "aboard while inside a building");
                    Expect(Pirates.HullTakes(Me, 40) == 40 && PP.Vessel.Hull == Pirates.HullMax, "the hull soaked a blow struck inside a building");
                    Expect(Pirates.VesselBlock(d) == b, "the vessel moved while they were inside");
                    Frames();
                    for (int i = 0; i < 5 && Me.Room != null; i++) { Me.CooldownCycles = 0; Me.Exit(); ResetState(); }
                    Expect(Me.Room == null && Pirates.OnBoat(Me), "not aboard again after leaving the building");
                }
                finally { b.Biome = biome0; }
            });

            AtSea("boats: disembark and board, by command; disembark with no land near says so and stays aboard", (l, d) =>
            {
                var shore = d.DistrictMap.Where(b => Wet(b) && Next(b, x => !Wet(x)) != null).OrderBy(b => b.Z * 7 + b.X).FirstOrDefault();
                var deep = d.DistrictMap.FirstOrDefault(b => Wet(b) && Next(b, x => !Wet(x)) == null);
                Need(shore != null, "no shore");
                SailInto(l, d, shore);
                Expect(Game1.AbilitiesFor(Me).Contains("disembark"), "no 'disembark' at the shore");
                var said = Run("disembark");
                Expect(!Pirates.OnBoat(Me) && !Wet(Me.Block) && Me.Room == null, "disembark didn't put them on land: " + string.Join(" | ", said));
                Expect(Pirates.VesselBlock(d) == shore, "the vessel left with nobody aboard");
                said = Run("disembark");
                Expect(said.Any(s => s.Contains("aren't aboard")), "disembarking from land said nothing");
                said = Run("board_vessel");
                Expect(Pirates.OnBoat(Me), "couldn't board again: " + string.Join(" | ", said));
                if (deep != null)
                {
                    PathTime.MoveTo(Me, deep, null);
                    PP.Vessel.BlockId = deep.ID;
                    Expect(Game1.AbilitiesFor(Me).Contains("disembark"), "no 'disembark' far from land (over the side)");
                    said = Run("disembark");
                    Expect(!Pirates.OnBoat(Me) && Wet(Me.Block) && Me.Block != deep && said.Any(s => s.Contains("over the side")), "disembarking at sea didn't go over the side: " + string.Join(" | ", said));
                    said = Run("board_vessel");
                    Expect(Pirates.OnBoat(Me), "couldn't climb back aboard from the water: " + string.Join(" | ", said));
                }
                // too far to board
                var far = d.DistrictMap.FirstOrDefault(b => !Wet(b) && Math.Max(Math.Abs(b.X - Pirates.VesselBlock(d).X), Math.Abs(b.Z - Pirates.VesselBlock(d).Z)) > 1);
                if (far != null)
                {
                    PathTime.MoveTo(Me, far, null);
                    said = Run("board_vessel");
                    Expect(!Pirates.OnBoat(Me) && said.Any(s => s.Contains(Loc.En("companion_run.close_enough"))), "boarded from across the district");
                }
            });

            AtSea("boats: aboard - the captain steers, distances are forced, land actions refused, hull line, repair", (l, d) =>
            {
                var water = d.DistrictMap.Where(b => Wet(b) && Next(b, Wet) != null).OrderBy(b => b.Z * 7 + b.X).First();
                SailInto(l, d, water);
                var crew = Pirates.Crew();
                var cap = Pirates.Captain();
                Need(crew.Count > 0 && cap != null, "nobody aboard");
                Expect(crew.Contains(cap), "the captain isn't aboard");
                foreach (var c in crew.Where(c => c != cap))
                {
                    Expect(cap.GetDistance(c) == 0 && c.PeekDistance(cap) == 0, $"{c.Name} isn't at 0 from the captain");
                    var at = c.Block;
                    StepTo(c, Next(water, Wet));
                    Expect(c.Block == at, $"{c.Name} (not the captain) moved off the boat's block");
                }
                // someone in the water: 4 away, and approaching can't change it
                var swimmer = Game1.LoadedArchitects.FirstOrDefault(a => a != null && a.IsAlive && !PP.Architects.Contains(a) && a.District == d && a.Block != null);
                if (swimmer != null)
                {
                    var b0 = swimmer.Block; var r0 = swimmer.Room;
                    PathTime.MoveTo(swimmer, water, null);
                    Expect(Me.GetDistance(swimmer) == 4 && swimmer.GetDistance(Me) == 4, "someone in the water isn't 4 away: " + Me.GetDistance(swimmer));
                    Me.ModifyDistance(swimmer, -3);
                    Expect(Me.GetDistance(swimmer) == 4, "approaching from a boat changed the distance");
                    var said0 = Run("approach_target", swimmer);
                    Expect(said0.Any(s => s.Contains("aboard a boat")), "approach from a boat wasn't refused: " + string.Join(" | ", said0));
                    PathTime.MoveTo(swimmer, b0, r0);
                }
                foreach (var id in new[] { "go_prone", "dig", "sneak" })
                {
                    var said1 = Run(id);
                    Expect(said1.Any(s => s.Contains("aboard a boat")), $"'{id}' wasn't refused aboard: " + string.Join(" | ", said1));
                }
                // an item lying on the water isn't on their person
                var loose = Item("stone"); Me.Inventory.Remove(loose); water.Objects.Add(loose); loose.Block = water;
                try
                {
                    var said2 = Run("pick_up_item", loose);
                    Expect(!Me.Inventory.Contains(loose) && said2.Any(s => s.Contains("aboard a boat")), $"picked something up from a boat: inv {Me.Inventory.Contains(loose)} said " + string.Join(" | ", said2));
                }
                finally { water.Objects.Remove(loose); Me.Inventory.Remove(loose); }
                // hull damage is told; repair takes 200 cycles and mends it
                int ann = Game1.Announcements.Count;
                Pirates.HullTakes(Me, 50);
                Expect(Game1.Announcements.Skip(ann).Any(a => (a.Data ?? "").Contains("hull takes")), "hull damage wasn't told");
                Expect(PP.Vessel.Hull < Pirates.HullMax && Game1.AbilitiesFor(Me).Contains(Loc.En("game1.repair_vessel")), "no 'repair vessel' with a damaged hull");
                Me.CooldownCycles = 0;
                CommandProcessor.RunCommand(Me, "repair_vessel", new List<Entity>(), Game1.LoadedArchitects, W, Game1.r, Loc.En("game1.repair_vessel"));
                Expect(PP.Vessel.Hull == Pirates.HullMax && Me.CooldownCycles >= Pirates.RepairCycles, "repair didn't mend the hull over 200 cycles");
                ResetState();
                // the captain sails the boat; the crew comes along
                var next = Next(water, Wet);
                StepTo(cap, next);
                Expect(cap.Block == next && Pirates.VesselBlock(d) == next && crew.All(c => c.Block == next), "the captain didn't take the boat and crew along");
                Frames();
            });

            AtSea("boats: leaving forgets the vessel's block, coming back places it again (load / unload x3)", (l, d) =>
            {
                var water = d.DistrictMap.Where(Wet).OrderBy(b => b.Z * 7 + b.X).First();
                var other = W.AllLocations.Where(x => x != null && x != l && x.Districts.Count > 0 && x.Districts[0].DistrictMap.Count == 49)
                                          .OrderBy(x => Math.Abs(x.X - l.X) + Math.Abs(x.Z - l.Z)).ThenBy(x => x.ID).First();
                for (int round = 0; round < 3; round++)
                {
                    SailInto(l, d, water);
                    var v = PP.Vessel;
                    Expect(Pirates.VesselBlock(d) == water && Pirates.OnBoat(Me), $"round {round}: not aboard on arrival");
                    // sail a block, then leave by land to somewhere else
                    LocationTransfer.TransferParty(other, other.Districts[0], null, null, null, "test");
                    LocationTransfer.Arrive(); ResetState();
                    Expect(!d.IsLoaded && other.Districts[0].IsLoaded, $"round {round}: districts not swapped");
                    Expect(v.Active && v.BlockId == 0, $"round {round}: the vessel kept a block in an unloaded district");
                    Expect(!PP.Architects.Any(Pirates.OnBoat), $"round {round}: aboard somewhere the vessel isn't");
                    Expect(Pirates.VesselBlock(other.Districts[0]) == null, $"round {round}: the vessel followed by land");
                    Frames(updates: 2);
                }
                // the vessel's place elsewhere
                Expect(PP.Vessel.X == l.X && PP.Vessel.Z == l.Z, "the vessel moved off its tile");
            });

            AtSea("boats: the hull breaks mid-district: everyone swims, nothing throws, the party leaves, and a raft carries them off", (l, d) =>
            {
                var water = d.DistrictMap.Where(Wet).OrderBy(b => b.Z * 7 + b.X).First();
                SailInto(l, d, water);
                int crewTook = Pirates.HullTakes(Me, 100000);
                Expect(PP.Vessel == null && crewTook > 0, "the hull didn't break");
                Expect(!PP.Architects.Any(Pirates.OnBoat) && !Pirates.CanFireCannon(Me), "aboard a broken vessel");
                Expect(!Game1.AbilitiesFor(Me).Any(a => a == "disembark" || a == Loc.En("game1.board_vessel") || a == Loc.En("cannon_game.fire_cannon")), "boat abilities with no boat");
                Expect(Run("board_vessel").Any(s => s.Contains(Loc.En("companion_run.close_enough"))), "boarding a broken vessel said nothing useful");
                Frames(updates: 3);
                var n = Next(water, Wet);
                if (n != null)
                {
                    StepTo(Me, n);
                    Expect(Me.Block == n, "can't swim to the next water block");
                }
                // leave: the shared leave sequence, then the travel map from the sea with no vessel
                LocationTransfer.LeaveLocation(Me.Location, true); ResetState();
                Expect(!d.IsLoaded, "the district didn't unload");
                var sea = Enumerable.Range(0, W.Width * W.Length).Select(i => W.WorldMap[i])
                                    .FirstOrDefault(r => r?.Biome == "ocean" && string.IsNullOrEmpty(r.PortName) && r.Location == null
                                                         && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(t => r.X + t.Item1 >= 0 && r.X + t.Item1 < W.Width && r.Z + t.Item2 >= 0 && r.Z + t.Item2 < W.Length));
                Need(sea != null, "no open sea on this map");
                PP.MapCursorX = sea.X; PP.MapCursorZ = sea.Z;
                var dir = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.First(t => sea.X + t.Item1 >= 0 && sea.X + t.Item1 < W.Width && sea.Z + t.Item2 >= 0 && sea.Z + t.Item2 < W.Length
                                                                              && W.WorldMap[sea.X + t.Item1 + (sea.Z + t.Item2) * W.Width].Biome is not "void" and not "ethereal");
                double c0 = W.Cycle;
                bool toLand = W.WorldMap[sea.X + dir.Item1 + (sea.Z + dir.Item2) * W.Width].Biome != "ocean";
                PP.PortSailing = false;
                _game.TravelStep(dir.Item1, dir.Item2);
                Expect(toLand || PP.MapCursorX == sea.X && PP.MapCursorZ == sea.Z, "swam on through open sea");
                if (!toLand)
                {
                    // the travel map's Assemble Raft button
                    Me.Inventory.Add(new Object(null, "raft", new EntityList<Material>() { W.Woods[0] }, null));
                    _game.TravelStep(dir.Item1, dir.Item2);
                    Me.Inventory.RemoveAll(o => o.Type == "raft");
                }
                Expect(PP.MapCursorX == sea.X + dir.Item1 && PP.MapCursorZ == sea.Z + dir.Item2, "stranded at sea with no vessel");
                Record("boats: swimming (info)", "INFO", $"one swim step took {(W.Cycle - c0) / 864000.0:0.00} days");
            });

            AtSea("boats: met by pirates at sea while aboard (the real approach): aboard on the water, cannons both ways, frames run", (l, d) =>
            {
                var sea = Enumerable.Range(0, W.Width * W.Length).Select(i => W.WorldMap[i]).Where(r => r?.Biome == "ocean" && r.Location == null && string.IsNullOrEmpty(r.PortName)).OrderBy(r => r.X + r.Z * W.Width).FirstOrDefault();
                Need(sea != null, "no open sea on this map");
                // leave the home district for the map, aboard at that tile
                LocationTransfer.LeaveLocation(Me.Location, true); ResetState();
                PP.Vessel = new Vessel { Active = true, X = sea.X, Z = sea.Z };
                PP.MapCursorX = sea.X; PP.MapCursorZ = sea.Z;
                Expect(Pirates.Aboard(PP), "not aboard on the map");
                var cove = W.AllLocations.FirstOrDefault(x => x?.Type == "cove") ?? l;
                var race = cove.HomeCivilization?.PrimaryInhabitantRace ?? Me.Race;
                var crew = new EntityList<Architect>();
                for (int i = 0; i < 3; i++)
                {
                    var a = new Architect("", Game1.Sexes[i % 2], race, 25, "swashbuckler", new EntityList<Object>(), null, null, null, "", 3, false);
                    a.KitOutArchitect("generic2"); a.Name = W.GenerateUniqueArchitectName(a); a.OppositionTags.Add("intruders"); a.HomeLocation = cove;
                    crew.Add(a);
                }
                var unit = new Unit(sea, false, Pirates.UnitType, crew, cove);
                sea.Units.Add(unit);
                PP.CurrentEvent = unit;
                try
                {
                    Game1.ApproachTravelEvent();
                    ResetState();
                    var here = Me.District;
                    Expect(here != null && here.IsLoaded && Me.Location.X == sea.X && Me.Location.Z == sea.Z, "the encounter didn't load at the tile");
                    Expect(Wet(Me.Block) && Pirates.OnBoat(Me) && Pirates.VesselBlock(here) == Me.Block, $"not aboard in the encounter (block {Me.Block?.Biome})");
                    Expect(crew.All(c => c.Block != null && Game1.LoadedArchitects.Contains(c)), "the pirates aren't there");
                    Expect(crew.Any(Pirates.OnPirateBoat), "the pirates aren't on their boat");
                    var pirate = crew.First();
                    PathTime.MoveTo(pirate, Next(Me.Block, Wet) ?? Me.Block, null);
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    Expect(Pirates.Fire(Me, pirate, false), "couldn't fire on the pirates");
                    pirate.Energy = 100; pirate.CooldownCycles = 0;
                    Expect(Pirates.Fire(pirate, Me, false), "the pirates couldn't fire back");
                    // the pirates came alongside
                    PathTime.MoveTo(pirate, Me.Block, null);
                    Expect(crew.Where(c => c.IsAlive && c.Block == Me.Block).All(c => Me.GetDistance(c) == 4), "pirates alongside aren't 4 away");
                    int hull0 = PP.Vessel.Hull, theirs0 = unit.VesselDamage;
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    Expect(Pirates.Fire(Me, pirate, false, aimed: false) && unit.VesselDamage == theirs0, "a missed shot damaged their ship");
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    Expect(Pirates.Fire(Me, pirate, false, aimed: true) && unit.VesselDamage == theirs0 + Pirates.CannonHullDamage, $"an aimed hit didn't hole their ship ({unit.VesselDamage})");
                    pirate.Energy = 100; pirate.CooldownCycles = 0;
                    Expect(Pirates.Fire(pirate, Me, false, aimed: true) && PP.Vessel.Hull == hull0 - Pirates.CannonHullDamage, $"their hit didn't hole ours ({PP.Vessel.Hull})");
                    Expect(Pirates.HullMax / Pirates.CannonHullDamage >= 6, "a ship sinks in too few hits");
                    // sink theirs: the crew is in the water, no longer on a boat
                    for (int i = 0; i < 20 && Pirates.OnPirateBoat(pirate); i++) { Me.Energy = 100; Me.CooldownCycles = 0; Pirates.Fire(Me, pirate, false, aimed: true); }
                    Expect(!Pirates.OnPirateBoat(pirate) && unit.VesselDamage >= Pirates.HullMax, "their ship never sank");
                    unit.VesselDamage = 0; PP.Vessel.Hull = Pirates.HullMax;
                    // their own turns: across the water they fire the cannon, never "get closer"
                    pirate.Energy = 100; pirate.CooldownCycles = 0;
                    int ann0 = Game1.Announcements.Count;
                    Expect(Pirates.ShipFight(pirate, Me) && pirate.CooldownCycles > 0 && Me.GetDistance(pirate) == 4, "a pirate alongside didn't fire (or closed in)");
                    Expect(Game1.Announcements.Skip(ann0).Any(a => (a.Data ?? "").Contains("fires a cannon")), "the pirate's shot wasn't told");
                    PP.Vessel.Hull = Pirates.HullMax;
                    // your own "fire cannon" opens the aiming game (nothing fired until it's played)
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    var said = Run("fire_cannon", pirate);
                    Expect(CannonGame.Active && Me.Energy == 100, "'fire cannon' didn't open the aiming game: " + string.Join(" | ", said));
                    CannonGame.Cancel();
                    DrawWith((sb, white) =>
                    {
                        Pirates.DrawBoats(sb, white, Me, 0);
                        Pirates.DrawTravelBoat(sb, white, new Rectangle(100, 100, 96, 96));
                        foreach (var a in PP.Architects.Concat(crew)) Pirates.AdjustRect(a, new Rectangle(1200, 600, 80, 160));
                    });
                    Frames(updates: 5);   // the world ticks with pirates and the party aboard
                    // and away again: the shared leave
                    LocationTransfer.LeaveLocation(Me.Location, true); ResetState();
                    Expect(!here.IsLoaded && PP.Vessel.BlockId == 0 && Pirates.Aboard(PP), "leaving the encounter lost the vessel");
                }
                finally
                {
                    PP.CurrentEvent = null; sea.Units.Remove(unit);
                    foreach (var c in crew) { c.Block?.Architects.Remove(c); Game1.LoadedArchitects.Remove(c); W.SubjectsToWriteAbout.Remove(c); }
                }
            });

            Test("boats: the travel map draws the boat on the party's hex when aboard", () =>
            {
                var v0 = PP.Vessel; int cx = PP.MapCursorX, cz = PP.MapCursorZ; string st = Game1.GameState;
                try
                {
                    PP.Vessel = new Vessel { Active = true, X = cx, Z = cz };
                    Expect(Pirates.Aboard(PP), "not aboard at the vessel's tile");
                    DrawWith((sb, white) => { Pirates.DrawTravelBoat(sb, white, new Rectangle(0, 0, 96, 96)); Pirates.DrawTravelBoat(sb, white, new Rectangle(0, 0, 24, 24)); });
                    // a real travel-map frame, aboard
                    Game1.GameState = "travelmenu";
                    _inFrames = true;
                    var gt = new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1 / 60.0));
                    try { typeof(Game1).GetMethod("Draw", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_game, new object[] { gt }); }
                    catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
                }
                finally { PP.Vessel = v0; Game1.GameState = st; ResetState(); _inFrames = false; }
            });
        }
    }
}
