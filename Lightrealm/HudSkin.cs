using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Lightrealm
{
    /// <summary>
    /// Restyles the older pixel-art HUD pieces (ability lens, redo and combat lens tabs, movement pad,
    /// mirror) onto the shared <see cref="UITheme"/> button frames. The old textures' baked-in white frames and
    /// black fills are stripped at load so only their line-art icons are kept and drawn on top of the new frames.
    /// </summary>
    public static class HudSkin
    {
        public static Texture2D AbilityIcon, LensIcon, RedoIcon;
        static Texture2D _padIcons, _padIconsInStructure;
        static Rectangle?[] _padCells, _padCellsInStructure;
        static Texture2D _orbBorder;

        // The energy orb is a 16x16 pixel-art grid; the border adds two cells on each side.
        const int OrbGrid = 16, OrbPad = 2, OrbCell = 8;

        public static void Init(GraphicsDevice gd, Texture2D abilities, Texture2D combatLens, Texture2D redo,
                                Texture2D movePad, Texture2D movePadInStructure, Texture2D energyOrb)
        {
            _orbBorder = BuildOrbBorder(gd, energyOrb);
            AbilityIcon = StripFrame(gd, abilities, hollow: false);
            LensIcon = StripFrame(gd, combatLens, hollow: false);
            RedoIcon = StripFrame(gd, redo, hollow: true);
            (_padIcons, _padCells) = ExtractPad(gd, movePad);
            (_padIconsInStructure, _padCellsInStructure) = ExtractPad(gd, movePadInStructure);
        }

        // ---------------------------------------------------------------------
        // Drawing
        // ---------------------------------------------------------------------

        /// <summary>A square button in the shared frame style with a line-art icon on top.</summary>
        public static void IconButton(SpriteBatch sb, Rectangle r, Texture2D icon, Point mouse)
        {
            bool hovered = r.Contains(mouse);
            UITheme.ButtonFrame(sb, r, hovered);
            sb.Draw(icon, r, hovered ? UITheme.Accent : UITheme.Text);
        }

        /// <summary>The on-screen rectangle of pad cell (cx, cy) in <paramref name="area"/>, as MovePad draws it.</summary>
        public static Rectangle PadCell(Rectangle area, int cx, int cy)
        {
            const int gap = 4;
            int cell = (Math.Min(area.Width, area.Height) - gap * 4) / 3;
            // half the gap on each side belongs to the cell too, so there is no dead strip between buttons
            return new Rectangle(area.X + gap + cx * (cell + gap) - gap / 2, area.Y + gap + cy * (cell + gap) - gap / 2, cell + gap, cell + gap);
        }

        /// <summary>The eight-way movement pad (or just the centre lock when inside a structure).</summary>
        public static void MovePad(SpriteBatch sb, Rectangle area, bool inStructure, Point mouse)
        {
            var icons = inStructure ? _padIconsInStructure : _padIcons;
            var cells = inStructure ? _padCellsInStructure : _padCells;
            const int gap = 4;
            int cell = (Math.Min(area.Width, area.Height) - gap * 4) / 3;
            for (int cy = 0; cy < 3; cy++)
            {
                for (int cx = 0; cx < 3; cx++)
                {
                    Rectangle? src = cells[cy * 3 + cx];
                    if (src == null) continue;
                    var r = new Rectangle(area.X + gap + cx * (cell + gap), area.Y + gap + cy * (cell + gap), cell, cell);
                    bool hovered = r.Contains(mouse);
                    UITheme.ButtonFrame(sb, r, hovered);
                    var s = src.Value;
                    var dst = new Rectangle(r.Center.X - s.Width / 2, r.Center.Y - s.Height / 2, s.Width, s.Height);
                    sb.Draw(icons, dst, s, hovered ? UITheme.Accent : UITheme.Text);
                }
            }
        }

        /// <summary>
        /// Pixel-art border around the energy orb, drawn untinted so it stays visible when energy is low.
        /// <paramref name="orbRect"/> is where the orb itself is drawn; the border extends past it.
        /// </summary>
        public static void OrbBorder(SpriteBatch sb, Rectangle orbRect)
        {
            float px = orbRect.Width / (float)OrbGrid;
            int grow = (int)Math.Round(px * OrbPad);
            sb.Draw(_orbBorder, new Rectangle(orbRect.X - grow, orbRect.Y - grow, orbRect.Width + grow * 2, orbRect.Height + grow * 2), Color.White);
        }

        /// <summary>The mirror behind a character portrait: a button frame with a faint glassy sheen.</summary>
        public static void Mirror(SpriteBatch sb, Rectangle r)
        {
            UITheme.Panel(sb, r, null, false, UITheme.Edge, new Color(10, 10, 20, 245));
            var inner = new Rectangle(r.X + 10, r.Y + 10, r.Width - 20, r.Height - 20);
            if (inner.Width <= 0 || inner.Height <= 0) return;
            // A few diagonal glints.
            for (int i = 0; i < 6; i++)
            {
                float fx = 0.15f + (i * 0.37f % 1f) * 0.7f;
                float fy = 0.1f + i * 0.15f;
                float len = inner.Width * (0.12f + (i % 3) * 0.05f);
                var a = new Vector2(inner.X + fx * inner.Width, inner.Y + fy * inner.Height);
                UITheme.Line(sb, a, a + new Vector2(len, -len), UITheme.Lore * 0.12f, Math.Max(1f, inner.Width / 120f));
            }
        }

        // ---------------------------------------------------------------------
        // Texture processing
        // ---------------------------------------------------------------------

        static float Lum(Color c) => (c.R * 0.299f + c.G * 0.587f + c.B * 0.114f) / 255f * (c.A / 255f);

        /// <summary>
        /// Removes the white frame (bright pixels connected to the image border) and the black fill, leaving the icon
        /// as premultiplied white. <paramref name="hollow"/> keeps only the icon's outline.
        /// </summary>
        static Texture2D StripFrame(GraphicsDevice gd, Texture2D src, bool hollow)
        {
            int w = src.Width, h = src.Height;
            var data = new Color[w * h];
            src.GetData(data);

            var bright = new bool[w * h];
            for (int i = 0; i < data.Length; i++) bright[i] = Lum(data[i]) > 0.5f;

            // Flood fill the frame from the border.
            var frame = new bool[w * h];
            var stack = new Stack<int>();
            for (int x = 0; x < w; x++) { stack.Push(x); stack.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { stack.Push(y * w); stack.Push(y * w + w - 1); }
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                if (frame[i] || !bright[i]) continue;
                frame[i] = true;
                int x = i % w, y = i / w;
                if (x > 0) stack.Push(i - 1);
                if (x < w - 1) stack.Push(i + 1);
                if (y > 0) stack.Push(i - w);
                if (y < h - 1) stack.Push(i + w);
            }

            bool Icon(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && bright[y * w + x] && !frame[y * w + x];

            var outData = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool on = Icon(x, y);
                    if (on && hollow)
                        on = !(Icon(x - 1, y) && Icon(x + 1, y) && Icon(x, y - 1) && Icon(x, y + 1));
                    outData[y * w + x] = on ? Color.White : Color.Transparent;
                }
            }
            var tex = new Texture2D(gd, w, h);
            tex.SetData(outData);
            return tex;
        }

        /// <summary>Keeps only the bright line art of the movement pad and finds each of its 3x3 cells' icon bounds.</summary>
        static (Texture2D, Rectangle?[]) ExtractPad(GraphicsDevice gd, Texture2D src)
        {
            int w = src.Width, h = src.Height;
            var data = new Color[w * h];
            src.GetData(data);
            var outData = new Color[w * h];
            for (int i = 0; i < data.Length; i++)
            {
                float l = Lum(data[i]);
                float a = MathHelper.Clamp((l - 0.45f) / 0.4f, 0f, 1f);
                byte v = (byte)(a * 255);
                outData[i] = new Color(v, v, v, v);
            }

            var cells = new Rectangle?[9];
            for (int c = 0; c < 9; c++)
            {
                int x0 = (c % 3) * w / 3, x1 = (c % 3 + 1) * w / 3;
                int y0 = (c / 3) * h / 3, y1 = (c / 3 + 1) * h / 3;
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                        if (outData[y * w + x].A > 0)
                        {
                            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                        }
                if (maxX >= 0) cells[c] = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
            }

            var tex = new Texture2D(gd, w, h);
            tex.SetData(outData);
            return (tex, cells);
        }

        /// <summary>
        /// Two-ring pixel border that follows the orb's own silhouette: a dark ring hugging the orb, then a lit ring
        /// bevelled lighter at the top-left and darker at the bottom-right.
        /// </summary>
        static Texture2D BuildOrbBorder(GraphicsDevice gd, Texture2D orb)
        {
            var src = new Color[orb.Width * orb.Height];
            orb.GetData(src);
            int n = OrbGrid + OrbPad * 2;
            var mask = new int[n, n];   // 1 = orb, 2 = inner ring, 3 = outer ring
            for (int gy = 0; gy < OrbGrid; gy++)
                for (int gx = 0; gx < OrbGrid; gx++)
                {
                    int sx = (gx * orb.Width + orb.Width / 2 / OrbGrid) / OrbGrid;
                    int sy = (gy * orb.Height + orb.Height / 2 / OrbGrid) / OrbGrid;
                    if (src[sy * orb.Width + sx].A > 0) mask[gx + OrbPad, gy + OrbPad] = 1;
                }
            for (int ring = 2; ring <= 3; ring++)
            {
                var next = (int[,])mask.Clone();
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        if (mask[x, y] != 0) continue;
                        bool touch = false;
                        for (int dy = -1; dy <= 1 && !touch; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (Math.Abs(dx) + Math.Abs(dy) != 1) continue;   // 4-neighbours keep it chunky
                                int x2 = x + dx, y2 = y + dy;
                                if (x2 >= 0 && y2 >= 0 && x2 < n && y2 < n && mask[x2, y2] != 0) { touch = true; break; }
                            }
                        if (touch) next[x, y] = ring;
                    }
                mask = next;
            }

            Color dark = new Color(8, 8, 12);
            Color lit = new Color(150, 146, 172), hi = UITheme.Edge, lo = UITheme.EdgeDim;
            int size = n * OrbCell;
            var data = new Color[size * size];
            float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color col = Color.Transparent;
                    if (mask[x, y] == 2) col = dark;
                    else if (mask[x, y] == 3)
                    {
                        float diag = ((x - c) + (y - c)) / n;   // negative toward top-left
                        col = diag < -0.2f ? hi : diag > 0.2f ? lo : lit;
                    }
                    for (int py = 0; py < OrbCell; py++)
                        for (int px = 0; px < OrbCell; px++)
                            data[(y * OrbCell + py) * size + x * OrbCell + px] = col;
                }
            var tex = new Texture2D(gd, size, size);
            tex.SetData(data);
            return tex;
        }
    }
}
