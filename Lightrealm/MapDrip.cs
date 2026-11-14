using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Lightrealm
{
    /// <summary>
    /// World-map edge drip: tiles at the rim of the world (bordering void or the map edge) shed tiny diamonds of
    /// their biome colour that fall and fade into the void. Drawn before the tiles, so the drips appear to come
    /// from underneath the map, which makes the island read as a floating platform.
    /// Stateless: every particle's position is a function of time and a hash, so nothing is stored per frame.
    /// </summary>
    public static class MapDrip
    {
        static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        static readonly Dictionary<string, Color> BiomeColors = new Dictionary<string, Color>();

        /// <summary>Particles each rim tile keeps falling at once.</summary>
        public const int PerTile = 6;

        /// <summary>Seconds since startup (the drip clock).</summary>
        public static double Now => Clock.Elapsed.TotalSeconds;

        /// <summary>
        /// True when the tile is drawn land or sea that touches void: a void neighbour, or the edge of the map.
        /// </summary>
        public static bool IsRim(World w, int x, int z)
        {
            if (w.WorldMap[x + z * w.Width].Biome == "void") return false;
            int shift = (z % 2 == 1) ? 0 : -1; // odd rows are drawn shifted right
            return IsVoid(w, x - 1, z) || IsVoid(w, x + 1, z) ||
                   IsVoid(w, x + shift, z - 1) || IsVoid(w, x + shift + 1, z - 1) ||
                   IsVoid(w, x + shift, z + 1) || IsVoid(w, x + shift + 1, z + 1);
        }

        static bool IsVoid(World w, int x, int z)
        {
            if (x < 0 || z < 0 || x >= w.Width || z >= w.Length) return true;
            return w.WorldMap[x + z * w.Width].Biome == "void";
        }

        /// <summary>The average colour of a biome's tile art (cached).</summary>
        public static Color BiomeColor(string biome, Texture2D tiles, Dictionary<string, Rectangle> rects)
        {
            if (BiomeColors.TryGetValue(biome, out Color c)) return c;
            c = new Color(180, 180, 180);
            if (tiles != null && rects.TryGetValue(biome, out Rectangle r) && r.Width > 0 && r.Height > 0)
            {
                var data = new Color[r.Width * r.Height];
                tiles.GetData(0, r, data, 0, data.Length);
                long R = 0, G = 0, B = 0, n = 0;
                foreach (var p in data)
                {
                    if (p.A < 128) continue;
                    // Undo premultiplied alpha.
                    R += p.R * 255 / p.A; G += p.G * 255 / p.A; B += p.B * 255 / p.A; n++;
                }
                if (n > 0)
                {
                    // Lift dark tile art so the drips read against the black void.
                    float rr = R / (float)n, gg = G / (float)n, bb = B / (float)n;
                    float peak = Math.Max(rr, Math.Max(gg, bb));
                    float lift = peak > 1f ? Math.Max(1f, 210f / peak) : 1f;
                    c = new Color((int)Math.Min(255, rr * lift), (int)Math.Min(255, gg * lift), (int)Math.Min(255, bb * lift));
                }
            }
            BiomeColors[biome] = c;
            return c;
        }

        static float Hash(int index, int k, int salt)
        {
            unchecked
            {
                uint h = (uint)index * 73856093u ^ (uint)k * 19349663u ^ (uint)salt * 83492791u;
                h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>
        /// Draws the falling particles for one rim tile. tileRect is where the tile is drawn; scale is the map's
        /// tile scale (1 on the full world map); lean (-1 left rim .. 1 right rim) tilts the fall outward.
        /// </summary>
        public static void DrawTile(SpriteBatch sb, Texture2D diamond, Rectangle tileRect, int index, Color color, float scale, float lean = 0f, float tint = 1f)
        {
            double now = Now;
            float s = (float)Math.Sqrt(Math.Max(scale, 0.25f));
            for (int k = 0; k < PerTile; k++)
            {
                float life = 4.4f + 4.0f * Hash(index, k, 1);               // seconds per fall
                double cyc = now / life + Hash(index, k, 2);                // staggered start
                int cycle = (int)Math.Floor(cyc);
                float t = (float)(cyc - cycle);                              // 0..1 through this fall

                // Each fall starts from a fresh spot under the tile.
                float ox = 0.15f + 0.7f * Hash(index, k * 31 + cycle, 3);
                float oy = 0.45f + 0.4f * Hash(index, k * 31 + cycle, 4);
                float fall = (80f + 160f * Hash(index, k * 31 + cycle, 5)) * s;
                // Drips near the left or right rim lean slightly outward; a little random sway on top.
                float drift = (lean * 45f + (Hash(index, k * 31 + cycle, 6) - 0.5f) * 8f) * s;

                float x = tileRect.X + tileRect.Width * ox + drift * t;
                float y = tileRect.Y + tileRect.Height * oy + fall * t * t * 0.6f + fall * t * 0.4f; // gentle acceleration

                float alpha = (t < 0.1f ? t / 0.1f : 1f) * (1f - t * t);
                float size = Math.Max(3f, (float)((5f + 4f * Hash(index, k, 7)) * s * (1f - 0.5f * t)));

                // A solid square turned 45 degrees: a tiny filled diamond that stays crisp at a few pixels.
                Texture2D tex = UITheme.Pixel ?? diamond;
                sb.Draw(tex, new Vector2(x, y), null, color * tint * alpha, MathHelper.PiOver4,
                    new Vector2(tex.Width / 2f, tex.Height / 2f), new Vector2(size * 0.75f / tex.Width, size * 0.75f / tex.Height), SpriteEffects.None, 0f);
            }
        }
    }
}
