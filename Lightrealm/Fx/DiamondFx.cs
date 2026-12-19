// Diamond particle effects in the field
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm.Fx
{
    public static partial class DiamondFx
    {
        // particles
        struct P
        {
            public Vector2 Pos, Vel;
            public float Life, Max, Size0, Size1, Drag, Grav, Stretch;
            public Color C0, C1;
            public bool Ring, Top;
        }

        const int MaxParticles = 4000;
        static readonly P[] _p = new P[MaxParticles];
        static int _n;
        static readonly Random R = new Random();
        static float Rf(float a, float b) => a + (float)R.NextDouble() * (b - a);
        static Vector2 Dir(float ang) => new Vector2(MathF.Cos(ang), MathF.Sin(ang));

        static void Emit(Vector2 pos, Vector2 vel, float life, float size0, float size1, Color c0, Color c1, float drag = 0, float grav = 0, bool ring = false, float stretch = 0)
        {
            if (_n >= MaxParticles)
            {
                return;
            }
            _p[_n++] = new P { Pos = pos, Vel = vel, Life = life, Max = life, Size0 = size0, Size1 = size1, C0 = c0, C1 = c1, Drag = drag, Grav = grav, Ring = ring, Stretch = stretch, Top = _currentTop };
        }

        // A round burst: n diamonds flying out from pos
        static void Burst(Vector2 pos, int n, Color c0, Color c1, float speed, float life, float size, float grav = 0, float spread = MathF.PI * 2, float baseAng = 0)
        {
            for (int i = 0; i < n; i++)
            {
                float a = baseAng + Rf(-spread / 2, spread / 2);
                Emit(pos, Dir(a) * Rf(speed * .3f, speed), Rf(life * .6f, life), Rf(size * .6f, size), 0, c0, c1, 2.2f, grav);
            }
        }

        static void Ring(Vector2 pos, float radius, int n, Color c, float speed, float life, float size)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * MathF.PI * 2 / n;
                Emit(pos + Dir(a) * radius, Dir(a) * speed, life, size, size * .3f, c, c, 1.5f);
            }
        }

        // anchors
        sealed class Anchor
        {
            public Rectangle Box;            // architects
            public bool IsFigure, FacingRight;
            public Vector2? HandFront, HandCast;
            // a creature drawn by CreatureArt
            public Vector2? CHead, CCore, CEmit, CFeet; public Rectangle CBox;
            public long Frame;
            public bool Moving;
        }
        static readonly ConditionalWeakTable<Entity, Anchor> _anchors = new();
        static long _frame;

        public static void NoteFigure(Architect a, Rectangle figureBox, bool facingRight)
        {
            var an = _anchors.GetValue(a, _ => new Anchor());
            if (an.Frame != _frame)
            {
                an.HandFront = an.HandCast = null;
                an.CHead = an.CCore = an.CEmit = an.CFeet = null;
            }
            if (an.Frame != _frame)
            {
                an.Moving = an.IsFigure && an.Frame >= _frame - 2 && (an.Box.X != figureBox.X || an.Box.Y != figureBox.Y);
            }
            an.Box = figureBox; an.IsFigure = true; an.FacingRight = facingRight; an.Frame = _frame;
            Seen(figureBox);
            StatusAura(a, figureBox);
        }

        public static void NoteHands(Architect a, Vector2 front, Vector2 cast)
        {
            var an = _anchors.GetValue(a, _ => new Anchor());
            an.HandFront = front; an.HandCast = cast;
        }

        public static void NoteCreature(Architect a, Vector2 head, Vector2 core, Vector2 emitter, Vector2 feet, Rectangle drawn)
        {
            if (a == null)
            {
                return;
            }
            var an = _anchors.GetValue(a, _ => new Anchor());
            an.CHead = head; an.CCore = core; an.CEmit = emitter; an.CFeet = feet; an.CBox = drawn;
        }

        // the creature's drawn box (CreatureArt), or the figure box
        static Rectangle BodyBox(Architect a) { var an = Find(a); return an == null ? Rectangle.Empty : an.CCore != null ? an.CBox : an.Box; }

        public static bool TryBox(Architect a, out Rectangle box)
        {
            // only someone drawn this frame
            box = Rectangle.Empty;
            if (a == null || !_anchors.TryGetValue(a, out var an))
            {
                return false;
            }
            if (an.Frame < _frame - 1)
            {
                return false;
            }
            box = BodyBox(a); return box.Width > 0;
        }

        public static bool TryHand(Architect a, out Vector2 at)
        {
            at = default;
            if (a == null || !_anchors.TryGetValue(a, out var an) || an.Frame < _frame - 1)
            {
                return false;
            }
            var h = an.HandFront ?? an.HandCast;
            if (h == null)
            {
                at = new Vector2(an.Box.Center.X, an.Box.Y + an.Box.Height * 0.55f);
                return an.IsFigure;
            }
            at = h.Value; return true;
        }

        public static void NoteObject(Entity o, Rectangle hitbox)
        {
            var an = _anchors.GetValue(o, _ => new Anchor());
            an.Box = hitbox; an.IsFigure = false; an.Frame = _frame;
            Seen(hitbox);
        }

        static Anchor Find(Entity e)
        {
            if (e == null)
            {
                return null;
            }
            if (e is Object o && o.IsBodyPart && o.Creator is Architect owner)
            {
                e = owner;
            }
            return _anchors.TryGetValue(e, out var an) ? an : null;
        }

        public static Vector2? Spot(Entity e)
        {
            var an = Find(e);
            if (an == null)
            {
                return null;
            }
            if (!an.IsFigure)
            {
                return new Vector2(an.Box.Center.X, an.Box.Center.Y);
            }
            string t = (e as Object)?.IsBodyPart == true ? ((Object)e).Type ?? "" : "";
            float y = t.Contains("head") || t.Contains("eye") || t.Contains("neck") ? 35 : t.Contains("foot") ? 185 : t.Contains("leg") ? 160 : t.Contains("hand") || t.Contains("arm") ? 115 : 95;
            return new Vector2(an.Box.X + 30, an.Box.Y + y);
        }
        public static Vector2? Chest(Entity e) { var an = Find(e); return an == null ? null : an.CCore ?? (an.IsFigure ? new Vector2(an.Box.X + 30, an.Box.Y + 95) : Spot(e)); }
        public static Vector2? Head(Entity e) { var an = Find(e); return an == null ? null : an.CHead ?? (an.IsFigure ? new Vector2(an.Box.X + 30, an.Box.Y + 30) : Spot(e)); }
        public static Vector2? Feet(Entity e) { var an = Find(e); return an == null ? null : an.CFeet ?? (an.IsFigure ? new Vector2(an.Box.X + 30, an.Box.Y + 196) : new Vector2(an.Box.Center.X, an.Box.Bottom)); }
        public static Vector2? Emitter(Architect a) { var an = Find(a); return an?.CEmit ?? Hand(a); }
        public static Vector2? Hand(Architect a, bool front = false)
        {
            var an = Find(a);
            if (an == null)
            {
                return null;
            }
            var h = front ? an.HandFront : an.HandCast;
            if (h != null)
            {
                return h;
            }
            if (an.CEmit != null)
            {
                return an.CEmit;
            }
            return new Vector2(an.Box.X + (an.FacingRight ? 50 : 10), an.Box.Y + 118);
        }

        // effects (coroutines)
        sealed class Effect
        {
            public IEnumerator Body; public float Wait; public bool Done, Top;
        }
        static bool _currentTop;
        static readonly List<Effect> _effects = new();
        static float _dt;

        static void Run(IEnumerable body) => _effects.Add(new Effect { Body = body.GetEnumerator(), Top = _currentTop });

        // A screen-covering effect: drawn over every panel, not just the field
        static void RunTop(IEnumerable body) => _effects.Add(new Effect { Body = body.GetEnumerator(), Top = true });

        // Wait until a condition holds (at most maxSeconds)
        static IEnumerable Until(Func<bool> ok, float maxSeconds = 3f)
        {
            float t = 0;
            while (!ok() && t < maxSeconds) { t += _dt; yield return null; }
        }

        // the frame
        static float _time;
        static bool _frozenScene;
        public static int Count => _n;
        public static string LastError;

        public static void Frame(SpriteBatch sb, float dt, IEnumerable<Object> sceneObjects, bool draw = true)
        {
            _frame++;
            dt = Math.Clamp(dt, 0, 1 / 20f);
            _dt = dt; _time += dt;
            // Path of Time "stop": while the scene's room (or block) is frozen, everything anchored in it holds still;
            // only the screen-covering (top) layer keeps moving
            _frozenScene = TimeFreeze.SceneFrozen(Game1.MostRecentPartyTurnArchitect);
            TrackFlights(sceneObjects, dt);
            if (!_frozenScene)
            {
                Ambient(sceneObjects);
            }
            for (int i = 0; i < _effects.Count; i++)
            {
                var e = _effects[i];
                if (_frozenScene && !e.Top)
                {
                    continue;
                }
                if (e.Wait > 0)
                {
                    e.Wait -= dt;
                    continue;
                }
                try
                {
                    _currentTop = e.Top;
                    if (!e.Body.MoveNext())
                    {
                        e.Done = true;
                    }
                    else if (e.Body.Current is float w)
                    {
                        e.Wait = w;
                    }
                    else if (e.Body.Current is IEnumerable sub)
                    {
                        _effects.Add(new Effect { Body = sub.GetEnumerator(), Top = e.Top });
                    }
                }
                catch (Exception ex)       // an effect must never take the game down
                {
                    e.Done = true;
                    LastError = ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split(Environment.NewLine).FirstOrDefault()?.Trim();
                    if (Environment.GetEnvironmentVariable("LIGHTREALM_FX") != null)
                    {
                        System.IO.File.AppendAllText("fx_errors.txt", LastError + Environment.NewLine);
                    }
                }
            }
            _currentTop = false;
            _effects.RemoveAll(e => e.Done);

            int w2 = 0;
            for (int i = 0; i < _n; i++)
            {
                var p = _p[i];
                if (_frozenScene && !p.Top)
                {
                    _p[w2++] = p;
                    continue;
                }
                p.Life -= dt;
                if (p.Life <= 0)
                {
                    continue;
                }
                p.Vel *= MathF.Max(0, 1 - p.Drag * dt);
                p.Vel.Y += p.Grav * dt;
                p.Pos += p.Vel * dt;
                _p[w2++] = p;
            }
            _n = w2;
            if (!draw)
            {
                return;
            }
            DrawLayer(sb, top: false);
        }

        public static void DrawTop(SpriteBatch sb)
        {
            if (_n > 0 && Game1.MostRecentPartyTurnArchitect?.BlindCycles <= 0)
            {
                DrawLayer(sb, top: true);
            }
        }

        static void DrawLayer(SpriteBatch sb, bool top)
        {
            for (int i = 0; i < _n; i++)
            {
                var p = _p[i];
                if (p.Top != top)
                {
                    continue;
                }
                float f = 1 - p.Life / p.Max;
                float size = MathHelper.Lerp(p.Size0, p.Size1, f);
                if (size < .5f)
                {
                    continue;
                }
                var c = Color.Lerp(p.C0, p.C1, f) * (f > .7f ? (1 - f) / .3f : 1f);
                if (p.Stretch > 0)
                {
                    float sp = p.Vel.Length();
                    float w = size, h = size;
                    if (MathF.Abs(p.Vel.X) > MathF.Abs(p.Vel.Y))
                    {
                        w += sp * p.Stretch;
                    }
                    else
                    {
                        h += sp * p.Stretch;
                    }
                    UITheme.Diamond(sb, p.Pos, w, h, c, p.Ring);
                }
                else
                {
                    UITheme.Diamond(sb, p.Pos, size, c, p.Ring);
                }
            }
        }

        public static void Reset() { _n = 0; _effects.Clear(); _flights.Clear(); }
    }
}
