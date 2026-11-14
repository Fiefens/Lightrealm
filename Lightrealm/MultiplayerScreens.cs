using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    /// <summary>
    /// The multiplayer screens: "joingame" (type or pick a code), "mplobby" (players, code, Start), and the overlay
    /// drawn over everything while in a session (chat, whose turn it is, the disconnect pause).
    /// </summary>
    public static class MultiplayerScreens
    {
        static string _code = "";
        static string _field = "code";        // which text box takes typing on the join screen: "code" or "name"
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
        static Rectangle LeaveBtn => new Rectangle(LobbyPanel.Right - 580, LobbyPanel.Bottom - 110, 520, 70);
        static Rectangle PlayerRow(int i) => new Rectangle(LobbyPanel.X + 60, LobbyPanel.Y + 300 + i * 110, 1120, 90);

        /// <summary>The chat line, typed in at the top of the observations log (where the messages appear).</summary>
        static Rectangle GameChat => new Rectangle(45, 372, 590, 38);
        static Rectangle StopTravelBtn => new Rectangle(1280 + 300, 8, 300, 56);
        static Rectangle ReconnectBtn => new Rectangle(1280 - 420, 820, 400, 70);
        static Rectangle QuitBtn => new Rectangle(1280 + 20, 820, 400, 70);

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

        // ================================================================== update
        public static void Update(Game1 game)
        {
            _mouse = VirtualMouse();
            _click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            var keys = game.KeysNewlyPressed;

            if (Game1.GameState == "joingame") { UpdateJoin(game, keys); return; }
            if (_discovery != null) CloseDiscovery();
            if (Game1.GameState == "mplobby") { UpdateLobby(game, keys); return; }
            if (!Multiplayer.Active) { ChatOpen = false; return; }

            // in game: a group-travel question can be answered any time
            if (GroupTravel.UpdatePrompt(_mouse, _click)) { var c = Game1.currentMouseState; Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c.HorizontalScrollWheelValue); _click = false; }

            // anyone can end group travel, whoever's turn it is
            if (_click && GroupTravel.On && StopTravelBtn.Contains(_mouse)) { GroupTravel.ToggleRequest(); var c2 = Game1.currentMouseState; Game1.currentMouseState = new MouseState(c2.X, c2.Y, c2.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, c2.HorizontalScrollWheelValue); _click = false; }

            // the pause screen takes the mouse; the chat box takes the keyboard while open
            if (Multiplayer.Started && !Multiplayer.EveryoneConnected)
            {
                if (_click && !Multiplayer.IsHost && Multiplayer.HostLost && ReconnectBtn.Contains(_mouse)) Multiplayer.Reconnect();
                if (_click && QuitBtn.Contains(_mouse)) { Multiplayer.Leave(); Game1.GameWorld = null; Game1.SwitchState("mainscreen", true); }
            }
            if (!ChatOpen)
            {
                if (GameHasLog() && (keys.Contains(Keys.OemTilde) || (_click && GameChat.Contains(_mouse)))) { ChatOpen = true; _draft = ""; keys.Clear(); }
                return;
            }
            if (keys.Contains(Keys.Escape)) { ChatOpen = false; keys.Clear(); return; }
            if (keys.Contains(Keys.Enter)) { Multiplayer.SendChat(_draft); _draft = ""; ChatOpen = false; keys.Clear(); return; }
            Type(ref _draft, keys, 200);
            keys.Clear();   // nothing typed into chat reaches the game
        }

        static void UpdateJoin(Game1 game, List<Keys> keys)
        {
            if (_discovery == null) OpenJoin();
            bool connecting = Multiplayer.Active;
            if (_click && NameBox.Contains(_mouse)) _field = "name";
            if (_click && CodeBox.Contains(_mouse)) _field = "code";
            if (keys.Contains(Keys.Tab)) _field = _field == "code" ? "name" : "code";

            if (!connecting)
            {
                if (_field == "name") { Type(ref Multiplayer.LocalName, keys, 16); }
                else Type(ref _code, keys, 24);
                var games = _discovery.Games;
                for (int i = 0; i < Math.Min(games.Count, 5); i++)
                    if (_click && FoundRow(i).Contains(_mouse) && games[i].Open) { _code = games[i].Code; StartJoin(); }
                if ((keys.Contains(Keys.Enter) || (_click && JoinBtn.Contains(_mouse))) && _code.Trim().Length > 0) StartJoin();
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
            if (string.IsNullOrWhiteSpace(Multiplayer.LocalName)) Multiplayer.LocalName = "Player";
            if (!JoinCodes.TryDecode(_code, out _, out _)) { Multiplayer.SetStatus("That join code isn't valid.", true); return; }
            Multiplayer.JoinSession(_code.Trim().ToUpperInvariant());
        }

        static void UpdateLobby(Game1 game, List<Keys> keys)
        {
            if (!Multiplayer.Active) { Game1.SwitchState("mainscreen", true); return; }
            if (_click && CopyBtn.Contains(_mouse) && Multiplayer.Net.JoinCode != null) CopyToClipboard(Multiplayer.Net.JoinCode);
            bool canStart = Multiplayer.IsHost && Multiplayer.Players.All(p => p.WorldReady);
            if (_click && StartBtn.Contains(_mouse) && canStart) Multiplayer.StartGame();
            if (_click && LeaveBtn.Contains(_mouse))
            {
                Multiplayer.Leave();
                Game1.GameWorld = null;
                Game1.SwitchState("mainscreen", true);
                keys.Clear();
                return;
            }
            // the lobby's chat box is always typing
            if (keys.Contains(Keys.Enter)) { Multiplayer.SendChat(_draft); _draft = ""; }
            else Type(ref _draft, keys, 200);
            keys.Remove(Keys.Escape);   // leaving is a button, so a stray Escape doesn't drop the lobby into settings
            keys.Clear();
        }

        // ================================================================== drawing
        public static void Draw(SpriteBatch sb)
        {
            Backdrop.DrawPrisms(sb, 0.35f); Backdrop.DrawMenu(sb);
            if (Game1.GameState == "joingame") DrawJoin(sb);
            else if (Game1.GameState == "mpcharwait") DrawCharWait(sb);
            else DrawLobby(sb);
        }

        static void DrawJoin(SpriteBatch sb)
        {
            UITheme.Panel(sb, JoinPanel, "Join a Game", true);
            var small = Game1.BabyShibafont; var big = Game1.Shibafont;
            sb.DrawString(small, "Your name", new Vector2(NameBox.X, NameBox.Y - 34), UITheme.TextMuted);
            TextBox(sb, NameBox, Multiplayer.LocalName, _field == "name");
            sb.DrawString(small, "Join code (the host sees it in their lobby)", new Vector2(CodeBox.X, CodeBox.Y - 34), UITheme.TextMuted);
            TextBox(sb, CodeBox, _code, _field == "code");

            sb.DrawString(small, "Games on this network", new Vector2(FoundRow(0).X, FoundRow(0).Y - 40), UITheme.TextMuted);
            var games = _discovery?.Games ?? new List<LanDiscovery.Found>();
            if (games.Count == 0)
                sb.DrawString(small, "None found yet. Ask the host for their code, or wait a moment.", new Vector2(FoundRow(0).X + 10, FoundRow(0).Y + 14), UITheme.TextFaint);
            for (int i = 0; i < Math.Min(games.Count, 5); i++)
            {
                var r = FoundRow(i); var g = games[i];
                bool hov = r.Contains(_mouse) && g.Open;
                UITheme.Fill(sb, r, hov ? UITheme.AccentDim * 0.6f : Color.Black * 0.3f);
                UITheme.Outline(sb, r, hov ? UITheme.Accent : UITheme.EdgeDim);
                sb.DrawString(big, $"{g.HostName}'s game", new Vector2(r.X + 16, r.Y + 10), g.Open ? UITheme.Text : UITheme.TextFaint);
                string right = g.Open ? $"{g.Players}/{Multiplayer.MaxPlayers} players   {g.Code}" : "started";
                var sz = small.MeasureString(right);
                sb.DrawString(small, right, new Vector2(r.Right - 16 - sz.X, r.Y + 18), UITheme.TextMuted);
            }

            string status = Multiplayer.Status;
            if (!string.IsNullOrEmpty(status))
                Game1.DrawCenteredTextAtPosition(sb, status, JoinPanel.Center.X, JoinBtn.Y - 60, small, Multiplayer.StatusIsError ? UITheme.Danger : UITheme.Notice);
            Btn(sb, JoinBtn, Multiplayer.Active ? "Connecting..." : "Join", !Multiplayer.Active && _code.Trim().Length > 0);
            Btn(sb, BackBtn, "Back", true);
        }

        static void DrawLobby(SpriteBatch sb)
        {
            var small = Game1.BabyShibafont; var big = Game1.Shibafont;
            UITheme.Panel(sb, LobbyPanel, "Multiplayer Lobby", true);
            if (Multiplayer.IsHost)
            {
                sb.DrawString(small, "Join code: share it with the players you want", new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 100), UITheme.TextMuted);
                sb.DrawString(big, Multiplayer.Net?.JoinCode ?? "", new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 140), UITheme.Accent);
                Btn(sb, CopyBtn, "Copy", true);
                sb.DrawString(small, "Players on this network can also pick your game from their Join screen.", new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 210), UITheme.TextFaint);
            }
            else
            {
                string s = string.IsNullOrEmpty(Multiplayer.Status) ? "Waiting for the host to start the game." : Multiplayer.Status;
                sb.DrawString(big, s, new Vector2(LobbyPanel.X + 60, LobbyPanel.Y + 140), Multiplayer.StatusIsError ? UITheme.Danger : UITheme.Text);
            }

            for (int i = 0; i < Multiplayer.MaxPlayers; i++)
            {
                var r = PlayerRow(i);
                UITheme.Fill(sb, r, Color.Black * 0.3f);
                UITheme.Outline(sb, r, UITheme.EdgeDim);
                var p = i < Multiplayer.Players.Count ? Multiplayer.Players[i] : null;
                if (p == null) { sb.DrawString(small, "open slot", new Vector2(r.X + 30, r.Y + 30), UITheme.TextFaint); continue; }
                UITheme.Fill(sb, new Rectangle(r.X, r.Y, 10, r.Height), p.Color);
                sb.DrawString(big, p.Name + (p.Id == Multiplayer.LocalId ? "  (you)" : "") + (p.Id == 0 ? "  - host" : ""), new Vector2(r.X + 30, r.Y + 12), p.Color);
                string st = p.WorldReady ? "ready" : (string.IsNullOrEmpty(p.Status) ? "connecting..." : p.Status);
                sb.DrawString(small, st, new Vector2(r.X + 30, r.Y + 56), p.WorldReady ? UITheme.Success : UITheme.Notice);
            }

            if (Multiplayer.IsHost)
            {
                bool ready = Multiplayer.Players.All(p => p.WorldReady);
                Btn(sb, StartBtn, "Start Game", ready);
                string note = Multiplayer.Players.Count == 1 ? "You can start alone, but nobody can join after you start."
                    : ready ? "Everyone's ready. Nobody can join after you start." : "Waiting for every player's world to match yours...";
                sb.DrawString(small, note, new Vector2(StartBtn.X, StartBtn.Y - 44), UITheme.TextMuted);
            }
            Btn(sb, LeaveBtn, "Leave", true);

            DrawChat(sb, LobbyChat, true, 26);
        }

        static void DrawCharWait(SpriteBatch sb)
        {
            var r = new Rectangle(680, 420, 1200, 520);
            UITheme.Panel(sb, r, "Your character is ready", true);
            Game1.DrawCenteredTextAtPosition(sb, "Waiting for everyone else to finish theirs...", r.Center.X, r.Y + 110, Game1.Shibafont, UITheme.TextMuted);
            int y = r.Y + 190;
            foreach (var p in Multiplayer.Players)
            {
                sb.DrawString(Game1.Shibafont, p.Name, new Vector2(r.X + 120, y), p.Color);
                string st = p.StatsLocked ? "ready" : "choosing...";
                var sz = Game1.Shibafont.MeasureString(st);
                sb.DrawString(Game1.Shibafont, st, new Vector2(r.Right - 120 - sz.X, y), p.StatsLocked ? UITheme.Success : UITheme.Notice);
                y += 64;
            }
        }

        /// <summary>Over everything while in a session: the chat, the turn banner, and the pause screen.</summary>
        public static void DrawOverlay(SpriteBatch sb)
        {
            Crumbs.Mark("draw overlay");
            if (!Multiplayer.Active || Game1.GameState == "mplobby" || Game1.GameState == "joingame") return;
            var small = Game1.BabyShibafont; var big = Game1.Shibafont;

            MapPing.Draw(sb);
            GroupTravel.DrawPrompt(sb, _mouse);
            if (TurnActions.Locked && TurnActions.OthersTurn && Game1.GameState != "travelmenu" && Game1.GameState != "gathering")
            {
                // a light dim over everything while it isn't your turn (the buttons themselves are darkened too)
                UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.22f);
            }

            if (GroupTravel.On && Multiplayer.Phase == "game")
            {
                bool hov = StopTravelBtn.Contains(_mouse);
                UITheme.ButtonFrame(sb, StopTravelBtn, hov, false);
                var t = "Stop group travel"; var tsz = small.MeasureString(t);
                sb.DrawString(small, t, new Vector2(StopTravelBtn.X + (StopTravelBtn.Width - tsz.X) / 2, StopTravelBtn.Y + (StopTravelBtn.Height - tsz.Y) / 2), UITheme.Text);
            }

            string banner = MultiplayerGame.Banner();
            if (!string.IsNullOrEmpty(banner))
            {
                var sz = big.MeasureString(banner);
                var r = new Rectangle((int)(1280 - sz.X / 2 - 30), 8, (int)sz.X + 60, 56);
                UITheme.Fill(sb, r, UITheme.PanelFillSolid * 0.9f);
                UITheme.Outline(sb, r, MultiplayerGame.BannerColor());
                sb.DrawString(big, banner, new Vector2(r.X + 30, r.Y + 10), MultiplayerGame.BannerColor());
            }

            // chat lives in the observations log; this is only the line you type into
            if (GameHasLog())
            {
                if (ChatOpen)
                {
                    UITheme.Fill(sb, GameChat, UITheme.PanelFillSolid * 0.95f);
                    UITheme.Outline(sb, GameChat, UITheme.Accent);
                    string shown = "Say: " + _draft + ((DateTime.UtcNow.Millisecond / 500) % 2 == 0 ? "_" : " ");
                    sb.DrawString(small, shown, new Vector2(GameChat.X + 10, GameChat.Y + 8), UITheme.Text);
                    sb.DrawString(small, "Enter to send, Esc to cancel", new Vector2(GameChat.X + 10, GameChat.Bottom + 4), UITheme.TextFaint);
                }
                else
                {
                    string hint = "~ to chat";
                    sb.DrawString(small, hint, new Vector2(GameChat.Right - small.MeasureString(hint).X - 6, GameChat.Y + 8), UITheme.TextFaint * 0.8f);
                }
            }

            if (Multiplayer.Started && !Multiplayer.EveryoneConnected)
            {
                UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.7f);
                Game1.DrawCenteredText(sb, "Paused", 560, big, UITheme.Notice);
                Game1.DrawCenteredText(sb, Multiplayer.HostLost ? "Lost the connection to the host." : $"Waiting for {Multiplayer.Waiting} to reconnect...", 640, big, UITheme.Text);
                Game1.DrawCenteredText(sb, Multiplayer.HostLost ? "Make sure the host's game is still open, then reconnect." : "They can rejoin with the same join code.", 700, small, UITheme.TextMuted);
                if (!Multiplayer.IsHost && Multiplayer.HostLost) Btn(sb, ReconnectBtn, "Reconnect", true);
                Btn(sb, QuitBtn, "Quit to Title", true);
            }
        }

        /// <summary>Screens that show the observations log (where in-game chat appears).</summary>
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
            foreach (var (text, color) in show) { sb.DrawString(small, text, new Vector2(box.X + 15, y), color); y += lineH; }
            var input = new Rectangle(box.X + 8, box.Bottom - 44, box.Width - 16, 36);
            UITheme.Fill(sb, input, Color.Black * 0.4f);
            string shown = typing ? _draft + ((DateTime.UtcNow.Millisecond / 500) % 2 == 0 ? "_" : " ") : "~ or click to chat";
            sb.DrawString(small, shown, new Vector2(input.X + 8, input.Y + 6), typing ? UITheme.Text : UITheme.TextFaint);
        }

        // ================================================================== bits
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
            var sz = Game1.Shibafont.MeasureString(text);
            sb.DrawString(Game1.Shibafont, text, new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), enabled ? UITheme.Text : UITheme.TextFaint);
            if (!enabled) UITheme.Fill(sb, r, Color.Black * 0.35f);
        }

        static IEnumerable<string> Wrap(SpriteFont f, string text, float width)
        {
            var line = "";
            foreach (var word in text.Split(' '))
            {
                string tryLine = line.Length == 0 ? word : line + " " + word;
                if (f.MeasureString(tryLine).X > width && line.Length > 0) { yield return line; line = word; }
                else line = tryLine;
            }
            if (line.Length > 0) yield return line;
        }

        /// <summary>Adds what was typed this frame to <paramref name="s"/> (letters, digits, space, common punctuation).</summary>
        public static void Type(ref string s, List<Keys> keys, int max)
        {
            var kb = Keyboard.GetState();
            bool shift = kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift);
            if (kb.IsKeyDown(Keys.LeftControl) || kb.IsKeyDown(Keys.RightControl))
            {
                if (keys.Contains(Keys.V)) { string clip = PasteFromClipboard(); if (clip != null) s = (s + clip.Replace("\r", "").Replace("\n", " ")).Substring(0, Math.Min(max, (s + clip).Length)); }
                return;
            }
            foreach (var k in keys)
            {
                if (k == Keys.Back) { if (s.Length > 0) s = s.Substring(0, s.Length - 1); continue; }
                if (s.Length >= max) continue;
                string c = null;
                if (k >= Keys.A && k <= Keys.Z) c = shift ? k.ToString() : k.ToString().ToLowerInvariant();
                else if (k >= Keys.D0 && k <= Keys.D9) c = shift ? ")!@#$%^&*("[(int)(k - Keys.D0)].ToString() : ((int)(k - Keys.D0)).ToString();
                else if (k >= Keys.NumPad0 && k <= Keys.NumPad9) c = ((int)(k - Keys.NumPad0)).ToString();
                else switch (k)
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
                if (c != null) s += c;
            }
        }

        static Point VirtualMouse()
        {
            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            return new Point((int)((Game1.currentMouseState.X - ox) / sx), (int)((Game1.currentMouseState.Y - oy) / sy));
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
                Multiplayer.Notice("Join code copied.");
            }
            catch { }
        }

        static string PasteFromClipboard()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -Command Get-Clipboard") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = System.Diagnostics.Process.Start(psi);
                string s = p.StandardOutput.ReadToEnd();
                p.WaitForExit(2000);
                return s.Trim();
            }
            catch { return null; }
        }
    }
}
