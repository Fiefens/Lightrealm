using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class Fire
    {
        public const int BurnCycles = 600, SpreadAfter = 200;

        static World W => Game1.GameWorld;

        public static int Index(Room r) => r?.Structure?.Rooms.IndexOf(r) ?? -1;
        public static bool Burning(Room r) => r?.Structure?.RoomFire != null && r.Structure.RoomFire.ContainsKey(Index(r));
        public static bool BurntOut(Room r) => r?.Structure != null && (r.Structure.Burned || (r.Structure.BurntRooms?.Contains(Index(r)) ?? false));
        // 0..1, how far along the room's fire is
        public static float Strength(Room r) => Burning(r) ? (float)Math.Clamp((W.Cycle - r.Structure.RoomFire[Index(r)]) / BurnCycles, 0.1, 1.0) : 0f;

        // the raze command: set this room alight
        public static bool Light(Architect by, Room r, bool announce = true)
        {
            var s = r?.Structure;
            if (s == null)
            {
                if (announce)
                {
                    by?.AnnounceToParty(Loc.S("fire.there_s_nothing_here_that_would"), Color.Orange, new EntityList<Entity>());
                }
                return false;
            }
            if (BurntOut(r))
            {
                if (announce)
                {
                    by?.AnnounceToParty(Loc.S("fire.this_room_has_already_burnt"), Color.Gray, new EntityList<Entity>());
                }
                return false;
            }
            if (Burning(r))
            {
                if (announce)
                {
                    by?.AnnounceToParty(Loc.S("fire.this_room_is_already_burning"), Color.Orange, new EntityList<Entity>());
                }
                return false;
            }
            s.RoomFire ??= new Dictionary<int, double>();
            s.RoomFire[Index(r)] = W.Cycle;
            if (by != null)
            {
                by.CooldownCycles += 30;
                if (announce)
                {
                    by.AnnounceToParty(Loc.S("fire.sets_the_room_alight_flames_run", ("by", Game1.Capitalize(by.ReferredToNames[0]))), Color.OrangeRed, new EntityList<Entity>() { by });
                }
                try
                {
                    if (Game1.LocalUi(by))
                    {
                        Fx.DiamondFx.Kindle(by);
                    }
                }
                catch { }
            }
            Quests.QuestRuntime.Interacted(by, s, "raze");
            return true;
        }

        // every quest tick: fires in loaded districts burn on
        public static void Update()
        {
            if (W == null)
            {
                return;
            }
            var districts = Game1.LoadedArchitects.Select(a => a?.District).Where(d => d != null && d.IsLoaded).Distinct().OrderBy(d => d.ID).ToList();
            foreach (var d in districts)
            {
                var structs = d.Location?.AllStructures?.Where(s => s?.Block?.District == d && s.RoomFire != null && s.RoomFire.Count > 0 && s.Rooms.Count > 0).OrderBy(s => s.ID).ToList();
                if (structs == null)
                {
                    continue;
                }
                foreach (var s in structs) Burn(s);
            }
        }

        static void Burn(Structure s)
        {
            double now = W.Cycle;
            foreach (var (idx, lit) in s.RoomFire.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value)).ToList())
            {
                if (idx < 0 || idx >= s.Rooms.Count)
                {
                    s.RoomFire.Remove(idx);
                    continue;
                }
                var r = s.Rooms[idx];
                double age = now - lit;
                // everyone in it is scorched
                var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
                foreach (var a in r.Architects.Where(a => a != null && a.IsAlive).OrderBy(a => a.ID).ToList())
                {
                    if (age >= 20 && Flees(a, party))
                    {
                        r.Architects.Remove(a);
                        a.Room = null;
                        var b = s.Block;
                        if (b != null && a.Block != b)
                        {
                            a.Block = b;
                        }
                        if (a.Block != null && !a.Block.Architects.Contains(a))
                        {
                            a.Block.Architects.Add(a);
                        }
                        a.Task = "idle"; a.CyclesLeftInTask = 600; a.TargetObject = null;
                        a.Target = (a.Location, a.District, a.Block, null);   // (and stays out: not straight back in for a drink)
                        a.CooldownCycles += 10;
                        if (party != null && party.Any(p => p.IsAlive && p.Room?.Structure == s))
                        {
                            party.First(p => p.IsAlive && p.Room?.Structure == s).AnnounceToParty(Loc.S("fire.flees_the_flames", ("name", Game1.Capitalize(a.ReferredToNames[0]))), Color.Orange, new EntityList<Entity>() { a });
                        }
                        continue;
                    }
                    a.Energy -= Math.Min(a.Energy, 1.5m);
                    if (age > 60 && a.FireSeconds < 10)
                    {
                        a.AddFire(15);
                    }
                    if (a.Energy <= 0)
                    {
                        a.Energy = 0;
                    }
                }
                // it spreads through the doors
                if (age >= SpreadAfter)
                {
                    foreach (var door in r.Objects.OfType<Door>().Where(x => x.DestinationRoom?.Structure == s).OrderBy(x => x.ID))
                    {
                        var next = door.DestinationRoom;
                        if (!Burning(next) && !BurntOut(next))
                        {
                            s.RoomFire[Index(next)] = now;
                            Notice(s, next, Loc.S("fire.the_fire_spreads_into_the_next"));
                        }
                    }
                }
                if (age >= BurnCycles)
                {
                    s.RoomFire.Remove(idx);
                    s.BurntRooms ??= new List<int>();
                    if (!s.BurntRooms.Contains(idx))
                    {
                        s.BurntRooms.Add(idx);
                    }
                    // what would burn is scorched
                    foreach (var o in r.Objects.Where(o => !(o is Door) && !o.Type.Contains("door") && o.Type != "staircase" && o.Weight < 1000000)) { o.Burnt = true; o.UpdateNames(true, null, false); }
                    Notice(s, r, Loc.S("fire.a_room_burns_out_leaving_ash"));
                }
            }
            // every room burnt: the building stands razed
            if (!s.Burned && s.BurntRooms != null && s.Rooms.Count > 0 && Enumerable.Range(0, s.Rooms.Count).All(i => s.BurntRooms.Contains(i)))
            {
                s.Burned = true;
                s.RoomFire.Clear();
                s.BurnInterior();
                var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
                party?.FirstOrDefault(a => a.IsAlive)?.AnnounceToParty(Loc.S("fire.is_burnt_out", ("value", Game1.Capitalize(s.Name ?? ("the " + s.Type)))), Color.OrangeRed, new EntityList<Entity>() { s });
            }
        }

        static bool Flees(Architect a, EntityList<Architect> party)
        {
            if (party != null && party.Contains(a))
            {
                return false;
            }
            if (a.Bound || a.UnconsciousCycles > 0 || a.HoldCycles > 0 || a.CooldownCycles > 0 || a.Structure == null)
            {
                return false;
            }
            if (Game1.GameWorld.ConstructRaces.Contains(a.Race))
            {
                return false; // (constructs don't mind)
            }
            bool fighting = a.TargetArchitect != null && (a.Task == "killtarget" || a.Task == "disabletarget");
            return !fighting || a.Energy < a.MaxEnergy / 2;
        }

        static void Notice(Structure s, Room r, LocString line)
        {
            var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
            var near = party?.FirstOrDefault(a => a.IsAlive && a.Room?.Structure == s);
            near?.AnnounceToParty(line, Color.Orange, new EntityList<Entity>());
        }

        public static void Draw(Architect viewer, float dt)
        {
            var r = viewer?.Room;
            if (r == null)
            {
                return;
            }
            float y = Game1.RoomAndObjectOffset + Game1.roomHeightAdj;   // the room's shift on screen (as its floor and doors)
            if (Burning(r))
            {
                Fx.DiamondFx.Blaze(dt, Strength(r), false, y);
            }
            else if (BurntOut(r))
            {
                Fx.DiamondFx.Blaze(dt, 0, true, y);
            }
        }
    }
}
