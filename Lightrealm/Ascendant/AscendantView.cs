using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class AscendantView
    {
        enum Tab { Tile, Squads, Treasury, Act, War }

        static Tab _tab = Tab.Tile;
        static Party _party;                                   // the squad commands apply to
        static readonly HashSet<Architect> _picked = new HashSet<Architect>();
        static Architect _itemsFor;                            // associate whose items the Treasury shows
        static int _district;                                  // district index for Act/Build
        static string _targetAction;                           // an action waiting for a target from a list
        static readonly Dictionary<string, int> _scroll = new Dictionary<string, int>();
        static string _toast; static double _toastAt = -10;
        static readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        // Input captured in Update, consumed in Draw.
        static Point _mouse;
        static bool _click, _rclick;
        static int _wheel;
        static bool _clickUsed;

        const int ColX = 1890, ColW = 650;
        static readonly Rectangle MapArea = new Rectangle(0, 0, 1880, 1440);

        static World W => Game1.GameWorld;
        static Association A => Game1.GameWorld.GamePlayerAssociation;
        static SpriteFont F => UITheme.Small;

        static readonly Color[] SquadColors = { UITheme.Accent, UITheme.Lore, UITheme.Divine, UITheme.Tech, UITheme.Social, UITheme.Success, UITheme.Combat };
        static Color SquadColor(Party p) { int i = A.Parties.IndexOf(p); return SquadColors[(i < 0 ? 0 : i) % SquadColors.Length]; }

        // update

        public static void Update(Game1 game, Point mouse, MouseState cur, MouseState prev, List<Keys> pressed)
        {
            if (A == null)
            {
                return;
            }

            // Relevant world events flow into the event list.
            while (W.HistoricalEvents.Count > A.LatestHistoricalAnalysisIndex)
            {
                var e = W.HistoricalEvents[A.LatestHistoricalAnalysisIndex];
                var (color, relevant) = A.TestForRelevance(e);
                if (relevant)
                {
                    Game1.Announcements.Add(new TextStorage(e.EventData, color, new EntityList<Entity>()));
                }
                A.LatestHistoricalAnalysisIndex++;
            }

            _mouse = _debugClick ?? mouse;
            _click |= _debugClick.HasValue || (cur.LeftButton == ButtonState.Pressed && prev.LeftButton == ButtonState.Released);
            _debugClick = null;
            _rclick |= cur.RightButton == ButtonState.Pressed && prev.RightButton == ButtonState.Released;
            _wheel += (cur.ScrollWheelValue - prev.ScrollWheelValue) / 120;

            if (pressed.Contains(Keys.Tab))
            {
                game.ZoomOnMap = !game.ZoomOnMap;
            }
            if (pressed.Contains(Keys.D1))
            {
                Skip(1, 1, Loc.En("ascendant_view.a_day"));
            }
            else if (pressed.Contains(Keys.D2))
            {
                Skip(7, 1, Loc.En("ascendant_view.a_week"));
            }
            else if (pressed.Contains(Keys.D3))
            {
                Skip(28, 1, Loc.En("ascendant_view.a_month"));
            }
            else if (pressed.Contains(Keys.D4))
            {
                Skip(28, 12, Loc.En("ascendant_view.a_year"));
            }

            if (Keyboard.GetState().IsKeyDown(Keys.S))
            {
                if (++Game1.SaveTicks > 60)
                {
                    Save();
                }
            }
            else
            {
                Game1.SaveTicks = 0;
            }

            // Dead members leave squads; when nobody is left, the association ends.
            if (!AscendantOps.Tidy() && Game1.StateToSwitchTo != "associationcollapse")
            {
                Game1.SwitchState("associationcollapse", true);
                Game1.AssocCollapseReason = "allgone";
                return;
            }

            if (A.AscendantInstability >= AscendantOps.CollapseAt && Game1.StateToSwitchTo != "associationcollapse")
            {
                Game1.SwitchState("associationcollapse", true);
                Game1.AssocCollapseReason = "ranout";
            }

            if (_party == null || !A.Parties.Contains(_party))
            {
                _party = A.ActiveParty != null && A.Parties.Contains(A.ActiveParty) ? A.ActiveParty : A.Parties.FirstOrDefault();
            }
        }

        // Debug hooks for UIPreview's automated test.
        public static string DebugTab => _tab.ToString();
        public static void DebugSelect(Region r, string tab)
        {
            if (r != null)
            {
                Select(r);
            }
            _tab = (Tab)Enum.Parse(typeof(Tab), tab);
        }
        public static void DebugClickTab(string tab)
        {
            var tabs = (Tab[])Enum.GetValues(typeof(Tab));
            int i = Array.IndexOf(tabs, (Tab)Enum.Parse(typeof(Tab), tab));
            int w = (ColW - (tabs.Length - 1) * 6) / tabs.Length;
            _debugClick = new Point(ColX + i * (w + 6) + w / 2, 276 + 21);
        }
        static Point? _debugClick;   // a simulated click, applied on the next Update

        public static Action<Architect, int, int, double> DrawPortrait;
        public static void DebugClickTile(Game1 g, Region r) => _debugClick = TileRect(g, r.X, r.Z).Center;
        public static string DebugSelected => $"{A.AscendantX},{A.AscendantZ}";
        public static void DebugItems(Architect a) { _itemsFor = a; _tab = Tab.Treasury; }

        static void Skip(int days, int repeats, string label)
        {
            int before = A.AscendantInstability;
            AscendantOps.SkipDays(days, repeats);
            int added = A.AscendantInstability - before;
            Toast(added > 0 ? Loc.En("ascendant_view.waited_upkeep_fell_short_by_that", ("label", label), ("added", added)) : Loc.En("ascendant_view.waited_upkeep_paid", ("label", label)));
        }

        static void Save()
        {
            Game1.SaveTicks = 0;
            Game1.StateToSwitchToAfterSave = "mainscreen";
            Game1.SwitchState("savinggame", true);
        }

        static void Toast(string s) { _toast = s; _toastAt = _clock.Elapsed.TotalSeconds; }

        // widgets

        static bool Hover(Rectangle r) => r.Contains(_mouse);

        static bool Clicked(Rectangle r)
        {
            if (_click && !_clickUsed && r.Contains(_mouse))
            {
                _clickUsed = true;
                return true;
            }
            return false;
        }

        static bool Button(SpriteBatch sb, Rectangle r, string label, bool enabled = true, Color? tint = null)
        {
            bool hov = enabled && Hover(r);
            if (enabled)
            {
                UITheme.ButtonFrame(sb, r, hov);
            }
            else
            {
                UITheme.Panel(sb, r, null, false, UITheme.EdgeDim, new Color(12, 12, 18, 220));
            }
            string text = Fit(label, r.Width - 16);
            Vector2 sz = F.MeasureString(Loc.Show(text));
            Color c = !enabled ? UITheme.TextFaint : hov ? UITheme.Accent : tint ?? UITheme.Text;
            sb.DrawString(F, Loc.Show(text), new Vector2(r.Center.X - sz.X / 2, r.Center.Y - sz.Y / 2), c);
            return enabled && Clicked(r);
        }

        static void Text(SpriteBatch sb, string s, float x, float y, Color c, float maxW = 0)
            => sb.DrawString(F, Loc.Show(maxW > 0 ? Fit(s, maxW) : s), new Vector2(x, y), c);

        static float Wrapped(SpriteBatch sb, string s, float x, float y, float w, Color c, int maxLines = 99)
        {
            var lines = UITheme.Wrap(F, s, w);
            for (int i = 0; i < Math.Min(lines.Count, maxLines); i++) { sb.DrawString(F, Loc.Show(lines[i]), new Vector2(x, y), c); y += F.LineSpacing + 2; }
            return y;
        }

        static string Fit(string s, float w)
        {
            if (s == null)
            {
                return "";
            }
            if (F.MeasureString(Loc.Show(s)).X <= w)
            {
                return s;
            }
            while (s.Length > 2 && F.MeasureString(Loc.Show(s + "...")).X > w) s = s.Substring(0, s.Length - 1);
            return s + "...";
        }

        static int Line => F.LineSpacing + 6;

        static void List(SpriteBatch sb, string key, Rectangle area, int count, int rowH, Action<int, Rectangle> row)
        {
            int visible = Math.Max(1, area.Height / rowH);
            _scroll.TryGetValue(key, out int off);
            if (Hover(area) && _wheel != 0)
            {
                off -= _wheel;
                _wheel = 0;
            }
            off = Math.Clamp(off, 0, Math.Max(0, count - visible));
            _scroll[key] = off;
            for (int i = 0; i < visible && off + i < count; i++)
                row(off + i, new Rectangle(area.X, area.Y + i * rowH, area.Width, rowH - 4));
            if (count > visible)
            {
                float t = off / (float)Math.Max(1, count - visible);
                int barH = Math.Max(24, area.Height * visible / count);
                UITheme.Fill(sb, new Rectangle(area.Right + 4, area.Y + (int)((area.Height - barH) * t), 3, barH), UITheme.EdgeDim);
            }
        }

        // map geometry (mirrors Game1.DrawWorld)

        static bool Segment(Game1 g) => !g.ZoomOnMap;
        const float SegScale = 8f;
        const int SegHalf = 10, SegRadius = 8;

        public static Rectangle TileRect(Game1 g, int x, int z)
        {
            if (!Segment(g))
            {
                int tx = Game1.RegionXMod + x * Game1.TileXDistance + (z % 2 == 1 ? Game1.TileXDistance / 2 : 0);
                int ty = Game1.RegionYMod + z * Game1.TileZDistance;
                return new Rectangle(tx, ty, Game1.TileSize, Game1.TileSize);
            }
            int cx = A.AscendantX, cz = A.AscendantZ;
            int sx = (int)(Game1.TileXDistance * SegScale), sz = (int)(Game1.TileZDistance * SegScale);
            int cursorX = Game1.RegionXMod + (SegHalf - 2) * sx;
            int cursorY = Game1.RegionYMod + (SegHalf - 2) * sz;
            int add = cz % 2 == 1 ? -sx / 2 : 0;
            int px = cursorX + (x - cx) * sx + (z % 2 == 1 ? sx / 2 : 0) + add;
            int py = cursorY + (z - cz) * sz;
            int size = (int)(Game1.TileSize * SegScale);
            return new Rectangle(px, py, size, size);
        }

        static bool OnScreen(Game1 g, int x, int z)
        {
            if (x < 0 || z < 0 || x >= W.Width || z >= W.Length)
            {
                return false;
            }
            if (!Segment(g))
            {
                return true;
            }
            int dx = x - A.AscendantX, dz = z - A.AscendantZ;
            if (x < A.AscendantX - SegHalf || x >= A.AscendantX + SegHalf || z < A.AscendantZ - SegHalf || z >= A.AscendantZ + SegHalf)
            {
                return false;
            }
            return Math.Sqrt(dx * dx + dz * dz) <= SegRadius;
        }

        static Region RegionAt(int x, int z) => W.WorldMap[x + z * W.Width];

        // the visible, explored tile under the mouse, or null
        static Region TileUnderMouse(Game1 g)
        {
            if (!MapArea.Contains(_mouse))
            {
                return null;
            }
            Region best = null; float bestD = float.MaxValue;
            int x0 = 0, x1 = W.Width, z0 = 0, z1 = W.Length;
            if (Segment(g))
            {
                x0 = Math.Max(0, A.AscendantX - SegHalf);
                x1 = Math.Min(W.Width, A.AscendantX + SegHalf);
                z0 = Math.Max(0, A.AscendantZ - SegHalf);
                z1 = Math.Min(W.Length, A.AscendantZ + SegHalf);
            }
            for (int x = x0; x < x1; x++)
                for (int z = z0; z < z1; z++)
                {
                    if (!OnScreen(g, x, z))
                    {
                        continue;
                    }
                    var r = RegionAt(x, z);
                    if (!r.Explored || r.Biome == "void")
                    {
                        continue;
                    }
                    var rect = TileRect(g, x, z);
                    float d = Vector2.DistanceSquared(rect.Center.ToVector2(), _mouse.ToVector2());
                    if (d < bestD && d < rect.Width * rect.Width * 0.45f)
                    {
                        bestD = d;
                        best = r;
                    }
                }
            return best;
        }

        static Region Selected => RegionAt(Math.Clamp(A.AscendantX, 0, W.Width - 1), Math.Clamp(A.AscendantZ, 0, W.Length - 1));

        static void Select(Region r)
        {
            if (r == null)
            {
                return;
            }
            A.AscendantX = r.X; A.AscendantZ = r.Z;
            _district = 0; _targetAction = null;
        }

        // draw

        public static void Draw(SpriteBatch sb, Game1 g)
        {
            if (A == null)
            {
                return;
            }
            _clickUsed = false;

            // Column panels claim clicks before the map does.
            bool overColumn = _mouse.X >= ColX - 10;

            DrawMapOverlay(sb, g, overColumn);
            DrawHeader(sb, g);
            DrawTabs(sb);

            var body = new Rectangle(ColX, 330, ColW, 700);
            UITheme.Panel(sb, body, null);
            var inner = new Rectangle(body.X + 22, body.Y + 22, body.Width - 44, body.Height - 44);
            switch (_tab)
            {
                case Tab.Tile: DrawTileTab(sb, g, inner); break;
                case Tab.Squads: DrawSquadsTab(sb, inner); break;
                case Tab.Treasury: DrawTreasuryTab(sb, inner); break;
                case Tab.Act: DrawActTab(sb, g, inner); break;
                case Tab.War: DrawWarTab(sb, inner); break;
            }

            DrawEvents(sb, new Rectangle(ColX, 1052, ColW, 370));
            DrawToast(sb);

            // Map clicks (only if no widget took the click).
            if (!overColumn && !_clickUsed)
            {
                var t = TileUnderMouse(g);
                if (_click && t != null)
                {
                    Select(t);
                }
                if (_rclick && t != null && t.Location != null && _party != null)
                {
                    AscendantOps.Deploy(_party, t.Location);
                    Toast(Loc.En("ascendant_view.is_heading_to", ("party", _party.Name), ("location", t.Location.Name)));
                }
            }

            _click = _rclick = false;
            _wheel = 0;
        }

        static void DrawMapOverlay(SpriteBatch sb, Game1 g, bool overColumn)
        {
            // Hint strip
            string hint = Loc.T("ascendant_view.left_click_select_right_click_a", ("choice", (Segment(g) ? Loc.T("ascendant_view.whole_map") : Loc.T("ascendant_view.zoom_in_2"))));
            var hr = new Rectangle(20, 1396, (int)F.MeasureString(Loc.Show(hint)).X + 30, 32);
            UITheme.Panel(sb, hr, null, false, UITheme.EdgeDim, new Color(10, 10, 15, 220));
            Text(sb, hint, hr.X + 15, hr.Y + 5, UITheme.TextMuted);

            // Selected tile
            var sel = Selected;
            if (OnScreen(g, sel.X, sel.Z))
            {
                var r = TileRect(g, sel.X, sel.Z);
                float pulse = 0.6f + 0.4f * (float)Math.Sin(_clock.Elapsed.TotalSeconds * 4);
                UITheme.Ring(sb, r.Center.ToVector2(), r.Width * 1.25f, Color.White * pulse);
            }

            // Squads and where they're going
            foreach (var p in A.Parties)
            {
                var here = p.Leader?.Location?.Region;
                if (here == null || !OnScreen(g, here.X, here.Z))
                {
                    continue;
                }
                var r = TileRect(g, here.X, here.Z);
                Color c = SquadColor(p);
                var dest = p.Leader.NextMigrationLocation?.Region;
                if (dest != null && dest != here && OnScreen(g, dest.X, dest.Z))
                {
                    var dr = TileRect(g, dest.X, dest.Z);
                    UITheme.Line(sb, r.Center.ToVector2(), dr.Center.ToVector2(), c * 0.7f, Segment(g) ? 3 : 2);
                    UITheme.Ring(sb, dr.Center.ToVector2(), r.Width * 0.9f, c * 0.8f);
                }
                float d = Segment(g) ? r.Width * 0.45f : 20;
                UITheme.Diamond(sb, r.Center.ToVector2() + new Vector2(0, -r.Height * 0.15f), d, c);
                if (p == _party)
                {
                    UITheme.Ring(sb, r.Center.ToVector2() + new Vector2(0, -r.Height * 0.15f), d * 1.6f, c);
                }
                if (Segment(g))
                {
                    Text(sb, p.Name, r.X, r.Bottom - 6, c, 200);
                }
            }

            // Hover tooltip
            if (overColumn)
            {
                return;
            }
            var t = TileUnderMouse(g);
            if (t == null)
            {
                return;
            }
            var hrct = TileRect(g, t.X, t.Z);
            UITheme.Ring(sb, hrct.Center.ToVector2(), hrct.Width * 1.05f, UITheme.Accent * 0.7f);
            string tip = t.Location != null ? $"{t.Location.Name}  ({t.Location.Type})" : Cap(t.Biome);
            if (t.Location != null && AscendantOps.Controls(t.Location))
            {
                tip += Loc.T("ascendant_view.yours");
            }
            else if (t.Location != null && AscendantOps.IsEnemyLocation(t.Location))
            {
                tip += Loc.T("ascendant_view.at_war");
            }
            var ts = F.MeasureString(Loc.Show(tip));
            var tr = new Rectangle(_mouse.X + 18, _mouse.Y + 14, (int)ts.X + 24, 34);
            UITheme.Panel(sb, tr, null, false, UITheme.EdgeDim, new Color(10, 10, 15, 235));
            Text(sb, tip, tr.X + 12, tr.Y + 6, UITheme.Text);
        }

        static void DrawHeader(SpriteBatch sb, Game1 g)
        {
            var r = new Rectangle(ColX, 24, ColW, 240);
            UITheme.Panel(sb, r, A.Name);
            float x = r.X + 24, y = r.Y + 34;

            long cyc = (long)W.Cycle;
            Text(sb, Loc.T("ascendant_view.year_month_day", ("value", cyc / 290304000), ("value2", cyc / 24192000 % 12 + 1), ("value3", cyc / 864000 % 28 + 1)), x, y, UITheme.TextMuted);
            y += Line;

            int frags = AscendantOps.Fragments(), prisms = AscendantOps.Prisms(), upkeep = AscendantOps.UpkeepPerDay();
            Text(sb, Loc.T("ascendant_view.fragments", ("frags", frags)), x, y, UITheme.Text);
            Text(sb, Loc.T("ascendant_view.prisms_x", ("prisms", prisms), ("prism_value", AscendantOps.PrismValue)), x + 200, y, UITheme.Arcane);
            double inc = AscendantOps.IncomePerDay();
            Text(sb, Loc.T("ascendant_view.day_upkeep_day_income", ("upkeep", upkeep), ("inc", string.Format("{0:0.#}", inc))), x + 430, y, UITheme.Notice, ColW - 48 - 430);
            y += Line;

            // Debt bar
            int debt = A.AscendantInstability;
            var bar = new Rectangle((int)x, (int)y + 4, 390, 16);
            UITheme.Fill(sb, bar, new Color(30, 26, 40));
            UITheme.Fill(sb, new Rectangle(bar.X, bar.Y, bar.Width * Math.Min(debt, AscendantOps.CollapseAt) / AscendantOps.CollapseAt, bar.Height), Color.Lerp(UITheme.Notice, UITheme.Danger, debt / (float)AscendantOps.CollapseAt));
            UITheme.Outline(sb, bar, UITheme.EdgeDim, 1);
            Text(sb, (debt > 0 ? Loc.T("ascendant_view.debt", ("debt", debt), ("collapse_at", AscendantOps.CollapseAt)) : Loc.T("ascendant_view.no_debt")), bar.X + 6, bar.Y - 3, UITheme.Text);
            if (Button(sb, new Rectangle(bar.Right + 14, (int)y - 4, ColW - 48 - 404, 34), Loc.T("ascendant_view.pay_debt"), debt > 0 && AscendantOps.Wealth() > 0))
            {
                int paid = AscendantOps.PayDebt();
                Toast(Loc.En("ascendant_view.paid_off_debt", ("paid", paid)));
            }
            y += Line + 10;

            int bw = (ColW - 48 - 3 * 8) / 4;
            string[] labels = { Loc.EnLabel("ascendant_view.wait_a_day"), Loc.EnLabel("ascendant_view.wait_a_week"), Loc.EnLabel("ascendant_view.wait_a_month"), Loc.EnLabel("ascendant_view.wait_a_year") };
            for (int i = 0; i < 4; i++)
            {
                if (Button(sb, new Rectangle((int)x + i * (bw + 8), (int)y, bw, 38), Loc.Label(labels[i])))
                {
                    if (i == 0)
                    {
                        Skip(1, 1, Loc.En("ascendant_view.a_day"));
                    }
                    else if (i == 1)
                    {
                        Skip(7, 1, Loc.En("ascendant_view.a_week"));
                    }
                    else if (i == 2)
                    {
                        Skip(28, 1, Loc.En("ascendant_view.a_month"));
                    }
                    else
                    {
                        Skip(28, 12, Loc.En("ascendant_view.a_year"));
                    }
                }
            }
            y += 46;
            int hw = (ColW - 48 - 8) / 2;
            if (Button(sb, new Rectangle((int)x, (int)y, hw, 36), (Segment(g) ? Loc.T("ascendant_view.show_whole_map") : Loc.T("ascendant_view.zoom_in"))))
            {
                g.ZoomOnMap = !g.ZoomOnMap;
            }
            if (Button(sb, new Rectangle((int)x + hw + 8, (int)y, hw, 36), Loc.T("ascendant_view.save_and_quit")))
            {
                Save();
            }
        }

        static void DrawTabs(SpriteBatch sb)
        {
            var tabs = (Tab[])Enum.GetValues(typeof(Tab));
            int w = (ColW - (tabs.Length - 1) * 6) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var r = new Rectangle(ColX + i * (w + 6), 276, w, 42);
                bool on = _tab == tabs[i];
                bool hov = Hover(r);
                UITheme.Panel(sb, r, null, false, on ? UITheme.Accent : hov ? UITheme.Edge : UITheme.EdgeDim, on ? new Color(40, 34, 64, 245) : new Color(16, 15, 23, 240));
                string s = tabs[i].ToString();
                var sz = F.MeasureString(Loc.Show(s));
                sb.DrawString(F, Loc.Show(s), new Vector2(r.Center.X - sz.X / 2, r.Center.Y - sz.Y / 2), on ? UITheme.Accent : UITheme.Text);
                if (Clicked(r))
                {
                    _tab = tabs[i];
                    _targetAction = null;
                }
            }
        }

        // Row of squad chips; clicking one selects it
        static float SquadPicker(SpriteBatch sb, float x, float y, float w, string label)
        {
            Text(sb, label, x, y + 6, UITheme.TextMuted);
            float cx = x + F.MeasureString(Loc.Show(label)).X + 12;
            foreach (var p in A.Parties)
            {
                string n = Fit(p.Name, 140);
                int cw = (int)F.MeasureString(Loc.Show(n)).X + 26;
                if (cx + cw > x + w)
                {
                    cx = x + F.MeasureString(Loc.Show(label)).X + 12;
                    y += 40;
                }
                var r = new Rectangle((int)cx, (int)y, cw, 34);
                bool on = p == _party;
                UITheme.Panel(sb, r, null, false, on ? SquadColor(p) : UITheme.EdgeDim, on ? new Color(36, 32, 54, 245) : new Color(16, 15, 23, 240));
                Text(sb, n, r.X + 13, r.Y + 5, on ? SquadColor(p) : UITheme.Text);
                if (Clicked(r))
                {
                    _party = p;
                    A.ActiveParty = p;
                }
                cx += cw + 6;
            }
            return y + 44;
        }

        // Tile tab

        static void DrawTileTab(SpriteBatch sb, Game1 g, Rectangle a)
        {
            var r = Selected;
            float x = a.X, y = a.Y, w = a.Width;
            var loc = r.Location;

            sb.DrawString(UITheme.Large, Loc.Show(Fit(loc != null ? loc.Name : Cap(r.Biome), w)), new Vector2(x, y), UITheme.Text);
            y += UITheme.Large.LineSpacing + 4;
            Text(sb, Loc.T("ascendant_view.at", ("biome", Cap(r.Biome)), ("value", r.X), ("value2", r.Z), ("choice", (loc != null ? $"  -  {Cap(loc.Type)}" : ""))), x, y, UITheme.TextMuted);
            y += Line;

            if (loc != null)
            {
                string gov = loc.Government?.Name ?? "nobody";
                Text(sb, Loc.T("ascendant_view.population_governed_by", ("safe_pop", SafePop(loc)), ("gov", gov)), x, y, UITheme.Text, w); y += Line;
                int burnedCount = loc.AllStructures.Count(st => st.Burned);
                Text(sb, Loc.T("ascendant_view.civilization_structures", ("value", loc.HomeCivilization?.Name ?? "none"), ("all_structures_count", loc.AllStructures.Count), ("choice", (burnedCount > 0 ? Loc.T("ascendant_view.burned", ("burned_count", burnedCount)) : ""))), x, y, UITheme.Text, w); y += Line;
                if (!AscendantOps.Controls(loc))
                {
                    var dfn = Power.Defense(loc, null, A.Associates.ToList(), "battle");
                    Text(sb, Loc.T("ascendant_view.defence_militia_named_armed_armoured_walls", ("strength", string.Format("{0:0}", dfn.Strength)), ("militia", dfn.Militia), ("people", dfn.People), ("armed", dfn.Armed), ("armored", dfn.Armored), ("choice", (dfn.CalamityPresent ? Loc.T("ascendant_view.a_calamity_at_home") : "")), ("fortification", string.Format("{0:0.##}", Power.Fortification(loc))), ("terrain", string.Format("{0:0.##}", Power.Terrain(loc.Region)))), x, y, UITheme.TextMuted, w);
                    y += Line;
                }
                else if (!loc.IsCapitol)
                {
                    var gar = AscendantResponse.Garrison(loc);
                    Text(sb, Loc.T("ascendant_view.garrison_of_yours_here_militia_loyal", ("strength", string.Format("{0:0}", gar.Strength)), ("people", gar.People), ("militia", gar.Militia)), x, y, UITheme.TextMuted, w);
                    y += Line;
                }
                if (AscendantOps.Controls(loc))
                {
                    Text(sb, Loc.T("ascendant_view.your_association_governs_this_settlement"), x, y, UITheme.Success);
                    y += Line;
                }
                else if (AscendantOps.IsEnemyLocation(loc))
                {
                    Text(sb, Loc.T("ascendant_view.you_are_at_war_with_this"), x, y, UITheme.Danger);
                    y += Line;
                }
                var here = A.Parties.Where(p => p.Leader?.Location == loc).Select(p => p.Name).ToList();
                if (here.Count > 0)
                {
                    Text(sb, Loc.T("ascendant_view.your_squads_here", ("join", string.Join(", ", here))), x, y, UITheme.Lore, w);
                    y += Line;
                }
            }
            y += 6;
            y = SquadPicker(sb, x, y, w, Loc.T("ascendant_view.squad"));

            int bw = (int)w;
            if (loc == null)
            {
                string why = AscendantOps.CannotFound(_party, r);
                y = Wrapped(sb, Loc.En("ascendant_view.empty_land_a_squad_can_lead"), x, y, w, UITheme.TextMuted);
                y += 6;
                if (Button(sb, new Rectangle((int)x, (int)y, bw, 42), Loc.T("ascendant_view.found_a_settlement_here_fragments", ("founding_cost", AscendantOps.FoundingCost)), why == null))
                {
                    var nl = AscendantOps.Found(_party, r);
                    if (nl != null)
                    {
                        Toast($"{_party.Name} founded {nl.Name}.");
                    }
                }
                y += 48;
                if (why != null)
                {
                    Text(sb, why, x, y, UITheme.Notice, w);
                }
                return;
            }

            bool yours = AscendantOps.Controls(loc);
            bool squadHere = _party?.Leader?.Location == loc;
            int half = (bw - 8) / 2;

            if (Button(sb, new Rectangle((int)x, (int)y, half, 40), (squadHere ? Loc.T("ascendant_view.squad_is_here") : Loc.T("ascendant_view.send_squad_here")), _party != null && !squadHere))
            {
                AscendantOps.Deploy(_party, loc);
                Toast(Loc.En("ascendant_view.is_heading_to_they_travel_as", ("party", _party.Name), ("loc", loc.Name)));
            }
            if (Button(sb, new Rectangle((int)x + half + 8, (int)y, half, 40), Loc.T("ascendant_view.act_here"), _party != null))
            {
                _tab = Tab.Act;
                if (!squadHere)
                {
                    Toast((Loc.En("ascendant_view.your_squad_must_be_in") + " ") + loc.Name + (" " + Loc.En("ascendant_view.to_act_there_send_it_first")));
                }
            }
            y += 48;

            // Districts (used by Build and Act)
            if (_district >= loc.Districts.Count)
            {
                _district = 0;
            }
            if (loc.Districts.Count > 1)
            {
                Text(sb, Loc.T("ascendant_view.district"), x, y + 6, UITheme.TextMuted);
                float dx = x + 90;
                for (int i = 0; i < loc.Districts.Count; i++)
                {
                    string n = Fit(loc.Districts[i].Name ?? ("District " + (i + 1)), 130);
                    int cw = (int)F.MeasureString(Loc.Show(n)).X + 24;
                    if (dx + cw > x + w)
                    {
                        dx = x + 90;
                        y += 40;
                    }
                    var dr = new Rectangle((int)dx, (int)y, cw, 34);
                    UITheme.Panel(sb, dr, null, false, i == _district ? UITheme.Accent : UITheme.EdgeDim, new Color(16, 15, 23, 240));
                    Text(sb, n, dr.X + 12, dr.Y + 5, i == _district ? UITheme.Accent : UITheme.Text);
                    if (Clicked(dr))
                    {
                        _district = i;
                    }
                    dx += cw + 6;
                }
                y += 44;
            }

            if (yours)
            {
                Text(sb, Loc.T("ascendant_view.build"), x, y, UITheme.Accent); y += Line;
                var d = loc.Districts[_district];
                int cols = 2, cw2 = (bw - 8) / cols;
                for (int i = 0; i < AscendantOps.Buildable.Length; i++)
                {
                    var (type, cost, blurb) = AscendantOps.Buildable[i];
                    var br = new Rectangle((int)x + (i % cols) * (cw2 + 8), (int)y + (i / cols) * 44, cw2, 38);
                    string why = AscendantOps.CannotBuild(loc, d, cost);
                    if (Button(sb, br, $"{Cap(type)}  ({cost})", why == null))
                    {
                        var s = AscendantOps.Build(loc, d, type, cost);
                        if (s != null)
                        {
                            Toast(Loc.En("ascendant_view.built_a_in", ("s", s.Name), ("type", type), ("loc", loc.Name)));
                        }
                    }
                    if (Hover(br))
                    {
                        Text(sb, blurb, x, a.Bottom - F.LineSpacing, UITheme.TextMuted, w);
                    }
                }
                y += ((AscendantOps.Buildable.Length + cols - 1) / cols) * 44 + 6;
            }
            else
            {
                var targets = AscendantOps.WarTargets(loc);
                foreach (var t in targets)
                {
                    bool war = AscendantOps.AtWarWith(t);
                    string kind = (t is Civilization ? Loc.T("ascendant_view.civilization") : Loc.T("ascendant_view.rulers"));
                    string noPeace = war ? AscendantOps.CannotMakePeace(t) : null;
                    if (Button(sb, new Rectangle((int)x, (int)y, bw, 40), (war ? (noPeace ?? Loc.En("ascendant_view.make_peace_with", ("t", t.Name))) : Loc.T("ascendant_view.declare_war_on", ("name", t.Name), ("kind", kind))), noPeace == null, war ? UITheme.Success : UITheme.Danger))
                    {
                        if (war)
                        {
                            AscendantOps.MakePeace(t);
                            Toast(Loc.En("ascendant_view.peace_with", ("t", t.Name)));
                        }
                        else
                        {
                            AscendantOps.DeclareWar(t);
                            Toast(Loc.En("ascendant_view.is_at_war_with", ("A", A.Name), ("t", t.Name)));
                        }
                    }
                    y += 46;
                }
                if (AscendantOps.IsEnemyLocation(loc))
                {
                    var asEnts = new EntityList<Entity> { loc, loc.Districts[_district] };
                    string asWhy = AscendantOps.CannotRun(_party, "assault", loc);
                    if (Button(sb, new Rectangle((int)x, (int)y, bw, 40), Loc.T("ascendant_view.assault_this_settlement", ("mission_tag", MissionTag(_party, "assault", loc, asEnts))), asWhy == null, UITheme.Danger))
                    {
                        Toast(AscendantOps.Assault(_party, loc, loc.Districts[_district]));
                    }
                    y += 46;
                    if (!squadHere)
                    {
                        Text(sb, Loc.T("ascendant_view.send_a_squad_here_to_assault"), x, y, UITheme.TextMuted);
                    }
                }
            }
        }

        static int SafePop(Location l) { try { return l.TruePopulation(); } catch { return 0; } }

        // Squads tab

        static void DrawSquadsTab(SpriteBatch sb, Rectangle a)
        {
            float x = a.X, y = a.Y, w = a.Width;
            Text(sb, Loc.T("ascendant_view.squads"), x, y, UITheme.Accent); y += Line;

            int listH = Math.Min(A.Parties.Count, 4) * 46;
            List(sb, "squads", new Rectangle((int)x, (int)y, (int)w, Math.Max(46, listH)), A.Parties.Count, 46, (i, r) =>
            {
                var p = A.Parties[i];
                bool on = p == _party;
                UITheme.Panel(sb, r, null, false, on ? SquadColor(p) : UITheme.EdgeDim, on ? new Color(36, 32, 54, 245) : new Color(16, 15, 23, 240));
                UITheme.Diamond(sb, new Vector2(r.X + 18, r.Center.Y), 12, SquadColor(p));
                string where = p.Leader?.Location?.Name ?? "travelling";
                string to = p.Leader?.NextMigrationLocation != null && p.Leader.NextMigrationLocation != p.Leader.Location ? " -> " + p.Leader.NextMigrationLocation.Name : "";
                Text(sb, $"{p.Name}  ({p.Architects.Count})  {where}{to}", r.X + 36, r.Y + 8, on ? SquadColor(p) : UITheme.Text, r.Width - 170);
                var dis = new Rectangle(r.Right - 120, r.Y + 4, 112, r.Height - 8);
                bool canDisband = A.Parties.Count > 1;
                if (Button(sb, dis, Loc.T("ascendant_view.disband"), canDisband))
                {
                    var into = A.Parties.FirstOrDefault(o => o != p);
                    if (AscendantOps.Disband(p, into))
                    {
                        Toast(Loc.En("ascendant_view.disbanded_into", ("p", p.Name), ("into", into.Name)));
                    }
                }
                else if (Clicked(r))
                {
                    _party = p;
                    A.ActiveParty = p;
                }
            });
            y += Math.Max(46, listH) + 10;

            var captives = AscendantOps.Captives();
            if (captives.Count > 0)
            {
                Text(sb, Loc.T("ascendant_view.held_captive", ("captives_count", captives.Count)), x, y, UITheme.Danger); y += Line;
                int ch = Math.Min(captives.Count, 3) * 44;
                List(sb, "captives", new Rectangle((int)x, (int)y, (int)w, ch), captives.Count, 44, (i, r) =>
                {
                    var c = captives[i];
                    var at = c.Location;
                    Text(sb, Loc.T("ascendant_view.held_in", ("name", c.Name), ("value", at?.Name ?? Loc.En("ascendant_view.an_unknown_place"))), r.X, r.Y + 8, UITheme.Text, r.Width - 260);
                    var rescuer = A.Parties.Where(q => at != null && AscendantOps.Present(q, at) > 0).OrderByDescending(q => AscendantOps.Present(q, at)).FirstOrDefault();
                    if (rescuer != null)
                    {
                        var ents = new EntityList<Entity> { at, c.District ?? at.Districts[0], c };
                        string why = AscendantOps.CannotRun(rescuer, "rescue", at);
                        if (Button(sb, new Rectangle(r.Right - 250, r.Y + 2, 248, r.Height - 4), Loc.T("ascendant_view.rescue", ("mission_tag", MissionTag(rescuer, "rescue", at, ents))), why == null, UITheme.Success))
                        {
                            Toast(AscendantOps.RunMission(rescuer, "rescue", ents));
                        }
                    }
                    else if (at != null && _party != null && Button(sb, new Rectangle(r.Right - 250, r.Y + 2, 248, r.Height - 4), Loc.T("ascendant_view.send", ("fit", Fit(_party.Name, 120)))))
                    {
                        AscendantOps.Deploy(_party, at);
                        Toast(Loc.En("ascendant_view.is_heading_to_to_get_out", ("party", _party.Name), ("at", at.Name), ("c", c.Name)));
                    }
                });
                y += ch + 10;
            }

            if (_party == null)
            {
                return;
            }
            Text(sb, Loc.T("ascendant_view.members_of_tick_to_pick", ("party", _party.Name)), x, y, UITheme.Accent); y += Line;
            var members = _party.Architects.ToList();
            var area = new Rectangle((int)x, (int)y, (int)w, (int)(a.Bottom - y - 150));
            List(sb, "members", area, members.Count, 42, (i, r) =>
            {
                var m = members[i];
                bool picked = _picked.Contains(m);
                var box = new Rectangle(r.X, r.Y + 6, 28, 28);
                UITheme.Panel(sb, box, null, false, picked ? UITheme.Accent : UITheme.EdgeDim, new Color(16, 15, 23, 240));
                if (picked)
                {
                    UITheme.Diamond(sb, box.Center.ToVector2(), 14, UITheme.Accent);
                }
                if (Clicked(box))
                {
                    if (picked)
                    {
                        _picked.Remove(m);
                    }
                    else
                    {
                        _picked.Add(m);
                    }
                }
                string lead = (_party.Leader == m ? Loc.T("ascendant_view.leader") : "");
                Text(sb, $"{m.Name}{lead}", r.X + 40, r.Y + 8, m.IsAlive ? UITheme.Text : UITheme.TextFaint, r.Width - 300);
                if (Button(sb, new Rectangle(r.Right - 250, r.Y + 3, 120, r.Height - 6), Loc.T("ascendant_view.lead"), _party.Leader != m))
                {
                    AscendantOps.SetLeader(_party, m);
                }
                if (Button(sb, new Rectangle(r.Right - 124, r.Y + 3, 120, r.Height - 6), Loc.T("ascendant_view.items")))
                {
                    _itemsFor = m;
                    _tab = Tab.Treasury;
                }
            });
            y = area.Bottom + 8;

            _picked.RemoveWhere(m => !A.Associates.Contains(m));
            int n = _picked.Count;
            if (Button(sb, new Rectangle((int)x, (int)y, (int)w, 40), (n > 0 ? Loc.T("ascendant_view.band_picked_into_a_new_squad", ("value", n)) : Loc.T("ascendant_view.pick_members_to_band_a_new")), n > 0))
            {
                var np = AscendantOps.Band(_picked.ToList());
                _picked.Clear();
                if (np != null)
                {
                    _party = np;
                    Toast($"Formed {np.Name}.");
                }
            }
            y += 46;
            if (n > 0 && A.Parties.Count > 1)
            {
                Text(sb, Loc.T("ascendant_view.or_move_them_to"), x, y + 6, UITheme.TextMuted);
                float cx = x + 170;
                foreach (var p in A.Parties)
                {
                    string nm = Fit(p.Name, 120);
                    int cw = (int)F.MeasureString(Loc.Show(nm)).X + 24;
                    if (cx + cw > x + w)
                    {
                        break;
                    }
                    if (Button(sb, new Rectangle((int)cx, (int)y, cw, 34), nm))
                    {
                        foreach (var m in _picked.ToList()) AscendantOps.MoveMember(m, p);
                        _picked.Clear();
                        Toast((Loc.En("ascendant_view.moved_to") + " ") + p.Name + ".");
                    }
                    cx += cw + 6;
                }
            }
        }

        // Treasury tab

        static List<(string Label, List<Object> Items)> GroupItems(IEnumerable<Object> objs)
            => objs.Where(o => o != null)
                   .GroupBy(o => (o.Name ?? "") + "|" + o.Type + "|" + (o.Materials.Count > 0 ? o.Materials[0].Name : ""))
                   .Select(gr => (Label: gr.First().Name ?? ((gr.First().Materials.Count > 0 ? gr.First().Materials[0].Name + " " : "") + gr.First().Type), Items: gr.ToList()))
                   .OrderBy(t => t.Label)
                   .ToList();

        static bool IsMoney(Object o) => o.Type == "fragment" || (o.Type == "prism" && o.Name == null);

        static void DrawTreasuryTab(SpriteBatch sb, Rectangle a)
        {
            float x = a.X, y = a.Y, w = a.Width;
            int debt = A.AscendantInstability;
            y = Wrapped(sb, Loc.En("ascendant_view.wealth_fragments_prisms_at_each_both", ("wealth", AscendantOps.Wealth()), ("fragments", AscendantOps.Fragments()), ("prisms", AscendantOps.Prisms()), ("prismValue", AscendantOps.PrismValue)), x, y, w, UITheme.TextMuted);
            y += 4;
            if (debt > 0 && Button(sb, new Rectangle((int)x, (int)y, (int)w, 38), Loc.T("ascendant_view.pay_off_debt", ("debt", debt)), AscendantOps.Wealth() > 0))
            {
                Toast(Loc.En("ascendant_view.paid_off_debt_2", ("payDebt", AscendantOps.PayDebt())));
            }
            if (debt > 0)
            {
                y += 44;
            }

            if (_itemsFor != null && (!A.Associates.Contains(_itemsFor) || !_itemsFor.IsAlive || _itemsFor.Inventory == null))
            {
                _itemsFor = null;
            }
            bool split = _itemsFor != null;
            float colW = split ? (w - 16) / 2 : w;

            // Stockpile
            var stock = GroupItems(A.Resources);
            Text(sb, Loc.T("ascendant_view.stockpile", ("resources_count", A.Resources.Count)), x, y, UITheme.Accent);
            if (split && Button(sb, new Rectangle((int)(x + w - 110), (int)y - 6, 110, 32), Loc.T("ascendant_view.close")))
            {
                _itemsFor = null;
            }
            y += Line;
            var sArea = new Rectangle((int)x, (int)y, (int)colW, (int)(a.Bottom - y));
            List(sb, "stock", sArea, stock.Count, 40, (i, r) =>
            {
                var (label, items) = stock[i];
                Text(sb, $"{items.Count} x {label}", r.X, r.Y + 8, IsMoney(items[0]) ? UITheme.Arcane : UITheme.Text, r.Width - (split ? 92 : 220));
                if (split)
                {
                    if (Button(sb, new Rectangle(r.Right - 86, r.Y + 2, 84, r.Height - 4), Loc.T("ascendant_view.give")))
                    {
                        A.Resources.Remove(items[0]);
                        _itemsFor.Inventory.Add(items[0]);
                    }
                }
                else if (!IsMoney(items[0]))
                {
                    if (Button(sb, new Rectangle(r.Right - 214, r.Y + 2, 100, r.Height - 4), Loc.T("ascendant_view.sell_1")))
                    {
                        Toast($"+{AscendantOps.Sacrifice(new[] { items[0] })} fragments.");
                    }
                    if (Button(sb, new Rectangle(r.Right - 108, r.Y + 2, 106, r.Height - 4), Loc.T("ascendant_view.sell_all")))
                    {
                        Toast($"+{AscendantOps.Sacrifice(items)} fragments.");
                    }
                }
            });

            if (!split)
            {
                return;
            }

            // Portrait of the associate (in the map's top-left corner), so gear changes are visible.
            if (DrawPortrait != null)
            {
                var plate = new Rectangle(24, 24, 280, 44);
                UITheme.Panel(sb, plate, null, false, UITheme.Accent, new Color(16, 15, 23, 240));
                Text(sb, _itemsFor.Name, plate.X + 16, plate.Y + 10, UITheme.Accent, plate.Width - 32);
                try { DrawPortrait(_itemsFor, 104, 120, 0.4); } catch { /* a half-loaded character shouldn't take the screen down */ }
            }

            // The associate's things
            float ox = x + colW + 16;
            var own = new List<Object>(_itemsFor.Inventory ?? new EntityList<Object>());
            if (_itemsFor.Clothing != null)
            {
                own.AddRange(_itemsFor.Clothing);
            }
            if (_itemsFor.MainHeldObject != null)
            {
                own.Add(_itemsFor.MainHeldObject);
            }
            if (_itemsFor.OffHeldObject != null)
            {
                own.Add(_itemsFor.OffHeldObject);
            }
            var mine = GroupItems(own);
            Text(sb, Fit(_itemsFor.Name, colW - 10), ox, sArea.Y - Line, UITheme.Accent);
            List(sb, "own", new Rectangle((int)ox, sArea.Y, (int)colW, sArea.Height), mine.Count, 40, (i, r) =>
            {
                var (label, items) = mine[i];
                Text(sb, $"{items.Count} x {label}", r.X, r.Y + 8, UITheme.Text, r.Width - 92);
                if (Button(sb, new Rectangle(r.Right - 86, r.Y + 2, 84, r.Height - 4), Loc.T("ascendant_view.take")))
                {
                    var o = items[0];
                    if (_itemsFor.Inventory.Contains(o))
                    {
                        _itemsFor.Inventory.Remove(o);
                    }
                    else if (_itemsFor.Clothing.Contains(o))
                    {
                        _itemsFor.Clothing.Remove(o);
                    }
                    else if (_itemsFor.MainHeldObject == o)
                    {
                        _itemsFor.MainHeldObject = null;
                    }
                    else if (_itemsFor.OffHeldObject == o)
                    {
                        _itemsFor.OffHeldObject = null;
                    }
                    A.Resources.Add(o);
                }
            });
        }

        // Act tab

        static readonly (string Id, string Label, string Target)[] Actions =
        {
            ("recruitment", "Recruit", null),
            ("takeover", Loc.En("ascendant_view.take_over"), null),
            ("incite", Loc.En("ascendant_view.incite_violence"), null),
            ("killassorted", Loc.En("ascendant_view.kill_assorted"), null),
            ("kidnapassorted", Loc.En("ascendant_view.kidnap_assorted"), null),
            ("killtarget", Loc.En("ascendant_view.kill_a_target"), "person"),
            ("kidnaptarget", Loc.En("ascendant_view.kidnap_a_target"), "person"),
            ("artifacttheft", Loc.En("ascendant_view.steal_an_artifact"), "artifact"),
            ("razebuilding", Loc.En("ascendant_view.raze_a_building"), "structure"),
        };

        static void DrawActTab(SpriteBatch sb, Game1 g, Rectangle a)
        {
            float x = a.X, y = a.Y, w = a.Width;
            y = SquadPicker(sb, x, y, w, Loc.T("ascendant_view.acting_squad"));
            var loc = _party?.Leader?.Location;
            if (_party == null || loc == null)
            {
                Wrapped(sb, Loc.En("ascendant_view.pick_a_squad_it_acts_wherever"), x, y, w, UITheme.TextMuted);
                return;
            }
            if (_district >= loc.Districts.Count)
            {
                _district = 0;
            }
            var d = loc.Districts[_district];
            Text(sb, Loc.T("ascendant_view.in", ("loc", loc.Name), ("choice", (loc.Districts.Count > 1 ? $", {d.Name}" : ""))), x, y, UITheme.Text, w); y += Line;
            if (loc.Districts.Count > 1)
            {
                if (Button(sb, new Rectangle((int)x, (int)y, 200, 34), Loc.T("ascendant_view.next_district")))
                {
                    _district = (_district + 1) % loc.Districts.Count;
                    _targetAction = null;
                }
                y += 42;
            }

            if (_targetAction != null)
            {
                DrawTargetPicker(sb, new Rectangle((int)x, (int)y, (int)w, (int)(a.Bottom - y)), loc, d);
                return;
            }

            int here = AscendantOps.Present(_party, loc);
            Text(sb, Loc.T("ascendant_view.of_here_each_mission_costs_fragments", ("here", here), ("architects_count", _party.Architects.Count)), x, y, UITheme.TextMuted, w); y += Line;

            int cols = 2, cw = ((int)w - 8) / cols;
            for (int i = 0; i < Actions.Length; i++)
            {
                var (id, label, target) = Actions[i];
                var r = new Rectangle((int)x + (i % cols) * (cw + 8), (int)y + (i / cols) * 46, cw, 40);
                string why = AscendantOps.CannotRun(_party, id, loc);
                // You can't seize what you already rule (it used to turn the action on your own people).
                string text = why == Loc.En("ascendant_ops.already_yours") ? why
                    : target != null ? $"{label}  ({AscendantOps.MissionCost(id, here)}f)"
                    : label + MissionTag(_party, id, loc, new EntityList<Entity> { loc, d });
                if (Button(sb, r, text, why == null))
                {
                    if (target != null)
                    {
                        _targetAction = id;
                    }
                    else
                    {
                        Run(id, loc, d, null);
                    }
                }
            }
            y += ((Actions.Length + cols - 1) / cols) * 46 + 8;

            if (AscendantOps.IsEnemyLocation(loc))
            {
                var asEnts = new EntityList<Entity> { loc, d };
                if (Button(sb, new Rectangle((int)x, (int)y, (int)w, 40), Loc.T("ascendant_view.assault_act_of_war", ("mission_tag", MissionTag(_party, "assault", loc, asEnts))), AscendantOps.CannotRun(_party, "assault", loc) == null, UITheme.Danger))
                {
                    Toast(AscendantOps.Assault(_party, loc, d));
                }
                y += 48;
            }
            if (here == 0)
            {
                Text(sb, Loc.T("ascendant_view.nobody_from_has_reached_yet", ("party", _party.Name), ("loc", loc.Name)), x, y, UITheme.Notice, w);
                y += Line;
            }
            if (Button(sb, new Rectangle((int)x, (int)y, (int)w, 40), Loc.T("ascendant_view.lead_this_squad_in_person")))
            {
                LeadInPerson(_party, loc, d);
            }
        }

        static void DrawTargetPicker(SpriteBatch sb, Rectangle a, Location loc, District d)
        {
            var targets = new List<(string Label, Entity E)>();
            if (_targetAction == "killtarget" || _targetAction == "kidnaptarget")
            {
                foreach (var t in d.DistrictArchitects.Where(t => t.IsAlive && !A.Associates.Contains(t))) targets.Add((t.Name + (t.Profession != null ? ", " + t.Profession : ""), t));
            }
            else if (_targetAction == "razebuilding")
            {
                foreach (var s in loc.AllStructures.Where(s => s.Block.District == d)) targets.Add(($"{s.Name} ({s.Type})", s));
            }
            else if (_targetAction == "artifacttheft")
            {
                foreach (var s in loc.AllStructures.Where(s => s.Block.District == d))
                    foreach (var o in s.HistoricalObjects) { o.TemporaryStructureStorage = s; targets.Add(($"{o.Name ?? o.Type} in {s.Name}", o)); }
            }

            float y = a.Y;
            Text(sb, Loc.T("ascendant_view.choose_a_target"), a.X, y, UITheme.Accent);
            if (Button(sb, new Rectangle(a.Right - 110, (int)y - 6, 110, 32), Loc.T("ascendant_view.back")))
            {
                _targetAction = null;
                return;
            }
            y += Line;
            if (targets.Count == 0)
            {
                Text(sb, Loc.T("ascendant_view.nothing_suitable_in_this_district"), a.X, y, UITheme.TextMuted);
                return;
            }
            List(sb, "targets", new Rectangle(a.X, (int)y, a.Width, (int)(a.Bottom - y)), targets.Count, 42, (i, r) =>
            {
                var ents = TargetEntities(_targetAction, loc, d, targets[i].E);
                if (Button(sb, r, targets[i].Label + MissionTag(_party, _targetAction, loc, ents), AscendantOps.CannotRun(_party, _targetAction, loc) == null))
                {
                    Run(_targetAction, loc, d, targets[i].E);
                    _targetAction = null;
                }
            });
        }

        static EntityList<Entity> TargetEntities(string action, Location loc, District d, Entity target)
        {
            var ents = new EntityList<Entity> { loc, d };
            if (action == "artifacttheft")
            {
                ents.Add(((Object)target).TemporaryStructureStorage);
                ents.Add(target);
            }
            else if (action == "razebuilding")
            {
                ents.RemoveAt(1);
                ents.Add(target);
            }
            else if (target != null)
            {
                ents.Add(target);
            }
            return ents;
        }

        static void Run(string action, Location loc, District d, Entity target)
            => Toast(AscendantOps.RunMission(_party, action, TargetEntities(action, loc, d, target)));

        // " (34f, risky)": what a mission costs and how its odds look right now
        static string MissionTag(Party p, string action, Location loc, EntityList<Entity> ents)
        {
            if (p == null || loc == null)
            {
                return "";
            }
            int cost = AscendantOps.MissionCost(action, AscendantOps.Present(p, loc));
            if (action == "recruitment")
            {
                return $"  ({cost}+{AscendantOps.RecruitSignOn}f)";
            }
            var c = AscendantOps.Preview(p, action, ents);
            if (c == null)
            {
                return $"  ({cost}f)";
            }
            double chance = c.Attack.Strength <= 0 ? 0 : c.WinChance;
            return $"  ({cost}f, {Power.OddsLabel(chance)})";
        }

        static void LeadInPerson(Party p, Location loc, District d)
        {
            A.ActiveParty = p;
            Game1.SwitchState("exposition", false);
            Game1.Exposition.Add(new TextStorage(Loc.S("ascendant_view.you_arrive_at_on_the_outskirts", ("loc", loc.Name), ("name", d.Name)), Color.LightBlue, new EntityList<Entity>()));
            int[] outskirts = { 0, 1, 2, 3, 4, 5, 6, 42, 43, 44, 45, 46, 47, 48, 7, 14, 21, 28, 35, 13, 20, 27, 34, 41 };
            Block arrival = d.DistrictMap[outskirts[Game1.r.Next(outskirts.Length)]];
            d.Load();
            foreach (var arch in p.Architects)
            {
                if (arch.FractalCycles > 0)
                {
                    continue;
                }
                arch.Location = loc; arch.District = d; arch.Block = arrival; arch.TryingToTravel = false;
                arch.Block.Architects.Add(arch);
                W.HistoricalEvents.Add(new Event(AscendantOps.Date() + " " + arch.Name + (" " + Loc.En("ascendant_view.began_a_special_operation_in") + " ") + loc.Name + ".", loc.Region, new EntityList<Entity>() { arch, loc }));
                Game1.LoadedArchitects.Add(arch);
            }
            Game1.LoadedArchitects = Game1.LoadedArchitects.Distinct().ToList();
        }

        // War tab

        static void DrawWarTab(SpriteBatch sb, Rectangle a)
        {
            float x = a.X, y = a.Y, w = a.Width;
            var mine = AscendantOps.PlayerCivilization();
            y = Wrapped(sb, Loc.En("ascendant_view.your_civilization_declaring_war_makes_the", ("mine", mine?.Name ?? "none"), ("A", A.Name)), x, y, w, UITheme.TextMuted);
            y += 6;

            var armies = AscendantResponse.Armies;
            if (armies.Count > 0)
            {
                Text(sb, Loc.T("ascendant_view.armies_marching_on_you"), x, y, UITheme.Danger); y += Line;
                foreach (var ex in armies)
                {
                    var gar = AscendantResponse.Garrison(ex.Target);
                    double odds = Power.WinChance(gar.Strength, AscendantResponse.ArmyStrength(ex));
                    Text(sb, Loc.T("ascendant_view.soldiers_in_days_its_defence", ("ex", ex.Name), ("civ", ex.Civ.Name), ("soldiers", ex.Soldiers), ("target", ex.Target.Name), ("max", Math.Max(0, ex.DaysLeft)), ("odds_label", Power.OddsLabel(odds))), x, y, UITheme.Notice, w);
                    y += Line;
                }
                y += 6;
            }

            var enemies = A.Enemies.Where(e => e != null).ToList();
            Text(sb, Loc.T("ascendant_view.enemies", ("enemies_count", enemies.Count)), x, y, UITheme.Danger); y += Line;
            int eh = Math.Max(40, Math.Min(enemies.Count, 4) * 42);
            List(sb, "enemies", new Rectangle((int)x, (int)y, (int)w, eh), enemies.Count, 42, (i, r) =>
            {
                var e = enemies[i];
                Text(sb, $"{e.Name}  ({KindOf(e)})", r.X, r.Y + 8, UITheme.Text, r.Width - 170);
                string noPeace = AscendantOps.CannotMakePeace(e);
                if (Button(sb, new Rectangle(r.Right - 160, r.Y + 2, 158, r.Height - 4), Loc.T("ascendant_view.make_peace"), noPeace == null, UITheme.Success))
                {
                    AscendantOps.MakePeace(e);
                    Toast(Loc.En("ascendant_view.peace_with_2", ("e", e.Name)));
                }
                else if (noPeace != null && Hover(r))
                {
                    Toast(noPeace);
                }
            });
            if (enemies.Count == 0)
            {
                Text(sb, Loc.T("ascendant_view.none_you_are_at_peace"), x, y + 8, UITheme.TextMuted);
            }
            y += eh + 12;

            var civs = W.Civilizations.Where(c => c != mine && c.Capitol != null).OrderBy(c => c.Name).ToList();
            Text(sb, Loc.T("ascendant_view.civilizations"), x, y, UITheme.Accent); y += Line;
            List(sb, "civs", new Rectangle((int)x, (int)y, (int)w, (int)(a.Bottom - y)), civs.Count, 42, (i, r) =>
            {
                var c = civs[i];
                bool war = AscendantOps.AtWarWith(c);
                int gr = AscendantResponse.Grudge(c);
                Text(sb, $"{c.Name}  ({c.Type}) - {AscendantResponse.Mood(gr)}{(gr > 0 ? " " + gr : "")}", r.X, r.Y + 8, war ? UITheme.Danger : gr >= AscendantResponse.GrudgeForArmy ? UITheme.Notice : UITheme.Text, r.Width - 250);
                if (Button(sb, new Rectangle(r.Right - 240, r.Y + 2, 110, r.Height - 4), Loc.T("ascendant_view.find")))
                {
                    Select(c.Capitol.Region);
                    _tab = Tab.Tile;
                }
                if (Button(sb, new Rectangle(r.Right - 124, r.Y + 2, 122, r.Height - 4), (war ? Loc.T("ascendant_view.peace") : Loc.T("ascendant_view.war")), !war || AscendantOps.CannotMakePeace(c) == null, war ? UITheme.Success : UITheme.Danger))
                {
                    if (war)
                    {
                        AscendantOps.MakePeace(c);
                        Toast(Loc.En("ascendant_view.peace_with_3", ("c", c.Name)));
                    }
                    else
                    {
                        AscendantOps.DeclareWar(c);
                        Toast(Loc.En("ascendant_view.is_at_war_with_2", ("A", A.Name), ("c", c.Name)));
                    }
                }
            });
        }

        static string KindOf(Entity e) => e switch { Civilization => "civilization", Party => "squad", Group => "group", Location => "settlement", Architect => "person", Faction => "faction", _ => "power" };

        // events + toast

        static void DrawEvents(SpriteBatch sb, Rectangle r)
        {
            UITheme.Panel(sb, r, Loc.En("ascendant_view.events"));
            var inner = new Rectangle(r.X + 20, r.Y + 34, r.Width - 44, r.Height - 50);
            var items = Game1.Announcements;
            // Newest first, wrapped.
            var lines = new List<(string, Color)>();
            for (int i = items.Count - 1; i >= 0 && lines.Count < 200; i--)
            {
                foreach (var l in UITheme.Wrap(F, items[i].Display ?? "", inner.Width)) lines.Add((l, items[i].Color));
                lines.Add(("", Color.Transparent));
            }
            List(sb, "events", inner, lines.Count, F.LineSpacing + 2, (i, rr) => sb.DrawString(F, Loc.Show(lines[i].Item1), new Vector2(rr.X, rr.Y), UITheme.MapTextColor(lines[i].Item2)));
            if (items.Count == 0)
            {
                Text(sb, Loc.T("ascendant_view.nothing_has_happened_to_your_association"), inner.X, inner.Y, UITheme.TextMuted);
            }
        }

        static void DrawToast(SpriteBatch sb)
        {
            double age = _clock.Elapsed.TotalSeconds - _toastAt;
            if (_toast == null || age > 5)
            {
                return;
            }
            float alpha = (float)Math.Clamp(5 - age, 0, 1);
            var sz = F.MeasureString(Loc.Show(_toast));
            var r = new Rectangle(940 - (int)sz.X / 2 - 24, 30, (int)sz.X + 48, 44);
            UITheme.Panel(sb, r, null, false, UITheme.Accent * alpha, new Color(16, 15, 23, (int)(240 * alpha)));
            sb.DrawString(F, Loc.Show(_toast), new Vector2(r.X + 24, r.Y + 10), UITheme.Text * alpha);
        }

        static string StripDate(string s) => s != null && s.StartsWith("(") && s.IndexOf(')') is int c and > 0 and < 20 ? s.Substring(c + 1).TrimStart() : s;
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
    }
}
