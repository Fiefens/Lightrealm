// plays rig animations on characters in the field
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm.Rig
{
    public sealed class RigItem
    {
        public string Key;          // rig animation
        public int Sync;
        public string Weapon;       // strikes: the weapon swung (rig name or null = unarmed)
        public bool Kick;           // strikes: with a foot or leg (the kick, not a swing)
        public Color Magic = Color.White;
        public float Speed = 1;     // extra speed
        public bool Wrapped;        // already given its rise/sink while prone
        // set when it starts
        public bool Started;
        public Seq Seq;
        public string Mode;
        public float T, Delay, Contact, KeyTime;
        public float RateOverride;  // sync groups play at one shared rate
        public long WaitingSince = -1;
    }

    public static class RigPlayer
    {
        sealed class State
        {
            public readonly List<RigItem> Queue = new();
            public bool Lying;
            public float LyingT;
            public long LastFieldFrame = -1000, LastAdvanced = -1;
            public float HoldFrom, HoldTo;   // Hold(): loop this stretch
            public Img Buf;
            public Texture2D Tex;
            public Color[] Up;
        }

        sealed class Group
        {
            public readonly List<(State S, RigItem I)> Members = new();
            public readonly List<(Architect A, int Index)> Overlays = new();
            public bool Started;
            public float StrikeContact, Rate = 1;
            public long Created;
        }

        static readonly ConditionalWeakTable<Architect, State> _states = new();
        static readonly Dictionary<int, Group> _groups = new();
        static int _nextSync = 1;
        const float FrameDt = 1 / 60f;
        const long FieldGrace = 20, SyncTimeout = 150;   // draw frames

        public static int CurrentSync;
        public static string CurrentWeapon;

        public static int NewSync() => _nextSync++;

        static State Get(Architect a) => _states.GetValue(a, _ => new State());

        // which ids the rig takes over
        static readonly HashSet<string> Reactions = new() { "block", "parry", "roll", "redirect", "duck", "jump", "disarm" };
        static readonly HashSet<string> Acrobatics = new() { "backflip", "bodyslam", "dropkick", "legsweep" };
        static readonly HashSet<string> KeepOverlay = new() { "blipL1", "blipL2", "blipL3", "flightboost", "hide" };
        static readonly Dictionary<string, string> PathOfAbility = new()
        {
            { "tamecreaturecast", "Life" }, { "augmentcast", "Life" },
            { "raisedeadcast", "Death" }, { "spectralboltcast", "Death" },
            { "starstrikecast", "Stars" }, { "starsmitecast", "Stars" },
            { "flamestrikecast", "Heat" }, { "heatobjectcast", "Heat" }, { "inflame", "Heat" },
            { "conjuresparkcast", "Light" }, { "evoke", "Light" },
            { "liquifycast", "Reality" }, { "splitcast", "Reality" }, { "blipcast", "Reality" }, { "realityshitcast", "Reality" },
        };
        // spells (cast ~): the colours Architect's SpellTemplate flashes the screen with
        static readonly Dictionary<string, Color> SpellColor = new()
        {
            { "waterboltcast", Color.Blue }, { "flashflamecast", Color.OrangeRed }, { "tremorcast", Color.Gray },
            { "iceshockcast", new Color(0, 215, 255) }, { "emergentgrowthcast", new Color(0, 255, 0) },
            { "animatecast", new Color(90, 90, 90) }, { "immortalizecast", new Color(255, 0, 255) },
        };

        static bool IsCast(string id) => !KeepOverlay.Contains(id) && (id.EndsWith("cast") || id == "evoke" || id == "inflame");

        public static bool IsRigged(Architect a)
        {
            var look = a?.ArchitectILookLike;
            return look != null && a.CustomTexture == null && Game1.GameWorld != null && Game1.GameWorld.HumanoidRaces.Contains(look.Race);
        }

        public static bool Takes(Architect a, string id)
        {
            if (!IsRigged(a) || id == null)
            {
                return false;
            }
            return id is "pierce" or "notpierce" or "sustain" or "goprone" or "getup" || Reactions.Contains(id) || Acrobatics.Contains(id) || IsCast(id);
        }

        public static bool HasSync(Architect a, int sync) => sync != 0 && Get(a).Queue.Any(i => i.Sync == sync);

        public static void Enqueue(Architect a, string id, int sync)
        {
            // blind: nothing is seen, so nothing is queued
            var viewer = Multiplayer.Active ? MultiplayerGame.OwnCharacter() : Game1.MostRecentPartyTurnArchitect;
            if (viewer != null && viewer.BlindCycles > 0)
            {
                return;
            }
            // and only what happens in front of this player
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party != null && !party.Any(p => p != null && MultiplayerGame.IsMine(p) && p.District == a.District && p.Room == a.Room && (a.Room != null || p.Block == a.Block)))
            {
                return;
            }
            if (id == "sustain")
            {
                return; // taking the blow
            }
            var s = Get(a);
            var it = new RigItem { Sync = sync };
            if (id is "pierce" or "notpierce")
            {
                it.Key = "strike";
                // a strike with a foot or a leg is a kick
                it.Kick = CurrentWeapon != null && (CurrentWeapon.Contains("foot") || CurrentWeapon.Contains("leg"));
                it.Weapon = it.Kick ? HeldWeapon(a) : RigSeq.WeaponFor(CurrentWeapon) ?? HeldWeapon(a);
            }
            else if (id == "goprone")
            {
                it.Key = "pronedown";
            }
            else if (id == "getup")
            {
                it.Key = "proneup";
            }
            else if (IsCast(id))
            {
                it.Key = "spell";
                if (PathOfAbility.TryGetValue(id, out var path))
                {
                    it.Magic = PathScreen.Paths.FirstOrDefault(p => p.Name == path)?.Color ?? Color.White;
                }
                else if (SpellColor.TryGetValue(id, out var c))
                {
                    it.Magic = c;
                }
            }
            else
            {
                it.Key = id;
            }
            // a character that isn't on screen doesn't play its queue; don't let it build a long backlog
            while (s.Queue.Count >= 12 && !s.Queue[0].Started) s.Queue.RemoveAt(0);
            s.Queue.Add(it);
            if (_groups.Count > 64)
            {
                foreach (var old in _groups.Where(kv => Game1.DrawFrameNumber - kv.Value.Created > 3600).Select(kv => kv.Key).ToList()) _groups.Remove(old);
            }
            if (sync != 0)
            {
                if (!_groups.TryGetValue(sync, out var g))
                {
                    _groups[sync] = g = new Group { Created = Game1.DrawFrameNumber };
                }
                g.Members.Add((s, it));
            }
        }

        public static void Walk(Architect a)
        {
            if (!IsRigged(a))
            {
                return;
            }
            if (Pirates.OnBoat(a) || Pirates.OnPirateBoat(a))
            {
                return; // the boat carries them: no strides
            }
            var s = Get(a);
            if (s.Lying || s.Queue.Any(i => i.Key == "walk" && !i.Started))
            {
                return;
            }
            Enqueue(a, "walk", 0);
        }

        public static void Hold(Architect a, string id, float from, float to, Color? magic = null)
        {
            var s = Get(a);
            if (s.Queue.Count == 0)
            {
                Enqueue(a, id, 0);
            }
            s.HoldFrom = from; s.HoldTo = to;
            // an optional spell colour that replaces the cast's own (the album visualizer's lime green)
            if (magic.HasValue)
            {
                foreach (var it in s.Queue)
                {
                    if (it.Key == "spell")
                    {
                        it.Magic = magic.Value;
                    }
                }
            }
        }

        // lets a Hold() animation finish normally
        public static void Release(Architect a) { var s = Get(a); s.HoldFrom = s.HoldTo = 0; }

        public static void JoinOverlay(int sync)
        {
            if (sync == 0)
            {
                return;
            }
            if (!_groups.TryGetValue(sync, out var g))
            {
                _groups[sync] = new Group { Created = Game1.DrawFrameNumber };
            }
        }

        public static bool OverlayMayStart(int sync, out int delayFrames)
        {
            delayFrames = 0;
            if (sync == 0 || !_groups.TryGetValue(sync, out var g))
            {
                return true;
            }
            if (!g.Started)
            {
                if (g.Members.Count == 0 || Game1.DrawFrameNumber - g.Created > SyncTimeout)
                {
                    g.Started = true;
                    return true;
                }
                return false;
            }
            delayFrames = (int)(g.StrikeContact / Math.Max(.01f, g.Rate) / FrameDt);
            g.StrikeContact = 0;
            return true;
        }

        static string HeldWeapon(Architect a)
        {
            var l = a.ArchitectILookLike;
            return RigSeq.WeaponFor(l?.MainHeldObject?.Type) ?? RigSeq.WeaponFor(l?.OffHeldObject?.Type);
        }

        static float Rate(State s) => Math.Min(3f, 1f + .35f * Math.Max(0, s.Queue.Count - 1));

        // whether the field should draw this character with the rig this frame
        public static bool WantsRig(Architect a)
        {
            if (!IsRigged(a) || !a.IsAlive)
            {
                return false;
            }
            if (!_states.TryGetValue(a, out var s))
            {
                return a.OnGround || CombatView.Engaged;
            }
            return s.Queue.Count > 0 || s.Lying || a.OnGround || CombatView.Engaged;
        }

        static (float[] g0, float[] ready) BasePoses(string weapon) => RigSeq.Guards(weapon);

        internal static float[] Bound(float[] p)
        {
            var b = (float[])p.Clone();
            b[2] = 4f;            // a slight stoop
            b[3] = -14f;          // head down
            b[6] = 4f; b[7] = 10f; // the weapon hand at the waist, in front
            b[8] = -60f;          // anything held hangs down
            b[9] = 4f; b[10] = 10f; // the other hand right by it: wrists together
            return b;
        }

        static float[] Base(string weapon) => CombatView.Engaged ? BasePoses(weapon).g0 : (weapon == null ? RigData.Rest : RigData.Rest);

        static void Start(State s, RigItem it, string weapon)
        {
            var g = Base(weapon);
            switch (it.Key)
            {
                case "strike" when it.Kick:
                    {
                        // the lab's "kick": knee up, the leg snaps out, back to guard; contact when the leg is out
                        it.Seq = RigSeq.For("kick", Base(it.Weapon));
                        it.Contact = it.Seq.SegmentEnd(1);
                        it.Mode = "kick";
                        break;
                    }
                case "strike":
                    {
                        var (g0, ready) = BasePoses(it.Weapon);
                        it.Seq = RigSeq.Strike(it.Weapon, Base(it.Weapon), ready, false, out it.Contact);
                        it.Mode = "strike";
                        break;
                    }
                case "pronedown": it.Seq = RigSeq.For("prone", g).Slice(0, 3); it.Mode = "prone"; break;
                case "proneup": it.Seq = RigSeq.For("prone", g).Slice(5, 7); it.Mode = "prone"; break;
                default:
                    it.Seq = RigSeq.For(it.Key, g); it.Mode = it.Key;
                    it.KeyTime = RigSeq.KeyTime(it.Key, it.Seq);
                    break;
            }
            it.Started = true; it.T = 0;
        }

        static void Advance(Architect a, State s, string weapon)
        {
            if (s.LastAdvanced == Game1.DrawFrameNumber)
            {
                return;
            }
            s.LastAdvanced = Game1.DrawFrameNumber;
            if (s.Queue.Count == 0)
            {
                // posture with nothing to play: snap to lying / standing
                if (a.OnGround && !s.Lying)
                {
                    s.Lying = true;
                }
                if (!a.OnGround && s.Lying)
                {
                    s.Lying = false;
                }
                if (s.Lying)
                {
                    s.LyingT += FrameDt;
                }
                return;
            }
            var it = s.Queue[0];
            if (!it.Started)
            {
                // acting while prone: rise quickly, act, sink back
                if (s.Lying && it.Key != "pronedown" && it.Key != "proneup" && !it.Wrapped)
                {
                    it.Wrapped = true;
                    s.Queue.Insert(0, new RigItem { Key = "proneup", Speed = 2, Wrapped = true });
                    s.Queue.Insert(2, new RigItem { Key = "pronedown", Speed = 2, Wrapped = true });
                    it = s.Queue[0];
                }
                if (it.Sync != 0 && _groups.TryGetValue(it.Sync, out var g) && !g.Started)
                {
                    if (it.WaitingSince < 0)
                    {
                        it.WaitingSince = Game1.DrawFrameNumber;
                    }
                    // drop members that aren't being drawn in the field (left, died, another screen)
                    bool ready = g.Members.All(m => m.I.Started || (m.S.Queue.Count > 0 && m.S.Queue[0] == m.I) || Game1.DrawFrameNumber - m.S.LastFieldFrame > FieldGrace);
                    if (!ready && Game1.DrawFrameNumber - g.Created <= SyncTimeout)
                    {
                        if (s.Lying)
                        {
                            s.LyingT += FrameDt;
                        }
                        return;
                    }
                    StartGroup(g, weapon);
                }
                if (!it.Started)
                {
                    Start(s, it, weapon);
                }
                if (it.Key == "pronedown" || it.Key == "proneup")
                {
                    s.Lying = false;
                }
            }
            float rate = (it.RateOverride > 0 ? it.RateOverride : Rate(s)) * it.Speed;
            if (it.Delay > 0)
            {
                it.Delay -= FrameDt * rate;
                return;
            }
            it.T += FrameDt * rate;
            if (s.HoldTo > s.HoldFrom)   // held: wrap back to the start of the stretch
            {
                float lo = s.HoldFrom * it.Seq.D, hi = s.HoldTo * it.Seq.D;
                if (it.T >= hi)
                {
                    it.T = lo + (it.T - hi) % Math.Max(.001f, hi - lo);
                }
            }
            if (it.T >= it.Seq.D)
            {
                s.Queue.RemoveAt(0);
                if (it.Key == "pronedown")
                {
                    s.Lying = true;
                    s.LyingT = 0;
                }
                if (it.Key == "proneup")
                {
                    s.Lying = false;
                }
                if (it.Sync != 0 && _groups.TryGetValue(it.Sync, out var g) && g.Members.All(m => !m.S.Queue.Contains(m.I)))
                {
                    _groups.Remove(it.Sync);
                }
            }
        }

        static void StartGroup(Group g, string weapon)
        {
            g.Started = true;
            g.Rate = g.Members.Count > 0 ? g.Members.Max(m => Rate(m.S)) : 1;
            foreach (var (st, item) in g.Members)
            {
                if (!item.Started && st.Queue.Count > 0 && st.Queue[0] == item)
                {
                    Start(st, item, item.Weapon);
                }
            }
            var strike = g.Members.FirstOrDefault(m => m.I.Key == "strike" && m.I.Started).I;
            float contact = strike?.Contact ?? 0;
            // whichever comes later waits
            float latest = g.Members.Where(m => m.I.Started && m.I != strike).Select(m => m.I.KeyTime).DefaultIfEmpty(0).Max();
            float strikeDelay = strike != null ? Math.Max(0, latest - contact) : 0;
            g.StrikeContact = contact + strikeDelay;
            foreach (var (st, item) in g.Members)
            {
                if (!item.Started)
                {
                    continue;
                }
                item.RateOverride = g.Rate;
                if (item == strike)
                {
                    item.Delay = strikeDelay;
                }
                else if (strike != null)
                {
                    item.Delay = Math.Max(0, contact + strikeDelay - item.KeyTime);
                }
            }
        }

        // the pose and render options this character shows right now
        static (float[] Pose, RenderOpts Opts) Current(State s, string weapon)
        {
            var o = new RenderOpts();
            if (s.Queue.Count > 0 && s.Queue[0].Started)
            {
                var it = s.Queue[0];
                o.Mode = it.Mode; o.Time = it.T; o.Phase = it.Seq.D > 0 ? it.T / it.Seq.D : 1; o.Magic = it.Magic;
                if (it.Mode == "strike" && RigSeq.ClassOf(it.Weapon) == "crack")
                {
                    o.Ghosts = new[] { it.Seq.Sample(it.T - .07f), it.Seq.Sample(it.T - .035f) };
                }
                return (it.Seq.Sample(it.T), o);
            }
            if (s.Lying)
            {
                o.Mode = "lying";
                var lying = RigSeq.For("prone", Base(weapon)).Slice(3, 5);
                return (lying.Sample(s.LyingT, loop: true), o);
            }
            // waiting (sync) or nothing queued: rest in guard
            o.Mode = "idle";
            return (Base(weapon), o);
        }

        // looks
        static readonly Dictionary<string, Look> _looks = new();
        static readonly Dictionary<(int, int), Img> _cells = new();
        static Img CellOf(string name)
        {
            if (name == null || !CharacterSheetLayout.Cells.TryGetValue(name, out var cr))
            {
                return null;
            }
            if (!_cells.TryGetValue(cr, out var im))
            {
                _cells[cr] = im = RigParts.CellAt(cr.Col, cr.Row);
            }
            return im;
        }

        // Build (or reuse) a look
        public static Look LookFor(int race, int sex, bool body, IList<(string Name, Color Tint)> layers, string weapon, Color weaponTint, bool weaponFront,
            string off = null, Color offTint = default)
        {
            string key = race + "|" + sex + "|" + body + "|" + string.Join(";", layers.Select(l => l.Name + ":" + l.Tint.PackedValue)) + "|" + weapon + ":" + weaponTint.PackedValue + ":" + weaponFront
                + "|" + off + ":" + offTint.PackedValue;
            if (_looks.TryGetValue(key, out var hit))
            {
                return hit;
            }
            var look = new Look { Body = body ? RigParts.Body(race, sex) : null, Weapon = weapon, WeaponInFront = weaponFront, Off = off };
            if (weapon != null)
            {
                look.WeaponImg = RigParts.Weapon(weapon, weaponTint);
            }
            if (off != null)
            {
                look.OffImg = RigParts.Weapon(off, offTint);
            }
            foreach (var (name, tint) in layers)
            {
                var cell = CellOf(name);
                if (cell == null)
                {
                    continue;
                }
                look.Items.Add(RigParts.Item(name, RigParts.Tint(cell, tint), n => CellOf(n)));
            }
            if (_looks.Count > 200)
            {
                _looks.Clear();
            }
            return _looks[key] = look;
        }

        public static Img HairCell(string hairKey, int frame) => CellOf(hairKey + "#" + frame);

        // Draw a character on the rig in the field
        public static bool DrawAsCarried;

        public static void Draw(SpriteBatch sb, Architect a, Look look, Img hair, bool eyes, Rectangle body, bool inverted, int? clipBottomY)
        {
            var s = Get(a);
            // off screen for a while
            if (Game1.DrawFrameNumber - s.LastFieldFrame > FieldGrace && s.Queue.Count > 0)
            {
                s.Queue.RemoveAll(i => !i.Started);
                foreach (var g in _groups.Values) g.Members.RemoveAll(m => m.S == s && !m.I.Started);
            }
            s.LastFieldFrame = Game1.DrawFrameNumber;
            string weapon = look.Weapon;
            Advance(a, s, weapon);
            var (pose, opts) = Current(s, weapon);
            if (a.Bound && opts.Mode == "idle")
            {
                pose = Bound(pose); // wrists tied in front, head down
            }
            if (DrawAsCarried)
            {
                pose = DeathKeys[^1];
                opts = new RenderOpts { Mode = "death" };
            } // flat on the back across someone's arms
            look.Hair = hair; look.Eyes = eyes;
            s.Buf = RigRenderer.Render(look, pose, opts, s.Buf);
            {
                // tell the particle effects where this character's hands are on screen
                float hx = body.Width / (float)Game1.CharCellContentWidth, hy = body.Height / 50f;
                var origin = new Vector2(body.X - (Game1.CharCellPad + RigRenderer.OX) * hx, body.Y - RigRenderer.OY * hy);
                Vector2 Screen(Vector2 c) => origin + new Vector2((inverted ? RigRenderer.W - c.X : c.X) * hx, c.Y * hy);
                Fx.DiamondFx.NoteHands(a, Screen(opts.HandWeapon), Screen(opts.HandCast));
            }

            // one texel per screen pixel
            float px = body.Width / (float)Game1.CharCellContentWidth;
            int k = Math.Clamp((int)MathF.Round(px), 1, 8);
            int n = RigRenderer.W * k * RigRenderer.H * k;
            if (s.Up == null || s.Up.Length != n)
            {
                s.Up = new Color[n];
            }
            var tex = Upscaled(sb.GraphicsDevice, s.Buf, k, s.Tex, s.Up);
            if (tex != s.Tex)
            {
                s.Tex?.Dispose();
                s.Tex = tex;
            }
            Blit(sb, s.Tex, k, body, inverted, clipBottomY);
        }

        // dying: a backwards fall onto the back
        sealed class Memory
        {
            public Look Look; public Img Hair; public long Frame;
            public bool Dying, Done; public float T; public long LastAdvanced = -1;
            public Img Buf; public Texture2D Tex; public Color[] Up;
        }
        static readonly ConditionalWeakTable<Architect, Memory> _memory = new();

        public static void Remember(Architect a, Look look, Img hair)
        {
            var m = _memory.GetValue(a, _ => new Memory());
            m.Look = look; m.Hair = hair; m.Frame = Game1.DrawFrameNumber; m.Dying = m.Done = false; m.T = 0;
            // drawn in the field the old way
            var s = Get(a);
            if (s.Queue.Count == 0 || Game1.DrawFrameNumber - s.LastFieldFrame <= FieldGrace)
            {
                s.LastFieldFrame = Game1.DrawFrameNumber;
            }
        }

        // pose = [bx, by, torso, head, frontLeg, backLeg, px, py, aim, ox, oy, flip, roll]
        static readonly float[][] DeathKeys =
        {
            new float[] { -3, 1, -28, -30, -14, 16, -2, 10, 120, -6, 8, 0, -12 },   // knocked back, head snapping back
            new float[] { -5, 4, -18, -22, 18, 30, -4, 6, 140, -8, 4, 0, -50 },     // tipping over, arms flung
            new float[] { -4, 9, -5, -10, 6, 10, 2, 12, 90, 0, 13, 0, -90 },        // hits the ground on the back
            new float[] { -4, 8, -4, -8, 4, 8, 2, 12, 90, 0, 13, 0, -86 },          // a small bounce
            new float[] { -4, 9, -5, -10, 6, 10, 2, 12, 90, 0, 13, 0, -90 },        // still
        };
        static Seq DeathSeq(float[] from) => new Seq
        {
            P = new[] { from }.Concat(DeathKeys).ToArray(),
            W = new[] { .5f, .45f, .35f, .2f, .3f },
            E = new[] { Ease.Out, Ease.In, Ease.In, Ease.Out, Ease.S },
            D = 1.3f,
        };

        public static bool DrawDying(SpriteBatch sb, Architect a, Rectangle body, bool inverted, int? clipBottomY)
        {
            if (!_memory.TryGetValue(a, out var m) || m.Done || m.Look == null)
            {
                return false;
            }
            if (!m.Dying)
            {
                if (Game1.DrawFrameNumber - m.Frame > 30)
                {
                    m.Done = true;
                    return false;
                }
                m.Dying = true; m.T = 0;
            }
            if (m.LastAdvanced != Game1.DrawFrameNumber)
            {
                m.LastAdvanced = Game1.DrawFrameNumber;
                m.T += FrameDt;
            }
            var seq = DeathSeq(Base(m.Look.Weapon));
            if (m.T >= seq.D + .3f)
            {
                m.Done = true;
                return false;
            }
            m.Look.Hair = m.Hair; m.Look.Eyes = false;
            m.Buf = RigRenderer.Render(m.Look, seq.Sample(m.T), new RenderOpts { Mode = "death", Time = m.T }, m.Buf);
            float px = body.Width / (float)Game1.CharCellContentWidth;
            int k = Math.Clamp((int)MathF.Round(px), 1, 8), n = RigRenderer.W * k * RigRenderer.H * k;
            if (m.Up == null || m.Up.Length != n)
            {
                m.Up = new Color[n];
            }
            var tex = Upscaled(sb.GraphicsDevice, m.Buf, k, m.Tex, m.Up);
            if (tex != m.Tex)
            {
                m.Tex?.Dispose();
                m.Tex = tex;
            }
            Blit(sb, m.Tex, k, body, inverted, clipBottomY);
            return true;
        }

        static readonly Dictionary<(Look, string, Color, bool, int), Texture2D> _held = new();

        public static void DrawHeldWeapon(SpriteBatch sb, Look look, string weapon, Color tint, bool front, Rectangle body, bool inverted, int? clipBottomY)
        {
            float px = body.Width / (float)Game1.CharCellContentWidth, py = body.Height / 50f;
            int k = Math.Clamp((int)MathF.Round(px), 1, 8);
            var key = (look, weapon, tint, front, k);
            if (!_held.TryGetValue(key, out var tex))
            {
                if (_held.Count > 128)
                {
                    foreach (var t in _held.Values) t.Dispose();
                    _held.Clear();
                }
                var img = RigRenderer.RenderHeld(look, RigParts.Weapon(weapon, tint), front);
                _held[key] = tex = Upscaled(sb.GraphicsDevice, img, k, null);
            }
            Blit(sb, tex, k, body, inverted, clipBottomY);
        }

        static Texture2D Upscaled(GraphicsDevice gd, Img img, int k, Texture2D reuse, Color[] buf = null)
        {
            int tw = RigRenderer.W * k, th = RigRenderer.H * k;
            var up = buf != null && buf.Length == tw * th ? buf : new Color[tw * th];
            for (int y = 0; y < th; y++) { int row = y * tw, srow = y / k * RigRenderer.W; for (int x = 0; x < tw; x++) up[row + x] = img.D[srow + x / k]; }
            var tex = reuse != null && reuse.Width == tw && reuse.Height == th ? reuse : new Texture2D(gd, tw, th);
            tex.SetData(up);
            return tex;
        }

        static void Blit(SpriteBatch sb, Texture2D tex, int k, Rectangle body, bool inverted, int? clipBottomY)
        {
            float px = body.Width / (float)Game1.CharCellContentWidth, py = body.Height / 50f;
            var pos = new Vector2(body.X - (Game1.CharCellPad + RigRenderer.OX) * px, body.Y - RigRenderer.OY * py);
            var srcRect = new Rectangle(0, 0, tex.Width, tex.Height);
            if (clipBottomY is int clip)
            {
                int rows = (int)((clip - pos.Y) / (py / k));
                if (rows <= 0)
                {
                    return;
                }
                if (rows < tex.Height)
                {
                    srcRect.Height = rows;
                }
            }
            sb.Draw(tex, pos, srcRect, Game1.Tinted(Color.White), 0f, Vector2.Zero, new Vector2(px / k, py / k), inverted ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);   // (illusions / a projected soul: Game1.CellTint)
        }

        public static bool SpellReleased(Architect a) => Released(a, "spell", it => it.Seq.D > 0 && it.T / it.Seq.D >= .62f);

        public static bool StrikeReleased(Architect a) => Released(a, "strike", it => it.Delay <= 0 && it.T >= it.Contact);

        static bool Released(Architect a, string key, Func<RigItem, bool> reached)
        {
            if (a == null || !_states.TryGetValue(a, out var s))
            {
                return true;
            }
            var it = s.Queue.FirstOrDefault(q => q.Key == key);
            if (it == null)
            {
                return true;
            }
            if (!it.Started)
            {
                return false;
            }
            return reached(it);
        }

        public static void Reset()
        {
            _groups.Clear();
            _looks.Clear();
        }
    }
}
