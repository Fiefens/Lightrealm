using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    [Serializable]
    public class Vessel
    {
        public bool Active;
        public int X, Z;
        public int Hull = Pirates.HullMax;
        public int BoughtAtLocationID;
        [System.Runtime.Serialization.OptionalField] public int BlockId;
    }

    public static class Pirates
    {
        static World W => Game1.GameWorld;

        public const string CartographyTable = "cartography table", ShipCatalog = "ship catalog", Cannonball = "cannonball";
        public const string UnitType = "pirates";
        public const int VesselPrice = 25, HullMax = 120, UnitsPerCove = 3, UnitRadius = 4;
        public const double CrewShare = 0.2;
        public const double CannonPower = 30;
        public const int CannonCooldown = 60, CannonEnergy = 8, CannonFlight = 20, CannonReach = 2;

        static Party P => W?.GamePlayerAssociation?.ActiveParty;

        // the buried crystal
        public static Block TreasureBlock()
        {
            if (W == null)
            {
                return null;
            }
            if (W.PirateTreasureBlockID != 0 && W.EntityLedger.TryGetValue(W.PirateTreasureBlockID, out var e) && e is Block b0)
            {
                return b0;
            }
            var places = W.AllLocations.Where(l => l != null && l.Type != "cove" && l.Type != "clearing" && !W.SettlementTypes.Contains(l.Type)
                                                && !W.GlobalResidenceTypes.Contains(l.Type) && l.Districts.Count > 0 && l.Region?.Biome != "ocean")
                                       .OrderBy(l => l.ID).ToList();
            if (places.Count == 0)
            {
                places = W.AllLocations.Where(l => l != null && l.Type != "cove" && l.Districts.Count > 0).OrderBy(l => l.ID).ToList();
            }
            if (places.Count == 0)
            {
                return null;
            }
            var place = places[W.rnd.Next(places.Count)];
            var blocks = place.Districts[0].DistrictMap.Where(x => x != null && x.Biome != "ocean").ToList();
            if (blocks.Count == 0)
            {
                blocks = place.Districts[0].DistrictMap.Where(x => x != null).ToList();
            }
            var b = blocks[W.rnd.Next(blocks.Count)];
            var crystal = new Object(null, Loc.En("pirates.invocation_crystal"), new EntityList<Material>() { W.Archaeon }, false, false, null, null, 10, false, b, null, null, false);
            b.BuriedObjects.Add(crystal);
            W.PirateTreasureLocationID = place.ID;
            W.PirateTreasureBlockID = b.ID;
            return b;
        }

        public static bool IsTreasureMap(Object o) => o != null && o.Type == "map" && W != null && W.PirateTreasureLocationID != 0 && o.MapToLocationID == W.PirateTreasureLocationID;

        public static LocString TreasureLine()
        {
            var b = TreasureBlock();
            if (b == null)
            {
                return "";
            }
            bool still = b.BuriedObjects.Any(o => o != null && o.Type == Loc.En("pirates.invocation_crystal"));
            return still ? Loc.S("pirates.map_mark", ("x", b.X), ("z", b.Z)) : Loc.S("pirates.map_mark_gone");
        }

        // the cove (District.Load, via ExtraPlaces)
        public static void Cove(District d)
        {
            var cave = d.DistrictMap.Where(b => b?.Structures != null).SelectMany(b => b.Structures).FirstOrDefault(s => s.Type == "cave");
            var room = cave?.Rooms.FirstOrDefault();
            if (room == null)
            {
                return;
            }
            var treasure = TreasureBlock();
            var table = room.Objects.FirstOrDefault(o => o != null && o.Type == CartographyTable);
            if (table == null)
            {
                table = new Object(null, CartographyTable, new EntityList<Material> { W.Woods[0] }, null) { Fixture = true };
                room.Objects.Add(table);
                table.UpdateNames(true, null, true);
            }
            var place = treasure != null ? Entity.EntityGetOrNull<Location>(W.PirateTreasureLocationID) : null;
            if (place != null && !table.ContainedObjects.Any(IsTreasureMap))
            {
                var paper = W.Cloths.Count() > 0 ? W.Cloths[0] : W.Fibers[0];
                var map = new Object(null, "map", new EntityList<Material>() { paper }, null) { Name = (Loc.En("pirates.treasure_map_to") + " ") + place.Name, MapToLocationID = place.ID };
                table.ContainedObjects.Add(map);
                map.UpdateNames(true, null, true);
            }
            if (!room.Objects.Any(o => o != null && o.Type == ShipCatalog))
            {
                var book = new Object(null, ShipCatalog, new EntityList<Material> { W.Cloths.Count() > 0 ? W.Cloths[0] : W.Fibers[0] }, null) { Fixture = true };
                room.Objects.Add(book);
                book.UpdateNames(true, null, true);
            }
            Debtshibas(d, cave);
        }

        public const int CoveDebtshibas = 3;
        // A vitalium fragment's worth in a debt book (Object.Value)
        public const int FragmentValue = 10;

        static void Debtshibas(District d, Structure cave)
        {
            var loc = d.Location;
            if (loc == null || cave?.Block == null || loc.Market != null)
            {
                return; // (a market's own debtshibas use the list)
            }
            var race = W.GetRace("debtshiba");
            if (race == null)
            {
                return;
            }
            var block = cave.Block;
            var guards = loc.DebtShibas.Where(a => a != null && a.IsAlive).ToList();
            if (guards.Count == 0 && !block.Architects.Any(a => a != null && a.Race == race && a.HomeStructure == cave)
                && !loc.DebtShibas.Any())
            {
                for (int i = 0; i < CoveDebtshibas; i++)
                {
                    var a = new Architect("", Game1.Sexes[W.rnd.Next(2)], race, W.rnd.Next(9999999), "debtshiba", new EntityList<Object>(), loc, d, block, "", 4, false);
                    a.PopulateSelf(false);
                    a.AssignSpells();
                    a.Name = W.GenerateUniqueArchitectName(a);
                    a.HomeStructure = cave;
                    a.Block = block;
                    guards.Add(a);
                }
            }
            foreach (var a in guards)
            {
                if (a.BodyParts.Count == 0)
                {
                    a.SelfPopulated = false;
                    a.PopulateSelf(false);
                    a.Bleeding = 0;
                    a.Pain = 0;
                }
                a.HomeStructure = cave;
                a.Block = block; a.District = d; a.Location = loc; a.Room = null;
                if (!block.Architects.Contains(a))
                {
                    block.Architects.Add(a);
                }
                if (!Game1.LoadedArchitects.Contains(a))
                {
                    Game1.LoadedArchitects.Add(a);
                }
            }
            loc.DebtShibas.Clear();
        }

        // One of a cove's debtshibas (drawn in a pirate hat)
        public static bool IsCoveDebtshiba(Architect a) => a?.Race?.Name == "debtshiba" && a.HomeStructure?.Type == "cave" && a.Location?.Type == "cove";

        public static void DrawHat(SpriteBatch sb, Texture2D white, Rectangle body, bool flipped)
        {
            if (sb == null || white == null || body.Width <= 0)
            {
                return;
            }
            float u = body.Width / 15f, v = body.Height / 50f;   // screen px per art px (15-wide content, 50 rows)
            void Px(int col, int row, Color c)
            {
                int cx = flipped ? 50 - col : col;
                sb.Draw(white, new Rectangle(body.X + (int)((cx - 18) * u), body.Y + (int)(row * v), (int)Math.Ceiling(u), (int)Math.Ceiling(v)), c);
            }
            var black = new Color(18, 16, 20); var gold = new Color(212, 170, 60);
            for (int c = 24; c <= 32; c++) Px(c, 36, c == 24 || c == 32 ? gold : black);   // brim, turned up at the tips
            Px(24, 35, black); Px(32, 35, black);
            for (int c = 26; c <= 30; c++) Px(c, 35, black);
            for (int c = 27; c <= 29; c++) Px(c, 34, black);
            Px(28, 35, Color.White);   // a skull badge
        }

        // buying a vessel
        static bool IsFragment(Object o) => o != null && o.Type == "fragment" && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium;

        public static bool Buy(Architect by, Object catalog)
        {
            var p = P;
            if (by == null || catalog == null || catalog.Type != ShipCatalog || p == null || !p.Architects.Contains(by))
            {
                Game1.MakeObservation(Loc.S("pirates.not_a_catalog"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            if (p.Vessel != null)
            {
                Game1.MakeObservation(Loc.S("pirates.have_vessel"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            // the cove's cave keeps a debt book like a market
            var book = by.Structure != null && by.Structure.KeepsBook ? by.Structure : null;
            if (book != null)
            {
                p.Vessel = new Vessel { BoughtAtLocationID = by.Location?.ID ?? 0 };
                book.AddMarketDebt(by, -VesselPrice * FragmentValue);
                Game1.MakeObservation(Loc.S("pirates.bought_on_debt", ("owed", -book.MarketDebtOf(by)), ("price", VesselPrice)), Color.Orange, new EntityList<Entity>());
                by.CooldownCycles += (int)Math.Round(20 / by.Speed);
                return true;
            }
            var frags = by.Inventory.Where(IsFragment).ToList();
            if (frags.Count < VesselPrice)
            {
                Game1.MakeObservation(Loc.S("pirates.cant_afford", ("price", VesselPrice), ("have", frags.Count)), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            var till = by.Room != null ? by.Room.Objects : by.Block.Objects;
            foreach (var f in frags.Take(VesselPrice)) { by.Inventory.Remove(f); till.Add(f); }
            p.Vessel = new Vessel { BoughtAtLocationID = by.Location?.ID ?? 0 };
            Game1.MakeObservation(Loc.S("pirates.bought", ("price", VesselPrice)), Color.Gold, new EntityList<Entity>());
            by.CooldownCycles += (int)Math.Round(20 / by.Speed);
            return true;
        }

        public static void OnLeave(Location from)
        {
            var v = P?.Vessel;
            if (v != null)
            {
                v.BlockId = 0; // (out of the district: it lies on its travel-map tile again)
            }
            if (v == null || v.Active || from == null)
            {
                return;
            }
            int fx = from.X, fz = from.Z;
            (int x, int z) best = (-1, -1);
            int bestD = int.MaxValue;
            for (int r = 0; r <= 6 && best.x < 0; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r)
                        {
                            continue;
                        }
                        int x = fx + dx, z = fz + dz;
                        if (x < 0 || z < 0 || x >= W.Width || z >= W.Length)
                        {
                            continue;
                        }
                        var reg = W.WorldMap[x + z * W.Width];
                        if (reg.Biome != "ocean")
                        {
                            continue;
                        }
                        int d = dx * dx + dz * dz;
                        if (d < bestD)
                        {
                            bestD = d;
                            best = (x, z);
                        }
                    }
            if (best.x < 0)
            {
                return; // no water nearby: it keeps waiting
            }
            v.Active = true; v.X = best.x; v.Z = best.z;
            Game1.MakeObservation(Loc.S("pirates.vessel_waits"), Color.Gold, new EntityList<Entity>());
        }

        // the travel map
        public static bool Aboard(Party p) => p?.Vessel != null && p.Vessel.Active && p.MapCursorX == p.Vessel.X && p.MapCursorZ == p.Vessel.Z;

        public static bool CanSailTo(Party p, int x, int z)
        {
            if (p?.Vessel == null || !p.Vessel.Active)
            {
                return false;
            }
            return (x == p.Vessel.X && z == p.Vessel.Z) || Aboard(p);
        }

        public static void AfterStep(Party p, bool wasAboard)
        {
            if (!wasAboard || p?.Vessel == null)
            {
                return;
            }
            var reg = W.WorldMap[p.MapCursorX + p.MapCursorZ * W.Width];
            if (reg.Biome == "ocean")
            {
                p.Vessel.X = p.MapCursorX;
                p.Vessel.Z = p.MapCursorZ;
            }
        }

        // hull
        // Aboard: a party member outdoors on the block the vessel lies on
        public static bool OnBoat(Architect a)
        {
            var p = P;
            if (a == null || a.Room != null || a.Block == null || p?.Vessel == null || !p.Vessel.Active)
            {
                return false;
            }
            if (!p.Architects.Contains(a))
            {
                return false;
            }
            return VesselBlock(a.Block.District) == a.Block;
        }

        static bool IsWater(Block b) => b != null && (b.Biome == "ocean" || b.Biome == "water");

        // Is the party's vessel at this place's tile of the travel map?
        public static bool AtPlace(Location l)
        {
            var v = P?.Vessel;
            return v != null && v.Active && l != null && l.X == v.X && l.Z == v.Z;
        }

        public static Block VesselBlock(District d)
        {
            var v = P?.Vessel;
            if (d == null || v == null || !v.Active || v.BlockId == 0 || !AtPlace(d.Location))
            {
                return null;
            }
            var b = Entity.EntityGetOrNull<Block>(v.BlockId);
            return b != null && b.District == d && IsWater(b) ? b : null;
        }

        public static void PlaceOnArrival(District d, Block arrival)
        {
            var v = P?.Vessel;
            if (v == null)
            {
                return;
            }
            v.BlockId = 0;
            if (d == null || !AtPlace(d.Location))
            {
                return;
            }
            Block at = IsWater(arrival) ? arrival
                     : d.DistrictMap.AsEnumerable().Where(IsWater).OrderBy(b => arrival == null ? 0 : Math.Max(Math.Abs(b.X - arrival.X), Math.Abs(b.Z - arrival.Z))).ThenBy(b => b.Z * 7 + b.X).FirstOrDefault();
            if (at == null)
            {
                return;
            }
            v.BlockId = at.ID;
            if (at != arrival)
            {
                Game1.MakeObservation(Loc.S("pirates.vessel_moored"), Color.Gold, new EntityList<Entity>());
            }
        }

        public static void AfterBlockMove(Architect a, Block from)
        {
            var p = P;
            if (a == null || from == null || a.Block == null || p == null || !p.Architects.Contains(a))
            {
                return;
            }
            var vb = VesselBlock(from.District);
            if (vb == null)
            {
                return;
            }
            if (from == vb && a.Room == null)
            {
                if (IsWater(a.Block))
                {
                    p.Vessel.BlockId = a.Block.ID;
                    // the crew still aboard come along (they're standing on it)
                    foreach (var c in p.Architects.Where(c => c != null && c != a && c.Block == from && c.Room == null && c.IsAlive && !(c.FractalCycles > 0)).ToList())
                        Relocation.MoveWithin(c, a.Block, null, null);
                }
                else
                {
                    a.AnnounceToParty(Loc.S("pirates.step_ashore", ("who", Game1.Capitalize(a.ReferredToNames[0]))), Color.Gold, new EntityList<Entity>() { a });
                }
            }
            else if (a.Block == vb && a.Room == null)
            {
                a.AnnounceToParty(Loc.S("pirates.climb_aboard", ("who", Game1.Capitalize(a.ReferredToNames[0]))), Color.Gold, new EntityList<Entity>() { a });
            }
        }

        static Block Neighbour(Block b, Func<Block, bool> ok) => b?.District == null ? null
            : b.District.DistrictMap.AsEnumerable().Where(n => n != null && n != b && Math.Max(Math.Abs(n.X - b.X), Math.Abs(n.Z - b.Z)) == 1 && ok(n))
                                    .OrderBy(n => Math.Abs(n.X - b.X) + Math.Abs(n.Z - b.Z)).ThenBy(n => n.Z * 7 + n.X).FirstOrDefault();

        public static bool Disembark(Architect a)
        {
            if (!OnBoat(a))
            {
                Game1.MakeObservation(Loc.S("pirates.not_aboard"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            var land = Neighbour(a.Block, n => !IsWater(n));
            var water = land == null ? Neighbour(a.Block, IsWater) : null;
            if (land == null && water == null)
            {
                Game1.MakeObservation(Loc.S("pirates.no_land_near"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            Relocation.MoveWithin(a, land ?? water, null, null);
            a.CooldownCycles += (int)Math.Round(25 / a.Speed);
            a.AnnounceToParty(land != null ? Loc.S("pirates.step_ashore", ("who", Game1.Capitalize(a.ReferredToNames[0])))
                                           : Loc.S("pirates.overboard", ("who", Game1.Capitalize(a.ReferredToNames[0]))), Color.Gold, new EntityList<Entity>() { a });
            return true;
        }

        public static bool ShipFight(Architect a, Architect t)
        {
            if (a == null || t == null || ForcedDistance(a, t) is not int d || d == 0)
            {
                return false;
            }
            if (CanFireAt(a, t, false))
            {
                Fire(a, t, false);
                return true;
            }
            a.CooldownCycles += (int)Math.Round(20 / Math.Max(0.1, a.Speed));   // no cannon (or no energy for one): holds off
            return true;
        }

        public static bool Board(Architect a)
        {
            var vb = VesselBlock(a?.Block?.District);
            if (OnBoat(a))
            {
                Game1.MakeObservation(Loc.S("pirates.already_aboard"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            if (vb == null || a.Block == null || Math.Max(Math.Abs(vb.X - a.Block.X), Math.Abs(vb.Z - a.Block.Z)) > 1 || (a.Room != null && a.Block != vb))
            {
                Game1.MakeObservation(Loc.S("pirates.too_far_to_board"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            Relocation.MoveWithin(a, vb, null, null);
            a.CooldownCycles += (int)Math.Round(25 / a.Speed);
            a.AnnounceToParty(Loc.S("pirates.climb_aboard", ("who", Game1.Capitalize(a.ReferredToNames[0]))), Color.Gold, new EntityList<Entity>() { a });
            return true;
        }

        // For the abilities list: can step off / climb aboard now
        public static bool CanDisembark(Architect a) => OnBoat(a) && Neighbour(a.Block, n => n != null) != null;
        public static bool CanBoard(Architect a)
        {
            var vb = VesselBlock(a?.Block?.District);
            return vb != null && !OnBoat(a) && a.Room == null && Math.Max(Math.Abs(vb.X - a.Block.X), Math.Abs(vb.Z - a.Block.Z)) <= 1;
        }

        // A pirate of a pirate unit, outdoors on water (on their own boat)
        public static bool OnPirateBoat(Architect a) => a != null && a.Unit?.Type == UnitType && a.Unit.VesselDamage < HullMax && a.Room == null && a.Block?.Biome == "ocean";

        public static int HullTakes(Architect a, int damage)
        {
            if (damage <= 0 || !OnBoat(a))
            {
                return damage;
            }
            int crew = (int)Math.Ceiling(damage * CrewShare);
            DamageHull(a, (int)Math.Ceiling((damage - crew) / 4.0));
            return crew;
        }

        // the party's hull takes
        public static void DamageHull(Architect who, int damage)
        {
            var p = P;
            if (p?.Vessel == null || damage <= 0)
            {
                return;
            }
            p.Vessel.Hull -= damage;
            if (p.Vessel.Hull <= 0)
            {
                p.Vessel = null;   // (whoever was aboard is in the water now: they swim)
                Game1.MakeObservation(Loc.S("pirates.hull_breaks"), Color.OrangeRed, new EntityList<Entity>());
            }
            else if (who != null)
            {
                who.AnnounceToParty(Loc.S("pirates.hull_damaged", ("damage", damage), ("hull", p.Vessel.Hull), ("max", HullMax)), Color.OrangeRed, new EntityList<Entity>() { who });
            }
            else
            {
                Game1.MakeObservation(Loc.S("pirates.hull_damaged", ("damage", damage), ("hull", p.Vessel.Hull), ("max", HullMax)), Color.OrangeRed, new EntityList<Entity>());
            }
        }

        public static bool Repair(Architect a)
        {
            var v = P?.Vessel;
            if (!OnBoat(a))
            {
                Game1.MakeObservation(Loc.S("pirates.not_aboard"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            if (v.Hull >= HullMax)
            {
                Game1.MakeObservation(Loc.S("pirates.hull_whole"), Color.Yellow, new EntityList<Entity>());
                return false;
            }
            v.Hull = HullMax;
            a.CooldownCycles += RepairCycles;
            a.AnnounceToParty(Loc.S("pirates.hull_repaired", ("who", Game1.Capitalize(a.ReferredToNames[0])), ("max", HullMax)), Color.Gold, new EntityList<Entity>() { a });
            return true;
        }

        public const int RepairCycles = 200;

        // crew, captain, distances
        // the party members aboard, in party order
        public static List<Architect> Crew()
        {
            var p = P;
            return p == null ? new List<Architect>() : p.Architects.Where(c => c != null && c.IsAlive && OnBoat(c)).ToList();
        }

        public static Architect Captain()
        {
            var crew = Crew();
            if (crew.Count == 0)
            {
                return null;
            }
            if (Multiplayer.Active)
            {
                var host = crew.FirstOrDefault(c => MultiplayerGame.OwnerOf(c) == 0);
                if (host != null)
                {
                    return host;
                }
            }
            var lead = P?.Leader;
            return lead != null && crew.Contains(lead) ? lead : crew[0];
        }

        public static bool SteerRefused(Architect a)
        {
            if (!OnBoat(a) || a == Captain())
            {
                return false;
            }
            if (a == Game1.MostRecentPartyTurnArchitect)
            {
                Game1.MakeObservation(Loc.S("pirates.only_captain_steers", ("captain", Captain()?.ReferredToNames[0] ?? "")), Color.Yellow, new EntityList<Entity>());
            }
            return true;
        }

        static object BoatOf(Architect a) => OnBoat(a) ? P.Vessel : OnPirateBoat(a) ? (object)a.Unit : null;

        public static int? ForcedDistance(Architect a, Architect b)
        {
            if (a == null || b == null || a == b || a.Room != null || b.Room != null || a.Block == null || a.Block != b.Block || !IsWater(a.Block))
            {
                return null;
            }
            var ba = BoatOf(a); var bb = BoatOf(b);
            if (ba == null && bb == null)
            {
                return null;
            }
            return ba != null && ba == bb ? 0 : 4;
        }

        // what can be done aboard
        static readonly HashSet<string> Banned = new HashSet<string>
        {
            // engagement (giving to a boat-mate is checked below)
            "carry", "dismember_corpse", "free", "tie_up", "let_go", "hold_hand", "hug", "pet", "shove", "tickle",
            // closing in / backing off
            "approach_target", "distance_from_target",
            // movement (the captain's move_direction is checked below; disembark is allowed)
            "climb", "enter", "enter_gateway", "get_down", "go_prone", "stand_up", "hide", "leave_structure", "reposition", "sneak", "sprint", "walk",
            // environmental
            "ascend", "assemble_trap", "bury_something", "claim_structure", "dig", "disarm_traps", "knock", "pick_up_item", "raze", "reinforce", "toggle_console",
        };

        // commands on items: aboard, only items on your own person
        static readonly HashSet<string> ItemCommands = new HashSet<string>
        {
            "take_item_from", "place_item_in", "read_object", "consume", "wear_item", "wield_item", "holster_item", "polish", "carve", "clean",
            "craft", "bind", "ignite", "repair", "give_item", "drop_item", "remove_worn_item", "invoke_crystal", "brew", "sculpt",
        };

        public static bool Gate(Architect a, string id, List<Entity> subjects)
        {
            if (id == null || !OnBoat(a))
            {
                return false;
            }
            bool refuse = Banned.Contains(id);
            if (id == "move_direction" && a != Captain())
            {
                refuse = true;
            }
            if (!refuse && ItemCommands.Contains(id) && subjects != null)
            {
                foreach (var s in subjects)
                {
                    if (s is Object o && !OnPerson(a, o))
                    {
                        refuse = true;
                        break;
                    }
                    if (s is Architect other && other != a && ForcedDistance(a, other) != 0)
                    {
                        refuse = true;
                        break;
                    }
                }
            }
            if (!refuse)
            {
                return false;
            }
            if (id == "move_direction")
            {
                SteerRefused(a);
            }
            else
            {
                Game1.MakeObservation(Loc.S("pirates.not_from_boat"), Color.Yellow, new EntityList<Entity>());
            }
            return true;
        }

        // Carried, held, worn (on a body part) or inside something that is
        public static bool OnPerson(Architect a, Object o)
        {
            if (a == null || o == null)
            {
                return false;
            }
            var seen = new HashSet<Object>();
            var stack = new Stack<Object>();
            foreach (var r in a.Inventory.Concat(a.BodyParts))
            {
                if (r != null)
                {
                    stack.Push(r);
                }
            }
            if (a.MainHeldObject != null)
            {
                stack.Push(a.MainHeldObject);
            }
            if (a.OffHeldObject != null)
            {
                stack.Push(a.OffHeldObject);
            }
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (!seen.Add(x))
                {
                    continue;
                }
                if (x == o)
                {
                    return true;
                }
                if (x.ContainedObjects != null)
                {
                    foreach (var c in x.ContainedObjects)
                    {
                        if (c != null)
                        {
                            stack.Push(c);
                        }
                    }
                }
            }
            return false;
        }

        // cannons
        public static bool CanFireCannon(Architect a) => OnBoat(a) || OnPirateBoat(a);

        public const int CannonHullDamage = 15;
        public const int UnaimedHitChance = 45;

        // can
        public static bool CanFireAt(Architect by, Architect target, bool say)
        {
            if (by == null || target == null || !target.IsAlive || target == by)
            {
                return false;
            }
            if (!CanFireCannon(by))
            {
                if (say)
                {
                    Game1.MakeObservation(Loc.S("pirates.no_cannon"), Color.Yellow, new EntityList<Entity>());
                }
                return false;
            }
            if (by.Energy < CannonEnergy)
            {
                if (say)
                {
                    Game1.MakeObservation(Loc.S("pirates.cannon_tired"), Color.Yellow, new EntityList<Entity>());
                }
                return false;
            }
            if (target.District != by.District || target.Block == null || BlockDistance(by.Block, target.Block) > CannonReach)
            {
                if (say)
                {
                    Game1.MakeObservation(Loc.S("pirates.cannon_out_of_reach"), Color.Yellow, new EntityList<Entity>());
                }
                return false;
            }
            return true;
        }

        public static bool Fire(Architect by, Architect target, bool say = true, bool? aimed = null)
        {
            if (!CanFireAt(by, target, say))
            {
                return false;
            }
            bool ours = OnBoat(by);
            by.Energy -= CannonEnergy;
            by.CooldownCycles += (int)Math.Round(CannonCooldown / by.Speed);
            by.CombatCycles = 100;
            by.RuinInvisibility();
            by.AnnounceToParty(Loc.S("pirates.cannon_fired", ("who", Game1.Capitalize(by.ReferredToNames[0])), ("target", target.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { by, target });
            Game1.SFX.Add(Game1.FlameStrike);
            bool hit = aimed ?? W.rnd.Next(100) < UnaimedHitChance;
            bool atShip = OnBoat(target) || OnPirateBoat(target);
            var from = Muzzle(ours);
            Vector2? to = atShip ? HullSpot(OnBoat(target)) : Fx.DiamondFx.Chest(target);
            if (!hit)
            {
                by.AnnounceToParty(Loc.S("pirates.cannon_miss", ("target", target.ReferredToNames[0])), Color.LightBlue, new EntityList<Entity>() { by, target });
                Fx.DiamondFx.CannonShot(from, to, false, ours);
                return true;
            }
            Fx.DiamondFx.CannonShot(from, to, true, ours);
            if (OnBoat(target))
            {
                DamageHull(target, CannonHullDamage);
            }
            else if (OnPirateBoat(target))
            {
                var u = target.Unit;
                u.VesselDamage += CannonHullDamage;
                if (u.VesselDamage >= HullMax)
                {
                    by.AnnounceToParty(Loc.S("pirates.enemy_sinks"), Color.Gold, new EntityList<Entity>() { target });
                }
                else
                {
                    by.AnnounceToParty(Loc.S("pirates.enemy_hull_hit", ("hull", HullMax - u.VesselDamage), ("max", HullMax)), Color.Gold, new EntityList<Entity>() { target });
                }
            }
            else
            {
                var metal = W.Metals.Count > 0 ? W.Metals[0] : W.Stones[0];
                var ball = new Object(null, Cannonball, new EntityList<Material> { metal }, by)
                {
                    Thrower = by,
                    AirborneTarget = target.BodyParts.Count > 0 ? target.BodyParts[W.rnd.Next(target.BodyParts.Count)] : target,
                    AirborneCyclesToHitTarget = CannonFlight,
                    AirbornePower = (int)CannonPower,
                    Dissipating = true,   // (gone after it lands: nothing piles up)
                };
                (target.Room != null ? target.Room.Objects : target.Block.Objects).Add(ball);
            }
            return true;
        }

        static int BlockDistance(Block a, Block b) => a == null || b == null ? int.MaxValue : Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));

        public static void Tick()
        {
            var d = Game1.LastLoadedDistrict;
            var p = P;
            if (W == null || d == null || !d.IsLoaded || p == null)
            {
                return;
            }
            if (((ulong)Math.Round(W.Cycle)) % 40 != 0)
            {
                return;
            }
            var party = p.Architects.Where(a => a != null && a.IsAlive && a.District == d && a.HideValue <= 0).OrderBy(a => a.ID).ToList();
            if (party.Count == 0)
            {
                return;
            }
            foreach (var pirate in Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && a.District == d && OnPirateBoat(a)
                                                                   && a.UnconsciousCycles == 0 && a.CooldownCycles <= 0 && !p.Architects.Contains(a)).OrderBy(a => a.ID).ToList())
            {
                if (W.rnd.Next(100) >= 35)
                {
                    continue;
                }
                var inReach = party.Where(t => BlockDistance(pirate.Block, t.Block) <= CannonReach).ToList();
                if (inReach.Count == 0)
                {
                    continue;
                }
                Fire(pirate, inReach[W.rnd.Next(inReach.Count)], false);
            }
        }

        // pirate units on the water
        public static void Daily(World w)
        {
            if (w.GamePlayerAssociation?.ActiveParty == null)
            {
                return;
            }
            int day = (int)(w.Cycle / 864000);
            if (day == w.LastPirateDay)
            {
                return;
            }
            w.LastPirateDay = day;
            foreach (var cove in w.AllLocations.Where(l => l != null && l.Type == "cove").OrderBy(l => l.ID).ToList())
            {
                var mine = new List<Unit>();
                for (int dz = -UnitRadius; dz <= UnitRadius; dz++)
                    for (int dx = -UnitRadius; dx <= UnitRadius; dx++)
                    {
                        int x = cove.X + dx, z = cove.Z + dz;
                        if (x < 0 || z < 0 || x >= w.Width || z >= w.Length)
                        {
                            continue;
                        }
                        mine.AddRange(w.WorldMap[x + z * w.Width].Units.Where(u => u != null && u.Type == UnitType && u.TargetLocation == cove));
                    }
                for (int n = mine.Count; n < UnitsPerCove; n++) Spawn(w, cove);
            }
        }

        static readonly string[] Ranks = { "swashbuckler", "deadeye", "captain" };

        public static Unit Spawn(World w, Location cove)
        {
            var spots = new List<Region>();
            for (int dz = -UnitRadius; dz <= UnitRadius; dz++)
                for (int dx = -UnitRadius; dx <= UnitRadius; dx++)
                {
                    int x = cove.X + dx, z = cove.Z + dz;
                    if ((dx == 0 && dz == 0) || x < 0 || z < 0 || x >= w.Width || z >= w.Length)
                    {
                        continue;
                    }
                    var r = w.WorldMap[x + z * w.Width];
                    if (r.Biome == "ocean" && r.Location == null && string.IsNullOrEmpty(r.PortName))
                    {
                        spots.Add(r);
                    }
                }
            if (spots.Count == 0)
            {
                return null;
            }
            var at = spots[w.rnd.Next(spots.Count)];
            var race = cove.HomeCivilization?.PrimaryInhabitantRace ?? cove.PrimaryRace;
            if (race == null || !w.HumanoidRaces.Contains(race))
            {
                race = w.HumanoidRaces[w.rnd.Next(w.HumanoidRaces.Count)];
            }
            var crew = new EntityList<Architect>();
            for (int i = w.rnd.Next(2, 5); i > 0; i--)
            {
                string rank = Ranks[Math.Min(Ranks.Length - 1, i == 1 ? 2 : w.rnd.Next(2))];
                var a = new Architect("", Game1.Sexes[w.rnd.Next(2)], race, w.rnd.Next(16, 45), rank, new EntityList<Object>(), null, null, null, "", 3, false);
                a.KitOutArchitect("generic2");
                a.Name = w.GenerateUniqueArchitectName(a);
                a.OppositionTags.Add("intruders");
                a.HomeLocation = cove;
                crew.Add(a);
            }
            var u = new Unit(at, false, UnitType, crew, cove);
            at.Units.Add(u);
            return u;
        }

        public static readonly Color UnitColor = Color.Orange;

        // drawing
        public static void DrawTravelBoat(SpriteBatch sb, Texture2D white, Rectangle hex)
        {
            if (sb == null || white == null || hex.Width <= 0)
            {
                return;
            }
            var wood = new Color(120, 74, 36);
            var dark = new Color(52, 30, 14);
            var sail = new Color(236, 226, 200);
            float u = hex.Width / 96f;   // (drawn for a 96px hex, scaled)
            int cx = hex.Center.X, baseY = hex.Y + (int)(66 * u);
            // the hull: rows narrowing toward the keel
            for (int row = 0; row < 5; row++)
            {
                int half = (int)((34 - row * 5) * u), h = Math.Max(1, (int)(4 * u));
                var r = new Rectangle(cx - half, baseY + row * h, half * 2, h);
                sb.Draw(white, new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Color.Black * 0.8f);
                sb.Draw(white, r, row == 0 ? dark : wood);
            }
            // the mast and its sail (a stepped triangle)
            int mastH = (int)(44 * u), mastW = Math.Max(2, (int)(3 * u));
            sb.Draw(white, new Rectangle(cx - mastW / 2, baseY - mastH, mastW, mastH), dark);
            for (int i = 0; i < 8; i++)
            {
                int w = (int)((4 + i * 3.2f) * u), h = Math.Max(1, (int)(4.5f * u));
                sb.Draw(white, new Rectangle(cx + mastW, baseY - mastH + 2 + i * h, w, h), sail);
            }
            sb.Draw(white, new Rectangle(cx - (int)(10 * u), baseY - mastH, (int)(10 * u), Math.Max(2, (int)(5 * u))), Color.Black * 0.85f);   // a pennant
        }

        // the scene's boats
        // Only the bow of a ship shows
        public const int ArtW = 104, ArtH = 90, ArtScale = 4;
        const int Top = 10;
        const int Waterline = 74, MastX = 30, FadeW = 36;
        const int FaceOffGap = 300;
        static readonly (int x, int up)[] Spots = { (70, 0), (57, 1), (45, 2), (34, 3), (25, 4), (17, 5), (10, 6), (4, 7) };
        static Texture2D _ours, _theirs;

        static int DeckY(int x) => 58 - (x > 56 ? (x - 56) * (x - 56) / 110 : 0);
        static int StemX(int y) => 92 - Math.Max(0, y - 46) * 14 / 28;   // the raked stem: 92 at the deck, 78 at the waterline
        // A deck spot's feet, in art pixels from the texture's top-left
        static Point SpotFeet((int x, int up) s) => new Point(s.x, Top + DeckY(s.x) - 3 - s.up);

        static Texture2D Art(GraphicsDevice gd, bool pirate)
        {
            var px = new Color[ArtW * ArtH];
            var wood = pirate ? new Color(78, 50, 34) : new Color(122, 76, 38);
            var wood2 = pirate ? new Color(66, 42, 28) : new Color(104, 63, 31);
            var dark = new Color(40, 24, 13);
            var deck = pirate ? new Color(118, 88, 60) : new Color(170, 122, 70);
            var deck2 = pirate ? new Color(104, 76, 52) : new Color(150, 106, 60);
            var sail = pirate ? new Color(34, 32, 36) : new Color(238, 228, 202);
            var sailShade = pirate ? new Color(22, 20, 24) : new Color(208, 196, 168);
            var metal = new Color(86, 88, 96);
            void Set(int x, int y, Color c)
            {
                y += Top;
                if (x >= 0 && y >= 0 && x < ArtW && y < ArtH)
                {
                    px[y * ArtW + x] = c;
                }
            }
            void Line(int x0, int y0, int x1, int y1, Color c)
            {
                int n = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
                for (int i = 0; i <= n; i++) Set(x0 + (x1 - x0) * i / Math.Max(1, n), y0 + (y1 - y0) * i / Math.Max(1, n), c);
            }
            const int deckDepth = 6;
            int sailBottom = DeckY(MastX) - deckDepth - 6;
            // the sail (behind everything): its forward edge bellies out toward the bow
            for (int y = 3; y < sailBottom; y++)
            {
                int edge = MastX + 3 + (int)Math.Round(6 * Math.Sin(Math.PI * (y - 3) / (sailBottom - 3)));
                for (int x = 0; x <= edge; x++) Set(x, y, x >= edge - 1 ? dark : (y % 11 == 0 || (edge - x) < 4) ? sailShade : sail);
            }
            for (int x = 0; x <= MastX + 3; x++) { Set(x, 2, dark); Set(x, 3, dark); }   // the yard
            // the mast (up past the yard to the masthead), and the forestay down to the bowsprit
            for (int y = -Top + 1; y < DeckY(MastX) - deckDepth; y++) { Set(MastX, y, dark); Set(MastX + 1, y, wood2); }
            Set(MastX, -Top + 1, new Color(212, 170, 60)); Set(MastX + 1, -Top + 1, new Color(212, 170, 60));   // the truck (a gold cap)
            Line(MastX + 1, 1, 102, 34, dark);
            // the flag at the masthead, streaming aft with a ripple
            var flag = pirate ? new Color(20, 20, 22) : new Color(186, 38, 38);
            var flag2 = pirate ? new Color(34, 34, 38) : new Color(150, 28, 30);
            for (int i = 0; i < 12; i++)
            {
                int ripple = (int)Math.Round(Math.Sin(i * 0.9) * 0.8);
                int h = 6 - i / 4;
                for (int j = 0; j < h; j++) Set(MastX - 1 - i, -Top + 2 + j + ripple + (6 - h) / 2, j == 0 || j == h - 1 ? flag2 : flag);
            }
            if (pirate)
            {
                Set(MastX - 5, -Top + 4, Color.White);
                Set(MastX - 6, -Top + 4, Color.White);
                Set(MastX - 5, -Top + 5, Color.White);
                Set(MastX - 6, -Top + 5, new Color(200, 200, 200));
            }
            else
            {
                var g = new Color(232, 190, 70);
                Set(MastX - 5, -Top + 3, g);
                Set(MastX - 6, -Top + 4, g);
                Set(MastX - 4, -Top + 4, g);
                Set(MastX - 5, -Top + 5, g);
                Set(MastX - 5, -Top + 4, g);
            }
            // the bowsprit
            for (int i = 0; i < 14; i++) { Set(88 + i, 46 - i * 12 / 14, dark); Set(88 + i, 47 - i * 12 / 14, wood); }
            // the deck (seen from a little above: where everyone stands), its rail on the far side
            for (int x = 0; x < ArtW; x++)
            {
                int dy = DeckY(x);
                if (x > StemX(dy))
                {
                    continue;
                }
                for (int y = dy - deckDepth; y < dy; y++) Set(x, y, (x / 7 + y) % 2 == 0 ? deck : deck2);
                Set(x, dy - deckDepth - 1, dark);                                   // far rail
                Set(x, dy - deckDepth - 2, wood);
                if (x % 6 == 0)
                {
                    for (int y = dy - deckDepth - 5; y < dy - deckDepth; y++) Set(x, y, dark); // rail posts
                }
                Set(x, dy - deckDepth - 5, dark);
            }
            // the hull, from the deck down to the waterline, inside the stem
            for (int y = 40; y < Waterline; y++)
                for (int x = 0; x < ArtW; x++)
                {
                    int dy = DeckY(x);
                    if (y < dy || x > StemX(y))
                    {
                        continue;
                    }
                    bool edge = y == dy || x == StemX(y) || y == Waterline - 1;
                    var c = edge || y == dy + 1 ? dark : ((y - dy) / 4 % 2 == 0 ? wood : wood2);
                    if (!edge && (y - dy) % 4 == 3)
                    {
                        c = Color.Lerp(c, dark, 0.45f); // plank seams
                    }
                    if (y >= Waterline - 4 && !edge)
                    {
                        c = Color.Lerp(c, dark, 0.35f); // wet near the water
                    }
                    Set(x, y, c);
                }
            // two cannon ports with their muzzles
            foreach (int cx in CannonPorts)
            {
                int cy = DeckY(cx) + 7;
                for (int y = -3; y <= 3; y++)
                {
                    for (int x = -3; x <= 3; x++)
                {
                    int r2 = x * x + y * y;
                    if (r2 <= 12)
                    {
                        Set(cx + x, cy + y, r2 <= 3 ? new Color(10, 10, 10) : r2 <= 7 ? metal : dark);
                    }
                }
                }
                Set(cx - 1, cy - 2, new Color(140, 142, 150));   // a glint
            }
            // fade toward the stern
            for (int y = 0; y < ArtH; y++)
                for (int x = 0; x < FadeW; x++)
                {
                    float t = x / (float)FadeW;
                    px[y * ArtW + x] *= t * t * (3 - 2 * t);
                }
            // pre-scaled: each art pixel becomes an ArtScale square, drawn 1:1 (no filtering blur)
            int W2 = ArtW * ArtScale, H2 = ArtH * ArtScale;
            var big = new Color[W2 * H2];
            for (int y = 0; y < H2; y++)
                for (int x = 0; x < W2; x++)
                    big[y * W2 + x] = px[(y / ArtScale) * ArtW + x / ArtScale];
            var tex = new Texture2D(gd, W2, H2);
            tex.SetData(big);
            return tex;
        }

        static readonly int[] CannonPorts = { 40, 62 };

        static bool FaceOff(Architect viewer) => viewer?.Block != null && viewer.Room == null && viewer.Block.Architects.Any(OnPirateBoat);

        static Point OurOrigin(Architect viewer)
        {
            const int footY = 1100;
            if (FaceOff(viewer))
            {
                var f = SpotFeet(Spots[0]);
                return new Point(1280 - FaceOffGap - f.X * ArtScale, footY - f.Y * ArtScale);
            }
            var crew = DeckOrder();
            int i = viewer != null ? crew.IndexOf(viewer) : -1;
            var s = SpotFeet(Spots[Math.Max(0, Math.Min(Spots.Length - 1, i))]);
            int footX = i >= 0 ? 1275 : 820;
            return new Point(footX - s.X * ArtScale, footY - s.Y * ArtScale);
        }

        static Point TheirOrigin()
        {
            var f = SpotFeet(Spots[0]);
            return new Point(1280 + FaceOffGap - (ArtW - 1 - f.X) * ArtScale, 1100 - f.Y * ArtScale);
        }

        public static Vector2? HullSpot(bool ours)
        {
            var viewer = Game1.MostRecentPartyTurnArchitect;
            if (viewer?.Block == null || viewer.Room != null)
            {
                return null;
            }
            int ax = (CannonPorts[0] + CannonPorts[1]) / 2, ay = Top + DeckY(ax) + 8;
            if (ours)
            {
                if (!OursHere(viewer))
                {
                    return null;
                }
                var o = OurOrigin(viewer);
                return new Vector2(o.X + ax * ArtScale, o.Y + ay * ArtScale);
            }
            if (!FaceOff(viewer))
            {
                return null;
            }
            var t = TheirOrigin();
            return new Vector2(t.X + (ArtW - 1 - ax) * ArtScale, t.Y + ay * ArtScale);
        }

        // the bow's cannon mouth (muzzle flash)
        public static Vector2? Muzzle(bool ours)
        {
            var viewer = Game1.MostRecentPartyTurnArchitect;
            if (viewer?.Block == null || viewer.Room != null)
            {
                return null;
            }
            int ax = CannonPorts[1], ay = Top + DeckY(ax) + 7;
            if (ours)
            {
                if (!OursHere(viewer))
                {
                    return null;
                }
                var o = OurOrigin(viewer);
                return new Vector2(o.X + ax * ArtScale + 10, o.Y + ay * ArtScale);
            }
            if (!FaceOff(viewer))
            {
                return null;
            }
            var t = TheirOrigin();
            return new Vector2(t.X + (ArtW - 1 - ax) * ArtScale - 10, t.Y + ay * ArtScale);
        }

        static List<Architect> DeckOrder()
        {
            var crew = Crew();
            var cap = Captain();
            if (cap != null)
            {
                crew.Remove(cap);
                crew.Insert(0, cap);
            }
            return crew;
        }

        static bool OursHere(Architect viewer) => viewer?.Block != null && viewer.Room == null && VesselBlock(viewer.Block.District) == viewer.Block;

        public static void DrawBoats(SpriteBatch sb, Texture2D white, Architect viewer, int yOffset)
        {
            if (viewer?.Block == null || viewer.Room != null || !IsWater(viewer.Block))
            {
                return;
            }
            var gd = sb.GraphicsDevice;
            if (OursHere(viewer))
            {
                _ours ??= Art(gd, false);
                var o = OurOrigin(viewer);
                sb.Draw(_ours, new Rectangle(o.X, o.Y, ArtW * ArtScale, ArtH * ArtScale), Color.White);
            }
            if (FaceOff(viewer))
            {
                _theirs ??= Art(gd, true);
                var t = TheirOrigin();
                sb.Draw(_theirs, new Rectangle(t.X, t.Y, ArtW * ArtScale, ArtH * ArtScale), null, Color.White, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally, 0f);
            }
        }

        public static Rectangle AdjustRect(Architect a, Rectangle r)
        {
            if (a == null || r == Rectangle.Empty)
            {
                return r;
            }
            var viewer = Game1.MostRecentPartyTurnArchitect;
            if (OnBoat(a) && OursHere(viewer))
            {
                int i = DeckOrder().IndexOf(a);
                if (i < 0)
                {
                    return r;
                }
                var f = SpotFeet(Spots[Math.Min(i, Spots.Length - 1)]);
                int extra = Math.Max(0, i - (Spots.Length - 1)) * 8;
                var o = OurOrigin(viewer);
                int footX = o.X + f.X * ArtScale - extra, footY = o.Y + f.Y * ArtScale - extra / 2;
                return new Rectangle(footX - r.Width / 2, footY - r.Height, r.Width, r.Height);
            }
            if (OnPirateBoat(a) && viewer?.Block == a.Block && viewer.Room == null)
            {
                var pirates = a.Block.Architects.Where(x => x != null && OnPirateBoat(x)).OrderBy(x => x.ID).ToList();
                int i = Math.Max(0, pirates.IndexOf(a));
                var f = SpotFeet(Spots[Math.Min(i, Spots.Length - 1)]);
                var t = TheirOrigin();
                int footX = t.X + (ArtW - 1 - f.X) * ArtScale, footY = t.Y + f.Y * ArtScale;
                return new Rectangle(footX - r.Width / 2, footY - r.Height, r.Width, r.Height);
            }
            return r;
        }
    }
}
