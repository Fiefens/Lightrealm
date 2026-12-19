// Draws one rig pose into a small RGBA buffer, ported from the rig lab's render()
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;

namespace Lightrealm.Rig
{
    public sealed class Look
    {
        public BodyParts Body;              // null while invisible (only worn things show)
        public List<ItemParts> Items = new();
        public Img Hair;                     // one hair frame cell, or null (bald / invisible)
        public bool Eyes = true;
        public string Weapon;                // rig weapon name or null
        public Img WeaponImg;
        public bool WeaponInFront = true;    // held in the near (front) hand
        public string Off;                   // a second rig weapon in the other hand
        public Img OffImg;
    }

    public sealed class RenderOpts
    {
        public string Mode = "idle";         // the playing animation's key
        public float Phase;                  // 0..1 through it (spell motes, legsweep dust, hit flash)
        public float Time;                   // seconds since it started (spell spin)
        public Color Magic = Color.White;    // spell tint
        public float[][] Ghosts;             // crack-class weapons
        // out: where the hands ended up (canvas pixels), for particle effects to start from
        public Vector2 HandWeapon, HandCast;
    }

    public static class RigRenderer
    {
        // Canvas: 103x88
        public const int W = 103, H = 88, OX = 26, OY = 26;
        static readonly Vector2 HIP = new(26, 37), SH = new(22.5f, 24), SHB = new(26, 25.5f), EL = new(22.5f, 31), NECK = new(27, 24),
            LF = new(23, 37), LB = new(27.5f, 37);
        const float L1 = 7, L2 = 6.5f, CAPMAX = .35f;
        static readonly Vector2 WGRIP = new(48.5f, 48.5f);
        const float WNAT = -MathF.PI / 2;

        static Vector2 Rot(Vector2 v, float a) { float c = MathF.Cos(a), s = MathF.Sin(a); return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c); }

        static readonly Vector2[] Thick = { new(0, 0), new(.3f, .3f), new(-.3f, .3f), new(.3f, -.3f), new(-.3f, -.3f) }, Single = { new(0, 0) };

        static void Blit(Img buf, Img img, Vector2 piv, Vector2 wp, float a, bool thick = false, int dith = 0)
        {
            if (img == null || img.Empty)
            {
                return;
            }
            float ca = MathF.Cos(-a), sa = MathF.Sin(-a);
            var O = thick ? Thick : Single;
            // clip to the rotated bounds of the image's opaque pixels
            var (bx0, by0, bx1, by1) = img.Bounds;
            float minx = float.MaxValue, miny = float.MaxValue, maxx = float.MinValue, maxy = float.MinValue;
            foreach (var corner in new[] { new Vector2(bx0, by0), new Vector2(bx1 + 1, by0), new Vector2(bx0, by1 + 1), new Vector2(bx1 + 1, by1 + 1) })
            {
                var r = Rot(corner - piv, a) + wp;
                minx = Math.Min(minx, r.X); maxx = Math.Max(maxx, r.X); miny = Math.Min(miny, r.Y); maxy = Math.Max(maxy, r.Y);
            }
            int x0 = Math.Max(0, (int)MathF.Floor(minx) - 1), x1 = Math.Min(buf.W - 1, (int)MathF.Ceiling(maxx) + 1);
            int y0 = Math.Max(0, (int)MathF.Floor(miny) - 1), y1 = Math.Min(buf.H - 1, (int)MathF.Ceiling(maxy) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + .5f - wp.X, dy = y + .5f - wp.Y;
                    foreach (var o in O)
                    {
                        float qx = (dx + o.X) * ca - (dy + o.Y) * sa + piv.X, qy = (dx + o.X) * sa + (dy + o.Y) * ca + piv.Y;
                        int sx = (int)MathF.Floor(qx), sy = (int)MathF.Floor(qy);
                        if (sx < 0 || sy < 0 || sx >= img.W || sy >= img.H)
                        {
                            continue;
                        }
                        var c = img.D[sy * img.W + sx];
                        if (c.A < 128)
                        {
                            continue;
                        }
                        if (dith > 0 && (x + y) % 2 != dith - 1)
                        {
                            continue;
                        }
                        int add = dith > 0 ? 70 : 0;
                        buf.D[y * buf.W + x] = new Color(Math.Min(255, c.R + add), Math.Min(255, c.G + add), Math.Min(255, c.B + add), 255);
                        break;
                    }
                }
        }

