using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms.Creator
{
    public enum FieldKind { Text, Multi, Int, Bool, Choice, List, IdList, Button, Label, Custom }

    public sealed class Field
    {
        public string Label = "";
        public FieldKind Kind;
        public Func<string> Get = () => "";
        public Action<string> Set;
        public Func<IEnumerable<string>> Options;
        public int Min = int.MinValue, Max = int.MaxValue, Step = 1;
        public Func<IList> Items;
        public Func<object, string> ItemLabel = o => o?.ToString() ?? "";
        public Func<object> Add;
        public bool Removable = true;
        public Action Click;
        public string Hint = "";
        public Action Skull;
        public string SkullTip = "";
        public Field WithSkull(Action click, string tip) { Skull = click; SkullTip = tip; return this; }
        // Custom fields: drawn by the caller in its row (a preview)
        public Action<SpriteBatch, Rectangle> Paint;
        public int CustomHeight = 300;
        public static Field Custom(int height, Action<SpriteBatch, Rectangle> paint) => new() { Kind = FieldKind.Custom, CustomHeight = height, Paint = paint };
        public int Height => Kind switch { FieldKind.Custom => CustomHeight, FieldKind.Multi => 260, FieldKind.List or FieldKind.IdList => 70 + Math.Min(6, Items?.Invoke()?.Count ?? 0) * 52, _ => 64 };

        public static Field Text(string label, Func<string> get, Action<string> set, string hint = "") => new() { Label = label, Kind = FieldKind.Text, Get = get, Set = set, Hint = hint };
        public static Field Multi(string label, Func<string> get, Action<string> set, string hint = "") => new() { Label = label, Kind = FieldKind.Multi, Get = get, Set = set, Hint = hint };
        public static Field Int(string label, Func<int> get, Action<int> set, int min, int max, int step = 1) =>
            new() { Label = label, Kind = FieldKind.Int, Get = () => get().ToString(), Set = v => set(int.Parse(v)), Min = min, Max = max, Step = step };
        public static Field Bool(string label, Func<bool> get, Action<bool> set) => new() { Label = label, Kind = FieldKind.Bool, Get = () => get() ? "yes" : "no", Set = v => set(v == "yes") };
        public static Field Choice(string label, Func<string> get, Action<string> set, Func<IEnumerable<string>> options) => new() { Label = label, Kind = FieldKind.Choice, Get = get, Set = set, Options = options };
        public static Field List(string label, Func<IList> items, Func<object, string> itemLabel, Func<object> add, bool removable = true) =>
            new() { Label = label, Kind = FieldKind.List, Items = items, ItemLabel = itemLabel, Add = add, Removable = removable };
        // A list of IDs (members, ...) picked from options
        public static Field Ids(string label, Func<List<string>> items, Func<IEnumerable<string>> options) =>
            new() { Label = label, Kind = FieldKind.IdList, Items = () => items(), ItemLabel = o => o as string, Options = options };
        public static Field Button(string label, Action click, string hint = "") => new() { Label = label, Kind = FieldKind.Button, Click = click, Hint = hint };
        public static Field Note(string text) => new() { Label = text, Kind = FieldKind.Label };
    }

    public static class CreatorUi
    {
        // text focus
        public static string FocusKey;       // which text field takes typing
        static string _buffer;

        static bool Ctrl => Keyboard.GetState().IsKeyDown(Keys.LeftControl) || Keyboard.GetState().IsKeyDown(Keys.RightControl);

        public static void TypeMulti(ref string s, int max)
        {
            if (ScreenKit.Key(Keys.Enter) && s.Length < max)
            {
                s += "\n";
            }
            if (ScreenKit.Key(Keys.Tab) && s.Length < max - 4)
            {
                s += "    ";
            }
            if (Ctrl && ScreenKit.Key(Keys.V))
            {
                var clip = MultiplayerScreens.PasteFromClipboard();
                if (clip != null)
                {
                    s += clip.Replace("\r", "");
                    if (s.Length > max)
                    {
                        s = s.Substring(0, max);
                    }
                }
                return;
            }
            var keys = ScreenKit.Keys.Where(k => k != Keys.Enter && k != Keys.Tab).ToList();
            MultiplayerScreens.Type(ref s, keys, max);
        }

        // modals
        sealed class PickerState { public string Title; public List<string> Options; public Action<string> Done; public string Search = ""; public int Scroll; }
        static PickerState _picker;
        sealed class ConfirmState { public string Text; public Action Yes, No; }
        static ConfirmState _confirm;
        public static bool ModalOpen => _picker != null || _confirm != null;

        public static void Pick(string title, IEnumerable<string> options, Action<string> done) => _picker = new PickerState { Title = title, Options = options.ToList(), Done = done };
        public static void Confirm(string text, Action yes, Action no = null) => _confirm = new ConfirmState { Text = text, Yes = yes, No = no };

        static readonly Rectangle ModalRect = new(780, 180, 1000, 1080);
        static Rectangle PickRow(int i) => new(ModalRect.X + 40, ModalRect.Y + 170 + i * 60, ModalRect.Width - 80, 54);
        static Rectangle ModalCancel => new(ModalRect.Right - 300, ModalRect.Bottom - 90, 260, 64);
        static Rectangle ConfirmRect => new(880, 480, 800, 380);
        static Rectangle ConfirmYes => new(ConfirmRect.X + 60, ConfirmRect.Bottom - 100, 300, 64);
        static Rectangle ConfirmNo => new(ConfirmRect.Right - 360, ConfirmRect.Bottom - 100, 300, 64);

        static List<string> Filtered => _picker.Options.Where(o => string.IsNullOrEmpty(_picker.Search) || o.Contains(_picker.Search, StringComparison.OrdinalIgnoreCase)).ToList();

        // True when a modal took this frame's input
        public static bool UpdateModals()
        {
            if (_confirm != null)
            {
                if (ScreenKit.Pressed(ConfirmYes) || ScreenKit.Key(Keys.Enter))
                {
                    var y = _confirm.Yes;
                    _confirm = null;
                    y();
                }
                else if (ScreenKit.Pressed(ConfirmNo) || ScreenKit.Key(Keys.Escape))
                {
                    var n = _confirm.No;
                    _confirm = null;
                    n?.Invoke();
                }
                return true;
            }
            if (_picker == null)
            {
                return false;
            }
            var p = _picker;
            string before = p.Search;
            MultiplayerScreens.Type(ref p.Search, ScreenKit.Keys.Where(k => k != Keys.Enter && k != Keys.Escape).ToList(), 30);
            var list = Filtered;
            // a new search starts at the top of what it found
            if (p.Search != before)
            {
                p.Scroll = 0;
            }
            if (ScreenKit.Scroll != 0)
            {
                p.Scroll += ScreenKit.Scroll * 3;
            }
            p.Scroll = Math.Clamp(p.Scroll, 0, Math.Max(0, list.Count - 13));
            for (int i = 0; i < 13 && i + p.Scroll < list.Count; i++)
                if (ScreenKit.Pressed(PickRow(i)))
                {
                    _picker = null;
                    p.Done(list[i + p.Scroll]);
                    return true;
                }
            if (ScreenKit.Key(Keys.Enter) && list.Count > 0)
            {
                _picker = null;
                p.Done(list[p.Scroll]);
                return true;
            }
            if (ScreenKit.Pressed(ModalCancel) || ScreenKit.Key(Keys.Escape))
            {
                _picker = null;
            }
            return true;
        }

        public static void DrawModals(SpriteBatch sb)
        {
            if (_picker == null && _confirm == null)
            {
                return;
            }
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.55f);
            if (_confirm != null)
            {
                UITheme.Panel(sb, ConfirmRect, Loc.En("creator_ui.are_you_sure"), true, ScreenKit.CreatorColor);
                ScreenKit.Wrapped(sb, Game1.Shibafont, _confirm.Text, new Rectangle(ConfirmRect.X + 50, ConfirmRect.Y + 90, ConfirmRect.Width - 100, 170), UITheme.Text, center: true);
                ScreenKit.Button(sb, ConfirmYes, "Yes");
                ScreenKit.Button(sb, ConfirmNo, "No");
                return;
            }
            var p = _picker;
            UITheme.Panel(sb, ModalRect, p.Title, true, ScreenKit.CreatorColor);
            ScreenKit.TextBox(sb, new Rectangle(ModalRect.X + 40, ModalRect.Y + 80, ModalRect.Width - 80, 64), p.Search, true, Loc.En("creator_ui.type_to_search"));
            var list = Filtered;
            for (int i = 0; i < 13 && i + p.Scroll < list.Count; i++)
            {
                var r = PickRow(i);
                UITheme.Fill(sb, r, UITheme.PanelFill * (ScreenKit.Hover(r) ? 1f : 0.6f));
                ScreenKit.Draw(sb, Game1.BabyShibafont, list[i + p.Scroll], new Vector2(r.X + 16, r.Y + 12), UITheme.Text);
            }
            if (list.Count == 0)
            {
                ScreenKit.Label(sb, Loc.En("creator_ui.nothing_matches"), ModalRect.X + 40, ModalRect.Y + 180, UITheme.TextMuted);
            }
            ScreenKit.Button(sb, ModalCancel, Loc.EnLabel("button.cancel"));
        }

        // the inspector
        public sealed class InspectorState { public int Scroll; }

        // lays out fields top to bottom in
        public static void Inspector(SpriteBatch sb, Rectangle area, IList<Field> fields, InspectorState st, string key, Action changing, Action<object> select)
        {
            bool update = sb == null;
            if (update && ScreenKit.Hover(area) && ScreenKit.Scroll != 0)
            {
                st.Scroll = Math.Max(0, st.Scroll + ScreenKit.Scroll * 64);
            }
            int y = area.Y - st.Scroll;
            int labelW = Math.Min(300, area.Width / 3);
            for (int fi = 0; fi < fields.Count; fi++)
            {
                var f = fields[fi];
                int h = f.Height;
                var row = new Rectangle(area.X, y, area.Width, h - 8);
                y += h;
                if (row.Bottom < area.Y || row.Y > area.Bottom)
                {
                    continue; // scrolled out
                }
                bool visible = row.Y >= area.Y && row.Bottom <= area.Bottom + 8;
                string fkey = key + "/" + fi + "/" + f.Label;
                var valueRect = new Rectangle(row.X + labelW, row.Y, row.Width - labelW, Math.Min(row.Height, 56));
                if (!update && f.Kind != FieldKind.Button && f.Kind != FieldKind.Label && f.Kind != FieldKind.Custom)
                {
                    ScreenKit.Draw(sb, Game1.BabyShibafont, f.Label, new Vector2(row.X, row.Y + 14), UITheme.TextMuted);
                }
                switch (f.Kind)
                {
                    case FieldKind.Label:
                        if (!update)
                        {
                            ScreenKit.Wrapped(sb, Game1.BabyShibafont, f.Label, row, UITheme.TextMuted);
                        }
                        break;
                    case FieldKind.Custom:
                        if (!update && visible)
                        {
                            try { f.Paint?.Invoke(sb, row); } catch { }
                        }
                        break;
                    case FieldKind.Button:
                    {
                        var br = new Rectangle(row.X, row.Y, row.Width, 56);
                        if (update)
                        {
                            if (visible && ScreenKit.Pressed(br))
                            {
                                f.Click();
                            }
                        }
                        else
                        {
                            ScreenKit.Button(sb, br, f.Label);
                        }
                        break;
                    }
                    case FieldKind.Text:
                    case FieldKind.Multi:
                    {
                        var tr = f.Kind == FieldKind.Multi ? new Rectangle(row.X, row.Y + 50, row.Width, row.Height - 50) : valueRect;
                        bool focused = FocusKey == fkey;
                        if (update)
                        {
                            if (ScreenKit.Click && visible && ScreenKit.Hover(tr) && !focused)
                            {
                                FocusKey = fkey;
                                _buffer = f.Get() ?? "";
                            }
                            else if (ScreenKit.Click && focused && !ScreenKit.Hover(tr))
                            {
                                Commit(f, changing);
                            }
                            if (FocusKey == fkey)
                            {
                                if (f.Kind == FieldKind.Multi)
                                {
                                    TypeMulti(ref _buffer, 8000);
                                }
                                else
                                {
                                    MultiplayerScreens.Type(ref _buffer, ScreenKit.Keys.Where(k => k != Keys.Enter && k != Keys.Escape).ToList(), 200);
                                    if (ScreenKit.Key(Keys.Enter))
                                    {
                                        Commit(f, changing);
                                    }
                                }
                                if (ScreenKit.Key(Keys.Escape))
                                {
                                    FocusKey = null;
                                }
                            }
                        }
                        else
                        {
                            string v = focused ? _buffer : f.Get() ?? "";
                            if (f.Kind == FieldKind.Multi)
                            {
                                UITheme.Fill(sb, tr, UITheme.PanelFillSolid);
                                UITheme.Outline(sb, tr, focused ? ScreenKit.CreatorColor : UITheme.EdgeDim, 2);
                                var lines = v.Split('\n');
                                int max = (tr.Height - 16) / Game1.BabyShibafont.LineSpacing;
                                int start = Math.Max(0, lines.Length - max);
                                for (int i = start; i < lines.Length; i++)
                                    ScreenKit.Draw(sb, Game1.BabyShibafont, lines[i] + (focused && i == lines.Length - 1 && DateTime.Now.Millisecond < 500 ? "|" : ""),
                                        new Vector2(tr.X + 12, tr.Y + 8 + (i - start) * Game1.BabyShibafont.LineSpacing), UITheme.Text);
                                if (v.Length == 0 && !focused)
                                {
                                    ScreenKit.Draw(sb, Game1.BabyShibafont, f.Hint, new Vector2(tr.X + 12, tr.Y + 8), UITheme.TextFaint);
                                }
                            }
                            else
                            {
                                ScreenKit.TextBox(sb, tr, Clip(v, tr.Width - 40), focused, f.Hint);
                            }
                        }
                        break;
                    }
                    case FieldKind.Int:
                    {
                        var minus = new Rectangle(valueRect.X, valueRect.Y, 64, valueRect.Height);
                        var plus = new Rectangle(valueRect.Right - 64, valueRect.Y, 64, valueRect.Height);
                        var skull = f.Skull != null ? new Rectangle(minus.Right + 6, valueRect.Y, 64, valueRect.Height) : Rectangle.Empty;
                        int v = int.TryParse(f.Get(), out var n) ? n : 0;
                        if (update)
                        {
                            if (f.Skull != null && visible && ScreenKit.Pressed(skull))
                            {
                                changing?.Invoke();
                                f.Skull();
                            }
                            int step = Keyboard.GetState().IsKeyDown(Keys.LeftShift) ? f.Step * 10 : f.Step;
                            if (visible && ScreenKit.Pressed(minus) && v > f.Min)
                            {
                                changing?.Invoke();
                                f.Set(Math.Max(f.Min, v - step).ToString());
                            }
                            if (visible && ScreenKit.Pressed(plus) && v < f.Max)
                            {
                                changing?.Invoke();
                                f.Set(Math.Min(f.Max, v + step).ToString());
                            }
                        }
                        else
                        {
                            ScreenKit.Button(sb, minus, "-"); ScreenKit.Button(sb, plus, "+");
                            int left = minus.Right;
                            if (f.Skull != null)
                            {
                                ScreenKit.Button(sb, skull, "");
                                DrawSkull(sb, skull, UITheme.Danger);
                                left = skull.Right;
                                if (ScreenKit.Hover(skull))
                                {
                                    ScreenKit.Draw(sb, Game1.BabyShibafont, f.SkullTip, new Vector2(row.X, row.Y + 40), UITheme.Danger);
                                }
                            }
                            var mid = new Rectangle(left + 6, valueRect.Y, plus.X - left - 12, valueRect.Height);
                            UITheme.Fill(sb, mid, UITheme.PanelFillSolid);
                            var s = v.ToString(); var sz = ScreenKit.Measure(Game1.Shibafont, s);
                            ScreenKit.Draw(sb, Game1.Shibafont, s, new Vector2(mid.Center.X - sz.X / 2, mid.Center.Y - sz.Y / 2), UITheme.Text);
                        }
                        break;
                    }
                    case FieldKind.Bool:
                        if (update)
                        {
                            if (visible && ScreenKit.Pressed(valueRect))
                            {
                                changing?.Invoke();
                                f.Set(f.Get() == "yes" ? "no" : "yes");
                            }
                        }
                        else
                        {
                            ScreenKit.Button(sb, valueRect, f.Get() == "yes" ? "Yes" : "No", true, f.Get() == "yes", ScreenKit.CreatorColor);
                        }
                        break;
                    case FieldKind.Choice:
                        if (update)
                        {
                            if (visible && ScreenKit.Pressed(valueRect))
                            {
                                Pick(f.Label, f.Options(), v => { changing?.Invoke(); f.Set(v); });
                            }
                        }
                        else
                        {
                            ScreenKit.Button(sb, valueRect, string.IsNullOrEmpty(f.Get()) ? "(none)" : f.Get());
                        }
                        break;
                    case FieldKind.List:
                    case FieldKind.IdList:
                    {
                        var items = f.Items() ?? new List<object>();
                        var addRect = new Rectangle(row.Right - 180, row.Y, 180, 52);
                        for (int i = 0; i < items.Count && i < 6; i++)
                        {
                            var ir = new Rectangle(row.X + 20, row.Y + 64 + i * 52, row.Width - 90, 46);
                            var xr = new Rectangle(row.Right - 62, ir.Y, 62, 46);
                            var item = items[i];
                            if (update)
                            {
                                if (!visible)
                                {
                                    continue;
                                }
                                if (f.Kind == FieldKind.List && ScreenKit.Pressed(ir))
                                {
                                    Commit(null, null);
                                    select?.Invoke(item);
                                    return;
                                }
                                if (f.Removable && ScreenKit.Pressed(xr))
                                {
                                    changing?.Invoke();
                                    items.RemoveAt(i);
                                    return;
                                }
                            }
                            else
                            {
                                UITheme.Fill(sb, ir, UITheme.PanelFill * (ScreenKit.Hover(ir) ? 1f : 0.65f));
                                ScreenKit.Draw(sb, Game1.BabyShibafont, Clip(f.ItemLabel(item) ?? "", ir.Width - 30), new Vector2(ir.X + 12, ir.Y + 8), UITheme.Text);
                                if (f.Removable)
                                {
                                    ScreenKit.Button(sb, xr, "x");
                                }
                            }
                        }
                        if (items.Count > 6 && !update)
                        {
                            ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("creator_ui.and_more", ("items", items.Count - 6)), new Vector2(row.X + 20, row.Bottom - 4), UITheme.TextFaint);
                        }
                        bool canAdd = f.Kind == FieldKind.IdList || f.Add != null;
                        if (update)
                        {
                            if (visible && canAdd && ScreenKit.Pressed(addRect))
                            {
                                if (f.Kind == FieldKind.IdList)
                                {
                                    Pick(f.Label, f.Options().Except(items.Cast<string>()), v => { changing?.Invoke(); items.Add(v); });
                                }
                                else
                                {
                                    changing?.Invoke();
                                    var added = f.Add();
                                    if (added != null)
                                    {
                                        items.Add(added);
                                        select?.Invoke(added);
                                    }
                                }
                                return;
                            }
                        }
                        else if (canAdd)
                        {
                            ScreenKit.Button(sb, addRect, Loc.En("creator_ui.add"));
                        }
                        break;
                    }
                }
            }
            if (update)
            {
                st.Scroll = Math.Min(st.Scroll, Math.Max(0, y + st.Scroll - area.Y - area.Height + 40));
            }
        }

        // A little pixel skull (the boss button)
        public static void DrawSkull(SpriteBatch sb, Rectangle r, Color c)
        {
            string[] px =
            {
                ".#####.",
                "#######",
                "#..#..#",
                "#..#..#",
                "###.###",
                ".#####.",
                ".#.#.#.",
            };
            int s = Math.Max(2, Math.Min(r.Width, r.Height) / 10);
            int x0 = r.Center.X - 7 * s / 2, y0 = r.Center.Y - 7 * s / 2;
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 7; x++)
                    if (px[y][x] == '#')
                    {
                        UITheme.Fill(sb, new Rectangle(x0 + x * s, y0 + y * s, s, s), c);
                    }
        }

        static void Commit(Field f, Action changing)
        {
            if (f == null || FocusKey == null)
            {
                FocusKey = null;
                return;
            }
            string v = _buffer;
            FocusKey = null;
            if (v != (f.Get() ?? ""))
            {
                changing?.Invoke();
                f.Set(v);
            }
        }

        public static void Unfocus() { FocusKey = null; }

        public static string Clip(string s, int width)
        {
            s ??= "";
            s = s.Replace('\n', ' ');
            var f = Game1.BabyShibafont;
            if (ScreenKit.Measure(f, s).X <= width)
            {
                return s;
            }
            while (s.Length > 1 && ScreenKit.Measure(f, s + "...").X > width) s = s.Substring(0, s.Length - 1);
            return s + "...";
        }
    }
}
