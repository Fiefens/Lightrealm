using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class ScreenKit
    {
        // mode colours
        public static readonly Color UnchartedColor = UITheme.Accent;
        public static readonly Color RealmwalkerColor = new Color(242, 190, 46);   // gold
        public static readonly Color CreatorColor = new Color(64, 228, 214);       // teal

        // input (read once per frame)
        public static Point Mouse { get; private set; }
        public static bool Click { get; private set; }
        public static int Scroll { get; private set; }
        public static List<Keys> Keys { get; private set; } = new();
        static int _lastWheel;

        public static void Begin(Game1 game)
        {
            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            if (sx <= 0 || sy <= 0)
            {
                sx = 1;
                sy = 1;
            }
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            Mouse = new Point((int)((Game1.currentMouseState.X - ox) / sx), (int)((Game1.currentMouseState.Y - oy) / sy));
            Click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            int wheel = Game1.currentMouseState.ScrollWheelValue;
            Scroll = Math.Sign(_lastWheel - wheel);
            _lastWheel = wheel;
            Keys = game.KeysNewlyPressed;
        }

        public static void Consume(Game1 game)
        {
            Click = false;
            game.KeysNewlyPressed.Clear();
            var c = Game1.currentMouseState;
            Game1.previousMouseState = c;
        }

        public static bool Pressed(Rectangle r, bool enabled = true) => enabled && Click && r.Contains(Mouse);
        public static bool Hover(Rectangle r) => r.Contains(Mouse);
        public static bool Key(Keys k) => Keys.Contains(k);

        // safe text
        public static string Safe(SpriteFont f, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? "";
            }
            var chars = f.Characters;
            System.Text.StringBuilder sb = null;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\n' || chars.Contains(ch))
                {
                    sb?.Append(ch);
                    continue;
                }
                sb ??= new System.Text.StringBuilder(text, 0, i, text.Length);
                sb.Append(f.DefaultCharacter ?? '?');
            }
            return sb?.ToString() ?? text;
        }

        public static void Draw(SpriteBatch sb, SpriteFont f, string text, Vector2 at, Color c) => sb.DrawString(f, Loc.Show(Safe(f, text)), at, c);
        public static Vector2 Measure(SpriteFont f, string text) => f.MeasureString(Loc.Show(Safe(f, text)));

        // frame
        public static readonly Rectangle BackRect = new Rectangle(80, 1300, 320, 72);

        public static void Breadcrumb(SpriteBatch sb, Color mode, params string[] parts)
        {
            var f = Game1.Shibafont;
            float x = 80; const float y = 56;
            UITheme.Fill(sb, new Rectangle(80, 40, 8, 52), mode);
            x += 28;
            for (int i = 0; i < parts.Length; i++)
            {
                var c = i == parts.Length - 1 ? UITheme.Text : UITheme.TextMuted;
                Draw(sb, f, parts[i], new Vector2(x, y), c);
                x += Measure(f, parts[i]).X;
                if (i < parts.Length - 1)
                {
                    sb.DrawString(f, "  /  ", new Vector2(x, y), UITheme.TextFaint);
                    x += f.MeasureString("  /  ").X;
                }
            }
        }

        public static void Background(SpriteBatch sb)
        {
            Backdrop.DrawPrisms(sb, 0.45f);
            Backdrop.DrawMenu(sb);
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.15f);
        }

        // widgets
        public static void Button(SpriteBatch sb, Rectangle r, string text, bool enabled = true, bool selected = false, Color? accent = null)
        {
            bool hov = enabled && r.Contains(Mouse);
            UITheme.ButtonFrame(sb, r, hov || selected, hov && Game1.currentMouseState.LeftButton == ButtonState.Pressed);
            if (selected)
            {
                UITheme.Outline(sb, r, accent ?? UITheme.Accent, 3);
            }
            var f = Game1.Shibafont;
            var sz = Measure(f, text);
            if (sz.X > r.Width - 24)
            {
                f = Game1.BabyShibafont;
                sz = Measure(f, text);
            }
            Draw(sb, f, text, new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), enabled ? UITheme.Text : UITheme.TextFaint);
            if (!enabled)
            {
                UITheme.Fill(sb, r, Color.Black * 0.35f);
            }
        }

        public static void Checkbox(SpriteBatch sb, Rectangle r, string label, bool on, Color? accent = null)
        {
            bool hov = r.Contains(Mouse);
            int s = r.Height - 16;
            var box = new Rectangle(r.X + 8, r.Y + 8, s, s);
            UITheme.Fill(sb, box, UITheme.PanelFillSolid);
            UITheme.Outline(sb, box, hov ? (accent ?? UITheme.Accent) : UITheme.EdgeDim, 3);
            if (on)
            {
                UITheme.Fill(sb, new Rectangle(box.X + 9, box.Y + 9, s - 18, s - 18), accent ?? UITheme.Accent);
            }
            var f = Game1.Shibafont;
            var sz = Measure(f, label);
            Draw(sb, f, label, new Vector2(box.Right + 18, r.Y + (r.Height - sz.Y) / 2), hov ? UITheme.Text : UITheme.TextMuted);
        }

        public static void Card(SpriteBatch sb, Rectangle r, string title, string subtitle, bool selected, bool enabled, Color accent)
        {
            bool hov = enabled && r.Contains(Mouse);
            UITheme.Panel(sb, r, null, false, hov || selected ? accent : UITheme.EdgeDim);
            UITheme.Diamond(sb, new Vector2(r.Center.X, r.Y + r.Height * 0.32f), Math.Min(r.Width, r.Height) * 0.28f, (enabled ? accent : UITheme.TextFaint) * (hov || selected ? 1f : 0.7f), ring: !selected);
            var f = Game1.Shibafont;
            var sz = Measure(f, title);
            Draw(sb, f, title, new Vector2(r.Center.X - sz.X / 2, r.Y + r.Height * 0.58f), enabled ? UITheme.Text : UITheme.TextFaint);
            if (!string.IsNullOrEmpty(subtitle))
            {
                Wrapped(sb, Game1.BabyShibafont, subtitle, new Rectangle(r.X + 30, (int)(r.Y + r.Height * 0.58f + sz.Y + 16), r.Width - 60, r.Height), UITheme.TextMuted, center: true);
            }
            if (!enabled)
            {
                UITheme.Fill(sb, r, Color.Black * 0.4f);
            }
        }

        public static Rectangle Tab(Rectangle strip, int i, int count) =>
            new Rectangle(strip.X + i * strip.Width / count, strip.Y, strip.Width / count - 8, strip.Height);

        public static void Tabs(SpriteBatch sb, Rectangle strip, IList<string> labels, int selected, Color accent)
        {
            for (int i = 0; i < labels.Count; i++)
            {
                var r = Tab(strip, i, labels.Count);
                bool hov = r.Contains(Mouse);
                UITheme.Fill(sb, r, i == selected ? UITheme.TabFill : UITheme.PanelFill * 0.6f);
                if (i == selected)
                {
                    UITheme.Fill(sb, new Rectangle(r.X, r.Bottom - 5, r.Width, 5), accent);
                }
                else if (hov)
                {
                    UITheme.Fill(sb, new Rectangle(r.X, r.Bottom - 3, r.Width, 3), UITheme.EdgeDim);
                }
                var sz = Measure(Game1.Shibafont, labels[i]);
                Draw(sb, Game1.Shibafont, labels[i], new Vector2(r.Center.X - sz.X / 2, r.Center.Y - sz.Y / 2), i == selected ? UITheme.Text : UITheme.TextMuted);
            }
        }

        public static Rectangle Row(Rectangle area, int i, int rowHeight = 96) => new Rectangle(area.X, area.Y + i * rowHeight, area.Width, rowHeight - 8);
        public static int VisibleRows(Rectangle area, int rowHeight = 96) => area.Height / rowHeight;

        public static void TextBox(SpriteBatch sb, Rectangle r, string value, bool focused, string placeholder = "")
        {
            UITheme.Fill(sb, r, UITheme.PanelFillSolid);
            UITheme.Outline(sb, r, focused ? UITheme.Accent : UITheme.EdgeDim, 2);
            bool empty = string.IsNullOrEmpty(value);
            string shown = empty ? placeholder : value + (focused && (DateTime.Now.Millisecond / 500) == 0 ? "|" : "");
            var sz = Measure(Game1.Shibafont, shown.Length > 0 ? shown : " ");
            Draw(sb, Game1.Shibafont, shown, new Vector2(r.X + 16, r.Y + (r.Height - sz.Y) / 2), empty ? UITheme.TextFaint : UITheme.Text);
        }

        public static void Type(ref string value, int max) => MultiplayerScreens.Type(ref value, Keys, max);

        public static float Wrapped(SpriteBatch sb, SpriteFont f, string text, Rectangle area, Color c, bool center = false)
        {
            text = Safe(f, text);
            float y = area.Y;
            foreach (var para in Loc.Show((text ?? "")).Split('\n'))
            {
                string line = "";
                foreach (var word in Loc.Show(para).Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (f.MeasureString(Loc.Show(next)).X > area.Width && line.Length > 0)
                    {
                        Line(line); line = word;
                    }
                    else
                    {
                        line = next;
                    }
                }
                Line(line);
            }
            return y;

            void Line(string s)
            {
                if (y + f.LineSpacing > area.Bottom)
                {
                    return;
                }
                float x = center ? area.X + (area.Width - f.MeasureString(Loc.Show(s)).X) / 2 : area.X;
                sb.DrawString(f, Loc.Show(s), new Vector2(x, y), c);
                y += f.LineSpacing;
            }
        }

        public static void Label(SpriteBatch sb, string text, int x, int y, Color? c = null, bool small = false) =>
            Draw(sb, small ? Game1.BabyShibafont : Game1.Shibafont, text ?? "", new Vector2(x, y), c ?? UITheme.Text);

        // A lock marker for something that can't be played right now
        public static void Lock(SpriteBatch sb, Vector2 at, Color c)
        {
            UITheme.Fill(sb, new Rectangle((int)at.X - 12, (int)at.Y - 2, 24, 18), c);
            UITheme.Outline(sb, new Rectangle((int)at.X - 8, (int)at.Y - 16, 16, 16), c, 3);
        }
    }
}