        // A pose with flip
        static readonly ConditionalWeakTable<Img, Img> _turned = new();
        static Img Turn(Img im)
        {
            if (im == null || im.Empty)
            {
                return im;
            }
            return _turned.GetValue(im, src =>
            {
                var o = new Img(src.W, src.H);
                int m = (int)(2 * NECK.X) - 1;   // column x goes to column m - x
                for (int y = 0; y < src.H; y++)
                    for (int x = 0; x < src.W; x++)
                    {
                        int mx = m - x;
                        if (mx >= 0 && mx < src.W)
                        {
                            o.D[y * src.W + mx] = src.D[y * src.W + x];
                        }
                    }
                return o;
            });
        }

        struct Arm { public Vector2 E, Hd; public float AU, AF; }

        static Arm Ik(Vector2 sh, Vector2 t)
        {
            float d = Vector2.Distance(t, sh);
            d = Math.Min(Math.Max(d, .5f), L1 + L2 - .05f);
            float b = MathF.Atan2(t.Y - sh.Y, t.X - sh.X), A = MathF.Acos(Math.Min(1, (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d)));
            var e1 = sh + new Vector2(L1 * MathF.Cos(b + A), L1 * MathF.Sin(b + A));
            var e2 = sh + new Vector2(L1 * MathF.Cos(b - A), L1 * MathF.Sin(b - A));
            var e = e1.Y >= e2.Y ? e1 : e2;   // elbow below
            var h = sh + new Vector2(d * MathF.Cos(b), d * MathF.Sin(b));
            return new Arm { E = e, Hd = h, AU = MathF.Atan2(e.Y - sh.Y, e.X - sh.X) - MathF.PI / 2, AF = MathF.Atan2(h.Y - e.Y, h.X - e.X) - MathF.PI / 2 };
        }

        static Vector2 GripPt(Arm a) { float f = (L2 - 1.3f) / L2; return a.E + (a.Hd - a.E) * f; }

        static float? _offGrip;
        static float OffGrip => _offGrip ??= (-RigSeq.Rad(RigData.Rest[8]) - WNAT) - Ik(SH, SH + new Vector2(RigData.Rest[6], RigData.Rest[7])).AF;

        static bool Stylized(string mode) => mode != "idle" && mode != "ready" && mode != "spell";

