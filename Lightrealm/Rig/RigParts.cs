// cuts the character sheet into rig parts, ported from the rig lab
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;

namespace Lightrealm.Rig
{
    public sealed class Img
    {
        public readonly int W, H;
        public readonly Color[] D;
        public Img(int w, int h) { W = w; H = h; D = new Color[w * h]; }
        public bool A(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && D[y * W + x].A >= 128;
        public Img Clone() { var o = new Img(W, H); Array.Copy(D, o.D, D.Length); return o; }
        Img _fist;
        // the fist: the forearm art's rows from 35 down (the lab's fistOf)
        public Img Fist => _fist ??= RigParts.Sub(this, (x, y) => y >= 35);
        // opaque bounds, for clipping blits
        int _bx0 = -1, _by0, _bx1, _by1;
        public (int X0, int Y0, int X1, int Y1) Bounds
        {
            get
            {
                if (_bx0 == -1)
                {
                    int a = int.MaxValue, b = int.MaxValue, c = -1, d = -1;
                    for (int y = 0; y < H; y++)
                    {
                        for (int x = 0; x < W; x++)
                        {
                            if (D[y * W + x].A >= 128)
                            {
                                a = Math.Min(a, x);
                                b = Math.Min(b, y);
                                c = Math.Max(c, x);
                                d = Math.Max(d, y);
                            }
                        }
                    }
                    if (c < 0)
                    {
                        a = b = 0;
                        c = d = -1;
                    }
                    _bx0 = a; _by0 = b; _bx1 = c; _by1 = d;
                }
                return (_bx0, _by0, _bx1, _by1);
            }
        }
        public bool Empty => Bounds.X1 < 0;
    }

    // All the pieces one character look is drawn with
    public sealed class BodyParts
    {
        public Img Torso, Head, FLeg, BLeg, FCap, BCap, UArm, Fore, BUArm, BFore, Eye;
        public Img ECap, BECap;   // elbow caps
    }

    // One worn layer split over the rig's parts (any of them may be null)
    public sealed class ItemParts
    {
        public string Name;
        public Img Head, Torso, FLeg, BLeg, FCap, BCap, UArm, Fore, BUArm, BSleeve, BFore;
        public Img ECap, BECap;
    }

    public static class RigParts
    {
        public const int Cell = 50, ELB = 31;
        static Img ElbowCap(Img arm) => Sub(arm, (x, y) => y >= ELB - 2 && y <= ELB + 1);

        static bool[][] _pm;   // part masks by index: t a f k h
        static readonly string Keys = "tafkh";
        static int[] _edge;

        static bool[] Mask(char k)
        {
            _pm ??= new bool[5][];
            int i = Keys.IndexOf(k);
            if (_pm[i] == null)
            {
                var rows = RigData.Masks[k]; var m = new bool[Cell * Cell];
                for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++) m[y * Cell + x] = rows[y][x] == '#';
                _pm[i] = m;
            }
            return _pm[i];
        }
        public static bool On(char k, int x, int y) => x >= 0 && y >= 0 && x < Cell && y < Cell && Mask(k)[y * Cell + x];

