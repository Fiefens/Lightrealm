using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using static Lightrealm.Game1;

namespace Lightrealm
{
    public static class LocationTransfer
    {
        public static (Block B, Structure S, Room R)? PendingArrival;
        public static Location PendingDest;
        // Set by a transfer: why (the arrival text says so)
        public static string PendingReason;
        public static bool Busy;
        public static (Location L, District D, Block B, Structure S, Room R, string Reason)? QueuedTransfer;

        static Party P => GameWorld.GamePlayerAssociation.ActiveParty;

        public static void LeaveLocation(Location Location, bool toTravelMenu)
        {
            Game1.SwitchState("travelmenu", false);
            Game1.GameWorld.GamePlayerAssociation.ActiveParty.ClearSkillData();
            Surrender.LeftPlace(Location);   // surrenders made here end once the party is gone
            Pirates.OnLeave(Location);   // a vessel bought here now waits off the coast (Pirates.cs)
            Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorDistrict = 0;
            Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorX = Location.X;
            Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorZ = Location.Z;
            Location.Explored = true;
            Threat.Note(Location);   // the danger snapshot as the party leaves it (Threat.cs)
            Game1.UpdateTravelButtons();


            if (toTravelMenu)
            {
                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("explaintravel", "");
            }

            int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);
            int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
            string Date = "(" + Month + "/" + Year + ")";

            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + a.Name + " left " + a.Location.Name + ".", a.Location.Region, new EntityList<Entity>() { a, Location }));
            }

            Game1.GameWorld.RevealNearbyTiles(Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorX, Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorZ, 3, true);

            Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].District.Unload();

            foreach (Architect architect in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                architect.CurrentlyMovingPlace = "none"; // Reset movement place after successful travel

                architect.AbjuredThisDistrict = false;

                architect.Energy = architect.MaxEnergy;
                architect.Pain = 0;
                architect.Bleeding = 0;
                architect.HalfFocusTicks = 0;

                foreach(Object o in architect.BodyParts)
                {
                    o.Integrity = 100;
                }
            }

            string next = toTravelMenu ? "travelmenu" : "switchtotravelexposition";
            // One rule for every mode
            if (Autosave.LeftLocation(Game1.GameWorld) && (!Multiplayer.Active || Multiplayer.IsHost))
            {
                Game1.SwitchState("savinggame", true);
                Game1.StateToSwitchToAfterSave = next;
                Game1.DontSaveGameBecauseWeJustDid = true;
            }
            else
            {
                Game1.SwitchState(next, true);
            }

            Game1.LastSave = DateTime.Now;
        }

        public static void Arrive()
        {
            Location newLocation = PendingDest ?? GameWorld.WorldMap[GameWorld.GamePlayerAssociation.ActiveParty.MapCursorX + GameWorld.GamePlayerAssociation.ActiveParty.MapCursorZ * GameWorld.Width].Location;
            District newDistrict = newLocation.Districts[GameWorld.GamePlayerAssociation.ActiveParty.MapCursorDistrict];

            Exposition.Clear();
            // Create a collective arrival message for the party
            Exposition.Add(new TextStorage((PendingReason == "crossing" ? Loc.S("location_transfer.you_step_out_of_the_fractal", ("new_location", newLocation.Name), ("new_district", newDistrict.Name)) : (PendingReason == "void" ? Loc.S("location_transfer.you_climb_out_of_your_void", ("new_location", newLocation.Name), ("new_district", newDistrict.Name)) : (PendingReason != null ? Loc.S("location_transfer.you_arrive_at_in", ("new_location", newLocation.Name), ("new_district", newDistrict.Name), ("pending_reason", PendingReason)) : Loc.S("location_transfer.you_arrive_at_on_the_outskirts", ("new_location", newLocation.Name), ("new_district", newDistrict.Name))))), Color.LightBlue, new EntityList<Entity>() { }));


            LastTravelActMsg = "";

            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                a.District = newDistrict;
                a.Location = newLocation;
            }
            Captives.Travelled(newLocation, newDistrict);   // whoever's on a rope comes along

            Game1.GameWorld.GamePlayerAssociation.ActiveParty.CurrentlyMarkedRegions.Remove(newLocation.Region);

            // Select a random architect from the active party
            Architect Announcer = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[
                Game1.GameWorld.rnd.Next(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Count)
            ];

            string commentString = ArrivalComment(newLocation);

            // If a valid comment string is found, run TryComment
            if (!Game1.beta && !string.IsNullOrEmpty(commentString))
            {
                Announcer.TryComment(commentString, 100);
            }


            string structureType = newLocation.AllStructures.Count == 1 ? newLocation.AllStructures[0].Type : "none";

            bool IsScary = structureType == "bastion" || structureType == "commune" || structureType == "core" ||
                                    structureType == "fort" || structureType == "fortress" || structureType == "heart" ||
                                    structureType == "keep" || structureType == "monastery" || structureType == "monument" ||
                                    structureType == "hoard" || structureType == "outpost" || structureType == "sanctum" ||
                                    structureType == "scaffold" || structureType == "scum" || structureType == "spire" ||
                                    structureType == "stronghold" || structureType == "archway" || structureType == "hallway" || structureType == "toroid" || structureType == "towers" || structureType == "pyramid";

            if (IsScary)
            {
                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("dangerousapproach", "");
            }


            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                a.LocationsVisited++;


                if (a.ReadyToTriggerMessageForCalamityInfoAfterReturn)
                {
                    a.CompanionMessage("calamityinfoafterreturn", "");
                }

                if (a.CountUniqueAbilities() > 1 && a.LocationsVisited > 2 && a.CombatCycles > 0)
                {
                    a.CompanionMessage("combatlens", "");
                }
            }




            // Define the blocks on the outskirts of a 7x7 district grid
            List<int> outskirtsBlockIndexes = new List<int>
            {
                // Top row and bottom row
                0, 1, 2, 3, 4, 5, 6, 42, 43, 44, 45, 46, 47, 48,
                // Left column and right column, excluding corners already included
                7, 14, 21, 28, 35, 13, 20, 27, 34, 41
            };

            // randomly pick one block from the outskirts
            Block arrivalBlock;
            if (PendingArrival != null)
            {
                arrivalBlock = PendingArrival.Value.B;
            }
            else
            {
                int randomBlockIndex = outskirtsBlockIndexes[Game1.r.Next(outskirtsBlockIndexes.Count())];
                arrivalBlock = newDistrict.DistrictMap[randomBlockIndex];
            }




            List<string> locationTypes = new List<string>
{
    "fortress",
    "core",
    "monument",
    "sanctum",
    "stronghold"
};

            if (locationTypes.Contains(newLocation.Type))
            {
                GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("superiorarmor", "");
            }
            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Count > 0)
            {
                GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("tabintrigue", "");
            }
            if(newLocation.Type == "stronghold")
            {
                GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("pylondefense", "");
            }

            // Load the new location and update all architects
            newDistrict.Load();
            Realms.RealmRuntime.OnEnterLocation(newLocation);

            if (LoadedHooks.Count > 0 && MostRecentPartyTurnArchitect.LocationsVisited > 3)
            {
                { }   // (tip removed)
            }

            foreach (Architect architect in GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                if (!(architect.FractalCycles > 0))
                {
                    architect.Location = newLocation;
                    architect.District = newDistrict;
                    architect.Block = arrivalBlock;  // Set all architects to the randomly selected outskirts block
                    architect.TryingToTravel = false;  // Reset travel intent

                    Room arrivalRoom = PendingArrival?.R ?? PendingArrival?.S?.Rooms.FirstOrDefault();
                    if (PendingArrival != null)
                    {
                        architect.Room = arrivalRoom; // entered like Architect.Enter: listed in the room
                    }
                    if (arrivalRoom != null)
                    {
                        arrivalRoom.Architects.Add(architect);
                    }
                    else
                    {
                        architect.Block.Architects.Add(architect);
                    }
                    if (architect.CarryingEntity is Architect carried)
                    {
                        carried.Block = arrivalBlock;
                        carried.Room = null;
                    } // still in their arms

                    int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
                    int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);
                    string Date = "(" + Month + "/" + Year + ")";
                    Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + architect.Name + (" " + Loc.En("location_transfer.arrived_in") + " ") + architect.Location.Name + ".", architect.Location.Region, new EntityList<Entity>() { architect, architect.Location }));
                }
            }


            Pirates.PlaceOnArrival(newDistrict, arrivalBlock);   // came by sea: the vessel is here too (Pirates.cs)

            // the danger snapshot for this visit, and one short line saying how it compares (Threat.cs)
            Threat.Note(newLocation);
            FightLog.Entered(newLocation);   // death recap: the potions carried in and the place's tier
            foreach (var (line, color) in Threat.ArrivalLines(newLocation))
            {
                Exposition.Add(new TextStorage(line, color, new EntityList<Entity>() { }));
            }

            PendingArrival = null; PendingDest = null; PendingReason = null; Busy = false;

            StateToSwitchTo = "exposition";
            GameStateSwitchTicks = -25;

        }

        public static string ArrivalComment(Location newLocation)
        {
            // Get the type of the new location
            string Type = newLocation.Type.ToLower();
            string commentString = null;

            // List of location-specific strings
            List<string> primaryLocations = new List<string>
                    {
                        "arriveluminarchtown", "arriveluminarchcity", "arrivenightfelltown", "arrivenightfellcity",
                        "arrivearchaixtown", "arrivearchaixcity", "arriveluminarchvillage", "arriveluminarchcamp",
                        "arrivenightfellvillage", "arrivenightfellcamp", "arrivearchaixvillage", "arrivearchaixcamp"
                    };
            List<string> secondaryLocations = new List<string>
                        {
                            "arrivephotonexuscore", "arrivephotonexusgarrison", "arriveshadecore", "arriveshadegarrison",
                            "arriveisofractalcore", "arriveisofractalgarrison"
                        };
            List<string> flatLocations = new List<string>
{
    "arrivespire", "arrivetower", "arrivehallway", "arrivearchway", "arrivetoroid", "arrivetowers",
    "arrivepyramid", "arrivekeep", "arrivefortress", "arrivemonument", "arrivestronghold",
    "arrivepreserve", "arrivemonastery", "arrivecove", "arrivehoard", "arrivecommune"
};

            // Check if the location type is town, city, village, or camp
            if (Type == "town" || Type == "city" || Type == "village" || Type == "camp")
            {
                // Construct the arrival string and check if it exists in the primary list
                string arrivalString = "arrive" + newLocation.PrimaryRace.Name.ToLower() + Type;
                if (primaryLocations.Contains(arrivalString))
                {
                    commentString = arrivalString;
                }
            }
            else
            {
                // Try "core" and "garrison" for other types of locations
                string baseString = "arrive" + newLocation.PrimaryRace.Name.ToLower();
                if (secondaryLocations.Contains(baseString + "core"))
                {
                    commentString = baseString + "core";
                }
                else if (secondaryLocations.Contains(baseString + "garrison"))
                {
                    commentString = baseString + "garrison";
                }
            }

            if (commentString == null && flatLocations.Contains("arrive" + Type))
            {
                commentString = "arrive" + Type;
            }
            return commentString;
        }

        public static void TransferParty(Location dest, District d, Block b, Structure s, Room r, string reason)
        {
            if (dest == null || GameWorld == null)
            {
                return;
            }
            d ??= b?.District ?? dest.Districts.FirstOrDefault();
            if (d == null)
            {
                return;
            }
            var party = P.Architects;
            var from = party.FirstOrDefault(a => a.IsAlive && a.Location != null)?.Location ?? party.FirstOrDefault()?.Location;
            if (from == null)
            {
                return;
            }
            // off the old block / room lists
            foreach (var a in party.Where(a => !(a.FractalCycles > 0)))
            {
                a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);
                a.Room = null;
            }
            LeaveLocation(from, false);
            P.MapCursorX = dest.X;
            P.MapCursorZ = dest.Z;
            P.MapCursorDistrict = Math.Max(0, dest.Districts.IndexOf(d));
            PendingDest = dest;
            PendingArrival = (b ?? s?.Block ?? r?.Structure?.Block ?? OutskirtsBlock(d), s ?? r?.Structure, r);
            PendingReason = reason;
            Busy = true;
        }

        // A random outskirts block of a district (GameWorld.rnd)
        public static Block OutskirtsBlock(District d)
        {
            var edge = d.DistrictMap.Where(b => b != null && (b.X == 0 || b.X == 6 || b.Z == 0 || b.Z == 6)).OrderBy(b => b.ID).ToList();
            if (edge.Count == 0)
            {
                return d.DistrictMap.FirstOrDefault(b => b != null);
            }
            return edge[GameWorld.rnd.Next(edge.Count)];
        }

        public static bool HoldTurnLoop()
        {
            if (Busy)
            {
                return true;
            }
            if (QueuedTransfer.HasValue)
            {
                var q = QueuedTransfer.Value;
                QueuedTransfer = null;
                TransferParty(q.L, q.D, q.B, q.S, q.R, q.Reason);
                return true;
            }
            return false;
        }
    }

    public static class Relocation
    {
        public static void MoveWithin(Architect a, Block b, Structure s, Room r)
        {
            if (a == null)
            {
                return;
            }
            if (r == null && s != null)
            {
                r = s.Rooms.FirstOrDefault();
            }
            if (r != null)
            {
                b = r.Structure?.Block ?? b;
            }
            if (b == null)
            {
                return;
            }
            var party = GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            var fromRoom = a.Room; var fromBlock = a.Block;
            bool changed = fromRoom != r || fromBlock != b;
            bool hearIt = party != null && party.Any(p => (p.Block == fromBlock && p.Room == fromRoom) || (p.Block == b && p.Room == r));

            fromRoom?.Architects.Remove(a);
            fromBlock?.Architects.Remove(a);
            a.Block = b;
            a.Room = r;
            var list = r != null ? r.Architects : b.Architects;
            if (!list.Contains(a))
            {
                list.Add(a);
            }
            if (!changed)
            {
                return;
            }

            a.CurrentlyMovingPlace = "none";
            foreach (Object o in a.BodyParts) o.UpdateExposure(-9999);   // as Enter / Exit / doors do
            if (r != null && fromRoom?.Structure != r.Structure)
            {
                Realms.RealmRuntime.OnEnterStructure(a, r.Structure);
            }

            // anyone on their rope comes along (Captives.Follow moves them beside their holder)
            foreach (var t in Captives.LedBy(a).Where(t => t.District == a.District).ToList()) Captives.Follow(t);

            // group travel: a jump nobody can repeat step by step
            if (GroupTravel.On && party != null && party.Contains(a))
            {
                GroupTravel.End(Loc.S("location_transfer.vanished_from_the_group_group_travel", ("name", a.Name)));
            }
            a.NextMoveOrder = ("", null);

            if (hearIt && (fromRoom != null || r != null) && Game1.DoorSound1 != null)
            {
                Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                a.StepSound(1);
            }
        }
    }
}
