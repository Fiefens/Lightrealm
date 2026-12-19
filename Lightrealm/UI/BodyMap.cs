using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    public static class BodyMap
    {
        public const int Grid = 32;

        public class Piece
        {
            public Object Part;                 // the body part (for a group: its first member)
            public List<Object> Group;          // teeth: every tooth, so a strike can pick one
            public string Label;
            public string Mask;                 // humanoid mask key, or null for a block
            public Rectangle Cell;              // block rectangle in grid units (unused for masks)
            public bool Loose;                  // placed in the ring of leftovers
            public bool Contains(int gx, int gy)
            {
                if (Mask != null)
                {
                    return _masks.TryGetValue(Mask, out var m) && gx >= 0 && gy >= 0 && gx < Grid && gy < Grid && m.Alpha[gy * Grid + gx];
                }
                return Cell.Contains(gx, gy);
            }
        }

        static readonly Dictionary<string, (Texture2D Tex, bool[] Alpha, Rectangle Bounds)> _masks = new();
        static readonly (string Key, string File)[] MaskFiles =
        {
            ("head", "head"), ("neck", "neck"), ("torso", "torso"), ("left arm", "leftarm"), ("right arm", "rightarm"),
            ("left hand", "lefthand"), ("right hand", "righthand"), ("left leg", "leftleg"), ("right leg", "rightleg"),
            ("left foot", "leftfoot"), ("right foot", "rightfoot"), ("left shoulder", "leftshoulder"), ("right shoulder", "rightshoulder"),
        };

        public static void Init(Game1 game, GraphicsDevice gd)
        {
            _masks.Clear();
            foreach (var (key, file) in MaskFiles)
            {
                Texture2D src;
                try { src = game.Content.Load<Texture2D>("repositiongui/" + file); } catch { continue; }
                if (src.Width != Grid || src.Height != Grid)
                {
                    continue;
                }
                var data = new Color[Grid * Grid];
                src.GetData(data);
                var alpha = new bool[Grid * Grid];
                var white = new Color[Grid * Grid];
                int minX = Grid, minY = Grid, maxX = -1, maxY = -1;
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i].A <= 10)
                    {
                        continue;
                    }
                    alpha[i] = true; white[i] = Color.White;
                    int x = i % Grid, y = i / Grid;
                    minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
                }
                var t = new Texture2D(gd, Grid, Grid);
                t.SetData(white);
                _masks[key] = (Game1.ScaleTexture(gd, t, 8), alpha, maxX < 0 ? Rectangle.Empty : new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
            }
        }

        public static Texture2D MaskTexture(string key) => _masks.TryGetValue(key, out var m) ? m.Tex : null;
        public static Rectangle MaskSource(string key)
        {
            if (!_masks.TryGetValue(key, out var m) || m.Bounds.IsEmpty)
            {
                return Rectangle.Empty;
            }
            int k = m.Tex.Width / Grid, side = Math.Max(m.Bounds.Width, m.Bounds.Height) + 2;
            var c = m.Bounds.Center;
            return new Rectangle((c.X - side / 2) * k, (c.Y - side / 2) * k, side * k, side * k);
        }

        // layout
        static (string Kind, int Side, string Fb, int Index) Parse(string type)
        {
            var words = (type ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            int index = 0;
            if (words.Count > 0 && int.TryParse(words[^1], out int n))
            {
                index = n;
                words.RemoveAt(words.Count - 1);
            }
            int side = words.Contains("left") ? -1 : words.Contains("right") ? 1 : 0;
            string fb = words.Contains("front") ? "front" : words.Contains("back") ? "back" : words.Contains("center") ? "center" : null;
            string kind = words.Count > 0 ? words[^1] : "?";
            return (kind, side, fb, index);
        }

        static Rectangle Clamp(Rectangle r)
        {
            int x = Math.Max(0, r.X), y = Math.Max(0, r.Y);
            int x2 = Math.Min(Grid, r.Right), y2 = Math.Min(Grid, r.Bottom);
            return new Rectangle(x, y, Math.Max(1, x2 - x), Math.Max(1, y2 - y));
        }

        static readonly Dictionary<string, (string Signature, List<Piece> Pieces)> _cache = new();

        public static List<Piece> Build(Architect a)
        {
            var parts = a.BodyParts.Where(p => p != null && p.Type != null).ToList();
            string sig = string.Join("|", parts.Select(p => p.ID));
            if (_cache.TryGetValue(a.ID.ToString(), out var c) && c.Signature == sig)
            {
                return c.Pieces;
            }
            var pieces = Layout(parts);
            _cache[a.ID.ToString()] = (sig, pieces);
            if (_cache.Count > 200)
            {
                _cache.Clear();
            }
            return pieces;
        }

        static List<Piece> Layout(List<Object> parts)
        {
            var result = new List<Piece>();
            var placed = new HashSet<Object>();
            void Block(Object p, Rectangle r, string label = null) { result.Add(new Piece { Part = p, Cell = Clamp(r), Label = label ?? p.Type }); placed.Add(p); }

            var teeth = parts.Where(p => Parse(p.Type).Kind == "tooth").ToList();
            bool humanoid = _masks.Count > 0 && parts.Any(p => p.Type == "torso") && parts.Any(p => p.Type == "left arm" || p.Type == "left leg")
                            && parts.Count(p => _masks.ContainsKey(p.Type)) >= 6;

            Rectangle head, body;
            if (humanoid)
            {
                // the exposure GUI's own figure
                foreach (var p in parts.Where(p => _masks.ContainsKey(p.Type)).OrderBy(p => DrawOrder(p.Type)))
                { result.Add(new Piece { Part = p, Mask = p.Type, Label = p.Type }); placed.Add(p); }
                head = _masks.TryGetValue("head", out var hm) ? hm.Bounds : new Rectangle(12, 2, 8, 7);
                body = _masks.TryGetValue("torso", out var tm) ? tm.Bounds : new Rectangle(10, 12, 12, 9);
                var neck = parts.FirstOrDefault(p => p.Type == "neck" && !placed.Contains(p));
                if (neck != null)
                {
                    int top = head.Bottom - 1, bottom = Math.Max(top + 2, body.Y + 1);
                    Block(neck, new Rectangle(head.Center.X - 2, top, 4, bottom - top));
                }
            }
            else
            {
                bool hasBody = parts.Any(p => p.Type == "body" || p.Type == "torso");
                bool hasHead = parts.Any(p => p.Type == "head");
                body = hasBody ? new Rectangle(10, 13, 12, 9) : new Rectangle(13, 13, 6, 6);
                head = hasHead ? new Rectangle(12, 3, 8, 7) : Rectangle.Empty;
                var neck = parts.FirstOrDefault(p => p.Type == "neck");

                // underneath: legs and tentacles share one row of columns, left to right
                int FbOrder(string fb) => fb == "front" ? 0 : fb == "center" ? 1 : fb == "back" ? 2 : 1;
                var under = parts.Where(p => { var k = Parse(p.Type).Kind; return k == "leg" || k == "tentacle"; })
                                 .OrderBy(p => Parse(p.Type).Side == 0 ? 0 : Parse(p.Type).Side)
                                 .ThenBy(p => Parse(p.Type).Side < 0 ? FbOrder(Parse(p.Type).Fb) : -FbOrder(Parse(p.Type).Fb))
                                 .ThenBy(p => Parse(p.Type).Index).ToList();
                // order: left legs (front to back), centre things, right legs (back to front)
                under = under.OrderBy(p => Parse(p.Type).Side < 0 ? 0 : Parse(p.Type).Side == 0 ? 1 : 2)
                             .ThenBy(p => Parse(p.Type).Side < 0 ? FbOrder(Parse(p.Type).Fb) : Parse(p.Type).Side > 0 ? -FbOrder(Parse(p.Type).Fb) : Parse(p.Type).Index).ToList();
                // wings first (behind), then tails, then the row underneath
                foreach (int side in new[] { -1, 1 })
                {
                    var wings = parts.Where(p => Parse(p.Type).Kind == "wing" && (Parse(p.Type).Side == side || (Parse(p.Type).Side == 0 && Parse(p.Type).Index % 2 == (side < 0 ? 1 : 0)))).ToList();
                    for (int i = 0; i < wings.Count; i++)
                        Block(wings[i], side < 0 ? new Rectangle(body.X - 9, body.Y - 3 + i * 5, 8, 5) : new Rectangle(body.Right + 1, body.Y - 3 + i * 5, 8, 5));
                    var fins = parts.Where(p => Parse(p.Type).Kind == "fin" && (Parse(p.Type).Side == side || (Parse(p.Type).Side == 0 && Parse(p.Type).Index % 2 == (side < 0 ? 1 : 0)))).ToList();
                    for (int i = 0; i < fins.Count; i++)
                        Block(fins[i], side < 0 ? new Rectangle(body.X - 4, body.Y + 2 + i * 4, 4, 3) : new Rectangle(body.Right, body.Y + 2 + i * 4, 4, 3));
                }
                var tails = parts.Where(p => Parse(p.Type).Kind == "tail").ToList();
                for (int i = 0; i < tails.Count; i++)
                    Block(tails[i], new Rectangle(body.Right - 1, body.Bottom - 3 + i * 3, 8, 2));
                if (under.Count > 0)
                {
                    // a crowd of legs (ten on a centipede) spreads past the body so each is still two cells wide
                    int span = body.Width + 6, x0 = body.X - 3;
                    int pitch = Math.Max(span / under.Count, Math.Min(3, (Grid - 2) / under.Count));
                    if (pitch * under.Count > span)
                    {
                        x0 = (Grid - pitch * under.Count) / 2;
                    }
                    int w = Math.Max(1, pitch - 1);
                    for (int i = 0; i < under.Count; i++)
                    {
                        bool tent = Parse(under[i].Type).Kind == "tentacle";
                        Block(under[i], new Rectangle(x0 + i * pitch, body.Bottom, w, tent ? 9 : 7));
                    }
                }
                foreach (var p in parts.Where(p => p.Type == "body" || p.Type == "torso" || (!hasBody && Parse(p.Type).Kind == "core")))
                    Block(p, body);
                if (neck != null && hasHead)
                {
                    Block(neck, new Rectangle(head.Center.X - 2, head.Bottom, 4, body.Y - head.Bottom + 1));
                }
                var headPart = parts.FirstOrDefault(p => p.Type == "head");
                if (headPart != null)
                {
                    Block(headPart, head);
                }
            }

            // shared by both kinds of figure: things on the body and the head
            var shoulders = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "shoulder").ToList();
            foreach (var p in shoulders)
                Block(p, Parse(p.Type).Side < 0 ? new Rectangle(body.X - 3, body.Y, 3, 3) : new Rectangle(body.Right, body.Y, 3, 3));
            foreach (var p in parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "arm").ToList())
                Block(p, Parse(p.Type).Side < 0 ? new Rectangle(body.X - 3, body.Y + 3, 3, 8) : new Rectangle(body.Right, body.Y + 3, 3, 8));
            foreach (var p in parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "hand").ToList())
                Block(p, Parse(p.Type).Side < 0 ? new Rectangle(body.X - 3, body.Y + 11, 3, 3) : new Rectangle(body.Right, body.Y + 11, 3, 3));
            foreach (var p in parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "foot").ToList())
            {
                // under the matching leg if there is one
                var leg = result.FirstOrDefault(r => r.Mask == null && r.Part.Type == p.Type.Replace("foot", "leg"));
                var r0 = leg != null ? new Rectangle(leg.Cell.X - 1, leg.Cell.Bottom, leg.Cell.Width + 2, 2)
                                     : new Rectangle(Parse(p.Type).Side < 0 ? body.X : body.Right - 4, Grid - 3, 4, 2);
                Block(p, r0);
            }
            var humps = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "hump").ToList();
            for (int i = 0; i < humps.Count; i++) Block(humps[i], new Rectangle(body.X + 1 + i * 5, body.Y - 2, 4, 2));
            var spikes = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "spike").ToList();
            for (int i = 0; i < spikes.Count; i++) Block(spikes[i], new Rectangle(body.Right - 2 - i * 2, body.Y - 2, 1, 2));

            if (head != Rectangle.Empty)
            {
                // eyes aren't shown (too small to aim at; they're part of the head here)
                var horns = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "horn").ToList();
                for (int i = 0; i < horns.Count; i++)
                    Block(horns[i], i % 2 == 0 ? new Rectangle(head.X, head.Y - 3, 2, 3) : new Rectangle(head.Right - 2, head.Y - 3, 2, 3));
                var antennae = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "antenna").ToList();
                for (int i = 0; i < antennae.Count; i++)
                    Block(antennae[i], new Rectangle(head.X + 2 + i * 3, Math.Max(0, head.Y - 4), 1, 4));
                var tusks = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind == "tusk").ToList();
                for (int i = 0; i < tusks.Count; i++)
                    Block(tusks[i], i % 2 == 0 ? new Rectangle(head.X - 1, head.Bottom - 2, 2, 3) : new Rectangle(head.Right - 1, head.Bottom - 2, 2, 3));
                if (teeth.Count > 0)
                {
                    result.Add(new Piece { Part = teeth[0], Group = teeth, Cell = Clamp(new Rectangle(head.X + 2, head.Bottom - 2, head.Width - 4, 1)), Label = "teeth" });
                    foreach (var t in teeth) placed.Add(t);
                }
            }

            // anything left: a ring of small blocks around the middle
            var rest = parts.Where(p => !placed.Contains(p) && Parse(p.Type).Kind != "eye").ToList();
            for (int i = 0; i < rest.Count; i++)
            {
                double ang = -Math.PI / 2 + i * 2 * Math.PI / Math.Max(1, rest.Count);
                int cx = body.Center.X + (int)Math.Round(Math.Cos(ang) * 12), cy = body.Center.Y + (int)Math.Round(Math.Sin(ang) * 11);
                Block(rest[i], new Rectangle(cx - 2, cy - 2, 4, 4));
                result[^1].Loose = true;
            }
            return result;
        }

        static int DrawOrder(string mask) => mask switch
        {
            "left leg" or "right leg" => 0,
            "left foot" or "right foot" => 1,
            "torso" => 2,
            "left arm" or "right arm" => 3,
            "left hand" or "right hand" => 4,
            "left shoulder" or "right shoulder" => 5,
            "head" => 6,
            "neck" => 5,
            _ => 7,
        };

        // drawing and picking
        // the piece under screen point
        public static Piece HitTest(List<Piece> pieces, Vector2 topLeft, float px, Point m)
        {
            int gx = (int)Math.Floor((m.X - topLeft.X) / px), gy = (int)Math.Floor((m.Y - topLeft.Y) / px);
            if (gx < 0 || gy < 0 || gx >= Grid || gy >= Grid)
            {
                return null;
            }
            for (int i = pieces.Count - 1; i >= 0; i--)
                if (!pieces[i].Loose && pieces[i].Contains(gx, gy))
                {
                    return pieces[i];
                }
            for (int i = pieces.Count - 1; i >= 0; i--)
                if (pieces[i].Loose && pieces[i].Contains(gx, gy))
                {
                    return pieces[i];
                }
            // just missed (the gap between two thin legs): the nearest block a cell away
            for (int d = 1; d <= 1; d++)
                foreach (var (dx, dy) in new[] { (-d, 0), (d, 0), (0, -d), (0, d) })
                    for (int i = pieces.Count - 1; i >= 0; i--)
                        if (pieces[i].Mask == null && pieces[i].Contains(gx + dx, gy + dy))
                        {
                            return pieces[i];
                        }
            return null;
        }

        // the part a click on this piece goes for: among the teeth, the most exposed one left
        public static Object MostExposed(Piece p)
            => p.Group == null ? p.Part : p.Group.Where(t => t.Integrity > 0).OrderByDescending(t => t.Exposure).FirstOrDefault() ?? p.Part;

        public static void Draw(SpriteBatch sb, List<Piece> pieces, Vector2 topLeft, float px, Piece hover, float alpha, Func<Piece, bool> dim = null)
        {
            // backing diamond so the figure reads over any scene
            float size = Grid * px;
            UITheme.Diamond(sb, topLeft + new Vector2(size / 2, size / 2), size * 1.25f, Color.Black * (0.55f * alpha));
            foreach (var p in pieces)
            {
                // pale when covered, through violet, to hot magenta when fully exposed
                int exposure = p.Group != null ? MostExposed(p).Exposure : p.Part.Exposure;
                float t = Math.Clamp(exposure, 0, 100) / 100f;
                Color c = t < 0.5f ? Color.Lerp(new Color(112, 110, 138), new Color(150, 110, 255), t * 2)
                            : Color.Lerp(new Color(150, 110, 255), new Color(255, 70, 230), (t - 0.5f) * 2);
                if (p.Part != null && p.Part.Integrity <= 0)
                {
                    c = new Color(40, 40, 44);
                }
                if (dim != null && dim(p))
                {
                    c = Color.Lerp(c, new Color(30, 30, 34), 0.7f);
                }
                if (p == hover)
                {
                    c = Color.Lerp(c, Color.White, 0.85f);
                }
                c *= alpha;
                if (p.Mask != null && _masks.TryGetValue(p.Mask, out var m))
                {
                    sb.Draw(m.Tex, new Rectangle((int)topLeft.X, (int)topLeft.Y, (int)size, (int)size), c);
                }
                else
                {
                    var r = new Rectangle((int)(topLeft.X + p.Cell.X * px), (int)(topLeft.Y + p.Cell.Y * px), (int)Math.Ceiling(p.Cell.Width * px), (int)Math.Ceiling(p.Cell.Height * px));
                    UITheme.Fill(sb, r, new Color(8, 8, 12) * alpha);
                    var inner = r;
                    if (inner.Width > 3 && inner.Height > 3)
                    {
                        inner.Inflate(-1, -1);
                    }
                    UITheme.Fill(sb, inner, c);
                    if (p == hover)
                    {
                        UITheme.Outline(sb, new Rectangle(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4), Color.White * alpha, 2);
                    }
                }
            }
        }
    }
}
