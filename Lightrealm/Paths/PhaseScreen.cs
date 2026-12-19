using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class PhaseScreen
    {
        const int RowH = 64, W = 900;
        static bool _prevDown;

        public static bool Visible(Architect me)
            => me != null && me.PhaseChoicePending && Game1.GameState == "partyturn" && MultiplayerGame.IsMine(me);

        public static bool AnyModalOpen(Architect me) => Visible(me) || CrossingScreen.IsOpen || VoidScreen.IsOpen || ReforgeScreen.IsOpen;

        static Rectangle PanelFor(int n) { int h = 120 + n * (RowH + 10); return new Rectangle(1280 - W / 2, 720 - h / 2, W, h); }
        static Rectangle Row(Rectangle p, int i) => new Rectangle(p.X + 40, p.Y + 90 + i * (RowH + 10), p.Width - 80, RowH);

        public static void Update(Architect me, Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown;
            _prevDown = down;
            if (!Visible(me))
            {
                return;
            }
            var opts = PathEthereality.PhaseOptions(me);
            var p = PanelFor(opts.Count);
            if (click)
            {
                for (int i = 0; i < opts.Count; i++)
                    if (Row(p, i).Contains(m))
                    {
                        Pick(me, i);
                        break;
                    }
            }
            if (down)
            {
                var c = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            }
        }

        // picks a choice as if clicked (tests use it too)
        public static void Pick(Architect me, int i)
        {
            if (!TurnActions.InterceptOp("phase", new { Index = i }))
            {
                PathEthereality.ApplyPhase(me, i);
            }
        }

        public static void Draw(SpriteBatch sb, Architect me, Point m)
        {
            if (!Visible(me))
            {
                return;
            }
            var opts = PathEthereality.PhaseOptions(me);
            var p = PanelFor(opts.Count);
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), new Color(10, 4, 22) * 0.55f);
            UITheme.Panel(sb, p, Loc.En("phase_screen.step_out_of_the_fractal_realm"), true, new Color(170, 130, 230));
            for (int i = 0; i < opts.Count; i++)
            {
                var r = Row(p, i);
                UITheme.ButtonFrame(sb, r, r.Contains(m), false);
                var sz = UITheme.Large.MeasureString(Loc.Show(opts[i].Label));
                sb.DrawString(UITheme.Large, Loc.Show(opts[i].Label), new Vector2(r.X + 24, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
        }
    }

    public static class CrossingScreen
    {
        const int RowH = 52, W = 900, MaxRows = 16;
        static Architect _who;
        static int _scroll;
        static bool _prevDown;
        static int _prevWheel;

        public static bool IsOpen => _who != null;
        public static void Open(Architect a) { _who = a; _scroll = 0; }
        public static void Close() => _who = null;

        static Rectangle Panel(int n) { int h = 170 + Math.Min(n, MaxRows) * (RowH + 6); return new Rectangle(1280 - W / 2, 720 - h / 2, W, h); }
        static Rectangle Row(Rectangle p, int i) => new Rectangle(p.X + 40, p.Y + 80 + i * (RowH + 6), p.Width - 80, RowH);
        static Rectangle CancelBtn(Rectangle p) => new Rectangle(p.Center.X - 140, p.Bottom - 74, 280, 56);

        public static void Update(Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown;
            _prevDown = down;
            int wheel = Game1.currentMouseState.ScrollWheelValue; int dw = wheel - _prevWheel; _prevWheel = wheel;
            if (_who == null)
            {
                return;
            }
            if (Game1.GameWorld == null || !_who.IsAlive || Game1.GameState != "partyturn")
            {
                Close();
                return;
            }
            var list = PathEthereality.Destinations(_who);
            var p = Panel(list.Count);
            if (dw != 0)
            {
                _scroll = Math.Clamp(_scroll - Math.Sign(dw), 0, Math.Max(0, list.Count - MaxRows));
            }
            if (click)
            {
                if (CancelBtn(p).Contains(m))
                {
                    Close();
                }
                else
                {
                    for (int i = 0; i < Math.Min(MaxRows, list.Count - _scroll); i++)
                        if (Row(p, i).Contains(m))
                        {
                            var who = _who;
                            Close();
                            PathEthereality.Choose(who, list[i + _scroll]);
                            break;
                        }
                }
            }
            if (down)
            {
                var c = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            }
        }

        public static void Draw(SpriteBatch sb, Point m)
        {
            if (_who == null || Game1.GameWorld == null)
            {
                return;
            }
            var list = PathEthereality.Destinations(_who);
            var p = Panel(list.Count);
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), new Color(10, 4, 22) * 0.55f);
            UITheme.Panel(sb, p, Loc.En("phase_screen.cross_to"), true, new Color(170, 130, 230));
            for (int i = 0; i < Math.Min(MaxRows, list.Count - _scroll); i++)
            {
                var r = Row(p, i); var l = list[i + _scroll];
                UITheme.ButtonFrame(sb, r, r.Contains(m), false);
                string t = l.Name + (string.IsNullOrEmpty(l.Type) ? "" : "  (" + l.Type + ")");
                var sz = UITheme.Small.MeasureString(Loc.Show(t));
                sb.DrawString(UITheme.Small, Loc.Show(t), new Vector2(r.X + 20, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
            var cb = CancelBtn(p);
            UITheme.ButtonFrame(sb, cb, cb.Contains(m), false);
            var cs = UITheme.Large.MeasureString(Loc.T("phase_screen.cancel"));
            sb.DrawString(UITheme.Large, Loc.T("phase_screen.cancel"), new Vector2(cb.Center.X - cs.X / 2, cb.Center.Y - cs.Y / 2), UITheme.Text);
        }
    }
}
