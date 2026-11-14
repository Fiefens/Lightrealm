using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NetAction = Lightrealm.MultiplayerGame.NetAction;

namespace Lightrealm
{
    /// <summary>
    /// Multiplayer's version of the travel lock. A player asks (the lock in the middle of the movement pad, or right
    /// Ctrl); it only works when every player's character is on the same block, or in the same room. Everyone else
    /// gets Accept / Decline. If all accept, the asker leads: their steps and doors are repeated by everyone else's
    /// characters (the same NextMoveOrder mechanism the singleplayer lock uses). It ends when anyone cancels (the lock
    /// again), when someone other than the leader acts on their own, or when the group gets split up.
    /// </summary>
    public static class GroupTravel
    {
        /// <summary>The leading character while group travel is on (0 = off). Part of the shared state: only set by applied actions.</summary>
        public static int LeaderId;
        public static bool On => LeaderId != 0;

        // host: the open request
        static int _askingPlayer = -1;
        static readonly HashSet<int> _yes = new HashSet<int>();
        // everyone: a request waiting for my answer
        public static int AskFrom = -1;

        public static void Reset() { LeaderId = 0; _askingPlayer = -1; _yes.Clear(); AskFrom = -1; Game1.MassTravelOrderMode = false; }

        static Architect CharOf(int player) =>
            Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects.FirstOrDefault(a => MultiplayerGame.OwnerOf(a) == player && a.IsAlive);

        /// <summary>Every player's character in the same place (same block, and the same room or both outside).</summary>
        public static bool AllTogether()
        {
            var chars = Multiplayer.Players.Select(p => CharOf(p.Id)).Where(a => a != null).ToList();
            if (chars.Count == 0) return false;
            var first = chars[0];
            return chars.All(a => a.Block == first.Block && a.Room == first.Room);
        }

