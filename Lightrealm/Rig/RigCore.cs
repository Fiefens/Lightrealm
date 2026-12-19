// Rig animation data types and sequencing
//   bx/by: hip offset; torso/head/legs: angles (deg); px,py: weapon-hand target from the shoulder (torso-local);
// aim: weapon angle
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Rig
{
    public enum Ease { In, Out, S, Linear }

    public static class Eases
    {
        public static float Apply(Ease e, float f) => e switch
        {
            Ease.In => f * f,
            Ease.Out => 1 - (1 - f) * (1 - f),
            Ease.S => f * f * (3 - 2 * f),
            _ => f,
        };
    }

    public sealed class Key
    {
        public float[] Pose;
        public bool IsRest;
        public float? RollOnly;
        public static readonly Key Rest = new() { IsRest = true };
        public static Key Roll(float r) => new() { RollOnly = r };
        public static Key Of(float[] p) => new() { Pose = p };
    }

    public sealed class Anim
    {
        public readonly float T;
        // the weapon hand keeps its guard (spell: only the free hand casts)
        public readonly bool Off;
        public readonly float[] W;
        public readonly Ease[] E;
        public readonly Key[] K;
        public Anim(float t, bool off, float[] w, Ease[] e, Key[] k) { T = t; Off = off; W = w; E = e; K = k; }
    }

    public sealed class WeaponArt
    {
        public readonly float[] Two;
        public readonly bool NoFist;
        public readonly (int X, int Y, int Shade, bool Outlined)[] Px;
        public WeaponArt(float[] two, bool noFist, (int, int, int, bool)[] px) { Two = two; NoFist = noFist; Px = px; }
    }

    public sealed class Seq
    {
        public float[][] P;
        public float[] W;
        public Ease[] E;
        public float D;

        public float[] Sample(float t, bool loop = false)
        {
            float sw = W.Sum();
            if (sw <= 0 || D <= 0)
            {
                return P[0];
            }
            float u;
            if (loop)
            {
                float m = t % D;
                if (m < 0)
                {
                    m += D;
                }
                u = m / D * sw;
            }
            else
            {
                u = Math.Clamp(t, 0, D) / D * sw;
            }
            int i = 0; float c = 0;
            while (i < W.Length - 1 && c + W[i] <= u) { c += W[i]; i++; }
            float f = W[i] > 0 ? Math.Min(1, (u - c) / W[i]) : 1, s = Eases.Apply(E[i], f);
            var a = P[i]; var b = P[i + 1]; var o = new float[a.Length];
            for (int j = 0; j < a.Length; j++) o[j] = a[j] * (1 - s) + b[j] * s;
            return o;
        }

        // Time (seconds) at which segment
        public float SegmentEnd(int seg)
        {
            float sw = W.Sum(), c = 0;
            for (int i = 0; i <= Math.Min(seg, W.Length - 1); i++) c += W[i];
            return sw > 0 ? c / sw * D : 0;
        }

        public Seq Slice(int from, int to)
        {
            float sw = W.Sum(), part = 0;
            for (int i = from; i < to; i++) part += W[i];
            return new Seq { P = P.Skip(from).Take(to - from + 1).ToArray(), W = W.Skip(from).Take(to - from).ToArray(), E = E.Skip(from).Take(to - from).ToArray(), D = D * part / sw };
        }
    }

    public static class RigSeq
    {
        public static float Rad(float d) => d * MathF.PI / 180f;

        static float[] Copy(float[] p) => (float[])p.Clone();
        static float[] OffGuard(float[] p, float x, float y) { var c = Copy(p); c[9] = x; c[10] = y; return c; }

        public static string WeaponFor(string type)
        {
            if (string.IsNullOrEmpty(type))
            {
                return null;
            }
            string n = type.Replace(" ", "").ToLowerInvariant();
            if (RigData.Weapons.ContainsKey(n))
            {
                return n;
            }
            // playtest 11-29
            if (type.Contains('-'))
            {
                foreach (var part in type.Split('-'))
                {
                    string p = part.Replace(" ", "").ToLowerInvariant();
                    if (RigData.Weapons.ContainsKey(p))
                    {
                        return p;
                    }
                }
            }
            return null;
        }

        public static string ClassOf(string weapon)
        {
            int i = weapon == null ? -1 : Array.IndexOf(RigData.WeaponNames, weapon);
            return i < 0 ? "stab" : RigData.WeaponClasses[i];
        }

        public static (float[] Guard, float[] Ready) Guards(string weapon)
        {
            string cls = ClassOf(weapon);
            var w = weapon != null ? RigData.Weapons[weapon] : null;
            bool one = w == null || w.Two == null;
            var g0 = weapon != null ? RigData.Guard[cls] : RigData.Rest;
            var rd = RigData.Ready[cls];
            if (one)
            {
                g0 = OffGuard(g0, weapon != null ? 3 : 2, weapon != null ? 9 : 12);
                rd = OffGuard(rd, 9, 3);
            }
            return (g0, rd);
        }

        public static Seq For(string key, float[] g)
        {
            var a = RigData.Anims[key];
            int n = a.K.Length - 1;
            float[] Map(Key q)
            {
                if (q.IsRest)
                {
                    return g;
                }
                if (q.RollOnly is float r)
                {
                    var c = Copy(g);
                    c[12] = r;
                    return c;
                }
                if (a.Off)
                {
                    var c = Copy(q.Pose);
                    c[6] = g[6];
                    c[7] = g[7];
                    c[8] = g[8];
                    return c;
                }
                return q.Pose;
            }
            return new Seq
            {
                P = a.K.Select(Map).ToArray(),
                W = a.W ?? Enumerable.Repeat(1f, n).ToArray(),
                E = a.E ?? Enumerable.Repeat(Ease.S, n).ToArray(),
                D = a.T,
            };
        }

        public static Seq Strike(string weapon, float[] g0, float[] ready, bool fromReady, out float contact)
        {
            string cls = ClassOf(weapon);
            var k = RigData.Anims[cls].K;
            var S = k.Skip(3).Take(k.Length - 4).Select(q => q.IsRest ? g0 : q.Pose).ToArray();
            var fol = S.Skip(1).ToArray();
            var fw = fol.Select((_, i) => i > 0 ? .32f : .38f).ToArray();
            var fe = fol.Select((_, i) => i > 0 ? Ease.S : Ease.Out).ToArray();
            var P = new List<float[]>(); var W = new List<float>(); var E = new List<Ease>();
            if (!fromReady)
            {
                P.Add(g0);
                W.Add(.3f);
                E.Add(Ease.S);
            }
            P.Add(ready); W.Add(.3f); E.Add(Ease.In);
            P.Add(S[0]); P.AddRange(fol); W.AddRange(fw); E.AddRange(fe);
            P.Add(ready); W.Add(.7f); E.Add(Ease.S);
            P.Add(g0); W.Add(.35f); E.Add(Ease.S);
            float sw = W.Sum();
            float tempo = weapon != null && RigData.WeaponTempo.TryGetValue(weapon, out var tp) ? tp : 1f;
            var seq = new Seq { P = P.ToArray(), W = W.ToArray(), E = E.ToArray(), D = sw * RigData.Unit * RigData.ClassTime[cls] * tempo };
            // contact = the moment the strike pose (S[0]) is reached
            contact = seq.SegmentEnd(fromReady ? 0 : 1);
            return seq;
        }

        // The keyframe a reaction's "moment" is at, lined up with the strike's contact: jump = apex, roll = mid-roll;
        // the rest = their first move (duck at the bottom, parry/block meeting the blade ...).
        static readonly Dictionary<string, int> KeySegment = new() { { "jump", 2 }, { "roll", 1 } };

        public static float KeyTime(string key, Seq s) => s.SegmentEnd(KeySegment.TryGetValue(key, out var k) ? k : 0);
    }
}