        public static Img Render(Look look, float[] p, RenderOpts o, Img buf = null)
        {
            buf ??= new Img(W, H);
            Array.Clear(buf.D, 0, buf.D.Length);
            var G = buf;
            var B = look.Body;
            bool sk = Stylized(o.Mode);
            float k1 = sk ? .65f : .4f, rr = RigSeq.Rad(p[12]), T = RigSeq.Rad(p[2]) * k1 + rr, bx = p[0] * .4f;
            var hip = new Vector2(HIP.X + bx + OX, HIP.Y + p[1] + OY);
            Vector2 tw(Vector2 q) => hip + Rot(q - HIP, T);
            Vector2 lw(Vector2 q) => hip + Rot(q - HIP, rr);
            bool wF = look.WeaponInFront; var wp = look.WeaponImg; var art = look.Weapon != null ? RigData.Weapons[look.Weapon] : null;
            Arm arm(Vector2 sh, Vector2 t) { var s = tw(sh); var r = Rot(t, T); return Ik(s, s + r); }
            // blocking with a shield in the other hand
            bool shieldBlock = o.Mode == "block" && look.Off == "shield" && look.OffImg != null;
            var main = new Vector2(p[6], p[7]); var other = shieldBlock ? main : new Vector2(p[9], p[10]);
            // two one-handed blades
            bool dualGuard = look.OffImg != null && look.Off != "shield" && (o.Mode == "idle" || o.Mode == "ready" || o.Mode == "walk" || o.Mode == null)
                             && !(art != null && art.Two != null);
            if (dualGuard)
            {
                other = main + new Vector2(wF ? -2.5f : 2.5f, 1f);
            }
            var aF = arm(SH, wF ? main : other);
            var aB = arm(SHB, wF ? other : main);
            // a whip, scourge or chain is rope
            float aimDeg = p[8];
            if (wp != null && o.Mode != "strike" && aimDeg > 0 && RigSeq.ClassOf(look.Weapon) == "crack")
            {
                aimDeg = HangingAim;
            }
            float wAng = wp != null ? -RigSeq.Rad(aimDeg) + T - WNAT : 0;
            Vector2 gp = wp != null ? GripPt(wF ? aF : aB) : Vector2.Zero;
            bool two = wp != null && art.Two != null && o.Mode != "spell";
            if (two)
            {
                var s2 = tw(wF ? SHB : SH); float a2 = wAng + WNAT + MathF.PI / 2; Vector2 best = gp; float bd = float.MaxValue;
                for (float y = art.Two[0]; y <= art.Two[1] + .01f; y += .5f)
                {
                    var q = gp + Rot(new Vector2(0, y), a2); float d = Vector2.Distance(q, s2), sc = Math.Max(0, d - (L1 + L2 - 1.6f)) * 4 + d * .05f;
                    if (sc < bd)
                    {
                        bd = sc;
                        best = q;
                    }
                }
                var v = best - s2;
                float n = v.Length();
                if (n == 0)
                {
                    n = 1;
                }
                var k2 = Ik(s2, best + v / n * 1.3f);
                if (wF)
                {
                    aB = k2;
                }
                else
                {
                    aF = k2;
                }
            }
            // the other hand's item
            var wp2 = two || o.Mode == "spell" ? null : look.OffImg; var art2 = wp2 != null ? RigData.Weapons[look.Off] : null;
            float offAng = -RigSeq.Rad(RigData.Rest[8]) + T - WNAT;
            // a second weapon
            if (wp2 != null && look.Off != "shield" && !dualGuard)
            {
                offAng = (wF ? aB : aF).AF + OffGrip;
            }
            else if (wp2 != null && dualGuard)
            {
                offAng += wF ? .4f : -.4f; // fanned a little, so both blades show
            }
            var items = look.Items;
            void upper(Arm a, Vector2 sh, Img body, Func<ItemParts, Img> it) { Blit(G, body, SH, tw(sh), a.AU); foreach (var i in items) Blit(G, it(i), SH, tw(sh), a.AU); }
            var BF = new Func<ItemParts, Img>[] { i => i.BSleeve, i => i.BFore }; var FF = new Func<ItemParts, Img>[] { i => i.Fore };
            void lower(Arm a, Img body, Func<ItemParts, Img>[] its)
            {
                // the elbow cap first, at the bend's middle angle
                bool back = ReferenceEquals(its, BF);   // the far arm (its pieces are the dimmed ones)
                float d = a.AF - a.AU; while (d > MathF.PI) d -= 2 * MathF.PI; while (d < -MathF.PI) d += 2 * MathF.PI;
                float mid = a.AU + d / 2;
                Blit(G, back ? B?.BECap : B?.ECap, EL, a.E, mid);
                foreach (var i in items) Blit(G, back ? i.BECap : i.ECap, EL, a.E, mid);
                Blit(G, body, EL, a.E, a.AF); foreach (var i in items) foreach (var f in its) Blit(G, f(i), EL, a.E, a.AF);
            }
            void fist(Arm a, Img body, Func<ItemParts, Img>[] its) { Blit(G, body?.Fist, EL, a.E, a.AF); foreach (var i in items) foreach (var f in its) Blit(G, f(i)?.Fist, EL, a.E, a.AF); }
            float fa = RigSeq.Rad(p[4]) * .7f - rr, ba = RigSeq.Rad(p[5]) * .7f - rr;

            foreach (var i in items)
            {
                if (i.Name == Loc.En("character_sheet_layout.cape_back"))
                {
                    Blit(G, i.Torso, HIP, hip, T);
                }
            }
            // the back arm sits behind the torso
            float hLoc(Arm a) => Rot(a.Hd - hip, -T).X + HIP.X;
            bool bFront = hLoc(aB) > (two && wF ? SHB.X - 1 : 29.5f), wB = wp != null && !wF;
            // a second blade in the far hand stays behind the body
            if (wp2 != null && wF && look.Off != "shield")
            {
                bFront = false;
            }
            void drawW()
            {
                if (o.Ghosts != null && RigSeq.ClassOf(look.Weapon) == "crack")
                {
                    for (int gi = 0; gi < o.Ghosts.Length; gi++)
                    {
                        var q = o.Ghosts[gi]; float Tq = RigSeq.Rad(q[2]) * k1;
                        var hq = new Vector2(HIP.X + q[0] * .4f + OX, HIP.Y + q[1] + OY); var sh = wF ? SH : SHB;
                        var s = hq + Rot(sh - HIP, Tq); var r = Rot(wF ? new Vector2(q[6], q[7]) : new Vector2(q[9], q[10]), Tq);
                        Blit(G, wp, WGRIP, GripPt(Ik(s, s + r)), -RigSeq.Rad(q[8]) + Tq - WNAT, true, 1 + gi % 2);
                    }
                }
                Blit(G, wp, WGRIP, gp, wAng, true);
            }
            void backHand()
            {
                lower(aB, B?.BFore, BF);
                if (wB)
                {
                    drawW();
                    if (!(art.NoFist || look.Weapon == "shield"))
                    {
                        fist(aB, B?.BFore, BF);
                    }
                }
                else if (wp2 != null && wF)
                {
                    Blit(G, wp2, WGRIP, GripPt(aB), offAng, true);
                    if (!(art2.NoFist || look.Off == "shield"))
                    {
                        fist(aB, B?.BFore, BF);
                    }
                }
            }
            // a shield in the off hand is held out in front
            bool shieldUp = (wB && look.Weapon == "shield") || (wp2 != null && wF && look.Off == "shield");
            upper(aB, SHB, B?.BUArm, i => i.BUArm);
            if (!bFront && !shieldUp)
            {
                backHand();
            }
            // each leg
            float capA(float a) => Math.Clamp(a + rr, -CAPMAX, CAPMAX) - rr;
            void leg(Img body, Img cap, Func<ItemParts, Img> it, Func<ItemParts, Img> itCap, Vector2 piv, float a)
            {
                var w = lw(piv); float ca = capA(a);
                Blit(G, cap, piv, w, -ca); Blit(G, body, piv, w, -a);
                foreach (var i in items) { Blit(G, itCap(i), piv, w, -ca); Blit(G, it(i), piv, w, -a); }
            }
            leg(B?.BLeg, B?.BCap, i => i.BLeg, i => i.BCap, LB, ba);
            leg(B?.FLeg, B?.FCap, i => i.FLeg, i => i.FCap, LF, fa);
            Blit(G, B?.Torso, HIP, hip, T);
            foreach (var i in items)
            {
                if (i.Name != Loc.En("character_sheet_layout.cape_back"))
                {
                    Blit(G, i.Torso, HIP, hip, T);
                }
            }
            if (bFront && !shieldUp)
            {
                backHand();
            }
            upper(aF, SH, B?.UArm, i => i.UArm); lower(aF, B?.Fore, FF);
            if (wp2 != null && !wF)
            {
                Blit(G, wp2, WGRIP, GripPt(aF), offAng, true);
                if (!(art2.NoFist || look.Off == "shield"))
                {
                    fist(aF, B?.Fore, FF);
                }
            }
            if (wp != null && wF)
            {
                drawW();
                if (!(art.NoFist || look.Weapon == "shield"))
                {
                    fist(aF, B?.Fore, FF);
                }
                if (two && bFront)
                {
                    fist(aB, B?.BFore, BF);
                }
            }
            if (wB && two)
            {
                fist(aF, B?.Fore, FF);
            }
            if (shieldUp)
            {
                backHand();
            }

            var nk = tw(NECK);
            float hr = (T - rr) * .5f + rr * (o.Mode == "prone" || o.Mode == "lying" || o.Mode == "death" ? .55f : 1) + RigSeq.Rad(p[3]) * (sk ? .5f : .3f);
            bool turnHead = p[11] > .5f;
            Img head(Img im) => turnHead ? Turn(im) : im;
            Blit(G, head(B?.Head), NECK, nk, hr);
            if (look.Eyes)
            {
                Blit(G, head(B?.Eye), NECK, nk, hr);
            }
            Blit(G, head(look.Hair), NECK, nk, hr);
            foreach (var i in items) Blit(G, head(i.Head), NECK, nk, hr);

            o.HandWeapon = wp != null ? gp : GripPt(wF ? aF : aB);
            o.HandCast = (wF ? aB : aF).Hd;
            if (o.Mode == "spell")
            {
                Spell(G, o, wF ? aB : aF);
            }
            if (o.Mode == "legsweep")
            {
                Dust(G, o, hip);
            }
            if (o.Mode == "hit")
            {
                Flash(G, o);
            }
            return G;
        }

