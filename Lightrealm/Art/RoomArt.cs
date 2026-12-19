using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class RoomArt
    {
        const int FloorX = 196, FloorY = 212, FloorW = 248, FloorH = 148, Scale = 4;
        static Texture2D _floors;

        static readonly HashSet<string> TieredTypes = new() { "sanctum", "keep", "fortress", "monument", "pyramid", "toroid", "archway", "hallway", "towers", "spire", "library", "monastery", "core", "heart" };
        static readonly HashSet<string> RoughTypes = new() { "hoard", "scum", "stronghold", "tower", "outpost", "cove", "bastion", "fort", "scaffold", "commune", "cave", "shaft", "bridge" };

        public static void LoadFloors(GraphicsDevice gd, Texture2D sheet) => _floors = Game1.ScaleTexture(gd, sheet, Scale);

        // 0 brick, 1 wood, 2 plain: from what the structure is built of
        public static int FloorTexture(Structure s)
        {
            string t = s?.Materials != null && s.Materials.Count > 0 ? s.Materials[0].Type : null;
            return t == "wood" ? 1 : t == "stone" ? 0 : 2;
        }

        public static int FloorShape(Structure s)
        {
            string t = s?.Type ?? "";
            if (TieredTypes.Contains(t))
            {
                return 1;
            }
            if (RoughTypes.Contains(t))
            {
                return 2;
            }
            return 0;
        }

        public static bool DrawFloor(SpriteBatch sb, Structure s, Color color, int yOffset)
        {
            if (_floors == null)
            {
                return false;
            }
            var src = new Rectangle(FloorTexture(s) * FloorW * Scale, FloorShape(s) * FloorH * Scale, FloorW * Scale, FloorH * Scale);
            var dst = new Rectangle(FloorX * Scale, FloorY * Scale + yOffset, FloorW * Scale, FloorH * Scale);
            sb.Draw(_floors, dst, src, color);
            return true;
        }

        // furniture
        const int Cell = 48;
        const int WhiteCutoff = 240;
        static GraphicsDevice _gd;
        static Color[] _sheet;
        static int _sheetW, _sheetH;
        static readonly Dictionary<(int x, int y, uint c), Texture2D> _cache = new();

        public static void LoadFurniture(GraphicsDevice gd, Texture2D sheet)
        {
            _gd = gd;
            _sheetW = sheet.Width; _sheetH = sheet.Height;
            _sheet = new Color[_sheetW * _sheetH];
            sheet.GetData(_sheet);
            foreach (var t in _cache.Values) t.Dispose();
            _cache.Clear();
        }

        // the furniture cell at
        public static Texture2D Furniture(Rectangle scaledRect, Color material)
        {
            if (_sheet == null)
            {
                return null;
            }
            int cx = scaledRect.X / Scale, cy = scaledRect.Y / Scale;
            var key = (cx, cy, material.PackedValue);
            if (_cache.TryGetValue(key, out var tex) && !tex.IsDisposed)
            {
                return tex;
            }
            if (_cache.Count > 400)
            {
                foreach (var t in _cache.Values) t.Dispose();
                _cache.Clear();
            }

            float mr = material.R / 255f, mg = material.G / 255f, mb = material.B / 255f;
            int size = Cell * Scale;
            var px = new Color[size * size];
            for (int y = 0; y < Cell && cy + y < _sheetH; y++)
            {
                for (int x = 0; x < Cell && cx + x < _sheetW; x++)
                {
                    Color c = _sheet[(cy + y) * _sheetW + cx + x];
                    if (c.A == 0)
                    {
                        continue;
                    }
                    int r = c.R * 255 / c.A, g = c.G * 255 / c.A, b = c.B * 255 / c.A;   // undo premultiplied alpha
                    int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                    if (max - min <= 2 && max < WhiteCutoff)
                    {
                        float v = (r + g + b) / (3f * 255f), a = c.A / 255f;
                        c = new Color(SoftLight(v, mr) * a, SoftLight(v, mg) * a, SoftLight(v, mb) * a, a);
                    }
                    for (int dy = 0; dy < Scale; dy++)
                    {
                        int row = (y * Scale + dy) * size + x * Scale;
                        for (int dx = 0; dx < Scale; dx++) px[row + dx] = c;
                    }
                }
            }
            tex = new Texture2D(_gd, size, size);
            tex.SetData(px);
            _cache[key] = tex;
            return tex;
        }

        // quest devices
        // every device is the console tablet
        static readonly Color[] DeviceAccent =
        {
            new Color(110, 220, 255),   // shield ward: rings
            new Color(60, 130, 255),    // water pump: waves
            new Color(255, 205, 70),    // beacon: rays
            new Color(170, 140, 210),   // tomb seal: crosshatch
            new Color(90, 230, 120),    // signal relay: dots
            new Color(255, 120, 40),    // ember forge: diagonal stripes
            new Color(255, 245, 110),   // lightning rod: zigzag
            new Color(255, 80, 220),    // pylon link: bars
        };
        static readonly Dictionary<(int x, int y, uint c, int k), Texture2D> _deviceCache = new();

        static bool DevicePattern(int k, int x, int y)
        {
            int cx = x - Cell / 2, cy = y - Cell / 2;
            switch (k)
            {
                case 0: return (Math.Abs(cx) + Math.Abs(cy)) % 6 < 2;                                   // concentric diamonds
                case 1: return (y + (int)Math.Round(Math.Sin(x * 0.55) * 2)) % 6 < 2;                   // waves
                case 2: { double a = Math.Atan2(cy, cx); return ((int)Math.Floor((a + Math.PI) / (Math.PI / 6))) % 2 == 0 && cx * cx + cy * cy > 9; }   // rays
                case 3: return (x + y) % 6 == 0 || (x - y + 600) % 6 == 0;                              // crosshatch
                case 4: return x % 5 == 2 && y % 5 == 2;                                                // dots
                case 5: return (x + y) % 7 < 2;                                                         // diagonal stripes
                case 6: return (y + Math.Abs((x % 8) - 4)) % 7 < 2;                                     // zigzag
                default: return x % 6 < 2;                                                              // bars
            }
        }

        // the console tablet (its furniture cell at
        public static Texture2D DeviceTablet(Rectangle scaledRect, Color material, int kind)
        {
            if (_sheet == null)
            {
                return null;
            }
            int cx = scaledRect.X / Scale, cy = scaledRect.Y / Scale;
            kind = ((kind % DeviceAccent.Length) + DeviceAccent.Length) % DeviceAccent.Length;
            var key = (cx, cy, material.PackedValue, kind);
            if (_deviceCache.TryGetValue(key, out var tex) && !tex.IsDisposed)
            {
                return tex;
            }
            if (_deviceCache.Count > 200)
            {
                foreach (var t in _deviceCache.Values) t.Dispose();
                _deviceCache.Clear();
            }

            var acc = DeviceAccent[kind];
            float mr = material.R / 255f, mg = material.G / 255f, mb = material.B / 255f;
            int size = Cell * Scale;
            var px = new Color[size * size];
            for (int y = 0; y < Cell && cy + y < _sheetH; y++)
                for (int x = 0; x < Cell && cx + x < _sheetW; x++)
                {
                    Color c = _sheet[(cy + y) * _sheetW + cx + x];
                    if (c.A == 0)
                    {
                        continue;
                    }
                    int r = c.R * 255 / c.A, g = c.G * 255 / c.A, b = c.B * 255 / c.A;
                    int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                    if (max - min <= 2 && max < WhiteCutoff)
                    {
                        float v = (r + g + b) / (3f * 255f), a = c.A / 255f;
                        var baseC = new Vector3(SoftLight(v, mr), SoftLight(v, mg), SoftLight(v, mb));
                        if (DevicePattern(kind, x, y))
                        {
                            baseC = Vector3.Lerp(baseC, acc.ToVector3() * (0.55f + 0.45f * v), 0.6f);
                        }
                        c = new Color(baseC.X * a, baseC.Y * a, baseC.Z * a, a);
                    }
                    for (int dy = 0; dy < Scale; dy++)
                    {
                        int row = (y * Scale + dy) * size + x * Scale;
                        for (int dx = 0; dx < Scale; dx++) px[row + dx] = c;
                    }
                }
            tex = new Texture2D(_gd, size, size);
            tex.SetData(px);
            _deviceCache[key] = tex;
            return tex;
        }

        static float SoftLight(float gray, float m) => (1 - 2 * m) * gray * gray + 2 * m * gray;
    }
}
