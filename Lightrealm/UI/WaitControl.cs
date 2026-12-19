using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class WaitControl
    {
        public const int CyclesPerSecond = 10;
        const int MaxCycles = 10 * 60 * 60 * 24;   // a day at most in one go

        // text
        static readonly Dictionary<string, double> Units = new(StringComparer.OrdinalIgnoreCase)
        {
            { "cycle", 0.1 }, { "cycles", 0.1 },
            { "s", 1 }, { "sec", 1 }, { "secs", 1 }, { "second", 1 }, { "seconds", 1 },
            { "m", 60 }, { "min", 60 }, { "mins", 60 }, { "minute", 60 }, { "minutes", 60 },
            { "h", 3600 }, { "hr", 3600 }, { "hrs", 3600 }, { "hour", 3600 }, { "hours", 3600 },
        };
        static readonly Dictionary<string, double> Words = new(StringComparer.OrdinalIgnoreCase)
        {
            { "a", 1 }, { "an", 1 }, { "one", 1 }, { "two", 2 }, { "three", 3 }, { "four", 4 }, { "five", 5 }, { "six", 6 }, { "seven", 7 },
            { "eight", 8 }, { "nine", 9 }, { "ten", 10 }, { "fifteen", 15 }, { "twenty", 20 }, { "thirty", 30 }, { "forty", 40 }, { "fifty", 50 },
            { Loc.En("wait_control.half_a"), 0.5 }, { Loc.En("wait_control.a_half"), 0.5 },
        };

        // "23 seconds" / "1.5 min" / "two minutes" / "12" -> cycles, or -1
        public static int Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return -1;
            }
            text = text.Trim().ToLowerInvariant().Replace("for ", "");
            var m = Regex.Match(text, @"^(\d+(?:\.\d+)?|[a-z]+(?: a)?)\s*([a-z]*)$");
            if (!m.Success)
            {
                return -1;
            }
            double n;
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && !Words.TryGetValue(m.Groups[1].Value, out n))
            {
                return -1;
            }
            string unit = m.Groups[2].Value;
            double per = unit.Length == 0 ? 1 : Units.TryGetValue(unit, out var u) ? u : -1;
            if (per < 0 || n <= 0)
            {
                return -1;
            }
            return (int)Math.Clamp(Math.Round(n * per * CyclesPerSecond), 1, MaxCycles);
        }

        public static string Describe(int cycles)
        {
            if (cycles < CyclesPerSecond)
            {
                return cycles == 1 ? Loc.En("command_processor.one_cycle") : $"{cycles} cycles";
            }
            int s = (int)Math.Round(cycles / (double)CyclesPerSecond);
            int h = s / 3600, mi = s % 3600 / 60, se = s % 60;
            var parts = new List<string>();
            if (h > 0)
            {
                parts.Add(h == 1 ? Loc.EnLabel("wait_control.1_hour") : $"{h} hours");
            }
            if (mi > 0)
            {
                parts.Add(mi == 1 ? Loc.EnLabel("wait_control.1_minute") : $"{mi} minutes");
            }
            if (se > 0 || parts.Count == 0)
            {
                parts.Add(se == 1 ? Loc.EnLabel("wait_control.1_second") : $"{se} seconds");
            }
            return string.Join(" ", parts);
        }

        public static bool TryTyped(Architect a, string prompt)
        {
            if (a == null || string.IsNullOrWhiteSpace(prompt))
            {
                return false;
            }
            var m = Regex.Match(prompt.Trim(), @"^wait\s+(?:for\s+)?(.+)$", RegexOptions.IgnoreCase);
            if (!m.Success)
            {
                return false;
            }
            string rest = m.Groups[1].Value.Trim();
            if (Regex.IsMatch(rest, @"\b(and|then)\b|,"))
            {
                return false; // chained commands: the normal parser
            }
            int c = Parse(rest);
            if (c <= 0)
            {
                return false;
            }
            Do(a, c);
            return true;
        }

        // doing it
        // the character waits
        public static void Do(Architect a, int cycles)
        {
            if (a == null || cycles <= 0)
            {
                return;
            }
            if (Multiplayer.Active && Multiplayer.Phase == "game")
            {
                if (!TurnActions.LocalCanActNow)
                {
                    Game1.MakeLocalObservation(Loc.S("wait_control.not_yet_it_isn_t_your"), UITheme.Notice, new EntityList<Entity>());
                    return;
                }
                if (LeavesSomeoneBehind(a, cycles))
                {
                    if (!GroupTravel.AllTogether())
                    {
                        Game1.MakeLocalObservation(Loc.S("wait_control.waiting_would_leave_the_others_behind", ("describe", Describe(cycles))), UITheme.Notice, new EntityList<Entity>());
                        return;
                    }
                    MultiplayerGame.Submit("wvote", a.ID, Game1.GameState, new { Op = "ask", Cycles = cycles });
                    Game1.MakeLocalObservation(Loc.S("wait_control.you_asked_everyone_to_wait_together", ("describe", Describe(cycles))), UITheme.Lore, new EntityList<Entity>());
                    return;
                }
                TurnActions.InterceptOp("wait", new { Cycles = cycles });
                return;
            }
            Apply(a, cycles);
        }

        public static void Apply(Architect a, int cycles)
        {
            if (a == null || cycles <= 0)
            {
                return;
            }
            a.CooldownCycles += Math.Min(cycles, MaxCycles);
            Game1.MakeObservation(Loc.S("wait_control.for", ("choice", (Game1.LocalUi(a) ? Loc.S("wait_control.you_wait") : Loc.S("wait_control.waits", ("name", a.Name)))), ("describe", Describe(cycles))), Color.Green, new EntityList<Entity>() { a });
            if (a.CooldownCycles > 0)
            {
                Game1.IncrementAndCycleWorld();
            }
        }

        static bool LeavesSomeoneBehind(Architect a, int cycles)
        {
            if (!Timeline.Active || Timeline.InCombat)
            {
                return false;
            }
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
            bool others = party.Any(x => x != null && x.IsAlive && MultiplayerGame.OwnerOf(x) != MultiplayerGame.OwnerOf(a));
            return others && Timeline.AheadOfSlowest(a) + cycles >= Timeline.CapCycles;
        }

        // team wait (multiplayer)
        static int _asker = -1, _askerChar, _cycles;
        static readonly HashSet<int> _yes = new();
        public static bool Asking => _asker >= 0;
        static readonly Rectangle VotePanel = new Rectangle(1280 - 420, 300, 840, 220);
        static Rectangle AcceptBtn => new Rectangle(VotePanel.X + 120, VotePanel.Bottom - 90, 260, 60);
        static Rectangle DeclineBtn => new Rectangle(VotePanel.Right - 380, VotePanel.Bottom - 90, 260, 60);

        public static void ResetVote() { _asker = -1; _yes.Clear(); }

        // applied "wvote" (every copy, in order)
        public static void ApplyVote(int player, int actor, string op, int cycles)
        {
            LocString who = Multiplayer.Player(player)?.Name ?? "player " + player;
            LogSight.Everyone++;
            try
            {
                switch (op)
                {
                    case "ask":
                        if (_asker >= 0)
                        {
                            return; // one at a time
                        }
                        _asker = player; _askerChar = actor; _cycles = cycles; _yes.Clear(); _yes.Add(player);
                        Game1.Announcements.Add(new TextStorage(Loc.S("wait_control.wants_everyone_to_wait_together", ("who", who), ("describe", Describe(cycles))), Color.LightGreen, new EntityList<Entity>()));
                        break;
                    case "yes":
                        if (_asker < 0)
                        {
                            return;
                        }
                        _yes.Add(player);
                        break;
                    case "no":
                        if (_asker < 0)
                        {
                            return;
                        }
                        Game1.Announcements.Add(new TextStorage(Loc.S("wait_control.would_rather_not_wait", ("who", who), ("describe", Describe(_cycles))), Color.Orange, new EntityList<Entity>()));
                        ResetVote();
                        return;
                }
                if (_asker < 0 || !DisturbanceVote.Voters().All(_yes.Contains))
                {
                    return;
                }
                int c = _cycles; ResetVote();
                if (!GroupTravel.AllTogether())
                {
                    Game1.Announcements.Add(new TextStorage(Loc.S("wait_control.the_party_isn_t_all_in"), Color.Orange, new EntityList<Entity>()));
                    return;
                }
                // whoever is behind catches up first
                Timeline.Unite(Loc.En("wait_control.waiting_together_everyone_into_the_present"));
                foreach (var x in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Where(x => x != null && x.IsAlive))
                    x.CooldownCycles = Math.Max(0, x.CooldownCycles) + c;
                Game1.Announcements.Add(new TextStorage(Loc.S("wait_control.everyone_waits_together", ("describe", Describe(c))), Color.Green, new EntityList<Entity>()));
                Game1.IncrementAndCycleWorld();
            }
            finally { LogSight.Everyone--; }
        }

        public static bool UpdateVotePrompt(Point mouse, bool click)
        {
            if (_asker < 0 || _yes.Contains(Multiplayer.LocalId) || !click)
            {
                return false;
            }
            if (AcceptBtn.Contains(mouse))
            {
                MultiplayerGame.Submit("wvote", 0, Game1.GameState, new { Op = "yes", Cycles = _cycles });
                return true;
            }
            if (DeclineBtn.Contains(mouse))
            {
                MultiplayerGame.Submit("wvote", 0, Game1.GameState, new { Op = "no", Cycles = _cycles });
                return true;
            }
            return VotePanel.Contains(mouse);
        }

        public static void DrawVotePrompt(SpriteBatch sb, Point mouse)
        {
            if (_asker < 0)
            {
                return;
            }
            bool answered = _yes.Contains(Multiplayer.LocalId);
            string who = Multiplayer.Player(_asker)?.Name ?? "Someone";
            UITheme.Panel(sb, VotePanel, Loc.En("wait_control.wait_together"), true);
            Game1.DrawCenteredTextAtPosition(sb, (_asker == Multiplayer.LocalId ? Loc.T("wait_control.waiting_for_the_others_to_agree", ("describe", Describe(_cycles))) : (answered ? Loc.T("wait_control.waiting_for_everyone_to_agree") : Loc.T("wait_control.wants_to_wait_whoever_is_behind", ("who", who), ("describe", Describe(_cycles))))),
                VotePanel.Center.X, VotePanel.Y + 80, Game1.BabyShibafont, UITheme.Text);
            if (answered)
            {
                return;
            }
            foreach (var (r, t) in new[] { (AcceptBtn, "Agree"), (DeclineBtn, "Decline") })
            {
                UITheme.ButtonFrame(sb, r, r.Contains(mouse), false);
                var sz = Game1.Shibafont.MeasureString(Loc.Show(t));
                sb.DrawString(Game1.Shibafont, Loc.Show(t), new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
        }

        // the picker
        public static bool IsOpen;
        static string _field = "";
        static bool _minutes;
        static readonly (string Label, int Cycles)[] Presets =
        {
            (Loc.EnLabel("wait_control.1_second"), 10), (Loc.EnLabel("wait_control.5_seconds"), 50), (Loc.EnLabel("wait_control.10_seconds"), 100), (Loc.EnLabel("wait_control.30_seconds"), 300),
            (Loc.EnLabel("wait_control.1_minute"), 600), (Loc.EnLabel("wait_control.5_minutes"), 3000), (Loc.EnLabel("wait_control.10_minutes"), 6000), (Loc.EnLabel("wait_control.1_hour"), 36000),
        };
        static readonly Rectangle Box = new Rectangle(1280 - 360, 330, 720, 560);
        static Rectangle PresetRect(int i) => new Rectangle(Box.X + 40 + (i % 2) * 330, Box.Y + 80 + (i / 2) * 76, 310, 60);
        static Rectangle FieldRect => new Rectangle(Box.X + 40, Box.Y + 416, 300, 60);
        static Rectangle UnitRect => new Rectangle(Box.X + 360, Box.Y + 416, 140, 60);
        static Rectangle GoRect => new Rectangle(Box.X + 520, Box.Y + 416, 160, 60);
        static Rectangle CancelRect => new Rectangle(Box.X + 520, Box.Bottom - 76, 160, 56);

        public static void Open() { IsOpen = true; _field = ""; _minutes = false; }
        public static void Close() { IsOpen = false; }

        // every frame, early in Update (before the turn gate and the screens)
        public static void Update(Game1 g)
        {
            if (Game1.GameState != "partyturn")
            {
                IsOpen = false;
                return;
            }
            // "wait" chosen from the tabs / the wheel: the picker instead of the list of worded lengths
            if (Game1.SelectedCommand == "wait" && Game1.CommandBuilderStage == "pickingsubjects")
            {
                Game1.CommandBuilderStage = "none"; Game1.SelectedCommand = ""; Game1.SelectedEntities.Clear(); Game1.CurrentSubjectIndex = 0;
                Open();
            }
            if (!IsOpen)
            {
                return;
            }
            var keys = g.KeysNewlyPressed;
            var m = Game1.ToVirtual(Game1.currentMouseState);
            bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            int chosen = -1;
            foreach (var k in keys)
            {
                if (k >= Keys.D0 && k <= Keys.D9 && _field.Length < 6)
                {
                    _field += (char)('0' + (k - Keys.D0));
                }
                else if (k >= Keys.NumPad0 && k <= Keys.NumPad9 && _field.Length < 6)
                {
                    _field += (char)('0' + (k - Keys.NumPad0));
                }
                else if ((k == Keys.OemPeriod || k == Keys.Decimal) && !_field.Contains('.'))
                {
                    _field += ".";
                }
                else if (k == Keys.Back && _field.Length > 0)
                {
                    _field = _field[..^1];
                }
                else if (k == Keys.Tab || k == Keys.M)
                {
                    _minutes = !_minutes;
                }
                else if (k == Keys.Enter)
                {
                    chosen = FieldCycles();
                }
                else if (k == Keys.Escape)
                {
                    Close();
                    Swallow(g);
                    return;
                }
            }
            if (click)
            {
                for (int i = 0; i < Presets.Length; i++)
                {
                    if (PresetRect(i).Contains(m))
                    {
                        chosen = Presets[i].Cycles;
                    }
                }
                if (UnitRect.Contains(m))
                {
                    _minutes = !_minutes;
                }
                if (GoRect.Contains(m))
                {
                    chosen = FieldCycles();
                }
                if (CancelRect.Contains(m) || !Box.Contains(m))
                {
                    Close();
                    Swallow(g);
                    return;
                }
            }
            if (chosen > 0)
            {
                Close();
                Swallow(g);
                var me = Game1.MostRecentPartyTurnArchitect;
                if (me != null)
                {
                    Do(me, chosen);
                }
                return;
            }
            Swallow(g);
        }

        static int FieldCycles()
        {
            if (!double.TryParse(_field, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || n <= 0)
            {
                return -1;
            }
            return (int)Math.Clamp(Math.Round(n * (_minutes ? 60 : 1) * CyclesPerSecond), 1, MaxCycles);
        }

        static void Swallow(Game1 g)
        {
            g.KeysNewlyPressed.Clear();
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
        }

        public static void Draw(SpriteBatch sb, Point m)
        {
            if (!IsOpen || Game1.GameState != "partyturn")
            {
                return;
            }
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.35f);
            UITheme.Panel(sb, Box, "Wait", true);
            var small = Game1.BabyShibafont;
            for (int i = 0; i < Presets.Length; i++) Btn(sb, PresetRect(i), Loc.Label(Presets[i].Label), m);
            sb.DrawString(small, Loc.T("wait_control.or_type_a_length_enter_to"), new Vector2(Box.X + 40, Box.Y + 378), UITheme.TextMuted);
            UITheme.Panel(sb, FieldRect, null, false, UITheme.Accent, new Color(10, 10, 16, 240));
            string shown = _field + ((DateTime.UtcNow.Millisecond / 500) % 2 == 0 ? "_" : " ");
            sb.DrawString(Game1.Shibafont, Loc.Show(shown), new Vector2(FieldRect.X + 14, FieldRect.Y + 12), UITheme.Text);
            Btn(sb, UnitRect, (_minutes ? Loc.T("wait_control.minutes") : Loc.T("wait_control.seconds")), m);
            Btn(sb, GoRect, Loc.T("wait_control.wait"), m);
            Btn(sb, CancelRect, Loc.T("wait_control.cancel"), m);
            if (FieldCycles() is int c && c > 0)
            {
                sb.DrawString(small, Loc.Show("= " + Describe(c)), new Vector2(Box.X + 40, Box.Y + 490), UITheme.Text);
            }
        }

        // the quick wait button (under the combat lens): click waits, drag along the strip picks the length
        public static readonly Rectangle QuickRect = new Rectangle(2498, 908, 62, 59);
        static readonly (string Short, int Cycles)[] Quick = { ("1c", 1), ("5c", 5), ("1s", 10), ("2s", 20), ("3s", 30) };
        public static int QuickIndex = 2;
        static bool _qDown, _qDragged;
        static Point _qPress;
        const int StopW = 84;
        static Rectangle StripRect => new Rectangle(QuickRect.X - Quick.Length * StopW - 10, QuickRect.Y + 2, Quick.Length * StopW + 8, QuickRect.Height - 4);
        static Rectangle StopRect(int i) => new Rectangle(StripRect.X + 4 + i * StopW, StripRect.Y + 4, StopW - 4, StripRect.Height - 8);

        // true when the mouse belongs to the button this frame
        public static bool UpdateQuick(Point m, bool down, bool pressed)
        {
            if (pressed && QuickRect.Contains(m))
            {
                _qDown = true; _qDragged = false; _qPress = m;
                return true;
            }
            if (!_qDown)
            {
                return false;
            }
            if (down)
            {
                if (Math.Abs(m.X - _qPress.X) > 10)
                {
                    _qDragged = true;
                }
                if (_qDragged)
                {
                    int i = (int)Math.Floor((m.X - StripRect.X - 4) / (double)StopW);
                    QuickIndex = Math.Clamp(i, 0, Quick.Length - 1);
                }
                return true;
            }
            // released
            _qDown = false;
            if (!_qDragged && QuickRect.Contains(m) && Game1.MostRecentPartyTurnArchitect is Architect me)
            {
                Do(me, Quick[QuickIndex].Cycles);
            }
            return true;
        }

        public static void DrawQuick(SpriteBatch sb, Point m)
        {
            bool hover = QuickRect.Contains(m);
            UITheme.ButtonFrame(sb, QuickRect, hover || _qDown, _qDown);
            var c = new Vector2(QuickRect.Center.X, QuickRect.Y + 20);
            Color ink = UITheme.Text;
            // an hourglass
            UITheme.Line(sb, c + new Vector2(-9, -11), c + new Vector2(9, -11), ink, 2f);
            UITheme.Line(sb, c + new Vector2(-9, 11), c + new Vector2(9, 11), ink, 2f);
            UITheme.Line(sb, c + new Vector2(-8, -11), c + new Vector2(8, 11), ink, 2f);
            UITheme.Line(sb, c + new Vector2(8, -11), c + new Vector2(-8, 11), ink, 2f);
            var font = Game1.BabyShibafont;
            string label = "<" + Quick[QuickIndex].Short + ">";
            var sz = font.MeasureString(label);
            float sc = Math.Min(1f, (QuickRect.Width - 6) / sz.X);
            sb.DrawString(font, label, new Vector2(QuickRect.Center.X - sz.X * sc / 2, QuickRect.Bottom - sz.Y * sc - 3), UITheme.Accent, 0, Vector2.Zero, sc, SpriteEffects.None, 0);
            if (_qDown && _qDragged)
            {
                UITheme.Panel(sb, StripRect, null, false, UITheme.Accent, new Color(10, 10, 16, 245));
                for (int i = 0; i < Quick.Length; i++)
                {
                    var r = StopRect(i);
                    if (i == QuickIndex)
                    {
                        UITheme.Fill(sb, r, UITheme.Accent * 0.35f);
                    }
                    string t = Describe(Quick[i].Cycles);
                    var ts = font.MeasureString(Loc.Show(t));
                    float s2 = Math.Min(1f, (r.Width - 6) / ts.X);
                    sb.DrawString(font, Loc.Show(t), new Vector2(r.Center.X - ts.X * s2 / 2, r.Center.Y - ts.Y * s2 / 2), i == QuickIndex ? UITheme.Text : UITheme.TextMuted, 0, Vector2.Zero, s2, SpriteEffects.None, 0);
                }
            }
            else if (hover)
            {
                string tip = Loc.T("wait_control.quick_hint", ("describe", Describe(Quick[QuickIndex].Cycles)));
                var ts = font.MeasureString(Loc.Show(tip));
                var box = new Rectangle(QuickRect.X - (int)ts.X - 24, QuickRect.Center.Y - (int)ts.Y / 2 - 4, (int)ts.X + 16, (int)ts.Y + 8);
                UITheme.Fill(sb, box, new Color(10, 10, 16, 240));
                sb.DrawString(font, Loc.Show(tip), new Vector2(box.X + 8, box.Y + 4), UITheme.Text);
            }
        }

        static void Btn(SpriteBatch sb, Rectangle r, string t, Point m)
        {
            UITheme.ButtonFrame(sb, r, r.Contains(m), false);
            var sz = Game1.BabyShibafont.MeasureString(Loc.Show(t));
            sb.DrawString(Game1.BabyShibafont, Loc.Show(t), new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
        }
    }
}
