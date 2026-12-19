using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class PersuadeScreen
    {
        static Persuasion.Pending _for;
        static float[] _pos, _dir, _speed, _center;
        static int[] _result;            // 0 = still moving, 1 = hit, -1 = miss
        static float _done = -1;         // seconds since the last bar stopped
        static bool _prevDown, _prevSpace;
        static float _age;
        const float Grace = 0.35f;
        static readonly Random _rnd = new Random();

        public static bool? AutoWin;
        public static string AutoChoice;

        public static bool Open => Persuasion.Mine() != null && Game1.GameWorld != null;

        static readonly Rectangle Box = new Rectangle(680, 380, 1200, 640);
        static Rectangle Choice(int i) => new Rectangle(Box.X + 80, Box.Y + 190 + i * 100, Box.Width - 160, 80);

        static void Start(Persuasion.Pending p)
        {
            _for = p; _done = -1; _age = 0;
            _prevDown = Game1.currentMouseState.LeftButton == ButtonState.Pressed;   // a held button isn't a new click
            _prevSpace = TurnActions.Keyboard.IsKeyDown(Keys.Space);
            int n = Math.Max(1, p.Bars);
            _pos = new float[n]; _dir = new float[n]; _speed = new float[n]; _center = new float[n]; _result = new int[n];
            for (int i = 0; i < n; i++)
            {
                _pos[i] = (float)_rnd.NextDouble(); _dir[i] = _rnd.Next(2) == 0 ? 1 : -1;
                _speed[i] = p.Speed * (0.8f + (float)_rnd.NextDouble() * 0.5f);
                _center[i] = p.Window + (float)_rnd.NextDouble() * (1 - 2 * p.Window);
            }
        }

        static int Needed(int n) => n >= 5 ? n - 1 : n;   // (was n-1 from 4 bars: too easy)

        public static bool Update(Point m, List<Keys> newly, float dt)
        {
            var p = Persuasion.Mine();
            if (p == null)
            {
                _for = null;
                return false;
            }
            if (_for != p && p.Mode != "confront" && p.Mode != "gate")
            {
                Start(p);
            }
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown; _prevDown = down;
            bool space = TurnActions.Keyboard.IsKeyDown(Keys.Space);
            bool spacePress = space && !_prevSpace; _prevSpace = space;

            if (p.Mode == "confront" || p.Mode == "gate")
            {
                _for = p;
                string pick = AutoChoice;
                if (pick == null)
                {
                    string[] ids = { "demand", "persuade", "fight", "leave" };
                    for (int i = 0; i < 4; i++)
                        if (newly.Contains(Keys.D1 + i) || (click && Choice(i).Contains(m)))
                        {
                            pick = ids[i];
                        }
                    if (newly.Contains(Keys.Escape))
                    {
                        newly.Remove(Keys.Escape);
                        pick = "leave";
                    }
                }
                if (pick != null)
                {
                    Persuasion.SubmitChoice(p, pick);
                }
                return true;
            }

            if (_for != p)
            {
                Start(p);
            }
            if (AutoWin is bool aw)
            {
                Persuasion.Submit(p, aw);
                _for = null;
                return true;
            }
            if (newly.Contains(Keys.Escape))
            {
                newly.Remove(Keys.Escape);
                Persuasion.Submit(p, false);
                _for = null;
                return true;
            } // giving up is a failed try

            int n = _pos.Length;
            _age += dt;
            bool enter = newly.Contains(Keys.Enter);
            if (_age < Grace)
            {
                click = spacePress = enter = false;
            }
            if (_done >= 0)
            {
                _done += dt;
                if (_done > 0.9f)
                {
                    int hits = _result.Count(r => r == 1);
                    Persuasion.Submit(p, hits >= Needed(n));
                    _for = null;
                }
                return true;
            }
            for (int i = 0; i < n; i++)
            {
                if (_result[i] != 0)
                {
                    continue;
                }
                _pos[i] += _dir[i] * _speed[i] * dt;
                if (_pos[i] > 1)
                {
                    _pos[i] = 2 - _pos[i];
                    _dir[i] = -1;
                }
                if (_pos[i] < 0)
                {
                    _pos[i] = -_pos[i];
                    _dir[i] = 1;
                }
            }
            if (click || spacePress || enter)
            {
                int i = Array.IndexOf(_result, 0);
                if (i >= 0)
                {
                    _result[i] = Math.Abs(_pos[i] - _center[i]) <= p.Window ? 1 : -1;
                    try { (_result[i] == 1 ? Game1.Block : Game1.Shatter)?.Play(0.5f * (Game1.SoundVolume / 100f), _result[i] == 1 ? 0.2f : -0.2f, 0); } catch { }
                    // a miss too many: no need to finish
                    if (_result.Count(r => r == -1) > n - Needed(n) || Array.IndexOf(_result, 0) < 0)
                    {
                        _done = 0;
                    }
                }
            }
            return true;
        }

        public static void Draw(SpriteBatch sb)
        {
            var p = Persuasion.Mine();
            if (p == null || Game1.GameWorld == null)
            {
                return;
            }
            var by = Entity.EntityGetOrNull<Architect>(p.By); var t = Entity.EntityGetOrNull<Architect>(p.Target);
            if (by == null || t == null)
            {
                return;
            }
            var font = UITheme.Small; var big = UITheme.Large;
            sb.Draw(UITheme.Pixel, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.45f);
            if (p.Mode == "gate")
            {
                var (_, go) = Quests.Gatekeeper.Find(t.ID);
                UITheme.Panel(sb, Box, Loc.En("persuade_screen.blocks_the_way", ("T", Game1.Capitalize(t.ReferredToNames[0]))), true, UITheme.Event, new Color(10, 8, 16, 245));
                string[] gl =
                {
                    go != null ? Quests.Gatekeeper.ComplyLabel(go, t) + (" " + Loc.En("persuade_screen.given_back_after")) : Loc.EnLabel("persuade_screen.comply"),
                    Loc.En("persuade_screen.persuade_them") + Persuasion.Line(Persuasion.Asks[p.Ask], t, null) + ")",
                    Loc.EnLabel("persuade_screen.fight_they_re_strong"),
                    Loc.EnLabel("persuade_screen.walk_away_for_now"),
                };
                var gm = InteractionWheel.Mouse;
                for (int i = 0; i < 4; i++)
                {
                    var r = Choice(i); bool hov = r.Contains(gm);
                    UITheme.ButtonFrame(sb, r, hov);
                    sb.DrawString(font, Loc.Show($"[{i + 1}]  {Loc.Label(gl[i])}"), new Vector2(r.X + 24, r.Y + 24), hov ? UITheme.Accent : UITheme.Text);
                }
                return;
            }
            if (p.Mode == "confront")
            {
                UITheme.Panel(sb, Box, $"Confronting {t.ReferredToNames[0]}", true, UITheme.Event, new Color(10, 8, 16, 245));
                var q = Game1.GameWorld.AllQuests.ToList().FirstOrDefault(x => x?.ID == p.QuestId);
                var st = q?.Plan != null && p.Step >= 0 && p.Step < q.Plan.Steps.Count ? q.Plan.Steps[p.Step] : null;
                string[] labels =
                {
                    (Loc.En("persuade_screen.demand") + " ") + Persuasion.DemandLabel(st?.V("demand", "item") ?? "item", t, st),
                    Loc.En("persuade_screen.persuade_them") + Persuasion.Line(Persuasion.Asks[p.Ask], t, st) + ")",
                    "Fight",
                    Loc.EnLabel("persuade_screen.walk_away_for_now"),
                };
                var m = InteractionWheel.Mouse;
                for (int i = 0; i < 4; i++)
                {
                    var r = Choice(i); bool hov = r.Contains(m);
                    UITheme.ButtonFrame(sb, r, hov);
                    sb.DrawString(font, Loc.Show($"[{i + 1}]  {Loc.Label(labels[i])}"), new Vector2(r.X + 24, r.Y + 24), hov ? UITheme.Accent : UITheme.Text);
                }
                return;
            }
            if (_for != p || _pos == null)
            {
                return;
            }
            UITheme.Panel(sb, Box, $"Persuading {t.ReferredToNames[0]}", true, UITheme.Social, new Color(10, 8, 16, 245));
            string line = Persuasion.Line(Persuasion.Asks[p.Ask], t, Persuasion.StepOf(p, t));
            var size = font.MeasureString(Loc.Show(line));
            sb.DrawString(font, Loc.Show(line), new Vector2(Box.Center.X - Math.Min(size.X, Box.Width - 120) / 2, Box.Y + 90), UITheme.Social);
            int n = _pos.Length;
            for (int i = 0; i < n; i++)
            {
                var r = new Rectangle(Box.X + 80, Box.Y + 170 + i * (360 / Math.Max(1, n)), Box.Width - 160, 46);
                sb.Draw(UITheme.Pixel, r, new Color(24, 22, 34));
                int wx = r.X + (int)((_center[i] - p.Window) * r.Width), ww = (int)(2 * p.Window * r.Width);
                Color win = _result[i] == 1 ? UITheme.Success : _result[i] == -1 ? UITheme.Danger : UITheme.AccentDim;
                sb.Draw(UITheme.Pixel, new Rectangle(wx, r.Y, ww, r.Height), win * 0.8f);
                int mx = r.X + (int)(_pos[i] * r.Width);
                sb.Draw(UITheme.Pixel, new Rectangle(mx - 4, r.Y - 8, 8, r.Height + 16), _result[i] == 0 && Array.IndexOf(_result, 0) == i ? UITheme.Divine : UITheme.Edge);
            }
            int hits = _result.Count(r => r == 1);
            string hint = (_done >= 0 ? (hits >= Needed(n) ? Loc.T("persuade_screen.they_re_listening") : Loc.T("persuade_screen.they_re_not_convinced")) : Loc.T("persuade_screen.click_or_press_space_as_each", ("needed", Needed(n)), ("value", n)));
            sb.DrawString(font, Loc.Show(hint), new Vector2(Box.X + 80, Box.Bottom - 70), _done >= 0 ? (hits >= Needed(n) ? UITheme.Success : UITheme.Danger) : UITheme.TextMuted);
        }
    }
}
