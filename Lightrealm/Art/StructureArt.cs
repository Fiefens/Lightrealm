using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class StructureArt
    {
        public const int Cell = 80;
        // Screen pixels (2560x1440 canvas) per art pixel
        public const int PixelScale = 4;
        public const int DrawSize = Cell * PixelScale;
        const int FootRow = 79;
        const int WhiteCutoff = 240;

        // Cell order in playarea/structures/structurespritesheet80.png
        public static readonly string[] Items =
        {
            "archway", "bastion", "big house", "commune", "core", "dock", "forge", "fort", "fortress",
            "hallway", "heart", "hoard", "house1", "house2", "house3", "keep", "library", "market1",
            "market2", "market3", "monument", "outpost", "pyramid", "sanctum", "scaffold", "scum1",
            "scum2", "scum3", "ship", "shrine1", "shrine2", "shrine3", "spire", "stronghold",
            "tavern1", "tavern2", "tavern3", "toroid", "tower", "towers", "watchtower", "corephotonexus", "prism",
            "gateway", "cave", "shaft", "bridge"   // (the last three: Tools/paint_new_art.py)
        };

        static readonly HashSet<string> LayoutTypes = new() { "observatory", "library", "conservatory", "prison", "tomb", "gallery", "armory" };
        static readonly Dictionary<string, string> Aliases = new() { { "monastery", "bastion" } };

        static GraphicsDevice _gd;
        static Color[] _sheet;
        static int _sheetW;
        static readonly Dictionary<string, int> _index = new();
        static readonly HashSet<string> _blank = new();
        static readonly Dictionary<(int cell, uint color), Texture2D> _cache = new();

        // positions
        // the platform's walkable top is an ellipse on the 2560x1440 canvas
        public const int RimCenterX = 1280, RimCenterY = 1054, RimRadiusX = 484, RimRadiusY = 176;
        static readonly Dictionary<int, (float angle, float inset, bool right)> Spots = new()
        {
            { 1, (245, 0.62f, false) }, { 2, (190, 0.90f, false) }, { 3, (140, 0.96f, false) },
            { 4, (295, 0.62f, true) },  { 5, (350, 0.90f, true) },  { 6, (40, 0.96f, true) },
        };

        public static readonly IReadOnlyDictionary<int, (int X, int Y, bool Inverted)> DrawPositions = BuildPositions();

        static Dictionary<int, (int, int, bool)> BuildPositions()
        {
            var d = new Dictionary<int, (int, int, bool)>();
            foreach (var (i, (angle, inset, right)) in Spots)
            {
                double a = angle * Math.PI / 180;
                int footX = RimCenterX + (int)Math.Round(Math.Cos(a) * RimRadiusX * inset);
                int footY = RimCenterY + (int)Math.Round(Math.Sin(a) * RimRadiusY * inset);
                d[i] = (footX - DrawSize / 2, footY - FootRow * PixelScale, right);
            }
            return d;
        }

        public static Rectangle Bounds(int drawIndex)
            => DrawPositions.TryGetValue(drawIndex, out var p) ? new Rectangle(p.X, p.Y, DrawSize, DrawSize) : Rectangle.Empty;

        // sheet
        public static void Load(GraphicsDevice gd, Texture2D sheet)
        {
            _gd = gd;
            _sheetW = sheet.Width;
            _sheet = new Color[sheet.Width * sheet.Height];
            sheet.GetData(_sheet);
            foreach (var t in _cache.Values) t.Dispose();
            _cache.Clear();
            _index.Clear();
            _blank.Clear();
            for (int i = 0; i < Items.Length; i++)
            {
                _index[Items[i]] = i;
                if (i * Cell >= _sheetW || CellIsBlank(i))
                {
                    _blank.Add(Items[i]);
                }
            }
        }

        static bool CellIsBlank(int cell)
        {
            int h = _sheet.Length / _sheetW;
            for (int y = 0; y < Math.Min(Cell, h); y++)
                for (int x = 0; x < Cell; x++)
                    if (_sheet[y * _sheetW + cell * Cell + x].A > 0)
                    {
                        return false;
                    }
            return true;
        }

        public static bool Has(string key) => key != null && _index.ContainsKey(key) && !_blank.Contains(key);

        public static string Key(Structure s)
        {
            string t = s.Type ?? "";
            if (Aliases.TryGetValue(t, out var alias))
            {
                t = alias;
            }

            var loc = s.Block?.District?.Location;
            if (LayoutTypes.Contains(s.Type ?? "") && Has(loc?.Layout))
            {
                return loc.Layout;
            }

            if (t == "core")
            {
                return loc?.PrimaryRace?.Name == "photonexus" && Has("corephotonexus") ? "corephotonexus" : "core";
            }

            if (Has(t + s.Variant))
            {
                return t + s.Variant;
            }
            if (Has(t))
            {
                return t;
            }
            if (Has(t + "1"))
            {
                return t + "1";
            }
            return "fort";
        }

        // the structure's art with its grayscale material pixels tinted to
        public static Texture2D Get(string key, Color material)
        {
            if (!_index.TryGetValue(key, out int cell))
            {
                cell = _index["fort"];
            }
            var ck = (cell, material.PackedValue);
            if (_cache.TryGetValue(ck, out var tex) && !tex.IsDisposed)
            {
                return tex;
            }

            int h = _sheet.Length / _sheetW;
            float mr = material.R / 255f, mg = material.G / 255f, mb = material.B / 255f;
            var px = new Color[DrawSize * DrawSize];
            for (int y = 0; y < Cell && y < h; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    Color c = _sheet[y * _sheetW + cell * Cell + x];
                    if (c.A == 0)
                    {
                        continue;
                    }

                    // The content pipeline stores premultiplied alpha; undo it to judge the colour.
                    int r = c.R * 255 / c.A, g = c.G * 255 / c.A, b = c.B * 255 / c.A;
                    int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                    if (max - min <= 2 && max < WhiteCutoff)
                    {
                        float v = (r + g + b) / (3f * 255f);
                        float a = c.A / 255f;
                        c = new Color(SoftLight(v, mr) * a, SoftLight(v, mg) * a, SoftLight(v, mb) * a, a);
                    }

                    for (int dy = 0; dy < PixelScale; dy++)
                    {
                        int row = (y * PixelScale + dy) * DrawSize + x * PixelScale;
                        for (int dx = 0; dx < PixelScale; dx++) px[row + dx] = c;
                    }
                }
            }

            tex = new Texture2D(_gd, DrawSize, DrawSize);
            tex.SetData(px);
            _cache[ck] = tex;
            return tex;
        }

        static float SoftLight(float gray, float m) => (1 - 2 * m) * gray * gray + 2 * m * gray;
    }
}
