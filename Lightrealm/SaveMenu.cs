using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// The Load Game screen's save list: a scrollable panel of saves (newest first) beside a details panel for the
    /// selected one. The list used to be one long column from the top of the screen, so with many saves it ran under the
    /// buttons and off the screen; it also re-read every save folder from disk twice a frame. Entries are cached here.
    /// </summary>
    public static class SaveMenu
    {
        public sealed class Entry
        {
            public string Path;
            public string Name;
            public bool VersionOk;
            public string Problem;          // why it can't be loaded, if it can't
            public DateTime LastWritten;
        }

        public static int Cursor;           // index into Entries
        static int _scroll;                 // first visible row
        static List<Entry> _entries = new List<Entry>();
        static DateTime _builtAt = DateTime.MinValue;

        // layout (virtual 2560x1440)
        public static readonly Rectangle ListPanel = new Rectangle(560, 170, 1880, 1150);
        static readonly Rectangle DetailPanel = new Rectangle(120, 170, 400, 690);
        const int RowH = 44, ListTop = 70;
        static int VisibleRows => (ListPanel.Height - ListTop - 30) / RowH;

        static string SavesRoot => Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData");

        public static IReadOnlyList<Entry> Entries
        {
            get
            {
                if ((DateTime.Now - _builtAt).TotalSeconds > 2) Refresh();
                return _entries;
            }
        }

        public static Entry Selected => Entries.Count == 0 ? null : Entries[Math.Clamp(Cursor, 0, Entries.Count - 1)];

        /// <summary>Re-reads the saves folder (on opening the screen, after a delete, and every couple of seconds).</summary>
        public static void Refresh()
        {
            _builtAt = DateTime.Now;
            var list = new List<Entry>();
            try
            {
                if (Directory.Exists(SavesRoot))
                {
                    foreach (string d in Directory.GetDirectories(SavesRoot))
                    {
                        string name = d.Split('/', '\\').Last();
                        if (name.Equals("crashreports", StringComparison.OrdinalIgnoreCase)) continue;
                        if (name.EndsWith("_incomplete") || name.EndsWith("_backup")) continue;   // a save in progress / its safety copy

                        var e = new Entry { Path = d, Name = name, LastWritten = Directory.GetLastWriteTime(d) };
                        string versionFile = Path.Combine(d, "version.txt");
                        if (File.Exists(versionFile))
                        {
                            var vt = File.GetLastWriteTime(versionFile);   // written with every save; folder times can lag behind renames
                            if (vt > e.LastWritten) e.LastWritten = vt;
                            string v = File.ReadLines(versionFile).FirstOrDefault();
                            e.VersionOk = v == Game1.Version;
                            if (!e.VersionOk) e.Problem = $"Made with version {v}; this is {Game1.Version}";
                        }
                        else e.Problem = "No version file (the save never finished)";
                        list.Add(e);
                    }
                }
            }
            catch (Exception ex) { Console.WriteLine("Couldn't list saves: " + ex.Message); }

            // keep the same save selected across a refresh if it's still there
            string keep = (_entries.Count > 0 && Cursor >= 0 && Cursor < _entries.Count) ? _entries[Cursor].Path : null;
            _entries = list.OrderByDescending(e => e.LastWritten).ToList();
            int idx = keep == null ? -1 : _entries.FindIndex(e => e.Path == keep);
            Cursor = idx >= 0 ? idx : Math.Clamp(Cursor, 0, Math.Max(0, _entries.Count - 1));
            ClampScroll();
        }

        public static void Open()
        {
            Cursor = 0;
            _scroll = 0;
            Refresh();
        }

        static void ClampScroll()
        {
            int max = Math.Max(0, _entries.Count - VisibleRows);
            if (Cursor < _scroll) _scroll = Cursor;
            if (Cursor >= _scroll + VisibleRows) _scroll = Cursor - VisibleRows + 1;
            _scroll = Math.Clamp(_scroll, 0, max);
        }

        static Rectangle RowRect(int visibleRow) =>
            new Rectangle(ListPanel.X + 24, ListPanel.Y + ListTop + visibleRow * RowH, ListPanel.Width - 72, RowH - 4);

        /// <summary>Mouse/keyboard for the list. Returns true when a save was double-clicked (load it).</summary>
        public static bool Update(Point mouse, MouseState cur, MouseState prev, List<Keys> newKeys)
        {
            var entries = Entries;
            if (entries.Count == 0) return false;

            // wheel scrolls the list (not the selection)
            int wheel = cur.ScrollWheelValue - prev.ScrollWheelValue;
            if (wheel != 0 && ListPanel.Contains(mouse))
                _scroll = Math.Clamp(_scroll - Math.Sign(wheel) * 3, 0, Math.Max(0, entries.Count - VisibleRows));

            int before = Cursor;
            if (newKeys.Contains(Keys.Down)) Cursor++;
            if (newKeys.Contains(Keys.Up)) Cursor--;
            if (newKeys.Contains(Keys.PageDown)) Cursor += VisibleRows;
            if (newKeys.Contains(Keys.PageUp)) Cursor -= VisibleRows;
            if (newKeys.Contains(Keys.Home)) Cursor = 0;
            if (newKeys.Contains(Keys.End)) Cursor = entries.Count - 1;
            Cursor = Math.Clamp(Cursor, 0, entries.Count - 1);
            if (Cursor != before) ClampScroll();

            bool click = cur.LeftButton == ButtonState.Pressed && prev.LeftButton == ButtonState.Released;
            if (click)
            {
                for (int r = 0; r < VisibleRows && _scroll + r < entries.Count; r++)
                {
                    if (!RowRect(r).Contains(mouse)) continue;
                    int idx = _scroll + r;
                    bool again = idx == Cursor && (DateTime.Now - _lastClick).TotalMilliseconds < 400;
                    Cursor = idx;
                    _lastClick = DateTime.Now;
                    return again && entries[idx].VersionOk;
                }

                // click on the scrollbar track jumps there
                var track = Track();
                if (track.Contains(mouse) && entries.Count > VisibleRows)
                {
                    float f = (mouse.Y - track.Y) / (float)track.Height;
                    _scroll = Math.Clamp((int)(f * entries.Count) - VisibleRows / 2, 0, entries.Count - VisibleRows);
                }
            }
            return false;
        }
        static DateTime _lastClick = DateTime.MinValue;

        static Rectangle Track() => new Rectangle(ListPanel.Right - 36, ListPanel.Y + ListTop, 14, VisibleRows * RowH - 4);

        public static void Draw(SpriteBatch sb, Point mouse, string loadError)
        {
            var font = UITheme.Small;
            var big = UITheme.Large;
            var entries = Entries;

            if (entries.Count == 0)
            {
                UITheme.Panel(sb, ListPanel, "Saved Worlds", false);
                sb.DrawString(big, "You have no saved worlds yet. Start a new game to make one.", new Vector2(ListPanel.X + 40, ListPanel.Y + 90), UITheme.TextMuted);
                return;
            }

            UITheme.Panel(sb, ListPanel, $"Saved Worlds ({entries.Count})", false);
            string hint = "Click to select, double-click to play.  Scroll, arrow keys or Page Up / Page Down to move.";
            sb.DrawString(font, hint, new Vector2(ListPanel.X + 28, ListPanel.Y + 38), UITheme.TextFaint);

            for (int r = 0; r < VisibleRows && _scroll + r < entries.Count; r++)
            {
                var e = entries[_scroll + r];
                var rect = RowRect(r);
                bool sel = _scroll + r == Cursor;
                bool hov = rect.Contains(mouse);
                if (sel) UITheme.Fill(sb, rect, UITheme.Accent * 0.22f);
                else if (hov) UITheme.Fill(sb, rect, UITheme.Accent * 0.10f);
                else if (r % 2 == 1) UITheme.Fill(sb, rect, Color.White * 0.03f);

                Color c = e.VersionOk ? (sel ? UITheme.Text : UITheme.Text * 0.9f) : UITheme.TextFaint;
                string date = e.LastWritten.ToString("MMM d, yyyy  h:mm tt");
                float dateW = font.MeasureString(date).X;
                string name = Fit(big, e.Name, rect.Width - dateW - 70);
                sb.DrawString(big, name, new Vector2(rect.X + 14, rect.Y + (rect.Height - big.LineSpacing) / 2f + 2), c);
                sb.DrawString(font, date, new Vector2(rect.Right - dateW - 14, rect.Y + (rect.Height - font.LineSpacing) / 2f + 2), e.VersionOk ? UITheme.TextMuted : UITheme.TextFaint);
            }

            // scrollbar
            if (entries.Count > VisibleRows)
            {
                var track = Track();
                UITheme.Fill(sb, track, Color.White * 0.06f);
                float frac = VisibleRows / (float)entries.Count;
                int thumbH = Math.Max(30, (int)(track.Height * frac));
                int thumbY = track.Y + (int)((track.Height - thumbH) * (_scroll / (float)Math.Max(1, entries.Count - VisibleRows)));
                UITheme.Fill(sb, new Rectangle(track.X, thumbY, track.Width, thumbH), UITheme.Accent * 0.6f);
            }

            // details of the selected save
            var s = Selected;
            UITheme.Panel(sb, DetailPanel, "Selected", false);
            float y = DetailPanel.Y + 70;
            foreach (var line in UITheme.Wrap(font, s.Name, DetailPanel.Width - 48))
            {
                sb.DrawString(font, line, new Vector2(DetailPanel.X + 24, y), UITheme.Text);
                y += font.LineSpacing + 2;
            }
            y += 14;
            sb.DrawString(font, "Last saved " + s.LastWritten.ToString("MMM d, yyyy h:mm tt"), new Vector2(DetailPanel.X + 24, y), UITheme.TextMuted);
            y += font.LineSpacing + 14;
            if (s.Problem != null)
            {
                foreach (var line in UITheme.Wrap(font, s.Problem + ". It can't be loaded.", DetailPanel.Width - 48))
                {
                    sb.DrawString(font, line, new Vector2(DetailPanel.X + 24, y), UITheme.Danger);
                    y += font.LineSpacing + 2;
                }
                y += 10;
            }
            if (s.Name.StartsWith("The Continent") && s.VersionOk)
            {
                foreach (var line in UITheme.Wrap(font, "This world was saved after your previous character died. Click Play to start a new character in it.", DetailPanel.Width - 48))
                {
                    sb.DrawString(font, line, new Vector2(DetailPanel.X + 24, y), UITheme.Lore);
                    y += font.LineSpacing + 2;
                }
                y += 10;
            }
            if (loadError != null)
            {
                foreach (var line in UITheme.Wrap(font, "That save couldn't be loaded: " + loadError, DetailPanel.Width - 48))
                {
                    sb.DrawString(font, line, new Vector2(DetailPanel.X + 24, y), UITheme.Danger);
                    y += font.LineSpacing + 2;
                }
            }
        }

        static string Fit(SpriteFont f, string s, float width)
        {
            if (f.MeasureString(s).X <= width) return s;
            while (s.Length > 1 && f.MeasureString(s + "...").X > width) s = s.Substring(0, s.Length - 1);
            return s + "...";
        }
    }
}
