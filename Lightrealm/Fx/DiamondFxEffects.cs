// the effects themselves
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm.Fx
{
    public static partial class DiamondFx
    {
        // projectiles (real airborne objects)
        sealed class Flight
        {
            public Object Obj;
            public Architect Thrower;
            public Vector2 From, Last;
            public int StartCycles;
            public float V;              // visual progress 0..1
            public bool Released, Landed;
            public float Held;           // seconds waiting for the throw's release
            public Action<Vector2> OnImpact;
        }

        static readonly List<Flight> _flights = new();

        static void TrackFlights(IEnumerable<Object> sceneObjects, float dt)
        {
            var airborne = sceneObjects?.Where(o => o != null && o.AirborneTarget != null).ToList() ?? new List<Object>();
            foreach (var o in airborne)
            {
                if (_flights.Any(f => f.Obj == o))
                {
                    continue;
                }
                var from = o.Thrower != null ? Hand(o.Thrower, front: true) : null;
                var to = Spot(o.AirborneTarget);
                if (from == null && to == null)
                {
                    continue;
                }
                _flights.Add(new Flight
                {
                    Obj = o, Thrower = o.Thrower, From = from ?? new Vector2(to.Value.X, to.Value.Y - 500),
                    StartCycles = Math.Max(1, o.AirborneCyclesToHitTarget), Last = from ?? to.Value,
                });
            }
            foreach (var f in _flights)
            {
                var o = f.Obj;
                if (!f.Landed && (o.AirborneTarget == null || !airborne.Contains(o)))
                {
                    f.Landed = true;
                }
                if (!f.Released)
                {
                    // a throw leaves the hand at the strike's contact; spells and constructs fire at once
                    f.Held += dt;
                    bool thrown = f.Thrower != null && !(o.Type is "star" or "bolt" or "wave");
                    f.Released = !thrown || f.Held > 2.5f || Rig.RigPlayer.StrikeReleased(f.Thrower);
                    if (f.Thrower != null && Hand(f.Thrower, true) is Vector2 h)
                    {
                        f.From = h;
                    }
                    if (!f.Released)
                    {
                        continue;
                    }
                }
                var target = o.AirborneTarget != null ? Spot(o.AirborneTarget) : null;
                var to = target ?? f.Last;
                float goal = f.Landed ? 1f : Math.Clamp(1f - o.AirborneCyclesToHitTarget / (float)f.StartCycles, 0, 1);
                // ease toward where the game says it is, but never stall completely once it has landed
                f.V += (goal - f.V) * Math.Min(1, dt * 5) + (f.Landed ? dt * 2.5f : dt * .05f);
                f.V = Math.Min(f.V, f.Landed ? 1 : Math.Max(goal, .08f));
                var pos = FlightPos(f.From, to, f.V);
                DrawProjectile(o, pos, pos - f.Last, dt);
                f.Last = pos;
                if (target != null)
                {
                    f.Last = pos;
                }
                if (f.Landed && f.V >= 1)
                {
                    (f.OnImpact ?? (p => Impact(o, p)))(to);
                    f.Obj = null;
                }
            }
            _flights.RemoveAll(f => f.Obj == null);
        }

        // arced path: close throws still go up a little so they visibly travel
        static Vector2 FlightPos(Vector2 from, Vector2 to, float v)
        {
            float d = Vector2.Distance(from, to);
            float h = Math.Clamp(170 - d * .25f, 45, 150);
            var p = Vector2.Lerp(from, to, v);
            p.Y -= h * 4 * v * (1 - v);
            return p;
        }

        static Color ObjColor(Object o)
        {
            try
            {
                if (o.Materials?.Count > 0 && Game1.ColorConverter.TryGetValue(o.Materials[0].Color, out var c))
                {
                    return c;
                }
            }
            catch { }
            return Color.White;
        }

        static void DrawProjectile(Object o, Vector2 pos, Vector2 step, float dt)
        {
            var vel = step / Math.Max(dt, .001f);
            switch (o.Type)
            {
                case "star":   // "Stars fly from your hands!"
                    Emit(pos, Vector2.Zero, .05f, 16, 16, new Color(255, 236, 140), new Color(255, 236, 140));
                    for (int i = 0; i < 2; i++) Emit(pos + new Vector2(Rf(-4, 4), Rf(-4, 4)), -vel * .1f + new Vector2(Rf(-30, 30), Rf(-30, 30)), .35f, 7, 0, new Color(255, 220, 90), new Color(255, 160, 40), 2f);
                    break;
                case "wave":   // flamestrike: "A large flame emanates from your hand!"
                    for (int i = 0; i < 4; i++) Emit(pos + new Vector2(Rf(-14, 14), Rf(-18, 10)), new Vector2(Rf(-40, 40), Rf(-120, -40)), .4f, Rf(10, 18), 2, new Color(255, 200, 80), new Color(200, 40, 10), 1.5f);
                    break;
                case "bolt":
                    if (o.Materials?.Any(m => m == Game1.GameWorld.Spectre) == true)   // spectral bolt: a pale ghost with a long wispy tail
                    {
                        Emit(pos, Vector2.Zero, .05f, 14, 14, new Color(200, 240, 255), new Color(200, 240, 255));
                        Emit(pos, -vel * .25f + new Vector2(0, MathF.Sin(_time * 18) * 60), .6f, 9, 0, new Color(170, 220, 255), new Color(60, 90, 140), 1f);
                    }
                    else                                                                // energy bolt (constructs, imbuements)
                    {
                        Emit(pos, Vector2.Zero, .05f, 12, 12, new Color(255, 120, 255), new Color(255, 120, 255));
                        Emit(pos, -vel * .15f, .3f, 8, 0, new Color(255, 90, 230), new Color(120, 20, 160), 2f);
                    }
                    break;
                default:       // a thrown object
                    var c = ObjColor(o);
                    Emit(pos, Vector2.Zero, .05f, 18, 18, c, c);
                    Emit(pos, Vector2.Zero, .25f, 10, 0, c * .6f, c * .2f);
                    break;
            }
        }

        static void Impact(Object o, Vector2 at)
        {
            switch (o.Type)
            {
                case "star": Burst(at, 24, new Color(255, 245, 180), new Color(255, 170, 40), 260, .5f, 9); break;
                case "wave": Burst(at, 30, new Color(255, 210, 90), new Color(180, 30, 10), 220, .6f, 12, -150); break;
                case "bolt":
                    if (o.Materials?.Any(m => m == Game1.GameWorld.Spectre) == true)
                    {
                        Burst(at, 26, new Color(220, 250, 255), new Color(60, 100, 160), 200, .7f, 10, -60);
                    }
                    else
                    {
                        Burst(at, 22, new Color(255, 140, 255), new Color(110, 20, 150), 240, .45f, 9);
                    }
                    break;
                default:
                    var c = ObjColor(o);
                    Burst(at, 14, c, c * .4f, 180, .4f, 8, 300);
                    break;
            }
        }

        // spells (Architect.CastSpell)
        public static void Spell(string spell, Architect caster, IEnumerable<Entity> targets)
        {
            var list = targets?.Where(t => t != null).ToList() ?? new List<Entity>();
            switch (spell)
            {
                case "water bolt": foreach (var t in list) Run(WaterBolt(caster, t)); break;
                case "chaos flare": foreach (var t in list) Run(ChaosFlare(caster, t)); break;
                case "animate": foreach (var t in list) Run(AnimateSpell(caster, t)); break;
                default: MoreSpells(spell, caster, list); break;
            }
        }

        static IEnumerable WaitRelease(Architect caster) => Until(() => Rig.RigPlayer.SpellReleased(caster), 3f);

        static IEnumerable Travel(Func<Vector2?> a, Func<Vector2?> b, float speed, Action<Vector2, Vector2, float> step, Func<Vector2, Vector2, float, Vector2> path = null)
        {
            var from = a() ?? b();
            if (from == null)
            {
                yield break;
            }
            var start = from.Value; float t = 0, d = 0;
            Vector2 last = start;
            while (true)
            {
                var end = b() ?? last;
                float dist = Math.Max(1, Vector2.Distance(start, end));
                d += speed * _dt; t = Math.Min(1, d / dist);
                var pos = path != null ? path(start, end, t) : Vector2.Lerp(start, end, t);
                step(pos, (pos - last) / Math.Max(_dt, .001f), t);
                last = pos;
                if (t >= 1)
                {
                    yield break;
                }
                yield return null;
            }
        }

        // "Fire a bolt of water at the target, damaging and extinguishing them."
        static IEnumerable WaterBolt(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var deep = new Color(20, 70, 210); var light = new Color(110, 180, 255);
            // a stream gathers in the palm first
            var hand = Hand(caster);
            if (hand != null)
            {
                for (int i = 0; i < 18; i++) { float a = Rf(0, 6.28f); Emit(hand.Value + Dir(a) * 26, -Dir(a) * 110, .24f, 7, 3, light, deep); }
            }
            yield return .12f;
            Vector2 end = Vector2.Zero;
            foreach (var x in Travel(() => Hand(caster), () => Spot(target), 1100, (p, v, t) =>
            {
                end = p;
                Emit(p, Vector2.Zero, .04f, 32, 32, deep, deep);
                Emit(p, Vector2.Zero, .04f, 18, 18, light, light);
                for (int i = 0; i < 4; i++) Emit(p + new Vector2(Rf(-9, 9), Rf(-9, 9)), -v * .08f + new Vector2(Rf(-25, 25), Rf(-10, 40)), .55f, Rf(9, 16), 0, light, deep, 1.5f, 260);
            })) yield return x;
            // splash: a fan of water, droplets falling to the feet
            for (int i = 0; i < 60; i++) { float a = Rf(-MathF.PI, 0); Emit(end, Dir(a) * Rf(140, 440), Rf(.5f, .9f), Rf(9, 17), 1, light, deep, 1.2f, 700); }
            Ring(end, 10, 20, light, 300, .4f, 11);
        }

        static IEnumerable ChaosFlare(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var lightC = new Color(255, 246, 200); var darkC = new Color(28, 18, 40);
            float spin = 0; Vector2 end = Vector2.Zero;
            foreach (var x in Travel(() => Hand(caster), () => Spot(target), 650, (p, v, t) =>
            {
                end = p; spin += _dt * 14;
                var perp = Vector2.Normalize(new Vector2(-v.Y, v.X) + new Vector2(.0001f, 0));
                for (int s = 0; s < 2; s++)
                {
                    var c = s == 0 ? lightC : darkC;
                    var orb = p + perp * MathF.Sin(spin + s * MathF.PI) * 24 + Vector2.Normalize(v + new Vector2(.0001f, 0)) * MathF.Cos(spin + s * MathF.PI) * 6;
                    Emit(orb, Vector2.Zero, .04f, 24, 24, c, c);
                    for (int i = 0; i < 4; i++) { float a = Rf(0, 6.28f); Emit(orb + Dir(a) * 11, Dir(a) * 40 - v * .05f, .45f, 10, 0, c, s == 0 ? new Color(255, 170, 60) : new Color(70, 40, 90), 1f); }
                }
            })) yield return x;
            // they land and react explosively: an uneven light/dark blast, embers rising
            for (int i = 0; i < 70; i++) { float a = Rf(0, 6.28f); bool l = i % 2 == 0; Emit(end, Dir(a) * Rf(90, 520) * (l ? 1 : .8f), Rf(.45f, .9f), Rf(10, 22), 1, l ? lightC : darkC, l ? new Color(255, 140, 40) : new Color(60, 20, 70), 2.4f); }
            for (int i = 0; i < 24; i++) Emit(end + new Vector2(Rf(-30, 30), Rf(-20, 20)), new Vector2(Rf(-50, 50), Rf(-220, -80)), Rf(.6f, 1.1f), Rf(4, 7), 0, new Color(255, 190, 80), new Color(200, 50, 10), 1.2f);
            Ring(end, 4, 24, lightC, 520, .3f, 9);
            yield return .08f;
            Ring(end, 4, 18, darkC, 380, .35f, 10);
        }

        // "Raise a corpse as a shade." You pass a spark to the body
        static IEnumerable AnimateSpell(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var spark = new Color(255, 250, 210);
            foreach (var x in Travel(() => Hand(caster), () => Chest(target), 520, (p, v, t) =>
            {
                Emit(p, Vector2.Zero, .04f, 20, 20, spark, spark);
                Emit(p, -v * .05f, .5f, 9, 0, spark, new Color(150, 150, 170), 1.5f);
            }, (a, b, t) => { var q = Vector2.Lerp(a, b, t); q.Y -= 90 * 4 * t * (1 - t); return q; })) yield return x;
            if (Chest(target) is Vector2 c0)
            {
                Burst(c0, 20, spark, new Color(80, 80, 90), 160, .4f, 8);
            }
            // two dark helix strands wind up the body from the feet to above the head, three times round
            float t2 = 0;
            while (t2 < 1.9f)
            {
                t2 += _dt;
                var feet = Feet(target); var head = Head(target);
                if (feet == null || head == null)
                {
                    yield break;
                }
                float u = Math.Min(1, t2 / 1.5f);
                for (int s = 0; s < 2; s++)
                {
                    float ang = u * MathF.PI * 6 + s * MathF.PI;
                    var pos = Vector2.Lerp(feet.Value, head.Value - new Vector2(0, 20), u) + new Vector2(MathF.Cos(ang) * 36, MathF.Sin(ang) * 7);
                    bool front = MathF.Sin(ang) > 0;
                    var c = front ? new Color(150, 150, 165) : new Color(80, 80, 92);
                    for (int i = 0; i < 3; i++) Emit(pos + new Vector2(Rf(-4, 4), Rf(-4, 4)), new Vector2(Rf(-8, 8), Rf(-14, 2)), 1.3f, front ? 14 : 10, 3, c, new Color(30, 30, 36), .8f);
                    if (R.Next(6) == 0)
                    {
                        Emit(pos, new Vector2(0, -30), .5f, 8, 0, new Color(230, 230, 240), new Color(120, 120, 130));
                    }
                }
                yield return null;
            }
            if (Chest(target) is Vector2 c1)
            {
                Ring(c1, 30, 20, new Color(110, 110, 120), 90, .6f, 7);
            }
        }

        // grenades (Game1.HandleGrenadeEffects)
        public static void Grenade(Object g, IEnumerable<Architect> people)
        {
            var who = people?.ToList() ?? new List<Architect>();
            var flight = _flights.FirstOrDefault(f => f.Obj == g);
            void Boom(Vector2 at)
            {
                if (g.Type == "lightning grenade")
                {
                    Run(LightningGrenade(at, who));
                }
                else if (g.Type == "spatial grenade")
                {
                    Run(SpatialGrenade(at, who));
                }
            }
            if (flight != null)
            {
                flight.OnImpact = Boom; // still flying on screen: go off where it lands
            }
            else if (Spot(g) is Vector2 at)
            {
                Boom(at);
            }
            else if (who.Count > 0 && Chest(who[0]) is Vector2 at2)
            {
                Boom(at2);
            }
        }

        static void Lightning(Vector2 a, Vector2 b, Color c, float life)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 1)
            {
                return;
            }
            var n = Vector2.Normalize(new Vector2(-d.Y, d.X));
            int segs = Math.Max(4, (int)(len / 26));
            var prev = a;
            for (int i = 1; i <= segs; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)segs) + (i < segs ? n * Rf(-22, 22) : Vector2.Zero);
                int steps = (int)(Vector2.Distance(prev, p) / 7) + 1;
                for (int k = 0; k < steps; k++) Emit(Vector2.Lerp(prev, p, k / (float)steps), Vector2.Zero, life, 7, 3, Color.White, c);
                prev = p;
            }
        }

        // "The grenade explodes into a swarm of lightning, striking everything around!"
        static IEnumerable LightningGrenade(Vector2 at, List<Architect> who)
        {
            var cyan = new Color(90, 230, 255);
            Burst(at, 60, Color.White, cyan, 520, .45f, 12);
            Ring(at, 6, 32, cyan, 640, .35f, 10);
            for (int flick = 0; flick < 5; flick++)
            {
                foreach (var a in who)
                {
                    if (Chest(a) is Vector2 c)
                    {
                        Lightning(at, c, cyan, .12f);
                        Burst(c, 8, Color.White, cyan, 200, .25f, 7);
                    }
                }
                for (int i = 0; i < 4; i++) Lightning(at, at + Dir(Rf(0, 6.28f)) * Rf(120, 320), cyan, .1f);
                yield return .09f;
            }
        }

        // "The grenade explodes into a massive violet vortex, pulling everything in!"
        static IEnumerable SpatialGrenade(Vector2 at, List<Architect> who)
        {
            var violet = new Color(170, 90, 255); var deep = new Color(60, 10, 110);
            float t = 0;
            while (t < 1.5f)
            {
                t += _dt;
                // the vortex: diamonds spiral in from a wide ring
                for (int i = 0; i < 14; i++)
                {
                    float a = Rf(0, 6.28f), r = Rf(220, 520);
                    var p = at + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * .45f);
                    var inward = Vector2.Normalize(at - p);
                    var swirl = new Vector2(-inward.Y, inward.X);
                    Emit(p, (inward * 1.0f + swirl * .8f) * Rf(260, 420), Rf(.5f, .9f), Rf(6, 12), 1, violet, deep, .2f, 0, false, .02f);
                }
                // everyone caught is dragged in as streaks
                foreach (var a in who)
                    if (Chest(a) is Vector2 c && t < 1.1f)
                    {
                        Emit(c + new Vector2(Rf(-18, 18), Rf(-60, 60)), (at - c) * Rf(1.4f, 2.2f), .5f, 10, 2, new Color(220, 190, 255), violet, 0, 0, false, .03f);
                    }
                Emit(at, Vector2.Zero, .05f, 70 + 30 * MathF.Sin(t * 20), 70, violet, deep, 0, 0, true);
                Emit(at, Vector2.Zero, .05f, 34, 34, new Color(20, 0, 40), new Color(20, 0, 40));
                yield return null;
            }
            // collapse
            Ring(at, 260, 40, violet, -520, .4f, 10);
            yield return .35f;
            Burst(at, 50, Color.White, violet, 300, .5f, 10);
        }

        // test aid
        public static void Test(string name, Architect me, List<Architect> others)
        {
            Run(TestBody(name, me, others));
        }

        static IEnumerable TestBody(string name, Architect me, List<Architect> others)
        {
            yield return .3f;   // let the field draw everyone once so the anchors exist
            var foe = others.FirstOrDefault();
            if (name.StartsWith(Loc.En("path_void.spell")))
            {
                Spell(name.Substring(6), me, others.Take(1));
                yield break;
            }
            if (name.StartsWith("anim:"))
            {
                me.TargetArchitect = foe;
                OnAnimate(me, name.Substring(5));
                yield break;
            }
            switch (name)
            {
                case "levelup": LevelUp(me); break;
                case "cannonhit": case "cannonmiss":   // a ship's cannon shot
                    if (Chest(me) is Vector2 cm && (foe != null ? Chest(foe) : null) is Vector2 cf)
                    {
                        CannonShot(cm, cf + new Vector2(0, 60), name == "cannonhit", cf.X > cm.X);
                    }
                    break;
                case "ambient":   // a conjured spark on the floor, and an undead opponent
                    me.Block.Objects.Add(new Object(null, "spark", new EntityList<Material>() { Game1.GameWorld.Energy }, me));
                    if (foe != null)
                    {
                        foe.IsUndead = true;
                    }
                    break;
                case "status":
                    me.FireSeconds = 30;
                    if (foe != null)
                    {
                        foe.WetCycles = 300;
                        foe.DestabilizedCycles = 300;
                    }
                    break;
                case "waterbolt": Spell("water bolt", me, others.Take(1)); break;
                case "chaosflare": Spell("chaos flare", me, others.Take(1)); break;
                case "animate": Spell("animate", me, others.Take(1)); break;
                case "lightning":
                    if (Chest(foe) is Vector2 a)
                    {
                        Run(LightningGrenade(a, others));
                    }
                    break;
                case "spatial":
                    if (Chest(foe) is Vector2 b)
                    {
                        Run(SpatialGrenade(b, others.Concat(new[] { me }).ToList()));
                    }
                    break;
                case "throw":
                    {
                        // a fake flight
                        var book = me.Block.Objects.FirstOrDefault(o => !o.IsBodyPart && o.AirborneTarget == null);
                        if (book == null || foe == null)
                        {
                            break;
                        }
                        book.Thrower = me; book.AirborneTarget = foe.BodyParts.FirstOrDefault(); book.AirborneCyclesToHitTarget = 15;
                        for (int c = 15; c > 0; c--) { book.AirborneCyclesToHitTarget = c; yield return .05f; }
                        book.AirborneTarget = null;
                        break;
                    }
            }
        }

        static readonly Color LoreBlue = new(120, 120, 230), LoreGold = new(255, 214, 120), LoreIce = new(200, 215, 255);

        static bool LorePassive(string kind, Architect a, Entity other)
        {
            switch (kind)
            {
                case "lorepick": Run(LorePickFx(a)); return true;
                case "lorestun":
                    if (Head(a) is Vector2 h)
                    {
                        for (int i = 0; i < 6; i++) { float ang = i * MathF.PI / 3; Emit(h + Dir(ang) * 22, Dir(ang + MathF.PI / 2) * 40, .7f, 6, 2, LoreIce, LoreBlue * .2f, 1.5f); }
                    }
                    return true;
                case "loreshiba":
                    if (Head(a) is Vector2 sh)
                    {
                        Emit(sh + new Vector2(0, -26), new Vector2(0, -18), .9f, 10, 4, LoreGold * .8f, LoreGold * 0f, .5f, 0, true);
                        Emit(sh + new Vector2(0, -26), Vector2.Zero, .6f, 4, 1, White * .8f, LoreGold * 0f);
                    }
                    return true;
                case "loreshade":
                    if (Chest(a) is Vector2 c)
                    {
                        for (int i = 0; i < 7; i++) Emit(c + new Vector2(Rf(-24, 24), Rf(-60, 60)), new Vector2(Rf(-8, 8), Rf(-20, -6)), Rf(.4f, .7f), Rf(3, 5), 0, LoreBlue * .7f, new Color(10, 10, 30) * 0f);
                    }
                    return true;
            }
            return false;
        }

        static IEnumerable LorePickFx(Architect a)
        {
            if (Chest(a) is not Vector2 c)
            {
                yield break;
            }
            Burst(c, 26, White, LoreGold, 260, .6f, 8);
            Ring(c, 20, 18, LoreBlue, 180, .5f, 6);
            for (int k = 0; k < 8; k++)
            {
                if (Head(a) is not Vector2 h)
                {
                    yield break;
                }
                var p = h + new Vector2(Rf(-60, 60), Rf(-120, -50));
                Emit(p, (h - p) * 1.5f, .6f, 7, 2, LoreGold, White * .2f, 1f);
                yield return .05f;
            }
        }

        public static void LoreChartBurst(Vector2 at, float radius)
        {
            RunTop(LoreChartFx(at, radius));
        }

        static IEnumerable LoreChartFx(Vector2 at, float radius)
        {
            Burst(at, 40, White, LoreGold, 320, .7f, 9);
            Ring(at, radius * .4f, 24, LoreGold, 220, .6f, 7);
            yield return .12f;
            Ring(at, radius * .2f, 16, LoreBlue, 300, .5f, 6);
            for (int i = 0; i < 12; i++) Emit(at + new Vector2(Rf(-radius, radius), Rf(-radius, radius) * .7f), new Vector2(0, Rf(-30, -10)), Rf(.6f, 1f), Rf(5, 9), 0, White, LoreGold * 0f, 0, 0, true);
        }

        static Rectangle _scene;
        static long _sceneFrame = -1;

        static void Seen(Rectangle box)
        {
            if (_sceneFrame != _frame)
            {
                _scene = box;
                _sceneFrame = _frame;
            }
            else
            {
                _scene = Rectangle.Union(_scene, box);
            }
        }

        // the room's floor diamond
        static readonly Vector2 RoomCenter = new(1278, 1037);
        const float RoomHalfW = 470, RoomHalfH = 168, RoomAir = 520;

        static Vector2 FloorPoint(float yOffset, float inset = 0.92f)
        {
            float u = Rf(-1, 1), v = Rf(-1, 1);
            if (Math.Abs(u) + Math.Abs(v) > 1)
            {
                u = Math.Sign(u) * (1 - Math.Abs(u));
                v = Math.Sign(v) * (1 - Math.Abs(v));
            } // fold the corners in
            return RoomCenter + new Vector2(u * RoomHalfW * inset, v * RoomHalfH * inset + yOffset);
        }

        public static void Blaze(float dt, float strength, bool burntOut, float yOffset = 40)
        {
            var flame0 = new Color(255, 230, 140); var flame1 = new Color(200, 40, 10);
            var ash = new Color(70, 66, 64); var ashLight = new Color(150, 140, 130);
            var smoke = new Color(40, 36, 36);
            float k = Math.Clamp(dt * 60f, 0.25f, 3f);   // particles per 60fps frame
            if (!burntOut)
            {
                // flames: tall tongues licking up from the floor
                int flames = (int)(k * (10 + 26 * strength));
                for (int i = 0; i < flames; i++)
                    Emit(FloorPoint(yOffset) - new Vector2(0, Rf(0, 20)), new Vector2(Rf(-25, 25), -Rf(160, 360) * (0.6f + strength)), Rf(.35f, .9f), Rf(10, 22), 2, flame0, flame1, .4f, -60, false, .04f);
                // embers: small bright sparks thrown up
                for (int i = 0; i < (int)(k * (3 + 6 * strength)); i++)
                    Emit(FloorPoint(yOffset) - new Vector2(0, Rf(20, 160)), new Vector2(Rf(-60, 60), -Rf(200, 420)), Rf(.8f, 1.4f), Rf(3, 6), 0, new Color(255, 210, 90), new Color(255, 80, 20), .3f, 40);
                // smoke rolling under the ceiling, along the walls
                for (int i = 0; i < (int)(k * (2 + 5 * strength)); i++)
                    Emit(FloorPoint(yOffset, .8f) - new Vector2(0, RoomAir - Rf(0, 90)), Vector2.Normalize(new Vector2(Rf(-1, 1) < 0 ? -2 : 2, Rf(-1, 1) < 0 ? -1 : 1)) * Rf(10, 35), Rf(1.2f, 2.4f), Rf(26, 48), Rf(50, 80), smoke, new Color(20, 18, 18, 0), .6f, -4);
            }
            // ash, a lot of it: grey flakes tumbling down, each one landing on the floor
            int flakes = (int)(k * (burntOut ? 4 : 8 + 14 * strength));
            for (int i = 0; i < flakes; i++)
            {
                var land = FloorPoint(yOffset);
                float drop = Rf(120, RoomAir), vy = Rf(60, 110);
                Emit(land - new Vector2(0, drop), new Vector2(Rf(-12, 12), vy), Math.Clamp(drop / vy, .8f, 6f), Rf(3, 7), Rf(2, 4), ashLight, ash, 0, 0);
            }
            if (burntOut)
            {
                for (int i = 0; i < (int)(k * 1.5f); i++)
                    Emit(FloorPoint(yOffset) - new Vector2(0, Rf(0, 30)), new Vector2(Rf(-10, 10), -Rf(30, 70)), Rf(1.5f, 3f), Rf(14, 24), Rf(40, 60), smoke, new Color(20, 18, 18, 0), .4f, -6);
            }
        }

        // Someone sets a room alight: a burst from their hand
        public static void Kindle(Architect a)
        {
            var at = Hand(a, true) ?? Chest(a);
            if (at is Vector2 v)
            {
                Burst(v, 40, new Color(255, 230, 140), new Color(220, 60, 10), 260, .6f, 12, -120);
                Ring(v, 10, 18, new Color(255, 160, 60), 280, .4f, 8);
            }
        }

        static readonly Color MeldViolet = new(190, 120, 255), MeldJade = new(110, 255, 170), MeldRose = new(255, 140, 200);

        public static void CritterMeld(Architect a, bool felae)
        {
            if (a == null)
            {
                return;
            }
            try { RunTop(CritterMeldBody(a, felae)); } catch (Exception e) { LastError = e.Message; }
        }

        static Color Rainbow(float t) => new Color(
            (int)(127 + 127 * MathF.Sin(t)), (int)(127 + 127 * MathF.Sin(t + 2.09f)), (int)(127 + 127 * MathF.Sin(t + 4.19f)));

        static IEnumerable CritterMeldBody(Architect a, bool felae)
        {
            Color main = felae ? MeldViolet : Gold, second = felae ? MeldJade : White, third = felae ? MeldRose : new Color(255, 170, 60);
            foreach (var w in Until(() => Chest(a) != null, 2f)) yield return w;

            // 1. the hush: motes from everywhere drawn into the chest, faster and faster
            for (float t = 0; t < 1.1f; t += _dt)
            {
                if (Chest(a) is Vector2 c)
                {
                    int n = 6 + (int)(t * 30);
                    for (int i = 0; i < n; i++)
                    {
                        float ang = Rf(0, MathF.PI * 2), r = Rf(260, 700);
                        var p = c + Dir(ang) * r;
                        Emit(p, (c - p) * Rf(1.4f, 2.2f), Rf(.4f, .6f), Rf(3, 6), 1, i % 2 == 0 ? main : second, White * .2f, 0, 0, false, .03f);
                    }
                    if (R.NextDouble() < .25)
                    {
                        Ring(c, 120 - t * 90, 24, main * .7f, -90, .4f, 5);
                    }
                }
                yield return null;
            }

            // 2. the pillar: light from far above slams down through them
            if (Feet(a) is Vector2 f0)
            {
                Beam(f0 - new Vector2(0, 1500), f0, main, 46, .9f);
                Beam(f0 - new Vector2(0, 1500), f0, second, 22, 1.2f);
                Burst(f0, 160, White, main, 900, .9f, 12, 0, MathF.PI, -MathF.PI / 2);   // a fountain off the ground
            }
            yield return .08f;

            // 3. the detonation: rings, lightning in every direction, a wall of diamonds
            if (Chest(a) is Vector2 c1)
            {
                Burst(c1, 420, White, main, 1400, 1.3f, 14);
                Burst(c1, 220, second, third, 700, 1.8f, 10, 120);
                for (int k = 0; k < 14; k++) { float ang = k * MathF.PI * 2 / 14 + Rf(-.1f, .1f); Lightning(c1, c1 + Dir(ang) * Rf(260, 520), k % 2 == 0 ? main : second, .35f); }
            }
            for (int k = 0; k < 10; k++)
            {
                if (Chest(a) is Vector2 c2)
                {
                    Ring(c2, 20, 64, k % 3 == 0 ? White : k % 3 == 1 ? main : second, 260 + k * 110, .9f + k * .05f, 10 - k * .5f);
                }
                yield return .06f;
            }

            // 4. the afterglow: a crown of orbiting stars, rainbow halos, embers rising for a good while
            for (float t = 0; t < 3.2f; t += _dt)
            {
                if (Chest(a) is Vector2 c3 && Head(a) is Vector2 h && Feet(a) is Vector2 ft)
                {
                    float fade = 1 - t / 3.2f;
                    for (int s = 0; s < 6; s++)
                    {
                        float ang = t * 4.5f + s * MathF.PI / 3;
                        var orbit = c3 + new Vector2(MathF.Cos(ang) * 70, MathF.Sin(ang) * 22 - 40);
                        Emit(orbit, Vector2.Zero, .35f, 9 * fade + 3, 1, s % 2 == 0 ? main : second, White * 0f, 0, 0, true);
                    }
                    var crown = h + new Vector2(MathF.Cos(t * 6) * 30, -34 + MathF.Sin(t * 6) * 8);
                    Emit(crown, new Vector2(0, -20), .5f, 7, 2, Rainbow(t * 5), White * 0f);
                    if (R.NextDouble() < 6 * _dt)
                    {
                        Ring(c3, 30, 40, Rainbow(t * 3) * fade, 320, .7f, 6);
                    }
                    for (int i = 0; i < 8; i++)
                        Emit(new Vector2(ft.X + Rf(-60, 60), Rf(h.Y - 20, ft.Y)), new Vector2(Rf(-14, 14), Rf(-160, -70)), Rf(.6f, 1.2f), Rf(4, 9) * (.4f + fade), 0, i % 2 == 0 ? main : third, second * .2f, .4f);
                    if (R.NextDouble() < 3 * _dt * fade)
                    {
                        Lightning(c3, c3 + Dir(Rf(0, MathF.PI * 2)) * Rf(80, 200), main, .2f);
                    }
                }
                yield return null;
            }

            // 5. one last flare, then calm
            if (Chest(a) is Vector2 c4)
            {
                Burst(c4, 120, White, second, 500, .8f, 9, -60);
                Ring(c4, 10, 48, main, 600, .7f, 8);
            }
        }

        static readonly Color Flame = new(255, 170, 60), FlameDeep = new(200, 50, 20), Smoke = new(60, 56, 54), Splinter = new(130, 82, 40), Foam = new(220, 240, 255), Sea = new(60, 120, 190);

        // A cannon shot from
        public static void CannonShot(Vector2? from, Vector2? to, bool hit, bool ours)
        {
            if (from == null && to == null)
            {
                return;
            }
            Run(CannonShotFx(from, to, hit, ours));
        }

        static IEnumerable CannonShotFx(Vector2? from, Vector2? to, bool hit, bool ours)
        {
            float dir = ours ? 1 : -1;
            if (from is Vector2 m)
            {
                // the muzzle blast: a flash, a cone of fire forward, a rolling smoke cloud
                Emit(m, Vector2.Zero, .12f, 70, 10, Color.White, Flame, 0, 0, true);
                Burst(m, 40, Color.White, Flame, 620, .32f, 14, 0, .9f, ours ? 0 : MathF.PI);
                for (int i = 0; i < 18; i++)
                    Emit(m + new Vector2(Rf(-10, 10), Rf(-10, 10)), new Vector2(dir * Rf(40, 160), Rf(-80, -20)), Rf(.9f, 1.6f), Rf(14, 26), Rf(34, 50), Smoke * .9f, Smoke * 0f, 1.2f, -20);
            }
            if (from is Vector2 a && to is Vector2 b0)
            {
                // the ball's arc (missing, it falls short of the hull)
                var b = hit ? b0 : b0 + new Vector2(-dir * Rf(60, 120), Rf(40, 70));
                const float flight = .42f;
                float t = 0;
                while (t < flight)
                {
                    t += _dt;
                    float u = Math.Min(1, t / flight);
                    var p = Vector2.Lerp(a, b, u) + new Vector2(0, -MathF.Sin(u * MathF.PI) * 140);
                    Emit(p, Vector2.Zero, .05f, 13, 11, new Color(30, 30, 34), new Color(30, 30, 34));
                    Emit(p, new Vector2(-dir * 60, 0), .25f, 6, 0, Flame * .7f, Smoke * 0f, 1, 0, false, .02f);
                    yield return null;
                }
            }
            else
            {
                yield return .3f;
            }
            if (to is not Vector2 at)
            {
                yield break;
            }
            if (!hit)
            {
                var s = at + new Vector2(-dir * 90, 55);
                // a tall splash, falling back
                for (int i = 0; i < 60; i++)
                    Emit(s + new Vector2(Rf(-16, 16), 0), new Vector2(Rf(-90, 90), Rf(-620, -260)), Rf(.6f, 1.0f), Rf(6, 13), 2, Foam, Sea * .4f, .4f, 900);
                Ring(s, 10, 24, Foam, 260, .5f, 9);
                yield break;
            }
            // the hit: white-hot flash
            Emit(at, Vector2.Zero, .25f, 420, 60, Color.White, Flame, 0, 0, true);
            Emit(at, Vector2.Zero, .35f, 220, 40, Color.White, Flame);
            for (int i = 0; i < 26; i++)   // the fireball: fat diamonds that swell and darken
                Emit(at + Dir(Rf(0, 6.28f)) * Rf(0, 50), Dir(Rf(0, 6.28f)) * Rf(60, 260), Rf(.6f, 1.0f), Rf(40, 70), Rf(70, 110), new Color(255, 236, 170), FlameDeep * .6f, 2.5f, -60);
            Burst(at, 160, new Color(255, 240, 200), FlameDeep, 1300, .8f, 30);
            Ring(at, 30, 48, new Color(255, 220, 160), 1300, .4f, 16);
            Ring(at, 10, 36, Color.White, 700, .3f, 10);
            for (int i = 0; i < 60; i++)
                Emit(at, Dir(Rf(-MathF.PI, 0)) * Rf(400, 1200), Rf(.9f, 1.6f), Rf(10, 18), Rf(5, 8), Splinter, Splinter * .5f, .3f, 1500, false, .05f);
            yield return .08f;
            for (int k = 0; k < 4; k++)
            {
                var p2 = at + new Vector2(Rf(-120, 120), Rf(-50, 40));
                Emit(p2, Vector2.Zero, .2f, 200, 30, Color.White, Flame, 0, 0, true);
                Burst(p2, 70, new Color(255, 230, 170), FlameDeep, 700, .6f, 24);
                for (int i = 0; i < 8; i++) Emit(p2, Dir(Rf(0, 6.28f)) * Rf(40, 160), Rf(.5f, .8f), Rf(30, 50), Rf(50, 80), Flame, FlameDeep * .5f, 2.5f, -80);
                yield return .1f;
            }
            float tt = 0;
            while (tt < 2.2f)
            {
                tt += _dt;
                for (int i = 0; i < 6; i++)   // a black smoke column
                    Emit(at + new Vector2(Rf(-90, 90), Rf(-30, 20)), new Vector2(Rf(-40, 40), Rf(-220, -100)), Rf(1.4f, 2.4f), Rf(24, 40), Rf(70, 110), Smoke, Smoke * 0f, .5f, -40);
                if (tt < 1.4f)   // the hull still burning: licks of flame and embers
                {
                    Emit(at + new Vector2(Rf(-80, 80), Rf(-10, 20)), new Vector2(Rf(-20, 20), Rf(-180, -90)), Rf(.3f, .5f), Rf(18, 30), 4, new Color(255, 200, 90), FlameDeep * .3f, 1, -100);
                    for (int i = 0; i < 4; i++)
                        Emit(at + new Vector2(Rf(-60, 60), Rf(-20, 20)), new Vector2(Rf(-120, 120), Rf(-320, -120)), Rf(.5f, 1f), Rf(3, 6), 0, new Color(255, 220, 120), FlameDeep * 0f, .5f, 300);
                }
                yield return null;
            }
        }
    }
}
