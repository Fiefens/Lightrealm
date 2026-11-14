using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// One visual language for every panel, button, tab and label in the game.
    /// Everything here is generated in code at load time, so no baked GUI textures are needed:
    /// panels are drawn with a single nine-slice frame and their titles are real text.
    /// To restyle the whole UI, change the palette below or the frame pattern in BuildPanelTexture.
    /// </summary>
    public static class UITheme
    {
        // ---------------------------------------------------------------------
        // Palette. Every UI colour in the game should come from here.
        // ---------------------------------------------------------------------
        public static readonly Color PanelFill = new Color(10, 10, 15, 238);
        public static readonly Color PanelFillSolid = new Color(10, 10, 15);
        public static readonly Color TabFill = new Color(18, 17, 26, 250);
        public static readonly Color Edge = new Color(216, 213, 228);
        public static readonly Color EdgeDim = new Color(78, 75, 96);
        public static readonly Color Accent = new Color(186, 164, 255);   // soft violet: hover, selection, the "Lightrealm" colour
        public static readonly Color AccentDim = new Color(96, 82, 150);

        public static readonly Color Text = new Color(232, 230, 238);
        public static readonly Color TextMuted = new Color(146, 143, 162);
        public static readonly Color TextFaint = new Color(96, 94, 110);

        // Semantic message colours. Old ad-hoc colours are snapped onto these (see MapTextColor).
        public static readonly Color Notice = new Color(250, 212, 72);   // warnings, "you can't do that"
        public static readonly Color Danger = new Color(242, 62, 54);     // damage, death, failure
        public static readonly Color Combat = new Color(248, 140, 48);    // combat events, physical happenings
        public static readonly Color Success = new Color(98, 226, 88);  // your actions succeeding
        public static readonly Color Arcane = new Color(176, 118, 255);   // magic, the strange
        public static readonly Color Event = new Color(242, 88, 212);    // story beats, quests, system events
        public static readonly Color Social = new Color(255, 148, 196);   // speech, feelings, relationships
        public static readonly Color Lore = new Color(104, 184, 255);     // descriptions, travel, knowledge
        public static readonly Color Tech = new Color(64, 228, 214);     // constructs, consoles, light
        public static readonly Color Divine = new Color(242, 190, 46);    // deities, legendary, rewards
        public static readonly Color Muted = new Color(140, 138, 152);    // quiet, ambient

        public static readonly Color Ally = new Color(132, 196, 240);
        public static readonly Color Hostile = Danger;
        public static readonly Color Neutral = new Color(160, 158, 172);

        // ---------------------------------------------------------------------
        // Generated textures
        // ---------------------------------------------------------------------
        public static Texture2D Pixel;
        public static Texture2D PanelTex;        // nine-slice source, pre-scaled
        public static Texture2D DiamondFill;     // solid diamond (64x64), soft edges
        public static Texture2D DiamondRing;     // outlined diamond (64x64)
        public static Texture2D DiamondGlow;     // radial-ish soft diamond, for glows and particles
        public static Texture2D Disc;            // soft filled circle (128x128) for wheel backgrounds

        /// <summary>Source pixels per corner of the nine-slice, and the pixel-art scale it is baked at.</summary>
        const int SliceSrc = 6;
        const int SliceScale = 3;
        public const int Corner = SliceSrc * SliceScale; // 18 screen px

        public static SpriteFont Small => Game1.BabyShibafont;
        public static SpriteFont Large => Game1.Shibafont;

        static bool _initialized;

        public static void Init(GraphicsDevice gd)
        {
            if (_initialized) return;
            _initialized = true;

            Pixel = new Texture2D(gd, 1, 1);
            Pixel.SetData(new[] { Color.White });

            PanelTex = BuildPanelTexture(gd);
            DiamondFill = BuildDiamond(gd, 64, filled: true, glow: false);
            DiamondRing = BuildDiamond(gd, 64, filled: false, glow: false);
            DiamondGlow = BuildDiamond(gd, 64, filled: true, glow: true);
            Disc = BuildDisc(gd, 128);
            BuildRings(gd);
        }

        // Frame pattern for one corner, outermost row/column first.
        // '.' transparent, 'E' bright edge, 'f' fill, 'd' dim inner line.
        static readonly string[] CornerPattern =
        {
            ".EEEEE",
            "Efffff",
            "Efdddd",
            "Efdfff",
            "Efdfff",
            "Efdfff",
        };

        static Texture2D BuildPanelTexture(GraphicsDevice gd)
        {
            // Source grid: corner(6) + 1 centre column + corner(6) = 13, then baked at SliceScale.
            int srcSize = SliceSrc * 2 + 1;
            char[,] grid = new char[srcSize, srcSize];

            for (int y = 0; y < srcSize; y++)
            {
                for (int x = 0; x < srcSize; x++)
                {
                    // Fold every pixel back onto the top-left corner pattern.
                    int fx = x < SliceSrc ? x : (x > SliceSrc ? srcSize - 1 - x : SliceSrc);
                    int fy = y < SliceSrc ? y : (y > SliceSrc ? srcSize - 1 - y : SliceSrc);

                    char c;
                    if (fx >= SliceSrc && fy >= SliceSrc) c = 'f';
                    else if (fx >= SliceSrc) c = CornerPattern[fy][SliceSrc - 1];
                    else if (fy >= SliceSrc) c = CornerPattern[SliceSrc - 1][fx];
                    else c = CornerPattern[fy][fx];
                    grid[x, y] = c;
                }
            }

            int size = srcSize * SliceScale;
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    char c = grid[x / SliceScale, y / SliceScale];
                    data[y * size + x] = c switch
                    {
                        'E' => Color.White,
                        'd' => new Color(EdgeDim.R, EdgeDim.G, EdgeDim.B, (byte)255),
                        'f' => new Color(255, 255, 255, 0), // marker: fill is drawn separately so it can be tinted/translucent
                        _ => Color.Transparent
                    };
                }
            }

            // Encode: we keep fill transparent in this texture and draw the fill with Pixel underneath.
            // Bright edge is white so it can be tinted with Edge/Accent at draw time; the dim line keeps its colour
            // by being drawn in a second texture pass below.
            var tex = new Texture2D(gd, size, size);
            // Premultiply for the default AlphaBlend state.
            for (int i = 0; i < data.Length; i++)
            {
                if (data[i].A == 0) data[i] = Color.Transparent;
            }
            tex.SetData(data);
            return tex;
        }

        static Texture2D BuildDiamond(GraphicsDevice gd, int size, bool filled, bool glow)
        {
            var data = new Color[size * size];
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Manhattan distance gives a diamond; normalise so the tips touch the edges.
                    float d = (Math.Abs(x - c) + Math.Abs(y - c)) / c; // 0 centre, 1 edge
                    float a;
                    if (glow)
                    {
                        a = MathHelper.Clamp(1f - d, 0f, 1f);
                        a = a * a;
                    }
                    else if (filled)
                    {
                        a = MathHelper.Clamp((1f - d) * c * 0.9f, 0f, 1f); // ~1px soft edge
                    }
                    else
                    {
                        float ring = 1f - Math.Abs(d - 0.86f) / 0.12f;
                        a = MathHelper.Clamp(ring * 2f, 0f, 1f);
                    }
                    byte v = (byte)(255 * a);
                    data[y * size + x] = new Color(v, v, v, v); // premultiplied white
                }
            }
            var tex = new Texture2D(gd, size, size);
            tex.SetData(data);
            return tex;
        }

        static Texture2D BuildDisc(GraphicsDevice gd, int size)
        {
            var data = new Color[size * size];
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    float a = MathHelper.Clamp((1f - d) * 3f, 0f, 1f);
                    byte v = (byte)(255 * a);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }
            var tex = new Texture2D(gd, size, size);
            tex.SetData(data);
            return tex;
        }

        // ---------------------------------------------------------------------
        // Primitives
        // ---------------------------------------------------------------------
        public static void Fill(SpriteBatch sb, Rectangle r, Color c) => sb.Draw(Pixel, r, c);

        public static void Outline(SpriteBatch sb, Rectangle r, Color c, int t = 2)
        {
            sb.Draw(Pixel, new Rectangle(r.X, r.Y, r.Width, t), c);
            sb.Draw(Pixel, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            sb.Draw(Pixel, new Rectangle(r.X, r.Y, t, r.Height), c);
            sb.Draw(Pixel, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }

        public static void Line(SpriteBatch sb, Vector2 a, Vector2 b, Color c, float thickness = 2f)
        {
            Vector2 d = b - a;
            float len = d.Length();
            if (len < 0.5f) return;
            float ang = (float)Math.Atan2(d.Y, d.X);
            sb.Draw(Pixel, a, null, c, ang, new Vector2(0, 0.5f), new Vector2(len, thickness), SpriteEffects.None, 0f);
        }

        /// <summary>Outline of a five-pointed star (line art, matching the other HUD icons).</summary>
        public static void Star(SpriteBatch sb, Vector2 center, float radius, Color c, float thickness = 3f)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = i % 2 == 0 ? radius : radius * 0.42f;
                float a = -MathHelper.PiOver2 + i * MathHelper.Pi / 5f;
                pts[i] = center + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * r;
            }
            for (int i = 0; i < 10; i++) Line(sb, pts[i], pts[(i + 1) % 10], c, thickness);
        }

        /// <summary>Axis-aligned diamond centred on <paramref name="center"/>.</summary>
        public static void Diamond(SpriteBatch sb, Vector2 center, float width, float height, Color c, bool ring = false)
        {
            var tex = ring ? DiamondRing : DiamondFill;
            sb.Draw(tex, new Rectangle((int)(center.X - width / 2f), (int)(center.Y - height / 2f), (int)Math.Max(1, width), (int)Math.Max(1, height)), c);
        }

        public static void Diamond(SpriteBatch sb, Vector2 center, float size, Color c, bool ring = false) => Diamond(sb, center, size, size, c, ring);

        // Hollow diamonds with a constant pixel stroke, pre-rendered at several sizes so the outline stays crisp.
        static readonly int[] RingSizes = { 8, 12, 16, 22, 30, 40, 54, 72, 96, 128, 172, 230 };
        static Texture2D[] _rings;

        static void BuildRings(GraphicsDevice gd)
        {
            _rings = new Texture2D[RingSizes.Length];
            for (int i = 0; i < RingSizes.Length; i++)
            {
                int size = RingSizes[i];
                int stroke = Math.Max(2, (int)Math.Round(size / 15f));
                var data = new Color[size * size];
                float c = (size - 1) / 2f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Math.Abs(x - c) + Math.Abs(y - c); // diamond "radius" in pixels
                        bool on = d <= c + 0.5f && d >= c + 0.5f - stroke * 1.41f;
                        data[y * size + x] = on ? Color.White : Color.Transparent;
                    }
                _rings[i] = new Texture2D(gd, size, size);
                _rings[i].SetData(data);
            }
        }

        /// <summary>Hollow diamond of roughly <paramref name="size"/> pixels, with an outline that stays a few pixels thick.</summary>
        public static void Ring(SpriteBatch sb, Vector2 center, float size, Color c)
        {
            int idx = 0;
            while (idx < RingSizes.Length - 1 && RingSizes[idx] < size) idx++;
            int s = (int)Math.Max(2, size);
            sb.Draw(_rings[idx], new Rectangle((int)(center.X - s / 2f), (int)(center.Y - s / 2f), s, s), c);
        }

        /// <summary>Hollow diamond stretched to a width and height (rain streaks, flat clouds).</summary>
        public static void Ring(SpriteBatch sb, Vector2 center, float w, float h, Color c)
        {
            float size = Math.Max(w, h);
            int idx = 0;
            while (idx < RingSizes.Length - 1 && RingSizes[idx] < size) idx++;
            sb.Draw(_rings[idx], new Rectangle((int)(center.X - w / 2f), (int)(center.Y - h / 2f), (int)Math.Max(2, w), (int)Math.Max(2, h)), c);
        }

        // ---------------------------------------------------------------------
        // Nine-slice panel
        // ---------------------------------------------------------------------
        /// <summary>
        /// Draws a framed panel. All panels in the game go through here so they share one look.
        /// </summary>
        public static void Panel(SpriteBatch sb, Rectangle r, string title = null, bool centeredTitle = false, Color? edge = null, Color? fill = null)
        {
            if (r.Width <= 0 || r.Height <= 0) return;

            Color edgeColor = edge ?? Edge;
            Color fillColor = fill ?? PanelFill;

            // Fill sits one source pixel inside the outer edge so the notched corners stay crisp.
            int inset = SliceScale;
            Fill(sb, new Rectangle(r.X + inset, r.Y + inset, r.Width - inset * 2, r.Height - inset * 2), fillColor);

            NineSlice(sb, PanelTex, r, edgeColor);

            if (!string.IsNullOrEmpty(title))
                Title(sb, r, title, centeredTitle);
        }

        static void NineSlice(SpriteBatch sb, Texture2D tex, Rectangle r, Color tint)
        {
            int c = Corner;
            int texSize = tex.Width;
            int mid = texSize - c * 2; // width of the stretchable centre strip in the texture

            int w = Math.Max(r.Width, c * 2);
            int h = Math.Max(r.Height, c * 2);
            int innerW = w - c * 2;
            int innerH = h - c * 2;

            // corners
            sb.Draw(tex, new Rectangle(r.X, r.Y, c, c), new Rectangle(0, 0, c, c), tint);
            sb.Draw(tex, new Rectangle(r.X + w - c, r.Y, c, c), new Rectangle(texSize - c, 0, c, c), tint);
            sb.Draw(tex, new Rectangle(r.X, r.Y + h - c, c, c), new Rectangle(0, texSize - c, c, c), tint);
            sb.Draw(tex, new Rectangle(r.X + w - c, r.Y + h - c, c, c), new Rectangle(texSize - c, texSize - c, c, c), tint);

            // edges (stretched along their length only)
            if (innerW > 0)
            {
                sb.Draw(tex, new Rectangle(r.X + c, r.Y, innerW, c), new Rectangle(c, 0, mid, c), tint);
                sb.Draw(tex, new Rectangle(r.X + c, r.Y + h - c, innerW, c), new Rectangle(c, texSize - c, mid, c), tint);
            }
            if (innerH > 0)
            {
                sb.Draw(tex, new Rectangle(r.X, r.Y + c, c, innerH), new Rectangle(0, c, c, mid), tint);
                sb.Draw(tex, new Rectangle(r.X + w - c, r.Y + c, c, innerH), new Rectangle(texSize - c, c, c, mid), tint);
            }
        }

        public const int TitleHeight = 44;

        /// <summary>A title plate that straddles the top edge of a panel.</summary>
        public static void Title(SpriteBatch sb, Rectangle panel, string title, bool centered)
        {
            SpriteFont font = Large;
            string text = title.ToUpperInvariant();
            Vector2 size = MeasureSpaced(font, text, 3f);

            int plateW = (int)size.X + 64;
            int plateH = TitleHeight;
            int plateX = centered ? panel.Center.X - plateW / 2 : panel.X + 22;
            int plateY = panel.Y - plateH / 2 + 2;
            var plate = new Rectangle(plateX, plateY, plateW, plateH);

            Fill(sb, new Rectangle(plate.X + SliceScale, plate.Y + SliceScale, plate.Width - SliceScale * 2, plate.Height - SliceScale * 2), TabFill);
            NineSlice(sb, PanelTex, plate, Edge);

            Vector2 textPos = new Vector2(plate.X + 32, plate.Y + (plate.Height - size.Y) / 2f + 1);
            DrawSpaced(sb, font, text, textPos, Edge, 3f);

            // Small diamonds bracket the title, echoing the background motif.
            float cy = plate.Center.Y;
            Diamond(sb, new Vector2(plate.X + 16, cy), 10, Accent);
            Diamond(sb, new Vector2(plate.Right - 16, cy), 10, Accent);
        }

        public static Vector2 MeasureSpaced(SpriteFont font, string text, float spacing)
        {
            Vector2 s = font.MeasureString(text);
            return new Vector2(s.X + spacing * Math.Max(0, text.Length - 1), s.Y);
        }

        public static void DrawSpaced(SpriteBatch sb, SpriteFont font, string text, Vector2 pos, Color c, float spacing)
        {
            float x = pos.X;
            foreach (char ch in text)
            {
                string s = ch.ToString();
                sb.DrawString(font, s, new Vector2(x, pos.Y), c);
                x += font.MeasureString(s).X + spacing;
            }
        }

        /// <summary>Button in the shared style. Used by Button.cs and by new UI.</summary>
        public static void ButtonFrame(SpriteBatch sb, Rectangle r, bool hovered, bool pressed = false)
        {
            Color fill = pressed ? new Color(40, 34, 64, 245) : hovered ? new Color(30, 27, 46, 245) : new Color(16, 15, 23, 240);
            Panel(sb, r, null, false, hovered ? Accent : Edge, fill);
        }

        /// <summary>A muted line of placeholder text, used by panels that have nothing to show.</summary>
        public static void EmptyNote(SpriteBatch sb, Rectangle panel, string text)
        {
            Vector2 s = Small.MeasureString(text);
            sb.DrawString(Small, text, new Vector2(panel.Center.X - s.X / 2f, panel.Center.Y - s.Y / 2f), TextFaint);
        }

        public static List<string> Wrap(SpriteFont font, string text, float maxWidth)
        {
            var lines = new List<string>();
            foreach (string paragraph in text.Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string test = line.Length == 0 ? word : line + " " + word;
                    if (font.MeasureString(test).X > maxWidth && line.Length > 0)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else line = test;
                }
                lines.Add(line);
            }
            return lines;
        }

        public static void TextBlockCentered(SpriteBatch sb, SpriteFont font, string text, Rectangle area, Color c, int lineGap = 6)
        {
            var lines = Wrap(font, text, area.Width);
            float lineH = font.LineSpacing + lineGap;
            float y = area.Y;
            foreach (var l in lines)
            {
                Vector2 s = font.MeasureString(l);
                sb.DrawString(font, l, new Vector2(area.Center.X - s.X / 2f, y), c);
                y += lineH;
            }
        }

        // ---------------------------------------------------------------------
        // Text colour mapping
        // ---------------------------------------------------------------------
        static readonly Dictionary<uint, Color> _colorMap = BuildColorMap();

        static Dictionary<uint, Color> BuildColorMap()
        {
            var m = new Dictionary<uint, Color>();
            void Map(Color from, Color to) => m[from.PackedValue | 0xFF000000] = to;

            foreach (var c in new[] { Color.Yellow, Color.LightYellow, Color.PaleGoldenrod, Color.Khaki, Color.Gold }) Map(c, Notice);
            foreach (var c in new[] { Color.Red, Color.DarkRed, Color.OrangeRed, Color.Crimson, Color.Coral, Color.LightCoral, Color.Firebrick }) Map(c, Danger);
            foreach (var c in new[] { Color.Orange, Color.DarkOrange, Color.SandyBrown }) Map(c, Combat);
            foreach (var c in new[] { Color.Green, Color.LimeGreen, Color.Lime, Color.ForestGreen, Color.LightGreen, Color.SpringGreen, Color.PaleGreen, new Color(0, 255, 0), new Color(0, 255, 125) }) Map(c, Success);
            foreach (var c in new[] { Color.Purple, Color.MediumPurple, Color.DarkMagenta, Color.DarkViolet, Color.BlueViolet, Color.Violet }) Map(c, Arcane);
            foreach (var c in new[] { Color.Magenta, Color.HotPink, Color.DeepPink, Color.Fuchsia, new Color(255, 0, 254), new Color(255, 0, 255) }) Map(c, Event);
            foreach (var c in new[] { Color.Pink, Color.LightPink, Color.PaleVioletRed }) Map(c, Social);
            foreach (var c in new[] { Color.LightBlue, Color.SkyBlue, Color.LightSkyBlue, Color.AliceBlue, Color.LightCyan, Color.Blue, Color.CornflowerBlue, Color.LightSteelBlue }) Map(c, Lore);
            foreach (var c in new[] { Color.Cyan, Color.Aqua, Color.Aquamarine, Color.Turquoise, Color.MediumAquamarine }) Map(c, Tech);
            foreach (var c in new[] { Color.Goldenrod, Color.DarkGoldenrod }) Map(c, Divine);
            foreach (var c in new[] { Color.White, Color.WhiteSmoke, Color.Honeydew, Color.Snow, Color.Ivory }) Map(c, Text);
            foreach (var c in new[] { Color.Gray, Color.DarkGray, Color.DimGray, Color.LightGray, Color.Silver }) Map(c, Muted);
            return m;
        }

        static readonly (Color from, Color to)[] _fallbackAnchors =
        {
            (new Color(255, 255, 0), Notice), (new Color(255, 0, 0), Danger), (new Color(255, 140, 0), Combat),
            (new Color(0, 200, 0), Success), (new Color(140, 60, 200), Arcane), (new Color(255, 0, 200), Event),
            (new Color(255, 180, 200), Social), (new Color(120, 180, 255), Lore), (new Color(0, 230, 230), Tech),
            (new Color(210, 170, 40), Divine), (new Color(255, 255, 255), Text), (new Color(128, 128, 128), Muted),
            (new Color(40, 60, 255), Lore),
        };

        /// <summary>
        /// Snaps any message colour onto the semantic palette, so the whole game's text reads consistently
        /// without rewriting every call site. Known colours map exactly; anything else goes to the nearest anchor.
        /// </summary>
        public static Color MapTextColor(Color c)
        {
            uint key = c.PackedValue | 0xFF000000;
            if (_colorMap.TryGetValue(key, out var mapped)) return mapped;

            // Very dark colours are dimmed versions of a normal colour (e.g. "Color.Pink * 0.3f" for conversations
            // the player isn't part of). Map the full-brightness colour, then dim the result so the dimming survives.
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            if (max > 0 && max <= 90)
            {
                float k = 255f / max;
                var bright = new Color((int)Math.Min(255, c.R * k), (int)Math.Min(255, c.G * k), (int)Math.Min(255, c.B * k));
                var b = MapTextColor(bright);
                var dim = new Color((int)(b.R * 0.5f), (int)(b.G * 0.5f), (int)(b.B * 0.5f));
                _colorMap[key] = dim;
                return dim;
            }

            Color best = Text;
            float bestD = float.MaxValue;
            foreach (var (from, to) in _fallbackAnchors)
            {
                float dr = from.R - c.R, dg = from.G - c.G, db = from.B - c.B;
                float d = dr * dr * 0.3f + dg * dg * 0.59f + db * db * 0.11f;
                if (d < bestD) { bestD = d; best = to; }
            }
            _colorMap[key] = best;
            return best;
        }

        // ---------------------------------------------------------------------
        // Colour helpers
        // ---------------------------------------------------------------------
        public static Color Mute(Color c, float saturation, float value)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float grey = r * 0.3f + g * 0.59f + b * 0.11f;
            r = MathHelper.Lerp(grey, r, saturation) * value;
            g = MathHelper.Lerp(grey, g, saturation) * value;
            b = MathHelper.Lerp(grey, b, saturation) * value;
            return new Color(MathHelper.Clamp(r, 0, 1), MathHelper.Clamp(g, 0, 1), MathHelper.Clamp(b, 0, 1), c.A / 255f);
        }

        public static Color WithAlpha(Color c, float a) => c * a;
    }
}
