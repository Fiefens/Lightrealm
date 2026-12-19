using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using static Lightrealm.CreatureArt;

namespace Lightrealm
{
    public static class ConstructArt
    {
        const float Light = 0.95f, Dark = 0.55f;

        internal static void Build(List<PartInfo> infos, float S, string rn)
        {
            int N(string kind) => infos.Count(i => i.Kind == kind);
            float V(int salt, float lo, float hi) => lo + (hi - lo) * Hash(rn, salt);
            float cx = CW * 0.5f;

            int legs = Math.Min(8, N("leg")), arms = Math.Min(6, N("arm")), wings = Math.Min(6, N("wing")), fins = Math.Min(6, N("fin"));
            int tents = Math.Min(8, N("tentacle")), tails = Math.Min(2, N("tail"));
            bool head = N("head") > 0, body = N("body") + N("torso") + N("core") > 0;
            int sats = N("shard") + N("sphere");

            float R = (6.5f + 0.4f * Math.Min(6, legs + arms)) * S * V(31, 0.9f, 1.15f);   // core radius
            float legReach = legs > 0 ? 15 * S * V(32, 0.85f, 1.2f) : 0;
            float hang = tents > 0 ? 13 * S : tails > 0 ? 8 * S : 0;
            float cy = Ground - Math.Max(legs > 0 ? legReach : 0, R + hang + 4 * S) - (legs > 0 ? 0 : 3 * S);
            var core = new Vector2(cx, cy);
            _core = core; _head = core; _emit = core;

            // behind the core: wings and fins
            if (wings > 0)
            {
                Fan(wings, (side, i, n) =>
                {
                    if (side == 0)
                    {
                        Blade(core + new Vector2(0, -R * 0.4f), new Vector2(0, -1), 18 * S * V(33, .85f, 1.2f), 3.4f * S);
                        return;
                    }
                    float ang = (20 + 22 * i) * MathF.PI / 180, len = (17 - 2 * i) * S * V(33, .85f, 1.2f);
                    var dir = new Vector2(side * MathF.Cos(ang), -MathF.Sin(ang));
                    Blade(core + dir * (R + 2 * S), dir, len, 3.2f * S);
                });
            }
            if (fins > 0)
            {
                Fan(fins, (side, i, n) =>
                {
                    if (side == 0)
                    {
                        Blade(core + new Vector2(0, -R - 1.5f * S), new Vector2(0, -1), 6 * S, 2.6f * S);
                        return;
                    }
                    var at = core + new Vector2(side * (R + 2 * S), -R * 0.3f + i * 4 * S);
                    Blade(at, new Vector2(side, 0.25f), 6 * S, 2.4f * S);
                });
            }

            // below: tentacles, tail, legs
            if (tents > 0)
            {
                Fan(tents, (side, i, n) =>
                {
                    float x = side == 0 ? 0 : side * (R * 0.35f + i * 3.2f * S);
                    var p = core + new Vector2(x, R * 0.75f);
                    float r = 2.2f * S;
                    for (int k = 0; k < 4; k++)
                    {
                        p += new Vector2(MathF.Sin(k * 1.3f + i) * 0.8f * S * (side == 0 ? 1 : side), r * 2 + 0.8f * S);
                        Orb(p, r); r *= 0.78f;
                    }
                });
            }
            if (tails > 0 && legs > 0 || tails > 0 && tents == 0)
            {
                for (int t = 0; t < tails; t++)
                {
                    float x = tails == 1 ? 0 : (t == 0 ? -1 : 1) * 2.4f * S;
                    for (int k = 0; k < 3; k++) Shard(core + new Vector2(x, R + 3 * S + k * 5 * S), new Vector2(0, 1), 4.2f * S * (1 - k * 0.2f), 2.6f * S * (1 - k * 0.2f));
                }
            }
            if (legs > 0)
            {
                Fan(legs, (side, i, n) =>
                {
                    var foot = new Vector2(cx + (side == 0 ? 0 : side * (R * 0.6f + 4 * S + i * 5.5f * S)), Ground);
                    var top = core + new Vector2(side * R * 0.45f, R * 0.55f);
                    var d = foot - top; float len = d.Length(); var dir = d / Math.Max(0.01f, len);
                    float gap = 1.6f * S, seg = (len - gap) / 2;
                    Shard(top + dir * (seg * 0.5f), dir, seg, 3.6f * S);
                    Shard(top + dir * (seg * 1.5f + gap), dir, seg, 3.0f * S);   // its point is the foot
                });
            }

            // the core
            if (body || sats == 0)
            {
                Gem(core, R, 8, 0.7f);
                float g = R * 0.55f;
                Fill((x, y) => (x - core.X) * (x - core.X) + (y - core.Y) * (y - core.Y) <= g * g, core.X - g, core.Y - g, core.X + g, core.Y + g,
                     (x, y) => 0.7f + 0.3f * Math.Clamp(1 - MathF.Sqrt((x - core.X) * (x - core.X) + (y - core.Y) * (y - core.Y)) / g, 0, 1) * 1.4f);
            }
            if (sats > 0)
            {
                Halo(core, R, N("shard"), N("sphere"), S, rn);
            }

            // the head, floating above
            if (head)
            {
                float hr = 4.4f * S * V(34, .85f, 1.15f);
                var hc = core + new Vector2(0, -R - hr - 2.2f * S);
                Gem(hc, hr, 6, 0.85f);
                // visor: a bright slit across its face
                Fill((x, y) => Math.Abs(y - hc.Y) <= Math.Max(0.6f, 0.7f * S) && Math.Abs(x - hc.X) <= hr * 0.65f, hc.X - hr, hc.Y - hr, hc.X + hr, hc.Y + hr, (x, y) => 1f);
                _head = hc; _emit = hc;
            }

            // in front: arms (their orbs are where powers come from)
            if (arms > 0)
            {
                bool first = true;
                Fan(arms, (side, i, n) =>
                {
                    Vector2 dir;
                    if (side == 0)
                    {
                        dir = new Vector2(0, 1); // a lone arm: a manipulator under the core
                    }
                    else
                    {
                        float ang = (35 + 25 * i) * MathF.PI / 180;
                        dir = new Vector2(side * MathF.Cos(ang), -MathF.Sin(ang) * 0.6f + 0.15f);
                        dir.Normalize();
                    }
                    var p0 = core + dir * (R + 1.5f * S);
                    float seg = 5 * S;
                    Shard(p0 + dir * seg * 0.5f, dir, seg, 2.8f * S);
                    Shard(p0 + dir * (seg * 1.5f + 1.4f * S), dir, seg, 2.4f * S);
                    var tip = p0 + dir * (seg * 2 + 3.2f * S);
                    Orb(tip, 1.8f * S);
                    if (first && side != 0)
                    {
                        _emit = tip;
                        first = false;
                    }
                });
            }
        }

