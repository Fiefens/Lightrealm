// Path rework P4
using System;
using System.Collections;
using Microsoft.Xna.Framework;

namespace Lightrealm.Fx
{
    public static partial class DiamondFx
    {
        // A colour around the hue wheel (prism motes): h in [0,1)
        static Color Prism(float h)
        {
            h = (h % 1f + 1f) % 1f * 6f;
            int i = (int)h; float f = h - i;
            float q = 1 - f;
            (float r, float g, float b) = i switch { 0 => (1f, f, 0f), 1 => (q, 1f, 0f), 2 => (0f, 1f, f), 3 => (0f, q, 1f), 4 => (f, 0f, 1f), _ => (1f, 0f, q) };
            // pastel: lifted toward white so it reads as light through glass
            return new Color(.45f + .55f * r, .45f + .55f * g, .45f + .55f * b);
        }

        static IEnumerable MirrorFx(Architect a, Architect dbl)
        {
            var from = Chest(a);
            if (from is Vector2 f)
            {
                Ring(f, 40, 20, IllusionPink, -80, .4f, 7);
            }
            yield return .05f;
            var to = Chest(dbl) ?? (from is Vector2 f2 ? f2 + new Vector2(90, 0) : (Vector2?)null);
            if (from is Vector2 s && to is Vector2 t)
            {
                for (int i = 0; i < 26; i++)
                {
                    var p = s + new Vector2(Rf(-20, 20), Rf(-80, 80));
                    Emit(p, (t + new Vector2(Rf(-20, 20), Rf(-80, 80)) - p) * 2.4f, .42f, Rf(5, 8), 2, Prism(i / 26f), IllusionPink, 0, 0, false, .02f);
                }
            }
            yield return .3f;
            if ((Chest(dbl) ?? to) is Vector2 c)
            {
                for (int k = 0; k < 3; k++) { Ring(c, 20 + k * 22, 22, k == 1 ? White : IllusionPink, 120, .45f, 7); }
                Emit(c, Vector2.Zero, .5f, 80, 10, IllusionPink * .5f, White * 0f, 0, 0, true);
            }
        }

