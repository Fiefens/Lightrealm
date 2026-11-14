using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    /// <summary>
    /// The companion orb burns like hair does: its flame (the upper rows of gui/companion.png, which is 16x16 art
    /// drawn at 4x) sways and flickers through a few frames, while the face underneath stays still.
    /// Frames are built once from the texture at load, and stepped on the same clock as hair flames.
    /// </summary>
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
                            if (tip && gy < 6 && (hash & 7) == 0) c = Color.Transparent;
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

        /// <summary>The frame to draw now; falls back to <paramref name="still"/> if frames weren't built.</summary>
        public static Texture2D Frame(Texture2D still, long tick, int seed = 0)
        {
            if (_frames == null) return still;
            long t = tick / CharacterSheets.HairTicksPerFrame + seed * 2L;
            return _frames[(int)(((t % Frames) + Frames) % Frames)];
        }
    }
}