        static void Fan(int n, Action<int, int, int> draw)
        {
            if (n % 2 == 1)
            {
                draw(0, 0, n);
            }
            for (int i = 0; i < n / 2; i++) { draw(-1, i, n); draw(1, i, n); }
        }

        // shapes
        static void Shard(Vector2 c, Vector2 dir, float len, float width)
        {
            dir.Normalize(); var perp = new Vector2(-dir.Y, dir.X);
            var a = c - dir * len / 2; var b = c + dir * len / 2; var l = c + perp * width / 2; var r = c - perp * width / 2;
            float hw = Math.Max(0.7f, width / 2), hl = Math.Max(1f, len / 2);
            Fill((x, y) =>
            {
                var q = new Vector2(x, y) - c;
                return Math.Abs(Vector2.Dot(q, dir)) / hl + Math.Abs(Vector2.Dot(q, perp)) / hw <= 1;
            }, Math.Min(Math.Min(a.X, b.X), Math.Min(l.X, r.X)), Math.Min(Math.Min(a.Y, b.Y), Math.Min(l.Y, r.Y)),
               Math.Max(Math.Max(a.X, b.X), Math.Max(l.X, r.X)), Math.Max(Math.Max(a.Y, b.Y), Math.Max(l.Y, r.Y)),
               (x, y) =>
               {
                   var q = new Vector2(x, y) - c;
                   float along = Vector2.Dot(q, dir) / hl;   // -1..1: a highlight near the far end, like the drawn shards
                   bool lit = Vector2.Dot(q, perp) > 0 ^ perp.X < 0;
                   return (lit ? Light : Dark) * (0.85f + 0.15f * (1 - Math.Abs(along)));
               });
        }

        // A long thin blade (wing, fin) from its root along dir
        static void Blade(Vector2 root, Vector2 dir, float len, float width)
        {
            dir.Normalize();
            Shard(root + dir * len / 2, dir, len, width);
        }

        // an orb with a sparkle (the drawn photonexus spheres)
        static void Orb(Vector2 c, float r)
        {
            r = Math.Max(r, 1.2f);
            Fill((x, y) => (x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y) <= r * r, c.X - r, c.Y - r, c.X + r, c.Y + r,
                 (x, y) => 0.55f + 0.35f * Math.Clamp(1 - ((x - c.X + r * .3f) * (x - c.X + r * .3f) + (y - c.Y + r * .3f) * (y - c.Y + r * .3f)) / (r * r), 0, 1));
            Dot(c.X, c.Y, 1f);
            if (r >= 2)
            {
                Dot(c.X - 1, c.Y, 1f);
                Dot(c.X + 1, c.Y, 1f);
                Dot(c.X, c.Y - 1, 1f);
                Dot(c.X, c.Y + 1, 1f);
            }
        }

        static void Gem(Vector2 c, float r, int sides, float baseG)
        {
            float a0 = -MathF.PI / 2, step = MathF.PI * 2 / sides, apothem = r * MathF.Cos(step / 2);
            Fill((x, y) =>
            {
                float ang = MathF.Atan2(y - c.Y, x - c.X) - a0;
                float m = ((ang % step) + step) % step - step / 2;
                float d = MathF.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y));
                return d * MathF.Cos(m) <= apothem;
            }, c.X - r, c.Y - r, c.X + r, c.Y + r,
               (x, y) =>
               {
                   // the facet this pixel is on
                   float ang = MathF.Atan2(y - c.Y, x - c.X);
                   int facet = (int)Math.Floor(((ang - a0) % (MathF.PI * 2) + MathF.PI * 2) % (MathF.PI * 2) / step);
                   float facing = MathF.Cos(a0 + (facet + .5f) * step + MathF.PI * 0.75f);   // towards the top-left light
                   float inner = MathF.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) < r * 0.45f ? 0.12f : 0;
                   return baseG * (0.78f + 0.22f * facing) + inner;
               });
        }

        static void Halo(Vector2 c, float r, int shards, int spheres, float S, string rn)
        {
            int n = shards + spheres;
            float rx = r + 7 * S, ry = r + 5 * S;
            for (int i = 0; i < n; i++)
            {
                // evenly round the core, starting at the top, so it is mirror symmetric
                float a = -MathF.PI / 2 + i * MathF.PI * 2 / n;
                var at = c + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
                if (i < shards)
                {
                    Shard(at, new Vector2(MathF.Cos(a), MathF.Sin(a)), 5.5f * S, 2.6f * S);
                }
                else
                {
                    Orb(at, 2.2f * S);
                }
            }
        }
    }
}
