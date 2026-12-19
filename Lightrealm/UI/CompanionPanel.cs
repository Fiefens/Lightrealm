using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class CompanionPanel
    {
        public const int W = 900;

        // the panel's box for this text, its top at
        public static Rectangle Box(string text, int top) => new Rectangle(1280 - W / 2, top, W, 70 + Wrap(text).Count * 26);

        public static Rectangle GotIt(Rectangle box) => new Rectangle(box.Right - 170, box.Bottom - 46, 150, 36);

        public static List<string> Wrap(string text) => UITheme.Wrap(Game1.BabyShibafont, text ?? "", W - 150);

        // One popup
        public static void Draw(SpriteBatch sb, Rectangle box, string text, Texture2D flame, Color flameColor, float fade, bool showGotIt, float timer, float flash = 0, int waiting = 0)
        {
            Color edge = Color.Lerp(flameColor * (0.6f * fade + 0.4f), Color.White, Math.Clamp(flash, 0, 1) * 0.7f);
            UITheme.Panel(sb, box, null, false, edge, new Color(12, 10, 20, 235) * fade);
            if (flame != null)
            {
                sb.Draw(flame, new Rectangle(box.X + 18, box.Y + 14, 72, 72), flameColor * fade);
            }
            float y = box.Y + 18;
            foreach (var line in Wrap(text)) { sb.DrawString(Game1.BabyShibafont, Loc.Show(line), new Vector2(box.X + 110, y), UITheme.Text * fade); y += 26; }
            if (showGotIt)
            {
                ScreenKit.Button(sb, GotIt(box), waiting > 0 ? Loc.T("companion.next", ("n", waiting)) : Loc.T("companion.got_it"));
            }
            if (timer >= 0)
            {
                UITheme.Fill(sb, new Rectangle(box.X + 2, box.Bottom - 4, (int)((box.Width - 4) * Math.Clamp(timer, 0, 1)), 2), flameColor * 0.7f * fade);
            }
        }

        public static void DrawPulse(SpriteBatch sb, Rectangle r, Color flame, float t)
        {
            if (r.IsEmpty)
            {
                return;
            }
            float k = 0.5f + 0.5f * (float)Math.Sin(t * 5);
            var rr = r; rr.Inflate(6 + (int)(5 * k), 6 + (int)(5 * k));
            Color c = Color.Lerp(flame, Color.White, 0.55f) * (0.6f + 0.4f * k);   // (the flame's own colour can be too dark to see)
            UITheme.Fill(sb, new Rectangle(rr.X, rr.Y, rr.Width, 3), c);
            UITheme.Fill(sb, new Rectangle(rr.X, rr.Bottom - 3, rr.Width, 3), c);
            UITheme.Fill(sb, new Rectangle(rr.X, rr.Y, 3, rr.Height), c);
            UITheme.Fill(sb, new Rectangle(rr.Right - 3, rr.Y, 3, rr.Height), c);
        }
    }

    public static class CompanionFlame
    {
        const int Frames = 6;
        const int ArtPx = 4;          // texture pixels per art pixel
        const int FaceRow = 10;       // art rows from here down are the face and body: not animated
        static Texture2D[] _frames;

        public static void Build(GraphicsDevice gd, Texture2D src)
        {
            int w = src.Width, h = src.Height;
            var data = new Color[w * h];
            src.GetData(data);
            int gw = w / ArtPx, gh = h / ArtPx;
            Color Art(int gx, int gy) => gx < 0 || gy < 0 || gx >= gw || gy >= gh ? Color.Transparent : data[(gy * ArtPx) * w + gx * ArtPx];

            _frames = new Texture2D[Frames];
            for (int f = 0; f < Frames; f++)
            {
                var outp = new Color[w * h];
                double phase = f * Math.PI * 2 / Frames;
                for (int gy = 0; gy < gh; gy++)
                {
                    // higher rows sway further; the tips also stretch up and shrink back
                    float height = gy >= FaceRow ? 0f : (FaceRow - gy) / (float)FaceRow;
                    int dx = (int)Math.Round(Math.Sin(phase + gy * 0.55) * 1.2 * height);
                    int lift = gy < FaceRow ? (int)Math.Round((Math.Sin(phase * 2 + 1.3) * 0.5 + 0.5) * height * 1.4) : 0;
                    for (int gx = 0; gx < gw; gx++)
                    {
                        Color c = Art(gx - dx, gy + lift);
                        if (gy < FaceRow && c.A > 0)
                        {
                            // flicker: some outer tips go out for a frame
                            int hash = (gx * 73856093) ^ (gy * 19349663) ^ (f * 83492791);
                            bool tip = Art(gx - dx, gy + lift - 1).A == 0;
                            if (tip && gy < 6 && (hash & 7) == 0)
                            {
                                c = Color.Transparent;
                            }
                        }
                        for (int py = 0; py < ArtPx; py++)
                            for (int px = 0; px < ArtPx; px++)
                                outp[(gy * ArtPx + py) * w + gx * ArtPx + px] = c;
                    }
                }
                var t = new Texture2D(gd, w, h);
                t.SetData(outp);
                _frames[f] = t;
            }
        }

        // the frame to draw now; falls back to
        public static Texture2D Frame(Texture2D still, long tick, int seed = 0)
        {
            if (_frames == null)
            {
                return still;
            }
            long t = tick / CharacterSheets.HairTicksPerFrame + seed * 2L;
            return _frames[(int)(((t % Frames) + Frames) % Frames)];
        }
    }
}
