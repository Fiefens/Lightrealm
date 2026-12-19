// the five ancient spells found in artifacts
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Fx
{
    public static partial class DiamondFx
    {
        const float SW = 2560, SH = 1440;
        static Vector2 ScreenPoint() => new Vector2(Rf(0, SW), Rf(0, SH));

        static void Wash(Color c, float life, int n = 60)
        {
            for (int i = 0; i < n; i++) Emit(ScreenPoint(), Vector2.Zero, life * Rf(.6f, 1f), Rf(120, 260), Rf(160, 320), c, c * 0f);
        }

        static IEnumerable EtherealRupture(Architect caster)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var origin = Chest(caster) ?? new Vector2(SW / 2, SH * .6f);
            var cracks = new List<(Vector2 a, Vector2 b)>();
            // fault lines branch out from the caster across the screen
            var frontier = new List<(Vector2 p, float ang)>();
            for (int i = 0; i < 7; i++) frontier.Add((origin, i * MathF.PI * 2 / 7 + Rf(-.3f, .3f)));
            for (int step = 0; step < 14; step++)
            {
                var next = new List<(Vector2, float)>();
                foreach (var (p, ang) in frontier)
                {
                    float a2 = ang + Rf(-.5f, .5f); var q = p + Dir(a2) * Rf(90, 170);
                    cracks.Add((p, q));
                    next.Add((q, a2));
                    if (R.Next(5) == 0 && next.Count < 40)
                    {
                        next.Add((q, a2 + Rf(-1.2f, 1.2f)));
                    }
                }
                frontier = next;
                foreach (var (a, b) in cracks.Skip(Math.Max(0, cracks.Count - frontier.Count))) Lightning(a, b, new Color(200, 230, 255), 2.2f);
                yield return .06f;
            }
            // light pours from every crack, the ground shakes
            float t = 0;
            while (t < 1.6f)
            {
                t += _dt;
                foreach (var (a, b) in cracks.Where(_ => R.Next(4) == 0))
                {
                    var p = Vector2.Lerp(a, b, Rf(0, 1));
                    Emit(p, new Vector2(Rf(-40, 40), Rf(-320, -120)), Rf(.5f, 1f), Rf(8, 16), 2, White, new Color(150, 210, 255), .5f);
                }
                yield return null;
            }
            // white-out
            Wash(White, 1.2f, 90);
            for (int k = 0; k < 4; k++) { Ring(origin, 20, 80, White, 2400 - k * 400, 1f, 22); yield return .08f; }
        }

        static IEnumerable Emergence(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var c0 = Chest(caster) ?? new Vector2(SW / 2, SH * .6f);
            bool right = Find(caster)?.FacingRight ?? true;
            var spot = c0 + new Vector2(right ? 140 : -140, 0);
            float t = 0;
            while (t < 2.2f)
            {
                t += _dt;
                for (int i = 0; i < 40; i++)
                {
                    var p = ScreenPoint();
                    var aim = spot + new Vector2(Rf(-30, 30), Rf(-100, 100));
                    Emit(p, (aim - p) / Rf(.6f, 1.1f), 1.1f, Rf(5, 12), 2, i % 2 == 0 ? White : new Color(170, 210, 255), new Color(90, 140, 255), 0, 0, false, .01f);
                }
                if (t > 1.2f)
                {
                    for (int i = 0; i < 12; i++) Emit(spot + new Vector2(Rf(-28, 28), Rf(-100, 100)), Vector2.Zero, .2f, 10, 10, White, new Color(170, 210, 255));
                }
                yield return null;
            }
            Wash(new Color(200, 225, 255), .8f, 40);
            Burst(spot, 120, White, new Color(110, 160, 255), 900, .8f, 14);
            Ring(spot, 10, 90, White, 1600, .8f, 18);
        }

        static IEnumerable EternalBind(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var chainC = new Color(255, 200, 120); var dark = new Color(80, 40, 20);
            var anchors = new[] { new Vector2(0, 0), new Vector2(SW, 0), new Vector2(0, SH), new Vector2(SW, SH), new Vector2(SW / 2, 0), new Vector2(SW / 2, SH) };
            float t = 0;
            // old relations: threads from the target to everyone else, then they snap
            while (t < .9f)
            {
                t += _dt;
                if (Chest(target) is Vector2 c)
                {
                    foreach (var p in RoomPeople(caster).Where(p => p != target))
                        if (Chest(p) is Vector2 pc)
                        {
                            for (int i = 0; i < 6; i++) Emit(Vector2.Lerp(c, pc, Rf(0, 1)), Vector2.Zero, .06f, 4, 3, new Color(200, 200, 255) * .7f, new Color(200, 200, 255) * .3f);
                        }
                }
                yield return null;
            }
            if (Chest(target) is Vector2 ct)
            {
                foreach (var p in RoomPeople(caster).Where(p => p != target))
                {
                    if (Chest(p) is Vector2 pc)
                    {
                        for (int i = 0; i < 20; i++) Emit(Vector2.Lerp(ct, pc, Rf(0, 1)), new Vector2(Rf(-80, 80), Rf(-20, 200)), .7f, 5, 1, new Color(200, 200, 255), new Color(80, 80, 120), 1f, 400);
                    }
                }
            }
            // chains sweep in
            t = 0;
            while (t < 1.6f)
            {
                t += _dt; float u = Math.Min(1, t / 1.1f);
                if (Chest(target) is Vector2 c)
                {
                    foreach (var a in anchors)
                    {
                        var end = Vector2.Lerp(a, c, u);
                        int links = 26;
                        for (int i = 0; i < links; i++)
                        {
                            var p = Vector2.Lerp(a, end, i / (float)links);
                            Emit(p, Vector2.Zero, .05f, i % 2 == 0 ? 22 : 14, i % 2 == 0 ? 22 : 14, i % 2 == 0 ? chainC : dark, chainC, 0, 0, i % 2 == 0);
                        }
                    }
                }
                yield return null;
            }
            if (Chest(target) is Vector2 c2)
            {
                for (int k = 0; k < 3; k++) { Ring(c2, 120 - k * 30, 30, chainC, -200, .5f, 16); }
                Wash(new Color(255, 190, 120), .7f, 40);
            }
        }

        static IEnumerable Expunge(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var c = Spot(target) ?? Chest(caster) ?? new Vector2(SW / 2, SH / 2);
            float t = 0;
            while (t < 2f)
            {
                t += _dt; float r = MathF.Pow(t / 2f, 1.6f) * 1800;
                for (int i = 0; i < 50; i++)
                {
                    float an = Rf(0, 6.28f), d = Rf(0, r);
                    Emit(c + new Vector2(MathF.Cos(an) * d, MathF.Sin(an) * d * .7f), Vector2.Zero, .25f, Rf(30, 80), Rf(40, 90), new Color(4, 2, 8), new Color(4, 2, 8));
                }
                for (int i = 0; i < 8; i++) { float an = Rf(0, 6.28f); Emit(c + new Vector2(MathF.Cos(an) * r, MathF.Sin(an) * r * .7f), Vector2.Zero, .3f, 14, 4, new Color(160, 120, 200), new Color(40, 20, 60), 0, 0, true); }
                yield return null;
            }
            // collapse to a point
            t = 0;
            while (t < .8f)
            {
                t += _dt;
                for (int i = 0; i < 40; i++) { var p = ScreenPoint(); Emit(p, (c - p) * 2.6f, .35f, Rf(30, 70), 4, new Color(4, 2, 8), new Color(4, 2, 8)); }
                yield return null;
            }
            Emit(c, Vector2.Zero, .5f, 30, 0, White, White);
        }

        static IEnumerable Echo(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var mirror = new Color(190, 240, 255);
            float t = 0;
            while (t < 1.3f)
            {
                t += _dt; float x = MathHelper.Lerp(-100, SW + 100, t / 1.3f);
                for (int i = 0; i < 40; i++) Emit(new Vector2(x + Rf(-30, 30), Rf(0, SH)), new Vector2(Rf(-40, 40), 0), .5f, Rf(10, 24), 2, White, mirror, 0, 0, i % 3 == 0);
                yield return null;
            }
            var an = Find(target);
            if (an != null)
            {
                var b = an.Box; var off = new Vector2(an.IsFigure ? 90 : b.Width + 20, 0);
                t = 0;
                while (t < 1.2f)
                {
                    t += _dt;
                    for (int i = 0; i < 30; i++)
                    {
                        var p = new Vector2(Rf(b.Left, b.Right), Rf(b.Top, b.Bottom));
                        Emit(p, Vector2.Zero, .1f, 6, 6, mirror * .6f, mirror * .6f);
                        Emit(p + off, Vector2.Zero, .12f, 7, 7, White, mirror);
                    }
                    yield return null;
                }
                Burst(new Vector2(b.Center.X, b.Center.Y) + off, 70, White, mirror, 500, .6f, 12);
            }
            Wash(mirror, .6f, 40);
        }
    }
}
