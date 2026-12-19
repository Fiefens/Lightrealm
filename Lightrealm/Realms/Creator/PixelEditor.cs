using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms.Creator
{
    public enum PixelTool { Pencil, Eraser, Fill, Picker, Select, Line, Rect, FilledRect, Ellipse }

    public static class PixelEditor
    {
        static RealmTextureData _data;
        static RgbaTexture _pixels;
        static bool _changed;
        public static PixelTool Tool = PixelTool.Pencil;
        public static Color Ink = new(200, 60, 60, 255);
        public static bool Mirror, Grid = true;
        static Rectangle? _selection;
        static Point? _dragStart;
        static readonly List<Point> _stroke = new();
        static readonly Dictionary<Point, Color> _strokeUnder = new();
        static Point? _last;
        // shared between textures: cut/copy in one, paste in another
        public static RgbaTexture Clipboard;
        static string _importPath = "";
        static readonly Dictionary<RealmTextureData, (string data, RgbaTexture tex)> _decoded = new();

        public static bool Busy => _dragStart != null || _last != null;

        public static void Reset() { _data = null; _pixels = null; _changed = false; _selection = null; _decoded.Clear(); EndStroke(); _dragStart = null; }

        // the decoded pixels of a texture (cached; follows edits in progress)
        public static RgbaTexture Cached(RealmTextureData t)
        {
            if (t == _data && _pixels != null)
            {
                return _pixels;
            }
            if (_decoded.TryGetValue(t, out var c) && c.data == t.Data)
            {
                return c.tex;
            }
            RgbaTexture tex;
            try { tex = t.Decoded; } catch { tex = new RgbaTexture(Math.Max(1, t.Width), Math.Max(1, t.Height)); }
            _decoded[t] = (t.Data, tex);
            return tex;
        }

        public static void Load(RealmTextureData t)
        {
            Flush();
            _data = t;
            try { _pixels = t.Decoded; } catch { _pixels = RgbaTexture.Blank(t.Kind); }
            _selection = null; _dragStart = null; EndStroke();
        }

        // writes pending pixel edits back into the realm
        public static void Flush()
        {
            if (_data != null && _pixels != null && _changed)
            {
                CreatorModel.StoreTexture(_data, _pixels);
            }
            _changed = false;
        }

        // layout
        static int Zoom(Rectangle area) => Math.Max(1, Math.Min((area.Width - 40) / _pixels.Width, (area.Height - 260) / _pixels.Height));
        static Rectangle Canvas(Rectangle area) { int z = Zoom(area); return new Rectangle(area.X + 20, area.Y + 20, _pixels.Width * z, _pixels.Height * z); }
        static readonly string[] Tools = { Loc.En("pixel_editor.pencil"), Loc.En("pixel_editor.eraser"), "Fill", Loc.En("pixel_editor.picker"), "Select", "Line", Loc.En("pixel_editor.rect"), Loc.En("pixel_editor.fill_rect"), Loc.En("pixel_editor.ellipse") };
        static readonly string[] Edits = { "Cut", "Copy", Loc.En("pixel_editor.paste"), "Clear", Loc.En("pixel_editor.flip_h"), Loc.En("pixel_editor.flip_v"), "Mirror", Loc.En("pixel_editor.grid"), Loc.En("pixel_editor.import") };
        static Rectangle ToolRect(Rectangle area, int i) { int w = (area.Width - 40) / Tools.Length; return new(area.X + 20 + i * w, area.Bottom - 190, w - 8, 60); }
        static Rectangle EditRect(Rectangle area, int i) { int w = (area.Width - 40) / Edits.Length; return new(area.X + 20 + i * w, area.Bottom - 120, w - 8, 60); }

        static bool ShapeTool => Tool is PixelTool.Line or PixelTool.Rect or PixelTool.FilledRect or PixelTool.Ellipse;

        public static void Update(Rectangle area, RealmTextureData t, Action changing, Action<string> status)
        {
            if (_data != t)
            {
                Load(t);
            }
            // every snapshot for Undo includes the pixel edits so far
            void Changing() { Flush(); changing(); }

            for (int i = 0; i < Tools.Length; i++)
            {
                if (ScreenKit.Pressed(ToolRect(area, i)))
                {
                    Tool = (PixelTool)i;
                    _dragStart = null;
                }
            }
            for (int i = 0; i < Edits.Length; i++)
            {
                if (ScreenKit.Pressed(EditRect(area, i)))
                {
                    DoEdit(i, Changing, status);
                }
            }
            bool ctrl = Keyboard.GetState().IsKeyDown(Keys.LeftControl) || Keyboard.GetState().IsKeyDown(Keys.RightControl);
            if (ctrl && ScreenKit.Key(Keys.X))
            {
                DoEdit(0, Changing, status);
            }
            if (ctrl && ScreenKit.Key(Keys.C))
            {
                DoEdit(1, Changing, status);
            }
            if (ctrl && ScreenKit.Key(Keys.V))
            {
                DoEdit(2, Changing, status);
            }

            var c = Canvas(area); int z = Zoom(area);
            bool held = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            int px = Math.Clamp((ScreenKit.Mouse.X - c.X) / z, 0, _pixels.Width - 1), py = Math.Clamp((ScreenKit.Mouse.Y - c.Y) / z, 0, _pixels.Height - 1);
            bool inside = c.Contains(ScreenKit.Mouse);

            // a shape is committed when the button comes up (wherever the mouse is)
            if (!held)
            {
                if (ShapeTool && _dragStart is Point s0)
                {
                    foreach (var p in ShapePoints(Tool, s0, new Point(px, py))) Set(p.X, p.Y, Ink);
                }
                if (Tool != PixelTool.Select)
                {
                    _dragStart = null;
                }
                else if (_dragStart != null)
                {
                    _dragStart = null;
                }
                EndStroke();
                return;
            }
            if (ScreenKit.Click && !inside)
            {
                return;
            }
            if (ScreenKit.Click && (Tool is PixelTool.Pencil or PixelTool.Eraser or PixelTool.Fill || ShapeTool))
            {
                Changing();
            }

            switch (Tool)
            {
                case PixelTool.Pencil: Stroke(px, py, Ink); break;
                case PixelTool.Eraser: Stroke(px, py, Color.Transparent); break;
                case PixelTool.Fill:
                    if (ScreenKit.Click)
                    {
                        FloodFill(px, py, Ink);
                        if (Mirror)
                        {
                            FloodFill(_pixels.Width - 1 - px, py, Ink);
                        }
                    }
                    break;
                case PixelTool.Picker:
                    if (ScreenKit.Click)
                    {
                        Ink = _pixels.GetPixel(px, py);
                        Tool = PixelTool.Pencil;
                    }
                    break;
                case PixelTool.Select:
                    if (ScreenKit.Click)
                    {
                        _dragStart = new Point(px, py);
                    }
                    if (_dragStart is Point s)
                    {
                        _selection = new Rectangle(Math.Min(s.X, px), Math.Min(s.Y, py), Math.Abs(px - s.X) + 1, Math.Abs(py - s.Y) + 1);
                    }
                    break;
                default:   // shapes: remember the first corner; drawn on release
                    if (ScreenKit.Click)
                    {
                        _dragStart = new Point(px, py);
                    }
                    break;
            }
        }

        // pencil strokes

        static void Stroke(int x, int y, Color col)
        {
            var to = new Point(x, y);
            if (_last == to)
            {
                return;
            }
            var pts = _last is Point from ? LinePoints(from, to).Skip(1) : new[] { to };
            foreach (var p in pts) AddStrokePoint(p, col);
            _last = to;
        }

        static void AddStrokePoint(Point p, Color col)
        {
            if (!_strokeUnder.ContainsKey(p))
            {
                _strokeUnder[p] = _pixels.GetPixel(p.X, p.Y);
            }
            Set(p.X, p.Y, col);
            _stroke.Add(p);
            int n = _stroke.Count;
            if (n >= 3)
            {
                Point a = _stroke[n - 3], b = _stroke[n - 2], cpt = _stroke[n - 1];
                bool corner = Math.Abs(a.X - cpt.X) == 1 && Math.Abs(a.Y - cpt.Y) == 1      // a and c touch diagonally
                              && (b.X == a.X || b.Y == a.Y) && (b.X == cpt.X || b.Y == cpt.Y); // b is the L's elbow
                if (corner && _stroke.Count(q => q == b) == 1)
                {
                    Set(b.X, b.Y, _strokeUnder[b]);
                    _stroke.RemoveAt(n - 2);
                }
            }
        }

        static void EndStroke() { _stroke.Clear(); _strokeUnder.Clear(); _last = null; }

        // bresenham: every pixel of the straight line from a to b
        public static IEnumerable<Point> LinePoints(Point a, Point b)
        {
            int x0 = a.X, y0 = a.Y, x1 = b.X, y1 = b.Y;
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                yield return new Point(x0, y0);
                if (x0 == x1 && y0 == y1)
                {
                    yield break;
                }
                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x0 += sx;
                }
                if (e2 <= dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        public static IEnumerable<Point> ShapePoints(PixelTool tool, Point a, Point b)
        {
            int x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
            switch (tool)
            {
                case PixelTool.Line: return LinePoints(a, b);
                case PixelTool.FilledRect:
                    return Enumerable.Range(y0, y1 - y0 + 1).SelectMany(y => Enumerable.Range(x0, x1 - x0 + 1).Select(x => new Point(x, y)));
                case PixelTool.Rect:
                    return Enumerable.Range(x0, x1 - x0 + 1).SelectMany(x => new[] { new Point(x, y0), new Point(x, y1) })
                        .Concat(Enumerable.Range(y0, y1 - y0 + 1).SelectMany(y => new[] { new Point(x0, y), new Point(x1, y) })).Distinct();
                case PixelTool.Ellipse: return EllipsePoints(x0, y0, x1, y1);
                default: return Enumerable.Empty<Point>();
            }
        }

        static IEnumerable<Point> EllipsePoints(int x0, int y0, int x1, int y1)
        {
            var pts = new HashSet<Point>();
            double cx = (x0 + x1) / 2.0, cy = (y0 + y1) / 2.0, rx = Math.Max(0.5, (x1 - x0) / 2.0), ry = Math.Max(0.5, (y1 - y0) / 2.0);
            // walk the edge in both directions so steep and flat parts have no gaps
            for (int x = x0; x <= x1; x++)
            {
                double t = 1 - Math.Pow((x - cx) / rx, 2);
                double dy = ry * Math.Sqrt(Math.Max(0, t));
                pts.Add(new Point(x, (int)Math.Round(cy - dy))); pts.Add(new Point(x, (int)Math.Round(cy + dy)));
            }
            for (int y = y0; y <= y1; y++)
            {
                double t = 1 - Math.Pow((y - cy) / ry, 2);
                double dx = rx * Math.Sqrt(Math.Max(0, t));
                pts.Add(new Point((int)Math.Round(cx - dx), y)); pts.Add(new Point((int)Math.Round(cx + dx), y));
            }
            return pts;
        }

        // pixels

        static void Set(int x, int y, Color col)
        {
            SetOne(x, y, col);
            if (Mirror)
            {
                SetOne(_pixels.Width - 1 - x, y, col);
            }
        }

        static void SetOne(int x, int y, Color col)
        {
            if (x < 0 || y < 0 || x >= _pixels.Width || y >= _pixels.Height || _pixels.GetPixel(x, y) == col)
            {
                return;
            }
            _pixels.SetPixel(x, y, col);
            _changed = true;
            RealmTextures.Invalidate(_pixels);
        }

        public static void FloodFill(int x, int y, Color col)
        {
            var target = _pixels.GetPixel(x, y);
            if (target == col)
            {
                return;
            }
            var q = new Queue<Point>(); q.Enqueue(new Point(x, y));
            int guard = 0;
            while (q.Count > 0 && guard++ < 100000)
            {
                var p = q.Dequeue();
                if (p.X < 0 || p.Y < 0 || p.X >= _pixels.Width || p.Y >= _pixels.Height || _pixels.GetPixel(p.X, p.Y) != target)
                {
                    continue;
                }
                _pixels.SetPixel(p.X, p.Y, col);
                q.Enqueue(new Point(p.X + 1, p.Y)); q.Enqueue(new Point(p.X - 1, p.Y)); q.Enqueue(new Point(p.X, p.Y + 1)); q.Enqueue(new Point(p.X, p.Y - 1));
            }
            _changed = true;
            RealmTextures.Invalidate(_pixels);
        }

        static Rectangle Sel => _selection ?? new Rectangle(0, 0, _pixels.Width, _pixels.Height);

        public static void DoEdit(int i, Action changing, Action<string> status)
        {
            if (_pixels == null)
            {
                return;
            }
            var s = Sel;
            switch (i)
            {
                case 0: Clipboard = _pixels.Crop(s.X, s.Y, s.Width, s.Height); changing(); ClearRect(s); status($"Cut {s.Width} x {s.Height}."); break;
                case 1: Clipboard = _pixels.Crop(s.X, s.Y, s.Width, s.Height); status($"Copied {s.Width} x {s.Height}."); break;
                case 2:
                    if (Clipboard == null)
                    {
                        status(Loc.En("pixel_editor.nothing_to_paste_copy_part_of"));
                        break;
                    }
                    changing(); _pixels.Paste(Clipboard, _selection?.X ?? 0, _selection?.Y ?? 0); _changed = true; RealmTextures.Invalidate(_pixels);
                    status("Pasted."); break;
                case 3: changing(); ClearRect(s); status("Cleared."); break;
                case 4: changing(); Flip(s, true); status(_selection == null ? Loc.En("pixel_editor.flipped_left_to_right") : Loc.En("pixel_editor.flipped_the_selection_left_to_right")); break;
                case 5: changing(); Flip(s, false); status(_selection == null ? Loc.En("pixel_editor.flipped_upside_down") : Loc.En("pixel_editor.flipped_the_selection_upside_down")); break;
                case 6: Mirror = !Mirror; status(Mirror ? Loc.En("pixel_editor.mirror_on_drawing_on_one_side") : Loc.En("pixel_editor.mirror_off")); break;
                case 7: Grid = !Grid; break;
                case 8:
                {
                    string path = _importPath.Trim().Trim('"');
                    if (path.Length == 0)
                    {
                        path = CreatorModel.ClipboardImageToFile();
                    }
                    if (path == null || !File.Exists(path))
                    {
                        status(Loc.En("pixel_editor.type_an_image_file_s_path"));
                        break;
                    }
                    try
                    {
                        changing();
                        var img = CreatorModel.ImportImage(path, _pixels.Width, _pixels.Height);
                        _pixels.Paste(img, 0, 0); _changed = true; RealmTextures.Invalidate(_pixels);
                        status(Loc.En("pixel_editor.imported_scaled_to_x_only_use", ("getFileName", Path.GetFileName(path)), ("width", _pixels.Width), ("height", _pixels.Height)));
                    }
                    catch (Exception ex) { status((Loc.En("pixel_editor.couldn_t_import_that_image") + " ") + ex.Message); }
                    break;
                }
            }
        }

        static void Flip(Rectangle s, bool horizontal)
        {
            var copy = _pixels.Crop(s.X, s.Y, s.Width, s.Height);
            for (int y = 0; y < s.Height; y++)
                for (int x = 0; x < s.Width; x++)
                    _pixels.SetPixel(s.X + x, s.Y + y, horizontal ? copy.GetPixel(s.Width - 1 - x, y) : copy.GetPixel(x, s.Height - 1 - y));
            _changed = true; RealmTextures.Invalidate(_pixels);
        }

        static void ClearRect(Rectangle s)
        {
            for (int y = s.Y; y < s.Bottom; y++) for (int x = s.X; x < s.Right; x++) _pixels.SetPixel(x, y, Color.Transparent);
            _changed = true; RealmTextures.Invalidate(_pixels);
        }

        public static IEnumerable<Field> ToolFields(RealmTextureData t, Action changing, Action<string> status)
        {
            yield return Field.Int("Red", () => Ink.R, v => Ink = new Color((byte)v, Ink.G, Ink.B, Ink.A), 0, 255, 8);
            yield return Field.Int("Green", () => Ink.G, v => Ink = new Color(Ink.R, (byte)v, Ink.B, Ink.A), 0, 255, 8);
            yield return Field.Int("Blue", () => Ink.B, v => Ink = new Color(Ink.R, Ink.G, (byte)v, Ink.A), 0, 255, 8);
            yield return Field.Int(Loc.En("pixel_editor.alpha"), () => Ink.A, v => Ink = new Color(Ink.R, Ink.G, Ink.B, (byte)v), 0, 255, 8);
            yield return Field.Choice(Loc.En("pixel_editor.named_colour"), () => "", v => { if (Game1.ColorConverter.TryGetValue(v, out var c)) Ink = c; }, () => Game1.Colors);
            yield return Field.Text(Loc.En("pixel_editor.import_path"), () => _importPath, v => _importPath = v, "C:\\path\\image.png (empty: clipboard)");
            yield return Field.Note(Loc.En("pixel_editor.line_rect_fill_rect_ellipse_drag"));
        }

        // drawing (pixel by pixel: always sharp)

        static void DrawPixels(SpriteBatch sb, RgbaTexture tex, int ox, int oy, int z)
        {
            for (int y = 0; y < tex.Height; y++)
                for (int x = 0; x < tex.Width; x++)
                {
                    var col = tex.GetPixel(x, y);
                    if (col.A == 0)
                    {
                        continue;
                    }
                    UITheme.Fill(sb, new Rectangle(ox + x * z, oy + y * z, z, z), col.A == 255 ? col : new Color(col.R, col.G, col.B) * (col.A / 255f));
                }
        }

        public static void Draw(SpriteBatch sb, Rectangle area, RealmTextureData t)
        {
            if (_data != t || _pixels == null)
            {
                return;
            }
            var c = Canvas(area); int z = Zoom(area);
            // checkerboard under transparent pixels
            for (int y = 0; y < _pixels.Height; y++)
                for (int x = 0; x < _pixels.Width; x++)
                    UITheme.Fill(sb, new Rectangle(c.X + x * z, c.Y + y * z, z, z), ((x / 2 + y / 2) % 2 == 0) ? new Color(70, 70, 76) : new Color(96, 96, 104));
            DrawPixels(sb, _pixels, c.X, c.Y, z);

            // the shape being dragged, before it is committed
            bool inside = c.Contains(ScreenKit.Mouse);
            int px = Math.Clamp((ScreenKit.Mouse.X - c.X) / z, 0, _pixels.Width - 1), py = Math.Clamp((ScreenKit.Mouse.Y - c.Y) / z, 0, _pixels.Height - 1);
            if (ShapeTool && _dragStart is Point s0)
            {
                foreach (var p in ShapePoints(Tool, s0, new Point(px, py)).SelectMany(p => Mirror ? new[] { p, new Point(_pixels.Width - 1 - p.X, p.Y) } : new[] { p }))
                    if (p.X >= 0 && p.Y >= 0 && p.X < _pixels.Width && p.Y < _pixels.Height)
                    {
                        UITheme.Fill(sb, new Rectangle(c.X + p.X * z, c.Y + p.Y * z, z, z), Ink);
                    }
            }

            if (Grid && z >= 6)
            {
                var line = Color.Black * 0.22f;
                for (int x = 1; x < _pixels.Width; x++) UITheme.Fill(sb, new Rectangle(c.X + x * z, c.Y, 1, c.Height), line);
                for (int y = 1; y < _pixels.Height; y++) UITheme.Fill(sb, new Rectangle(c.X, c.Y + y * z, c.Width, 1), line);
            }
            if (Mirror)
            {
                UITheme.Fill(sb, new Rectangle(c.X + c.Width / 2 - 1, c.Y, 2, c.Height), ScreenKit.CreatorColor * 0.6f);
            }
            UITheme.Outline(sb, c, UITheme.EdgeDim, 2);
            if (_selection is Rectangle s)
            {
                UITheme.Outline(sb, new Rectangle(c.X + s.X * z, c.Y + s.Y * z, s.Width * z, s.Height * z), ScreenKit.CreatorColor, 2);
            }
            if (inside && !ShapeTool && Tool != PixelTool.Select)
            {
                UITheme.Outline(sb, new Rectangle(c.X + px * z, c.Y + py * z, z, z), Color.White * 0.8f, 1);
            }

            // real-size (2x) preview and the ink
            DrawPixels(sb, _pixels, area.Right - _pixels.Width * 2 - 20, area.Y + 20, 2);
            UITheme.Outline(sb, new Rectangle(area.Right - _pixels.Width * 2 - 22, area.Y + 18, _pixels.Width * 2 + 4, _pixels.Height * 2 + 4), UITheme.EdgeDim, 1);
            UITheme.Fill(sb, new Rectangle(area.Right - 120, area.Bottom - 260, 100, 60), Ink);
            UITheme.Outline(sb, new Rectangle(area.Right - 120, area.Bottom - 260, 100, 60), Color.White, 2);
            for (int i = 0; i < Tools.Length; i++) ScreenKit.Button(sb, ToolRect(area, i), Tools[i], true, (int)Tool == i, ScreenKit.CreatorColor);
            for (int i = 0; i < Edits.Length; i++)
                ScreenKit.Button(sb, EditRect(area, i), Edits[i], true, (i == 6 && Mirror) || (i == 7 && Grid), ScreenKit.CreatorColor);
            if (inside)
            {
                var col = _pixels.GetPixel(px, py);
                ScreenKit.Draw(sb, Game1.BabyShibafont, $"({px},{py})  RGBA {col.R} {col.G} {col.B} {col.A}", new Vector2(area.X + 20, area.Bottom - 250), UITheme.TextMuted);
            }
        }

        // Test hooks
        public static RgbaTexture Pixels => _pixels;
        public static void TestSelect(Rectangle? r) => _selection = r;
        public static void TestSet(int x, int y, Color c) => Set(x, y, c);
        public static void TestStroke(IEnumerable<Point> mousePositions, Color c) { EndStroke(); foreach (var p in mousePositions) Stroke(p.X, p.Y, c); EndStroke(); }
        public static void TestShape(PixelTool tool, Point a, Point b, Color c) { foreach (var p in ShapePoints(tool, a, b)) Set(p.X, p.Y, c); }
    }
}
