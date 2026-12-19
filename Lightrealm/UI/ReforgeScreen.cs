using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class ReforgeScreen
    {
        const int ColW = 150, Gap = 10, HeadH = 172, BoxH = 74, BoxGap = 8, PanelY = 150, PanelH = 1140;
        static Architect _who;
        static readonly List<int> _ids = new List<int>();
        static bool _prevDown, _dragging, _copy;
        static (int Item, int Index)? _drag, _confirm;
        static Point _dragFrom;
        static string _note; static double _noteUntil;
        static readonly Color Forge = new Color(235, 130, 60), Iron = new Color(48, 44, 50), Hot = new Color(255, 226, 150);

        public static bool IsOpen => _who != null;
        public static bool CopyMode => _copy;

        public static void Open(Architect a)
        {
            _who = a; _copy = false; _drag = null; _dragging = false; _confirm = null; _note = null;
            _ids.Clear();
            _ids.AddRange(PathForge.Imbued(a).Select(o => o.ID));
        }

        static bool IsStore(Object o) => PathForge.IsStore(_who, o);
        public static void Close() { _who = null; _drag = null; _dragging = false; _confirm = null; }

        public static List<Object> Columns()
        {
            if (_who == null)
            {
                return new List<Object>();
            }
            var carried = PathForge.Carried(_who);
            _ids.RemoveAll(id => !carried.Any(o => o.ID == id));
            foreach (var o in carried.Where(o => o.Imbuements.Count > 0))
                if (!_ids.Contains(o.ID) && _ids.Count < PathForge.MaxColumns)
                {
                    _ids.Add(o.ID);
                }
            var list = _ids.Select(id => carried.First(o => o.ID == id)).ToList();
            if (_who.ImbuementStore != null)
            {
                list.Insert(0, _who.ImbuementStore); // the forger's store, always first
            }
            return list;
        }

        static Rectangle Panel(int n)
        {
            int w = Math.Max(1180, 80 + n * ColW + Math.Max(0, n - 1) * Gap);
            return new Rectangle(1280 - w / 2, PanelY, w, PanelH);
        }
        static Rectangle Column(Rectangle p, int n, int i)
        {
            int inner = n * ColW + Math.Max(0, n - 1) * Gap;
            int x0 = p.Center.X - inner / 2;
            return new Rectangle(x0 + i * (ColW + Gap), p.Y + 150, ColW, p.Bottom - 120 - (p.Y + 150));
        }
        static Rectangle Box(Rectangle col, int k) => new Rectangle(col.X + 4, col.Y + HeadH + 10 + k * (BoxH + BoxGap), col.Width - 8, BoxH);
        static Rectangle DeleteX(Rectangle box) => new Rectangle(box.Right - 24, box.Y + 4, 20, 20);
        static Rectangle CloseBtn(Rectangle p) => new Rectangle(p.Right - 300, p.Bottom - 90, 260, 60);
        static Rectangle CopyBtn(Rectangle p) => new Rectangle(p.X + 40, p.Bottom - 90, 300, 60);
        static int MaxBoxes(Rectangle col) => Math.Max(1, (col.Height - HeadH - 10) / (BoxH + BoxGap));

        static void Note(string s) { _note = s; _noteUntil = Environment.TickCount64 / 1000.0 + 3.5; }

        public static void Update(Game1 game, Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool press = down && !_prevDown, release = !down && _prevDown;
            _prevDown = down;
            if (_who == null)
            {
                return;
            }
            if (Game1.GameWorld == null || !_who.IsAlive || Game1.GameState != "partyturn" || _who.PathOfForgeLevel < 6)
            {
                Close();
                return;
            }
            if (game.KeysNewlyPressed.Contains(Keys.Escape))
            {
                game.KeysNewlyPressed.Remove(Keys.Escape);
                Close();
                return;
            }

            var cols = Columns();
            var p = Panel(cols.Count);
            bool lvl8 = _who.PathOfForgeLevel >= 8;
            if (press)
            {
                bool hit = false;
                if (CloseBtn(p).Contains(m))
                {
                    Close();
                    hit = true;
                }
                else if (lvl8 && CopyBtn(p).Contains(m))
                {
                    _copy = !_copy;
                    _confirm = null;
                    hit = true;
                }
                else
                {
                    for (int i = 0; i < cols.Count && !hit; i++)
                    {
                        var col = Column(p, cols.Count, i);
                        for (int k = 0; k < Math.Min(cols[i].Imbuements.Count, MaxBoxes(col)); k++)
                        {
                            var b = Box(col, k);
                            if (lvl8 && DeleteX(b).Contains(m))
                            {
                                if (_confirm == (cols[i].ID, k))
                                {
                                    _confirm = null;
                                    Do("delete", cols[i], k, null, b.Center.ToVector2(), b.Center.ToVector2());
                                }
                                else
                                {
                                    _confirm = (cols[i].ID, k);
                                    Note(Loc.En("reforge_screen.click_the_x_again_to_break"));
                                }
                                hit = true; break;
                            }
                            if (b.Contains(m))
                            {
                                _drag = (cols[i].ID, k);
                                _dragFrom = m;
                                _dragging = false;
                                _confirm = null;
                                hit = true;
                                break;
                            }
                        }
                    }
                }
                if (!hit)
                {
                    _confirm = null;
                }
            }
            if (down && _drag != null && !_dragging && (Math.Abs(m.X - _dragFrom.X) > 6 || Math.Abs(m.Y - _dragFrom.Y) > 6))
            {
                _dragging = true;
            }
            if (release && _drag.HasValue)
            {
                int fromId = _drag.Value.Item, fromIdx = _drag.Value.Index;
                if (_dragging)
                {
                    int si = cols.FindIndex(o => o.ID == fromId);
                    for (int i = 0; i < cols.Count && si >= 0; i++)
                    {
                        var col = Column(p, cols.Count, i);
                        if (!col.Contains(m) || i == si)
                        {
                            continue;
                        }
                        var from = Box(Column(p, cols.Count, si), fromIdx).Center.ToVector2();
                        int slot = Math.Min(cols[i].Imbuements.Count, MaxBoxes(col) - 1);
                        Do(_copy && lvl8 ? "copy" : "move", cols[si], fromIdx, cols[i], from, Box(col, slot).Center.ToVector2());
                        break;
                    }
                }
                _drag = null; _dragging = false;
            }
            if (down)
            {
                var c = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            }
        }

        public static bool Do(string op, Object src, int index, Object dst, Vector2 from, Vector2 to)
        {
            if (_who == null)
            {
                return false;
            }
            if (PathForge.Refusal(_who, op, src, index, dst) is string why)
            {
                Note(why);
                Fx.DiamondFx.ReforgeUi("refuse", from, to);
                return false;
            }
            bool ok = true;
            if (!TurnActions.InterceptOp("reforge", new { Op = op, From = src.ID, Index = index, To = dst?.ID ?? 0 }))
            {
                ok = PathForge.ApplyOp(_who, op, src.ID, index, dst?.ID ?? 0);
            }
            if (ok)
            {
                Fx.DiamondFx.ReforgeUi(op, from, to);
                Note(op == "move" ? "Moved." : op == "copy" ? Loc.En("reforge_screen.copied_for_fragments", ("copyFragments", PathForge.CopyFragments)) : "Deleted.");
            }
            return ok;
        }

        public static bool DebugDrag(Object src, int index, Object dst, bool copy)
        {
            var cols = Columns(); var p = Panel(cols.Count);
            int si = cols.IndexOf(src), di = cols.IndexOf(dst);
            if (si < 0 || di < 0)
            {
                return false;
            }
            _copy = copy && _who.PathOfForgeLevel >= 8;
            var dc = Column(p, cols.Count, di);
            return Do(_copy ? "copy" : "move", src, index, dst, Box(Column(p, cols.Count, si), index).Center.ToVector2(),
                Box(dc, Math.Min(dst.Imbuements.Count, MaxBoxes(dc) - 1)).Center.ToVector2());
        }

        // drawing
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        // A box's two short lines: what it is, and how strong
        public static (string, string) Short(Imbuement i)
        {
            if (i.IsStrike)
            {
                string eff = i.BuffOrResult switch { "+strike" => $"+{i.FirstPower}% hit", "drain" => $"drain {i.FirstPower}", _ => i.BuffOrResult };
                return ("vs " + i.StrikeState, eff);
            }
            if (i.IsTrigger)
            {
                string on = (i.ConditionOrTrigger ?? "").StartsWith("on") ? "On " + i.ConditionOrTrigger.Substring(2) : Cap(i.ConditionOrTrigger);
                string res = i.BuffOrResult switch { "projectile" => "bolt", "destabilize" => "destabilize", _ => i.BuffOrResult };
                return (on, res);
            }
            string name = i.BuffOrResult switch
            {
                "+attack" => "Attack", "+shield" => "Shield", "+dodge" => "Dodge", "+weaponreaction" => "Parry",
                "+bashpierce" => "Bash/Pierce", "+slashthrash" => "Slash/Thrash", "+stealth" => Loc.En("reforge_screen.stealth"), "+regen" => Loc.En("reforge_screen.regen"),
                _ => Cap((i.BuffOrResult ?? "").TrimStart('+')),
            };
            int pw = Imbuement.EffectivePower(i);
            string power = i.BuffOrResult == "+stealth" ? "slight" : i.BuffOrResult == "+regen" ? $"+{pw} / 3s" : $"+{pw}%";
            return (name, power);
        }

        static void Fit(SpriteBatch sb, SpriteFont f, string s, Vector2 center, float maxW, Color c, float maxScale = 1f)
        {
            if (string.IsNullOrEmpty(s))
            {
                return;
            }
            var sz = f.MeasureString(Loc.Show(s));
            float sc = Math.Min(maxScale, maxW / Math.Max(1, sz.X));
            sb.DrawString(f, Loc.Show(s), center - sz * sc / 2, c, 0, Vector2.Zero, sc, SpriteEffects.None, 0);
        }

        static void DrawIcon(SpriteBatch sb, Object o, Rectangle r)
        {
            Color tint = o.DyedColor != null && o.DyedColor != "none" && Game1.ColorConverter.TryGetValue(o.DyedColor, out var dc) ? dc
                : o.Materials.Count > 0 && Game1.ColorConverter.TryGetValue(o.Materials[0].Color ?? "", out var mc) ? mc : Color.White;
            if (Game1.ItemGridTexture != null && Game1.ItemIndex.TryGetValue(MultiObject.SpriteType(o), out var gp))
            {
                sb.Draw(Game1.ItemGridTexture, r, new Rectangle(gp.X * 64, gp.Y * 64, 64, 64), tint);
            }
            else
            {
                UITheme.Diamond(sb, r.Center.ToVector2(), r.Width * .7f, tint);
            }
        }

        public static void Draw(SpriteBatch sb, Point m)
        {
            if (_who == null || Game1.GameWorld == null)
            {
                return;
            }
            var cols = Columns();
            var p = Panel(cols.Count);
            bool lvl8 = _who.PathOfForgeLevel >= 8;
            float t = (float)(Environment.TickCount64 / 1000.0);
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), new Color(14, 8, 4) * 0.6f);
            UITheme.Panel(sb, p, Loc.En("reforge_screen.reforge"), true, Forge);
            string help = Loc.T("reforge_screen.drag_an_imbuement_onto_another_item", ("choice", (_copy && lvl8 ? Loc.T("reforge_screen.copy_it_fragments", ("copy_fragments", PathForge.CopyFragments)) : Loc.T("reforge_screen.move_it_energy", ("move_cost", PathForge.MoveCost)))), ("reforge_cap", PathForge.ReforgeCap));
            Fit(sb, UITheme.Small, help, new Vector2(p.Center.X, p.Y + 100), p.Width - 80, UITheme.TextMuted);
            if (cols.Count == 0)
            {
                UITheme.EmptyNote(sb, p, Loc.T("reforge_screen.nothing_you_carry_is_imbued"));
            }

            int si = _drag.HasValue ? cols.FindIndex(o => o.ID == _drag.Value.Item) : -1;
            for (int i = 0; i < cols.Count; i++)
            {
                var o = cols[i];
                var col = Column(p, cols.Count, i);
                bool target = _dragging && si >= 0 && i != si && col.Contains(m);
                int cap = PathForge.CapOf(_who, o);
                bool full = o.Imbuements.Count >= cap;
                UITheme.Fill(sb, col, Iron * 0.55f);
                UITheme.Outline(sb, col, target ? (full ? UITheme.Danger : UITheme.Success) : UITheme.EdgeDim, target ? 3 : 1);

                // the item: icon, blessed mark, name, where it is, slots
                var icon = new Rectangle(col.Center.X - 32, col.Y + 10, 64, 64);
                if (o.ItemLevel > 0)
                {
                    float glow = .16f + .08f * MathF.Sin(t * 2.2f + o.ID);
                    UITheme.Diamond(sb, icon.Center.ToVector2(), 84, Forge * glow);
                }
                DrawIcon(sb, o, icon);
                if (o.ItemLevel > 0)
                {
                    var mark = new Vector2(icon.Right + 6, icon.Y + 6);
                    UITheme.Diamond(sb, mark, 16, Hot);
                    Fit(sb, UITheme.Small, Loc.T("reforge_screen.lv", ("item_level", o.ItemLevel)), new Vector2(icon.Right + 8, icon.Bottom - 6), 44, Hot, .7f);
                }
                string nm = IsStore(o) ? Loc.En("reforge_screen.imbuement_store") : Cap(o.Name ?? ((o.Materials.Count > 0 ? o.Materials[0].Name + " " : "") + o.Type));
                Fit(sb, UITheme.Small, nm, new Vector2(col.Center.X, col.Y + 96), col.Width - 10, UITheme.Text, .85f);
                string where = IsStore(o) ? Loc.En("reforge_screen.stored_inert") : (o == _who.MainHeldObject || o == _who.OffHeldObject ? Loc.T("reforge_screen.held") : (_who.Clothing.Contains(o) ? Loc.T("reforge_screen.worn") : Loc.T("reforge_screen.pack")));
                Fit(sb, UITheme.Small, where, new Vector2(col.Center.X, col.Y + 124), col.Width - 10, UITheme.TextFaint, .7f);
                Fit(sb, UITheme.Small, $"{o.Imbuements.Count}/{cap}", new Vector2(col.Center.X, col.Y + 150), col.Width - 10,
                    o.Imbuements.Count > cap ? UITheme.Divine : full ? UITheme.Notice : UITheme.Success, .8f);

                int shown = Math.Min(o.Imbuements.Count, MaxBoxes(col));
                for (int k = 0; k < shown; k++)
                {
                    var b = Box(col, k);
                    bool dragged = _dragging && si == i && _drag?.Index == k;
                    DrawBox(sb, o.Imbuements[k], b, b.Contains(m) && !_dragging, dragged ? .3f : 1f, lvl8, _confirm == (o.ID, k), m);
                }
                if (o.Imbuements.Count > shown)
                {
                    Fit(sb, UITheme.Small, Loc.T("reforge_screen.more", ("value", o.Imbuements.Count - shown)), new Vector2(col.Center.X, col.Bottom - 10), col.Width, UITheme.TextMuted, .7f);
                }
            }

            // bottom bar: copy toggle (LVL 8), what you have, close
            if (lvl8)
            {
                var cb = CopyBtn(p);
                UITheme.ButtonFrame(sb, cb, cb.Contains(m), _copy);
                if (_copy)
                {
                    UITheme.Outline(sb, cb, Hot, 2);
                }
                Fit(sb, UITheme.Large, (_copy ? Loc.T("reforge_screen.copy_on") : Loc.T("reforge_screen.copy_off")), cb.Center.ToVector2(), cb.Width - 20, _copy ? Hot : UITheme.Text, .8f);
            }
            string have = Loc.T("reforge_screen.energy", ("energy", string.Format("{0:0}", _who.Energy)), ("choice", (lvl8 ? Loc.T("reforge_screen.fragments", ("fragment_worth", PathForge.FragmentWorth(_who))) : "")));
            Fit(sb, UITheme.Small, have, new Vector2(p.Center.X, p.Bottom - 74), 600, UITheme.TextMuted);
            if (_note != null && Environment.TickCount64 / 1000.0 < _noteUntil)
            {
                Fit(sb, UITheme.Small, _note, new Vector2(p.Center.X, p.Bottom - 40), 900, UITheme.Notice);
            }
            var xb = CloseBtn(p);
            UITheme.ButtonFrame(sb, xb, xb.Contains(m), false);
            Fit(sb, UITheme.Large, Loc.T("reforge_screen.close"), xb.Center.ToVector2(), xb.Width - 20, UITheme.Text, .8f);

            // the dragged box follows the mouse; a tooltip for the hovered one
            if (_dragging && si >= 0 && _drag.Value.Index < cols[si].Imbuements.Count)
            {
                DrawBox(sb, cols[si].Imbuements[_drag.Value.Index], new Rectangle(m.X - (ColW - 8) / 2, m.Y - BoxH / 2, ColW - 8, BoxH), true, .9f, false, false, m);
            }
            else
            {
                for (int i = 0; i < cols.Count; i++)
                {
                    var col = Column(p, cols.Count, i);
                    for (int k = 0; k < Math.Min(cols[i].Imbuements.Count, MaxBoxes(col)); k++)
                        if (Box(col, k).Contains(m))
                        {
                            Tooltip(sb, cols[i].Imbuements[k].GetDescription(), m);
                        }
                }
            }
        }

        static void DrawBox(SpriteBatch sb, Imbuement imb, Rectangle b, bool hover, float alpha, bool canDelete, bool confirming, Point m)
        {
            Color edge = confirming ? UITheme.Danger : imb.IsActive ? Forge : UITheme.EdgeDim;
            UITheme.Fill(sb, b, (confirming ? new Color(70, 16, 12) : hover ? new Color(62, 44, 30) : new Color(30, 26, 30)) * alpha);
            UITheme.Outline(sb, b, edge * alpha, hover || confirming ? 2 : 1);
            var (a, c) = Short(imb);
            Fit(sb, UITheme.Small, a, new Vector2(b.Center.X - (canDelete ? 8 : 0), b.Y + 22), b.Width - (canDelete ? 34 : 12), UITheme.Text * alpha, .8f);
            Fit(sb, UITheme.Small, c, new Vector2(b.Center.X, b.Y + 52), b.Width - 12, (imb.IsActive ? Hot : UITheme.TextMuted) * alpha, .8f);
            if (canDelete)
            {
                var x = DeleteX(b);
                Color xc = (x.Contains(m) || confirming ? UITheme.Danger : UITheme.TextFaint) * alpha;
                UITheme.Line(sb, new Vector2(x.X + 4, x.Y + 4), new Vector2(x.Right - 4, x.Bottom - 4), xc, 2);
                UITheme.Line(sb, new Vector2(x.Right - 4, x.Y + 4), new Vector2(x.X + 4, x.Bottom - 4), xc, 2);
            }
        }

        static void Tooltip(SpriteBatch sb, string text, Point m)
        {
            var lines = UITheme.Wrap(UITheme.Small, text ?? "", 520);
            float lh = UITheme.Small.LineSpacing;
            int h = (int)(lines.Count * lh) + 24, w = 560;
            var r = new Rectangle(Math.Min(m.X + 24, 2560 - w - 10), Math.Min(m.Y + 24, 1440 - h - 10), w, h);
            UITheme.Fill(sb, r, UITheme.PanelFillSolid * 0.96f);
            UITheme.Outline(sb, r, Forge, 1);
            for (int i = 0; i < lines.Count; i++) sb.DrawString(UITheme.Small, Loc.Show(lines[i]), new Vector2(r.X + 20, r.Y + 12 + i * lh), UITheme.Text);
        }
    }
}