        static IEnumerable PhantasmFx(Architect a, Architect beast)
        {
            if (Chest(a) is Vector2 h)
            {
                Burst(h, 18, White, IllusionPink, 160, .35f, 7);
            }
            float t = 0;
            while (t < .9f)
            {
                t += _dt;
                var c = Chest(beast) ?? Chest(a);
                if (c is Vector2 at)
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float an = Rf(0, 6.28f), r = Rf(110, 240) * (1 - t / 1.2f);
                        var p = at + Dir(an) * r;
                        Emit(p, (at - p) * 2.8f, .35f, Rf(5, 10), 2, Prism(_time * .7f + i / 9f), IllusionPink * .6f, 0, 0, false, .02f);
                    }
                }
                yield return null;
            }
            if ((Chest(beast) ?? Chest(a)) is Vector2 e)
            {
                Burst(e, 48, White, IllusionPink, 320, .55f, 10);
                for (int i = 0; i < 24; i++) Emit(e, Dir(i * MathF.PI * 2 / 24) * 280, .5f, 9, 2, Prism(i / 24f), Prism(i / 24f) * .2f);
                Emit(e, Vector2.Zero, .5f, 30, 160, IllusionPink * .6f, White * 0f, 0, 0, true);
            }
        }

        static IEnumerable IllusionRevealFx(Architect ill, Entity by)
        {
            var c = Chest(ill);
            if (c is not Vector2 at)
            {
                yield break;
            }
            for (int i = 0; i < 14; i++) Emit(at + new Vector2(Rf(-10, 10), Rf(-30, 30)), Dir(Rf(0, 6.28f)) * Rf(60, 160), .35f, Rf(4, 7), 1, Prism(i / 14f), White * .2f, 2f);
            for (int k = 0; k < 2; k++) { Lightning(at + new Vector2(Rf(-12, 12), -40), at + new Vector2(Rf(-12, 12), 40), White * .8f, .12f); yield return .05f; }
            Ring(at, 14, 14, IllusionPink, 140, .3f, 5);
        }

        static IEnumerable PrismShatterFx(Architect ill, float scale)
        {
            if (!TryBox(ill, out var box) && Chest(ill) is null)
            {
                yield break;
            }
            if (box.Width <= 0)
            {
                var c0 = Chest(ill).Value;
                box = new Rectangle((int)c0.X - 30, (int)c0.Y - 95, 60, 200);
            }
            var center = new Vector2(box.Center.X, box.Center.Y);
            Emit(center, Vector2.Zero, .25f, 40 * scale, 140 * scale, White * .7f, IllusionPink * 0f, 0, 0, true);
            int n = (int)(70 * scale);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector2(box.X + Rf(0, box.Width), box.Y + Rf(0, box.Height));
                var v = (p - center) * Rf(2f, 4f) + new Vector2(Rf(-40, 40), Rf(-120, -20));
                Emit(p, v, Rf(.6f, 1.1f), Rf(5, 10), 1, Prism(i / (float)n + Rf(0, .1f)), Prism(i / (float)n) * .1f, 1.2f, 260);
            }
            yield return .08f;
            Ring(center, 20, 28, IllusionPink, 360 * scale, .45f, 8);
        }

        static IEnumerable IllusionFadeFx(Architect ill)
        {
            if (!TryBox(ill, out var box))
            {
                if (Chest(ill) is Vector2 c)
                {
                    Ring(c, 24, 16, IllusionPink, -40, .5f, 6);
                }
                yield break;
            }
            for (int k = 0; k < 4; k++)
            {
                for (int i = 0; i < 10; i++) Emit(new Vector2(box.X + Rf(0, box.Width), box.Y + Rf(0, box.Height)), new Vector2(Rf(-10, 10), Rf(-80, -30)), Rf(.6f, 1f), Rf(4, 8), 0, IllusionPink * .7f, Prism(Rf(0, 1)) * .1f, .5f);
                yield return .07f;
            }
        }

        static IEnumerable IllusionSwingFx(Architect ill, Entity target)
        {
            var from = Chest(ill); var to = Spot(target);
            if (from is Vector2 a && to is Vector2 b)
            {
                for (int i = 0; i < 12; i++) { var p = Vector2.Lerp(a, b, .4f + i / 20f); Emit(p, (b - a) * 1.2f, .22f, 7 - i * .3f, 1, White, IllusionPink * .4f, 3f, 0, false, .03f); }
            }
            yield return .12f;
            if (Spot(target) is Vector2 hit)
            {
                for (int i = 0; i < 8; i++) Emit(hit, Dir(Rf(0, 6.28f)) * Rf(40, 90), .3f, 4, 0, IllusionPink * .8f, White * 0f);
            }
        }

        static IEnumerable DisplaceFx(Architect a, Architect ill)
        {
            if (TryBox(a, out var box))
            {
                for (int i = 0; i < 40; i++)
                {
                    var p = new Vector2(box.X + 30 + Rf(-30, 30), box.Y + Rf(0, 200));
                    Emit(p, new Vector2(Rf(-160, 160), Rf(-20, 20)), .35f, Rf(6, 10), 1, IllusionPink, White * .1f, 3f, 0, false, .03f);
                }
            }
            if (Chest(a) is Vector2 c && Chest(ill) is Vector2 d)
            {
                for (int i = 0; i < 18; i++) { var p = Vector2.Lerp(c, d, i / 18f); Emit(p, Vector2.Zero, .3f, 6, 2, White, IllusionPink); }
            }
            yield return .06f;
            Run(PrismShatterFx(ill, 1.3f));
            yield return .25f;
            if (Chest(a) is Vector2 c2)
            {
                Ring(c2, 10, 22, IllusionPink, 200, .4f, 7);
                Emit(c2, Vector2.Zero, .4f, 70, 20, IllusionPink * .5f, White * 0f, 0, 0, true);
            }
        }

        static IEnumerable ProjectOutFx(Architect a, Architect body)
        {
            var at = Chest(body) ?? Chest(a);
            if (at is not Vector2 c)
            {
                yield break;
            }
            float t = 0;
            while (t < .7f)
            {
                t += _dt;
                for (int i = 0; i < 6; i++) Emit(c + new Vector2(Rf(-24, 24), Rf(-60, 100)), new Vector2(Rf(-12, 12), Rf(-260, -140)), Rf(.4f, .7f), Rf(5, 9), 1, White, SoulCyan, .5f);
                yield return null;
            }
            Ring(c, 12, 26, SoulCyan, 240, .5f, 8);
            if (Chest(a) is Vector2 s)
            {
                Burst(s, 30, White, SoulCyan, 220, .5f, 9, -40);
                Emit(s, Vector2.Zero, .5f, 20, 110, SoulCyan * .5f, White * 0f, 0, 0, true);
            }
        }

        // the soul back in its body: cyan wisps fall into it from all round
        static IEnumerable ProjectInFx(Architect a)
        {
            float t = 0;
            while (t < .5f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 6; i++) { float an = Rf(0, 6.28f), r = Rf(70, 160) * (1 - t / .5f); Emit(c + Dir(an) * r, -Dir(an) * 300, .25f, 7, 2, White, SoulCyan, 0, 0, false, .02f); }
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c2)
            {
                Ring(c2, 50, 24, SoulCyan, -120, .4f, 7);
                Burst(c2, 18, White, SoulCyan, 140, .4f, 7);
            }
        }
    }
}
