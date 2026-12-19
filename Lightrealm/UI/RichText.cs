using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class RichText
    {
        [Flags]
        public enum Fx { None = 0, Wave = 1, Shake = 2, Wobble = 4, Bounce = 8, Pulse = 16, Rainbow = 32, Flicker = 64 }

        public struct Run { public string Text; public Color? Color; public Fx Fx; }

        static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static float Time => (float)Clock.Elapsed.TotalSeconds;

        static readonly Dictionary<string, Fx> FxNames = new()
        {
            ["wave"] = Fx.Wave, ["shake"] = Fx.Shake, ["wobble"] = Fx.Wobble, ["bounce"] = Fx.Bounce,
            ["pulse"] = Fx.Pulse, ["rainbow"] = Fx.Rainbow, ["flicker"] = Fx.Flicker,
        };

        static Color? NamedColor(string n)
        {
            switch (n)
            {
                case "gold": return UITheme.Divine;
                case "red": return UITheme.Danger;
                case "green": return UITheme.Success;
                case "blue": return UITheme.Lore;
                case "violet": return UITheme.Accent;
                case "pink": return UITheme.Social;
                case "orange": return UITheme.Combat;
                case "teal": return UITheme.Tech;
                case "gray": case "grey": return UITheme.TextMuted;
                case "white": return UITheme.Text;
                case "ally": return UITheme.Ally;
                case "yellow": return UITheme.Notice;
            }
            if (n.Length == 7 && n[0] == '#' && int.TryParse(n.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out int v))
            {
                return new Color((v >> 16) & 255, (v >> 8) & 255, v & 255);
            }
            return null;
        }

        static bool IsTag(string inner) => inner == "/" || (inner.StartsWith("/") && IsTag(inner.Substring(1))) || FxNames.ContainsKey(inner) || NamedColor(inner) != null;

        public static bool HasMarkup(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('[') < 0)
            {
                return false;
            }
            for (int i = s.IndexOf('['); i >= 0; i = s.IndexOf('[', i + 1))
            {
                int j = s.IndexOf(']', i + 1);
                if (j > i && IsTag(s.Substring(i + 1, j - i - 1).ToLowerInvariant()))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<Run> Parse(string s)
        {
            var runs = new List<Run>();
            var stack = new List<(string name, Color? col, Fx fx)>();
            var sb = new StringBuilder();
            Color? Col()
            {
                for (int k = stack.Count - 1; k >= 0; k--)
                {
                    if (stack[k].col != null)
                    {
                        return stack[k].col;
                    }
                }
                return null;
            }
            Fx Effects() { Fx f = Fx.None; foreach (var t in stack) f |= t.fx; return f; }
            void Flush()
            {
                if (sb.Length > 0)
                {
                    runs.Add(new Run { Text = sb.ToString(), Color = Col(), Fx = Effects() });
                    sb.Clear();
                }
            }
            s ??= "";
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '[')
                {
                    int j = s.IndexOf(']', i + 1);
                    if (j > i)
                    {
                        string inner = s.Substring(i + 1, j - i - 1).Trim().ToLowerInvariant();
                        if (inner == "/" || (inner.StartsWith("/") && IsTag(inner.Substring(1))))
                        {
                            Flush();
                            string name = inner.Substring(1);
                            int k = name == "" ? stack.Count - 1 : stack.FindLastIndex(t => t.name == name);
                            if (k >= 0)
                            {
                                stack.RemoveAt(k);
                            }
                            i = j; continue;
                        }
                        if (FxNames.TryGetValue(inner, out var fx))
                        {
                            Flush();
                            stack.Add((inner, null, fx));
                            i = j;
                            continue;
                        }
                        var c = NamedColor(inner);
                        if (c != null)
                        {
                            Flush();
                            stack.Add((inner, c, Fx.None));
                            i = j;
                            continue;
                        }
                    }
                }
                sb.Append(s[i]);
            }
            Flush();
            return runs;
        }

        // the text without its tags (for logs, saves, measuring)
        public static string Strip(string s) => HasMarkup(s) ? string.Concat(Parse(s).Select(r => r.Text)) : (s ?? "");

        // Draws the text from
        public static float Draw(SpriteBatch sb, SpriteFont f, string markup, Vector2 pos, Color baseColor, float maxWidth = float.MaxValue, float lineHeight = 0, float alpha = 1f)
        {
            if (lineHeight <= 0)
            {
                lineHeight = f.LineSpacing;
            }
            // pieces: words and spaces, each keeping its run's style; a word may span runs ("Name's")
            var pieces = new List<(string text, Run style, bool space)>();
            foreach (var r in Parse(markup))
            {
                int i = 0;
                while (i < r.Text.Length)
                {
                    if (r.Text[i] == '\n')
                    {
                        pieces.Add(("\n", r, true));
                        i++;
                        continue;
                    }
                    bool sp = r.Text[i] == ' ';
                    int j = i;
                    while (j < r.Text.Length && r.Text[j] != '\n' && (r.Text[j] == ' ') == sp) j++;
                    pieces.Add((r.Text.Substring(i, j - i), r, sp));
                    i = j;
                }
            }
            float x = pos.X, y = pos.Y;
            int glyph = 0;
            float t = Time;
            for (int p = 0; p < pieces.Count; p++)
            {
                var pc = pieces[p];
                if (pc.text == "\n")
                {
                    x = pos.X;
                    y += lineHeight;
                    continue;
                }
                if (pc.space)
                {
                    if (x > pos.X)
                    {
                        x += f.MeasureString(Loc.Show(pc.text)).X;
                    }
                    continue;
                }
                // the whole word (consecutive non-space pieces) wraps together
                int end = p; float w = 0;
                while (end < pieces.Count && !pieces[end].space) { w += f.MeasureString(Loc.Show(pieces[end].text)).X; end++; }
                if (x > pos.X && x + w > pos.X + maxWidth)
                {
                    x = pos.X;
                    y += lineHeight;
                }
                for (int q = p; q < end; q++)
                {
                    var s = pieces[q];
                    Color col = (s.style.Color ?? baseColor);
                    if (s.style.Fx == Fx.None)
                    {
                        sb.DrawString(f, Loc.Show(s.text), new Vector2(x, y), col * alpha);
                        glyph += s.text.Length;
                    }
                    else
                    {
                        DrawAnimated(sb, f, s.text, new Vector2(x, y), col, s.style.Fx, ref glyph, t, alpha);
                    }
                    x += f.MeasureString(Loc.Show(s.text)).X;
                }
                p = end - 1;
            }
            return y - pos.Y + lineHeight;
        }

        public static void DrawLine(SpriteBatch sb, SpriteFont f, string text, Vector2 pos, Color color)
        {
            if (HasMarkup(text))
            {
                Draw(sb, f, text, pos, color);
            }
            else
            {
                sb.DrawString(f, Loc.Show(text ?? ""), pos, color);
            }
        }

        static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 32767.5f - 1f;   // -1..1
            }
        }

        static void DrawAnimated(SpriteBatch sb, SpriteFont f, string text, Vector2 at, Color col, Fx fx, ref int glyph, float t, float alpha)
        {
            for (int i = 0; i < text.Length; i++, glyph++)
            {
                char ch = text[i];
                float cx = f.MeasureString(Loc.Show(text.Substring(0, i))).X;
                var size = f.MeasureString(Loc.Show(ch.ToString()));
                Vector2 off = Vector2.Zero; float rot = 0, scale = 1, a = alpha;
                Color c = col;
                if ((fx & Fx.Wave) != 0)
                {
                    off.Y += (float)Math.Sin(t * 5 + glyph * 0.45f) * 4f;
                }
                if ((fx & Fx.Bounce) != 0)
                {
                    off.Y -= Math.Abs((float)Math.Sin(t * 4 + glyph * 0.25f)) * 7f;
                }
                if ((fx & Fx.Shake) != 0)
                {
                    int tick = (int)(t * 20);
                    off += new Vector2(Hash(glyph, tick), Hash(glyph + 977, tick)) * 2f;
                }
                if ((fx & Fx.Wobble) != 0)
                {
                    rot = (float)Math.Sin(t * 6 + glyph * 0.8f) * 0.18f;
                }
                if ((fx & Fx.Pulse) != 0)
                {
                    float k = (float)Math.Sin(t * 4);
                    scale = 1f + 0.08f * k;
                    c = Color.Lerp(c, Color.White, 0.25f * (k + 1) / 2);
                }
                if ((fx & Fx.Rainbow) != 0)
                {
                    float h = ((t * 0.35f + glyph * 0.06f) % 1f + 1f) % 1f;
                    float r = Math.Abs(h * 6 - 3) - 1, g = 2 - Math.Abs(h * 6 - 2), b = 2 - Math.Abs(h * 6 - 4);
                    r = MathHelper.Clamp(r, 0, 1);
                    g = MathHelper.Clamp(g, 0, 1);
                    b = MathHelper.Clamp(b, 0, 1);
                    c = new Color(((r - 1) * 0.55f + 1) * 1f, ((g - 1) * 0.55f + 1) * 1f, ((b - 1) * 0.55f + 1) * 1f);
                }
                if ((fx & Fx.Flicker) != 0)
                {
                    float n = Hash(glyph * 31, (int)(t * 12));
                    a *= n > 0.75f ? 0.35f : 0.85f + 0.15f * n;
                }
                var origin = size / 2;
                sb.DrawString(f, Loc.Show(ch.ToString()), at + new Vector2(cx, 0) + origin + off, c * a, rot, origin, scale, SpriteEffects.None, 0f);
            }
        }
    }
}
