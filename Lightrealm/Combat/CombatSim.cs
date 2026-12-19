using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class CombatSim
    {
        static Button _titleButton;
        static readonly SimConfig[] _cfg = { new SimConfig(), new SimConfig { Strategy = 0 } };
        static bool _legacy;
        static int _batchN = 200;
        static int _seed = 1;
        static readonly List<(string text, Color color)> _out = new List<(string, Color)>();
        static int _scroll;                 // lines scrolled up from the bottom
        static volatile bool _busy;
        static string _busyText = "";
        static List<(string, Color)> _pending;   // results from a background run, swapped in on the game thread

        static Point _mouse; static bool _click, _rclick; static int _wheel;

        // layout
        static readonly Rectangle PanelA = new Rectangle(30, 110, 780, 1300);
        static readonly Rectangle PanelB = new Rectangle(1750, 110, 780, 1300);
        static readonly Rectangle Center = new Rectangle(840, 110, 880, 1300);
        const int RowH = 42;

        static Rectangle CenterBtn(int col, int row) => new Rectangle(Center.X + 30 + col * 415, Center.Y + 70 + row * 66, 405, 56);
        static Rectangle LogArea => new Rectangle(Center.X + 24, Center.Y + 350, Center.Width - 48, Center.Height - 374);

        // update
        public static void Update(Game1 game)
        {
            if (_titleButton == null)
            {
                _titleButton = new Button(Loc.En("realm_creator.combat_sim_test"), 1080, 688, 400, new List<string>()); // opened from the Play screen now
            }

            if (Game1.GameState != "combatsim")
            {
                return;
            }

            if (_pending != null)
            {
                _out.Clear();
                _out.AddRange(_pending);
                _pending = null;
                _scroll = 0;
            }

            float sx = Game1.PreferredBackBufferWidth / 2560f, sy = Game1.PreferredBackBufferHeight / 1440f;
            int ox = (int)((Game1.PreferredBackBufferWidth - 2560f * sx) / 2), oy = (int)((Game1.PreferredBackBufferHeight - 1440f * sy) / 2);
            _mouse = new Point((int)((Game1.currentMouseState.X - ox) / sx), (int)((Game1.currentMouseState.Y - oy) / sy));
            _click = Game1.previousMouseState.LeftButton == ButtonState.Released && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            _rclick = Game1.previousMouseState.RightButton == ButtonState.Released && Game1.currentMouseState.RightButton == ButtonState.Pressed;
            _wheel = Game1.currentMouseState.ScrollWheelValue - Game1.previousMouseState.ScrollWheelValue;

            if (game.KeysNewlyPressed.Contains(Keys.Escape))
            {
                Game1.SwitchState(Realms.Creator.RealmCreator.PlayMenu, false);
                return;
            }

            if (_wheel != 0 && LogArea.Contains(_mouse))
            {
                _scroll = Math.Max(0, _scroll + Math.Sign(_wheel) * 3);
            }

            for (int i = 0; i < 2; i++) UpdateFighter(i, i == 0 ? PanelA : PanelB);

            if (!(_click || _rclick) || _busy)
            {
                return;
            }
            if (Hit(CenterBtn(0, 0)))
            {
                RunOne();
            }
            else if (Hit(CenterBtn(1, 0)))
            {
                RunBatch();
            }
            else if (Hit(CenterBtn(0, 1)))
            {
                RunCompare(0);
            }
            else if (Hit(CenterBtn(1, 1)))
            {
                RunCompare(1);
            }
            else if (Hit(CenterBtn(0, 2)))
            {
                _batchN = Step(_batchN, _rclick ? -1 : 1);
            }
            else if (Hit(CenterBtn(1, 2)))
            {
                _legacy = !_legacy;
            }
            else if (Hit(CenterBtn(0, 3)))
            {
                var t = _cfg[0];
                _cfg[0] = _cfg[1];
                _cfg[1] = t;
            }
            else if (Hit(CenterBtn(1, 3)))
            {
                Game1.SwitchState(Realms.Creator.RealmCreator.PlayMenu, false);
            }
        }

        static int Step(int n, int dir)
        {
            int[] steps = { 10, 50, 100, 200, 500, 1000, 2000 };
            int i = Array.IndexOf(steps, n);
            if (i < 0)
            {
                i = 3;
            }
            return steps[(i + dir + steps.Length) % steps.Length];
        }

        static bool Hit(Rectangle r) => r.Contains(_mouse);

        // fighter panel
        // each row
        static List<(string label, Func<SimConfig, string> value, Action<SimConfig, int> change)> Rows()
        {
            int Cycle(int v, int d, int n) => ((v + d) % n + n) % n;
            int Clamp(int v, int d, int lo, int hi) => v + d > hi ? lo : v + d < lo ? hi : v + d;
            return new List<(string, Func<SimConfig, string>, Action<SimConfig, int>)>
            {
                ("Race",          c => CombatSimEngine.Races[c.Race].Name,         (c, d) => c.Race = Cycle(c.Race, d, CombatSimEngine.Races.Length)),
                (Loc.En("game1.armor"),         c => CombatSimEngine.ArmorNames[c.Armor],         (c, d) => c.Armor = Cycle(c.Armor, d, CombatSimEngine.ArmorNames.Length)),
                ("Off hand",      c => CombatSimEngine.ShieldNames[c.Shield],       (c, d) => c.Shield = Cycle(c.Shield, d, CombatSimEngine.ShieldNames.Length)),
                ("Weapon",        c => CombatSimEngine.Weapons[c.Weapon].Type + (CombatSimEngine.Weapons[c.Weapon].TwoHanded ? " (2H)" : ""), (c, d) => c.Weapon = Cycle(c.Weapon, d, CombatSimEngine.Weapons.Length)),
                (Loc.En("realmwalker_screens.weapon_metal"),  c => CombatSimEngine.Materials[c.WeaponMat].Name, (c, d) => c.WeaponMat = Cycle(c.WeaponMat, d, CombatSimEngine.Materials.Length)),
                ("Aims at",       c => CombatSimEngine.Strategies[c.Strategy],      (c, d) => c.Strategy = Cycle(c.Strategy, d, CombatSimEngine.Strategies.Length)),
                (Loc.En("game_system.reactions"),     c => CombatSimEngine.Reactions[c.Reaction],       (c, d) => c.Reaction = Cycle(c.Reaction, d, CombatSimEngine.Reactions.Length)),
                ("Strength",      c => c.Str.ToString(),   (c, d) => c.Str = Clamp(c.Str, d, 1, 12)),
                ("Dexterity",     c => c.Dex.ToString(),   (c, d) => c.Dex = Clamp(c.Dex, d, 1, 12)),
                ("Agility",       c => c.Agi.ToString(),   (c, d) => c.Agi = Clamp(c.Agi, d, 1, 12)),
                ("Endurance",     c => c.End.ToString(),   (c, d) => c.End = Clamp(c.End, d, 1, 12)),
                ("Focus",         c => c.Focus.ToString(), (c, d) => c.Focus = Clamp(c.Focus, d, 0, 12)),
                ("Weapon skill",  c => c.WeaponSkill < 0 ? "untrained (-1)" : "level " + c.WeaponSkill,  (c, d) => c.WeaponSkill = Clamp(c.WeaponSkill, d, -1, 10)),
                ("Defense skill", c => c.DefenseSkill < 0 ? "untrained (-1)" : "level " + c.DefenseSkill, (c, d) => c.DefenseSkill = Clamp(c.DefenseSkill, d, -1, 10)),
                ("Spell power",   c => c.SpellPower.ToString(), (c, d) => c.SpellPower = Clamp(c.SpellPower, d, 0, 5)),
            };
        }

        static IEnumerable<(string group, string name, HashSet<string> set)> Toggles(SimConfig c)
        {
            foreach (var s in CombatSimEngine.SpellList) yield return (Loc.En("uilayouts.spells"), s, c.Spells);
            foreach (var s in CombatSimEngine.InvocationList) yield return ("Invocations", s, c.Invocations);
            foreach (var s in CombatSimEngine.SkillList) yield return ("Skills (once per fight)", s, c.Skills);
        }

        static Rectangle RowRect(Rectangle panel, int i) => new Rectangle(panel.X + 20, panel.Y + 64 + i * RowH, panel.Width - 40, RowH - 4);

        static List<(Rectangle r, string group, string name, HashSet<string> set)> ToggleRects(Rectangle panel, SimConfig c)
        {
            var list = new List<(Rectangle, string, string, HashSet<string>)>();
            int y = panel.Y + 64 + Rows().Count * RowH + 10, col = 0; string group = null;
            int w = (panel.Width - 50) / 2;
            foreach (var (g, name, set) in Toggles(c))
            {
                if (g != group)
                {
                    if (col != 0)
                    {
                        y += RowH;
                    }
                    col = 0;
                    group = g;
                    y += 34;
                }
                list.Add((new Rectangle(panel.X + 20 + col * (w + 10), y, w, RowH - 6), g, name, set));
                col++;
                if (col == 2)
                {
                    col = 0;
                    y += RowH;
                }
            }
            return list;
        }

        static void UpdateFighter(int i, Rectangle panel)
        {
            if (!(_click || _rclick) || _busy)
            {
                return;
            }
            int d = _rclick ? -1 : 1;
            var rows = Rows();
            for (int r = 0; r < rows.Count; r++)
                if (RowRect(panel, r).Contains(_mouse))
                {
                    rows[r].change(_cfg[i], d);
                    return;
                }
            foreach (var (rect, _, name, set) in ToggleRects(panel, _cfg[i]))
                if (rect.Contains(_mouse))
                {
                    if (!set.Remove(name))
                    {
                        set.Add(name);
                    }
                    return;
                }
        }

        // running
        static Color LogColor(SimLog k) => k switch
        {
            SimLog.Attack => UITheme.Text,
            SimLog.Avoid => UITheme.Success,
            SimLog.Damage => UITheme.Combat,
            SimLog.Status => UITheme.Notice,
            SimLog.Death => UITheme.Danger,
            SimLog.Spell => UITheme.Arcane,
            _ => UITheme.Lore,
        };

        static void RunOne()
        {
            var r = CombatSimEngine.Run(_cfg[0].Clone(), _cfg[1].Clone(), _seed++, _legacy, true);
            var lines = r.Log.Select(l => (l.text, LogColor(l.kind))).ToList();
            lines.Add(($"Swings A {r.Swings[0]} (landed {r.Landed[0]}), B {r.Swings[1]} (landed {r.Landed[1]}). Energy left A {r.EnergyLeft[0]:0}, B {r.EnergyLeft[1]:0}.", UITheme.TextMuted));
            _pending = lines;
        }

        static void Background(string what, Func<List<(string, Color)>> work)
        {
            _busy = true; _busyText = what;
            Task.Run(() =>
            {
                List<(string, Color)> res;
                try { res = work(); }
                catch (Exception ex) { res = new List<(string, Color)> { ("Simulation crashed: " + ex.Message, UITheme.Danger) }; }
                _pending = res; _busy = false;
            });
        }

        static void RunBatch()
        {
            var a = _cfg[0].Clone(); var b = _cfg[1].Clone(); int n = _batchN, seed = _seed; bool legacy = _legacy; _seed += n;
            Background($"Running {n} fights...", () =>
            {
                var s = CombatSimEngine.Batch(a, b, n, seed * 7, legacy);
                var o = new List<(string, Color)>
                {
                    ($"BATCH: {n} fights, {(legacy ? "LEGACY" : "current")} rules", UITheme.Accent),
                    ("A: " + CombatSimEngine.Describe(a), UITheme.Ally),
                    ("B: " + CombatSimEngine.Describe(b), UITheme.Hostile),
                    ($"A wins {s.WinsA} ({100.0 * s.WinsA / n:0.0}%), B wins {s.WinsB} ({100.0 * s.WinsB / n:0.0}%), draws {s.Draws}.", UITheme.Text),
                    ($"Average fight {s.AvgSeconds:0.0}s. Swings/landed: A {s.AvgSwingsA:0.0}/{s.AvgLandedA:0.0}, B {s.AvgSwingsB:0.0}/{s.AvgLandedB:0.0}.", UITheme.TextMuted),
                    ("How B fell: " + Causes(s.CausesB), UITheme.TextMuted),
                    ("How A fell: " + Causes(s.CausesA), UITheme.TextMuted),
                };
                return o;
            });
        }

        static string Causes(Dictionary<string, int> d) => d.Count == 0 ? "-" : string.Join(", ", d.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"));

        static void RunCompare(int side)
        {
            var a = _cfg[side].Clone(); var b = _cfg[1 - side].Clone(); int n = _batchN, seed = _seed; bool legacy = _legacy; _seed += n;
            string me = side == 0 ? "A" : "B", them = side == 0 ? "B" : "A";
            Background($"Comparing {CombatSimEngine.Strategies.Length} strategies x {n} fights...", () =>
            {
                var rows = CombatSimEngine.CompareStrategies(a, b, n, seed * 7, legacy);
                var o = new List<(string, Color)>
                {
                    ($"STRATEGY COMPARISON for {me}: {n} fights each, {(legacy ? "LEGACY" : "current")} rules", UITheme.Accent),
                    ($"{me}: " + CombatSimEngine.Describe(a), UITheme.Ally),
                    ($"{them} (unchanged): " + CombatSimEngine.Describe(b), UITheme.Hostile),
                    ("", UITheme.Text),
                };
                double best = rows.Max(r => r.stats.WinRateA);
                foreach (var (strategy, s) in rows)
                {
                    string bar = new string('|', (int)Math.Round(s.WinRateA / 4));
                    o.Add(($"{s.WinRateA,5:0.0}%  {bar,-25} {strategy}  ({s.AvgSeconds:0.0}s; {them} mostly: {Top(s.CausesB)})",
                           s.WinRateA >= best - 0.01 ? UITheme.Success : s.WinRateA < 40 ? UITheme.Danger : UITheme.Text));
                }
                return o;
            });
        }

        static string Top(Dictionary<string, int> d) => d.Count == 0 ? "survived" : d.OrderByDescending(k => k.Value).First().Key;

        // draw
        public static void Draw(SpriteBatch sb)
        {
            var small = Game1.BabyShibafont; var large = Game1.Shibafont;
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), UITheme.PanelFillSolid);
            sb.DrawString(large, "COMBAT SIMULATOR  (temporary test tool)", new Vector2(40, 30), UITheme.Accent);
            string hint = "Left click: next value / toggle.  Right click: previous.  Mouse wheel scrolls the log.  Esc: back.";
            sb.DrawString(small, hint, new Vector2(2520 - small.MeasureString(hint).X, 50), UITheme.TextMuted);

            DrawFighter(sb, 0, PanelA, "FIGHTER A", UITheme.Ally);
            DrawFighter(sb, 1, PanelB, "FIGHTER B", UITheme.Hostile);

            UITheme.Panel(sb, Center, "Run", true);
            Btn(sb, CenterBtn(0, 0), "Fight once (full log)");
            Btn(sb, CenterBtn(1, 0), $"Batch: {_batchN} fights");
            Btn(sb, CenterBtn(0, 1), "Compare A's strategies");
            Btn(sb, CenterBtn(1, 1), "Compare B's strategies");
            Btn(sb, CenterBtn(0, 2), $"Fights per batch: {_batchN}  (+/-)");
            Btn(sb, CenterBtn(1, 2), _legacy ? "Rules: LEGACY (pre-fix)" : "Rules: current", _legacy);
            Btn(sb, CenterBtn(0, 3), "Swap A and B");
            Btn(sb, CenterBtn(1, 3), "Back to title");

            var area = LogArea;
            UITheme.Outline(sb, area, UITheme.EdgeDim);
            var wrapped = new List<(string, Color)>();
            foreach (var (text, color) in _out) foreach (var line in Wrap(small, text, area.Width - 20)) wrapped.Add((line, color));
            int lh = small.LineSpacing + 2;
            int visible = (area.Height - 16) / lh;
            if (_busy)
            {
                sb.DrawString(small, _busyText, new Vector2(area.X + 10, area.Y + 8), UITheme.Notice);
                return;
            }
            if (wrapped.Count == 0)
            {
                sb.DrawString(small, "Set up both fighters, then run a fight, a batch, or a strategy comparison.", new Vector2(area.X + 10, area.Y + 8), UITheme.TextMuted);
                return;
            }
            _scroll = Math.Min(_scroll, Math.Max(0, wrapped.Count - visible));
            int start = Math.Max(0, wrapped.Count - visible - _scroll);
            for (int i = 0; i < visible && start + i < wrapped.Count; i++)
                sb.DrawString(small, wrapped[start + i].Item1, new Vector2(area.X + 10, area.Y + 8 + i * lh), wrapped[start + i].Item2);
            if (_scroll > 0)
            {
                sb.DrawString(small, $"(scrolled up {_scroll} lines)", new Vector2(area.Right - 260, area.Bottom - lh - 4), UITheme.TextFaint);
            }
        }

        static void DrawFighter(SpriteBatch sb, int i, Rectangle panel, string title, Color edge)
        {
            var small = Game1.BabyShibafont;
            UITheme.Panel(sb, panel, title, true, edge);
            var c = _cfg[i];
            var rows = Rows();
            for (int r = 0; r < rows.Count; r++)
            {
                var rr = RowRect(panel, r);
                bool hov = rr.Contains(_mouse);
                if (hov)
                {
                    UITheme.Fill(sb, rr, new Color(40, 34, 64, 200));
                }
                float ty = rr.Y + (rr.Height - small.LineSpacing) / 2f;
                sb.DrawString(small, rows[r].label, new Vector2(rr.X + 8, ty), UITheme.TextMuted);
                string v = Fit(small, rows[r].value(c), rr.Width - 230);
                sb.DrawString(small, v, new Vector2(rr.X + 220, ty), hov ? UITheme.Accent : UITheme.Text);
            }
            string group = null;
            foreach (var (rect, g, name, set) in ToggleRects(panel, c))
            {
                if (g != group)
                {
                    group = g;
                    sb.DrawString(small, g, new Vector2(panel.X + 28, rect.Y - 32), UITheme.TextMuted);
                }
                bool on = set.Contains(name), hov = rect.Contains(_mouse);
                UITheme.Panel(sb, rect, null, false, on ? edge : hov ? UITheme.Accent : UITheme.EdgeDim, on ? new Color(40, 34, 64, 245) : new Color(16, 15, 23, 240));
                sb.DrawString(small, (on ? "[x] " : "[ ] ") + name, new Vector2(rect.X + 12, rect.Y + (rect.Height - small.LineSpacing) / 2f), on ? UITheme.Text : UITheme.TextMuted);
            }
        }

        static void Btn(SpriteBatch sb, Rectangle r, string text, bool selected = false)
        {
            bool hov = r.Contains(_mouse) && !_busy;
            UITheme.ButtonFrame(sb, r, hov || selected);
            var f = Game1.BabyShibafont; var size = f.MeasureString(text);
            sb.DrawString(f, text, new Vector2(r.X + (r.Width - size.X) / 2, r.Y + (r.Height - size.Y) / 2), _busy ? UITheme.TextFaint : selected ? UITheme.Notice : UITheme.Text);
        }

        static string Fit(SpriteFont f, string s, float w)
        {
            if (f.MeasureString(s).X <= w)
            {
                return s;
            }
            while (s.Length > 1 && f.MeasureString(s + "...").X > w) s = s.Substring(0, s.Length - 1);
            return s + "...";
        }

        static IEnumerable<string> Wrap(SpriteFont f, string text, float width)
        {
            if (string.IsNullOrEmpty(text))
            {
                yield return "";
                yield break;
            }
            string line = "";
            foreach (var word in text.Split(' '))
            {
                string t = line.Length == 0 ? word : line + " " + word;
                if (f.MeasureString(t).X > width && line.Length > 0)
                {
                    yield return line;
                    line = "    " + word;
                }
                else
                {
                    line = t;
                }
            }
            if (line.Length > 0)
            {
                yield return line;
            }
        }
    }
}
