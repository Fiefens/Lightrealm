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
    public static class GroupTravel
    {
        public static int LeaderId;
        public static bool On => LeaderId != 0;

        // host: the open request
        static int _askingPlayer = -1;
        static readonly HashSet<int> _yes = new HashSet<int>();
        // everyone: a request waiting for my answer
        public static int AskFrom = -1;
        // ethereality "crossing" asks the party the same way
        static int _crossDest;
        public static int AskCrossDest;
        // Path of Void "enter void" (The Deep) asks the same way: the destination void (object ID)
        static int _voidDest;
        public static int AskVoidDest;

        public static void Reset() { LeaderId = 0; _askingPlayer = -1; _yes.Clear(); AskFrom = -1; _crossDest = 0; AskCrossDest = 0; _voidDest = 0; AskVoidDest = 0; Game1.MassTravelOrderMode = false; }

        public static void RequestVoid(int voidId)
        {
            if (Multiplayer.Players.Count > 1)
            {
                Game1.MakeLocalObservation(Loc.S("group_travel.you_asked_everyone_to_step_through"), UITheme.Lore, new EntityList<Entity>());
            }
            Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "voidrequest", Void = voidId }));
        }

        public static void RequestCrossing(int destId)
        {
            if (Multiplayer.Players.Count > 1)
            {
                Game1.MakeLocalObservation(Loc.S("group_travel.you_asked_everyone_to_cross_the"), UITheme.Lore, new EntityList<Entity>());
            }
            Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "crossrequest", Dest = destId }));
        }

        static Architect CharOf(int player) =>
            Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects.FirstOrDefault(a => MultiplayerGame.OwnerOf(a) == player && a.IsAlive);

        public static bool AllTogether()
        {
            var chars = Multiplayer.Players.Select(p => CharOf(p.Id)).Where(a => a != null).ToList();
            if (chars.Count == 0)
            {
                return false;
            }
            var first = chars[0];
            return chars.All(a => a.Block == first.Block && a.Room == first.Room);
        }

        // the lock was pressed on this copy
        public static void ToggleRequest()
        {
            if (On)
            {
                Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "cancel" }));
                return;
            }
            if (!AllTogether())
            {
                Game1.MakeLocalObservation(Loc.S("group_travel.group_travel_needs_every_player_in"), UITheme.Notice, new EntityList<Entity>());
                return;
            }
            if (Timeline.InCombat)
            {
                Game1.MakeLocalObservation(Loc.S("group_travel.not_in_the_middle_of_a"), UITheme.Notice, new EntityList<Entity>());
                return;
            }
            if (Multiplayer.Players.Count == 1)
            {
                Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "request" }));
                return;
            }
            Game1.MakeLocalObservation(Loc.S("group_travel.you_asked_everyone_to_travel_as"), UITheme.Lore, new EntityList<Entity>());
            Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = "request" }));
        }

        public static void Answer(bool yes)
        {
            if (AskFrom < 0)
            {
                return;
            }
            AskFrom = -1;
            Multiplayer.ToHostOrSelf(NetMsg.Make("grouptravel", new { Op = yes ? "accept" : "decline" }));
        }

        static bool AllSaidYes() => DisturbanceVote.Voters().All(_yes.Contains);

        // host
        public static void HostHandle(NetMsg m, MpPlayer from)
        {
            string op = (string)m.Body["Op"];
            switch (op)
            {
                case "request":
                    if (On)
                    {
                        return;
                    }
                    if (!AllTogether())
                    {
                        Tell(from, Loc.En("group_travel.group_travel_needs_every_player_in"));
                        return;
                    }
                    if (Timeline.InCombat)
                    {
                        Tell(from, Loc.En("group_travel.not_in_the_middle_of_a_2"));
                        return;
                    }
                    _askingPlayer = from.Id;
                    _yes.Clear(); _yes.Add(from.Id);
                    if (AllSaidYes())
                    {
                        Start();
                        return;
                    }
                    var ask = NetMsg.Make("grouptravel", new { Op = "ask", Player = from.Id });
                    Multiplayer.ToAll(ask);
                    MultiplayerGame.ClientHandle(ask);   // the host answers too
                    break;
                case "crossrequest":
                {
                    if (On)
                    {
                        return;
                    }
                    _askingPlayer = from.Id;
                    _crossDest = (int)m.Body["Dest"];
                    _yes.Clear(); _yes.Add(from.Id);
                    if (AllSaidYes())
                    {
                        StartCrossing();
                        return;
                    }
                    var askc = NetMsg.Make("grouptravel", new { Op = "ask", Player = from.Id, Dest = _crossDest });
                    Multiplayer.ToAll(askc);
                    MultiplayerGame.ClientHandle(askc);   // the host answers too
                    break;
                }
                case "voidrequest":
                {
                    if (On)
                    {
                        return;
                    }
                    _askingPlayer = from.Id;
                    _crossDest = 0;
                    _voidDest = (int)m.Body["Void"];
                    _yes.Clear(); _yes.Add(from.Id);
                    if (AllSaidYes())
                    {
                        StartVoid();
                        return;
                    }
                    var askv = NetMsg.Make("grouptravel", new { Op = "ask", Player = from.Id, Void = _voidDest });
                    Multiplayer.ToAll(askv);
                    MultiplayerGame.ClientHandle(askv);   // the host answers too
                    break;
                }
                case "accept":
                    if (_askingPlayer < 0)
                    {
                        return;
                    }
                    _yes.Add(from.Id);
                    if (AllSaidYes())
                    {
                        if (_voidDest != 0)
                        {
                            StartVoid();
                        }
                        else if (_crossDest != 0)
                        {
                            StartCrossing();
                        }
                        else
                        {
                            Start();
                        }
                    }
                    break;
                case "decline":
                    if (_askingPlayer < 0)
                    {
                        return;
                    }
                    var asker = Multiplayer.Player(_askingPlayer);
                    _askingPlayer = -1; _crossDest = 0; _voidDest = 0;
                    var no = NetMsg.Make("grouptravel", new { Op = "declined", By = from.Name });
                    Multiplayer.ToAll(no); MultiplayerGame.ClientHandle(no);
                    break;
                case "cancel":
                    if (On)
                    {
                        MultiplayerGame.Submit("grouptravel", 0, "", new { Op = "end", By = from.Id });
                    }
                    break;
            }
        }

        static void Start()
        {
            var leader = CharOf(_askingPlayer);
            _askingPlayer = -1;
            if (leader == null)
            {
                return;
            }
            MultiplayerGame.Submit("grouptravel", 0, "", new { Op = "start", Leader = leader.ID });
        }

        static void StartCrossing()
        {
            var leader = CharOf(_askingPlayer);
            int dest = _crossDest;
            _askingPlayer = -1; _crossDest = 0;
            if (leader == null || dest == 0)
            {
                return;
            }
            MultiplayerGame.Submit("grouptravel", 0, "", new { Op = "crossing", Leader = leader.ID, Dest = dest });
        }

        static void StartVoid()
        {
            var leader = CharOf(_askingPlayer);
            int v = _voidDest;
            _askingPlayer = -1; _voidDest = 0;
            if (leader == null || v == 0)
            {
                return;
            }
            MultiplayerGame.Submit("grouptravel", 0, "", new { Op = "voidtravel", Leader = leader.ID, Void = v });
        }

        static void Tell(MpPlayer p, string text)
        {
            if (p.Id == Multiplayer.LocalId)
            {
                Game1.MakeLocalObservation(text, UITheme.Notice, new EntityList<Entity>());
            }
            else
            {
                Multiplayer.ToPlayer(p, NetMsg.Make("grouptravel", new { Op = "say", Text = text }));
            }
        }

        // everyone
        public static void ClientHandle(NetMsg m)
        {
            switch ((string)m.Body["Op"])
            {
                case "ask":
                {
                    int who = (int)m.Body["Player"];
                    AskCrossDest = m.Body["Dest"] != null ? (int)m.Body["Dest"] : 0;
                    AskVoidDest = m.Body["Void"] != null ? (int)m.Body["Void"] : 0;
                    if (who != Multiplayer.LocalId)
                    {
                        AskFrom = who;
                    }
                    break;
                }
                case "declined":
                    AskFrom = -1; AskCrossDest = 0; AskVoidDest = 0;
                    Multiplayer.Notice(Loc.S("group_travel.declined_group_travel", ("body", (string)m.Body["By"])));
                    break;
                case "say":
                    Game1.MakeLocalObservation((string)m.Body["Text"], UITheme.Notice, new EntityList<Entity>());
                    break;
            }
        }

        // applied on every copy, in order
        public static void Apply(NetAction a)
        {
            string op = (string)a.Data["Op"];
            if (op == "voidtravel")
            {
                // everyone agreed: the party steps through the void (PathVoid), on every copy alike
                AskFrom = -1; AskVoidDest = 0;
                var walker = Entity.EntityGetOrNull<Architect>((int)a.Data["Leader"]);
                var dest = Entity.EntityGetOrNull<Object>((int)a.Data["Void"]);
                if (walker != null && walker.IsAlive)
                {
                    PathVoid.Travel(walker, dest);
                }
                return;
            }
            if (op == "crossing")
            {
                // everyone agreed: the party crosses together (PathEthereality), on every copy alike
                AskFrom = -1; AskCrossDest = 0;
                var crosser = Entity.EntityGetOrNull<Architect>((int)a.Data["Leader"]);
                var dest = Entity.EntityGetOrNull<Location>((int)a.Data["Dest"]);
                if (crosser != null && crosser.IsAlive)
                {
                    PathEthereality.BeginCrossing(crosser, dest);
                }
                return;
            }
            if (op == "start")
            {
                AskFrom = -1;
                var leader = Entity.EntityGetOrNull<Architect>((int)a.Data["Leader"]);
                if (leader == null || !leader.IsAlive)
                {
                    return;
                }
                if (Timeline.InCombat)
                {
                    Multiplayer.Notice(Loc.S("group_travel.someone_is_in_a_fight_no"));
                    return;
                }
                LeaderId = leader.ID;
                Game1.MassTravelOrderMode = true;
                foreach (var x in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects) x.NextMoveOrder = ("", null);
                Timeline.Unite(Loc.En("group_travel.group_travel_everyone_into_the_present"));   // followers stay in the present, linked to the leader
                Multiplayer.Notice(Loc.S("group_travel.group_travel_everyone_follows", ("leader", leader.Name)));
            }
            else
            {
                End((op == "end" ? Loc.S("group_travel.ended_group_travel", ("value", Multiplayer.Player((int)a.Data["By"])?.Name ?? "Someone")) : Loc.S("group_travel.group_travel_ended")));
            }
        }

        public static void End(LocString why)
        {
            if (!On)
            {
                return;
            }
            LeaderId = 0;
            Game1.MassTravelOrderMode = false;
            foreach (var x in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects) x.NextMoveOrder = ("", null);
            Multiplayer.Notice(why);
        }

        public static void BeforeAction(NetAction a, Architect actor)
        {
            if (!On || actor == null)
            {
                return;
            }
            if (actor.ID != LeaderId && (a.Kind == "cmd" || a.Kind == "move" || a.Kind == "enter"))
            {
                End(Loc.S("group_travel.went_their_own_way_group_travel", ("actor", actor.Name)));
                return;
            }
            if (actor.ID == LeaderId && !AllTogether())
            {
                End(Loc.S("group_travel.the_group_got_separated_group_travel"));
            }
        }

        // After the leader steps: everyone else repeats it on their turn
        public static void AfterMove(Architect actor, string dir)
        {
            if (!Game1.MassTravelOrderMode || actor == null)
            {
                return;
            }
            foreach (var x in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                if (x != actor)
                {
                    x.NextMoveOrder = (dir, null);
                }
        }

        // the Accept / Decline prompt
        static readonly Rectangle Panel = new Rectangle(1280 - 450, 180, 900, 200);
        static Rectangle AcceptBtn => new Rectangle(Panel.X + 60, Panel.Bottom - 84, 360, 64);
        static Rectangle DeclineBtn => new Rectangle(Panel.Right - 420, Panel.Bottom - 84, 360, 64);

        public static bool UpdatePrompt(Point mouse, bool click)
        {
            if (AskFrom < 0 || !click)
            {
                return false;
            }
            if (AcceptBtn.Contains(mouse))
            {
                Answer(true);
                return true;
            }
            if (DeclineBtn.Contains(mouse))
            {
                Answer(false);
                return true;
            }
            return false;
        }

        public static void DrawPrompt(SpriteBatch sb, Point mouse)
        {
            if (AskFrom < 0)
            {
                return;
            }
            var p = Multiplayer.Player(AskFrom);
            var crossTo = AskCrossDest != 0 ? Entity.EntityGetOrNull<Location>(AskCrossDest) : null;
            var voidTo = AskVoidDest != 0 ? Entity.EntityGetOrNull<Object>(AskVoidDest) : null;
            UITheme.Panel(sb, Panel, voidTo != null ? Loc.En("group_travel.step_through_the_void") : crossTo != null ? Loc.En("group_travel.cross_the_fractal_realm") : Loc.En("group_travel.group_travel"), true);
            Game1.DrawCenteredTextAtPosition(sb, (voidTo != null ? Loc.T("group_travel.wants_to_take_everyone_through_their", ("value", p?.Name ?? "Someone"), ("place_name", PathVoid.PlaceName(voidTo))) : (crossTo != null ? Loc.T("group_travel.wants_to_take_everyone_through_the", ("value", p?.Name ?? "Someone"), ("cross_to", crossTo.Name)) : Loc.T("group_travel.wants_everyone_to_follow_them_as", ("value", p?.Name ?? "Someone")))), Panel.Center.X, Panel.Y + 70, Game1.BabyShibafont, UITheme.Text);
            foreach (var (r, t) in new[] { (AcceptBtn, "Accept"), (DeclineBtn, "Decline") })
            {
                bool hov = r.Contains(mouse);
                UITheme.ButtonFrame(sb, r, hov, false);
                var sz = Game1.Shibafont.MeasureString(Loc.Show(t));
                sb.DrawString(Game1.Shibafont, Loc.Show(t), new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
        }
    }

    public static class MapPing
    {
        sealed class Ping { public int Player, X, Z; public DateTime At; }
        static readonly List<Ping> _pings = new List<Ping>();

        public static void Receive(int player, int x, int z)
        {
            _pings.RemoveAll(p => p.Player == player);
            _pings.Add(new Ping { Player = player, X = x, Z = z, At = DateTime.UtcNow });
            var w = Game1.GameWorld;
            LocString where = Loc.S("group_travel.somewhere");
            if (w != null && x >= 0 && z >= 0 && x < w.Width && z < w.Length)
            {
                var t = w.WorldMap[x + z * w.Width];
                where = (t.Location != null ? t.Location.Name : Loc.S("group_travel.that", ("biome", t.Biome)));
            }
            Multiplayer.Notice(Loc.S("group_travel.would_like_to_go_to", ("value", Multiplayer.Player(player)?.Name ?? "Someone"), ("where", where)));
        }

        public static bool TileAt(Point m, out int x, out int z)
        {
            x = z = -1;
            var w = Game1.GameWorld;
            if (w == null)
            {
                return false;
            }
            for (int zz = 0; zz < w.Length; zz++)
            {
                int top = Game1.RegionYMod + zz * Game1.TileZDistance;
                if (m.Y < top || m.Y >= top + Game1.TileSize)
                {
                    continue;
                }
                for (int xx = 0; xx < w.Width; xx++)
                {
                    int left = Game1.RegionXMod + xx * Game1.TileXDistance + (zz % 2 == 1 ? Game1.TileXDistance / 2 : 0);
                    if (m.X >= left && m.X < left + Game1.TileSize)
                    {
                        x = xx;
                        z = zz;
                        return true;
                    }
                }
            }
            return false;
        }

        public static void Draw(SpriteBatch sb)
        {
            if (Game1.GameState != "travelmenu")
            {
                return;
            }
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
                var sz = Game1.BabyShibafont.MeasureString(Loc.Show(name));
                sb.DrawString(Game1.BabyShibafont, Loc.Show(name), new Vector2(c.X - sz.X / 2, c.Y - 44), col);
            }
        }
    }
}
