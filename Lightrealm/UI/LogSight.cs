using System.Collections.Generic;

namespace Lightrealm
{
    public static class LogSight
    {
        // an entity announcing something itself (AnnounceToParty)
        public static Entity Source;
        // the character the turn loop is currently updating
        public static Architect LoopNarrator;
        // > 0: lines are made for everyone (votes, session notices)
        public static int Everyone;

        public static bool On => Multiplayer.Active && Multiplayer.Phase == "game"
                                 && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects != null;

        // this player's characters (multiplayer)
        public static List<Architect> Mine()
        {
            var list = new List<Architect>();
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null)
            {
                return list;
            }
            foreach (var a in party)
            {
                if (a != null && MultiplayerGame.IsMine(a))
                {
                    list.Add(a);
                }
            }
            return list;
        }

        public static bool Unseen(EntityList<Entity> subjects)
        {
            if (Everyone > 0 || !On)
            {
                return false;
            }
            var mine = Mine();
            if (mine.Count == 0)
            {
                return false;
            }

            Entity src = Source ?? (Entity)CommandProcessor.CurrentExecutor ?? (Entity)Game1.ObservationActor ?? LoopNarrator;
            if (src is Architect sa && mine.Contains(sa))
            {
                return false;
            }
            if (subjects != null)
            {
                foreach (var e in subjects)
                    if (e is Architect ea && mine.Contains(ea))
                    {
                        return false;
                    }
            }

            if (!Where(src, out var block, out var room))
            {
                bool found = false;
                if (subjects != null)
                {
                    foreach (var e in subjects)
                        if (Where(e, out block, out room))
                        {
                            found = true;
                            break;
                        }
                }
                if (!found)
                {
                    return false;
                }
            }

            // a character that just moved
            Block block2 = null; Room room2 = null;
            if (src is Architect mover && mover.BlockLastCycle != null && (mover.BlockLastCycle != block || mover.RoomLastCycle != room))
            {
                block2 = mover.BlockLastCycle;
                room2 = mover.RoomLastCycle;
            }

            foreach (var m in mine)
            {
                var mb = m.Block;
                if (mb == null)
                {
                    return false; // on the map / between places: no "here" to compare
                }
                if (mb == block && m.Room == room)
                {
                    return false; // same block, same side of the walls
                }
                if (block2 != null && mb == block2 && m.Room == room2)
                {
                    return false;
                }
            }
            return true;
        }

        // the block (and room, null = outside) an entity is in
        static bool Where(Entity e, out Block block, out Room room)
        {
            block = null; room = null;
            for (int depth = 0; e != null && depth < 6; depth++)
            {
                switch (e)
                {
                    case Architect a:
                        block = a.Block; room = a.Room;
                        return block != null;
                    case Object o:
                        // held / worn / a body part
                        if (o.Owner != null && o.Owner != o)
                        {
                            e = o.Owner;
                            continue;
                        }
                        room = o.Room;
                        block = o.Block ?? o.Room?.Structure?.Block;
                        return block != null;
                    case Room r:
                        room = r; block = r.Structure?.Block;
                        return block != null;
                    case Block b:
                        block = b;
                        return true;
                    default:
                        return false;
                }
            }
            return false;
        }

        // whether the log shows this line on this screen
        public static bool Shows(TextStorage t) => t != null && !t.Unseen && !t.BlindHidden;

        // blindness (multiplayer): your own characters' eyes, not whoever's turn it is

        static bool _wasBlind;

        public static void BlindPass(List<TextStorage> lines, int from)
        {
            var mine = Mine();
            bool blind = mine.Count > 0;
            foreach (var m in mine)
            {
                if (m.BlindCycles <= 0 || !m.IsAlive)
                {
                    blind = false;
                    break;
                }
            }
            if (blind)
            {
                for (int i = from; i < lines.Count; i++)
                    if (lines[i] != null && !lines[i].Local)
                    {
                        lines[i].BlindHidden = true;
                    }
            }
            else if (_wasBlind)
            {
                foreach (var t in lines) if (t != null) t.BlindHidden = false;   // sight back: what happened meanwhile shows
            }
            _wasBlind = blind;
        }
    }
}
