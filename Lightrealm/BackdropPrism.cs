using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Lightrealm
{
    /// <summary>
    /// Menu flow: the glass-prism backdrop that replaces the old static title-screen image. Very tall triangular
    /// pyramids of dark glass slide sideways across a black sky at several depths (far ones smaller, fainter and
    /// slower), each held at its own fixed angle. Fog bands between the depth layers hide
    /// their bases. Runs on the same real-time clock as <see cref="DrawMenu"/>.
    /// </summary>
    public static partial class Backdrop
    {
        const int PrismCount = 18;
        const int PrismLayers = 3;
        const float PrismMargin = 900f;

        static Texture2D _faceTex;   // 64x1 horizontal brightness ramp (opaque), stretched across one face row
        static Texture2D _rampTex;   // 1x128 vertical ramp, premultiplied (rgb = a), 0 at top -> 1 at bottom

        struct Prism
        {
            public float Depth, Height, HalfW, BaseY, Speed, Start, Phase, GlintRate, GlintPhase;
            public int Layer;
        }

        static Prism[] _prisms;

        static void EnsurePrismAssets(GraphicsDevice gd)
        {
            if (_faceTex == null || _faceTex.IsDisposed)
            {
                _faceTex = new Texture2D(gd, 64, 1);
                var d = new Color[64];
                for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f;
                    float g = 0.25f + 0.75f * u * u * u;  // brightest at the ridge (right side)
                    byte b = (byte)(g * 255);
                    d[x] = new Color(b, b, b, (byte)255);
                }
                _faceTex.SetData(d);
            }
            if (_rampTex == null || _rampTex.IsDisposed)
            {
                _rampTex = new Texture2D(gd, 1, 128);
                var d = new Color[128];
                for (int y = 0; y < 128; y++)
                {
                    float u = y / 127f;
                    float a = u * u * (3 - 2 * u);
                    byte b = (byte)(a * 255);
                    d[y] = new Color(b, b, b, b);
                }
                _rampTex.SetData(d);
            }
            if (_prisms == null)
            {
                var list = new List<Prism>();
                for (int i = 0; i < PrismCount; i++)
                {
                    int layer = i % PrismLayers;
                    float depth = (layer + 0.15f + Hash(i, 1301) * 0.7f) / PrismLayers;   // 0 = far, 1 = near
                    float scale = MathHelper.Lerp(0.42f, 1.2f, depth);
                    float height = (950 + Hash(i, 1302) * 550) * scale;
                    list.Add(new Prism
                    {
                        Layer = layer,
                        Depth = depth,
                        Height = height,
                        HalfW = height * (0.2f + Hash(i, 1303) * 0.13f),
                        BaseY = MathHelper.Lerp(1020, 1560, depth) + Hash(i, 1304) * 60,
                        Speed = MathHelper.Lerp(9, 42, depth) * (0.85f + Hash(i, 1305) * 0.3f),
                        Start = Hash(i, 1306),
                        Phase = Hash(i, 1309) * MathHelper.TwoPi,
                        GlintRate = 0.05f + Hash(i, 1310) * 0.06f,
                        GlintPhase = Hash(i, 1311),
                    });
                }
                list.Sort((a, b) => a.Depth.CompareTo(b.Depth));   // far first
                _prisms = list.ToArray();
            }
        }

        /// <summary>Full-screen prism backdrop. Draw it first; it paints over everything beneath.
        /// <paramref name="dim"/> darkens it for screens with text to read (0 = full brightness for the title and
        /// simple choices, ~0.35 for menus, ~0.6 for dense screens like trading).</summary>
        public static void DrawPrisms(SpriteBatch sb, float dim = 0f)
        {
            EnsurePrismAssets(sb.GraphicsDevice);
            float t = (float)_menuClock.Elapsed.TotalSeconds;

            UITheme.Fill(sb, new Rectangle(0, 0, W, H), new Color(3, 3, 6));
            DrawPrismSky(sb, t);

            // Prisms are sorted by depth and layers don't overlap in depth, so each layer is a contiguous run.
            int k = 0;
            for (int layer = 0; layer < PrismLayers; layer++)
            {
                float layerBase = MathHelper.Lerp(1020, 1560, (layer + 0.5f) / PrismLayers);
                for (; k < _prisms.Length && _prisms[k].Layer == layer; k++)
                    DrawPrism(sb, _prisms[k], k, t);

                // Fog that swallows this layer's bases (and dims it behind the next layer).
                float fogTop = layerBase - 520 + layer * 60;
                Ramp(sb, fogTop, layerBase - 120, Color.Black * 0.92f);
                UITheme.Fill(sb, new Rectangle(0, (int)(layerBase - 120), W, H), new Color(3, 3, 6) * 0.92f);
                // Faint violet mist glowing along the fog line.
                Mist(sb, fogTop + 120, layerBase - 260, 0.05f + layer * 0.015f);
            }

            // Final ground fog over the bottom of the screen.
            Ramp(sb, 860, H, Color.Black);
            if (dim > 0) UITheme.Fill(sb, new Rectangle(0, 0, W, H), Color.Black * MathHelper.Clamp(dim, 0f, 0.9f));
        }

        static void DrawPrismSky(SpriteBatch sb, float t)
        {
            // Long, thin horizontal streaks: a distant, scratchy cloud layer.
            for (int i = 0; i < 140; i++)
            {
                int cluster = i % 7;
                float cy = 160 + Hash(cluster, 1401) * 900;
                float y = cy + (Hash(i, 1402) - 0.5f) * 140;
                float len = 60 + Hash(i, 1403) * 520;
                float speed = 2 + Hash(cluster, 1404) * 5;
                float span = W + len + 200;
                float x = (Hash(i, 1405) * span + t * speed) % span - len - 100;
                float flicker = 0.75f + 0.25f * (float)Math.Sin(t * (0.3f + Hash(i, 1406)) + i);
                float a = (0.03f + Hash(i, 1407) * 0.1f) * flicker;
                sb.Draw(UITheme.Pixel, new Vector2(x, y), null, new Color(220, 220, 235) * a, 0f, Vector2.Zero,
                        new Vector2(len, Hash(i, 1408) < 0.8f ? 1f : 2f), SpriteEffects.None, 0f);
            }
        }

        static void DrawPrism(SpriteBatch sb, Prism p, int id, float t)
        {
            float span = W + PrismMargin * 2;
            float cx = (p.Start * span + t * p.Speed) % span - PrismMargin;
            float apexY = p.BaseY - p.Height;
            float bl = cx - p.HalfW, br = cx + p.HalfW;

            // Each prism sits at a fixed angle (no rotation); Phase picks where its front ridge falls.
            float turn = (float)Math.Sin(p.Phase);
            float rx = cx + turn * p.HalfW * 0.85f;

            float vis = MathHelper.Lerp(0.35f, 1f, p.Depth);
            float glintU = ((t * p.GlintRate + p.GlintPhase) % 1f) * 1.6f - 0.3f;
            Color tint = Color.Lerp(new Color(200, 196, 235), new Color(236, 234, 248), p.Depth);

            // The wider (more front-facing) face is lit more.
            float leftW = (rx - bl) / (2 * p.HalfW);
            float leftLight = 0.06f + 0.14f * leftW;
            float rightLight = 0.03f + 0.05f * (1 - leftW);

            int step = p.Depth > 0.66f ? 3 : 4;
            float y0 = Math.Max(apexY, -10), y1 = Math.Min(p.BaseY, H);
            for (float y = y0; y < y1; y += step)
            {
                float u = (y + step * 0.5f - apexY) / p.Height;
                if (u < 0) continue;
                float ax = cx;
                float lx = MathHelper.Lerp(ax, bl, u);
                float mx = MathHelper.Lerp(ax, rx, u);
                float hx = MathHelper.Lerp(ax, br, u);

                float glint = (float)Math.Exp(-Math.Pow((u - glintU) / 0.035f, 2)) * 0.35f;
                float occl = 0.6f * vis;   // dark glass: partly hides the sky behind it

                if (mx - lx > 0.5f)
                    FaceRow(sb, lx, y, mx - lx, step, tint, (leftLight + glint) * vis, occl, false);
                if (hx - mx > 0.5f)
                    FaceRow(sb, mx, y, hx - mx, step, tint, (rightLight + glint * 0.6f) * vis, occl, true);
            }

            // Edges: bright glass seams, fading toward the hidden base.
            var apex = new Vector2(cx, apexY);
            float edgeA = MathHelper.Lerp(0.4f, 1f, p.Depth);
            float thick = MathHelper.Lerp(1f, 2f, p.Depth);
            Seam(sb, apex, new Vector2(bl, p.BaseY), tint * (edgeA * 0.8f), thick);
            Seam(sb, apex, new Vector2(br, p.BaseY), tint * (edgeA * 0.55f), thick);
            // Ridge, with a faint prismatic split either side.
            Seam(sb, apex + new Vector2(-1.5f, 0), new Vector2(rx - 2.5f, p.BaseY), new Color(110, 210, 255) * (edgeA * 0.3f), thick);
            Seam(sb, apex + new Vector2(1.5f, 0), new Vector2(rx + 2.5f, p.BaseY), new Color(255, 130, 215) * (edgeA * 0.3f), thick);
            Seam(sb, apex, new Vector2(rx, p.BaseY), tint * edgeA, thick);

            // A small star of light at the apex.
            float tw = 0.6f + 0.4f * (float)Math.Sin(t * 0.8f + id * 1.7f);
            UITheme.Diamond(sb, apex, 10 * thick, tint * (0.25f * tw * edgeA));
        }

        static void FaceRow(SpriteBatch sb, float x, float y, float w, float h, Color tint, float light, float occlusion, bool flip)
        {
            // Premultiplied: rgb is emitted light, alpha is how much of the background it hides.
            light = MathHelper.Clamp(light, 0, 1);
            var c = new Color(tint.R / 255f * light, tint.G / 255f * light, tint.B / 255f * light, occlusion);
            sb.Draw(_faceTex, new Vector2(x, y), null, c, 0f, Vector2.Zero, new Vector2(w / 64f, h),
                    flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }

        static void Seam(SpriteBatch sb, Vector2 a, Vector2 b, Color c, float thick)
        {
            const int segs = 14;
            for (int s = 0; s < segs; s++)
            {
                float u0 = s / (float)segs, u1 = (s + 1) / (float)segs;
                float fade = 1f - (float)Math.Pow(u0, 1.6f) * 0.85f;
                UITheme.Line(sb, Vector2.Lerp(a, b, u0), Vector2.Lerp(a, b, u1), c * fade, thick);
            }
        }

        /// <summary>Vertical ramp from transparent at <paramref name="top"/> to <paramref name="c"/> at <paramref name="bottom"/>.</summary>
        static void Ramp(SpriteBatch sb, float top, float bottom, Color c)
        {
            if (bottom <= top) return;
            sb.Draw(_rampTex, new Vector2(0, top), null, c, 0f, Vector2.Zero, new Vector2(W, (bottom - top) / 128f), SpriteEffects.None, 0f);
        }

        /// <summary>Additive soft violet band centred between <paramref name="top"/> and <paramref name="bottom"/>.</summary>
        static void Mist(SpriteBatch sb, float top, float bottom, float strength)
        {
            float mid = (top + bottom) * 0.5f;
            Color v = UITheme.Accent;
            var glow = new Color(v.R / 255f * strength, v.G / 255f * strength, v.B / 255f * strength, 0f);
            sb.Draw(_rampTex, new Vector2(0, top), null, glow, 0f, Vector2.Zero, new Vector2(W, (mid - top) / 128f), SpriteEffects.None, 0f);
            sb.Draw(_rampTex, new Vector2(0, mid), null, glow, 0f, Vector2.Zero, new Vector2(W, (bottom - mid) / 128f), SpriteEffects.FlipVertically, 0f);
        }
    }
}
