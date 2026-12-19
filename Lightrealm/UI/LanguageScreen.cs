using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class LanguageScreen
    {
        public const string State = "languageselect";

        public static readonly Button Back = new Button("Back##language", 100, 1300, 400, new List<string> { State }) { LocId = "language.back" };
        public static readonly Button ReloadFiles = new Button("Reload##language", 540, 1300, 400, new List<string> { State }) { LocId = "language.reload" };

        static List<LangInfo> _langs = new List<LangInfo>();
        static int _scroll;
        const int RowX = 780, RowW = 1000, RowH = 76, RowTop = 300, RowsShown = 11;

        public static void Open()
        {
            _langs = Loc.Scan();
            _scroll = 0;
        }

        static Rectangle RowRect(int i) => new Rectangle(RowX, RowTop + (i - _scroll) * (RowH + 8), RowW, RowH);

        public static void Update(Game1 g)
        {
            if (Back.Clicked() || g.KeysNewlyPressed.Contains(Keys.Escape))
            {
                Game1.SwitchState("mainscreen", false);
                return;
            }
            if (ReloadFiles.Clicked())
            {
                Loc.Reload();
                Open();
                return;
            }
            int wheel = Game1.currentMouseState.ScrollWheelValue - Game1.previousMouseState.ScrollWheelValue;
            if (wheel != 0)
            {
                _scroll = Math.Clamp(_scroll - Math.Sign(wheel), 0, Math.Max(0, _langs.Count - RowsShown));
            }

            bool click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed
                         && Game1.ClickUsedAt != Game1.UpdateNumber;
            if (!click)
            {
                return;
            }
            var m = Game1.ToVirtual(Game1.currentMouseState);
            for (int i = _scroll; i < Math.Min(_langs.Count, _scroll + RowsShown); i++)
            {
                if (!RowRect(i).Contains(m))
                {
                    continue;
                }
                Game1.ClickUsedAt = Game1.UpdateNumber;
                Game1.MenuSelect?.Play(Game1.SoundVolume / 100f, 0f, 0f);
                string language = _langs[i].Name;
                Loc.Load(language);
                g.SaveSettingsPublic();
                return;
            }
        }

        public static void Draw(SpriteBatch sb)
        {
            var title = Loc.T("language.title");
            var ts = Game1.Shibafont.MeasureString(title);
            sb.DrawString(Game1.Shibafont, title, new Vector2(1280 - ts.X / 2, 190), UITheme.Text);
            var m = Game1.ToVirtual(Game1.currentMouseState);
            for (int i = _scroll; i < Math.Min(_langs.Count, _scroll + RowsShown); i++)
            {
                var l = _langs[i];
                var r = RowRect(i);
                bool current = string.Equals(l.Name, Loc.Current, StringComparison.OrdinalIgnoreCase);
                bool hover = r.Contains(m);
                UITheme.ButtonFrame(sb, r, hover || current, current);
                sb.DrawString(Game1.Shibafont, l.NativeName, new Vector2(r.X + 24, r.Y + 10), current ? UITheme.Accent : UITheme.Text);
                if (!string.Equals(l.NativeName, l.Name, StringComparison.OrdinalIgnoreCase))
                {
                    sb.DrawString(Game1.BabyShibafont, l.Name, new Vector2(r.X + 24, r.Y + 44), UITheme.TextMuted);
                }
                string right = l.IsEnglish ? "" : Loc.T("language.coverage", ("percent", (int)Math.Floor(l.Coverage * 100)));
                if (!l.IsEnglish && l.Coverage < 1)
                {
                    right += "  " + Loc.T("language.incomplete");
                }
                if (current)
                {
                    right = (right.Length > 0 ? right + "   " : "") + Loc.T("language.current");
                }
                var rs = Game1.BabyShibafont.MeasureString(right);
                sb.DrawString(Game1.BabyShibafont, right, new Vector2(r.Right - 24 - rs.X, r.Y + (RowH - rs.Y) / 2), UITheme.TextMuted);
            }
            if (Loc.LastProblems.Count > 0)
            {
                string note = Loc.T("language.problems", ("count", Loc.LastProblems.Count));
                sb.DrawString(Game1.BabyShibafont, note, new Vector2(RowX, 1240), UITheme.Notice);
            }
        }

        // the globe icon (drawn, no asset)

        public static Texture2D MakeGlobe(GraphicsDevice gd, int size = 64)
        {
            var px = new Color[size * size];
            float c = (size - 1) / 2f, R = size * 0.42f, w = Math.Max(1.2f, size / 32f);
            float tilt = MathHelper.ToRadians(-18), ct = (float)Math.Cos(tilt), st = (float)Math.Sin(tilt);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    float a = Cover(Math.Abs(d - R), w);          // outline
                    if (d < R)
                    {
                        // globe-space coordinates (rotated by the tilt), normalised to the radius
                        float u = (dx * ct - dy * st) / R, v = (dx * st + dy * ct) / R;
                        float span = (float)Math.Sqrt(Math.Max(0, 1 - v * v));   // half-width of the latitude at v
                        foreach (float lat in new[] { 0f, -0.5f, 0.5f })
                            a = Math.Max(a, Cover(Math.Abs(v - lat - 0.12f * (1 - (u * u) / Math.Max(0.05f, 1 - lat * lat)) * (lat == 0 ? 1 : 0.6f)) * R, w * 0.85f));
                        foreach (float mer in new[] { 0f, -0.55f, 0.55f })
                            a = Math.Max(a, Cover(Math.Abs(u - mer * span) * R, w * 0.85f));
                    }
                    px[y * size + x] = Color.White * Math.Min(1f, a);
                }
            var tex = new Texture2D(gd, size, size);
            tex.SetData(px);
            return tex;
        }

        static float Cover(float dist, float halfWidth) => MathHelper.Clamp(halfWidth + 0.5f - dist, 0f, 1f);
    }
}
