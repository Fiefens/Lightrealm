using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class CreatureArt
    {
        // public
        // Draws a creature on the ground line of
        public static bool TryDraw(SpriteBatch sb, Architect original, Architect look, Rectangle body, bool inverted, Color tint, bool field)
        {
            if (look?.Race == null || look.BodyParts == null)
            {
                return false;
            }
            var parts = look.BodyParts.Where(p => p?.Type != null && p.Integrity > 0).Select(p => p.Type).ToList();
            if (parts.Count == 0)
            {
                return false;
            }
            float px = body.Width / 15f;
            int k = Math.Clamp((int)Math.Round(px), 1, 8);
            var b = Get(sb.GraphicsDevice, look.Race, parts, k);
            if (b == null)
            {
                return false;
            }

            float w = b.W * px, h = b.H * px;
            float left = body.Center.X - b.CenterX * px;
            if (inverted)
            {
                left = body.Center.X - (b.W - b.CenterX) * px;
            }
            var dest = new Rectangle((int)Math.Round(left), (int)Math.Round(body.Bottom - h), (int)Math.Round(w), (int)Math.Round(h));
            if (Game1.CellClipBottomY is int clip && clip < dest.Bottom)
            {
                int rows = (int)((clip - dest.Y) / (h / b.Tex.Height));
                if (rows <= 0)
                {
                    return true;
                }
                sb.Draw(b.Tex, new Rectangle(dest.X, dest.Y, dest.Width, (int)(rows * h / b.Tex.Height)), new Rectangle(0, 0, b.Tex.Width, rows), tint, 0f, Vector2.Zero, inverted ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
            else
            {
                sb.Draw(b.Tex, dest, null, tint, 0f, Vector2.Zero, inverted ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }

            if (field)
            {
                Vector2 S(Vector2 a) => new Vector2(dest.X + (inverted ? b.W - a.X : a.X) * px, dest.Y + a.Y * px);
                Fx.DiamondFx.NoteCreature(original, S(b.Head), S(b.Core), S(b.Emitter), S(b.Feet), dest);
            }
            return true;
        }

        public static Texture2D GetForMatrix(GraphicsDevice gd, string name, string size, bool construct, List<string> parts, int k) => Get(gd, name, size, construct, parts, k)?.Tex;

        public static Texture2D Preview(GraphicsDevice gd, Race r, int k = 1) => Get(gd, r, r.BodyPartNames.ToList(), k)?.Tex;

        public static void DumpSheet(GraphicsDevice gd, World w, string path)
        {
            var races = w.Races.Concat(w.WildRaces).Where(r => r != null && !string.IsNullOrEmpty(r.Name) && !w.HumanoidRaces.Contains(r) && r.BodyPartNames.Count > 0)
                         .GroupBy(r => r.Name).Select(g => g.First()).ToList();
            const int k = 3, cell = 240, cols = 8;
            int rows = (races.Count + cols - 1) / cols;
            var sheet = new Color[cols * cell * rows * cell];
            for (int i = 0; i < sheet.Length; i++) sheet[i] = new Color(28, 28, 36);
            for (int i = 0; i < races.Count; i++)
            {
                var b = Get(gd, races[i], races[i].BodyPartNames.ToList(), k);
                if (b == null)
                {
                    continue;
                }
                var tint = Game1.ColorConverter.TryGetValue(races[i].Color ?? "", out var tc) ? tc : Color.White;
                var data = new Color[b.Tex.Width * b.Tex.Height]; b.Tex.GetData(data);
                int ox = (i % cols) * cell + (cell - b.Tex.Width) / 2, oy = (i / cols) * cell + cell - 20 - b.Tex.Height;
                for (int y = 0; y < b.Tex.Height; y++)
                    for (int x = 0; x < b.Tex.Width; x++)
                    {
                        var c = data[y * b.Tex.Width + x];
                        if (c.A == 0)
                        {
                            continue;
                        }
                        int X = ox + x, Y = oy + y;
                        if (X < 0 || Y < 0 || X >= cols * cell || Y >= rows * cell)
                        {
                            continue;
                        }
                        sheet[Y * cols * cell + X] = new Color(c.R * tint.R / 255, c.G * tint.G / 255, c.B * tint.B / 255);
                    }
            }
            using var tex = new Texture2D(gd, cols * cell, rows * cell);
            tex.SetData(sheet);
            using (var fs = System.IO.File.Create(path)) tex.SaveAsPng(fs, tex.Width, tex.Height);
            System.IO.File.WriteAllLines(System.IO.Path.ChangeExtension(path, ".txt"), races.Select((r, i) => $"{i}: {r.Name} ({r.Size}) {string.Join(", ", r.BodyPartNames)}"));
        }

        // cache
        sealed class Built
        {
            public Texture2D Tex; public int W, H; public float CenterX;
            public Vector2 Head, Core, Emitter, Feet;   // art pixels, from the canvas' top-left
        }
        static readonly Dictionary<string, Built> _cache = new();

        static Built Get(GraphicsDevice gd, Race race, List<string> parts, int k) => Get(gd, race.Name, race.Size, Game1.GameWorld?.ConstructRaces?.Contains(race) == true || (race.Name ?? "").EndsWith(Loc.En("world.guardian")), parts, k);

        static Built Get(GraphicsDevice gd, string name, string size, bool construct, List<string> parts, int k)
        {
            string key = name + "|" + size + "|" + construct + "|" + k + "|" + string.Join(",", parts.OrderBy(p => p));
            if (_cache.TryGetValue(key, out var hit) && !hit.Tex.IsDisposed)
            {
                return hit;
            }
            if (_cache.Count > 300)
            {
                foreach (var v in _cache.Values) v.Tex.Dispose();
                _cache.Clear();
            }
            Built b;
            try { b = Build(gd, name, size, construct, parts, k); } catch { b = null; }
            if (b != null)
            {
                _cache[key] = b;
            }
            return b;
        }

        // parts
        internal struct PartInfo { public string Kind; public int Side; public string Fb; public int Index; }

        internal static PartInfo Parse(string type)
        {
            var words = (type ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            int index = 0;
            if (words.Count > 0 && int.TryParse(words[^1], out int n))
            {
                index = n;
                words.RemoveAt(words.Count - 1);
            }
            string kind = words.Count > 0 ? words[^1] : "?";
            var m = Regex.Match(kind, @"^([a-z]+)(\d+)$");   // "tentacle1"
            if (m.Success)
            {
                kind = m.Groups[1].Value;
                index = int.Parse(m.Groups[2].Value);
            }
            int side = words.Contains("left") ? -1 : words.Contains("right") ? 1 : 0;
            string fb = words.Contains("front") ? "front" : words.Contains("back") ? "back" : words.Contains("center") ? "center" : null;
            return new PartInfo { Kind = kind, Side = side, Fb = fb, Index = index };
        }

        internal static readonly Dictionary<string, float> SizeScale = new()
        {
            { "ethereal", 0.5f }, { "miniscule", 0.45f }, { "tiny", 0.5f }, { "smaller", 0.6f }, { "small", 0.75f }, { "medium", 0.9f },
            { "average", 1f }, { "large", 1.3f }, { "huge", 1.7f }, { "colossal", 2.2f },
        };

        internal static float Hash(string s, int salt)
        {
            uint h = 2166136261u ^ (uint)salt * 16777619u;
            foreach (char c in s ?? "") { h ^= c; h *= 16777619u; }
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }

        // canvas
        // grey value per pixel
        internal const int CW = 220, CH = 170, Ground = CH - 4;
        internal static float[] _g;
        internal static Vector2 _head, _core, _emit;   // anchors the builders set (art pixels)

        internal const float Outline = 0.12f;

        internal static void Fill(Func<float, float, bool> inside, float x0, float y0, float x1, float y1, Func<float, float, float> shade)
        {
            int ix0 = Math.Max(0, (int)Math.Floor(x0) - 1), iy0 = Math.Max(0, (int)Math.Floor(y0) - 1);
            int ix1 = Math.Min(CW - 1, (int)Math.Ceiling(x1) + 1), iy1 = Math.Min(CH - 1, (int)Math.Ceiling(y1) + 1);
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    float fx = x + .5f, fy = y + .5f;
                    if (!inside(fx, fy))
                    {
                        continue;
                    }
                    bool edge = !inside(fx + 1, fy) || !inside(fx - 1, fy) || !inside(fx, fy + 1) || !inside(fx, fy - 1);
                    _g[y * CW + x] = edge ? Outline : Math.Clamp(shade(fx, fy), 0.05f, 1f);
                }
        }

        internal static void Dot(float x, float y, float g)
        {
            int ix = (int)x, iy = (int)y;
            if (ix >= 0 && iy >= 0 && ix < CW && iy < CH)
            {
                _g[iy * CW + ix] = g;
            }
        }

        // lighting: brighter towards the top, a little towards the front (x grows forwards)
        internal static Func<float, float, float> Lit(float baseG, float top, float bottom) =>
            (x, y) => baseG * (1.12f - 0.32f * Math.Clamp((y - top) / Math.Max(1, bottom - top), 0, 1));

        internal static void Ellipse(float cx, float cy, float rx, float ry, float g)
        {
            rx = Math.Max(rx, 1.2f); ry = Math.Max(ry, 1.2f);
            Fill((x, y) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1, cx - rx, cy - ry, cx + rx, cy + ry, Lit(g, cy - ry, cy + ry));
        }

        static void Box(float x0, float y0, float x1, float y1, float g, float bevel = 1.5f)
        {
            if (x1 < x0)
            {
                (x0, x1) = (x1, x0);
            }
            if (y1 < y0)
            {
                (y0, y1) = (y1, y0);
            }
            Fill((x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1 && !(Math.Min(x - x0, x1 - x) + Math.Min(y - y0, y1 - y) < bevel), x0, y0, x1, y1, Lit(g, y0, y1));
        }

        static float SegDist(float px, float py, Vector2 a, Vector2 b)
        {
            var ab = b - a; float len2 = ab.LengthSquared();
            float t = len2 <= 0 ? 0 : Math.Clamp(((px - a.X) * ab.X + (py - a.Y) * ab.Y) / len2, 0, 1);
            float dx = px - (a.X + ab.X * t), dy = py - (a.Y + ab.Y * t);
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        static void Limb(Vector2 a, Vector2 b, float r0, float r1, float g)
        {
            r0 = Math.Max(r0, 0.9f); r1 = Math.Max(r1, 0.9f);
            var ab = b - a; float len2 = Math.Max(0.001f, ab.LengthSquared());
            Fill((x, y) =>
            {
                float t = Math.Clamp(((x - a.X) * ab.X + (y - a.Y) * ab.Y) / len2, 0, 1);
                float dx = x - (a.X + ab.X * t), dy = y - (a.Y + ab.Y * t);
                float r = r0 + (r1 - r0) * t;
                return dx * dx + dy * dy <= r * r;
            }, Math.Min(a.X, b.X) - r0, Math.Min(a.Y, b.Y) - r0, Math.Max(a.X, b.X) + r0, Math.Max(a.Y, b.Y) + r0, Lit(g, Math.Min(a.Y, b.Y) - r0, Math.Max(a.Y, b.Y) + r0));
        }

        static float Cross(Vector2 a, Vector2 b, float x, float y) => (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
        internal static void Tri(Vector2 a, Vector2 b, Vector2 c, float g)
        {
            Fill((x, y) =>
            {
                float d1 = Cross(a, b, x, y), d2 = Cross(b, c, x, y), d3 = Cross(c, a, x, y);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                return !(neg && pos);
            }, Math.Min(a.X, Math.Min(b.X, c.X)), Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Max(a.X, Math.Max(b.X, c.X)), Math.Max(a.Y, Math.Max(b.Y, c.Y)),
               Lit(g, Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Max(a.Y, Math.Max(b.Y, c.Y))));
        }

        // A wavy hanging/trailing chain of capsules (tails, tentacles)
        static Vector2 Chain(Vector2 start, Vector2 dir, int segs, float segLen, float r0, float r1, float wave, float phase, float g, bool boxy)
        {
            var p = start; dir = Vector2.Normalize(dir); var perp = new Vector2(-dir.Y, dir.X);
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1) / (float)segs;
                var q = start + dir * segLen * (i + 1) + perp * MathF.Sin(phase + t1 * 4.2f) * wave * t1;
                float ra = r0 + (r1 - r0) * t0, rb = r0 + (r1 - r0) * t1;
                if (boxy)
                {
                    Limb(p, q, ra, rb, g);
                    Dot((p.X + q.X) / 2, (p.Y + q.Y) / 2, Outline);
                }
                else
                {
                    Limb(p, q, ra, rb, g);
                }
                p = q;
            }
            return p;
        }

        // the builder
        static Built Build(GraphicsDevice gd, string raceName, string raceSize, bool construct, List<string> partNames, int k)
        {
            _g = new float[CW * CH];
            Array.Fill(_g, -1f);
            var infos = partNames.Select(Parse).ToList();
            float S = Math.Max(0.68f, SizeScale.TryGetValue(raceSize ?? "average", out var ss) ? ss : 1f);
            string rn = raceName ?? "";
            int Count(string kind) => infos.Count(i => i.Kind == kind);
            List<PartInfo> Of(string kind) => infos.Where(i => i.Kind == kind).ToList();

            float cx = CW * 0.5f;
            var head = new Vector2(cx, Ground - 20); var core = head; var emitter = head; var feet = new Vector2(cx, Ground);

            bool hasBody = infos.Any(i => i.Kind is "body" or "torso");
            bool orbit = !hasBody && infos.Any(i => i.Kind is "core" or "sphere" or "shard");
            bool sludge = !hasBody && infos.Any(i => i.Kind == "sludge");
            bool bell = infos.Any(i => i.Kind is "bell" or "mantle");

            _head = _core = _emit = head;
            // two systems
            if (construct || orbit)
            {
                ConstructArt.Build(infos, S, rn);
            }
            else if (sludge)
            {
                BuildSludge(Count("sludge"), S, rn);
            }
            else if (bell)
            {
                BuildBell(infos, S, rn);
            }
            else
            {
                BuildAnimal(infos, S, rn, false);
            }
            head = _head; core = _core; emitter = _emit;

            // crop to what was drawn
            int minX = CW, minY = CH, maxX = -1, maxY = -1;
            for (int y = 0; y < CH; y++)
            {
                for (int x = 0; x < CW; x++)
                {
                    if (_g[y * CW + x] >= 0)
                    {
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                    }
                }
            }
            if (maxX < 0)
            {
                return null;
            }
            maxY = Math.Max(maxY, Ground);
            int W = maxX - minX + 1, H = maxY - minY + 1;
            var data = new Color[W * k * H * k];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float g = _g[(y + minY) * CW + x + minX];
                    if (g < 0)
                    {
                        continue;
                    }
                    var c = new Color(g, g, g, 1f);
                    for (int dy = 0; dy < k; dy++) { int row = ((y * k) + dy) * W * k + x * k; for (int dx = 0; dx < k; dx++) data[row + dx] = c; }
                }
            var tex = new Texture2D(gd, W * k, H * k);
            tex.SetData(data);
            Vector2 Rel(Vector2 v) => new Vector2(v.X - minX, v.Y - minY);
            return new Built { Tex = tex, W = W, H = H, CenterX = cx - minX, Head = Rel(head), Core = Rel(core), Emitter = Rel(emitter), Feet = Rel(new Vector2(cx, Ground)) };
        }

        // animals / constructs
        static void BuildAnimal(List<PartInfo> infos, float S, string rn, bool construct)
        {
            float V(int salt, float lo, float hi) => lo + (hi - lo) * Hash(rn, salt);
            List<PartInfo> Of(string kind) => infos.Where(i => i.Kind == kind).ToList();
            bool Has(string kind) => infos.Any(i => i.Kind == kind);

            // a crowd of wings or arms
            var legs = Of("leg"); var arms = Of("arm").Take(4).ToList(); var wings = Of("wing").Take(4).ToList(); var fins = Of("fin").Take(5).ToList(); var tents = Of("tentacle").Take(8).ToList();
            int legPairs = (int)Math.Ceiling(legs.Count / 2.0);
            float bw = (14 + 3 * Math.Max(0, legPairs - 2) + (legs.Count == 0 && tents.Count == 0 ? 2 : 0)) * S * V(1, 0.85f, 1.2f);
            float bh = (construct ? 8.5f : 8f) * S * V(2, 0.85f, 1.15f);
            float legLen = legs.Count > 0 ? (construct ? 9f : 8f) * S * V(3, 0.8f, 1.25f) : 0;
            float lift = legs.Count > 0 ? legLen : tents.Count > 0 ? 9 * S : wings.Count > 0 && Has("wing") && legs.Count == 0 ? 7 * S : 0;
            float cx = CW * 0.5f, by = Ground - lift - bh / 2;
            float bx0 = cx - bw / 2, bx1 = cx + bw / 2;
            _core = new Vector2(cx, by);

            // a point along the body: frac 0 = back end, 1 = front end
            float AlongX(float frac) => bx0 + bw * frac;

            // where each paired / numbered part sits
            (float frac, int layer) Place(PartInfo p, List<PartInfo> all, float frontFrac = .82f, float backFrac = .2f)
            {
                int layer = p.Side < 0 ? -1 : p.Side > 0 ? 1 : 0;
                if (p.Fb == "front")
                {
                    return (frontFrac, layer);
                }
                if (p.Fb == "back")
                {
                    return (backFrac, layer);
                }
                if (p.Fb == "center")
                {
                    return ((frontFrac + backFrac) / 2, layer);
                }
                if (p.Index > 0)
                {
                    int n = Math.Max(1, all.Count), pairs = (int)Math.Ceiling(n / 2.0), pair = (p.Index - 1) / 2;
                    float f = pairs == 1 ? (frontFrac + backFrac) / 2 : frontFrac - (frontFrac - backFrac) * pair / (pairs - 1f);
                    return (f, p.Index % 2 == 1 ? -1 : 1);
                }
                return ((frontFrac + backFrac) / 2 + (p.Side < 0 ? -0.04f : 0), layer);
            }

            float Shade(int layer, float g) => layer < 0 ? g * 0.62f : g;

            // far side first
            void DrawLeg(PartInfo p, int layer, float frac)
            {
                float x = AlongX(frac) + (layer < 0 ? -1.2f * S : 0);
                var top = new Vector2(x, by + bh * 0.25f);
                float g = Shade(layer, construct ? 0.7f : 0.66f);
                if (construct)
                {
                    var knee = new Vector2(x + 1.5f * S, by + bh / 2 + legLen * 0.5f);
                    var foot = new Vector2(x, Ground - 1);
                    Limb(top, knee, 1.6f * S, 1.4f * S, g); Limb(knee, foot, 1.3f * S, 1.1f * S, g);
                    Ellipse(knee.X, knee.Y, 1.6f * S, 1.6f * S, g * 1.1f);
                    Box(foot.X - 2.2f * S, Ground - 1.6f * S, foot.X + 2.6f * S, Ground, g, 0.6f);
                }
                else
                {
                    var knee = new Vector2(x - 1.6f * S, by + bh / 2 + legLen * 0.45f);
                    var foot = new Vector2(x + 0.6f * S, Ground - 1);
                    Limb(top, knee, 1.8f * S, 1.2f * S, g); Limb(knee, foot, 1.2f * S, 0.9f * S, g);
                    Ellipse(foot.X + 0.8f * S, Ground - 0.8f * S, 1.7f * S, 0.9f * S, g);
                }
            }
            void DrawWing(PartInfo p, int layer, int i, int n)
            {
                var root = new Vector2(AlongX(0.55f - 0.12f * i), by - bh * 0.3f);
                float span = (construct ? 9 : 13) * S * V(4, 0.8f, 1.3f), g = Shade(layer, 0.78f);
                if (construct)
                {
                    for (int s = 0; s < 3; s++)
                    {
                        float ang = -2.3f + s * 0.32f;
                        var tip = root + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * span * (1 - s * 0.15f);
                        Limb(root, tip, 1.4f * S, 0.9f * S, g * (1 - s * 0.08f));
                    }
                }
                else
                {
                    var tip = root + new Vector2(-span * 0.55f, -span);
                    var back = root + new Vector2(-span * 0.95f, -span * 0.25f);
                    Tri(root, tip, back, g);
                    Limb(root, tip, 0.9f * S, 0.6f * S, g * 0.8f);   // the leading bone
                }
            }
            void DrawFin(PartInfo p, int layer, int i, int n)
            {
                float g = Shade(layer, 0.74f);
                if (p.Side != 0 && p.Index == 0)
                {
                    // side fin, low on the flank
                    float x = AlongX(p.Fb == "back" ? 0.3f : 0.65f);
                    var a = new Vector2(x, by + bh * 0.15f);
                    Tri(a, a + new Vector2(-5 * S, 5 * S), a + new Vector2(2 * S, 3 * S), g);
                }
                else
                {
                    // dorsal fins along the back
                    float x = AlongX(n == 1 ? 0.5f : 0.3f + 0.4f * i / Math.Max(1, n - 1));
                    var a = new Vector2(x, by - bh / 2 + 0.5f);
                    Tri(a + new Vector2(-3 * S, 0), a + new Vector2(-1 * S, -6 * S * V(5, .8f, 1.3f)), a + new Vector2(3 * S, 0), g);
                }
            }
            void DrawTentacle(PartInfo p, int layer, int i, int n)
            {
                float frac = n == 1 ? 0.5f : 0.18f + 0.64f * i / Math.Max(1, n - 1);
                var start = new Vector2(AlongX(frac), by + bh * 0.3f);
                float len = Math.Max(4, Ground - 1 - start.Y);
                Chain(start, new Vector2(-0.15f, 1), 5, len / 5, 1.5f * S, 0.7f * S, 2.2f * S, i * 1.7f, Shade(layer, 0.7f), construct);
            }
            void DrawArm(PartInfo p, int layer, int i, int n)
            {
                float g = Shade(layer, 0.74f);
                var shoulder = new Vector2(AlongX(0.85f - 0.1f * (i / 2)), by + bh * 0.05f);
                var elbow = shoulder + new Vector2(2.6f * S, 3.2f * S);
                var hand = elbow + new Vector2(3f * S, -1.2f * S);
                Limb(shoulder, elbow, 1.5f * S, 1.2f * S, g); Limb(elbow, hand, 1.2f * S, 1f * S, g);
                if (construct)
                {
                    Ellipse(elbow.X, elbow.Y, 1.4f * S, 1.4f * S, g * 1.1f);
                    Tri(hand, hand + new Vector2(2.5f * S, -1.5f * S), hand + new Vector2(2 * S, 1.5f * S), g);
                }
                else
                {
                    Ellipse(hand.X + 0.6f * S, hand.Y, 1.3f * S, 1.1f * S, g);
                }
                if (layer >= 0)
                {
                    _emit = hand + new Vector2(2 * S, 0);
                }
            }

            var tails = Of("tail");
            void DrawTail(int i)
            {
                var start = new Vector2(bx0 + 1.5f * S, by - bh * 0.1f + i * 2 * S);
                Chain(start, new Vector2(-1, -0.35f + i * 0.25f), 5, (construct ? 1.8f : 2.4f) * S * V(6, .8f, 1.2f), 1.9f * S, 0.6f * S, 2.4f * S, 0.8f + i, 0.68f, construct);
            }

            // far layer
            foreach (var (p, i) in tents.Select((p, i) => (p, i)).Where(t => t.p.Side < 0 || (t.p.Index > 0 && t.p.Index % 2 == 1))) DrawTentacle(p, -1, i, tents.Count);
            foreach (var p in legs)
            {
                var (f, l) = Place(p, legs);
                if (l < 0)
                {
                    DrawLeg(p, -1, f);
                }
            }
            foreach (var (p, i) in wings.Select((p, i) => (p, i)))
            {
                var (f, l) = Place(p, wings);
                if (l < 0 || (wings.Count > 1 && l == 0 && i % 2 == 0))
                {
                    DrawWing(p, -1, i / 2, wings.Count);
                }
            }
            foreach (var (p, i) in fins.Select((p, i) => (p, i)))
            {
                var (f, l) = Place(p, fins);
                if (l < 0)
                {
                    DrawFin(p, -1, i, fins.Count);
                }
            }
            foreach (var (p, i) in arms.Select((p, i) => (p, i)))
            {
                var (f, l) = Place(p, arms);
                if (l < 0)
                {
                    DrawArm(p, -1, i, arms.Count);
                }
            }
            for (int i = 0; i < tails.Count; i++) DrawTail(i);

            // body
            if (construct)
            {
                Box(bx0, by - bh / 2, bx1, by + bh / 2, 0.8f, 2f * S);
                // plating seams and rivets
                for (float x = bx0 + 4 * S; x < bx1 - 2 * S; x += 5 * S) for (float y = by - bh / 2 + 2; y < by + bh / 2 - 1; y += 1) Dot(x, y, 0.42f);
                for (float x = bx0 + 2 * S; x < bx1 - 1; x += 2.5f * S) { Dot(x, by - bh / 2 + 1.5f, 0.95f); Dot(x, by + bh / 2 - 1.5f, 0.3f); }
            }
            else
            {
                Ellipse(cx, by, bw / 2, bh / 2, 0.82f);
                // a lighter belly
                Fill((x, y) => (x - cx) * (x - cx) / (bw * bw / 4) + (y - by) * (y - by) / (bh * bh / 4) < 0.8f && y > by + bh * 0.12f, bx0, by, bx1, by + bh / 2, (x, y) => 0.95f);
            }
            foreach (var (p, i) in Of("hump").Select((p, i) => (p, i))) Ellipse(AlongX(0.38f + 0.22f * i), by - bh / 2, 3.2f * S, 2.6f * S, 0.8f);
            var spikes = Of("spike");
            for (int i = 0; i < spikes.Count; i++)
            {
                float x = AlongX(0.15f + 0.6f * i / Math.Max(1, spikes.Count - 1));
                Tri(new Vector2(x - 1.5f * S, by - bh / 2 + 1), new Vector2(x + 0.5f * S, by - bh / 2 - 4 * S), new Vector2(x + 1.5f * S, by - bh / 2 + 1), 0.9f);
            }

            // _head (and neck)
            float hr = (construct ? 4.2f : 4.6f) * S * V(7, 0.85f, 1.2f);
            _head = new Vector2(bx1 + hr * 0.4f, by - bh * 0.45f - (Has("neck") ? 4 * S : 0));
            if (Has("head") || !Has("body"))
            {
                if (Has("neck"))
                {
                    Limb(new Vector2(bx1 - 2 * S, by - bh * 0.2f), _head, 2.4f * S, 2f * S, 0.78f);
                }
                if (construct)
                {
                    Box(_head.X - hr, _head.Y - hr * 0.85f, _head.X + hr, _head.Y + hr * 0.85f, 0.84f, 1.2f * S);
                    // visor
                    Fill((x, y) => x >= _head.X - hr * 0.1f && x <= _head.X + hr * 0.95f && Math.Abs(y - (_head.Y - hr * 0.1f)) <= Math.Max(0.6f, 0.9f * S), _head.X - hr, _head.Y - hr, _head.X + hr, _head.Y + hr, (x, y) => 1f);
                    _emit = new Vector2(_head.X + hr * 0.7f, _head.Y - hr * 0.1f);
                }
                else
                {
                    Ellipse(_head.X, _head.Y, hr, hr * 0.88f, 0.86f);
                    Ellipse(_head.X + hr * 0.75f, _head.Y + hr * 0.25f, hr * 0.55f, hr * 0.42f, 0.9f);   // snout
                }

                // horns, antennae, tusks, teeth, eyes
                var horns = Of("horn");
                for (int i = 0; i < horns.Count; i++)
                {
                    var b0 = new Vector2(_head.X - hr * 0.2f - i * 1.6f * S, _head.Y - hr * 0.7f);
                    Tri(b0 + new Vector2(-1.2f * S, 0), b0 + new Vector2(-3.4f * S, -5 * S * V(8, .8f, 1.4f)), b0 + new Vector2(1.2f * S, 0), i % 2 == 0 ? 0.95f : 0.6f);
                }
                var ants = Of("antenna");
                for (int i = 0; i < ants.Count; i++)
                {
                    var b0 = new Vector2(_head.X + hr * 0.2f - i * 1.2f * S, _head.Y - hr * 0.8f);
                    var tip = b0 + new Vector2(2.5f * S + i * S, -6 * S);
                    Limb(b0, tip, 0.5f * S, 0.5f * S, 0.6f); Ellipse(tip.X, tip.Y, 0.9f * S, 0.9f * S, 1f);
                }
                foreach (var (p, i) in Of("tusk").Select((p, i) => (p, i)))
                {
                    var b0 = new Vector2(_head.X + hr * 0.8f, _head.Y + hr * 0.5f);
                    Tri(b0 + new Vector2(-1 * S, 0), b0 + new Vector2(2.6f * S, 2.4f * S), b0 + new Vector2(0.6f * S, -0.8f * S), i % 2 == 0 ? 1f : 0.7f);
                }
                if (Has("tooth") && !construct)
                {
                    for (float x = _head.X + hr * 0.4f; x < _head.X + hr * 1.25f; x += Math.Max(1, 1.2f * S)) Dot(x, _head.Y + hr * 0.55f, 1f);
                }

                int eyes = Of("eye").Count;
                if (!construct)
                {
                    var eyePts = new List<Vector2>();
                    if (eyes <= 1)
                    {
                        eyePts.Add(new Vector2(_head.X + hr * 0.25f, _head.Y - hr * 0.2f));
                    }
                    else
                    {
                        for (int i = 0; i < Math.Min(eyes, 6); i++) eyePts.Add(new Vector2(_head.X + hr * (0.45f - 0.3f * (i % 3)), _head.Y - hr * (0.35f - 0.35f * (i / 3))));
                    }
                    float er = Math.Max(0.7f, (eyes <= 1 ? 1.1f : 0.75f) * S);
                    foreach (var e in eyePts) { Ellipse(e.X, e.Y, er, er, 0.06f); Dot(e.X + er * 0.4f, e.Y - er * 0.4f, 1f); }
                    if (eyePts.Count > 0)
                    {
                        _emit = eyePts[0];
                    }
                }
            }

            // near layer
            foreach (var p in legs)
            {
                var (f, l) = Place(p, legs);
                if (l >= 0)
                {
                    DrawLeg(p, l, f);
                }
            }
            foreach (var (p, i) in tents.Select((p, i) => (p, i)).Where(t => !(t.p.Side < 0 || (t.p.Index > 0 && t.p.Index % 2 == 1)))) DrawTentacle(p, 1, i, tents.Count);
            foreach (var (p, i) in wings.Select((p, i) => (p, i)))
            {
                var (f, l) = Place(p, wings);
                if (!(l < 0 || (wings.Count > 1 && l == 0 && i % 2 == 0)))
                {
                    DrawWing(p, 1, i / 2, wings.Count);
                }
            }
            foreach (var (p, i) in fins.Select((p, i) => (p, i)))
            {
                var (f, l) = Place(p, fins);
                if (l >= 0)
                {
                    DrawFin(p, 1, i, fins.Count);
                }
            }
            foreach (var (p, i) in arms.Select((p, i) => (p, i)))
            {
                var (f, l) = Place(p, arms);
                if (l >= 0)
                {
                    DrawArm(p, 1, i, arms.Count);
                }
            }
        }

        // _core + orbiters
        static void BuildOrbit(List<PartInfo> infos, float S, string rn, bool construct)
        {
            float cx = CW * 0.5f, cy = Ground - 16 * S;
            var sats = infos.Where(i => i.Kind is "sphere" or "shard").ToList();
            float rx = 12 * S, ry = 7 * S;
            // the far half of the orbit, then the _core, then the near half
            void Sat(PartInfo p, int i, bool far)
            {
                float a = i * MathF.PI * 2 / Math.Max(1, sats.Count) + Hash(rn, 9) * 6.28f;
                bool isFar = MathF.Sin(a) < 0;
                if (isFar != far)
                {
                    return;
                }
                var at = new Vector2(cx + MathF.Cos(a) * rx, cy + MathF.Sin(a) * ry);
                float g = far ? 0.6f : 0.9f;
                if (p.Kind == "sphere")
                {
                    Ellipse(at.X, at.Y, 2.4f * S, 2.4f * S, g);
                }
                else
                {
                    Tri(at + new Vector2(0, -3.5f * S), at + new Vector2(2.2f * S, 2 * S), at + new Vector2(-2.2f * S, 2 * S), g);
                }
            }
            for (int i = 0; i < sats.Count; i++) Sat(sats[i], i, true);
            if (infos.Any(i => i.Kind == "core"))
            {
                float r = 5 * S;
                Fill((x, y) => Math.Abs(x - cx) + Math.Abs(y - cy) <= r, cx - r, cy - r, cx + r, cy + r, Lit(0.95f, cy - r, cy + r));
                Fill((x, y) => Math.Abs(x - cx) + Math.Abs(y - cy) <= r * 0.4f, cx - r, cy - r, cx + r, cy + r, (x, y) => 1f);
            }
            for (int i = 0; i < sats.Count; i++) Sat(sats[i], i, false);
            // a faint shadow on the ground
            for (float x = cx - rx * 0.7f; x <= cx + rx * 0.7f; x++) Dot(x, Ground - 1, 0.25f);
            _head = _core = _emit = new Vector2(cx, cy);
        }

        // sludge
        static void BuildSludge(int n, float S, string rn)
        {
            float cx = CW * 0.5f;
            n = Math.Max(1, n);
            float width = (8 + 2.2f * n) * S;
            for (int i = 0; i < n; i++)
            {
                float f = n == 1 ? 0.5f : i / (n - 1f);
                float x = cx - width / 2 + width * f, r = (3.2f + 2.4f * Hash(rn, 20 + i)) * S;
                float y = Ground - r * 0.9f - (i % 2) * 2 * S - (1 - Math.Abs(f - 0.5f) * 2) * 3 * S;
                Ellipse(x, y, r * 1.2f, r, 0.55f + 0.3f * Hash(rn, 40 + i));
            }
            // drips
            for (int i = 0; i < n; i++) Dot(cx - width / 2 + width * Hash(rn, 60 + i), Ground - 1, 0.4f);
            _head = _core = _emit = new Vector2(cx, Ground - 6 * S);
        }

        // bell (jellyfish)
        static void BuildBell(List<PartInfo> infos, float S, string rn)
        {
            float cx = CW * 0.5f, top = Ground - 30 * S, r = 10 * S;
            var tents = infos.Where(i => i.Kind == "tentacle").ToList();
            for (int i = 0; i < tents.Count; i++)
            {
                float f = tents.Count == 1 ? 0.5f : i / (tents.Count - 1f);
                var start = new Vector2(cx - r * 0.8f + r * 1.6f * f, top + r);
                Chain(start, new Vector2(0, 1), 6, (Ground - 2 - start.Y) / 6, 1.1f * S, 0.5f * S, 2f * S, i * 1.3f, i % 2 == 0 ? 0.62f : 0.82f, false);
            }
            // dome: the top half of an ellipse, with a mantle frill under it
            Fill((x, y) => (x - cx) * (x - cx) / (r * r) + (y - (top + r)) * (y - (top + r)) / (r * r) <= 1 && y <= top + r, cx - r, top, cx + r, top + r, Lit(0.9f, top, top + r));
            if (infos.Any(i => i.Kind == "mantle"))
            {
                for (float x = cx - r; x <= cx + r; x += 1) Dot(x, top + r + (int)(x) % 2, 0.7f);
            }
            _head = _core = _emit = new Vector2(cx, top + r * 0.5f);
        }
    }
}
