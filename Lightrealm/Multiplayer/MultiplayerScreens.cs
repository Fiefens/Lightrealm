using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class MultiplayerScreens
    {
        static string _code = "";
        static string _field = "code";        // which text box takes typing on the join screen
        static LanDiscovery _discovery;
        public static bool ChatOpen;
        static string _draft = "";
        static Point _mouse;
        static bool _click;

        static readonly Rectangle JoinPanel = new Rectangle(680, 260, 1200, 900);
        static Rectangle NameBox => new Rectangle(JoinPanel.X + 60, JoinPanel.Y + 150, 1080, 70);
        static Rectangle CodeBox => new Rectangle(JoinPanel.X + 60, JoinPanel.Y + 300, 1080, 70);
        static Rectangle JoinBtn => new Rectangle(JoinPanel.X + 60, JoinPanel.Bottom - 110, 500, 70);
        static Rectangle BackBtn => new Rectangle(JoinPanel.Right - 560, JoinPanel.Bottom - 110, 500, 70);
        static Rectangle FoundRow(int i) => new Rectangle(JoinPanel.X + 60, JoinPanel.Y + 470 + i * 64, 1080, 56);

        static readonly Rectangle LobbyPanel = new Rectangle(160, 160, 1240, 1120);
        static readonly Rectangle LobbyChat = new Rectangle(1460, 160, 940, 1120);
        static Rectangle CopyBtn => new Rectangle(LobbyPanel.X + 760, LobbyPanel.Y + 130, 200, 64);
        static Rectangle StartBtn => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Bottom - 110, 520, 70);
        internal static Rectangle LeaveBtn => new Rectangle(LobbyPanel.Right - 580, LobbyPanel.Bottom - 110, 520, 70);
        static Rectangle ScalingBox => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 770, 44, 44);
        static Rectangle ScalingRow => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 770, 700, 44);
        // the Timeline option (Timeline.cs) and its cap
        static Rectangle TimelineBox => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 840, 44, 44);
        static Rectangle TimelineRow => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 840, 640, 44);
        // console commands (ConsoleCommands.cs)
        static Rectangle ConsoleBox => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 904, 44, 44);
        static Rectangle ConsoleRow => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 904, 640, 44);
        static Rectangle CapMinus => new Rectangle(LobbyPanel.X + 760, LobbyPanel.Y + 840, 44, 44);
        static Rectangle CapPlus => new Rectangle(LobbyPanel.X + 1000, LobbyPanel.Y + 840, 44, 44);

        static Rectangle GameChat => new Rectangle(45, 372, 590, 38);
        static Rectangle StopTravelBtn => new Rectangle(1280 + 300, 8, 300, 56);
        internal static Rectangle ReconnectBtn => new Rectangle(1280 - 420, 820, 400, 70);
        internal static Rectangle QuitBtn => new Rectangle(1280 + 20, 820, 400, 70);
        internal static Rectangle CarryOnBtn => new Rectangle(1280 - 420, 820, 400, 70);
        static DateTime _pausedSince;
        internal static bool CanCarryOn => Multiplayer.IsHost && Multiplayer.Started && !Multiplayer.EveryoneConnected && Game1.GameWorld?.Campaign == null
                                           && _pausedSince != default && (DateTime.UtcNow - _pausedSince).TotalSeconds >= 15;

        public static void OpenJoin()
        {
            _code = Multiplayer.LastJoinCode ?? "";
            _field = "code";
            Multiplayer.Status = "";
            _discovery?.Dispose();
            _discovery = new LanDiscovery();
            _discovery.Listen();
        }

        static void CloseDiscovery() { _discovery?.Dispose(); _discovery = null; }

        // update
        public static void Update(Game1 game)
        {
            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            _mouse = new Point((int)((Game1.currentMouseState.X - ox) / sx), (int)((Game1.currentMouseState.Y - oy) / sy));
            _click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            var keys = game.KeysNewlyPressed;

            if (Game1.GameState == "joingame")
            {
                UpdateJoin(game, keys);
                return;
            }
            if (_discovery != null)
            {
                CloseDiscovery();
            }
            if (Game1.GameState == "mplobby")
            {
                UpdateLobby(game, keys);
                return;
            }
            if (!Multiplayer.Active)
            {
                ChatOpen = false;
                return;
            }

            // in game: a group-travel question can be answered any time
            DisturbanceVote.HostCheck();   // a vote waiting on someone who isn't there
            MultiplayerGame.WatchForFallen();   // a player whose characters all died
            if (GroupTravel.UpdatePrompt(_mouse, _click))
            {
                var c = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue);
                _click = false;
            }

            // anyone can end group travel, whoever's turn it is
            if (_click && GroupTravel.On && StopTravelBtn.Contains(_mouse))
            {
                GroupTravel.ToggleRequest();
                var c2 = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c2.X, c2.Y, c2.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c2.HorizontalScrollWheelValue);
                _click = false;
            }
            // ... or with the same lock that started it
            if (GroupTravel.On && (Game1.GameState == "partyturn" || Game1.GameState == "otherturn") && !ChatOpen)
            {
                bool padLock = _click && Game1.RectangleCenter.Contains(_mouse);
                if (padLock || keys.Contains(Keys.RightControl))
                {
                    GroupTravel.ToggleRequest();
                    keys.Remove(Keys.RightControl);
                    if (padLock)
                    {
                        var c3 = Game1.currentMouseState;
                        Game1.currentMouseState = new MouseState(c3.X, c3.Y, c3.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c3.HorizontalScrollWheelValue);
                        _click = false;
                    }
                }
            }

            // the pause screen takes the mouse; the chat box takes the keyboard while open
            if (Multiplayer.Started && Multiplayer.EveryoneConnected)
            {
                _pausedSince = default;
            }
            else if (Multiplayer.Started && _pausedSince == default)
            {
                _pausedSince = DateTime.UtcNow;
            }
            if (Multiplayer.Started && !Multiplayer.EveryoneConnected)
            {
                if (_click && !Multiplayer.IsHost && Multiplayer.HostLost && ReconnectBtn.Contains(_mouse))
                {
                    Multiplayer.Reconnect();
                }
                if (_click && QuitBtn.Contains(_mouse))
                {
                    Multiplayer.Leave();
                    Game1.LeaveToTitle();
                    return;
                }
                if (_click && CanCarryOn && CarryOnBtn.Contains(_mouse))
                {
                    MultiplayerGame.ContinueWithoutMissing();
                }
            }
            if (!ChatOpen)
            {
                if (GameHasLog() && (keys.Contains(Keys.OemTilde) || (_click && GameChat.Contains(_mouse))))
                {
                    ChatOpen = true;
                    _draft = "";
                    keys.Clear();
                }
                return;
            }
            if (keys.Contains(Keys.Escape))
            {
                ChatOpen = false;
                keys.Clear();
                return;
            }
            if (keys.Contains(Keys.Enter))
            {
                Multiplayer.SendChat(_draft);
                _draft = "";
                ChatOpen = false;
                keys.Clear();
                return;
            }
            Type(ref _draft, keys, 200);
            keys.Clear();   // nothing typed into chat reaches the game
        }

        static void UpdateJoin(Game1 game, List<Keys> keys)
        {
            if (_discovery == null)
            {
                OpenJoin();
            }
            bool connecting = Multiplayer.Active;
            if (_click && NameBox.Contains(_mouse))
            {
                _field = "name";
            }
            if (_click && CodeBox.Contains(_mouse))
            {
                _field = "code";
            }
            if (keys.Contains(Keys.Tab))
            {
                _field = _field == "code" ? "name" : "code";
            }

            if (!connecting)
            {
                if (_field == "name")
                {
                    Type(ref Multiplayer.LocalName, keys, 16);
                }
                else
                {
                    Type(ref _code, keys, 24);
                }
                var games = _discovery.Games;
                for (int i = 0; i < Math.Min(games.Count, 5); i++)
                    if (_click && FoundRow(i).Contains(_mouse) && games[i].Open)
                    {
                        _code = games[i].Code;
                        StartJoin();
                    }
                if ((keys.Contains(Keys.Enter) || (_click && JoinBtn.Contains(_mouse))) && _code.Trim().Length > 0)
                {
                    StartJoin();
                }
            }
            if (keys.Contains(Keys.Escape) || (_click && BackBtn.Contains(_mouse)))
            {
                Multiplayer.Leave();
                CloseDiscovery();
                Game1.SwitchState("mainscreen", true);
            }
            keys.Clear();
        }

        static void StartJoin()
        {
            if (string.IsNullOrWhiteSpace(Multiplayer.LocalName))
            {
                Multiplayer.LocalName = "Player";
            }
            if (!JoinCodes.TryDecode(_code, out _, out _))
            {
                Multiplayer.SetStatus(Loc.En("multiplayer_screens.that_join_code_isn_t_valid"), true);
                return;
            }
            Multiplayer.JoinSession(_code.Trim().ToUpperInvariant());
        }

        static void UpdateLobby(Game1 game, List<Keys> keys)
        {
            if (!Multiplayer.Active)
            {
                if (Game1.StateToSwitchTo != "mainscreen")
                {
                    Game1.SwitchState("mainscreen", true);
                }
                keys.Clear();
                return;
            }
            if (_click && CopyBtn.Contains(_mouse) && Multiplayer.Net.JoinCode != null)
            {
                CopyToClipboard(Multiplayer.Net.JoinCode);
            }
            bool canStart = Multiplayer.IsHost && Multiplayer.Players.All(p => p.WorldReady);
            if (_click && StartBtn.Contains(_mouse) && canStart)
            {
                Multiplayer.StartGame();
            }
            if (_click && Multiplayer.IsHost && ScalingRow.Contains(_mouse))
            {
                Multiplayer.EnemyScaling = !Multiplayer.EnemyScaling;
                Multiplayer.SendPlayers();
            }
            if (_click && Multiplayer.IsHost && TimelineRow.Contains(_mouse))
            {
                Multiplayer.TimelineMode = !Multiplayer.TimelineMode;
                Multiplayer.SendPlayers();
            }
            if (_click && Multiplayer.IsHost && ConsoleRow.Contains(_mouse))
            {
                Multiplayer.ConsoleOn = !Multiplayer.ConsoleOn;
                ConsoleCommands.Chosen = Multiplayer.ConsoleOn;
                Multiplayer.SendPlayers();
            }
            if (_click && Multiplayer.IsHost && Multiplayer.TimelineMode && (CapMinus.Contains(_mouse) || CapPlus.Contains(_mouse)))
            {
                Multiplayer.TimelineCapSeconds = Math.Clamp(Multiplayer.TimelineCapSeconds + (CapPlus.Contains(_mouse) ? 5 : -5), 5, 120);
                Multiplayer.SendPlayers();
            }
            if (_click && LeaveBtn.Contains(_mouse))
            {
                Multiplayer.Leave();
                Game1.GameWorld = null;
                Game1.SwitchState("mainscreen", true);
                keys.Clear();
                return;
            }
            // the lobby's chat box is always typing
            if (keys.Contains(Keys.Enter))
            {
                Multiplayer.SendChat(_draft);
                _draft = "";
            }
            else
            {
                Type(ref _draft, keys, 200);
            }
            keys.Remove(Keys.Escape);   // leaving is a button
            keys.Clear();
        }

        // drawing
        public static void Draw(SpriteBatch sb)
        {
            Backdrop.DrawPrisms(sb, 0.35f); Backdrop.DrawMenu(sb);
            if (Game1.GameState == "joingame")
            {
                DrawJoin(sb);
            }
            else if (Game1.GameState == "mpcharwait")
            {
                DrawCharWait(sb);
            }
            else
            {
                DrawLobby(sb);
            }
        }

        static void DrawJoin(SpriteBatch sb)
        {
            UITheme.Panel(sb, JoinPanel, Loc.En("multiplayer_screens.join_a_game"), true);
            var small = Game1.BabyShibafont; var big = Game1.Shibafont;
            sb.DrawString(small, Loc.T("multiplayer_screens.your_name"), new Vector2(NameBox.X, NameBox.Y - 34), UITheme.TextMuted);
            TextBox(sb, NameBox, Multiplayer.LocalName, _field == "name");
            sb.DrawString(small, Loc.T("multiplayer_screens.join_code_the_host_sees_it"), new Vector2(CodeBox.X, CodeBox.Y - 34), UITheme.TextMuted);
            TextBox(sb, CodeBox, _code, _field == "code");

            sb.DrawString(small, Loc.T("multiplayer_screens.games_on_this_network"), new Vector2(FoundRow(0).X, FoundRow(0).Y - 40), UITheme.TextMuted);
            var games = _discovery?.Games ?? new List<LanDiscovery.Found>();
            if (games.Count == 0)
            {
                sb.DrawString(small, Loc.T("multiplayer_screens.none_found_yet_ask_the_host"), new Vector2(FoundRow(0).X + 10, FoundRow(0).Y + 14), UITheme.TextFaint);
            }
            for (int i = 0; i < Math.Min(games.Count, 5); i++)
            {
                var r = FoundRow(i); var g = games[i];
                bool hov = r.Contains(_mouse) && g.Open;
                UITheme.Fill(sb, r, hov ? UITheme.AccentDim * 0.6f : Color.Black * 0.3f);
                UITheme.Outline(sb, r, hov ? UITheme.Accent : UITheme.EdgeDim);
                sb.DrawString(big, Loc.T("multiplayer_screens.s_game", ("host_name", g.HostName)), new Vector2(r.X + 16, r.Y + 10), g.Open ? UITheme.Text : UITheme.TextFaint);
                string right = (g.Console ? (Loc.En("multiplayer_screens.console_commands_on") + "   ") : "") + (g.Open ? $"{g.Players}/{Multiplayer.MaxPlayers} players   {g.Code}" : "started");
                var sz = small.MeasureString(Loc.Show(right));
                sb.DrawString(small, Loc.Show(right), new Vector2(r.Right - 16 - sz.X, r.Y + 18), UITheme.TextMuted);
            }

            string status = Multiplayer.Status;
            if (!string.IsNullOrEmpty(status))
            {
                Game1.DrawCenteredTextAtPosition(sb, status, JoinPanel.Center.X, JoinBtn.Y - 60, small, Multiplayer.StatusIsError ? UITheme.Danger : UITheme.Notice);
            }
            Btn(sb, JoinBtn, (Multiplayer.Active ? Loc.T("multiplayer_screens.connecting") : Loc.T("multiplayer_screens.join")), !Multiplayer.Active && _code.Trim().Length > 0);
            Btn(sb, BackBtn, Loc.T("multiplayer_screens.back"), true);
        }

        static void DrawLobby(SpriteBatch sb)
        {
            var small = Game1.BabyShibafont; var big = Game1.Shibafont;
            UITheme.Panel(sb, LobbyPanel, Loc.En("multiplayer_screens.multiplayer_lobby"), true);
            if (Multiplayer.IsHost)
            {
                sb.DrawString(small, Loc.T("multiplayer_screens.join_code_share_it_with_the"), new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 100), UITheme.TextMuted);
                sb.DrawString(big, Multiplayer.Net?.JoinCode ?? "", new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 140), UITheme.Accent);
                Btn(sb, CopyBtn, Loc.T("multiplayer_screens.copy"), true);
                sb.DrawString(small, Loc.T("multiplayer_screens.players_on_this_network_can_also"), new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 210), UITheme.TextFaint);
            }
            else
            {
                string s = (string.IsNullOrEmpty(Multiplayer.Status) ? Loc.T("multiplayer_screens.waiting_for_the_host_to_start") : Multiplayer.Status);
                sb.DrawString(big, Loc.Show(s), new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 140), Multiplayer.StatusIsError ? UITheme.Danger : UITheme.Text);
            }

            for (int i = 0; i < Multiplayer.MaxPlayers; i++)
            {
                var r = new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 300 + i * 110, 1120, 90);
                UITheme.Fill(sb, r, Color.Black * 0.3f);
                UITheme.Outline(sb, r, UITheme.EdgeDim);
                var p = i < Multiplayer.Players.Count ? Multiplayer.Players[i] : null;
                if (p == null)
                {
                    sb.DrawString(small, Loc.T("multiplayer_screens.open_slot"), new Vector2(r.X + 30, r.Y + 30), UITheme.TextFaint);
                    continue;
                }
                UITheme.Fill(sb, new Rectangle(r.X, r.Y, 10, r.Height), p.Color);
                sb.DrawString(big, Loc.Show(p.Name + (p.Id == Multiplayer.LocalId ? ("  " + Loc.En("multiplayer_screens.you")) : "") + (p.Id == 0 ? ("  " + Loc.En("multiplayer_screens.host")) : "")), new Vector2(r.X + 30, r.Y + 12), p.Color);
                string st = (p.WorldReady ? Loc.T("multiplayer_screens.ready") : (string.IsNullOrEmpty(p.Status) ? Loc.T("multiplayer_screens.connecting_2") : p.Status));
                sb.DrawString(small, Loc.Show(st), new Vector2(r.X + 30, r.Y + 56), p.WorldReady ? UITheme.Success : UITheme.Notice);
            }

            if (Multiplayer.IsHost)
            {
                bool ready = Multiplayer.Players.All(p => p.WorldReady);
                Btn(sb, StartBtn, Loc.T("multiplayer_screens.start_game"), ready);
                string note = (Multiplayer.Players.Count == 1 ? Loc.T("multiplayer_screens.you_can_start_alone_but_nobody") : (ready ? Loc.T("multiplayer_screens.everyone_s_ready_nobody_can_join") : Loc.T("multiplayer_screens.waiting_for_every_player_s_world")));
                sb.DrawString(small, Loc.Show(note), new Vector2(StartBtn.X, StartBtn.Y - 44), UITheme.TextMuted);
            }
            Btn(sb, LeaveBtn, Loc.T("multiplayer_screens.leave"), true);

            DrawChat(sb, LobbyChat, true, 26);

            // multiplayer scaling: the host's checkbox (shown to everyone), with the exact math on hover
            {
                bool host = Multiplayer.IsHost, on = Multiplayer.EnemyScaling, hov = ScalingRow.Contains(_mouse);
                var box = ScalingBox;
                UITheme.Fill(sb, box, Color.Black * 0.5f);
                UITheme.Outline(sb, box, host && hov ? UITheme.Accent : UITheme.EdgeDim);
                if (on)
                {
                    UITheme.Fill(sb, new Rectangle(box.X + 10, box.Y + 10, box.Width - 20, box.Height - 20), host ? UITheme.Accent : UITheme.TextMuted);
                }
                int players = Math.Max(1, Multiplayer.Players.Count);
                string label = Loc.T("multiplayer_screens.multiplayer_scaling", ("choice", (on ? Loc.T("multiplayer_screens.enemies_x_with_player", ("for", string.Format("{0:0.00}", EnemyScaling.For(players, true))), ("players", players), ("choice", (players == 1 ? "" : "s"))) : Loc.T("multiplayer_screens.off"))), ("choice2", (host ? "" : Loc.T("multiplayer_screens.the_host_s_choice"))));
                sb.DrawString(small, Loc.Show(label), new Vector2(box.Right + 20, box.Y + 8), host ? UITheme.Text : UITheme.TextMuted);
                if (hov)
                {
                    var lines = EnemyScaling.Explanation;
                    int w = (int)lines.Max(l => small.MeasureString(Loc.Show(l)).X) + 40, h = lines.Length * 34 + 30;
                    var tip = new Rectangle(ScalingRow.X, ScalingRow.Y - h - 12, w, h);
                    UITheme.Fill(sb, tip, UITheme.PanelFillSolid);
                    UITheme.Outline(sb, tip, UITheme.Accent);
                    for (int i = 0; i < lines.Length; i++)
                        sb.DrawString(small, Loc.Show(lines[i]), new Vector2(tip.X + 20, tip.Y + 15 + i * 34), i == 0 || i == lines.Length - 1 ? UITheme.Text : UITheme.Accent);
                }
            }

            // console commands: the host's checkbox (shown to everyone)
            {
                bool host = Multiplayer.IsHost, on = Multiplayer.ConsoleOn, hov = ConsoleRow.Contains(_mouse);
                var box = ConsoleBox;
                UITheme.Fill(sb, box, Color.Black * 0.5f);
                UITheme.Outline(sb, box, host && hov ? UITheme.Accent : UITheme.EdgeDim);
                if (on)
                {
                    UITheme.Fill(sb, new Rectangle(box.X + 10, box.Y + 10, box.Width - 20, box.Height - 20), host ? UITheme.Notice : UITheme.TextMuted);
                }
                string label = Loc.T("multiplayer_screens.console_commands", ("choice", (on ? Loc.T("multiplayer_screens.on_anyone_can_use_commands") : Loc.T("multiplayer_screens.off"))), ("choice2", (host ? "" : Loc.T("multiplayer_screens.the_host_s_choice"))));
                sb.DrawString(small, Loc.Show(label), new Vector2(box.Right + 20, box.Y + 8), on ? UITheme.Notice : host ? UITheme.Text : UITheme.TextMuted);
            }

            // the game mode the host picked
            sb.DrawString(small, Loc.T(Multiplayer.DriftMode ? "drift.lobby.mode_drift" : "drift.lobby.mode_chronicle"), new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 968), Multiplayer.DriftMode ? UITheme.Accent : UITheme.TextMuted);

            // the Timeline
            {
                bool host = Multiplayer.IsHost, on = Multiplayer.TimelineMode, hov = TimelineRow.Contains(_mouse);
                var box = TimelineBox;
                UITheme.Fill(sb, box, Color.Black * 0.5f);
                UITheme.Outline(sb, box, host && hov ? UITheme.Accent : UITheme.EdgeDim);
                if (on)
                {
                    UITheme.Fill(sb, new Rectangle(box.X + 10, box.Y + 10, box.Width - 20, box.Height - 20), host ? UITheme.Accent : UITheme.TextMuted);
                }
                string label = Loc.T("multiplayer_screens.timeline", ("choice", (on ? Loc.T("multiplayer_screens.act_on_your_own_outside_combat") : Loc.T("multiplayer_screens.off_strict_turns"))), ("choice2", (host ? "" : Loc.T("multiplayer_screens.the_host_s_choice"))));
                sb.DrawString(small, Loc.Show(label), new Vector2(box.Right + 20, box.Y + 8), host ? UITheme.Text : UITheme.TextMuted);
                if (on)
                {
                    foreach (var (b, t) in new[] { (CapMinus, "-"), (CapPlus, "+") })
                    {
                        UITheme.Fill(sb, b, Color.Black * 0.5f);
                        UITheme.Outline(sb, b, host && b.Contains(_mouse) ? UITheme.Accent : UITheme.EdgeDim);
                        var ts = small.MeasureString(Loc.Show(t));
                        sb.DrawString(small, Loc.Show(t), new Vector2(b.Center.X - ts.X / 2, b.Y + 8), host ? UITheme.Text : UITheme.TextMuted);
                    }
                    string cap = Loc.T("multiplayer_screens.s_apart", ("timeline_cap_seconds", Multiplayer.TimelineCapSeconds));
                    var cs = small.MeasureString(Loc.Show(cap));
                    sb.DrawString(small, Loc.Show(cap), new Vector2((CapMinus.Right + CapPlus.X) / 2 - cs.X / 2, CapMinus.Y + 8), host ? UITheme.Text : UITheme.TextMuted);
                }
                if (hov)
                {
                    var lines = new[]
                    {
                        Loc.EnLabel("multiplayer_screens.timeline_outside_combat_everyone_acts_on_2"),
                        Loc.EnLabel("multiplayer_screens.acting_in_the_present_moves_the_2"),
                        Loc.EnLabel("multiplayer_screens.players_behind_can_catch_up_whenever_2"),
                        Loc.En("multiplayer_screens.nobody_can_get_more_than_s", ("timelineCapSeconds", Multiplayer.TimelineCapSeconds)),
                        Loc.EnLabel("multiplayer_screens.when_anyone_is_attacked_everyone_behind_2"),
                    };
                    int w = (int)lines.Max(l => small.MeasureString(Loc.Show(l)).X) + 40, h = lines.Length * 34 + 30;
                    var tip = new Rectangle(TimelineRow.X, TimelineRow.Y - h - 12, w, h);
                    UITheme.Fill(sb, tip, UITheme.PanelFillSolid);
                    UITheme.Outline(sb, tip, UITheme.Accent);
                    for (int i = 0; i < lines.Length; i++)
                        sb.DrawString(small, Loc.Label(lines[i]), new Vector2(tip.X + 20, tip.Y + 15 + i * 34), i == 0 ? UITheme.Text : UITheme.Accent);
                }
            }

            // the console commands tooltip last, over the rows above it
            {
                bool hov = ConsoleRow.Contains(_mouse);
                if (hov)
                {
                    var lines = ConsoleCommands.Explanation;
                    int w = (int)lines.Max(l => small.MeasureString(Loc.Show(l)).X) + 40, h = lines.Length * 34 + 30;
                    var tip = new Rectangle(ConsoleRow.X, ConsoleRow.Y - h - 12, w, h);
                    UITheme.Fill(sb, tip, UITheme.PanelFillSolid);
                    UITheme.Outline(sb, tip, UITheme.Accent);
                    for (int i = 0; i < lines.Length; i++)
                        sb.DrawString(small, Loc.Show(lines[i]), new Vector2(tip.X + 20, tip.Y + 15 + i * 34), i == 0 || i == lines.Length - 1 ? UITheme.Text : UITheme.Accent);
                }
            }
        }

        static void DrawCharWait(SpriteBatch sb)
        {
            var r = new Rectangle(680, 420, 1200, 520);
            UITheme.Panel(sb, r, Loc.En("multiplayer_screens.your_character_is_ready"), true);
            Game1.DrawCenteredTextAtPosition(sb, Loc.T("multiplayer_screens.waiting_for_everyone_else_to_finish"), r.Center.X, r.Y + 110, Game1.Shibafont, UITheme.TextMuted);
            int y = r.Y + 190;
            foreach (var p in Multiplayer.Players)
            {
                sb.DrawString(Game1.Shibafont, Loc.Show(p.Name), new Vector2(r.X + 120, y), p.Color);
                string st = (p.StatsLocked ? Loc.T("multiplayer_screens.ready") : Loc.T("multiplayer_screens.choosing"));
                var sz = Game1.Shibafont.MeasureString(Loc.Show(st));
                sb.DrawString(Game1.Shibafont, Loc.Show(st), new Vector2(r.Right - 120 - sz.X, y), p.StatsLocked ? UITheme.Success : UITheme.Notice);
                y += 64;
            }
        }

        public static void DrawOverlay(SpriteBatch sb)
        {
            Crumbs.Mark(Loc.En("multiplayer_screens.draw_overlay"));
            if (!Multiplayer.Active || Game1.GameState == "mplobby" || Game1.GameState == "joingame")
            {
                return;
            }
            var small = Game1.BabyShibafont; var big = Game1.Shibafont;

            MapPing.Draw(sb);
            GroupTravel.DrawPrompt(sb, _mouse);
            DisturbanceVote.Draw(sb);
            GatherVote.Draw(sb);
            SweepVote.Draw(sb);
            Game1.DrawItemCard(sb);   // the new-item card: this player's alone, over everything
            // the Timeline bar stays in sight on the screens opened over a turn
            if (Timeline.Active && Game1.GameState == "tradegui")
            {
                Timeline.Draw(sb);
            }
            if (TurnActions.PromptForSomeoneElse())
            {
                var who = Game1.TurnHolderWhileDrawing ?? Game1.MostRecentPartyTurnArchitect;
                string name = who?.Name?.Split(' ')[0] ?? "Someone";
                string doing = Game1.GameState switch
                {
                    "reaction" => Loc.En("multiplayer_screens.is_reacting_to_an_attack"),
                    "messagereply" => Loc.En("multiplayer_screens.is_answering_someone"),
                    "triggerrupture" => Loc.En("multiplayer_screens.is_choosing_where_to_open_a"),
                    "trypickup" => Loc.En("multiplayer_screens.is_picking_things_up"),
                    "trydrop" => Loc.En("multiplayer_screens.is_dropping_things"),
                    "trytake" => Loc.En("multiplayer_screens.is_taking_things_out"),
                    "tryplace" => Loc.En("multiplayer_screens.is_putting_things_away"),
                    _ => Loc.En("multiplayer_screens.is_deciding"),
                };
                var cover = new Rectangle(530, 170, 1510, 1090);
                UITheme.Panel(sb, cover, null, false, UITheme.EdgeDim, UITheme.PanelFillSolid);
                Game1.DrawCenteredTextAtPosition(sb, $"{name} {doing}...", cover.Center.X, cover.Center.Y - 30, big, UITheme.Text);
                Game1.DrawCenteredTextAtPosition(sb, Loc.T("multiplayer_screens.only_they_can_answer_this"), cover.Center.X, cover.Center.Y + 40, small, UITheme.TextMuted);
            }
            if (TurnActions.Dim > 0 && Game1.GameState != "travelmenu" && Game1.GameState != "gathering")
            {
                // a light dim over everything while it isn't your turn, fading in and out
                UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * (0.22f * TurnActions.Dim));
            }

            if (GroupTravel.On && Multiplayer.Phase == "game")
            {
                bool hov = StopTravelBtn.Contains(_mouse);
                UITheme.ButtonFrame(sb, StopTravelBtn, hov, false);
                var t = Loc.T("multiplayer_screens.stop_group_travel"); var tsz = small.MeasureString(Loc.Show(t));
                sb.DrawString(small, Loc.Show(t), new Vector2(StopTravelBtn.X + (StopTravelBtn.Width - tsz.X) / 2, StopTravelBtn.Y + (StopTravelBtn.Height - tsz.Y) / 2), UITheme.Text);
            }

            string banner = MultiplayerGame.Banner();
            if (!string.IsNullOrEmpty(banner))
            {
                var sz = big.MeasureString(Loc.Show(banner));
                var r = new Rectangle((int)(1280 - sz.X / 2 - 30), 8, (int)sz.X + 60, 56);
                UITheme.Fill(sb, r, UITheme.PanelFillSolid * 0.9f);
                UITheme.Outline(sb, r, MultiplayerGame.BannerColor());
                sb.DrawString(big, Loc.Show(banner), new Vector2(r.X + 30, r.Y + 10), MultiplayerGame.BannerColor());
            }

            // chat lives in the observations log; this is only the line you type into
            if (GameHasLog())
            {
                if (ChatOpen)
                {
                    UITheme.Fill(sb, GameChat, UITheme.PanelFillSolid * 0.95f);
                    UITheme.Outline(sb, GameChat, UITheme.Accent);
                    string shown = Loc.T("multiplayer_screens.say", ("draft", _draft), ("choice", ((DateTime.UtcNow.Millisecond / 500) % 2 == 0 ? "_" : " ")));
                    sb.DrawString(small, Loc.Show(shown), new Vector2(GameChat.X + 10, GameChat.Y + 8), UITheme.Text);
                    sb.DrawString(small, Loc.T("multiplayer_screens.enter_to_send_esc_to_cancel"), new Vector2(GameChat.X + 10, GameChat.Bottom + 4), UITheme.TextFaint);
                }
                else
                {
                    string hint = Loc.T("multiplayer_screens.to_chat");
                    sb.DrawString(small, Loc.Show(hint), new Vector2(GameChat.Right - small.MeasureString(Loc.Show(hint)).X - 6, GameChat.Y + 8), UITheme.TextFaint * 0.8f);
                }
            }

            if (Multiplayer.Started && !Multiplayer.EveryoneConnected)
            {
                UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.7f);
                Game1.DrawCenteredText(sb, Loc.T("multiplayer_screens.paused"), 560, big, UITheme.Notice);
                Game1.DrawCenteredText(sb, (Multiplayer.HostLost ? Loc.T("multiplayer_screens.lost_the_connection_to_the_host") : Loc.T("multiplayer_screens.waiting_for_to_reconnect", ("waiting", Multiplayer.Waiting))), 640, big, UITheme.Text);
                Game1.DrawCenteredText(sb, (Multiplayer.HostLost ? Loc.T("multiplayer_screens.make_sure_the_host_s_game") : Loc.T("multiplayer_screens.they_can_rejoin_with_the_same")), 700, small, UITheme.TextMuted);
                if (!Multiplayer.IsHost && Multiplayer.HostLost)
                {
                    Btn(sb, ReconnectBtn, Loc.T("multiplayer_screens.reconnect"), true);
                }
                if (Multiplayer.IsHost && Game1.GameWorld?.Campaign == null)
                {
                    // uncharted
                    Btn(sb, CarryOnBtn, (CanCarryOn ? Loc.T("multiplayer_screens.continue_without_them") : Loc.T("multiplayer_screens.continue_wait")), CanCarryOn);
                    if (CanCarryOn)
                    {
                        Game1.DrawCenteredText(sb, Loc.T("multiplayer_screens.you_ll_play_their_characters_until"), 920, small, UITheme.TextMuted);
                    }
                }
                Btn(sb, QuitBtn, Loc.T("multiplayer_screens.quit_to_title"), true);
            }
        }

        // screens that show the observations log (where in-game chat appears)
        static bool GameHasLog() => Game1.GameWorld != null && (Game1.GameState == "partyturn" || Game1.GameState == "otherturn" || Game1.GameState == "reaction" || Game1.GameState == "messagereply"
            || Game1.GameState.StartsWith("try"));

        static void DrawChat(SpriteBatch sb, Rectangle box, bool typing, int lines)
        {
            var small = Game1.BabyShibafont;
            UITheme.Fill(sb, box, UITheme.PanelFillSolid * (typing ? 0.92f : 0.6f));
            UITheme.Outline(sb, box, typing ? UITheme.Accent : UITheme.EdgeDim);
            int lineH = 30;
            var wrapped = new List<(string text, Color color)>();
            foreach (var c in Multiplayer.Chat.Skip(Math.Max(0, Multiplayer.Chat.Count - lines * 2)))
            {
                Color col = c.From < 0 ? UITheme.TextMuted : Multiplayer.PlayerColor(c.From);
                string t = c.From < 0 ? c.Text : $"{c.Name}: {c.Text}";
                foreach (var l in Wrap(small, t, box.Width - 30)) wrapped.Add((l, col));
            }
            int room = (box.Height - 60) / lineH;
            var show = wrapped.Skip(Math.Max(0, wrapped.Count - room)).ToList();
            int y = box.Bottom - 50 - show.Count * lineH;
            foreach (var (text, color) in show) { sb.DrawString(small, Loc.Show(text), new Vector2(box.X + 15, y), color); y += lineH; }
            var input = new Rectangle(box.X + 8, box.Bottom - 44, box.Width - 16, 36);
            UITheme.Fill(sb, input, Color.Black * 0.4f);
            string shown = (typing ? _draft + ((DateTime.UtcNow.Millisecond / 500) % 2 == 0 ? "_" : " ") : Loc.T("multiplayer_screens.or_click_to_chat"));
            sb.DrawString(small, Loc.Show(shown), new Vector2(input.X + 8, input.Y + 6), typing ? UITheme.Text : UITheme.TextFaint);
        }

        // bits
        static void TextBox(SpriteBatch sb, Rectangle r, string text, bool focused)
        {
            UITheme.Fill(sb, r, Color.Black * 0.45f);
            UITheme.Outline(sb, r, focused ? UITheme.Accent : UITheme.EdgeDim);
            string shown = text + (focused && (DateTime.UtcNow.Millisecond / 500) % 2 == 0 ? "_" : "");
            sb.DrawString(Game1.Shibafont, shown, new Vector2(r.X + 20, r.Y + 16), UITheme.Text);
        }

        static void Btn(SpriteBatch sb, Rectangle r, string text, bool enabled)
        {
            bool hov = enabled && r.Contains(_mouse);
            UITheme.ButtonFrame(sb, r, hov, hov && Game1.currentMouseState.LeftButton == ButtonState.Pressed);
            var sz = Game1.Shibafont.MeasureString(Loc.Show(text));
            sb.DrawString(Game1.Shibafont, Loc.Show(text), new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), enabled ? UITheme.Text : UITheme.TextFaint);
            if (!enabled)
            {
                UITheme.Fill(sb, r, Color.Black * 0.35f);
            }
        }

        static IEnumerable<string> Wrap(SpriteFont f, string text, float width)
        {
            var line = "";
            foreach (var word in Loc.Show(text).Split(' '))
            {
                string tryLine = line.Length == 0 ? word : line + " " + word;
                if (f.MeasureString(Loc.Show(tryLine)).X > width && line.Length > 0)
                {
                    yield return line;
                    line = word;
                }
                else
                {
                    line = tryLine;
                }
            }
            if (line.Length > 0)
            {
                yield return line;
            }
        }

        // adds what was typed this frame to
        public static void Type(ref string s, List<Keys> keys, int max)
        {
            var kb = Keyboard.GetState();
            bool shift = kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift);
            if (kb.IsKeyDown(Keys.LeftControl) || kb.IsKeyDown(Keys.RightControl))
            {
                if (keys.Contains(Keys.V))
                {
                    string clip = PasteFromClipboard();
                    if (clip != null)
                    {
                        s = (s + clip.Replace("\r", "").Replace("\n", " ")).Substring(0, Math.Min(max, (s + clip).Length));
                    }
                }
                return;
            }
            foreach (var k in keys)
            {
                if (k == Keys.Back)
                {
                    if (s.Length > 0)
                    {
                        s = s.Substring(0, s.Length - 1);
                    }
                    continue;
                }
                if (s.Length >= max)
                {
                    continue;
                }
                string c = null;
                if (k >= Keys.A && k <= Keys.Z)
                {
                    c = shift ? k.ToString() : k.ToString().ToLowerInvariant();
                }
                else if (k >= Keys.D0 && k <= Keys.D9)
                {
                    c = shift ? ")!@#$%^&*("[(int)(k - Keys.D0)].ToString() : ((int)(k - Keys.D0)).ToString();
                }
                else if (k >= Keys.NumPad0 && k <= Keys.NumPad9)
                {
                    c = ((int)(k - Keys.NumPad0)).ToString();
                }
                else
                {
                    switch (k)
                {
                    case Keys.Space: c = " "; break;
                    case Keys.OemPeriod: c = shift ? ">" : "."; break;
                    case Keys.OemComma: c = shift ? "<" : ","; break;
                    case Keys.OemMinus: c = shift ? "_" : "-"; break;
                    case Keys.OemPlus: c = shift ? "+" : "="; break;
                    case Keys.OemQuestion: c = shift ? "?" : "/"; break;
                    case Keys.OemSemicolon: c = shift ? ":" : ";"; break;
                    case Keys.OemQuotes: c = shift ? "\"" : "'"; break;
                    case Keys.OemOpenBrackets: c = shift ? "{" : "["; break;
                    case Keys.OemCloseBrackets: c = shift ? "}" : "]"; break;
                }
                }
                if (c != null)
                {
                    s += c;
                }
            }
        }

        static void CopyToClipboard(string text)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c clip") { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = System.Diagnostics.Process.Start(psi);
                p.StandardInput.Write(text);
                p.StandardInput.Close();
                p.WaitForExit(1000);
                Multiplayer.Notice(Loc.S("multiplayer_screens.join_code_copied"));
            }
            catch { }
        }

        internal static string PasteFromClipboard()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", Loc.En("multiplayer_screens.noprofile_command_get_clipboard")) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = System.Diagnostics.Process.Start(psi);
                string s = p.StandardOutput.ReadToEnd();
                p.WaitForExit(2000);
                return s.Trim();
            }
            catch { return null; }
        }
    }
}