        /// <summary>The lock was pressed on this copy.</summary>
        public static void ToggleRequest()
        {
            if (On) { Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "cancel" })); return; }
            if (!AllTogether()) { Game1.MakeLocalObservation("Group travel needs every player in the same place (the same block, or the same room).", UITheme.Notice, new EntityList<Entity>()); return; }
            if (Multiplayer.Players.Count == 1) { Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "request" })); return; }
            Game1.MakeLocalObservation("You asked everyone to travel as a group, following you.", UITheme.Lore, new EntityList<Entity>());
            Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "request" }));
        }

        public static void Answer(bool yes)
        {
            if (AskFrom < 0) return;
            AskFrom = -1;
            Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = yes ? "accept" : "decline" }));
        }

        // ------------------------------------------------------------------ host
        public static void HostHandle(NetMsg m, MpPlayer from)
        {
            string op = (string)m.Body["Op"];
            switch (op)
            {
                case "request":
                    if (On || _askingPlayer >= 0) return;
                    if (!AllTogether()) { Tell(from, "Group travel needs every player in the same place."); return; }
                    _askingPlayer = from.Id;
                    _yes.Clear(); _yes.Add(from.Id);
                    if (Multiplayer.Players.All(p => _yes.Contains(p.Id))) { Start(); return; }
                    var ask = NetMsg.Make("grouptravel", new { Op = "ask", Player = from.Id });
                    Multiplayer.ToAll(ask);
                    MultiplayerGame.ClientHandle(ask);   // the host answers too
                    break;
                case "accept":
                    if (_askingPlayer < 0) return;
                    _yes.Add(from.Id);
                    if (Multiplayer.Players.All(p => _yes.Contains(p.Id))) Start();
                    break;
                case "decline":
                    if (_askingPlayer < 0) return;
                    var asker = Multiplayer.Player(_askingPlayer);
                    _askingPlayer = -1;
                    var no = NetMsg.Make("grouptravel", new { Op = "declined", By = from.Name });
                    Multiplayer.ToAll(no); MultiplayerGame.ClientHandle(no);
                    break;
                case "cancel":
                    if (On) MultiplayerGame.Submit("grouptravel", 0, "", new { Op = "end", By = from.Id });
                    break;
            }
        }

        static void Start()
        {
            var leader = CharOf(_askingPlayer);
            _askingPlayer = -1;
            if (leader == null) return;
            MultiplayerGame.Submit("grouptravel", 0, "", new { Op = "start", Leader = leader.ID });
        }

        static void Tell(MpPlayer p, string text)
        {
            if (p.Id == Multiplayer.LocalId) Game1.MakeLocalObservation(text, UITheme.Notice, new EntityList<Entity>());
            else Multiplayer.ToPlayer(p, NetMsg.Make("grouptravel", new { Op = "say", Text = text }));
        }

        // ------------------------------------------------------------------ everyone
        public static void ClientHandle(NetMsg m)
        {
            switch ((string)m.Body["Op"])
            {
                case "ask":
                {
                    int who = (int)m.Body["Player"];
                    if (who != Multiplayer.LocalId) AskFrom = who;
                    break;
                }
                case "declined":
                    AskFrom = -1;
                    Multiplayer.Notice($"{(string)m.Body["By"]} declined group travel.");
                    break;
                case "say":
                    Game1.MakeLocalObservation((string)m.Body["Text"], UITheme.Notice, new EntityList<Entity>());
                    break;
            }
        }

        /// <summary>Applied on every copy, in order.</summary>
        public static void Apply(NetAction a)
        {
            string op = (string)a.Data["Op"];
            if (op == "start")
            {
                LeaderId = (int)a.Data["Leader"];
                Game1.MassTravelOrderMode = true;
                AskFrom = -1;
                var leader = Entity.EntityGet<Architect>(LeaderId);
                Multiplayer.Notice($"Group travel: everyone follows {leader?.Name}.");
            }
            else End(op == "end" ? $"{Multiplayer.Player((int)a.Data["By"])?.Name ?? "Someone"} ended group travel." : "Group travel ended.");
        }

        /// <summary>Ends it (on every copy: only call from applied actions or the shared world).</summary>
        public static void End(string why)
        {
            if (!On) return;
            LeaderId = 0;
            Game1.MassTravelOrderMode = false;
            foreach (var x in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects) x.NextMoveOrder = ("", null);
            Multiplayer.Notice(why);
        }

        /// <summary>Before a turn action is applied: someone else acting on their own, or a split group, ends it.</summary>
        public static void BeforeAction(NetAction a, Architect actor)
        {
            if (!On || actor == null) return;
            if (actor.ID != LeaderId && (a.Kind == "cmd" || a.Kind == "move" || a.Kind == "enter")) { End($"{actor.Name} went their own way; group travel ended."); return; }
            if (actor.ID == LeaderId && !AllTogether()) End("The group got separated; group travel ended.");
        }

        /// <summary>After the leader steps: everyone else repeats it on their turn.</summary>
        public static void AfterMove(Architect actor, string dir)
        {
            if (!Game1.MassTravelOrderMode || actor == null) return;
            foreach (var x in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                if (x != actor) x.NextMoveOrder = (dir, null);
        }

        // ------------------------------------------------------------------ the Accept / Decline prompt
        static readonly Rectangle Panel = new Rectangle(1280 - 450, 180, 900, 200);
        static Rectangle AcceptBtn => new Rectangle(Panel.X + 60, Panel.Bottom - 84, 360, 64);
        static Rectangle DeclineBtn => new Rectangle(Panel.Right - 420, Panel.Bottom - 84, 360, 64);

        /// <summary>Before input is gated, so you can answer even when it isn't your turn. True = the click was used.</summary>
        public static bool UpdatePrompt(Point mouse, bool click)
        {
            if (AskFrom < 0 || !click) return false;
            if (AcceptBtn.Contains(mouse)) { Answer(true); return true; }
            if (DeclineBtn.Contains(mouse)) { Answer(false); return true; }
            return false;
        }

        public static void DrawPrompt(SpriteBatch sb, Point mouse)
        {
            if (AskFrom < 0) return;
            var p = Multiplayer.Player(AskFrom);
            UITheme.Panel(sb, Panel, "Group travel?", true);
            Game1.DrawCenteredTextAtPosition(sb, $"{p?.Name ?? "Someone"} wants everyone to follow them, as a group.", Panel.Center.X, Panel.Y + 70, Game1.BabyShibafont, UITheme.Text);
            foreach (var (r, t) in new[] { (AcceptBtn, "Accept"), (DeclineBtn, "Decline") })
            {
                bool hov = r.Contains(mouse);
                UITheme.ButtonFrame(sb, r, hov, false);
                var sz = Game1.Shibafont.MeasureString(t);
                sb.DrawString(Game1.Shibafont, t, new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
        }
    }

    /// <summary>World-map pings: a non-host clicks a tile; everyone sees a marker with their colour for a few seconds.</summary>
    public static class MapPing
    {
        sealed class Ping { public int Player, X, Z; public DateTime At; }
        static readonly List<Ping> _pings = new List<Ping>();

        public static void Receive(int player, int x, int z)
        {
            _pings.RemoveAll(p => p.Player == player);
            _pings.Add(new Ping { Player = player, X = x, Z = z, At = DateTime.UtcNow });
            var w = Game1.GameWorld;
            string where = "somewhere";
            if (w != null && x >= 0 && z >= 0 && x < w.Width && z < w.Length)
            {
                var t = w.WorldMap[x + z * w.Width];
                where = t.Location != null ? t.Location.Name : "that " + t.Biome;
            }
            Multiplayer.Notice($"{Multiplayer.Player(player)?.Name ?? "Someone"} would like to go to {where}.");
        }

        /// <summary>Which tile is under the mouse on the full world map (the travel menu's layout), or false.</summary>
        public static bool TileAt(Point m, out int x, out int z)
        {
            x = z = -1;
            var w = Game1.GameWorld;
            if (w == null) return false;
            for (int zz = 0; zz < w.Length; zz++)
            {
                int top = Game1.RegionYMod + zz * Game1.TileZDistance;
                if (m.Y < top || m.Y >= top + Game1.TileSize) continue;
                for (int xx = 0; xx < w.Width; xx++)
                {
                    int left = Game1.RegionXMod + xx * Game1.TileXDistance + (zz % 2 == 1 ? Game1.TileXDistance / 2 : 0);
                    if (m.X >= left && m.X < left + Game1.TileSize) { x = xx; z = zz; return true; }
                }
            }
            return false;
        }

        public static void Draw(SpriteBatch sb)
        {
            if (Game1.GameState != "travelmenu") return;
            _pings.RemoveAll(p => (DateTime.UtcNow - p.At).TotalSeconds > 8);
            foreach (var p in _pings)
            {
                var c = new Vector2(Game1.RegionXMod + p.X * Game1.TileXDistance + (p.Z % 2 == 1 ? Game1.TileXDistance / 2 : 0) + Game1.TileSize / 2f,
                                    Game1.RegionYMod + p.Z * Game1.TileZDistance + Game1.TileSize / 2f);
                float t = (float)(DateTime.UtcNow - p.At).TotalSeconds;
                float pulse = 1f + 0.25f * (float)Math.Sin(t * 6);
                var col = Multiplayer.PlayerColor(p.Player) * Math.Clamp(8 - t, 0, 1);
                UITheme.Diamond(sb, c, 34 * pulse, col, true);
                UITheme.Diamond(sb, c, 12, col);
                string name = Multiplayer.Player(p.Player)?.Name ?? "";
                var sz = Game1.BabyShibafont.MeasureString(name);
                sb.DrawString(Game1.BabyShibafont, name, new Vector2(c.X - sz.X / 2, c.Y - 44), col);
            }
        }
    }
}