        // the lab's image helpers
        public static Img CellAt(int col, int row)
        {
            var o = new Img(Cell, Cell);
            var S = CharacterSheets.Raw; int sw = CharacterSheets.RawWidth, sh = CharacterSheets.RawHeight;
            for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++)
            {
                int sx = col * 51 + x, sy = row * 50 + y;
                if (sx >= sw || sy >= sh)
                {
                    continue;
                }
                // the sheet loads premultiplied
                var c = S[sy * sw + sx];
                if (c.A > 0 && c.A < 255)
                {
                    c = new Color(Math.Min(255, c.R * 255 / c.A), Math.Min(255, c.G * 255 / c.A), Math.Min(255, c.B * 255 / c.A), c.A);
                }
                o.D[y * Cell + x] = c;
            }
            return o;
        }
        public static Img Sub(Img im, Func<int, int, bool> f)
        {
            var o = new Img(im.W, im.H);
            for (int y = 0; y < im.H; y++)
            {
                for (int x = 0; x < im.W; x++)
                {
                    int i = y * im.W + x;
                    if (im.D[i].A >= 128 && f(x, y))
                    {
                        o.D[i] = im.D[i];
                    }
                }
            }
            return o;
        }
        public static Img Uni(Img a, Img b)
        {
            var o = a.Clone();
            for (int i = 0; i < o.D.Length; i++)
            {
                if (o.D[i].A < 128 && b.D[i].A >= 128)
                {
                    o.D[i] = b.D[i];
                }
            }
            return o;
        }
        public static Img Dim(Img im)
        {
            var o = new Img(im.W, im.H);
            for (int i = 0; i < im.D.Length; i++) { var c = im.D[i]; o.D[i] = new Color((byte)(c.R * .55f), (byte)(c.G * .55f), (byte)(c.B * .55f), c.A); }
            return o;
        }
        public static Img Tint(Img im, Color t)
        {
            if (t == Color.White)
            {
                return im;
            }
            var o = new Img(im.W, im.H);
            for (int i = 0; i < im.D.Length; i++) { var c = im.D[i]; o.D[i] = new Color(c.R * t.R / 255, c.G * t.G / 255, c.B * t.B / 255, c.A); }
            return o;
        }
        static Img Shift(Img im, int dx, int dy)
        {
            var o = new Img(im.W, im.H);
            for (int y = 0; y < im.H; y++)
            {
                for (int x = 0; x < im.W; x++)
                {
                    int sx = x - dx, sy = y - dy;
                    if (sx < 0 || sy < 0 || sx >= im.W || sy >= im.H)
                    {
                        continue;
                    }
                    o.D[y * im.W + x] = im.D[sy * im.W + sx];
                }
            }
            return o;
        }
        static (float, float) Cen(Img im)
        {
            float a = 0, b = 0; int n = 0;
            for (int y = 0; y < im.H; y++)
            {
                for (int x = 0; x < im.W; x++)
                {
                    if (im.A(x, y))
                    {
                        a += x;
                        b += y;
                        n++;
                    }
                }
            }
            return n > 0 ? (a / n, b / n) : (25, 25);
        }
        static (int, int) Xr(Func<int, int, bool> on, int y0, int y1)
        {
            int a = 99, b = -1;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    if (on(x, y))
                    {
                        a = Math.Min(a, x);
                        b = Math.Max(b, x);
                    }
                }
            }
            return (a, b);
        }
        static byte Darkest(Img p)
        {
            byte ol = 255;
            foreach (var c in p.D)
            {
                if (c.A >= 128)
                {
                    ol = Math.Min(ol, c.R);
                }
            }
            return ol;
        }

        // areas of the torso / legs that the resting arm hides in the source art
        static int[] Edge()
        {
            if (_edge != null)
            {
                return _edge;
            }
            var edge = new int[Cell]; int prev = -1;
            for (int y = 0; y < Cell; y++)
            {
                int mn = -1;
                for (int x = 0; x < Cell; x++)
                {
                    if (On('t', x, y) && On('a', x, y))
                    {
                        mn = x;
                        break;
                    }
                }
                edge[y] = mn < 0 ? -1 : (prev < 0 ? mn : Math.Max(mn, prev));
                if (mn >= 0)
                {
                    prev = edge[y];
                }
            }
            return _edge = edge;
        }
        static bool HoleT(int x, int y)
        {
            if (y < 0 || y >= Cell)
            {
                return false;
            }
            int e = Edge()[y];
            return e >= 0 && x >= e && On('t', x, y) && On('a', x, y);
        }
        static bool HoleF(int x, int y) => On('f', x, y) && On('a', x, y);
        static bool HoleK(int x, int y) => On('k', x, y) && On('a', x, y);

        static Img Heal(Img P, Func<int, int, bool> hole, bool dirX)
        {
            var o = P.Clone(); byte ol = Darkest(P);
            bool op(int x, int y) => P.A(x, y);
            var filled = new List<(int, int)>();
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
            {
                if (!hole(x, y) || op(x, y))
                {
                    continue;
                }
                (int, int) at(int d) => dirX ? (x + d, y) : (x, y + d);
                bool gap(int d) { var (a, b) = at(d); return hole(a, b) && !op(a, b); }
                int s = 0; while (s > -8 && gap(s - 1)) s--;
                int e = 0; while (e < 8 && gap(e + 1)) e++;
                int L = e - s + 1;
                var (sx, sy) = at(L);
                if (!op(sx, sy) || L > 4)
                {
                    (sx, sy) = at(e + 1);
                }
                if (!op(sx, sy))
                {
                    continue;
                }
                o.D[y * Cell + x] = P.D[sy * Cell + sx];
                filled.Add((x, y));
            }
            }
            foreach (var (x, y) in filled)
            {
                int l = x - 1;
                if (l < 0 || !o.A(l, y))
                {
                    var c = o.D[y * Cell + x];
                    o.D[y * Cell + x] = new Color(ol, ol, ol, c.A);
                }
            }
            // second pass
            bool any = false;
            for (int y = 0; y < Cell && !any; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    if (P.A(x, y))
                    {
                        any = true;
                        break;
                    }
                }
            }
            if (!any)
            {
                return o;
            }
            for (int pass = 0; pass < 14; pass++)
            {
                var add = new List<(int, int, Color)>();
                for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++)
                {
                    if (!hole(x, y) || o.A(x, y))
                    {
                        continue;
                    }
                    // prefer the side the art continues from
                    var order = dirX ? new[] { (1, 0), (0, 1), (0, -1), (-1, 0) } : new[] { (0, 1), (1, 0), (-1, 0), (0, -1) };
                    foreach (var (dx, dy) in order)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= Cell || ny >= Cell || !o.A(nx, ny))
                        {
                            continue;
                        }
                        var c = o.D[ny * Cell + nx];
                        if (c.R == ol && c.G == ol && c.B == ol)
                        {
                            continue; // never spread the outline inward
                        }
                        add.Add((x, y, c)); break;
                    }
                }
                if (add.Count == 0)
                {
                    break;
                }
                foreach (var (x, y, c) in add) o.D[y * Cell + x] = c;
            }
            return o;
        }

        static Img BackLegOutline(Img P)
        {
            var o = P.Clone(); byte ol = Darkest(P);
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 1; x < Cell; x++)
                if (P.A(x, y) && !P.A(x - 1, y) && On('f', x - 1, y) && On('k', x - 1, y))
                {
                    o.D[y * Cell + x - 1] = new Color(ol, ol, ol, (byte)255);
                }
            }
            return o;
        }

        static Img Cap(Img torso, Func<int, int, bool> legOn)
        {
            var (x0, x1) = Xr(legOn, 36, 39);
            return Sub(torso, (x, y) => y >= 31 && y < 38 && x >= x0 && x <= x1);
        }

        public static BodyParts Body(int race, int sex)
        {
            var b = CellAt(race * 2 + sex, 0);
            Img m(char k) => Sub(b, (x, y) => On(k, x, y));
            var arm = m('a');
            bool un(int x, int y) => !On('t', x, y) && !On('a', x, y) && !On('f', x, y) && !On('k', x, y) && !On('h', x, y);
            var tor = Heal(Sub(b, (x, y) => (On('t', x, y) && !On('a', x, y)) || un(x, y)), HoleT, true);
            var fl = Heal(Sub(b, (x, y) => On('f', x, y) && !On('a', x, y)), HoleF, false);
            var bl = BackLegOutline(Heal(Sub(b, (x, y) => On('k', x, y) && !On('f', x, y) && !On('a', x, y)), HoleK, false));
            var uarm = Sub(arm, (x, y) => y < ELB); var fore = Sub(arm, (x, y) => y >= ELB);
            return new BodyParts
            {
                Torso = tor, Head = m('h'), FLeg = fl, BLeg = bl, FCap = Cap(tor, fl.A), BCap = Cap(tor, bl.A),
                UArm = uarm, Fore = fore, BUArm = Dim(uarm), BFore = Dim(fore), Eye = CellAt(race, 1),
                ECap = ElbowCap(arm), BECap = Dim(ElbowCap(arm)),
            };
        }

        static readonly Regex HeadWear = new(@"hat|helmet|hood|flair"), Hands = new(@"glove|gauntlet|wristwrap"), Feet = new(@"boot|shoe"),
            Low = new(@"\b(skirt|kilt|pants|shorts|leggings|undergarment)\b"), Cape = new(@"\b(cape|cloak)\b"),
            Dress = new(@"\b(skirt|kilt)\b");   // (robe: back to the original two-leg art, 12-09)

        // Split one worn layer over the parts (the lab's itemParts)
        public static ItemParts Item(string name, Img im, Func<string, Img> cellOf)
        {
            var o = new ItemParts { Name = name };
            if (im.Empty)
            {
                return o;
            }
            // A cape (front or back layer) is one cloth
            if (Cape.IsMatch(name))
            {
                o.Torso = Heal(im, HoleT, true);
                return o;
            }
            var bb = im.Bounds; float cy = (bb.Y0 + bb.Y1) / 2f;
            if (cy < 22 || (HeadWear.IsMatch(name) && cy < 28))
            {
                o.Head = im;
                return o;
            }
            if (Hands.IsMatch(name))
            {
                if (name.StartsWith("right"))
                {
                    o.Fore = im;
                }
                else
                {
                    var r = cellOf(name.Replace("left", "right"));
                    var c0 = Cen(im); var c1 = r != null && !r.Empty ? Cen(r) : (c0.Item1 - 7, c0.Item2 + 1.5f);
                    o.BFore = Dim(Shift(im, (int)Math.Round(c1.Item1 - c0.Item1), (int)Math.Round(c1.Item2 - c0.Item2)));
                }
                return o;
            }
            if (Feet.IsMatch(name))
            {
                if (name.StartsWith("right"))
                {
                    o.FLeg = im;
                }
                else
                {
                    o.BLeg = im;
                }
                return o;
            }
            bool low = Low.IsMatch(name), robe = name.Contains("robe");
            bool inF(int x, int y) => On('f', x, y);
            bool inB(int x, int y) => !On('f', x, y) && On('k', x, y);
            bool inA(int x, int y) => !low && !(robe && y >= 34) && !On('f', x, y) && !On('k', x, y) && On('a', x, y);
            bool rest(int x, int y) => !inF(x, y) && !inB(x, y) && !inA(x, y);
            // a skirt or kilt is one cloth below the waist
            if (Dress.IsMatch(name))
            {
                o.UArm = Sub(im, (x, y) => inA(x, y) && y < ELB); o.Fore = Sub(im, (x, y) => inA(x, y) && y >= ELB);
                o.Torso = Heal(Sub(im, (x, y) => !inA(x, y)), HoleT, true);
                o.Torso = Uni(o.Torso, Heal(Sub(im, (x, y) => !inA(x, y) && On('f', x, y)), HoleF, false));
                o.BUArm = Dim(o.UArm); o.BSleeve = Dim(o.Fore);
                var dsl = Sub(im, inA); o.ECap = ElbowCap(dsl); o.BECap = Dim(o.ECap);
                return o;
            }
            o.FLeg = Sub(im, inF); o.BLeg = Sub(im, inB);
            o.UArm = Sub(im, (x, y) => inA(x, y) && y < ELB); o.Fore = Sub(im, (x, y) => inA(x, y) && y >= ELB);
            o.Torso = Sub(im, (x, y) => rest(x, y) && y < 38);
            // the garment art was drawn with the hand on top of it: paint in what sits under the hand
            o.Torso = Heal(o.Torso, HoleT, true); o.FLeg = Heal(o.FLeg, HoleF, false); o.BLeg = Heal(o.BLeg, HoleK, false);
            // hems below the hip follow the nearest leg
            o.FLeg = Uni(o.FLeg, Sub(im, (x, y) => rest(x, y) && y >= 38 && x <= 25));
            o.BLeg = Uni(o.BLeg, Sub(im, (x, y) => rest(x, y) && y >= 38 && x > 25));
            o.FCap = Cap(o.Torso, (x, y) => On('f', x, y)); o.BCap = Cap(o.Torso, (x, y) => On('k', x, y));
            o.BUArm = Dim(o.UArm); o.BSleeve = Dim(o.Fore);
            var sleeve = Sub(im, inA); o.ECap = ElbowCap(sleeve); o.BECap = Dim(o.ECap);
            return o;
        }

        static readonly Dictionary<(string, Color), Img> _weapons = new();
        public static Img Weapon(string name, Color tint)
        {
            if (_weapons.TryGetValue((name, tint), out var hit))
            {
                return hit;
            }
            var art = RigData.Weapons[name];
            const int WZ = 96, c = WZ / 2;
            var px = new Dictionary<(int, int), int>();
            foreach (var q in art.Px) px[(q.X, q.Y)] = q.Shade;
            var all = new Dictionary<(int, int), int>(px);
            foreach (var q in art.Px)
            {
                if (!q.Outlined)
                {
                    continue;
                }
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (!all.ContainsKey((q.X + dx, q.Y + dy)))
                    {
                        all[(q.X + dx, q.Y + dy)] = 1;
                    }
            }
            var im = new Img(WZ, WZ);
            foreach (var ((x, y), s) in all)
            {
                int X = c + x, Y = c + y;
                if (X < 0 || Y < 0 || X >= WZ || Y >= WZ)
                {
                    continue;
                }
                int g = RigData.Shades[s];
                im.D[Y * WZ + X] = new Color(g * tint.R / 255, g * tint.G / 255, g * tint.B / 255, 255);
            }
            if (_weapons.Count > 256)
            {
                _weapons.Clear();
            }
            return _weapons[(name, tint)] = im;
        }
    }
}
