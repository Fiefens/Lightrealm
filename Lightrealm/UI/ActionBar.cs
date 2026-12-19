using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    public static class ActionBar
    {
        public static int Bottom => _bottomShown < 1 ? 0 : (int)Math.Round(_bottomShown);
        static int _bottomTarget;
        static float _bottomShown;

        class Btn
        {
            public string Kind, Name;
            public Texture2D Tex;
            public Rectangle Src;
            public Entity With;          // strike: the weapon or body part used
            public Vector2 C;            // where it is drawn and hit-tested (eases toward Goal)
            public Vector2 Goal;
            public float Alpha;          // fades in when it becomes available, out when it stops being
            public bool Live;
            public bool Glow;            // a readied skill's follow-up
            public string Glyph;         // drawn instead of an icon ("up": the stand-up chevron)
            public string Key => Kind + ":" + (With?.ID.ToString() ?? "");
        }
        // every button currently on screen, including ones fading out
        static readonly Dictionary<string, Btn> _shown = new();

        static readonly List<Btn> _btns = new();
        static Texture2D _icons, _items, _arrow;
        static readonly string[] IconOrder = { "approach", "fist", "foot", "spell", "skill", "reposition", "retract", "weapon", "ability" };
        const int IconCell = 16, IconScale = 3;

        const int Size = 76, Gap = 16, RowY = 497;

        enum Mode { None, Strike, Approach, Spell, Ability, Retract, Skill, Click }
        static Mode _mode;
        public static bool Busy => _mode != Mode.None;
        static Btn _active;
        static Point _pressAt;
        static float _t;
        static bool _lastDown;

        // scene hitboxes from the last drawn frame
        static readonly List<(Rectangle Rect, Entity Entity)> _scene = new();

        static Texture2D _torsoTex; static Rectangle _torsoSrc; static GraphicsDevice _gd;
        const int TorsoPx = 42;   // the icon's drawn size
        static Texture2D TorsoIcon(out Rectangle src)
        {
            src = _torsoSrc;
            if (_torsoTex != null || _gd == null)
            {
                return _torsoTex;
            }
            try
            {
                var im = Rig.RigParts.Body(1, 0).Torso;
                var (x0, y0, x1, y1) = im.Bounds;
                if (x1 < 0)
                {
                    return null;
                }
                int w = x1 - x0 + 3, h = y1 - y0 + 3;   // +1 px border each side
                var px = new Color?[w * h];
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    if (im.A(x, y))
                    {
                        var c = im.D[y * im.W + x];
                        px[(y - y0 + 1) * w + (x - x0 + 1)] = new Color(c.R, c.G, c.B, (byte)255);
                    }
                }
                // fill enclosed gaps: anything not reachable from the edge through empty pixels
                var outside = new bool[w * h]; var stack = new Stack<int>();
                for (int i = 0; i < w * h; i++)
                {
                    if ((i % w == 0 || i % w == w - 1 || i / w == 0 || i / w == h - 1) && px[i] == null)
                    {
                        outside[i] = true;
                        stack.Push(i);
                    }
                }
                while (stack.Count > 0)
                {
                    int i = stack.Pop(), x = i % w, y = i / w;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                        {
                            continue;
                        }
                        int n = ny * w + nx;
                        if (outside[n] || px[n] != null)
                        {
                            continue;
                        }
                        outside[n] = true; stack.Push(n);
                    }
                }
                byte ol = 255;
                foreach (var c in px)
                {
                    if (c is Color cc)
                    {
                        ol = Math.Min(ol, cc.R);
                    }
                }
                var olc = new Color(ol, ol, ol, (byte)255);
                // grow enclosed gaps in from their painted neighbours (skipping outline-dark pixels)
                for (int pass = 0; pass < 20; pass++)
                {
                    bool grew = false;
                    for (int i = 0; i < w * h; i++)
                    {
                        if (px[i] != null || outside[i])
                        {
                            continue;
                        }
                        int x = i % w, y = i / w;
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                            {
                                continue;
                            }
                            if (px[ny * w + nx] is Color nc && nc.R != ol)
                            {
                                px[i] = nc;
                                grew = true;
                                break;
                            }
                        }
                    }
                    if (!grew)
                    {
                        break;
                    }
                }
                for (int i = 0; i < w * h; i++)
                {
                    if (px[i] == null && !outside[i])
                    {
                        px[i] = olc;
                    }
                }
                // border: every empty pixel touching the part (8-way) becomes outline
                var final = (Color?[])px.Clone();
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x] != null)
                    {
                        continue;
                    }
                    bool touch = false;
                    for (int dy = -1; dy <= 1 && !touch; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && px[ny * w + nx] != null)
                        {
                            touch = true;
                            break;
                        }
                    }
                    }
                    if (touch)
                    {
                        final[y * w + x] = olc;
                    }
                }
                }
                int k = Math.Max(1, TorsoPx / Math.Max(w, h));
                int ox = (TorsoPx - w * k) / 2, oy = (TorsoPx - h * k) / 2;
                var data = new Color[TorsoPx * TorsoPx];
                for (int y = 0; y < h * k; y++)
                {
                    for (int x = 0; x < w * k; x++)
                {
                    int X = ox + x, Y = oy + y;
                    if (X < 0 || Y < 0 || X >= TorsoPx || Y >= TorsoPx)
                    {
                        continue;
                    }
                    data[Y * TorsoPx + X] = final[(y / k) * w + x / k] ?? Color.Transparent;
                }
                }
                _torsoTex = new Texture2D(_gd, TorsoPx, TorsoPx);
                _torsoTex.SetData(data);
                _torsoSrc = new Rectangle(0, 0, TorsoPx, TorsoPx);
                src = _torsoSrc;
            }
            catch { _torsoTex = null; }
            return _torsoTex;
        }

        public static void Init(Game1 game, GraphicsDevice gd)
        {
            _gd = gd;
            try { _icons = Game1.ScaleTexture(gd, game.Content.Load<Texture2D>("gui/actionicons"), IconScale); } catch { _icons = null; }
            _items = Desaturate(gd, Game1.ItemGridTexture);
            _arrow = BuildArrow(gd);
            BodyMap.Init(game, gd);
        }

        static Texture2D Desaturate(GraphicsDevice gd, Texture2D src)
        {
            if (src == null)
            {
                return null;
            }
            var data = new Color[src.Width * src.Height];
            src.GetData(data);
            for (int i = 0; i < data.Length; i++)
            {
                var c = data[i];
                if (c.A == 0)
                {
                    continue;
                }
                float a = c.A / 255f;
                float l = (c.R * 0.299f + c.G * 0.587f + c.B * 0.114f) / Math.Max(1f, a) / 255f;   // premultiplied
                float v = 0.42f + 0.58f * l;                                                          // bright grayscale
                byte b = (byte)(v * 255 * a);
                data[i] = new Color(b, b, b, c.A);
            }
            var t = new Texture2D(gd, src.Width, src.Height);
            t.SetData(data);
            return t;
        }

        static Texture2D BuildArrow(GraphicsDevice gd)
        {
            const int w = 22, h = 22;
            var data = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float half = (1 - x / (float)(w - 1)) * (h / 2f);
                    data[y * w + x] = Math.Abs(y + 0.5f - h / 2f) <= half ? Color.White : Color.Transparent;
                }
            var t = new Texture2D(gd, w, h);
            t.SetData(data);
            return t;
        }

        static Rectangle Icon(string name)
        {
            int i = Array.IndexOf(IconOrder, name);
            return new Rectangle(Math.Max(0, i) * IconCell * IconScale, 0, IconCell * IconScale, IconCell * IconScale);
        }

        // what's available
        static Architect Me => Game1.MostRecentPartyTurnArchitect;

        static List<Architect> Others()
        {
            var me = Me;
            var list = me.Room != null ? me.Room.Architects : me.Block?.Architects;
            if (list == null)
            {
                return new List<Architect>();
            }
            return list.Where(a => a != null && a != me && a.IsAlive).ToList();
        }

        static List<Entity> SubjectList(string type)
        {
            var saved = new List<Entity>(Game1.RelevantEntities);
            try
            {
                Game1.RelevantEntities.Clear();
                Game1.SetUpRelevantEntities(type, null);
                return Game1.RelevantEntities.Where(e => e != null).Distinct().ToList();
            }
            catch { return new List<Entity>(); }
            finally { Game1.RelevantEntities.Clear(); Game1.RelevantEntities.AddRange(saved); }
        }

        static List<Entity> _spells = new(), _skills = new();
        static List<string> _abilities = new();     // command ids from the abilities tab
        static int _rebuildIn;

        static void BuildButtons()
        {
            _btns.Clear();
            var me = Me;
            var others = Others();

            // on the floor and able to get up (two working legs or the like): standing up comes first
            if (me.OnGround && me.CanStand() && me.UnconsciousCycles == 0 && !me.Bound)
            {
                _btns.Add(new Btn { Kind = "standup", Glyph = "up", Name = Loc.En("action_bar.stand_up") });
            }

            if (others.Count > 0)
            {
                // Strike: weapons first, then a free hand, then a foot
                var held = new[] { me.MainHeldObject, me.OffHeldObject }.Where(o => o != null).Distinct().ToList();
                foreach (var w in held)
                {
                    // only offered while someone is actually within this weapon's reach
                    int reach = Reach(w);
                    if (!others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= reach))
                    {
                        continue;
                    }
                    var b = new Btn { Kind = "strike", With = w, Name = (Loc.En("action_bar.strike_with") + " ") + NameOf(w) };
                    if (_items != null && Game1.ItemIndex.TryGetValue(MultiObject.SpriteType(w), out var gp))
                    {
                        b.Tex = _items;
                        b.Src = new Rectangle(gp.X * 64, gp.Y * 64, 64, 64);
                    }
                    else
                    {
                        b.Tex = _icons;
                        b.Src = Icon("weapon");
                    }
                    _btns.Add(b);
                }
                var hands = me.BodyParts.Where(p => p?.Type != null && p.Type.Contains("hand") && p.Integrity > 0
                                                    && !(p == me.MainInteractionAppendage && me.MainHeldObject != null)
                                                    && !(p == me.OffInteractionAppendage && me.OffHeldObject != null)).OrderBy(p => p.Exposure).ToList();
                if (hands.Count > 0 && others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= Reach(hands[0])))
                {
                    _btns.Add(new Btn { Kind = "strike", With = hands[0], Tex = _icons, Src = Icon("fist"), Name = (Loc.En("action_bar.strike_with_your") + " ") + hands[0].Type });
                }
                var feet = me.BodyParts.Where(p => p?.Type != null && p.Type.Contains("foot") && p.Integrity > 0).OrderBy(p => p.Exposure).ToList();
                if (feet.Count > 0 && others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= Reach(feet[0])))
                {
                    _btns.Add(new Btn { Kind = "strike", With = feet[0], Tex = _icons, Src = Icon("foot"), Name = (Loc.En("action_bar.kick_with_your") + " ") + feet[0].Type });
                }
                // no hands or feet to punch or kick with
                if (hands.Count == 0 && feet.Count == 0)
                {
                    var app = new[] { me.MainInteractionAppendage, me.OffInteractionAppendage }
                        .FirstOrDefault(p => p != null && p.Integrity > 0 && me.BodyParts.Contains(p)
                                             && !(p == me.MainInteractionAppendage && me.MainHeldObject != null)
                                             && !(p == me.OffInteractionAppendage && me.OffHeldObject != null));
                    if (app != null && others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= Reach(app)))
                    {
                        _btns.Add(new Btn { Kind = "strike", With = app, Glyph = "attack", Name = (Loc.En("action_bar.attack_with_your") + " ") + app.Type });
                    }
                }

                // Body slam readied: strike with the torso (only while the skill's flag is set)
                if (me.BodySlamReady)
                {
                    var torso = me.BodyParts.FirstOrDefault(p => p?.Type == "torso" && p.Integrity > 0) ?? me.BodyParts.FirstOrDefault(p => p?.Type == "body" && p.Integrity > 0);
                    if (torso != null && others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= Reach(torso)))
                    {
                        // the character art's own torso
                        var tt = TorsoIcon(out var tsrc);
                        _btns.Insert(0, new Btn { Kind = "strike", With = torso, Glow = true, Name = (Loc.En("action_bar.body_slam_with_your") + " ") + torso.Type,
                                                  Tex = tt ?? _icons, Src = tt != null ? tsrc : Icon("fist") });
                    }
                }

                // Approach: anyone not already right next to you
                if (others.Any(a => CombatView.KnownDistance(me, a) != 0))
                {
                    _btns.Add(new Btn { Kind = "approach", Tex = _icons, Src = Icon("approach"), Name = Loc.En("action_bar.approach") });
                }
            }

            if (--_rebuildIn <= 0)
            {
                _rebuildIn = 20;
                _spells = SubjectList("spell");
                _skills = me.SkillsKnown.Where(s => s != null && !me.UsedSkills.Contains(s)).Cast<Entity>().ToList();
                _abilities = Game1.AbilitiesFor(me).Where(a => !a.StartsWith("cast") && a != Loc.En("game1.use_skill"))
                                  .Select(a => a.Replace(' ', '_')).Where(id => Game1.RecognizedCommands.ContainsKey(id)).Distinct().ToList();
            }
            if (_spells.Count > 0)
            {
                _btns.Add(new Btn { Kind = "spell", Tex = _icons, Src = Icon("spell"), Name = Loc.En("action_bar.cast_a_spell") });
            }
            if (_skills.Count > 0)
            {
                _btns.Add(new Btn { Kind = "skill", Tex = _icons, Src = Icon("skill"), Name = Loc.En("action_bar.use_a_skill") });
            }
            if (_abilities.Count > 0)
            {
                _btns.Add(new Btn { Kind = "ability", Tex = _icons, Src = Icon("ability"), Name = Loc.En("action_bar.use_an_ability") });
            }
            if (me.BodyParts.Any(p => p != null && p.Exposure > 0))
            {
                _btns.Add(new Btn { Kind = "reposition", Tex = _icons, Src = Icon("reposition"), Name = Loc.En("action_bar.reposition") });
                _btns.Add(new Btn { Kind = "retract", Tex = _icons, Src = Icon("retract"), Name = Loc.En("action_bar.retract") });
            }

            int total = _btns.Count * Size + Math.Max(0, _btns.Count - 1) * Gap;
            float x = 1280 - total / 2f + Size / 2f;
            foreach (var b in _btns) { b.Goal = new Vector2(x, RowY); x += Size + Gap; }
            _bottomTarget = _btns.Count > 0 ? RowY + Size / 2 + 34 : 0;
        }

        static void Animate()
        {
            foreach (var v in _shown.Values) v.Live = false;
            var fresh = new List<Btn>();
            foreach (var b in _btns)
            {
                if (_shown.TryGetValue(b.Key, out var old))
                {
                    old.Name = b.Name; old.Tex = b.Tex; old.Src = b.Src; old.With = b.With; old.Goal = b.Goal; old.Live = true; old.Glow = b.Glow; old.Glyph = b.Glyph;
                    fresh.Add(old);
                }
                else
                {
                    b.C = b.Goal;
                    b.Alpha = 0;
                    b.Live = true;
                    _shown[b.Key] = b;
                    fresh.Add(b);
                }
            }
            _btns.Clear(); _btns.AddRange(fresh);
            foreach (var k in _shown.Keys.ToList())
            {
                var v = _shown[k];
                v.Alpha = MathHelper.Clamp(v.Alpha + (v.Live ? 0.16f : -0.16f), 0f, 1f);
                v.C = Vector2.Lerp(v.C, v.Goal, 0.28f);
                if (Vector2.DistanceSquared(v.C, v.Goal) < 0.25f)
                {
                    v.C = v.Goal;
                }
                if (!v.Live && v.Alpha <= 0)
                {
                    _shown.Remove(k);
                }
            }
            // the strip below eases too; it only moves back up once the last button has faded
            float goal = _bottomTarget > 0 ? _bottomTarget : (_shown.Count > 0 ? _bottomShown : 0);
            _bottomShown = _bottomShown < 1 && goal > 0 ? goal : MathHelper.Lerp(_bottomShown, goal, 0.25f);
            if (Math.Abs(_bottomShown - goal) < 0.5f)
            {
                _bottomShown = goal;
            }
        }

        static string NameOf(Entity e) => Game1.BlindName(e, NameSeen(e));

        static string NameSeen(Entity e)
        {
            try
            {
                if (e.ReferredToNames != null && e.ReferredToNames.Count > 0 && !string.IsNullOrEmpty(e.ReferredToNames[0]))
                {
                    return e.ReferredToNames[0];
                }
            }
            catch { }
            return e.Name ?? e.Metadata ?? (e as Object)?.Type ?? "something";
        }

        public static Rectangle ButtonRect(string kind)
        {
            var b = _btns.FirstOrDefault(x => x.Kind == kind);
            return b == null ? Rectangle.Empty : new Rectangle((int)b.C.X - Size / 2, (int)b.C.Y - Size / 2, Size, Size);
        }

        static bool Over(Btn b, Point m) => Math.Abs(m.X - b.C.X) + Math.Abs(m.Y - b.C.Y) <= Size / 2f + 2;

        static bool CanAct =>
            Game1.GameWorld != null && Me != null && Me.Block != null && Me.IsAlive
            && Game1.GameState == "partyturn" && Game1.CommandBuilderStage == "none" && !Game1.InInventory
            && !TurnActions.Locked   // multiplayer: not on someone else's turn
            && !InteractionWheel.IsOpen && !CombatView.TargetingOpen && string.IsNullOrEmpty(Game1.StateToSwitchTo)
            && !HiddenByScreen
            && Me.UnconsciousCycles == 0 && Me.HoldCycles == 0;                 // can't act anyway

        public static bool HiddenByScreen =>
            Game1.IsInGui || Game1.ItemPickupGuiLines.Count > 0 || Game1.InInventory || Keyboard.GetState().IsKeyDown(Keys.Tab) || Game1.CombatLensShown;

        // update
        // Test harness: when set, these stand in for the real mouse
        public static Point? DebugMouse;
        public static bool DebugDown;
        public static IEnumerable<(string Kind, Vector2 Center)> DebugButtons => _btns.Select(b => (b.Kind, b.C));
        public static IEnumerable<Vector2> DebugSpellNodes => _nodes.Select(n => n.Pos);
        // Test: the buttons on screen now (kind, name, where to click)
        public static IReadOnlyList<(string Kind, string Name, Point Center)> PlayButtons => _btns.Where(b => b.Live && b.Alpha > 0.9f).Select(b => (b.Kind, b.Name, new Point((int)b.C.X, (int)b.C.Y))).ToList();
        public static Rectangle PlayCastButton => _active == null ? Rectangle.Empty : CastButton;
        public static IEnumerable<(string Label, Vector2 Pos)> DebugWheel => _nodes.Select(n => (n.Label, n.Pos));
        public static IEnumerable<Rectangle> DebugSkillRows => _skillRows.Select(r => r.R);
        public static Point? DebugCastButton => _active != null && _mode == Mode.Spell ? CastButton.Center : null;
        public static Point? DebugObjectsToggle => _active != null && _mode == Mode.Spell ? ObjectsToggle.Center : null;
        public static Point? DebugPartPoint(Architect a, string partType)
        {
            bool self = a == Me;
            var pieces = BodyMap.Build(a);
            Vector2 tl; float px;
            if (self)
            {
                tl = SelfTL;
                px = SelfPx;
            }
            else
            {
                var mp = _maps.FirstOrDefault(x => x.A == a);
                if (mp.A == null)
                {
                    return null;
                }
                tl = mp.TL;
                px = MapPx;
            }
            for (int gy = 0; gy < BodyMap.Grid; gy++)
                for (int gx = 0; gx < BodyMap.Grid; gx++)
                {
                    var p = BodyMap.HitTest(pieces, tl, px, new Point((int)(tl.X + (gx + .5f) * px), (int)(tl.Y + (gy + .5f) * px)));
                    if (p?.Part?.Type == partType)
                    {
                        return new Point((int)(tl.X + (gx + .5f) * px), (int)(tl.Y + (gy + .5f) * px));
                    }
                }
            return null;
        }

        public static void Update(Game1 game, Point m)
        {
            if (DebugMouse.HasValue)
            {
                m = DebugMouse.Value;
            }
            bool down = DebugMouse.HasValue ? DebugDown : Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool pressed = down && !_lastDown, released = !down && _lastDown;
            _lastDown = down;

            if (!CanAct)
            {
                if (_mode != Mode.None)
                {
                    Cancel();
                }
                _btns.Clear(); _bottomTarget = 0;
                // Tab and popups hide the bar at once; otherwise (end of turn, ...) it fades out
                if (HiddenByScreen)
                {
                    _shown.Clear();
                    _bottomShown = 0;
                }
                Animate();
                return;
            }
            BuildButtons();
            Animate();
            _t += 1 / 60f;

            if (_mode != Mode.None && game.KeysNewlyPressed.Contains(Keys.Escape))
            {
                game.KeysNewlyPressed.Remove(Keys.Escape);
                Cancel(); Swallow(true); return;
            }

            // the skill wheel stays open until something is picked
            if (_mode == Mode.Skill)
            {
                if (pressed)
                {
                    var pick = _skillRows.FirstOrDefault(r => r.R.Contains(m));
                    Cancel();
                    if (pick.Skill != null)
                    {
                        Game1.RunCommandWithSubjects("use_skill", new List<Entity> { pick.Skill });
                        Swallow(true);
                        return;
                    }
                    // otherwise fall through: the press may land on another button
                }
                else
                {
                    Swallow(false);
                    return;
                }
            }

            // the spell wheel stays open after a click: click a spell, click targets, then Cast
            if (_mode == Mode.Spell && _spellSticky)
            {
                bool rightPressed = Game1.currentMouseState.RightButton == ButtonState.Pressed && Game1.previousMouseState.RightButton == ButtonState.Released;
                Track(m);
                if (rightPressed)
                {
                    Cancel();
                    SwallowRight();
                    return;
                }
                if (pressed)
                {
                    SpellClick(m);
                }
                Swallow(true);
                return;
            }

            if (_mode == Mode.None)
            {
                if (!pressed)
                {
                    return;
                }
                var b = _btns.FirstOrDefault(x => Over(x, m));
                if (b == null)
                {
                    return;
                }
                Begin(b, m);
                Swallow(true);
                return;
            }

            // holding: track what's under the cursor
            if (down)
            {
                Track(m);
                Swallow(true);
                return;
            }

            if (released)
            {
                Finish(m);
                Swallow(true);
            }
        }

        static void Begin(Btn b, Point m)
        {
            _active = b; _pressAt = m; _t = 0;
            switch (b.Kind)
            {
                case "strike": _mode = Mode.Strike; break;
                case "approach": _mode = Mode.Approach; break;
                case "spell": _mode = Mode.Spell; _sel = null; LayoutWheel(_spells.Select(x => ((object)x, NameOf(x))).ToList()); break;
                case "ability": _mode = Mode.Ability; _sel = null; LayoutWheel(_abilities.Select(x => ((object)x, Pretty(x))).ToList()); break;
                case "retract": _mode = Mode.Retract; break;
                case "skill": _mode = Mode.Skill; LayoutSkills(); break;
                default: _mode = Mode.Click; break;
            }
            Track(m);
        }

        static void Cancel()
        {
            _spellSticky = false; _hoverNode = null;
            _mode = Mode.None; _active = null; _hoverTarget = null; _hoverPiece = null; _hoverOwner = null; _sel = null;
            _spellTargets.Clear(); _abilityTargets = null;
        }

        static bool IsClick(Point m) => _active != null && Over(_active, m) && Vector2.Distance(m.ToVector2(), _pressAt.ToVector2()) < 24;

        // hover tracking
        static Entity _hoverTarget;
        static BodyMap.Piece _hoverPiece;
        static Architect _hoverOwner;
        static readonly List<(Architect A, List<BodyMap.Piece> Pieces, Vector2 TL, bool InRange)> _maps = new();
        const float MapPx = 5f;                 // screen pixels per diagram cell over a target's head
        const float SelfPx = 8f;                // your own, bigger diagram for retract

        static int OverlayTop => (Bottom > 0 ? Bottom : RowY + Size / 2) + (CombatView.Engaged ? 8 + 20 + 56 + 14 : 10);
        static Vector2 SelfTL => new Vector2(1280 - BodyMap.Grid * SelfPx / 2, OverlayTop + 60);

        static int Reach(Entity with)
        {
            if (with is not Object o)
            {
                return 0;
            }
            return o.WeaponMaximumRange + (Me.Invocations.Contains("slashing") ? 2 : 0);
        }

        static void Track(Point m)
        {
            _hoverTarget = null; _hoverPiece = null; _hoverOwner = null;
            if (_mode == Mode.Strike && Blind)
            {
                // blind: no aiming, one box per target (BlindBoxes)
                foreach (var (r, a) in BlindBoxes())
                {
                    if (r.Contains(m))
                    {
                        _hoverTarget = a;
                    }
                }
            }
            else if (_mode == Mode.Strike)
            {
                BuildMaps();
                foreach (var (a, pieces, tl, inRange) in _maps)
                {
                    if (!inRange)
                    {
                        continue;
                    }
                    var p = BodyMap.HitTest(pieces, tl, MapPx, m);
                    if (p != null)
                    {
                        _hoverPiece = p;
                        _hoverOwner = a;
                    }
                }
            }
            else if (_mode == Mode.Approach)
            {
                _hoverTarget = TargetAt(m, architectsOnly: true, allowSelf: false);
            }
            else if (_mode == Mode.Spell || _mode == Mode.Ability)
            {
                _hoverNode = null;
                foreach (var (key, _, pos) in _nodes)
                    if (Vector2.Distance(m.ToVector2(), pos) < 40)
                    {
                        _hoverNode = key;
                        if (Equals(_sel, key) || _spellSticky)
                        {
                            continue;
                        }
                        // a different spell/ability: start its targets over
                        _sel = key; _spellTargets.Clear();
                        if (_mode == Mode.Ability)
                        {
                            _abilityTargets = AbilityTargets((string)key);
                        }
                    }
                if (_sel == null)
                {
                    return;
                }
                var t = TargetAt(m, architectsOnly: _mode == Mode.Spell && !TargetObjects, allowSelf: true);
                if (_mode == Mode.Ability)
                {
                    if (t != null && _abilityTargets != null && _abilityTargets.Contains(t))
                    {
                        _hoverTarget = t;
                    }
                }
                else
                {
                    _hoverTarget = t;
                }
            }
            else if (_mode == Mode.Retract)
            {
                var pieces = BodyMap.Build(Me);
                var p = BodyMap.HitTest(pieces, SelfTL, SelfPx, m);
                if (p != null && p.Part != null && p.Part.Exposure > 0)
                {
                    _hoverPiece = p;
                    _hoverOwner = Me;
                }
            }
        }

        static bool Blind => Me != null && Me.BlindCycles > 0;

        static List<(Rectangle R, Architect A)> BlindBoxes()
        {
            var list = new List<(Rectangle, Architect)>();
            var me = Me;
            int reach = Reach(_active?.With);
            foreach (var (rect, e) in _scene)
            {
                if (e is not Architect a || a == me || !a.IsAlive || list.Any(x => x.Item2 == a))
                {
                    continue;
                }
                if (CombatView.KnownDistance(me, a) is int d && d > reach)
                {
                    continue;
                }
                var r = rect; r.Inflate(10, 10);
                list.Add((r, a));
            }
            return list;
        }

        static void BuildMaps()
        {
            _maps.Clear();
            var me = Me;
            int reach = Reach(_active?.With);
            foreach (var (rect, e) in _scene)
            {
                if (e is not Architect a || a == me || !a.IsAlive || _maps.Any(x => x.A == a))
                {
                    continue;
                }
                int? d = CombatView.KnownDistance(me, a);
                bool inRange = d == null || d.Value <= reach;
                var tl = new Vector2(rect.Center.X - BodyMap.Grid * MapPx / 2, rect.Y - BodyMap.Grid * MapPx - 26);
                tl.Y = Math.Max(tl.Y, OverlayTop);
                _maps.Add((a, BodyMap.Build(a), tl, inRange));
            }
        }

        static Entity TargetAt(Point m, bool architectsOnly, bool allowSelf)
        {
            for (int i = _scene.Count - 1; i >= 0; i--)
            {
                var (r, e) = _scene[i];
                if (!r.Contains(m) || e == null)
                {
                    continue;
                }
                if (e == Me && !allowSelf)
                {
                    continue;
                }
                if (e is Architect a && a.IsAlive)
                {
                    return a;
                }
                if (!architectsOnly && e is Object)
                {
                    return e;
                }
            }
            return null;
        }

        // release
        static void Finish(Point m)
        {
            if (_mode == Mode.Spell)
            {
                // dragged from a spell onto a target: cast at it straight away
                if (_sel is Entity dragged && _hoverTarget != null && !IsClick(m))
                {
                    var t = _hoverTarget;
                    Cancel();
                    Game1.RunCommandWithSubjects("cast_spell_at_1", new List<Entity> { dragged, t });
                    return;
                }
                // otherwise the wheel stays open for clicking
                _spellSticky = true;
                _hoverTarget = null;
                return;
            }
            var mode = _mode; var b = _active;
            var piece = _hoverPiece; var owner = _hoverOwner; var target = _hoverTarget; var sel = _sel;
            var spellTargets = new List<Entity>(_spellTargets);
            var nodes = new List<(object Key, string Label, Vector2 Pos)>(_nodes);
            bool click = IsClick(m);
            Cancel();
            switch (mode)
            {
                case Mode.Strike:
                    if (target is Architect blindTarget && b?.With != null)
                    {
                        // blind: a basic attack - the part it lands on isn't yours to choose
                        var parts = blindTarget.BodyParts.Where(p => p != null && p.Integrity > 0).ToList();
                        var part = parts.Count > 0 ? parts[Game1.r.Next(parts.Count)] : null;
                        var type = part != null ? TypeSubject(part.Type) : null;
                        if (type != null)
                        {
                            Game1.RunCommandWithSubjects("attack_body_part_with_item", new List<Entity> { blindTarget, type, b.With });
                        }
                    }
                    else if (piece != null && owner != null)
                    {
                        var part = BodyMap.MostExposed(piece);
                        var type = TypeSubject(part.Type);
                        if (type != null)
                        {
                            Game1.RunCommandWithSubjects("attack_body_part_with_item", new List<Entity> { owner, type, b.With });
                        }
                    }
                    else if (click)
                    {
                        var others = Others();
                        if (others.Count == 1)
                        {
                            CombatView.OpenTargeting(others[0]);
                        }
                    }
                    break;
                case Mode.Approach:
                    if (target != null)
                    {
                        Game1.RunCommandWithSubjects("approach_target", new List<Entity> { target });
                    }
                    else if (click)
                    {
                        var others = Others().Where(a => CombatView.KnownDistance(Me, a) != 0).ToList();
                        if (others.Count == 1)
                        {
                            Game1.RunCommandWithSubjects("approach_target", new List<Entity> { others[0] });
                        }
                        else
                        {
                            Game1.StartCommandWithSubject("approach_target", -1, null);
                        }
                    }
                    break;
                case Mode.Spell:
                    // a drag that ends on a target casts at it; handled before Cancel (see the top of Finish)
                    break;
                case Mode.Ability:
                    if (sel is string id && Game1.RecognizedCommands.TryGetValue(id, out var cmd))
                    {
                        int subjects = cmd.Item2.Count;
                        bool onNode = nodes.Any(n => Equals(n.Key, id) && Vector2.Distance(m.ToVector2(), n.Pos) < 40);
                        if (target != null && subjects >= 1)
                        {
                            if (subjects == 1)
                            {
                                Game1.RunCommandWithSubjects(id, new List<Entity> { target });
                            }
                            else
                            {
                                Game1.StartCommandWithSubject(id, 0, target); // the rest of its subjects through the normal picker
                            }
                        }
                        else if (onNode)
                        {
                            if (subjects == 0)
                            {
                                Game1.RunCommandWithSubjects(id, new List<Entity>());
                            }
                            else
                            {
                                Game1.StartCommandWithSubject(id, -1, null); // its subject isn't something in the scene
                            }
                        }
                    }
                    break;
                case Mode.Retract:
                    if (piece?.Part != null)
                    {
                        var type = TypeSubject(piece.Part.Type);
                        if (type != null)
                        {
                            Game1.RunCommandWithSubjects("retract", new List<Entity> { type });
                        }
                    }
                    break;
                case Mode.Click:
                    if (click && b?.Kind == "reposition")
                    {
                        Game1.RunCommandWithSubjects("reposition", new List<Entity>());
                    }
                    if (click && b?.Kind == "standup")
                    {
                        Game1.RunCommandWithSubjects("stand_up", new List<Entity>());
                    }
                    break;
            }
        }

        static Entity TypeSubject(string type)
        {
            Game1.AllSubjects = Game1.CollectAllSubjects(Me, "none");
            return Game1.AllSubjects.FirstOrDefault(e => e.Metadata == type) ?? (type != null ? Entity.Transient(type) : null);
        }

        static void Swallow(bool hard)
        {
            // keep this press (and its release) away from the panels underneath
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            var p = Game1.previousMouseState;
            Game1.previousMouseState = new MouseState(p.X, p.Y, p.ScrollWheelValue, ButtonState.Released, p.MiddleButton, p.RightButton, p.XButton1, p.XButton2);
        }

        // spell and skill wheels
        // the radial wheel shared by spells (Entity keys) and abilities (command id keys)
        static readonly List<(object Key, string Label, Vector2 Pos)> _nodes = new();
        static object _sel;
        const int MaxSpellTargets = 5;
        static readonly List<Entity> _spellTargets = new();
        static bool _spellSticky;
        static object _hoverNode;
        public static bool TargetObjects;

        static Rectangle CastButton => new Rectangle((int)_active.C.X - 250, WheelBottom, 240, 46);
        static Rectangle ObjectsToggle => new Rectangle((int)_active.C.X + 10, WheelBottom, 240, 46);
        static int WheelBottom => _nodes.Count == 0 ? (int)_active.C.Y + 120 : (int)_nodes.Max(n => n.Pos.Y) + 80;

        static void SpellClick(Point m)
        {
            if (ObjectsToggle.Contains(m))
            {
                TargetObjects = !TargetObjects;
                if (!TargetObjects)
                {
                    _spellTargets.RemoveAll(t => t is not Architect);
                }
                return;
            }
            if (CastButton.Contains(m))
            {
                if (_sel is Entity spell && _spellTargets.Count > 0)
                {
                    var subjects = new List<Entity> { spell };
                    subjects.AddRange(_spellTargets);
                    int n = _spellTargets.Count;
                    Cancel();
                    Game1.RunCommandWithSubjects("cast_spell_at_" + n, subjects);
                }
                return;
            }
            if (_hoverNode != null)
            {
                if (!Equals(_sel, _hoverNode))
                {
                    _sel = _hoverNode;
                    _spellTargets.Clear();
                }
                return;
            }
            if (_active != null && Over(_active, m))
            {
                Cancel();
                return;
            } // the spell button again closes it
            if (_sel != null && _hoverTarget != null)
            {
                if (_spellTargets.Contains(_hoverTarget))
                {
                    _spellTargets.Remove(_hoverTarget);
                }
                else if (_spellTargets.Count < MaxSpellTargets)
                {
                    _spellTargets.Add(_hoverTarget);
                }
            }
        }

        static void SwallowRight()
        {
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, ButtonState.Released, c.XButton1, c.XButton2);
            var p = Game1.previousMouseState;
            Game1.previousMouseState = new MouseState(p.X, p.Y, p.ScrollWheelValue, ButtonState.Released, p.MiddleButton, ButtonState.Pressed, p.XButton1, p.XButton2);
        }
        static HashSet<Entity> _abilityTargets;     // what the selected ability's first subject can be

        static string Pretty(string id)
        {
            string s = id.Replace('_', ' ');
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        static HashSet<Entity> AbilityTargets(string id)
        {
            if (!Game1.RecognizedCommands.TryGetValue(id, out var cmd) || cmd.Item2.Count == 0 || string.IsNullOrEmpty(cmd.Item2[0]))
            {
                return null;
            }
            Game1.AllSubjects = Game1.CollectAllSubjects(Me, "none");
            var ok = new HashSet<Entity>(SubjectList(cmd.Item2[0]));
            var inScene = new HashSet<Entity>(_scene.Select(x => x.Entity).Where(e => e != null && ok.Contains(e)));
            return inScene.Count > 0 ? inScene : null;
        }

        static bool AbilityTargeted(string id) => Game1.RecognizedCommands.TryGetValue(id, out var cmd) && cmd.Item2.Count > 0;
        static readonly List<(Entity Skill, Rectangle R)> _skillRows = new();

        static void LayoutWheel(List<(object Key, string Label)> items)
        {
            _nodes.Clear();
            if (_active == null)
            {
                return;
            }
            int n = Math.Min(items.Count, 16);
            // one arc below the button; past eight, a second, wider arc so the names don't collide
            for (int i = 0; i < n; i++)
            {
                int ring = n > 8 ? i % 2 : 0;
                int inRing = n > 8 ? (ring == 0 ? (n + 1) / 2 : n / 2) : n;
                int k = n > 8 ? i / 2 : i;
                float radius = 170 + Math.Min(n, 8) * 14 + ring * 120;
                float ang = MathHelper.Pi * (inRing == 1 ? 0.5f : 0.16f + 0.68f * k / (inRing - 1));
                _nodes.Add((items[i].Key, items[i].Label, _active.C + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * radius));
            }
        }

        static void LayoutSkills()
        {
            _skillRows.Clear();
            if (_active == null)
            {
                return;
            }
            int w = 300, h = 40;
            int x = (int)_active.C.X - w / 2, y = (int)_active.C.Y + Size / 2 + 40;
            foreach (var s in _skills.Take(12))
            {
                _skillRows.Add((s, new Rectangle(x, y, w, h - 4)));
                y += h;
            }
        }

        // drawing
        public static void Draw(SpriteBatch sb)
        {
            _scene.Clear();
            _scene.AddRange(InteractionWheel.SceneHitboxes);
            if (_shown.Count == 0)
            {
                return;
            }
            if (!CanAct)
            {
                DrawButtons(sb, InteractionWheel.Mouse);
                return;
            } // only the fading-out row
            var m = DebugMouse ?? InteractionWheel.Mouse;
            var font = UITheme.Small;

            // overlays under the buttons
            if (_mode == Mode.Strike && Blind)
            {
                foreach (var (r, a) in BlindBoxes())
                {
                    bool hov = a == _hoverTarget;
                    UITheme.Fill(sb, r, (hov ? UITheme.Accent * 0.25f : Color.Black * 0.25f));
                    var edge = hov ? UITheme.Accent : Color.White * 0.8f;
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, r.Width, 3), edge); UITheme.Fill(sb, new Rectangle(r.X, r.Bottom - 3, r.Width, 3), edge);
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, 3, r.Height), edge); UITheme.Fill(sb, new Rectangle(r.Right - 3, r.Y, 3, r.Height), edge);
                    string s = Loc.T("action_bar.blind_basic_only");
                    var ss = font.MeasureString(Loc.Show(s));
                    var lp = new Vector2(r.Center.X - ss.X / 2, Math.Max(OverlayTop, r.Y - ss.Y - 6));
                    UITheme.Fill(sb, new Rectangle((int)lp.X - 6, (int)lp.Y - 2, (int)ss.X + 12, (int)ss.Y + 4), Color.Black * 0.7f);
                    sb.DrawString(font, Loc.Show(s), lp, UITheme.Text);
                }
            }
            else if (_mode == Mode.Strike)
            {
                if (_maps.Count == 0)
                {
                    BuildMaps();
                }
                foreach (var (a, pieces, tl, inRange) in _maps)
                {
                    float flash = Math.Max(0f, 1f - _t * 5f);
                    BodyMap.Draw(sb, pieces, tl, MapPx, a == _hoverOwner ? _hoverPiece : null, inRange ? 1f : 0.5f, inRange ? null : _ => true);
                    if (flash > 0)
                    {
                        UITheme.Diamond(sb, tl + new Vector2(BodyMap.Grid * MapPx / 2), BodyMap.Grid * MapPx * 1.25f, Color.White * (0.5f * flash));
                    }
                    if (!inRange)
                    {
                        string s = Loc.T("action_bar.out_of_reach");
                        var ss = font.MeasureString(Loc.Show(s));
                        sb.DrawString(font, Loc.Show(s), tl + new Vector2(BodyMap.Grid * MapPx / 2 - ss.X / 2, BodyMap.Grid * MapPx + 4), UITheme.TextMuted);
                    }
                }
                if (_hoverPiece != null && _hoverOwner != null)
                {
                    Label(sb, Loc.T("action_bar.exposed", ("label", _hoverPiece.Label), ("value", (int)(Math.Round(BodyMap.MostExposed(_hoverPiece).Exposure / 10.0) * 10))), new Vector2(m.X, m.Y + 34));
                }
            }
            else if (_mode == Mode.Retract)
            {
                var pieces = BodyMap.Build(Me);
                var tl = SelfTL;
                float size = BodyMap.Grid * SelfPx;
                UITheme.Panel(sb, new Rectangle((int)tl.X - 40, (int)tl.Y - 50, (int)size + 80, (int)size + 90), Loc.En("action_bar.retract"), true, UITheme.Edge);
                BodyMap.Draw(sb, pieces, tl, SelfPx, _hoverPiece, 1f, p => p.Part == null || p.Part.Exposure <= 0);
                if (_hoverPiece != null)
                {
                    Label(sb, Loc.T("action_bar.pull_back_your", ("label", _hoverPiece.Label)), new Vector2(m.X, m.Y + 34));
                }
            }
            else if (_mode == Mode.Spell || _mode == Mode.Ability)
            {
                bool spells = _mode == Mode.Spell;
                Color hue = spells ? UITheme.Arcane : UITheme.Accent;
                if (_nodes.Count > 0)
                {
                    float r = _nodes.Max(n => Vector2.Distance(n.Pos, _active.C)) + 80;
                    UITheme.Diamond(sb, _active.C + new Vector2(0, r * 0.45f), r * 2.2f, r * 1.5f, Color.Black * 0.55f);
                }
                foreach (var (key, label, pos) in _nodes)
                {
                    bool sel = Equals(key, _sel) || (spells && _spellSticky && Equals(key, _hoverNode));
                    UITheme.Line(sb, _active.C, pos, UITheme.EdgeDim * 0.6f, 2f);
                    UITheme.Diamond(sb, pos, sel ? 66 : 56, UITheme.PanelFillSolid * 0.95f);
                    UITheme.Ring(sb, pos, sel ? 72 : 60, sel ? hue : UITheme.Edge);
                    if (_icons != null)
                    {
                        sb.Draw(_icons, new Rectangle((int)pos.X - 18, (int)pos.Y - 18, 36, 36), Icon(spells ? "spell" : "ability"), sel ? hue : Color.White);
                    }
                    string name = label;
                    if (!spells && !AbilityTargeted((string)key))
                    {
                        name += Loc.T("action_bar.no_target");
                    }
                    var ns = font.MeasureString(Loc.Show(name));
                    var lp = new Vector2(pos.X - ns.X / 2, pos.Y + 38);
                    UITheme.Fill(sb, new Rectangle((int)lp.X - 6, (int)lp.Y - 2, (int)ns.X + 12, (int)ns.Y + 4), Color.Black * 0.7f);
                    sb.DrawString(font, Loc.Show(name), lp, sel ? UITheme.Text : UITheme.TextMuted);
                }
                if (spells)
                {
                    // chosen targets, numbered in order
                    for (int i = 0; i < _spellTargets.Count; i++)
                        foreach (var (r, e) in _scene)
                            if (e == _spellTargets[i])
                            {
                                UITheme.Ring(sb, r.Center.ToVector2(), Math.Min(r.Width, r.Height) * 0.8f, UITheme.Arcane);
                                var bp = new Vector2(r.Center.X, r.Y - 16);
                                UITheme.Diamond(sb, bp, 34, UITheme.Arcane);
                                string num = (i + 1).ToString();
                                var nsz = font.MeasureString(Loc.Show(num));
                                sb.DrawString(font, Loc.Show(num), bp - nsz / 2 + new Vector2(0, 2), Color.Black);
                                break;
                            }
                    string selName = _sel is Entity se ? NameOf(se) : null;
                    if (!_spellSticky)
                    {
                        if (_sel == null)
                        {
                            Label(sb, Loc.T("action_bar.move_onto_a_spell_or_just"), new Vector2(m.X, m.Y + 34));
                        }
                        else
                        {
                            Label(sb, Loc.T("action_bar.let_go_on_a_target_to", ("sel_name", selName)), new Vector2(m.X, m.Y + 34));
                        }
                    }
                    else
                    {
                        // Cast button and the objects switch, under the wheel
                        bool ready = _sel != null && _spellTargets.Count > 0;
                        var cb = CastButton; var ot = ObjectsToggle;
                        UITheme.Panel(sb, cb, null, false, ready ? UITheme.Arcane : UITheme.EdgeDim, ready && cb.Contains(m) ? new Color(48, 30, 70, 245) : new Color(12, 12, 18, 235));
                        string ct = (ready ? Loc.T("action_bar.cast_at", ("spell_targets_count", _spellTargets.Count)) : (_sel == null ? Loc.T("action_bar.pick_a_spell") : Loc.T("action_bar.pick_targets")));
                        var cts = font.MeasureString(Loc.Show(ct));
                        sb.DrawString(font, Loc.Show(ct), new Vector2(cb.Center.X - cts.X / 2, cb.Center.Y - cts.Y / 2 + 2), ready ? UITheme.Text : UITheme.TextFaint);
                        UITheme.Panel(sb, ot, null, false, TargetObjects ? UITheme.Accent : UITheme.EdgeDim, ot.Contains(m) ? new Color(28, 26, 40, 245) : new Color(12, 12, 18, 235));
                        UITheme.Diamond(sb, new Vector2(ot.X + 22, ot.Center.Y), 16, TargetObjects ? UITheme.Accent : UITheme.EdgeDim * 0.6f);
                        sb.DrawString(font, Loc.T("action_bar.objects", ("choice", (TargetObjects ? Loc.T("action_bar.on") : Loc.T("action_bar.off")))), new Vector2(ot.X + 40, ot.Center.Y - font.LineSpacing / 2f + 2), TargetObjects ? UITheme.Text : UITheme.TextMuted);
                        string hint = (_sel == null ? Loc.T("action_bar.click_a_spell") : (_spellTargets.Count == 0 ? Loc.T("action_bar.click_who_to_cast_at_up", ("sel_name", selName)) : Loc.T("action_bar.click_more_targets_click_one_again")));
                        Label(sb, Loc.T("action_bar.right_click_esc_close", ("hint", hint)), new Vector2(_active.C.X, cb.Bottom + 10));
                    }
                }
                else
                {
                    string id = _sel as string;
                    if (id == null)
                    {
                        Label(sb, Loc.T("action_bar.move_onto_an_ability_keep_holding"), new Vector2(m.X, m.Y + 34));
                    }
                    else if (!AbilityTargeted(id))
                    {
                        Label(sb, Loc.T("action_bar.let_go_here_to_use", ("pretty", Pretty(id))), new Vector2(m.X, m.Y + 34));
                    }
                    else if (_abilityTargets == null)
                    {
                        Label(sb, Loc.T("action_bar.let_go_here_to_choose_what", ("pretty", Pretty(id))), new Vector2(m.X, m.Y + 34));
                    }
                    else
                    {
                        Label(sb, (_hoverTarget != null ? Pretty(id) + ": " + NameOf(_hoverTarget) : Loc.T("action_bar.move_onto_a_target")), new Vector2(m.X, m.Y + 34));
                    }
                    if (_abilityTargets != null)
                    {
                        foreach (var (r, e) in _scene)
                            if (_abilityTargets.Contains(e) && e != _hoverTarget)
                            {
                                UITheme.Ring(sb, r.Center.ToVector2(), Math.Max(r.Width, r.Height) * 1.05f, UITheme.Accent * 0.35f);
                            }
                    }
                }
            }
            else if (_mode == Mode.Skill)
            {
                if (_skillRows.Count > 0)
                {
                    var bounds = _skillRows.Aggregate(_skillRows[0].R, (acc, r) => Rectangle.Union(acc, r.R));
                    bounds.Inflate(14, 14); bounds.Y -= 22; bounds.Height += 22;
                    UITheme.Panel(sb, bounds, Loc.En("action_bar.skills"), true, UITheme.Edge);
                    foreach (var (s, r) in _skillRows)
                    {
                        bool hov = r.Contains(m);
                        if (hov)
                        {
                            UITheme.Fill(sb, r, UITheme.AccentDim * 0.55f);
                        }
                        UITheme.Diamond(sb, new Vector2(r.X + 16, r.Center.Y), 10, hov ? UITheme.Accent : UITheme.EdgeDim);
                        sb.DrawString(font, Loc.Show(NameOf(s)), new Vector2(r.X + 32, r.Y + (r.Height - font.LineSpacing) / 2f + 2), hov ? UITheme.Text : UITheme.Text * 0.85f);
                    }
                }
            }

            if (_hoverTarget != null)
            {
                foreach (var (r, e) in _scene)
                    if (e == _hoverTarget)
                    {
                        UITheme.Ring(sb, r.Center.ToVector2(), Math.Min(r.Width, r.Height) * 0.9f, Color.White * 0.8f);
                        break;
                    }
            }

            DrawButtons(sb, m);

            // dashed line and arrow while dragging
            if (_active != null && (_mode == Mode.Strike || _mode == Mode.Approach || _mode == Mode.Retract
                                    || (_mode == Mode.Spell && _sel != null && !_spellSticky) || (_mode == Mode.Ability && _sel is string aid && AbilityTargeted(aid) && _abilityTargets != null)))
            {
                Vector2 from = _active.C, to = m.ToVector2();
                if (_mode == Mode.Spell || _mode == Mode.Ability)
                {
                    from = _nodes.FirstOrDefault(n => Equals(n.Key, _sel)).Pos;
                }
                if (_mode == Mode.Spell)
                {
                    // the line runs through each chosen target in order, then on to the cursor
                    foreach (var t in _spellTargets)
                        foreach (var (r, e) in _scene)
                            if (e == t)
                            {
                                Dashed(sb, from, r.Center.ToVector2(), 0);
                                from = r.Center.ToVector2();
                                break;
                            }
                }
                Dashed(sb, from, to);
                var d = to - from;
                if (d.LengthSquared() > 1)
                {
                    float ang = (float)Math.Atan2(d.Y, d.X);
                    sb.Draw(_arrow, to, null, Color.White, ang, new Vector2(_arrow.Width - 1, _arrow.Height / 2f), 1f, SpriteEffects.None, 0f);
                }
            }
        }

        static void DrawButtons(SpriteBatch sb, Point m)
        {
            foreach (var b in _shown.Values)
            {
                float al = b.Alpha * b.Alpha * (3 - 2 * b.Alpha);       // smoothstep
                if (al <= 0.01f)
                {
                    continue;
                }
                float sz = Size * (0.86f + 0.14f * al);
                bool hov = b.Live && Over(b, m) && _mode == Mode.None;
                bool act = b == _active;
                UITheme.Diamond(sb, b.C, sz, (act ? new Color(46, 40, 72) : hov ? new Color(28, 26, 40) : new Color(12, 12, 18, 235)) * al);
                UITheme.Ring(sb, b.C, sz, (act ? UITheme.Accent : Color.White) * al);
                if (b.Glow)
                {
                    float pulse = 0.55f + 0.45f * (float)Math.Sin(_t * 6);
                    UITheme.Ring(sb, b.C, sz + 14 + 4 * pulse, new Color(255, 90, 70) * (al * pulse));
                }
                if (b.Glyph == "up")
                {
                    // a chevron pointing up (and a bar under it: the floor you're getting up from)
                    var c = b.C; var col = Color.White * al;
                    UITheme.Line(sb, c + new Vector2(-14, 6), c + new Vector2(0, -10), col, 5f);
                    UITheme.Line(sb, c + new Vector2(14, 6), c + new Vector2(0, -10), col, 5f);
                    UITheme.Line(sb, c + new Vector2(-16, 16), c + new Vector2(16, 16), col * 0.7f, 3f);
                }
                if (b.Glyph == "attack")
                {
                    // an impact burst: the general attack (no fist or foot to show)
                    var c = b.C; var col = Color.White * al;
                    for (int k = 0; k < 4; k++)
                    {
                        float an = MathF.PI / 4 * k;
                        var d = new Vector2(MathF.Cos(an), MathF.Sin(an));
                        UITheme.Line(sb, c - d * 16, c + d * 16, col * (k % 2 == 0 ? 1f : 0.7f), k % 2 == 0 ? 5f : 3f);
                    }
                    UITheme.Diamond(sb, c, 12, new Color(255, 120, 90) * al);
                }
                if (b.Tex != null)
                {
                    int s = b.Tex == _items ? 46 : 42;
                    sb.Draw(b.Tex, new Rectangle((int)b.C.X - s / 2, (int)b.C.Y - s / 2, s, s), b.Src, Color.White * al);
                }
                if (hov)
                {
                    Label(sb, b.Name, new Vector2(b.C.X, b.C.Y + Size / 2 + 6));
                }
            }
        }

        static void Dashed(SpriteBatch sb, Vector2 a, Vector2 b, float stopShort = 14)
        {
            const float dash = 16, gap = 10;
            float len = Vector2.Distance(a, b) - stopShort;   // stop short of the arrow head
            if (len <= 0)
            {
                return;
            }
            var dir = Vector2.Normalize(b - a);
            for (float s = 0; s < len; s += dash + gap)
                UITheme.Line(sb, a + dir * s, a + dir * Math.Min(len, s + dash), Color.White, 3f);
        }

        static void Label(SpriteBatch sb, string text, Vector2 topCenter)
        {
            var font = UITheme.Small;
            var s = font.MeasureString(Loc.Show(text));
            var r = new Rectangle((int)(topCenter.X - s.X / 2 - 10), (int)topCenter.Y, (int)s.X + 20, (int)s.Y + 8);
            r.X = Math.Clamp(r.X, 8, 2552 - r.Width);
            UITheme.Fill(sb, r, Color.Black * 0.8f);
            sb.DrawString(font, Loc.Show(text), new Vector2(r.X + 10, r.Y + 5), UITheme.Text);
        }
    }
}