        const float HangingAim = -30f;

        public static Img RenderHeld(Look look, Img weaponImg, bool front)
        {
            var G = new Img(W, H);
            var p = RigData.Rest;
            var hip = new Vector2(HIP.X + OX, HIP.Y + OY);
            Vector2 tw(Vector2 q) => hip + (q - HIP);
            var sh = tw(front ? SH : SHB);
            var a = Ik(sh, sh + new Vector2(p[6], p[7]));
            float aim = RigSeq.ClassOf(look.Weapon) == "crack" ? HangingAim : p[8];   // (whips hang)
            Blit(G, weaponImg, WGRIP, GripPt(a), -RigSeq.Rad(aim) - WNAT, true);
            if (front && look.Weapon != "shield")   // (no fist over a shield: held behind it)
            {
                Blit(G, look.Body?.Fore?.Fist, EL, a.E, a.AF);
                foreach (var i in look.Items) Blit(G, i.Fore?.Fist, EL, a.E, a.AF);
            }
            return G;
        }

        static float Rnd(int i) { double q = Math.Sin(i * 12.9898 + 78.233) * 43758.5453; return (float)(q - Math.Floor(q)); }

        static void Put(Img M, float x, float y, int g, Color tint)
        {
            int X = (int)MathF.Round(x), Y = (int)MathF.Round(y);
            if (X < 0 || Y < 0 || X >= M.W || Y >= M.H)
            {
                return;
            }
            // grey levels of the lab's effect, coloured
            float f = g / 255f, wl = g >= 250 ? .35f : 0;
            M.D[Y * M.W + X] = new Color((int)((tint.R * (1 - wl) + 255 * wl) * f), (int)((tint.G * (1 - wl) + 255 * wl) * f), (int)((tint.B * (1 - wl) + 255 * wl) * f), 255);
        }

