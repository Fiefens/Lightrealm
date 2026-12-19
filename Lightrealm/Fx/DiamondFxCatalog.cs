// the rest of the catalogue
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Fx
{
    public static partial class DiamondFx
    {
        const float SkyY = 500;
        static readonly Color Gold = new(255, 220, 110), White = new(250, 250, 255), Fire = new(255, 150, 40), Ember = new(190, 40, 10);

        static Entity FirstTarget(Architect a)
        {
            var subs = CommandProcessor.CurrentSubjects;
            if (CommandProcessor.CurrentExecutor == a && subs != null && subs.Count > 0)
            {
                return subs[0];
            }
            return a.TargetArchitect;
        }

        static IEnumerable<Architect> RoomPeople(Architect a) =>
            (a.Room != null ? a.Room.Architects : a.Block?.Architects)?.Where(x => x != null && x.IsAlive) ?? Enumerable.Empty<Architect>();

        public static void OnAnimate(Architect a, string id)
        {
            if (a == null || id == null)
            {
                return;
            }
            var t = FirstTarget(a);
            switch (id)
            {
                // paths
                case "starstrikecast":
                    if (Hand(a) is Vector2 h1)
                    {
                        Burst(h1, 26, White, Gold, 220, .4f, 10);
                    }
                    break;            // "Stars fly from your hands!"
                case "flamestrikecast":
                    if (Hand(a) is Vector2 h2)
                    {
                        Burst(h2, 30, new Color(255, 220, 120), Ember, 200, .5f, 13, -200);
                    }
                    break;
                case "starsmitecast": Run(Starsmite(a, t)); break;
                case "heatobjectcast": Run(Sear(a)); break;
                case "conjuresparkcast": Run(ConjureSpark(a)); break;
                case "evoke":
                    switch (CommandProcessor.CurrentCommandId)
                    {
                        case "evoke_strike": Run(HeavenBeam(t, White, 1f)); break;
                        case "evoke_blindness": Run(BlindingFlash(a)); break;
                        case "evoke_healing": foreach (var p in RoomPeople(a).Where(p => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(p))) Run(Rise(p, Gold, 1.6f, 5)); break;
                        case "evoke_nexus": Run(Nexus(a)); break;
                    }
                    break;
                case "inflame": Run(Inflame(a)); break;
                case "unflame":
                    if (Chest(a) is Vector2 uf)
                    {
                        Burst(uf, 22, new Color(255, 170, 80), new Color(70, 70, 75), 90, .9f, 10, -60);
                    }
                    break;   // Heat 8 "unflame"
                case "tamecreaturecast": Run(Petals(a, t)); break;
                case "augmentcast": Run(Rings(t, new Color(170, 230, 90), Gold, 4)); break;
                case "raisedeadcast": Run(RaiseDead(a, t)); break;
                case "spectralboltcast":
                    if (Chest(a) is Vector2 c1)
                    {
                        Burst(c1, 18, new Color(200, 240, 255), new Color(60, 90, 140), 120, .6f, 9, -40);
                    }
                    break;
                case "liquifycast": Run(Liquify(t)); break;
                case "splitcast": Run(Split(t)); break;
                case "blipcast":
                    if (Hand(a) is Vector2 h3)
                    {
                        Burst(h3, 20, new Color(255, 120, 200), new Color(90, 0, 120), 160, .4f, 9);
                    }
                    break;
                case "blipL1": Run(Rift(a, .6f, 1)); break;
                case "blipL2": Run(Rift(a, .8f, 2)); break;
                case "blipL3": Run(BlipAway(a)); break;
                case "realityshitcast": Run(RealityShift(t, CommandProcessor.CurrentCommandId ?? "")); break;
                case "becomeshadow": Run(ShadowWrap(a, true)); break;    // "You enter the darkness."
                case "exitshadow": Run(ShadowWrap(a, false)); break;     // "You exit the shadows."
                // invocations
                case "takeflight":
                    if (Feet(a) is Vector2 f2)
                    {
                        for (int i = 0; i < 30; i++) { float an = i * MathF.PI * 2 / 30; Emit(f2, new Vector2(MathF.Cos(an) * 160, MathF.Sin(an) * 40 - 60), .6f, 8, 2, White, new Color(160, 200, 230), 1.5f); }
                    }
                    break;
                case "crystal": Run(CrystalInto(a)); break;               // "You invoke the crystal... acquire the gift"
                case "cursecast": Run(Curse(a, t)); break;
                case "degravitatecast": Run(Rise(t, new Color(170, 220, 255), 1.0f, 3)); break;
                case "mindreavecast": Run(Mindreave(a, t)); break;
                case "peercast": Run(PeerRing(a)); break;
                case "shapeshift": Run(Cocoon(a)); break;
                case "flightboost":
                    if (Feet(a) is Vector2 f1)
                    {
                        Burst(f1, 30, White, new Color(160, 200, 230), 260, .5f, 9, 0, MathF.PI * .8f, MathF.PI / 2);
                    }
                    break;
                // constructs
                // construct powers
                case "energybolts": Run(BoltCharge(a)); break;
                case "cloaking": Run(Cloak(a)); break;
                case "magneticfield": Run(Magnetic(a)); break;
                case "shockwave": Run(Shockwave(a)); break;
                case "slowray": Run(SlowRay(a)); break;
                case "pulsebashcharge": Run(PulseCharge(a)); break;
                case "pulsebashhit": Run(PulseHit(a)); break;
                // skills
                case "doublestrike": Run(Schwoosh(a, new Color(220, 230, 255), 2)); break;
                case "quickstrike": Run(Schwoosh(a, new Color(255, 250, 200), 1, fast: true)); break;
                case "severingstrike": Run(Schwoosh(a, new Color(255, 70, 70), 1)); break;
                case "deflect":
                    if (Chest(a) is Vector2 c3)
                    {
                        Ring(c3, 30, 24, new Color(200, 230, 255), 160, .4f, 9);
                    }
                    break;
                case "escape": Run(Dash(a)); break;
                case "finale": Run(Charge(a, new Color(255, 50, 50))); break;
                case "concentration": Run(Narrow(a, new Color(190, 160, 255))); break;
                // path rework
                case "walk": case "sprint":
                    if (a.PathOfTimeLevel >= 2 && Chest(a) is Vector2 qk)
                    {
                        for (int i = 0; i < 12; i++) Emit(qk + new Vector2(Rf(-24, 24), Rf(-80, 90)), new Vector2(Rf(-30, 30), 0), .5f, 6, 2, TimeTeal * .5f, TimeTeal * .03f, 1f);
                    }
                    break;
            }
        }

        static bool MoreSpells(string spell, Architect caster, List<Entity> list)
        {
            switch (spell)
            {
                case "ice shock": foreach (var t in list) Run(IceShock(caster, t)); return true;
                case "flash flame": foreach (var t in list) Run(FlashFlame(caster, t)); return true;
                case "tremor": Run(Tremor(caster, list)); return true;
                case "truthfulness": foreach (var t in list) Run(Thread(caster, t, White)); return true;
                case "rise": foreach (var t in list) Run(Updraft(caster, t)); return true;
                case "hold": foreach (var t in list) Run(HoldSnap(caster, t)); return true;
                case "force throw": foreach (var t in list.Skip(1)) Run(Thread(caster, t, new Color(180, 120, 255))); return true;
                case "shatter": foreach (var t in list) Run(Shatter(caster, t)); return true;
                case "intercept": foreach (var t in list) Run(Fractalize(t)); return true;
                case "expel": foreach (var t in list) Run(FractalRift(caster, t, inward: true)); return true;
                case "extract": foreach (var t in list) Run(FractalRift(caster, t, inward: false)); return true;
                case "revive": foreach (var t in list) Run(Revive(caster, t, false)); return true;
                case "resurrect": foreach (var t in list) Run(Revive(caster, t, true)); return true;
                case "emergent growth": foreach (var t in list) Run(Vines(caster, t)); return true;
                case "immortalize": foreach (var t in list) Run(Pillar(caster, t, new Color(255, 80, 255))); return true;
                // the five ancient spells cover the whole screen, panels included (RunTop)
                case "ethereal rupture": RunTop(EtherealRupture(caster)); return true;
                case "emergence": foreach (var t in list) RunTop(Emergence(caster, t)); return true;
                case "eternal bind": foreach (var t in list) RunTop(EternalBind(caster, t)); return true;
                case "expunge": foreach (var t in list) RunTop(Expunge(caster, t)); return true;
                case "echo": foreach (var t in list) RunTop(Echo(caster, t)); return true;
            }
            return false;
        }

        // shared pieces
        static IEnumerable Bolt(Architect caster, Entity target, float speed, Color core, Color trail, float size, Action<Vector2> onHit)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            Vector2 end = Vector2.Zero;
            foreach (var x in Travel(() => Hand(caster), () => Spot(target), speed, (p, v, t) =>
            {
                end = p;
                Emit(p, Vector2.Zero, .04f, size, size, core, core);
                for (int i = 0; i < 3; i++) Emit(p + new Vector2(Rf(-5, 5), Rf(-5, 5)), -v * .08f + new Vector2(Rf(-25, 25), Rf(-25, 25)), .45f, size * .5f, 0, core, trail, 1.5f);
            })) yield return x;
            onHit(end);
        }

        static void Beam(Vector2 a, Vector2 b, Color c, float width, float life)
        {
            float len = Vector2.Distance(a, b); int n = Math.Max(2, (int)(len / 9));
            for (int i = 0; i <= n; i++) Emit(Vector2.Lerp(a, b, i / (float)n) + new Vector2(Rf(-width * .25f, width * .25f), 0), Vector2.Zero, life, width, width * .4f, Color.White, c);
        }

        static IEnumerable Rise(Entity who, Color c, float seconds, int rate)
        {
            float t = 0;
            while (t < seconds)
            {
                t += _dt;
                if (Feet(who) is Vector2 f && Head(who) is Vector2 h)
                {
                    for (int i = 0; i < rate; i++) Emit(new Vector2(f.X + Rf(-28, 28), Rf(h.Y, f.Y)), new Vector2(Rf(-10, 10), Rf(-90, -40)), Rf(.5f, 1f), Rf(5, 9), 0, c, c * .3f, .5f);
                }
                yield return null;
            }
        }

        static IEnumerable Rings(Entity who, Color c0, Color c1, int count)
        {
            for (int k = 0; k < count; k++)
            {
                if (Feet(who) is Vector2 f && Head(who) is Vector2 h)
                {
                    float y = MathHelper.Lerp(f.Y, h.Y, k / (float)Math.Max(1, count - 1));
                    for (int i = 0; i < 16; i++) { float a = i * MathF.PI * 2 / 16; Emit(new Vector2(f.X, y) + new Vector2(MathF.Cos(a) * 34, MathF.Sin(a) * 8), new Vector2(0, -20), .6f, 8, 2, c0, c1); }
                }
                yield return .12f;
            }
        }

        static IEnumerable Thread(Architect caster, Entity target, Color c)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            float t = 0;
            while (t < .7f)
            {
                t += _dt;
                if (Head(caster) is Vector2 a && Spot(target) is Vector2 b)
                {
                    int n = 18;
                    for (int i = 0; i < n; i++) Emit(Vector2.Lerp(a, b, (i + Rf(0, 1)) / n), Vector2.Zero, .08f, 5, 3, c, c);
                }
                yield return null;
            }
            if (Head(target) is Vector2 hd)
            {
                Ring(hd, 22, 14, c, -40, .5f, 6);
            }
        }

        static IEnumerable Pillar(Architect caster, Entity target, Color c)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            float t = 0;
            while (t < 1.4f)
            {
                t += _dt;
                if (Feet(target) is Vector2 f)
                {
                    for (int i = 0; i < 8; i++) Emit(f + new Vector2(Rf(-24, 24), 0), new Vector2(Rf(-6, 6), Rf(-420, -220)), Rf(.5f, .9f), Rf(6, 11), 1, White, c, .3f);
                }
                yield return null;
            }
            if (Head(target) is Vector2 h)
            {
                Ring(h - new Vector2(0, 16), 26, 18, c, 0, 1f, 8);
            }
        }

        // spells
        // "Expose a target to an unrelenting swirl of frost."
        static IEnumerable IceShock(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            float t = 0; var ice = new Color(170, 240, 255);
            while (t < 1.3f)
            {
                t += _dt;
                if (Chest(target) is Vector2 c)
                {
                    for (int i = 0; i < 12; i++)
                    {
                        float r = MathHelper.Lerp(160, 34, t / 1.3f) * Rf(.7f, 1.1f), a = Rf(0, 6.28f) + t * 8;
                        var p = c + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * .6f + Rf(-60, 60));
                        Emit(p, new Vector2(-MathF.Sin(a), MathF.Cos(a) * .6f) * 300 + (c - p) * 1.5f, .45f, Rf(9, 16), 2, White, ice, 1f);
                    }
                }
                yield return null;
            }
            if (Chest(target) is Vector2 c2)
            {
                for (int i = 0; i < 24; i++) Emit(c2 + new Vector2(Rf(-26, 26), Rf(-80, 90)), Vector2.Zero, Rf(.8f, 1.4f), Rf(5, 9), 2, ice, new Color(80, 160, 220), 0, 40, true);
            }
        }

        // "Concentrate heat energy at the target, igniting them."
        static IEnumerable FlashFlame(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            float t = 0;
            while (t < .55f)
            {
                t += _dt;
                if (Chest(target) is Vector2 c)
                {
                    for (int i = 0; i < 6; i++) { float a = Rf(0, 6.28f), r = Rf(120, 220) * (1 - t / .55f) + 20; var p = c + Dir(a) * r; Emit(p, (c - p) * 3f, .25f, Rf(5, 9), 2, new Color(255, 200, 90), Fire); }
                }
                yield return null;
            }
            if (Chest(target) is Vector2 c3)
            {
                Burst(c3, 50, new Color(255, 240, 180), Ember, 320, .6f, 13, -260);
                for (int i = 0; i < 30; i++) Emit(c3 + new Vector2(Rf(-20, 20), Rf(-10, 30)), new Vector2(Rf(-40, 40), Rf(-300, -120)), Rf(.5f, 1f), Rf(9, 15), 1, new Color(255, 210, 90), Ember, 1f);
            }
        }

        // "Destabilizes all architects and objects in the area except for the TARGETS."
        static IEnumerable Tremor(Architect caster, List<Entity> spared)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var dirt = new Color(150, 120, 90);
            for (int wave = 0; wave < 3; wave++)
            {
                if (Feet(caster) is Vector2 f)
                {
                    for (int i = 0; i < 40; i++) { float a = i * MathF.PI * 2 / 40; Emit(f, new Vector2(MathF.Cos(a) * 520, MathF.Sin(a) * 130), .7f, 10, 3, dirt, new Color(80, 60, 40), .8f); }
                }
                foreach (var p in RoomPeople(caster).Where(p => p != caster && !spared.Contains(p)))
                    if (Feet(p) is Vector2 pf)
                    {
                        Burst(pf, 10, dirt, new Color(70, 50, 30), 160, .5f, 8, 500, MathF.PI * .8f, -MathF.PI / 2);
                    }
                yield return .22f;
            }
        }

        // "Fling an object or weakened architect into the air."
        static IEnumerable Updraft(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            float t = 0;
            while (t < .8f)
            {
                t += _dt;
                if (Feet(target) is Vector2 f)
                {
                    for (int i = 0; i < 7; i++) Emit(f + new Vector2(Rf(-30, 30), 0), new Vector2(Rf(-20, 20), Rf(-520, -300)), .5f, Rf(6, 10), 1, White, new Color(160, 200, 255), .5f, 0, false, .02f);
                }
                yield return null;
            }
            if (Feet(target) is Vector2 f2)
            {
                Ring(f2, 10, 20, White, 300, .35f, 8);
            }
        }

        // "Cause an architect to freeze in place, or an airborne object to fall out of the sky."
        static IEnumerable HoldSnap(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var c = new Color(200, 210, 255);
            for (int k = 0; k < 4; k++)
            {
                if (Chest(target) is Vector2 p)
                {
                    Ring(p, 120 - k * 20, 24, c, -260, .35f, 8);
                }
                yield return .07f;
            }
            if (Chest(target) is Vector2 p2)
            {
                for (int i = 0; i < 30; i++) Emit(p2 + new Vector2(Rf(-40, 40), Rf(-90, 90)), Vector2.Zero, 1.2f, 5, 4, c, c * .5f);
            }
        }

        static IEnumerable Shatter(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            if (Spot(target) is not Vector2 c)
            {
                yield break;
            }
            if (target is Object o && !o.IsBodyPart)
            {
                var col = ObjColor(o);
                for (int i = 0; i < 240; i++) { float a = Rf(0, 6.28f); Emit(c, Dir(a) * Rf(40, 520), Rf(.5f, 1.2f), Rf(2, 6), 0, col, col * .3f, 1.6f, 400); }
                Ring(c, 4, 30, White, 600, .25f, 6);
            }
            else
            {
                for (int i = 0; i < 70; i++) { float a = Rf(0, 6.28f); Emit(c, Dir(a) * Rf(80, 360), Rf(.4f, .8f), Rf(5, 11), 1, new Color(220, 240, 255), new Color(120, 150, 200), 2f, 0, true); }
            }
        }

        // "Instantly fractallize an airborne projectile." Diamonds dividing into smaller diamonds.
        static IEnumerable Fractalize(Entity target)
        {
            var at = Spot(target) ?? _flights.FirstOrDefault(f => f.Obj == target)?.Last;
            if (at is not Vector2 c)
            {
                yield break;
            }
            float size = 26; var col = new Color(190, 140, 255);
            var pts = new List<Vector2> { c };
            for (int gen = 0; gen < 4; gen++)
            {
                var next = new List<Vector2>();
                foreach (var p in pts) { Emit(p, Vector2.Zero, .18f, size, size * .6f, White, col, 0, 0, true); for (int k = 0; k < 4; k++) next.Add(p + Dir(k * MathF.PI / 2) * size * .8f); }
                pts = next; size *= .5f;
                yield return .09f;
            }
        }

        // expel: "Banish an object or a weakened creature to the fractal plane." / extract
        static IEnumerable FractalRift(Architect caster, Entity target, bool inward)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            var col = new Color(150, 90, 255);
            float t = 0;
            while (t < 1.2f)
            {
                t += _dt;
                if (Chest(target) is Vector2 c)
                {
                    float open = MathF.Sin(MathF.Min(1, t / 1.2f) * MathF.PI);
                    Emit(c, Vector2.Zero, .05f, 120 * open, 160 * open, col, col, 0, 0, true);
                    Emit(c, Vector2.Zero, .05f, 90 * open, 120 * open, new Color(20, 0, 40) * .8f, new Color(20, 0, 40) * .8f);
                    for (int i = 0; i < 6; i++)
                    {
                        var p = c + new Vector2(Rf(-34, 34), Rf(-100, 100));
                        if (inward)
                        {
                            Emit(p, (c - p) * 3, .35f, 9, 1, White, col);
                        }
                        else
                        {
                            Emit(c, (p - c) * 3, .35f, 2, 9, col, White);
                        }
                    }
                }
                yield return null;
            }
        }

        static IEnumerable Revive(Architect caster, Entity target, bool mend)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            Run(Rise(target, new Color(255, 245, 210), 1.4f, 6));
            for (int k = 0; k < 10; k++)
            {
                if (Head(target) is Vector2 h)
                {
                    Ring(h - new Vector2(0, 60 - k * 5), 30, 16, Gold, 0, .25f, 7);
                }
                yield return .05f;
            }
            if (mend)
            {
                yield return Rings(target, new Color(140, 255, 140), Gold, 6);
            }
        }

        // "Cover a target in combat-diminishing plants."
        static IEnumerable Vines(Architect caster, Entity target)
        {
            foreach (var x in WaitRelease(caster)) yield return x;
            float t = 0; var leaf = new Color(70, 200, 70);
            while (t < 1.2f)
            {
                t += _dt;
                if (Feet(target) is Vector2 f && Head(target) is Vector2 h)
                {
                    for (int s = 0; s < 3; s++)
                    {
                        float u = Math.Min(1, t / 1.0f), ang = u * 8 + s * 2.1f;
                        var p = Vector2.Lerp(f, h, u * .85f) + new Vector2(MathF.Cos(ang) * 26, 0);
                        Emit(p, Vector2.Zero, 1.4f, Rf(7, 11), 5, leaf, new Color(30, 110, 30));
                    }
                }
                yield return null;
            }
        }

        // paths
        static IEnumerable Starsmite(Architect caster, Entity target)
        {
            var at = Spot(target);
            if (at is not Vector2 c0)
            {
                yield break;
            }
            var portal = new Vector2(c0.X, Math.Max(SkyY + 40, c0.Y - 380));
            float t = 0;
            // the portal opens in the "sky" and charges
            while (t < 1.1f)
            {
                t += _dt; float open = Math.Min(1, t / .5f);
                for (int i = 0; i < 18; i++)
                {
                    float a = Rf(0, 6.28f) + t * 6, r = Rf(30, 150) * open;
                    var p = portal + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * .35f);
                    Emit(p, new Vector2(-MathF.Sin(a), MathF.Cos(a) * .35f) * 260 + (portal - p) * 1.2f, .35f, Rf(6, 12), 1, i % 3 == 0 ? White : Gold, new Color(120, 60, 200), .5f);
                }
                Emit(portal, Vector2.Zero, .05f, 60 * open, 22 * open, new Color(30, 10, 60), new Color(30, 10, 60));
                yield return null;
            }
            // the beam
            float bt = 0;
            while (bt < .9f)
            {
                bt += _dt;
                var c = Spot(target) ?? c0;
                float w = 44 * (1 - bt / .9f * .6f);
                Beam(portal, c, Gold, w, .08f);
                Beam(portal, c, White, w * .45f, .06f);
                Burst(c, 8, White, Gold, 420, .4f, 12, -100);
                yield return null;
            }
            var hit = Spot(target) ?? c0;
            Ring(hit, 10, 48, Gold, 700, .5f, 14);
            for (int i = 0; i < 80; i++) Emit(hit + new Vector2(Rf(-40, 40), Rf(-10, 10)), new Vector2(Rf(-200, 200), Rf(-420, -60)), Rf(.8f, 1.6f), Rf(5, 10), 0, Gold, Ember, 1.2f, 300);
            for (int k = 0; k < 20; k++) { Emit(portal, Vector2.Zero, .05f, 60 * (1 - k / 20f), 22 * (1 - k / 20f), new Color(80, 40, 140), new Color(80, 40, 140), 0, 0, true); yield return null; }
        }

        // "The ... in your hand heats up intensely!"
        static IEnumerable Sear(Architect a)
        {
            float t = 0;
            while (t < 1.6f)
            {
                t += _dt;
                if (Hand(a, true) is Vector2 h)
                {
                    for (int i = 0; i < 3; i++) Emit(h + new Vector2(Rf(-8, 8), Rf(-40, 6)), new Vector2(Rf(-10, 10), Rf(-80, -30)), .45f, Rf(5, 8), 0, new Color(255, 180, 60), Ember, .5f);
                }
                yield return null;
            }
        }

        // "You hold your hand out, collecting light... A radiant spark appears!"
        static IEnumerable ConjureSpark(Architect a)
        {
            float t = 0;
            while (t < .7f)
            {
                t += _dt;
                if (Hand(a) is Vector2 h)
                {
                    for (int i = 0; i < 4; i++) { float an = Rf(0, 6.28f), r = Rf(60, 120); Emit(h + Dir(an) * r, -Dir(an) * r * 2.6f, .38f, 6, 2, White, Gold); }
                }
                yield return null;
            }
            if (Hand(a) is Vector2 h2)
            {
                Burst(h2, 30, White, Gold, 200, .4f, 9);
                Emit(h2, Vector2.Zero, .5f, 26, 4, White, Gold);
            }
        }

        // "A heavenly beam pierces through..." straight down from the top of the play area
        static IEnumerable HeavenBeam(Entity target, Color c, float seconds)
        {
            float t = 0;
            while (t < seconds)
            {
                t += _dt;
                if (Spot(target) is Vector2 p)
                {
                    float w = 30 * MathF.Sin(MathF.Min(1, t / seconds) * MathF.PI) + 6;
                    Beam(new Vector2(p.X, SkyY), p, c, w, .07f);
                    Burst(p, 4, White, c, 260, .35f, 8);
                }
                yield return null;
            }
        }

        // "consume a spark and blind nearby hostiles"
        static IEnumerable BlindingFlash(Architect a)
        {
            if (Chest(a) is not Vector2 c)
            {
                yield break;
            }
            Emit(c, Vector2.Zero, .35f, 40, 600, White, White * .0f);
            for (int k = 0; k < 3; k++) { Ring(c, 10, 40, White, 900 - k * 200, .5f, 12); yield return .06f; }
        }

        // "A photonexus appears!" a spinning lattice assembling beside the caster
        static IEnumerable Nexus(Architect a)
        {
            if (Chest(a) is not Vector2 c0)
            {
                yield break;
            }
            var c = c0 + new Vector2(90, 0);
            float t = 0;
            while (t < 1.3f)
            {
                t += _dt; float u = Math.Min(1, t / 1f);
                for (int i = 0; i < 8; i++) { float an = i * MathF.PI / 4 + t * 3; var p = c + new Vector2(MathF.Cos(an) * 60 * (1.6f - u * .6f), MathF.Sin(an) * 60 * (1.6f - u * .6f)); Emit(p, Vector2.Zero, .06f, 10, 10, White, Gold, 0, 0, true); }
                yield return null;
            }
            Burst(c, 40, White, Gold, 260, .5f, 10);
        }

        // "Set self on fire at will" / "Your flame burns brighter!" An eruption
        static IEnumerable Inflame(Architect a)
        {
            if (Feet(a) is Vector2 f0)
            {
                for (int i = 0; i < 48; i++) { float an = i * MathF.PI * 2 / 48; Emit(f0, new Vector2(MathF.Cos(an) * 360, MathF.Sin(an) * 90), .8f, 14, 4, new Color(255, 200, 80), Ember, 1f); }
            }
            float t = 0;
            while (t < 1.4f)
            {
                t += _dt; float k = 1 - t / 1.4f;
                if (Feet(a) is Vector2 f && Head(a) is Vector2 h)
                {
                    for (int i = 0; i < (int)(16 * k) + 4; i++) Emit(new Vector2(f.X + Rf(-40, 40), Rf(h.Y, f.Y)), new Vector2(Rf(-40, 40), Rf(-520, -200) * (.5f + k)), Rf(.4f, .9f), Rf(9, 18), 1, new Color(255, 230, 120), Ember, 1f);
                    if (t < .3f)
                    {
                        Emit(h, Vector2.Zero, .2f, 240 * (1 - t / .3f), 0, new Color(255, 160, 40) * .6f, Ember * .0f);
                    }
                }
                yield return null;
            }
        }

        static IEnumerable Petals(Architect a, Entity target)
        {
            foreach (var x in Travel(() => Hand(a), () => Chest(target), 260, (p, v, t) => Emit(p + new Vector2(Rf(-14, 14), Rf(-14, 14)), new Vector2(Rf(-20, 20), Rf(-20, 20)), .8f, 8, 3, new Color(180, 255, 170), new Color(80, 170, 80)))) yield return x;
            float t2 = 0;
            while (t2 < 1f)
            {
                t2 += _dt;
                if (Chest(target) is Vector2 c)
                {
                    float an = t2 * 7;
                    Emit(c + new Vector2(MathF.Cos(an) * 40, MathF.Sin(an) * 14), Vector2.Zero, .6f, 8, 2, new Color(200, 255, 190), new Color(80, 170, 80));
                }
                yield return null;
            }
        }

        // "You conjure a spark of dark energy, and speak the name of..."
        static IEnumerable RaiseDead(Architect a, Entity target)
        {
            var dark = new Color(90, 20, 30);
            foreach (var x in Travel(() => Hand(a), () => Chest(target), 420, (p, v, t) => { Emit(p, Vector2.Zero, .04f, 14, 14, new Color(40, 10, 20), new Color(40, 10, 20)); Emit(p, -v * .05f, .5f, 8, 0, new Color(160, 30, 40), dark, 1.5f); })) yield return x;
            float t2 = 0;
            while (t2 < 1.3f)
            {
                t2 += _dt;
                if (Feet(target) is Vector2 f)
                {
                    for (int i = 0; i < 5; i++) Emit(f + new Vector2(Rf(-36, 36), Rf(-10, 0)), new Vector2(Rf(-15, 15), Rf(-160, -60)), Rf(.7f, 1.2f), Rf(9, 15), 2, new Color(60, 15, 25), new Color(15, 5, 10), .6f);
                }
                yield return null;
            }
        }

        // "Liquify objects and structures"
        static IEnumerable Liquify(Entity target)
        {
            var an = Find(target);
            if (an == null)
            {
                yield break;
            }
            var box = an.Box;
            var col = target is Structure s && s.Materials?.Count > 0 && Game1.ColorConverter.TryGetValue(s.Materials[0].Color, out var sc) ? sc : target is Object o ? ObjColor(o) : new Color(150, 150, 160);
            bool big = target is Structure;
            // reality's own light red runs through it
            var reality = new Color(255, 120, 135);
            var hot = Color.Lerp(col, reality, big ? .65f : .4f);
            float dur = big ? 2.4f : 1.2f, t = 0;
            while (t < dur)
            {
                t += _dt; float u = t / dur;
                int n = big ? 70 : 8;
                for (int i = 0; i < n; i++)
                {
                    float x = Rf(box.Left, box.Right), y = MathHelper.Lerp(box.Top, box.Bottom, Rf(u * .7f, 1f));
                    Emit(new Vector2(x, y), new Vector2(Rf(-30, 30), Rf(60, 240)), Rf(.5f, 1.1f), Rf(big ? 16 : 5, big ? 32 : 9), 2, Color.Lerp(hot, reality, .5f), col * .6f, .3f, 500);
                }
                // the puddle spreads along the floor
                for (int i = 0; i < (big ? 22 : 4); i++) Emit(new Vector2(box.Center.X + Rf(-1, 1) * box.Width * (.4f + u), box.Bottom + Rf(-4, 4)), new Vector2(Rf(-80, 80), 0), 1.2f, Rf(big ? 12 : 6, big ? 24 : 12), 8, hot, col * .4f, .8f, 0);
                yield return null;
            }
        }

        static IEnumerable Split(Entity target)
        {
            var an = Find(target);
            if (an == null)
            {
                yield break;
            }
            var b = an.Box; var col = target is Object o ? ObjColor(o) : White;
            for (int i = 0; i < 40; i++) { var p = new Vector2(Rf(b.Left, b.Right), Rf(b.Top, b.Bottom)); Emit(p, new Vector2(p.X < b.Center.X ? -120 : 120, 0), .6f, 7, 2, White, col, 2f); }
            yield break;
        }

        // blip tries: a jagged rift flickers around the target, stronger each time
        static IEnumerable Rift(Architect target, float seconds, int strength)
        {
            float t = 0; var pink = new Color(255, 110, 210);
            while (t < seconds)
            {
                t += _dt;
                if (Chest(target) is Vector2 c && R.Next(3) == 0)
                {
                    var a = c + new Vector2(Rf(-50, 50), Rf(-110, -40)); var b = a + new Vector2(Rf(-30, 30), Rf(60, 140));
                    Lightning(a, b, pink, .1f + .05f * strength);
                }
                yield return null;
            }
        }

        // "...and blip X from reality!" torn into diamonds and sucked into the rift
        static IEnumerable BlipAway(Architect target)
        {
            var c0 = Chest(target);
            if (c0 is not Vector2 c)
            {
                yield break;
            }
            var rift = c + new Vector2(0, -20);
            float t = 0; var pink = new Color(255, 110, 210);
            while (t < 1.4f)
            {
                t += _dt; float open = MathF.Sin(MathF.Min(1, t / 1.4f) * MathF.PI);
                Emit(rift, Vector2.Zero, .05f, 40 * open, 220 * open, pink, pink, 0, 0, true);
                Emit(rift, Vector2.Zero, .05f, 26 * open, 180 * open, new Color(15, 0, 25), new Color(15, 0, 25));
                for (int i = 0; i < 10; i++) { var p = c + new Vector2(Rf(-40, 40), Rf(-110, 100)); Emit(p, (rift - p) * 3.5f, .3f, Rf(6, 11), 1, White, pink); }
                yield return null;
            }
            Burst(rift, 60, White, pink, 400, .5f, 10);
        }

        // Reality LVL 2: increase/decrease integrity, temperature, aerodynamics, weight of an object
        static IEnumerable RealityShift(Entity target, string command)
        {
            bool up = command.StartsWith("increase");
            var col = command.Contains("temperature") ? (up ? new Color(255, 120, 60) : new Color(110, 180, 255))
                    : command.Contains("weight") ? new Color(170, 130, 90) : command.Contains("aerodynamics") ? White : new Color(170, 170, 180);
            float t = 0;
            while (t < .9f)
            {
                t += _dt;
                if (Spot(target) is Vector2 c)
                {
                    float an = t * 9;
                    Emit(c + new Vector2(MathF.Cos(an) * 30, MathF.Sin(an) * 10), new Vector2(0, up ? -120 : 120), .4f, 7, 2, col, col * .4f);
                }
                yield return null;
            }
        }

        // invocations
        static IEnumerable Curse(Architect a, Entity target)
        {
            var sick = new Color(120, 200, 60); var black = new Color(20, 30, 10);
            foreach (var x in Bolt(a, target, 700, sick, black, 16, at => { Burst(at, 40, sick, black, 240, .7f, 11); })) yield return x;
            float t = 0;
            while (t < 1f)
            {
                t += _dt;
                if (Chest(target) is Vector2 c && R.Next(2) == 0)
                {
                    Emit(c + new Vector2(Rf(-26, 26), Rf(-80, 80)), new Vector2(0, 40), .8f, 7, 2, black, sick * .4f);
                }
                yield return null;
            }
        }

        // "You tear a rift in the mind of..."
        static IEnumerable Mindreave(Architect a, Entity target)
        {
            var purple = new Color(190, 90, 255);
            float t = 0;
            while (t < 1.2f)
            {
                t += _dt;
                if (Head(target) is Vector2 h)
                {
                    float r = MathHelper.Lerp(110, 6, Math.Min(1, t / .8f)), an = t * 14;
                    Emit(h + new Vector2(MathF.Cos(an) * r, MathF.Sin(an) * r * .5f), Vector2.Zero, .3f, 8, 2, White, purple);
                    if (t > .8f)
                    {
                        Emit(h + new Vector2(MathF.Cos(an * 1.7f) * 26, MathF.Sin(an * 1.7f) * 9 - 18), Vector2.Zero, .2f, 6, 2, purple, purple * .4f);
                    }
                }
                yield return null;
            }
        }

        static IEnumerable PeerRing(Architect a)
        {
            for (int k = 0; k < 3; k++)
            {
                if (Head(a) is Vector2 h)
                {
                    Ring(h, 10, 20, new Color(150, 255, 230), 380, .6f, 7);
                }
                yield return .15f;
            }
        }

        // "You quietly transmorph into..." a cocoon wraps the caster and pops
        static IEnumerable Cocoon(Architect a)
        {
            float t = 0; var col = new Color(220, 200, 255);
            while (t < .9f)
            {
                t += _dt;
                if (Feet(a) is Vector2 f && Head(a) is Vector2 h)
                {
                    for (int i = 0; i < 6; i++) { float u = Rf(0, 1), an = Rf(0, 6.28f); Emit(Vector2.Lerp(f, h, u) + new Vector2(MathF.Cos(an) * 38 * (1 - t / .9f) + MathF.Cos(an) * 10, 0), Vector2.Zero, .15f, 9, 6, col, col); }
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c)
            {
                Burst(c, 50, White, col, 300, .5f, 10);
            }
        }

        static IEnumerable ShadowWrap(Architect a, bool into)
        {
            float t = 0; var dark = new Color(30, 25, 45);
            while (t < .7f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        var p = c + new Vector2(Rf(-70, 70), Rf(-120, 120));
                        if (into)
                        {
                            Emit(p, (c - p) * 2.5f, .4f, 10, 3, dark, new Color(10, 8, 16));
                        }
                        else
                        {
                            Emit(c, (p - c) * 2.5f, .4f, 3, 10, dark, new Color(10, 8, 16));
                        }
                    }
                }
                yield return null;
            }
        }

        static IEnumerable CrystalInto(Architect a)
        {
            if (Hand(a) is Vector2 h)
            {
                Burst(h, 30, White, new Color(150, 220, 255), 180, .3f, 9);
            }
            float t = 0;
            while (t < 1f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 6; i++) { float an = t * 8 + i * 1.05f, r = 120 * (1 - t); Emit(c + new Vector2(MathF.Cos(an) * r, MathF.Sin(an) * r * .6f), Vector2.Zero, .2f, 8, 3, White, new Color(150, 220, 255), 0, 0, true); }
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c2)
            {
                Burst(c2, 40, White, new Color(150, 220, 255), 260, .5f, 9);
            }
        }

        // constructs
        static readonly Color Bolt0 = new(255, 150, 255), Bolt1 = new(120, 20, 170);

        static IEnumerable BoltCharge(Architect a)
        {
            float t = 0;
            while (t < .22f)
            {
                t += _dt;
                if (Emitter(a) is Vector2 e)
                {
                    for (int i = 0; i < 3; i++) { float an = Rf(0, 6.28f), r = Rf(18, 40); Emit(e + Dir(an) * r, -Dir(an) * r * 5, .18f, 5, 2, White, Bolt0); }
                }
                yield return null;
            }
            if (Emitter(a) is Vector2 m)
            {
                Burst(m, 22, White, Bolt0, 260, .3f, 9);
                Ring(m, 4, 14, Bolt0, 240, .25f, 6);
            }
        }

        static IEnumerable Cloak(Architect a)
        {
            float t = 0; const float T = 1.3f; var v0 = new Color(200, 150, 255); var v1 = new Color(90, 40, 160);
            while (t < T)
            {
                t += _dt;
                var box = BodyBox(a);
                if (box.Width > 0)
                {
                    float y = box.Y + box.Height * Math.Clamp(t / (T * .7f), 0, 1);
                    for (float x = box.X; x <= box.Right; x += 10) Emit(new Vector2(x + Rf(-3, 3), y + Rf(-2, 2)), new Vector2(Rf(-20, 20), Rf(-30, 0)), .35f, 6, 2, v0, v1);
                    for (int i = 0; i < 3; i++) Emit(new Vector2(Rf(box.X, box.Right), Rf(box.Y, y)), new Vector2(0, Rf(-15, -40)), .5f, 4, 0, White * .8f, v1);
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c)
            {
                Ring(c, 30, 20, v0 * .7f, 120, .5f, 7);
            }
        }

        static IEnumerable Magnetic(Architect a)
        {
            float t = 0; const float T = 1.5f; var b0 = new Color(140, 180, 255); var silver = new Color(220, 225, 235);
            while (t < T)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    var box = BodyBox(a); float rx = Math.Max(70, box.Width * .65f), ry = rx * .45f;
                    for (int k = 0; k < 2; k++)
                    {
                        float an = (k == 0 ? 1 : -1) * t * 7 + k * 3.14f;
                        for (int j = 0; j < 3; j++) { float aj = an + j * 2.09f; Emit(c + new Vector2(MathF.Cos(aj) * rx, MathF.Sin(aj) * ry), Vector2.Zero, .16f, 7, 3, k == 0 ? b0 : silver, b0 * .5f); }
                    }
                    if (R.NextDouble() < 8 * _dt)
                    {
                        float an = Rf(0, 6.28f); var end = c + new Vector2(MathF.Cos(an) * rx * 1.6f, MathF.Sin(an) * ry * 1.6f);
                        var mid = (c + end) / 2 + new Vector2(Rf(-25, 25), Rf(-25, 25));
                        Beam(c, mid, b0, 6, .1f); Beam(mid, end, b0, 5, .1f);
                    }
                }
                yield return null;
            }
        }

        static IEnumerable Shockwave(Architect a)
        {
            if (Chest(a) is not Vector2 c)
            {
                yield break;
            }
            var p0 = new Color(255, 140, 230); var p1 = new Color(150, 30, 140);
            Burst(c, 50, White, p0, 380, .45f, 12);
            for (int k = 0; k < 3; k++)
            {
                if (Feet(a) is Vector2 f)
                {
                    for (int i = 0; i < 48; i++)
                    {
                        float an = i * MathF.PI * 2 / 48;
                        Emit(f + new Vector2(MathF.Cos(an) * 12, MathF.Sin(an) * 4), new Vector2(MathF.Cos(an) * (900 - k * 200), MathF.Sin(an) * (220 - k * 50)), .55f, 13 - k * 3, 3, k == 0 ? White : p0, p1, 1.4f);
                    }
                }
                yield return .07f;
            }
            foreach (var p in RoomPeople(a).Where(p => p != a))
            {
                if (Feet(p) is Vector2 f2)
                {
                    Burst(f2, 14, new Color(170, 150, 130), new Color(70, 60, 50), 200, .5f, 8, 420, MathF.PI * .8f, -MathF.PI / 2);
                }
            }
        }

        static IEnumerable SlowRay(Architect a)
        {
            var ice = new Color(170, 230, 255);
            float t = 0;
            while (t < .2f)
            {
                t += _dt;
                if (Emitter(a) is Vector2 e)
                {
                    for (int i = 0; i < 3; i++) { float an = Rf(0, 6.28f), r = Rf(15, 35); Emit(e + Dir(an) * r, -Dir(an) * r * 6, .15f, 5, 2, White, ice); }
                }
                yield return null;
            }
            var hit = new HashSet<Architect>();
            t = 0;
            while (t < .55f)
            {
                t += _dt;
                foreach (var p in RoomPeople(a).Where(p => p != a))
                    if (Emitter(a) is Vector2 e && Chest(p) is Vector2 c)
                    {
                        Beam(e, c, ice, 7, .05f);
                        if (hit.Add(p))
                        {
                            Burst(c, 24, White, ice, 220, .5f, 9);
                            for (int i = 0; i < 6; i++) Emit(c + new Vector2(Rf(-25, 25), Rf(-40, 40)), Vector2.Zero, .9f, 10, 10, ice, ice * .3f, 0, 0, true);
                        }
                    }
                yield return null;
            }
        }

        static IEnumerable PulseCharge(Architect a)
        {
            var c0 = new Color(255, 140, 225); int level = Math.Clamp(a.PulseCharge, 1, 3);
            float t = 0;
            while (t < .9f)
            {
                t += _dt;
                if (Emitter(a) is Vector2 e)
                {
                    for (int i = 0; i < 2 + level; i++) { float an = Rf(0, 6.28f), r = Rf(30, 60 + 15 * level); Emit(e + Dir(an) * r, -Dir(an) * r * 3, .3f, 6, 2, White, c0); }
                    Emit(e, Vector2.Zero, .06f, 8 + 6 * level, 8 + 6 * level, Color.Lerp(c0, White, .4f), c0);   // the growing orb
                }
                yield return null;
            }
        }

        static IEnumerable PulseHit(Architect a)
        {
            var c0 = new Color(255, 110, 220);
            var target = a.TargetArchitect;
            if (Emitter(a) is Vector2 e && target != null && Chest(target) is Vector2 c)
            {
                var d = c - e; float len = Math.Max(1, d.Length()); var dir = d / len; var perp = new Vector2(-dir.Y, dir.X);
                for (int i = 0; i < 70; i++) { float f = Rf(0, 1); Emit(e + d * f + perp * Rf(-1, 1) * 30 * f, dir * Rf(200, 500), .3f, Rf(6, 12), 2, White, c0, 2f); }
                yield return .08f;
                Burst(c, 60, White, c0, 420, .5f, 13);
                Ring(c, 8, 30, c0, 480, .35f, 10);
            }
            else if (Chest(a) is Vector2 c2)
            {
                Burst(c2, 50, White, c0, 380, .5f, 12);
                Ring(c2, 6, 26, c0, 420, .35f, 10);
            }
        }

        static IEnumerable Charge(Architect a, Color c)
        {
            float t = 0;
            while (t < .9f)
            {
                t += _dt;
                if (Hand(a, true) is Vector2 h)
                {
                    for (int i = 0; i < 4; i++) { float an = Rf(0, 6.28f), r = Rf(30, 70); Emit(h + Dir(an) * r, -Dir(an) * r * 3, .3f, 6, 2, White, c); }
                }
                yield return null;
            }
        }

        // skills
        static IEnumerable Schwoosh(Architect a, Color c, int count, bool fast = false)
        {
            for (int k = 0; k < count; k++)
            {
                float t = 0, dur = fast ? .16f : .26f;
                bool right = Find(a)?.FacingRight ?? true;
                while (t < dur)
                {
                    t += _dt; float u = t / dur;
                    if (Chest(a) is Vector2 c0)
                    {
                        var center = c0 + new Vector2(right ? 18 : -18, -10);
                        for (int i = 0; i < 6; i++)
                        {
                            float an = MathHelper.Lerp(-2.4f, .9f, Math.Clamp(u + i * .02f, 0, 1));
                            if (!right)
                            {
                                an = MathF.PI - an;
                            }
                            var p = center + Dir(an) * 62;
                            Emit(p, Dir(an + (right ? 1.57f : -1.57f)) * 160, .22f, 11 - i, 1, White, c, 3f, 0, false, .03f);
                        }
                    }
                    yield return null;
                }
                yield return .06f;
            }
        }

        static IEnumerable Dash(Architect a)
        {
            float t = 0; bool right = Find(a)?.FacingRight ?? true;
            while (t < .4f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 5; i++) Emit(c + new Vector2(Rf(-20, 20), Rf(-80, 90)), new Vector2(right ? -480 : 480, 0), .3f, 9, 2, White, new Color(150, 150, 170), 2f, 0, false, .03f);
                }
                yield return null;
            }
        }

        static IEnumerable Narrow(Architect a, Color c)
        {
            for (int k = 0; k < 4; k++)
            {
                if (Head(a) is Vector2 h)
                {
                    Ring(h, 70 - k * 12, 18, c, -90, .45f, 6);
                }
                yield return .1f;
            }
        }

        // passives (where a magical moment makes sense)
        public static void Passive(string kind, Architect a, Entity other = null)
        {
            if (a == null)
            {
                return;
            }
            if (LorePassive(kind, a, other))
            {
                return; // path rework P7 (DiamondFxLore.cs)
            }
            switch (kind)
            {
                case "fallingstar": Run(FallingStar(other ?? a.TargetArchitect)); break;
                case "radiant":
                    if (Spot(other) is Vector2 r)
                    {
                        Burst(r, 22, White, new Color(255, 240, 160), 240, .4f, 9);
                        Ring(r, 6, 16, Gold, 260, .3f, 7);
                    }
                    break;
                case "lightning":
                    if (Chest(a) is Vector2 d && Chest(other) is Vector2 at)
                    {
                        Lightning(d, at, new Color(90, 230, 255), .18f);
                    }
                    break;
                case "siphon": Run(SiphonIn(a)); break;
                case "revitalize": Run(Revitalize(a)); break;
                case "abjuration":
                    if (Chest(a) is Vector2 c)
                    {
                        Ring(c, 50, 30, White, -60, .6f, 9);
                        Emit(c, Vector2.Zero, .4f, 30, 140, White * .8f, Gold * .0f, 0, 0, true);
                    }
                    break;
                // path rework P3 (PathCommon.cs): Time, Storms, Soul, avoidance
                case "avoidshift":
                    if (Chest(a) is Vector2 s1)
                    {
                        for (int i = 0; i < 10; i++) Emit(s1 + new Vector2(Rf(-26, 26), Rf(-70, 80)), new Vector2(Rf(-60, 60), 0), .35f, 6, 1, IllusionPink * .8f, IllusionPink * .1f, 2f);
                    }
                    break;
                case "avoidthin":
                    if (Chest(a) is Vector2 s2)
                    {
                        for (int i = 0; i < 10; i++) Emit(s2 + new Vector2(Rf(-22, 22), Rf(-70, 80)), Vector2.Zero, .45f, 7, 3, EtherViolet * .6f, EtherViolet * .05f, 0, 0, true);
                    }
                    break;
                case "timemark": Run(TimeMarkFx(a)); break;
                case "rewind": Run(RewindFx(a)); break;
                case "stall": Run(StallFx(other as Architect ?? a)); break;
                case "timestop": RunTop(TimeStopFx(a)); break;
                case "stormdischarge": Run(StormArcFx(a, other, big: true)); break;
                case "stormarc": Run(StormArcFx(a, other, big: false)); break;
                case "thunderstrike": Run(ThunderstrikeFx(other)); break;
                case "channel": Run(ChannelFx(a, other)); break;
                case "stormform": Run(StormformFx(a)); break;
                case "innerlight": Run(Rise(a, SoulCyan, .8f, 2)); break;
                case "soulharvest": Run(SoulHarvestFx(a, other)); break;
                case "essence": Run(EssenceFx(a, other)); break;
                case "soulburn": Run(SoulburnFx(a)); break;
                case "phylactery": Run(Thread(a, other, SoulCyan)); break;
                case "phylacteryrevive":
                    Run(Revive(a, a, false));
                    if (Spot(other) is Vector2 pv)
                    {
                        Burst(pv, 30, White, SoulCyan, 220, .5f, 9);
                    }
                    break;
                // path rework P2 (PathEthereality.cs): Ethereality
                case "phaseout": Run(PhaseFx(a, true)); break;
                case "phasein": Run(PhaseFx(a, false)); break;
                case "veil":
                    Run(FractalRift(a, other ?? a, true));
                    if (Spot(other) is Vector2 vl)
                    {
                        Ring(vl, 50, 28, EtherViolet, -120, .6f, 8);
                    }
                    break;
                case "unveil":
                    Run(FractalRift(a, other ?? a, false));
                    if (Spot(other) is Vector2 uv)
                    {
                        Ring(uv, 10, 28, EtherViolet, 160, .6f, 8);
                    }
                    break;
                case "crossing": RunTop(CrossingFx(a)); break;
                case "fractalrealm": RunTop(FractalRealmFx(a)); break;
                // path rework P5
                case "voidopen": Run(VoidCollapseFx(Spot(other) ?? Chest(a), 1f)); break;
                case "voidclose":
                    if ((Spot(other) ?? Chest(a)) is Vector2 vc)
                    {
                        Ring(vc, 46, 20, VoidRim, -150, .4f, 6);
                        Emit(vc, Vector2.Zero, .35f, 26, 0, VoidBlack, VoidRim * 0f, 0, 0, true);
                    }
                    break;
                case "voideat": Run(VoidGulpFx(a, other)); break;
                case "voidput":
                    if (Spot(other) is Vector2 vp && Chest(a) is Vector2 hp)
                    {
                        for (int i = 0; i < 10; i++) { var p = hp + new Vector2(Rf(-12, 12), Rf(-12, 12)); Emit(p, (vp - p) * 3f, .3f, 5, 1, VoidRim, VoidBlack, 0, 0, false, .03f); }
                    }
                    if (Spot(other) is Vector2 vp2)
                    {
                        Ring(vp2, 30, 12, VoidRim, -120, .3f, 5);
                    }
                    break;
                case "voidtake":
                    if (Spot(other) is Vector2 vt && Chest(a) is Vector2 ht)
                    {
                        Ring(vt, 8, 12, VoidRim, 140, .3f, 5);
                        for (int i = 0; i < 10; i++) Emit(vt, (ht - vt) * Rf(2.5f, 3.5f) + new Vector2(Rf(-30, 30), Rf(-30, 30)), .3f, 5, 1, VoidRim, VoidBlack, 0, 0, false, .03f);
                    }
                    break;
                case "voideject": Run(VoidEjectFx(a, other)); break;
                case "voiddevour": Run(VoidGulpFx(a, other, big: true)); break;
                case "voiddisgorge": Run(VoidEjectFx(a, other, big: true)); break;
                case "voidtravel": RunTop(VoidTravelFx(a)); break;
                // path rework P4
                case "mirror": Run(MirrorFx(a, other as Architect)); break;
                case "phantasm": Run(PhantasmFx(a, other as Architect)); break;
                case "illusionreveal": Run(IllusionRevealFx(a, other)); break;
                case "illusionshatter": Run(PrismShatterFx(a, 1f)); break;
                case "illusiondissolve": Run(IllusionFadeFx(a)); break;
                case "illusionswing": Run(IllusionSwingFx(a, other)); break;
                case "displace": Run(DisplaceFx(a, other as Architect)); break;
                case "projectout": Run(ProjectOutFx(a, other as Architect)); break;
                case "projectin": Run(ProjectInFx(a)); break;
                case "phylacterybreak":
                    if (Spot(other) is Vector2 pb)
                    {
                        Burst(pb, 50, White, SoulCyan, 320, .7f, 11);
                    }
                    if (Chest(a) is Vector2 pc)
                    {
                        Burst(pc, 40, SoulCyan, new Color(20, 40, 50), 200, .8f, 10);
                    }
                    break;
                // path rework P6 (PathForge.cs): Forge - ember orange sparks on iron grey
                case "temper": Run(TemperFx(a, other, mend: false)); break;
                case "tempermend": Run(TemperFx(a, other, mend: true)); break;
                case "forgebless": Run(ForgeBlessFx(a)); break;
                case "forgelevel": Run(ForgeFlareFx(a)); break;
            }
        }

        static readonly Color ForgeOrange = new(235, 130, 60), ForgeIron = new(70, 66, 72), ForgeHot = new(255, 226, 150);

        // Where a held weapon's blade sits: a little above the weapon hand
        static Vector2? Blade(Architect a) => Hand(a, true) is Vector2 h ? h + new Vector2(0, -40) : Chest(a);

        static IEnumerable TemperFx(Architect a, Entity forge, bool mend)
        {
            int blows = mend ? 5 : 3;
            for (int k = 0; k < blows; k++)
            {
                if (Blade(a) is not Vector2 b)
                {
                    yield break;
                }
                var at = b + new Vector2(Rf(-6, 6), -k * (mend ? 10 : 14));
                Burst(at, mend ? 34 : 18, ForgeHot, ForgeOrange, mend ? 360 : 260, .55f, mend ? 9 : 7, 520, MathF.PI * 1.2f, -MathF.PI / 2);
                Emit(at, Vector2.Zero, .18f, 6, mend ? 30 : 20, White, ForgeOrange * 0f, 0, 0, true);
                yield return .14f;
            }
            if (Blade(a) is Vector2 b2)
            {
                // the blade cools: a glow along its length fading from white to ember
                for (int i = 0; i < (mend ? 16 : 8); i++) Emit(b2 + new Vector2(Rf(-3, 3), Rf(-50, 30)), new Vector2(0, -12), mend ? 1.1f : .7f, Rf(5, 8), 1, mend ? ForgeHot : ForgeOrange, ForgeIron);
            }
            if (mend && Spot(forge) is Vector2 f)
            {
                Ring(f, 10, 24, ForgeOrange, 260, .5f, 8);
                Burst(f, 40, ForgeHot, ForgeOrange, 300, .8f, 10, 300, MathF.PI, -MathF.PI / 2);
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 14; i++) { var p = f + new Vector2(Rf(-20, 20), Rf(-20, 20)); Emit(p, (c - p) * 2.4f, .4f, 6, 2, ForgeHot, ForgeOrange, 0, 0, false, .03f); }
                }
            }
        }

        static IEnumerable ForgeBlessFx(Architect a)
        {
            if (Chest(a) is not Vector2 c)
            {
                yield break;
            }
            Ring(c, 50, 24, ForgeOrange, -80, .6f, 8);
            yield return .15f;
            Burst(c, 30, ForgeHot, ForgeOrange, 220, .6f, 9, -60);
            Run(Rise(a, ForgeOrange, .9f, 4));
        }

        static IEnumerable ForgeFlareFx(Architect a)
        {
            if (Blade(a) is not Vector2 b)
            {
                yield break;
            }
            Emit(b, Vector2.Zero, .3f, 10, 60, White, ForgeHot * 0f, 0, 0, true);
            Burst(b, 60, ForgeHot, ForgeOrange, 480, .8f, 11, 600, MathF.PI * 1.4f, -MathF.PI / 2);
            yield return .12f;
            Ring(b, 14, 28, ForgeHot, 320, .5f, 8);
            yield return .12f;
            Ring(b, 8, 20, ForgeOrange, 220, .6f, 7);
            for (int i = 0; i < 20; i++) Emit(b + new Vector2(Rf(-8, 8), Rf(-40, 10)), new Vector2(Rf(-20, 20), Rf(-90, -40)), Rf(.8f, 1.3f), Rf(4, 7), 0, ForgeHot, ForgeOrange);
        }

        public static void ReforgeUi(string kind, Vector2 from, Vector2 to)
        {
            RunTop(ReforgeUiFx(kind, from, to));
        }

        static IEnumerable ReforgeUiFx(string kind, Vector2 from, Vector2 to)
        {
            switch (kind)
            {
                case "move":
                case "copy":
                    bool copy = kind == "copy";
                    if (copy)
                    {
                        Ring(from, 8, 16, ForgeHot, 140, .35f, 6);
                    }
                    for (int i = 0; i < (copy ? 28 : 20); i++) { var p = from + new Vector2(Rf(-30, 30), Rf(-16, 16)); Emit(p, (to - p) * Rf(2.2f, 3.2f), .38f, Rf(5, 9), 2, copy ? ForgeHot : ForgeOrange, ForgeOrange, 0, 0, false, .03f); }
                    yield return .3f;
                    Burst(to, copy ? 40 : 26, ForgeHot, ForgeOrange, copy ? 320 : 240, .5f, 9, 380, MathF.PI * 1.3f, -MathF.PI / 2);
                    Ring(to, 10, copy ? 22 : 16, copy ? White : ForgeHot, 200, .35f, 7);
                    break;
                case "delete":
                    Emit(from, Vector2.Zero, .2f, 8, 40, ForgeHot, ForgeOrange * 0f, 0, 0, true);
                    for (int i = 0; i < 30; i++) Emit(from + new Vector2(Rf(-60, 60), Rf(-26, 26)), new Vector2(Rf(-80, 80), Rf(-120, 20)), Rf(.6f, 1.1f), Rf(4, 8), 0, ForgeOrange, ForgeIron, .6f, 420);
                    break;
                case "refuse":
                    Burst(to, 14, new Color(255, 120, 100), new Color(120, 30, 30), 160, .35f, 7);
                    break;
            }
        }

        static readonly Color TimeTeal = new(120, 210, 200), StormBlue = new(170, 210, 255), SoulCyan = new(110, 230, 240),
            IllusionPink = new(220, 130, 230), EtherViolet = new(160, 120, 210),
            VoidBlack = new(8, 3, 14), VoidRim = new(150, 90, 220);

        // Void: the opposite of Light's sparks
        static IEnumerable VoidCollapseFx(Vector2? at, float scale)
        {
            if (at is not Vector2 c)
            {
                yield break;
            }
            for (int k = 0; k < 3; k++)
            {
                for (int i = 0; i < (int)(18 * scale); i++)
                {
                    float an = Rf(0, 6.28f), r = Rf(60, 120) * scale;
                    var p = c + Dir(an) * r;
                    Emit(p, (c - p) * 2.6f, .38f, Rf(4, 8), 1, VoidRim, VoidBlack, 0, 0, false, .02f);
                }
                Ring(c, 80 * scale - k * 18, 20, VoidRim, -160 * scale, .4f, 6);
                yield return .07f;
            }
            Emit(c, Vector2.Zero, .6f, 6, 34 * scale, VoidBlack, VoidBlack * .6f, 0, 0, true);
            Ring(c, 30 * scale, 16, VoidRim, 0, .5f, 5);
        }

        static IEnumerable VoidGulpFx(Architect owner, Entity eaten, bool big = false)
        {
            var c = Chest(owner) ?? Spot(eaten);
            if (c is not Vector2 at)
            {
                yield break;
            }
            if (Chest(eaten) is Vector2 from && from != at)
            {
                for (int i = 0; i < (big ? 30 : 12); i++) { var p = from + new Vector2(Rf(-24, 24), Rf(-60, 60)); Emit(p, (at - p) * 3.2f, .32f, Rf(4, 8), 1, VoidRim, VoidBlack, 0, 0, false, .03f); }
            }
            for (int k = 0; k < (big ? 4 : 2); k++) { Ring(at, (big ? 90 : 50) - k * 16, 18, VoidRim, -200, .3f, 6); yield return .06f; }
            Emit(at, Vector2.Zero, .35f, big ? 50 : 26, 0, VoidBlack, VoidRim * 0f, 0, 0, true);
        }

        static IEnumerable VoidEjectFx(Architect owner, Entity target, bool big = false)
        {
            if (Chest(owner) is not Vector2 c)
            {
                yield break;
            }
            Emit(c, Vector2.Zero, .25f, big ? 46 : 26, 4, VoidBlack, VoidBlack * .3f, 0, 0, true);
            yield return .12f;
            Burst(c, big ? 50 : 26, VoidRim, VoidBlack, big ? 360 : 260, .45f, big ? 9 : 7);
            Ring(c, 12, 22, VoidRim, big ? 320 : 220, .45f, 7);
            if (Chest(target) is Vector2 t && t != c)
            {
                for (int i = 0; i < 14; i++) { var d = Vector2.Normalize(t - c); Emit(c + d * Rf(0, 30), d * Rf(500, 800), .3f, Rf(5, 8), 1, VoidRim, VoidBlack, 0, 0, false, .04f); }
            }
        }

        static IEnumerable VoidTravelFx(Architect a)
        {
            var c0 = Chest(a) ?? new Vector2(1280, 720);
            float t = 0;
            while (t < 1.8f)
            {
                t += _dt;
                for (int i = 0; i < 14; i++)
                {
                    var p = new Vector2(Rf(0, 2560), Rf(0, 1440));
                    Emit(p, (c0 - p) * 1.4f, Rf(.5f, .9f), Rf(5, 12), 1, VoidRim, VoidBlack, 0, 0, R.NextDouble() < .2, .02f);
                }
                yield return null;
            }
            Emit(c0, Vector2.Zero, .9f, 10, 260, VoidBlack, VoidBlack * .9f, 0, 0, true);
            Ring(c0, 40, 60, VoidRim, 900, .8f, 12);
        }

        // "phase": a violet tear you fall into
        static IEnumerable PhaseFx(Architect a, bool leaving)
        {
            if (Chest(a) is not Vector2 c)
            {
                yield break;
            }
            if (leaving)
            {
                for (int k = 0; k < 3; k++) { Ring(c, 70 - k * 18, 22, EtherViolet, -140, .45f, 8); yield return .06f; }
                for (int i = 0; i < 26; i++) { var p = c + new Vector2(Rf(-40, 40), Rf(-110, 110)); Emit(p, (c - p) * 3, .4f, 8, 1, White, EtherViolet); }
                Emit(c, Vector2.Zero, .5f, 10, 90, new Color(20, 0, 40) * .8f, EtherViolet * 0f, 0, 0, true);
            }
            else
            {
                Emit(c, Vector2.Zero, .5f, 90, 10, EtherViolet * .6f, White * 0f, 0, 0, true);
                for (int k = 0; k < 3; k++) { Ring(c, 10 + k * 22, 22, EtherViolet, 160, .5f, 8); yield return .08f; }
                Burst(c, 22, White, EtherViolet, 200, .45f, 8);
            }
        }

        // "crossing"
        static IEnumerable CrossingFx(Architect a)
        {
            var c0 = Chest(a) ?? new Vector2(1280, 900);
            for (int k = 0; k < 5; k++) { Ring(c0, 40 + k * 40, 56, EtherViolet, 1000, 1f, 13); yield return .07f; }
            float t = 0;
            while (t < 2.4f)
            {
                t += _dt;
                float y = 200 + 1000 * (t / 2.4f);
                for (int i = 0; i < 10; i++) Emit(new Vector2(Rf(0, 2560), y + Rf(-40, 40)), new Vector2(Rf(-30, 30), Rf(-60, 60)), Rf(.6f, 1.2f), Rf(6, 14), 2, White, EtherViolet, 0, 0, R.NextDouble() < .3);
                if (R.NextDouble() < 8 * _dt)
                {
                    Emit(new Vector2(Rf(300, 2260), Rf(300, 1300)), Vector2.Zero, .7f, 20, 220, EtherViolet * .5f, new Color(20, 0, 40) * 0f, 0, 0, true);
                }
                yield return null;
            }
            Burst(c0, 80, White, EtherViolet, 520, .9f, 14);
        }

        // the fractal realm overlay
        static IEnumerable FractalRealmFx(Architect a)
        {
            while (a != null && a.IsAlive && Fractal.IsFractal(a))
            {
                if (R.NextDouble() < 30 * _dt)
                {
                    Emit(new Vector2(Rf(0, 2560), Rf(0, 1440)), new Vector2(Rf(-20, 20), Rf(-30, 10)), Rf(1.5f, 3f), Rf(4, 12), 1, EtherViolet * .7f, new Color(90, 40, 160) * 0f, 0, 0, R.NextDouble() < .4);
                }
                yield return null;
            }
        }

        // "mark": an afterimage left where you stood, faint until the mark lapses (12 s) or is used
        static IEnumerable TimeMarkFx(Architect a)
        {
            if (Chest(a) is not Vector2 at)
            {
                yield break;
            }
            Ring(at, 30, 16, TimeTeal, -50, .6f, 7);
            double made = a.TimeMarkCycle; float t = 0;
            while (t < 12f && a.TimeMarkCycle == made && made >= 0)
            {
                t += _dt;
                if (R.NextDouble() < 10 * _dt)
                {
                    Emit(at + new Vector2(Rf(-24, 24), Rf(-80, 90)), new Vector2(0, -6), .8f, 6, 2, TimeTeal * .35f, TimeTeal * .05f, 0, 0, true);
                }
                yield return null;
            }
        }

        // "rewind": a ghost trail pulled back into you
        static IEnumerable RewindFx(Architect a)
        {
            float t = 0;
            while (t < .7f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 6; i++) { float an = Rf(0, 6.28f), r = Rf(80, 220) * (1 - t / .7f); Emit(c + Dir(an) * r, -Dir(an) * 320, .25f, 7, 2, White, TimeTeal, 0, 0, false, .02f); }
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c2)
            {
                Ring(c2, 10, 24, TimeTeal, 220, .5f, 8);
                Burst(c2, 20, White, TimeTeal, 160, .4f, 7);
            }
        }

        // "stall ~": a clock ring that ticks round over the target's head
        static IEnumerable StallFx(Architect target)
        {
            for (int k = 0; k < 12; k++)
            {
                if (Head(target) is Vector2 h)
                {
                    var c = h - new Vector2(0, 40);
                    Ring(c, 26, 12, TimeTeal * .7f, 0, .25f, 4);
                    float an = -MathF.PI / 2 + k * MathF.PI * 2 / 12;
                    for (int i = 0; i < 5; i++) Emit(c + Dir(an) * (i * 5), Vector2.Zero, .2f, 5, 3, White, TimeTeal);
                }
                yield return .08f;
            }
        }

        // "stop": a great grey-blue pulse over everything
        static IEnumerable TimeStopFx(Architect a)
        {
            var c0 = Chest(a) ?? new Vector2(1280, 900);
            for (int k = 0; k < 4; k++) { Ring(c0, 30 + k * 30, 48, new Color(200, 220, 235), 900, .9f, 12); yield return .06f; }
            for (int i = 0; i < 160; i++) Emit(new Vector2(Rf(300, 2260), Rf(SkyY, 1300)), Vector2.Zero, Rf(2.6f, 3.2f), Rf(4, 9), 2, new Color(210, 225, 240) * .7f, TimeTeal * .2f, 0, 0, R.NextDouble() < .3);
            for (int tick = 0; tick < 6; tick++)
            {
                if (Head(a) is Vector2 h)
                {
                    Ring(h - new Vector2(0, 60), 40, 12, White, 0, .3f, 6);
                    Emit(h - new Vector2(0, 60), Vector2.Zero, .25f, 26, 40, TimeTeal * .6f, TimeTeal * 0f, 0, 0, true);
                }
                yield return .5f;
            }
        }

        // a storm discharge (big: the stormcaller's own overflow) or a stormform arc
        static IEnumerable StormArcFx(Architect a, Entity target, bool big)
        {
            if (Chest(a) is not Vector2 from)
            {
                yield break;
            }
            var to = Spot(target) ?? (Feet(a) is Vector2 f ? f + new Vector2(Rf(-120, 120), 0) : from);
            for (int k = 0; k < (big ? 3 : 2); k++) { Lightning(from, to, StormBlue, big ? .22f : .14f); yield return .05f; }
            Burst(to, big ? 30 : 14, White, StormBlue, big ? 300 : 180, .4f, big ? 10 : 7);
            if (big)
            {
                Emit(from, Vector2.Zero, .2f, 40, 160, White * .7f, StormBlue * 0f, 0, 0, true);
                Burst(from, 24, White, StormBlue, 240, .35f, 8);
            }
        }

        // "thunderstrike ~": a bolt from the sky
        static IEnumerable ThunderstrikeFx(Entity target)
        {
            if (Spot(target) is not Vector2 hit)
            {
                yield break;
            }
            var sky = new Vector2(hit.X + Rf(-80, 80), SkyY);
            for (int k = 0; k < 3; k++) { Lightning(sky, hit, StormBlue, .25f); yield return .06f; }
            Burst(hit, 40, White, StormBlue, 340, .5f, 11);
            Ring(hit, 12, 24, White, 300, .35f, 7);
        }

        // "channel ~": an arc from you into them
        static IEnumerable ChannelFx(Architect a, Entity target)
        {
            float t = 0;
            while (t < .8f)
            {
                t += _dt;
                if (Hand(a) is Vector2 h && Spot(target) is Vector2 s && R.NextDouble() < 20 * _dt)
                {
                    Lightning(h, s, StormBlue, .1f);
                }
                yield return null;
            }
            if (Spot(target) is Vector2 s2)
            {
                Burst(s2, 26, White, target is Architect ? new Color(160, 255, 200) : Fire, 220, .5f, 9, -60);
            }
        }

        // "stormform": the whole body wreathed in lightning while it lasts (the biggest of the path)
        static IEnumerable StormformFx(Architect a)
        {
            if (Chest(a) is Vector2 c0)
            {
                Burst(c0, 60, White, StormBlue, 420, .6f, 12);
                Emit(c0, Vector2.Zero, .3f, 60, 260, White * .8f, StormBlue * 0f, 0, 0, true);
            }
            while (a.StormformCycles > 0 && a.IsAlive)
            {
                if (TryBox(a, out var box))
                {
                    for (int i = 0; i < 4; i++) Emit(new Vector2(box.X + 30 + Rf(-34, 34), box.Y + Rf(0, 200)), new Vector2(Rf(-40, 40), Rf(-80, 20)), .3f, Rf(5, 9), 1, White, StormBlue, 1f);
                    if (R.NextDouble() < 6 * _dt)
                    {
                        var p = new Vector2(box.X + 30, box.Y + Rf(20, 180));
                        Lightning(p, p + Dir(Rf(0, 6.28f)) * Rf(40, 90), StormBlue, .1f);
                    }
                }
                yield return null;
            }
        }

        // a soul harvested from the fallen: a wisp travels from the body to the harvester
        static IEnumerable SoulHarvestFx(Architect a, Entity dead)
        {
            var from = Chest(dead);
            if (from == null)
            {
                if (Chest(a) is Vector2 c)
                {
                    Ring(c, 30, 10, SoulCyan, -40, .5f, 6);
                }
                yield break;
            }
            foreach (var x in Travel(() => from, () => Chest(a), 700, (p, v, t) => Emit(p, -v * .05f, .35f, 8, 2, White, SoulCyan))) yield return x;
            if (Chest(a) is Vector2 c2)
            {
                Ring(c2, 20, 12, SoulCyan, 80, .4f, 6);
            }
        }

        // "essence"
        static IEnumerable EssenceFx(Architect a, Entity dead)
        {
            var from = Chest(dead) ?? Head(dead);
            Architect d = dead as Architect;
            Color core = Color.PaleGoldenrod, edge = new Color(230, 150, 60);
            if (d?.Race != null && Game1.GameWorld != null)
            {
                if (d.Race == Game1.GameWorld.GetRace("nightfell"))
                {
                    core = new Color(120, 70, 170);
                    edge = new Color(25, 10, 45);
                }
                else if (d.Race == Game1.GameWorld.GetRace("luminarch"))
                {
                    core = White;
                    edge = new Color(255, 245, 190);
                }
            }
            if (from == null)
            {
                if (Chest(a) is Vector2 c0)
                {
                    Ring(c0, 30, 14, core, -40, .5f, 7);
                }
                yield break;
            }
            Vector2 start = from.Value;
            for (int i = 0; i < 26; i++) Emit(start + new Vector2(Rf(-18, 18), Rf(-20, 20)), new Vector2(Rf(-70, 70), Rf(-340, -160)), Rf(.35f, .6f), Rf(5, 9), 2, core, edge);
            float t = 0;
            while (t < .3f) { t += _dt; yield return null; }
            Vector2 lift = start + new Vector2(0, -90);
            for (int k = 0; k < 3; k++)
            {
                foreach (var x in Travel(() => lift, () => Chest(a), 900, (p, v, tt) => { Emit(p, -v * .05f, .3f, 8, 2, core, edge); Emit(p + new Vector2(Rf(-8, 8), Rf(-8, 8)), Vector2.Zero, .25f, 4, 2, White * .8f, edge); })) yield return x;
            }
            if (Chest(a) is Vector2 c2)
            {
                Ring(c2, 24, 16, core, 120, .45f, 7);
                Burst(c2, 18, White, core, 180, .35f, 7);
            }
        }

        // "soulburn": the orbiting wisps flare inward
        static IEnumerable SoulburnFx(Architect a)
        {
            float t = 0;
            while (t < .6f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 5; i++) { float an = Rf(0, 6.28f), r = Rf(50, 110) * (1 - t / .6f); Emit(c + Dir(an) * r, -Dir(an) * 260, .3f, 8, 2, White, SoulCyan); }
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c2)
            {
                Burst(c2, 30, White, SoulCyan, 260, .5f, 10, -40);
            }
        }

        // "A star falls from the heavens!"
        static IEnumerable FallingStar(Entity target)
        {
            if (Spot(target) is not Vector2 end0)
            {
                yield break;
            }
            var start = new Vector2(end0.X + Rf(-260, 260), SkyY);
            foreach (var x in Travel(() => start, () => Spot(target), 1500, (p, v, t) =>
            {
                Emit(p, Vector2.Zero, .04f, 16, 16, White, Gold);
                for (int i = 0; i < 3; i++) Emit(p, -v * .1f + new Vector2(Rf(-30, 30), Rf(-30, 30)), .4f, 8, 0, Gold, Ember, 2f);
            })) yield return x;
            if (Spot(target) is Vector2 hit)
            {
                Burst(hit, 30, White, Gold, 300, .5f, 10);
            }
        }

        static IEnumerable SiphonIn(Architect a)
        {
            float t = 0;
            while (t < .6f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 3; i++) { float an = Rf(0, 6.28f), r = Rf(50, 90); Emit(c + Dir(an) * r, -Dir(an) * r * 2.5f, .38f, 6, 2, new Color(160, 255, 160), new Color(40, 140, 60)); }
                }
                yield return null;
            }
        }

        // "X revitalizes in a dark cloud!"
        static IEnumerable Revitalize(Architect a)
        {
            float t = 0;
            while (t < 1f)
            {
                t += _dt;
                if (Chest(a) is Vector2 c)
                {
                    for (int i = 0; i < 8; i++) { float an = Rf(0, 6.28f), r = Rf(60, 150) * (1 - t); Emit(c + Dir(an) * r, -Dir(an) * 180, .4f, 11, 3, new Color(60, 20, 30), new Color(15, 5, 10)); }
                }
                yield return null;
            }
            if (Chest(a) is Vector2 c2)
            {
                Burst(c2, 40, new Color(120, 110, 120), new Color(30, 25, 30), 260, .6f, 11);
            }
        }

        // imbuements (very light) and level ups
        public static void Imbuement(Architect a)
        {
            if (Chest(a) is not Vector2 c)
            {
                return;
            }
            var p = c + new Vector2(Rf(-18, 18), Rf(-40, 30));
            Emit(p, new Vector2(0, -30), .5f, 10, 2, White, new Color(190, 170, 255), 0, 0, true);
            Emit(p, Vector2.Zero, .35f, 5, 1, White, new Color(190, 170, 255));
        }

        public static void LevelUp(Architect a) => Run(LevelUpBody(a));

        static IEnumerable LevelUpBody(Architect a)
        {
            for (int k = 0; k < 6; k++)
            {
                if (Feet(a) is Vector2 f)
                {
                    Ring(f - new Vector2(0, k * 34), 44, 28, k % 2 == 0 ? Gold : White, 0, .9f, 12);
                }
                yield return .07f;
            }
            Run(Rise(a, Gold, 1.4f, 10));
            if (Head(a) is Vector2 h)
            {
                Burst(h - new Vector2(0, 20), 40, White, Gold, 260, .6f, 10, -80);
            }
        }

        // ambient objects
        static void Ambient(IEnumerable<Object> sceneObjects)
        {
            if (sceneObjects == null)
            {
                return;
            }
            foreach (var o in sceneObjects)
            {
                // Path of Soul phylactery: it pulses faintly with its owner's heartbeat
                if (o != null && o.PhylacteryOf != 0 && Spot(o) is Vector2 pc)
                {
                    float beat = MathF.Max(0, MathF.Sin(_time * 7.5f)) * MathF.Max(0, MathF.Sin(_time * 3.75f));
                    if (beat > .6f && R.NextDouble() < 12 * _dt)
                    {
                        Emit(pc, Vector2.Zero, .3f, 10, 22, SoulCyan * .5f, SoulCyan * 0f, 0, 0, true);
                    }
                }
                // Path of Void
                if (o != null && o.Type == "void" && Spot(o) is Vector2 vc)
                {
                    float vpulse = .5f + .5f * MathF.Sin(_time * 2 + o.ID);
                    Emit(vc, Vector2.Zero, .05f, 12 + 4 * vpulse, 12 + 4 * vpulse, VoidBlack, VoidBlack, 0, 0, true);
                    if (R.NextDouble() < 9 * _dt)
                    {
                        float an = Rf(0, 6.28f);
                        var p = vc + Dir(an) * Rf(26, 46);
                        Emit(p, (vc - p) * 2.2f, .45f, 4, 0, VoidRim, VoidBlack);
                    }
                    continue;
                }
                // Path of Forge
                if (o != null && o.ItemLevel > 0 && o.AirborneTarget == null && Spot(o) is Vector2 bc)
                {
                    float lv = MathF.Min(1, o.ItemLevel / 8f), bp = .5f + .5f * MathF.Sin(_time * 2.2f + o.ID);
                    if (R.NextDouble() < (6 + 6 * lv) * _dt)
                    {
                        Emit(bc + new Vector2(Rf(-10, 10), Rf(-10, 10)), Vector2.Zero, .5f, 8 + 6 * bp, 2, ForgeOrange * (.25f + .2f * lv), ForgeOrange * 0f, 0, 0, true);
                    }
                    if (R.NextDouble() < (1 + 2 * lv) * _dt)
                    {
                        Emit(bc + new Vector2(Rf(-12, 12), 0), new Vector2(Rf(-8, 8), -40), .9f, 4, 0, ForgeHot, ForgeOrange);
                    }
                }
                if (o == null || o.Type != "spark" || o.AirborneTarget != null)
                {
                    continue;
                }
                if (Spot(o) is not Vector2 c)
                {
                    continue;
                }
                float pulse = .5f + .5f * MathF.Sin(_time * 3 + o.ID);
                Emit(c, Vector2.Zero, .05f, 8 + 6 * pulse, 8 + 6 * pulse, White * (.5f + .5f * pulse), Gold * .6f, 0, 0, true);
                if (R.NextDouble() < 4 * _dt)
                {
                    float an = Rf(0, 6.28f);
                    Emit(c + Dir(an) * Rf(6, 18), new Vector2(0, -24), .7f, 5, 0, White, Gold);
                }
            }
        }

        // statuses (small, constant, per character)
        static void StatusAura(Architect a, Rectangle box)
        {
            if (!a.IsAlive || _frozenScene)
            {
                return;
            }
            var head = new Vector2(box.X + 30, box.Y + 30); var feet = new Vector2(box.X + 30, box.Y + 196);
            Vector2 Body() => new Vector2(box.X + 30 + Rf(-22, 22), box.Y + Rf(40, 190));
            bool Chance(float perSecond) => R.NextDouble() < perSecond * _dt;
            try
            {
                if (a.FireSeconds > 0 && Chance(30))
                {
                    Emit(Body(), new Vector2(Rf(-10, 10), Rf(-130, -60)), Rf(.4f, .8f), Rf(5, 9), 0, new Color(255, 200, 80), Ember, .5f); // rising flames
                }
                if (a.WetCycles > 0 && Chance(10))
                {
                    Emit(Body(), new Vector2(0, 30), Rf(.6f, 1f), Rf(4, 6), 2, new Color(140, 200, 255), new Color(40, 90, 200), 0, 420); // dripping water
                }
                if (a.DestabilizedCycles > 0 && Chance(5))
                {
                    float an = Rf(0, 6.28f);
                    Emit(head + new Vector2(MathF.Cos(an) * 24, -12 + MathF.Sin(an) * 6), new Vector2(-MathF.Sin(an), MathF.Cos(an) * .3f) * 60, .6f, 4, 2, new Color(230, 230, 160), new Color(150, 150, 90));
                }
                if (a.RadiantCycles > 0 && Chance(8))
                {
                    Emit(Body(), new Vector2(0, -20), .6f, 4, 0, White, Gold, 0, 0, true);
                }
                if (a.CloakCycles > 0 && Chance(6))
                {
                    Emit(Body(), Vector2.Zero, .4f, 5, 5, new Color(180, 120, 255) * .6f, new Color(180, 120, 255) * .1f);
                }
                if (a.FractalCycles > 0 && Chance(6))
                {
                    Emit(Body(), Vector2.Zero, .5f, 6, 0, new Color(190, 140, 255), new Color(90, 40, 160), 0, 0, true);
                }
                if (a.PlantCycles > 0 && Chance(4))
                {
                    Emit(feet + new Vector2(Rf(-24, 24), Rf(-40, 0)), new Vector2(0, -8), 1f, 5, 3, new Color(80, 200, 80), new Color(30, 110, 30));
                }
                if (a.HoldCycles > 0 && Chance(5))
                {
                    Emit(Body(), Vector2.Zero, .7f, 4, 4, new Color(200, 210, 255), new Color(200, 210, 255) * .3f, 0, 0, true);
                }
                if (a.UnconsciousCycles > 0 && Chance(1.5f))
                {
                    Emit(head + new Vector2(10, -16), new Vector2(18, -30), 1.4f, 3, 8, White * .8f, White * .1f, 0, 0, true); // drifting "z" rings
                }
                // undead (raised by Death magic, shades): a faint dark wisp curling up off them
                if ((a.IsUndead || (a.Race?.Name?.Contains("shade") ?? false)) && Chance(11))
                {
                    Emit(Body(), new Vector2(Rf(-12, 12), Rf(-70, -35)), Rf(.9f, 1.5f), Rf(6, 10), 1, new Color(135, 120, 160), new Color(25, 18, 35), .4f);
                }
                if (a.BlindCycles > 0 && Chance(3))
                {
                    Emit(head + new Vector2(Rf(-10, 10), Rf(-4, 4)), Vector2.Zero, .5f, 3, 1, new Color(60, 60, 70), new Color(20, 20, 24));
                }
                // Path of Storms
                if (a.PathOfStormsLevel >= 1 && a.StormCharge > 0)
                {
                    float fill = (float)(a.StormCharge / PathStorms.MaxCharge(a));
                    if (Chance(1 + 14 * fill))
                    {
                        var p = Body();
                        Emit(p, new Vector2(Rf(-50, 50), Rf(-50, 50)), .18f, Rf(3, 5 + 4 * fill), 1, White, StormBlue, 2f, 0, false, .02f);
                    }
                    if (fill > .7f && Chance(2 * fill))
                    {
                        var p = Body();
                        Lightning(p, p + Dir(Rf(0, 6.28f)) * Rf(20, 50), StormBlue, .08f);
                    }
                    // LVL 6 Overcharge: past the old 100 cap the crackle runs denser and whiter
                    if (a.StormCharge > 100)
                    {
                        float over = (float)Math.Min(1m, (a.StormCharge - 100) / 50m);
                        if (Chance(10 + 30 * over))
                        {
                            var p = Body();
                            Emit(p, new Vector2(Rf(-70, 70), Rf(-70, 70)), .2f, Rf(4, 7 + 3 * over), 1, White, new Color(225, 240, 255), 2f, 0, false, .025f);
                        }
                        if (Chance(3 + 6 * over))
                        {
                            var p = Body();
                            Lightning(p, p + Dir(Rf(0, 6.28f)) * Rf(30, 70), new Color(235, 245, 255), .09f);
                        }
                    }
                }
                // Path of Time LVL 2 Quickened: a faint teal shimmer trails them while they move
                if (a.PathOfTimeLevel >= 2 && Find(a)?.Moving == true && Chance(40))
                {
                    Emit(Body(), Vector2.Zero, .45f, Rf(5, 8), 1, TimeTeal * .45f, TimeTeal * .02f, 0, 0, R.NextDouble() < .3);
                }
                // Path of Soul LVL 8: a phylactery held in the hand pulses with its owner's heartbeat too
                if (a.PhylacteryId != 0 && PathSoul.Phylactery(a) is Object phy && (a.MainHeldObject == phy || a.OffHeldObject == phy))
                {
                    float beat = MathF.Max(0, MathF.Sin(_time * 7.5f)) * MathF.Max(0, MathF.Sin(_time * 3.75f));
                    if (beat > .6f && Chance(12) && Hand(a, a.MainHeldObject == phy) is Vector2 hp)
                    {
                        Emit(hp, Vector2.Zero, .3f, 8, 20, SoulCyan * .5f, SoulCyan * 0f, 0, 0, true);
                    }
                }
                // Path of Forge
                foreach (var held in new[] { a.MainHeldObject, a.OffHeldObject })
                {
                    if (held == null || held.IsBodyPart)
                    {
                        continue;
                    }
                    bool front = held == a.MainHeldObject;
                    if (held.ItemLevel > 0 && Chance(4 + MathF.Min(8, held.ItemLevel)) && Hand(a, front) is Vector2 bh)
                    {
                        Emit(bh + new Vector2(Rf(-5, 5), Rf(-55, 0)), Vector2.Zero, .5f, Rf(6, 10), 2, ForgeOrange * .35f, ForgeOrange * 0f, 0, 0, true);
                    }
                    if (PathForge.Tempered(held) && Chance(7) && Hand(a, front) is Vector2 th)
                    {
                        Emit(th + new Vector2(Rf(-4, 4), Rf(-55, -5)), new Vector2(Rf(-30, 30), Rf(-70, -20)), Rf(.4f, .7f), Rf(3, 5), 0, ForgeHot, Ember, .4f, 260);
                    }
                }
                // Path of Illusions: an illusion has a faint chromatic shimmer only its maker's party sees
                if (a.IsIllusion && !a.IsSoulBody && PathIllusions.Owner(a) is Architect maker && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(maker) && Chance(7))
                {
                    Emit(Body(), new Vector2(0, -10), .7f, Rf(3, 6), 0, Prism(_time * .4f + Rf(0, 1)) * .55f, IllusionPink * .05f, 0, 0, true);
                }
                // Soul "project": the soul out of its body trails cyan wisps
                if (a.IsProjecting && Chance(14))
                {
                    Emit(Body(), new Vector2(Rf(-8, 8), Rf(-50, -20)), Rf(.5f, .9f), Rf(4, 8), 0, SoulCyan * .8f, SoulCyan * .05f, .4f);
                }
                // Path of Soul
                if (a.PathOfSoulLevel >= 4 && a.HarvestedSouls > 0)
                {
                    for (int s = 0; s < Math.Min(3, a.HarvestedSouls); s++)
                        if (Chance(a.SoulburnCycles > 0 ? 24 : 8))
                        {
                            float an = _time * 2.2f + s * MathF.PI * 2 / 3;
                            Emit(new Vector2(box.X + 30, box.Y + 95) + new Vector2(MathF.Cos(an) * 40, MathF.Sin(an) * 14), Vector2.Zero, .3f, a.SoulburnCycles > 0 ? 8 : 5, 2, White, SoulCyan);
                        }
                }
            }
            catch { }
        }
    }
}
