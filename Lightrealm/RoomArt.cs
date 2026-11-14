using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    /// <summary>
    /// Inside a room: which floor a structure gets, and furniture tinted to its material.
    ///
    /// Floors (playarea/room_floors.png): 3 textures (brick, wood, plain) across x 3 underside shapes (slab, tiers,
    /// rough) down. Every variant keeps room.png's top diamond exactly, because doors are placed along its edges.
    /// Each cell is the room.png region x 196..443, y 212..359 and is drawn back at that spot, x4.
    ///
    /// Furniture: like structures, only grayscale (non-white) pixels take the material colour (soft light), so
    /// flames, glows, books and paint keep theirs. Tinted copies are cached per (cell, colour).
    /// </summary>
    public static class RoomArt
    {
        const int FloorX = 196, FloorY = 212, FloorW = 248, FloorH = 148, Scale = 4;
        static Texture2D _floors;

        static readonly HashSet<string> TieredTypes = new() { "sanctum", "keep", "fortress", "monument", "pyramid", "toroid", "archway", "hallway", "towers", "spire", "library", "monastery", "core", "heart" };
        static readonly HashSet<string> RoughTypes = new() { "hoard", "scum", "stronghold", "tower", "outpost", "cove", "bastion", "fort", "scaffold", "commune" };

        public static void LoadFloors(GraphicsDevice gd, Texture2D sheet) => _floors = Game1.ScaleTexture(gd, sheet, Scale);

        /// <summary>0 brick, 1 wood, 2 plain: from what the structure is built of.</summary>
        public static int FloorTexture(Structure s)
        {
            string t = s?.Materials != null && s.Materials.Count > 0 ? s.Materials[0].Type : null;
            return t == "wood" ? 1 : t == "stone" ? 0 : 2;
        }

        /// <summary>0 slab, 1 tiers, 2 rough: grand buildings stand on tiers, lairs and camps on rough rock.</summary>
        public static int FloorShape(Structure s)
        {
            string t = s?.Type ?? "";
            if (TieredTypes.Contains(t)) return 1;
            if (RoughTypes.Contains(t)) return 2;
            return 0;
        }

        /// <summary>Draws the room floor where room.png's diamond would be. False if the floor sheet isn't loaded.</summary>
        public static bool DrawFloor(SpriteBatch sb, Structure s, Color color, int yOffset)
        {
            if (_floors == null) return false;
            var src = new Rectangle(FloorTexture(s) * FloorW * Scale, FloorShape(s) * FloorH * Scale, FloorW * Scale, FloorH * Scale);
            var dst = new Rectangle(FloorX * Scale, FloorY * Scale + yOffset, FloorW * Scale, FloorH * Scale);
            sb.Draw(_floors, dst, src, color);
            return true;
        }

        // ------------------------------------------------------------------ furniture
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

        /// <summary>The furniture cell at <paramref name="scaledRect"/> (FurnitureRects, which are in 4x pixels), tinted to
        /// <paramref name="material"/>, at 4x. Null if the sheet isn't loaded.</summary>
        public static Texture2D Furniture(Rectangle scaledRect, Color material)
        {
            if (_sheet == null) return null;
            int cx = scaledRect.X / Scale, cy = scaledRect.Y / Scale;
            var key = (cx, cy, material.PackedValue);
            if (_cache.TryGetValue(key, out var tex) && !tex.IsDisposed) return tex;
            if (_cache.Count > 400) { foreach (var t in _cache.Values) t.Dispose(); _cache.Clear(); }

            float mr = material.R / 255f, mg = material.G / 255f, mb = material.B / 255f;
            int size = Cell * Scale;
            var px = new Color[size * size];
            for (int y = 0; y < Cell && cy + y < _sheetH; y++)
            {
                for (int x = 0; x < Cell && cx + x < _sheetW; x++)
                {
                    Color c = _sheet[(cy + y) * _sheetW + cx + x];
                    if (c.A == 0) continue;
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

        static float SoftLight(float gray, float m) => (1 - 2 * m) * gray * gray + 2 * m * gray;
    }
}