        static void Spell(Img M, RenderOpts o, Arm hand)
        {
            float u = o.Phase, time = o.Time;
            var oh = hand.Hd;
            var f = oh - hand.E;
            float fn = f.Length();
            if (fn == 0)
            {
                fn = 1;
            }
            float cx = oh.X + f.X / fn * 2.5f, cy = oh.Y + f.Y / fn * 2.5f;
            if (u > .17f && u < .66f)
            {
                float g = Math.Min(1, (u - .17f) / .45f), r = 1.5f + 6 * (1 - g);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2 * MathF.PI / 9 + time * (5 + 5 * g) + Rnd(i) * .6f, rr = r * (.75f + .5f * Rnd(i + 9));
                    Put(M, cx + MathF.Cos(a) * rr, cy + MathF.Sin(a) * rr * .8f, i % 3 != 0 ? 190 : 255, o.Magic);
                }
            }
            if (u > .3f && u < .78f)
            {
                int p = 1 + (int)MathF.Round((MathF.Sin(time * 22) + 1) * .5f);
                Put(M, cx, cy, 255, o.Magic);
                for (int k = 1; k <= p; k++) { Put(M, cx + k, cy, k < p ? 255 : 200, o.Magic); Put(M, cx - k, cy, k < p ? 255 : 200, o.Magic); Put(M, cx, cy + k, 200, o.Magic); Put(M, cx, cy - k, 200, o.Magic); }
            }
            if (u > .62f && u < .98f)
            {
                float ff = (u - .62f) / .36f;
                for (int i = 0; i < 12; i++)
                {
                    float sp = .55f + .45f * Rnd(i + 30), d = ff * 30 * sp; bool fade = ff * sp > .85f;
                    if (fade && i % 2 == 1)
                    {
                        continue;
                    }
                    Put(M, cx + d, cy + (Rnd(i + 50) - .5f) * (2 + 7 * ff), ff < .5f ? 255 : fade ? 150 : 210, o.Magic);
                }
            }
        }

        static void Dust(Img M, RenderOpts o, Vector2 hip)
        {
            float u = o.Phase;
            if (u <= .38f || u >= .8f)
            {
                return;
            }
            float f = (u - .38f) / .42f, gy = HIP.Y + 12 + OY, x0 = hip.X + 4;
            for (int i = 0; i < 10; i++)
            {
                double q = Math.Sin(i * 91.7 + 3.1) * 43758.5; float r = (float)(q - Math.Floor(q));
                int x = (int)MathF.Round(x0 + r * 16 * Math.Min(1, f * 2)), y = (int)MathF.Round(gy - r * f * 4 - (i % 3));
                if (f > .6f && i % 2 == 1)
                {
                    continue;
                }
                if (x < 0 || y < 0 || x >= M.W || y >= M.H)
                {
                    continue;
                }
                byte g = (byte)(f < .5f ? 180 : 150);
                M.D[y * M.W + x] = new Color(g, g, g, (byte)255);
            }
        }

        static void Flash(Img M, RenderOpts o)
        {
            float D = RigData.Anims["hit"].T, tI = D / 5, hp = o.Time;
            if ((hp > tI - .02f && hp < tI + .05f) || (hp > tI + .1f && hp < tI + .14f))
            {
                for (int i = 0; i < M.D.Length; i++)
                {
                    if (M.D[i].A > 0)
                    {
                        M.D[i] = Color.White;
                    }
                }
            }
        }
    }
}
