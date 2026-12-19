using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Realms.Script;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms.Creator
{
    public sealed class CodeEditor
    {
        public List<string> Lines = new() { "" };
        public int Line, Col, Scroll;
        (int L, int C)? _anchor;
        readonly List<(string text, int l, int c)> _undo = new(), _redo = new();
        public bool Focused;
        public string Text => string.Join("\n", Lines);
        const string Indent = "    ";

        public void Load(string text)
        {
            Lines = (text ?? "").Replace("\r", "").Split('\n').ToList();
            if (Lines.Count == 0)
            {
                Lines.Add("");
            }
            Line = Col = Scroll = 0; _anchor = null; _undo.Clear(); _redo.Clear();
        }

        static SpriteFont F => Game1.BabyShibafont;
        static int LH => F.LineSpacing + 4;
        const int Gutter = 76;

        // positions and selection
        (int L, int C) Pos => (Line, Col);
        bool HasSel => _anchor != null && _anchor.Value != Pos;
        ((int L, int C) a, (int L, int C) b) Sel()
        {
            var a = _anchor ?? Pos; var b = Pos;
            return (a.L < b.L || (a.L == b.L && a.C <= b.C)) ? (a, b) : (b, a);
        }
        string SelectedText()
        {
            if (!HasSel)
            {
                return "";
            }
            var (a, b) = Sel();
            if (a.L == b.L)
            {
                return Lines[a.L].Substring(a.C, b.C - a.C);
            }
            var parts = new List<string> { Lines[a.L].Substring(a.C) };
            for (int i = a.L + 1; i < b.L; i++) parts.Add(Lines[i]);
            parts.Add(Lines[b.L].Substring(0, b.C));
            return string.Join("\n", parts);
        }
        void Clamp() { Line = Math.Clamp(Line, 0, Lines.Count - 1); Col = Math.Clamp(Col, 0, Lines[Line].Length); }

        void Snapshot()
        {
            _undo.Add((Text, Line, Col));
            if (_undo.Count > 300)
            {
                _undo.RemoveAt(0);
            }
            _redo.Clear();
        }

        void DeleteSel()
        {
            if (!HasSel)
            {
                return;
            }
            var (a, b) = Sel();
            string head = Lines[a.L].Substring(0, a.C), tail = Lines[b.L].Substring(b.C);
            Lines.RemoveRange(a.L, b.L - a.L + 1);
            Lines.Insert(a.L, head + tail);
            Line = a.L; Col = a.C; _anchor = null;
        }

        // Types text at the cursor (replacing the selection)
        public void Insert(string s)
        {
            DeleteSel();
            s = s.Replace("\r", "").Replace("\t", Indent);
            var parts = s.Split('\n');
            string head = Lines[Line].Substring(0, Col), tail = Lines[Line].Substring(Col);
            if (parts.Length == 1)
            {
                Lines[Line] = head + s + tail;
                Col += s.Length;
                return;
            }
            Lines[Line] = head + parts[0];
            for (int i = 1; i < parts.Length; i++) Lines.Insert(Line + i, parts[i] + (i == parts.Length - 1 ? tail : ""));
            Line += parts.Length - 1; Col = parts[^1].Length;
        }

        static string LeadingSpace(string s) => s.Substring(0, s.Length - s.TrimStart(' ').Length);

        // input
        static readonly Dictionary<Keys, long> _held = new();
        static readonly Keys[] Repeatable = { Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Back, Keys.Delete, Keys.PageUp, Keys.PageDown, Keys.Enter };

        static List<Keys> FrameKeys()
        {
            var kb = Keyboard.GetState();
            var keys = ScreenKit.Keys.ToList();
            long now = Environment.TickCount64;
            foreach (var k in Repeatable)
            {
                if (!kb.IsKeyDown(k))
                {
                    _held.Remove(k);
                    continue;
                }
                if (!_held.TryGetValue(k, out long since))
                {
                    _held[k] = now + 400;
                    continue;
                }
                if (now >= since)
                {
                    if (!keys.Contains(k))
                    {
                        keys.Add(k);
                    }
                    _held[k] = now + 35;
                }
            }
            return keys;
        }

        static string CharFor(Keys k, bool shift)
        {
            if (k >= Keys.A && k <= Keys.Z)
            {
                return shift ? k.ToString() : k.ToString().ToLowerInvariant();
            }
            if (k >= Keys.D0 && k <= Keys.D9)
            {
                return shift ? ")!@#$%^&*("[(int)(k - Keys.D0)].ToString() : ((int)(k - Keys.D0)).ToString();
            }
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9)
            {
                return ((int)(k - Keys.NumPad0)).ToString();
            }
            return k switch
            {
                Keys.Space => " ",
                Keys.OemPeriod or Keys.Decimal => shift ? ">" : ".",
                Keys.OemComma => shift ? "<" : ",",
                Keys.OemMinus or Keys.Subtract => shift ? "_" : "-",
                Keys.OemPlus => shift ? "+" : "=",
                Keys.Add => "+", Keys.Multiply => "*", Keys.Divide => "/",
                Keys.OemQuestion => shift ? "?" : "/",
                Keys.OemSemicolon => shift ? ":" : ";",
                Keys.OemQuotes => shift ? "\"" : "'",
                Keys.OemOpenBrackets => shift ? "{" : "[",
                Keys.OemCloseBrackets => shift ? "}" : "]",
                Keys.OemPipe or Keys.OemBackslash => shift ? "|" : "\\",
                Keys.OemTilde => shift ? "~" : "`",
                _ => null,
            };
        }

        static readonly Dictionary<char, char> Pairs = new() { ['('] = ')', ['['] = ']', ['{'] = '}', ['"'] = '"' };

        (int L, int C) PosAt(Rectangle area, Point m)
        {
            int l = Math.Clamp(Scroll + (m.Y - area.Y - 8) / LH, 0, Lines.Count - 1);
            string s = Lines[l]; int x = m.X - (area.X + Gutter + 10), c = 0;
            while (c < s.Length && F.MeasureString(s.Substring(0, c + 1)).X - F.MeasureString(s[c].ToString()).X / 2 < x) c++;
            return (l, c);
        }

        int VisibleLines(Rectangle area) => Math.Max(1, (area.Height - 16) / LH);

        public bool Update(Rectangle area)
        {
            var kbs = Keyboard.GetState();
            bool ctrl = kbs.IsKeyDown(Keys.LeftControl) || kbs.IsKeyDown(Keys.RightControl);
            bool shift = kbs.IsKeyDown(Keys.LeftShift) || kbs.IsKeyDown(Keys.RightShift);
            bool alt = kbs.IsKeyDown(Keys.LeftAlt) || kbs.IsKeyDown(Keys.RightAlt);
            var m = ScreenKit.Mouse;
            if (ScreenKit.Hover(area) && ScreenKit.Scroll != 0)
            {
                Scroll = Math.Clamp(Scroll + ScreenKit.Scroll * 3, 0, Math.Max(0, Lines.Count - 3));
            }
            if (ScreenKit.Click)
            {
                Focused = ScreenKit.Hover(area);
                if (Focused)
                {
                    var p = PosAt(area, m);
                    if (shift)
                    {
                        _anchor ??= Pos;
                    }
                    else
                    {
                        _anchor = p;
                    }
                    (Line, Col) = p;
                }
            }
            else if (Focused && Game1.currentMouseState.LeftButton == ButtonState.Pressed && ScreenKit.Hover(area))
            {
                var p = PosAt(area, m);
                _anchor ??= Pos;
                (Line, Col) = p;
            }
            if (!Focused)
            {
                return false;
            }

            string before = Text;
            var keys = FrameKeys();
            void Move(Action go)
            {
                if (shift)
                {
                    _anchor ??= Pos;
                }
                else if (HasSel)
                {
                }
                else
                {
                    _anchor = null;
                }
                go();
                if (!shift)
                {
                    _anchor = null;
                }
                Clamp();
            }
            foreach (var k in keys)
            {
                switch (k)
                {
                    case Keys.Escape: Focused = false; return false;
                    case Keys.Left when ctrl: Move(() => WordLeft()); continue;
                    case Keys.Right when ctrl: Move(() => WordRight()); continue;
                    case Keys.Up when alt: MoveLines(-1); continue;
                    case Keys.Down when alt: MoveLines(1); continue;
                    case Keys.Left:
                        if (HasSel && !shift)
                        {
                            var (a, _) = Sel();
                            (Line, Col) = a;
                            _anchor = null;
                        }
                        else
                        {
                            Move(() => { if (Col > 0) Col--; else if (Line > 0) { Line--; Col = Lines[Line].Length; } });
                        }
                        continue;
                    case Keys.Right:
                        if (HasSel && !shift)
                        {
                            var (_, b) = Sel();
                            (Line, Col) = b;
                            _anchor = null;
                        }
                        else
                        {
                            Move(() => { if (Col < Lines[Line].Length) Col++; else if (Line < Lines.Count - 1) { Line++; Col = 0; } });
                        }
                        continue;
                    case Keys.Up: Move(() => { if (Line > 0) Line--; }); continue;
                    case Keys.Down: Move(() => { if (Line < Lines.Count - 1) Line++; }); continue;
                    case Keys.PageUp: Move(() => Line -= VisibleLines(area)); continue;
                    case Keys.PageDown: Move(() => Line += VisibleLines(area)); continue;
                    case Keys.Home when ctrl: Move(() => { Line = 0; Col = 0; }); continue;
                    case Keys.End when ctrl: Move(() => { Line = Lines.Count - 1; Col = Lines[Line].Length; }); continue;
                    case Keys.Home: Move(() => { int first = LeadingSpace(Lines[Line]).Length; Col = Col == first ? 0 : first; }); continue;
                    case Keys.End: Move(() => Col = Lines[Line].Length); continue;
                }
                if (ctrl)
                {
                    switch (k)
                    {
                        case Keys.A: _anchor = (0, 0); Line = Lines.Count - 1; Col = Lines[Line].Length; break;
                        case Keys.C:
                            if (HasSel)
                            {
                                ClipboardSet(SelectedText());
                            }
                            else
                            {
                                ClipboardSet(Lines[Line] + "\n");
                            }
                            break;
                        case Keys.X:
                            Snapshot();
                            if (HasSel)
                            {
                                ClipboardSet(SelectedText());
                                DeleteSel();
                            }
                            else
                            {
                                ClipboardSet(Lines[Line] + "\n");
                                DeleteLine();
                            }
                            break;
                        case Keys.V:
                            {
                                var clip = MultiplayerScreens.PasteFromClipboard();
                                if (clip != null)
                                {
                                    Snapshot();
                                    Insert(clip);
                                }
                                break;
                            }
                        case Keys.Z when shift: Redo(); break;
                        case Keys.Z: Undo(); break;
                        case Keys.Y: Redo(); break;
                        case Keys.D: Snapshot(); Duplicate(); break;
                        case Keys.K when shift: Snapshot(); DeleteLine(); break;
                        case Keys.L: Snapshot(); DeleteLine(); break;
                        case Keys.OemQuestion: case Keys.Divide: Snapshot(); ToggleComment(); break;
                        case Keys.OemCloseBrackets: Snapshot(); IndentLines(1); break;
                        case Keys.OemOpenBrackets: Snapshot(); IndentLines(-1); break;
                        case Keys.Back:
                            Snapshot();
                            if (!HasSel)
                            {
                                _anchor = Pos;
                                WordLeft();
                            }
                            DeleteSel();
                            break;
                        case Keys.Delete:
                            Snapshot();
                            if (!HasSel)
                            {
                                _anchor = Pos;
                                WordRight();
                            }
                            DeleteSel();
                            break;
                    }
                    continue;
                }
                switch (k)
                {
                    case Keys.Tab:
                        Snapshot();
                        if (shift || (HasSel && Sel().a.L != Sel().b.L))
                        {
                            IndentLines(shift ? -1 : 1);
                        }
                        else
                        {
                            Insert(Indent.Substring((Col % 4)));
                        }
                        continue;
                    case Keys.Enter:
                    {
                        Snapshot();
                        DeleteSel();
                        string cur = Lines[Line], ind = LeadingSpace(cur);
                        bool open = Col > 0 && cur[Col - 1] == '{', close = Col < cur.Length && cur[Col] == '}';
                        if (open && close)
                        {
                            Insert("\n" + ind + Indent + "\n" + ind);
                            Line--;
                            Col = (ind + Indent).Length;
                        }
                        else
                        {
                            Insert("\n" + ind + (open ? Indent : ""));
                        }
                        continue;
                    }
                    case Keys.Back:
                        Snapshot();
                        if (HasSel)
                        {
                            DeleteSel();
                        }
                        else if (Col > 0)
                        {
                            string s = Lines[Line];
                            bool pair = Col < s.Length && Pairs.TryGetValue(s[Col - 1], out char close) && s[Col] == close;
                            int n = s.Substring(0, Col).Trim().Length == 0 && Col % 4 == 0 && Col >= 4 ? 4 : 1;   // a whole indent at once
                            Lines[Line] = s.Remove(Col - n, n + (pair ? 1 : 0)); Col -= n;
                        }
                        else if (Line > 0)
                        {
                            Col = Lines[Line - 1].Length;
                            Lines[Line - 1] += Lines[Line];
                            Lines.RemoveAt(Line);
                            Line--;
                        }
                        continue;
                    case Keys.Delete:
                        Snapshot();
                        if (HasSel)
                        {
                            DeleteSel();
                        }
                        else if (Col < Lines[Line].Length)
                        {
                            Lines[Line] = Lines[Line].Remove(Col, 1);
                        }
                        else if (Line < Lines.Count - 1)
                        {
                            Lines[Line] += Lines[Line + 1];
                            Lines.RemoveAt(Line + 1);
                        }
                        continue;
                }
                var ch = CharFor(k, shift);
                if (ch == null)
                {
                    continue;
                }
                Snapshot();
                char c0 = ch[0];
                string line = Lines[Line];
                // typing a closer that's already there steps over it
                if ((c0 is ')' or ']' or '}' or '"') && !HasSel && Col < line.Length && line[Col] == c0)
                {
                    Col++;
                    continue;
                }
                if (Pairs.TryGetValue(c0, out char closer) && (Col >= line.Length || !char.IsLetterOrDigit(line[Col])) && !(c0 == '"' && line.Count(x => x == '"') % 2 == 1))
                {
                    if (HasSel)
                    {
                        var t = SelectedText();
                        Insert(c0 + t + closer);
                    } // wrap the selection
                    else
                    {
                        Insert(ch + closer);
                        Col--;
                    }
                    continue;
                }
                // a } typed on an otherwise empty line goes back one indent
                if (c0 == '}' && line.Trim().Length == 0 && line.Length >= 4 && Col == line.Length)
                {
                    Lines[Line] = line.Substring(4);
                    Col -= 4;
                }
                Insert(ch);
            }
            Clamp();
            // keep the cursor on screen
            int vis = VisibleLines(area);
            if (Line < Scroll)
            {
                Scroll = Line;
            }
            if (Line >= Scroll + vis)
            {
                Scroll = Line - vis + 1;
            }
            return Text != before;
        }

        void WordLeft()
        {
            if (Col == 0)
            {
                if (Line > 0)
                {
                    Line--;
                    Col = Lines[Line].Length;
                }
                return;
            }
            var s = Lines[Line];
            Col--;
            while (Col > 0 && char.IsWhiteSpace(s[Col])) Col--;
            bool w = char.IsLetterOrDigit(s[Col]) || s[Col] == '_';
            while (Col > 0 && (char.IsLetterOrDigit(s[Col - 1]) || s[Col - 1] == '_') == w && !char.IsWhiteSpace(s[Col - 1])) Col--;
        }
        void WordRight()
        {
            var s = Lines[Line];
            if (Col >= s.Length)
            {
                if (Line < Lines.Count - 1)
                {
                    Line++;
                    Col = 0;
                }
                return;
            }
            bool w = char.IsLetterOrDigit(s[Col]) || s[Col] == '_';
            while (Col < s.Length && (char.IsLetterOrDigit(s[Col]) || s[Col] == '_') == w && !char.IsWhiteSpace(s[Col])) Col++;
            while (Col < s.Length && char.IsWhiteSpace(s[Col])) Col++;
        }

        (int from, int to) SelLines()
        {
            if (!HasSel)
            {
                return (Line, Line);
            }
            var (a, b) = Sel();
            return (a.L, b.C == 0 && b.L > a.L ? b.L - 1 : b.L);
        }

        void IndentLines(int dir)
        {
            var (from, to) = SelLines();
            for (int i = from; i <= to; i++)
            {
                if (dir > 0)
                {
                    Lines[i] = Indent + Lines[i];
                }
                else
                {
                    int n = Math.Min(4, LeadingSpace(Lines[i]).Length);
                    Lines[i] = Lines[i].Substring(n);
                }
            }
            Col = Math.Max(0, Col + (dir > 0 ? 4 : -4));
            if (_anchor is var (al, ac))
            {
                _anchor = (al, Math.Max(0, ac + (dir > 0 ? 4 : -4)));
            }
            Clamp();
        }

        void ToggleComment()
        {
            var (from, to) = SelLines();
            bool all = Enumerable.Range(from, to - from + 1).All(i => Lines[i].TrimStart().StartsWith("//") || Lines[i].Trim().Length == 0);
            for (int i = from; i <= to; i++)
            {
                string s = Lines[i], ind = LeadingSpace(s);
                if (all)
                {
                    var t = s.Substring(ind.Length);
                    if (t.StartsWith("// "))
                    {
                        t = t.Substring(3);
                    }
                    else if (t.StartsWith("//"))
                    {
                        t = t.Substring(2);
                    }
                    Lines[i] = ind + t;
                }
                else if (s.Trim().Length > 0)
                {
                    Lines[i] = ind + "// " + s.Substring(ind.Length);
                }
            }
            Clamp();
        }

        void Duplicate()
        {
            if (HasSel && Sel().a.L == Sel().b.L)
            {
                var t = SelectedText();
                var (_, b) = Sel();
                (Line, Col) = b;
                _anchor = null;
                Insert(t);
                return;
            }
            var (from, to) = SelLines();
            var block = Lines.GetRange(from, to - from + 1);
            Lines.InsertRange(to + 1, block);
            Line += block.Count; _anchor = null; Clamp();
        }

        void DeleteLine()
        {
            var (from, to) = SelLines();
            Lines.RemoveRange(from, to - from + 1);
            if (Lines.Count == 0)
            {
                Lines.Add("");
            }
            Line = Math.Min(from, Lines.Count - 1); _anchor = null; Clamp();
        }

        void MoveLines(int dir)
        {
            var (from, to) = SelLines();
            if (dir < 0 && from == 0 || dir > 0 && to == Lines.Count - 1)
            {
                return;
            }
            Snapshot();
            var block = Lines.GetRange(from, to - from + 1);
            Lines.RemoveRange(from, block.Count);
            Lines.InsertRange(from + dir, block);
            Line += dir;
            if (_anchor is var (al, ac))
            {
                _anchor = (al + dir, ac);
            }
        }

        void Undo()
        {
            if (_undo.Count == 0)
            {
                return;
            }
            _redo.Add((Text, Line, Col));
            var u = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            Restore(u);
        }
        void Redo()
        {
            if (_redo.Count == 0)
            {
                return;
            }
            _undo.Add((Text, Line, Col));
            var u = _redo[^1];
            _redo.RemoveAt(_redo.Count - 1);
            Restore(u);
        }
        void Restore((string text, int l, int c) u) { Lines = u.text.Split('\n').ToList(); Line = u.l; Col = u.c; _anchor = null; Clamp(); }

        static void ClipboardSet(string text)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -Command \"$input | Set-Clipboard\"") { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = System.Diagnostics.Process.Start(psi);
                p.StandardInput.Write(text.Replace("\n", "\r\n"));
                p.StandardInput.Close();
                p.WaitForExit(2000);
            }
            catch { }
        }

        public void GoTo(int line) { Line = Math.Clamp(line, 0, Lines.Count - 1); Col = LeadingSpace(Lines[Line]).Length; _anchor = null; Scroll = Math.Max(0, Line - 5); Focused = true; }

        // drawing
        public static readonly Color CKeyword = new(198, 120, 221), CBuiltin = new(97, 175, 239), CUserFn = new(229, 192, 123),
            CString = new(152, 195, 121), CNumber = new(209, 154, 102), CComment = new(110, 118, 132), CContext = new(224, 108, 117);

        public void Draw(SpriteBatch sb, Rectangle area, int errorLine, ICollection<string> userFunctions, ICollection<string> context)
        {
            UITheme.Fill(sb, area, new Color(16, 16, 24));
            UITheme.Outline(sb, area, Focused ? ScreenKit.CreatorColor : UITheme.EdgeDim, 2);
            UITheme.Fill(sb, new Rectangle(area.X, area.Y, Gutter, area.Height), new Color(22, 22, 32));
            int vis = VisibleLines(area);
            bool inBlock = false;
            for (int i = 0; i < Scroll && i < Lines.Count; i++) inBlock = BlockState(Lines[i], inBlock);
            var (sa, sbb) = Sel();
            for (int i = Scroll; i < Lines.Count && i < Scroll + vis; i++)
            {
                int y = area.Y + 8 + (i - Scroll) * LH;
                int x0 = area.X + Gutter + 10;
                if (i == errorLine)
                {
                    UITheme.Fill(sb, new Rectangle(area.X + 2, y - 2, area.Width - 4, LH), new Color(120, 30, 40) * 0.45f);
                }
                else if (i == Line && Focused)
                {
                    UITheme.Fill(sb, new Rectangle(area.X + Gutter, y - 2, area.Width - Gutter - 2, LH), Color.White * 0.04f);
                }
                var num = (i + 1).ToString();
                ScreenKit.Draw(sb, F, num, new Vector2(area.X + Gutter - 12 - F.MeasureString(num).X, y), i == errorLine ? UITheme.Danger : i == Line ? UITheme.Text : UITheme.TextFaint);
                string s = Lines[i];
                // selection
                if (HasSel && i >= sa.L && i <= sbb.L)
                {
                    int c1 = i == sa.L ? sa.C : 0, c2 = i == sbb.L ? sbb.C : s.Length;
                    float px1 = F.MeasureString(s.Substring(0, c1)).X, px2 = F.MeasureString(s.Substring(0, c2)).X + (i != sbb.L ? 8 : 0);
                    UITheme.Fill(sb, new Rectangle((int)(x0 + px1), y - 2, Math.Max(2, (int)(px2 - px1)), LH), new Color(64, 228, 214) * 0.28f);
                }
                float x = x0;
                foreach (var (text, color) in Colourise(s, ref inBlock, userFunctions, context))
                {
                    if (x > area.Right - 20)
                    {
                        break;
                    }
                    ScreenKit.Draw(sb, F, text, new Vector2(x, y), color);
                    x += F.MeasureString(text).X;
                }
                if (i == Line && Focused && DateTime.Now.Millisecond < 600)
                {
                    UITheme.Fill(sb, new Rectangle((int)(x0 + F.MeasureString(s.Substring(0, Math.Min(Col, s.Length))).X), y - 1, 2, LH - 2), Color.White);
                }
            }
            if (Lines.Count > vis)
            {
                float t = Scroll / (float)Math.Max(1, Lines.Count - vis);
                UITheme.Fill(sb, new Rectangle(area.Right - 8, area.Y + 4 + (int)(t * (area.Height - 48)), 5, 40), UITheme.TextFaint);
            }
        }

        static bool BlockState(string s, bool inBlock)
        {
            int i = 0;
            while (i < s.Length)
            {
                if (inBlock)
                {
                    int e = s.IndexOf("*/", i, StringComparison.Ordinal);
                    if (e < 0)
                    {
                        return true;
                    }
                    inBlock = false;
                    i = e + 2;
                    continue;
                }
                if (s[i] == '"')
                {
                    int e = s.IndexOf('"', i + 1);
                    i = e < 0 ? s.Length : e + 1;
                    continue;
                }
                if (i + 1 < s.Length && s[i] == '/' && s[i + 1] == '/')
                {
                    return false;
                }
                if (i + 1 < s.Length && s[i] == '/' && s[i + 1] == '*')
                {
                    inBlock = true;
                    i += 2;
                    continue;
                }
                i++;
            }
            return inBlock;
        }

        static IEnumerable<(string, Color)> Colourise(string s, ref bool inBlock, ICollection<string> userFns, ICollection<string> context)
        {
            var parts = new List<(string, Color)>();
            int i = 0;
            while (i < s.Length)
            {
                if (inBlock)
                {
                    int e = s.IndexOf("*/", i, StringComparison.Ordinal);
                    if (e < 0)
                    {
                        parts.Add((s.Substring(i), CComment));
                        i = s.Length;
                        break;
                    }
                    parts.Add((s.Substring(i, e + 2 - i), CComment)); i = e + 2; inBlock = false; continue;
                }
                char c = s[i];
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    parts.Add((s.Substring(i), CComment));
                    break;
                }
                if (c == '#')
                {
                    parts.Add((s.Substring(i), CComment));
                    break;
                }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    inBlock = true;
                    continue;
                }
                if (c == '"')
                {
                    int e = i + 1;
                    while (e < s.Length && s[e] != '"')
                    {
                        if (s[e] == '\\')
                        {
                            e++;
                        }
                        e++;
                    }
                    e = Math.Min(s.Length, e + 1);
                    parts.Add((s.Substring(i, e - i), CString)); i = e; continue;
                }
                if (char.IsDigit(c))
                {
                    int e = i;
                    while (e < s.Length && char.IsDigit(s[e])) e++;
                    parts.Add((s.Substring(i, e - i), CNumber));
                    i = e;
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int e = i; while (e < s.Length && (char.IsLetterOrDigit(s[e]) || s[e] == '_')) e++;
                    string w = s.Substring(i, e - i);
                    var col = Lexer.Keywords.Contains(w) ? CKeyword : LumenBuiltins.TryGet(w, out _, out _) ? CBuiltin : userFns.Contains(w) ? CUserFn : context.Contains(w) ? CContext : UITheme.Text;
                    parts.Add((w, col)); i = e; continue;
                }
                int st = i; while (i < s.Length && !char.IsLetterOrDigit(s[i]) && s[i] != '_' && s[i] != '"' && !(s[i] == '/' && i + 1 < s.Length && (s[i + 1] == '/' || s[i + 1] == '*')) && s[i] != '#') i++;
                if (i == st)
                {
                    i++;
                }
                parts.Add((s.Substring(st, i - st), UITheme.TextMuted));
            }
            return parts;
        }
    }
}
