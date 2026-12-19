using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class PathHud
    {
        public static Func<Architect, int> VoidCount = a => 0;
        public static Func<Architect, int> IllusionCount = a => 0;

        public static Point Anchor = new Point(62, 262);
        // the strip stays left of this (the Open Menu button)
        public const int RightLimit = 396;

        public static decimal StormMax(Architect a) => a.PathOfStormsLevel >= 6 ? 150 : 100;
        const double MarkWindow = 120;   // cycles (12 s)
        const float TextScale = 0.75f;

        static string _hover;
        static int _hoverY;

        // the potion tooltip, after the buttons so none covers it
        public static void DrawLate(SpriteBatch sb)
        {
            if (_hover == null)
            {
                return;
            }
            var font = UITheme.Small;
            var hs = font.MeasureString(Loc.Show(_hover)) * TextScale;
            var box = new Rectangle(Anchor.X - 6, _hoverY, (int)hs.X + 16, (int)hs.Y + 8);
            UITheme.Fill(sb, box, new Color(10, 10, 16, 240));
            sb.DrawString(font, Loc.Show(_hover), new Vector2(box.X + 8, box.Y + 3), UITheme.Text, 0, Vector2.Zero, TextScale, SpriteEffects.None, 0);
            _hover = null;
        }

        public static void Draw(SpriteBatch sb, Architect a)
        {
            _hover = null;
            if (sb == null || a == null)
            {
                return;
            }
            var font = UITheme.Small;
            int x = Anchor.X, y = Anchor.Y;
            const int gap = 12;

            void Label(string s, Color c)
            {
                float w = font.MeasureString(Loc.Show(s)).X * TextScale;
                if (x + w > RightLimit)
                {
                    return; // (never under the button)
                }
                sb.DrawString(font, Loc.Show(s), new Vector2(x, y - 3), c, 0, Vector2.Zero, TextScale, SpriteEffects.None, 0);
                x += (int)w + gap;
            }

            if (a.PathOfStormsLevel >= 1)
            {
                float f = (float)Math.Clamp(a.StormCharge / StormMax(a), 0m, 1m);
                var back = new Rectangle(x, y + 3, 60, 10);
                UITheme.Fill(sb, back, Color.Black * 0.8f);
                UITheme.Fill(sb, new Rectangle(back.X, back.Y, (int)(back.Width * f), back.Height), new Color(170, 210, 255));
                // end ticks: where the bar starts and ends
                UITheme.Fill(sb, new Rectangle(back.X - 2, back.Y - 3, 2, back.Height + 6), new Color(200, 225, 255));
                UITheme.Fill(sb, new Rectangle(back.Right, back.Y - 3, 2, back.Height + 6), new Color(200, 225, 255));
                x += back.Width + gap;
            }
            if (a.PathOfSoulLevel >= 4)
            {
                for (int k = 0; k < 3; k++)
                    UITheme.Diamond(sb, new Vector2(x + 7 + k * 18, y + 8), 12, k < a.HarvestedSouls ? new Color(110, 230, 240) : UITheme.EdgeDim, k >= a.HarvestedSouls);
                x += 3 * 18 + gap - 4;
            }
            if (a.PathOfTimeLevel >= 4 && a.TimeMarkCycle >= 0)
            {
                double left = MarkWindow - (PathDaily.Now(a) - a.TimeMarkCycle);
                if (left >= 0 && left <= MarkWindow)
                {
                    Label(Loc.T("path_hud.mark_s", ("ceiling", Math.Ceiling(left / 10))), new Color(120, 210, 200));
                }
            }
            if (a.PathOfVoidLevel >= 2 && VoidCount(a) > 0)
            {
                Label(Loc.T("path_hud.void", ("void_count", VoidCount(a))), new Color(150, 90, 220));
            }
            if (a.PathOfIllusionsLevel >= 2 && IllusionCount(a) > 0)
            {
                Label(Loc.T("path_hud.double", ("illusion_count", IllusionCount(a))), new Color(220, 130, 230));
            }

            // active potions
            if (a.PotionEffects != null && a.PotionEffects.Count > 0)
            {
                var mouse = Game1.ToVirtual(Game1.currentMouseState);
                string hover = null;
                foreach (var k in a.PotionEffects)
                {
                    if (x + 16 > RightLimit)
                    {
                        break;
                    }
                    var c = Potion.Tint(k);
                    UITheme.Diamond(sb, new Vector2(x + 7, y + 8), 14, c);
                    UITheme.Diamond(sb, new Vector2(x + 7, y + 8), 14, Color.White * 0.6f, true);
                    if (new Rectangle(x - 2, y - 4, 18, 24).Contains(mouse))
                    {
                        hover = Game1.Capitalize(Loc.Show(k)) + ": " + Potion.EffectText(k) + ".";
                    }
                    x += 18;
                }
                x += gap - 4;
                if (hover != null)
                {
                    _hover = hover; _hoverY = y + 22;   // drawn by DrawLate, over the Open Menu button
                }
            }
        }
    }
}
