using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// Quick combat actions: a centred row of diamond buttons under the Nearby Sentients panel. Each button only shows
    /// while its action is possible, so the row grows and shifts as things become available. Hover shows the name.
    /// Nothing else is replaced: every action here is also reachable through the tabs, the wheel and the command line.
    ///
    ///  - Strike: one button per held weapon, then the least-exposed free hand (fist) and the least-exposed foot.
    ///    Press and hold: every target shows a body diagram over its head; drag onto a part and let go to attack it.
    ///  - Approach: drag onto someone (or click when there's only one) to move closer.
    ///  - Spell: click for the wheel of spells. Click a spell, then click the people to cast it at (numbered, up to
    ///    five; click one again to drop it), then Cast. Objects can only be picked once "Objects" is switched on.
    ///    Holding and dragging still works for a single target: hold, move onto a spell, move onto a target, let go.
    ///  - Skill: click for the wheel of skills not yet used up here; click one to use it.
    ///  - Ability: the abilities tab's list (minus cast / use skill). Hold, move onto one: abilities with no subject
    ///    are used by letting go on them; ones that target something in the scene are dragged onto it; ones whose
    ///    subject isn't in the scene open the normal picker when you let go on them.
    ///  - Reposition: click.
    ///  - Retract: press and hold: your own body diagram appears; let go over the part to pull it back.
    /// While dragging, a dashed line with a small white arrow runs from the button to the cursor.
    /// </summary>
    public static class ActionBar
    {
        /// <summary>Bottom of the bar and its labels (0 while hidden), so the turn-order strip can sit below it.
        /// Eased, so a bar that comes and goes doesn't make the strip jump.</summary>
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
            public string Key => Kind + ":" + (With?.ID.ToString() ?? "");
        }
        // every button currently on screen, including ones fading out; keyed so each keeps its place between frames
        static readonly Dictionary<string, Btn> _shown = new();

        static readonly List<Btn> _btns = new();
        static Texture2D _icons, _items, _arrow;
        static readonly string[] IconOrder = { "approach", "fist", "foot", "spell", "skill", "reposition", "retract", "weapon", "ability" };
        const int IconCell = 16, IconScale = 3;

        const int Size = 76, Gap = 16, RowY = 497;

        enum Mode { None, Strike, Approach, Spell, Ability, Retract, Skill, Click }
        static Mode _mode;
        /// <summary>A spell/skill/strike picker is open (used to stop a click that closes it from also hitting the scene).</summary>
        public static bool Busy => _mode != Mode.None;
        static Btn _active;
        static Point _pressAt;
        static float _t;
        static bool _lastDown;

        // scene hitboxes from the last drawn frame
        static readonly List<(Rectangle Rect, Entity Entity)> _scene = new();

        public static void Init(Game1 game, GraphicsDevice gd)
        {
            try { _icons = Game1.ScaleTexture(gd, game.Content.Load<Texture2D>("gui/actionicons"), IconScale); } catch { _icons = null; }
            _items = Desaturate(gd, Game1.ItemGridTexture);
            _arrow = BuildArrow(gd);
            BodyMap.Init(game, gd);
        }

        static Texture2D Desaturate(GraphicsDevice gd, Texture2D src)
        {
            if (src == null) return null;
            var data = new Color[src.Width * src.Height];
            src.GetData(data);
            for (int i = 0; i < data.Length; i++)
            {
                var c = data[i];
                if (c.A == 0) continue;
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

        /// <summary>A small solid white arrow head pointing right, tip at the right middle.</summary>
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

        // ------------------------------------------------------------------ what's available
        static Architect Me => Game1.MostRecentPartyTurnArchitect;

        static List<Architect> Others()
        {
            var me = Me;
            var list = me.Room != null ? me.Room.Architects : me.Block?.Architects;
            if (list == null) return new List<Architect>();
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
        static List<string> _abilities = new();     // command ids from the abilities tab (minus cast / use skill, which have buttons)
        static int _rebuildIn;

        static void BuildButtons()
        {
            _btns.Clear();
            var me = Me;
            var others = Others();

            if (others.Count > 0)
            {
                // Strike: weapons first, then a free hand, then a foot
                var held = new[] { me.MainHeldObject, me.OffHeldObject }.Where(o => o != null).Distinct().ToList();
                foreach (var w in held)
                {
                    // only offered while someone is actually within this weapon's reach
                    int reach = Reach(w);
                    if (!others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= reach)) continue;
                    var b = new Btn { Kind = "strike", With = w, Name = "Strike with " + NameOf(w) };
                    if (_items != null && Game1.ItemIndex.TryGetValue(w.Type ?? "", out var gp)) { b.Tex = _items; b.Src = new Rectangle(gp.X * 64, gp.Y * 64, 64, 64); }
                    else { b.Tex = _icons; b.Src = Icon("weapon"); }
                    _btns.Add(b);
                }
                var hands = me.BodyParts.Where(p => p?.Type != null && p.Type.Contains("hand") && p.Integrity > 0
                                                    && !(p == me.MainInteractionAppendage && me.MainHeldObject != null)
                                                    && !(p == me.OffInteractionAppendage && me.OffHeldObject != null)).OrderBy(p => p.Exposure).ToList();
                if (hands.Count > 0 && others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= Reach(hands[0]))) _btns.Add(new Btn { Kind = "strike", With = hands[0], Tex = _icons, Src = Icon("fist"), Name = "Strike with your " + hands[0].Type });
                var feet = me.BodyParts.Where(p => p?.Type != null && p.Type.Contains("foot") && p.Integrity > 0).OrderBy(p => p.Exposure).ToList();
                if (feet.Count > 0 && others.Any(a => CombatView.KnownDistance(me, a) is int d && d <= Reach(feet[0]))) _btns.Add(new Btn { Kind = "strike", With = feet[0], Tex = _icons, Src = Icon("foot"), Name = "Kick with your " + feet[0].Type });

                // Approach: anyone not already right next to you
                if (others.Any(a => CombatView.KnownDistance(me, a) != 0))
                    _btns.Add(new Btn { Kind = "approach", Tex = _icons, Src = Icon("approach"), Name = "Approach" });
            }

            if (--_rebuildIn <= 0)
            {
                _rebuildIn = 20;
                _spells = SubjectList("spell");
                _skills = me.SkillsKnown.Where(s => s != null && !me.UsedSkills.Contains(s)).Cast<Entity>().ToList();
                _abilities = Game1.AbilitiesFor(me).Where(a => !a.StartsWith("cast") && a != "use skill")
                                  .Select(a => a.Replace(' ', '_')).Where(id => Game1.RecognizedCommands.ContainsKey(id)).Distinct().ToList();
            }
            if (_spells.Count > 0) _btns.Add(new Btn { Kind = "spell", Tex = _icons, Src = Icon("spell"), Name = "Cast a spell" });
            if (_skills.Count > 0) _btns.Add(new Btn { Kind = "skill", Tex = _icons, Src = Icon("skill"), Name = "Use a skill" });
            if (_abilities.Count > 0) _btns.Add(new Btn { Kind = "ability", Tex = _icons, Src = Icon("ability"), Name = "Use an ability" });
            if (me.BodyParts.Any(p => p != null && p.Exposure > 0))
            {
                _btns.Add(new Btn { Kind = "reposition", Tex = _icons, Src = Icon("reposition"), Name = "Reposition" });
                _btns.Add(new Btn { Kind = "retract", Tex = _icons, Src = Icon("retract"), Name = "Retract" });
            }

            int total = _btns.Count * Size + Math.Max(0, _btns.Count - 1) * Gap;
            float x = 1280 - total / 2f + Size / 2f;
            foreach (var b in _btns) { b.Goal = new Vector2(x, RowY); x += Size + Gap; }
            _bottomTarget = _btns.Count > 0 ? RowY + Size / 2 + 34 : 0;
        }

        /// <summary>
        /// Carries each button over from the last frame so it keeps its fade and position: new ones fade in where they
        /// land, ones that moved slide over, ones no longer available fade out. Quick, but never a pop.
        /// </summary>
        static void Animate()
        {
            foreach (var v in _shown.Values) v.Live = false;
            var fresh = new List<Btn>();
            foreach (var b in _btns)
            {
                if (_shown.TryGetValue(b.Key, out var old))
                {
                    old.Name = b.Name; old.Tex = b.Tex; old.Src = b.Src; old.With = b.With; old.Goal = b.Goal; old.Live = true;
                    fresh.Add(old);
                }
                else { b.C = b.Goal; b.Alpha = 0; b.Live = true; _shown[b.Key] = b; fresh.Add(b); }
            }
            _btns.Clear(); _btns.AddRange(fresh);
            foreach (var k in _shown.Keys.ToList())
            {
                var v = _shown[k];
                v.Alpha = MathHelper.Clamp(v.Alpha + (v.Live ? 0.16f : -0.16f), 0f, 1f);
                v.C = Vector2.Lerp(v.C, v.Goal, 0.28f);
                if (Vector2.DistanceSquared(v.C, v.Goal) < 0.25f) v.C = v.Goal;
                if (!v.Live && v.Alpha <= 0) _shown.Remove(k);
            }
            // the strip below eases too; it only moves back up once the last button has faded
            float goal = _bottomTarget > 0 ? _bottomTarget : (_shown.Count > 0 ? _bottomShown : 0);
            _bottomShown = _bottomShown < 1 && goal > 0 ? goal : MathHelper.Lerp(_bottomShown, goal, 0.25f);
            if (Math.Abs(_bottomShown - goal) < 0.5f) _bottomShown = goal;
        }

        static string NameOf(Entity e)
        {
            try { if (e.ReferredToNames != null && e.ReferredToNames.Count > 0 && !string.IsNullOrEmpty(e.ReferredToNames[0])) return e.ReferredToNames[0]; } catch { }
            return e.Name ?? e.Metadata ?? (e as Object)?.Type ?? "something";
        }

        static bool Over(Btn b, Point m) => Math.Abs(m.X - b.C.X) + Math.Abs(m.Y - b.C.Y) <= Size / 2f + 2;

        static bool CanAct =>
            Game1.GameWorld != null && Me != null && Me.Block != null && Me.IsAlive
            && Game1.GameState == "partyturn" && Game1.CommandBuilderStage == "none" && !Game1.InInventory
            && !InteractionWheel.IsOpen && !CombatView.TargetingOpen && string.IsNullOrEmpty(Game1.StateToSwitchTo)
            && !HiddenByScreen
            && Me.UnconsciousCycles == 0 && Me.HoldCycles == 0;                 // can't act anyway

        /// <summary>A popup (picked-up item, ...) or the Tab character screen is covering the scene.</summary>
        public static bool HiddenByScreen =>
            Game1.IsInGui || Game1.ItemPickupGuiLines.Count > 0 || Game1.InInventory || Keyboard.GetState().IsKeyDown(Keys.Tab);

        // ------------------------------------------------------------------ update
        /// <summary>Test harness: when set, these stand in for the real mouse.</summary>
        public static Point? DebugMouse;
        public static bool DebugDown;
        public static IEnumerable<(string Kind, Vector2 Center)> DebugButtons => _btns.Select(b => (b.Kind, b.C));
        public static IEnumerable<Vector2> DebugSpellNodes => _nodes.Select(n => n.Pos);
        public static IEnumerable<(string Label, Vector2 Pos)> DebugWheel => _nodes.Select(n => (n.Label, n.Pos));
        public static IEnumerable<Rectangle> DebugSkillRows => _skillRows.Select(r => r.R);
        public static Point? DebugCastButton => _active != null && _mode == Mode.Spell ? CastButton.Center : null;
        public static Point? DebugObjectsToggle => _active != null && _mode == Mode.Spell ? ObjectsToggle.Center : null;
        /// <summary>Test harness: the screen point of the given part on a target's (or your own) diagram, if shown.</summary>
        public static Point? DebugPartPoint(Architect a, string partType)
        {
            bool self = a == Me;
            var pieces = BodyMap.Build(a);
            Vector2 tl; float px;
            if (self) { tl = SelfTL; px = SelfPx; }
            else { var mp = _maps.FirstOrDefault(x => x.A == a); if (mp.A == null) return null; tl = mp.TL; px = MapPx; }
            for (int gy = 0; gy < BodyMap.Grid; gy++)
                for (int gx = 0; gx < BodyMap.Grid; gx++)
                {
                    var p = BodyMap.HitTest(pieces, tl, px, new Point((int)(tl.X + (gx + .5f) * px), (int)(tl.Y + (gy + .5f) * px)));
                    if (p?.Part?.Type == partType) return new Point((int)(tl.X + (gx + .5f) * px), (int)(tl.Y + (gy + .5f) * px));
                }
            return null;
        }

        public static void Update(Game1 game, Point m)
        {
            if (DebugMouse.HasValue) m = DebugMouse.Value;
            bool down = DebugMouse.HasValue ? DebugDown : Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool pressed = down && !_lastDown, released = !down && _lastDown;
            _lastDown = down;

            if (!CanAct)
            {
                if (_mode != Mode.None) Cancel();
                _btns.Clear(); _bottomTarget = 0;
                // Tab and popups hide the bar at once; otherwise (end of turn, ...) it fades out
                if (HiddenByScreen) { _shown.Clear(); _bottomShown = 0; }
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
                    if (pick.Skill != null) { Game1.RunCommandWithSubjects("use_skill", new List<Entity> { pick.Skill }); Swallow(true); return; }
                    // otherwise fall through: the press may land on another button
                }
                else { Swallow(false); return; }
            }

            // the spell wheel stays open after a click: click a spell, click targets, then Cast
            if (_mode == Mode.Spell && _spellSticky)
            {
                bool rightPressed = Game1.currentMouseState.RightButton == ButtonState.Pressed && Game1.previousMouseState.RightButton == ButtonState.Released;
                Track(m);
                if (rightPressed) { Cancel(); SwallowRight(); return; }
                if (pressed) SpellClick(m);
                Swallow(true);
                return;
            }

            if (_mode == Mode.None)
            {
                if (!pressed) return;
                var b = _btns.FirstOrDefault(x => Over(x, m));
                if (b == null) return;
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

        // ------------------------------------------------------------------ hover tracking
        static Entity _hoverTarget;
        static BodyMap.Piece _hoverPiece;
        static Architect _hoverOwner;
        static readonly List<(Architect A, List<BodyMap.Piece> Pieces, Vector2 TL, bool InRange)> _maps = new();
        const float MapPx = 5f;                 // screen pixels per diagram cell over a target's head
        const float SelfPx = 8f;                // your own, bigger diagram for retract

        /// <summary>Lowest y the overlays may start at: under the bar, and under the turn-order strip while it shows.</summary>
        static int OverlayTop => (Bottom > 0 ? Bottom : RowY + Size / 2) + (CombatView.Engaged ? 8 + 20 + 56 + 14 : 10);
        static Vector2 SelfTL => new Vector2(1280 - BodyMap.Grid * SelfPx / 2, OverlayTop + 60);

        static int Reach(Entity with)
        {
            if (with is not Object o) return 0;
            return o.WeaponMaximumRange + (Me.Invocations.Contains("slashing") ? 2 : 0);
        }

        static void Track(Point m)
        {
            _hoverTarget = null; _hoverPiece = null; _hoverOwner = null;
            if (_mode == Mode.Strike)
            {
                BuildMaps();
                foreach (var (a, pieces, tl, inRange) in _maps)
                {
                    if (!inRange) continue;
                    var p = BodyMap.HitTest(pieces, tl, MapPx, m);
                    if (p != null) { _hoverPiece = p; _hoverOwner = a; }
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
                        if (Equals(_sel, key) || _spellSticky) continue;
                        // a different spell/ability: start its targets over
                        _sel = key; _spellTargets.Clear();
                        if (_mode == Mode.Ability) _abilityTargets = AbilityTargets((string)key);
                    }
                if (_sel == null) return;
                var t = TargetAt(m, architectsOnly: _mode == Mode.Spell && !TargetObjects, allowSelf: true);
                if (_mode == Mode.Ability)
                {
                    if (t != null && _abilityTargets != null && _abilityTargets.Contains(t)) _hoverTarget = t;
                }
                else _hoverTarget = t;
            }
            else if (_mode == Mode.Retract)
            {
                var pieces = BodyMap.Build(Me);
                var p = BodyMap.HitTest(pieces, SelfTL, SelfPx, m);
                if (p != null && p.Part != null && p.Part.Exposure > 0) { _hoverPiece = p; _hoverOwner = Me; }
            }
        }

        static void BuildMaps()
        {
            _maps.Clear();
            var me = Me;
            int reach = Reach(_active?.With);
            foreach (var (rect, e) in _scene)
            {
                if (e is not Architect a || a == me || !a.IsAlive || _maps.Any(x => x.A == a)) continue;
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
                if (!r.Contains(m) || e == null) continue;
                if (e == Me && !allowSelf) continue;
                if (e is Architect a && a.IsAlive) return a;
                if (!architectsOnly && e is Object) return e;
            }
            return null;
        }

        // ------------------------------------------------------------------ release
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
                // otherwise the wheel stays open for clicking (a click on the button, or letting go on a spell)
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
                    if (piece != null && owner != null)
                    {
                        var part = piece.Group != null ? piece.Group.Where(t => t.Integrity > 0).OrderByDescending(t => t.Exposure).FirstOrDefault() ?? piece.Part : piece.Part;
                        var type = TypeSubject(part.Type);
                        if (type != null) Game1.RunCommandWithSubjects("attack_body_part_with_item", new List<Entity> { owner, type, b.With });
                    }
                    else if (click)
                    {
                        var others = Others();
                        if (others.Count == 1) CombatView.OpenTargeting(others[0]);
                    }
                    break;
                case Mode.Approach:
                    if (target != null) Game1.RunCommandWithSubjects("approach_target", new List<Entity> { target });
                    else if (click)
                    {
                        var others = Others().Where(a => CombatView.KnownDistance(Me, a) != 0).ToList();
                        if (others.Count == 1) Game1.RunCommandWithSubjects("approach_target", new List<Entity> { others[0] });
                        else Game1.StartCommandWithSubject("approach_target", -1, null);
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
                            if (subjects == 1) Game1.RunCommandWithSubjects(id, new List<Entity> { target });
                            else Game1.StartCommandWithSubject(id, 0, target);      // the rest of its subjects through the normal picker
                        }
                        else if (onNode)
                        {
                            if (subjects == 0) Game1.RunCommandWithSubjects(id, new List<Entity>());
                            else Game1.StartCommandWithSubject(id, -1, null);       // its subject isn't something in the scene
                        }
                    }
                    break;
                case Mode.Retract:
                    if (piece?.Part != null)
                    {
                        var type = TypeSubject(piece.Part.Type);
                        if (type != null) Game1.RunCommandWithSubjects("retract", new List<Entity> { type });
                    }
                    break;
                case Mode.Click:
                    if (click && b?.Kind == "reposition") Game1.RunCommandWithSubjects("reposition", new List<Entity>());
                    break;
            }
        }

        /// <summary>The subject entity the command builder uses for a body part type (its Metadata is the type).</summary>
        static Entity TypeSubject(string type)
        {
            Game1.AllSubjects = Game1.CollectAllSubjects(Me, "none");
            return Game1.AllSubjects.FirstOrDefault(e => e.Metadata == type);
        }

        static void Swallow(bool hard)
        {
            // keep this press (and its release) away from the panels underneath
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            var p = Game1.previousMouseState;
            Game1.previousMouseState = new MouseState(p.X, p.Y, p.ScrollWheelValue, ButtonState.Released, p.MiddleButton, p.RightButton, p.XButton1, p.XButton2);
        }

        // ------------------------------------------------------------------ spell and skill wheels
        // the radial wheel shared by spells (Entity keys) and abilities (command id keys)
        static readonly List<(object Key, string Label, Vector2 Pos)> _nodes = new();
        static object _sel;
        const int MaxSpellTargets = 5;
        static readonly List<Entity> _spellTargets = new();
        static bool _spellSticky;
        static object _hoverNode;
        /// <summary>Whether objects can be picked as spell targets. Off by default so a click meant for a person
        /// standing in front of a table doesn't land on the table.</summary>
        public static bool TargetObjects;

        static Rectangle CastButton => new Rectangle((int)_active.C.X - 250, WheelBottom, 240, 46);
        static Rectangle ObjectsToggle => new Rectangle((int)_active.C.X + 10, WheelBottom, 240, 46);
        static int WheelBottom => _nodes.Count == 0 ? (int)_active.C.Y + 120 : (int)_nodes.Max(n => n.Pos.Y) + 80;

        static void SpellClick(Point m)
        {
            if (ObjectsToggle.Contains(m))
            {
                TargetObjects = !TargetObjects;
                if (!TargetObjects) _spellTargets.RemoveAll(t => t is not Architect);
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
                if (!Equals(_sel, _hoverNode)) { _sel = _hoverNode; _spellTargets.Clear(); }
                return;
            }
            if (_active != null && Over(_active, m)) { Cancel(); return; }      // the spell button again closes it
            if (_sel != null && _hoverTarget != null)
            {
                if (_spellTargets.Contains(_hoverTarget)) _spellTargets.Remove(_hoverTarget);
                else if (_spellTargets.Count < MaxSpellTargets) _spellTargets.Add(_hoverTarget);
            }
        }

        static void SwallowRight()
        {
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, ButtonState.Released, c.XButton1, c.XButton2);
            var p = Game1.previousMouseState;
            Game1.previousMouseState = new MouseState(p.X, p.Y, p.ScrollWheelValue, ButtonState.Released, p.MiddleButton, ButtonState.Pressed, p.XButton1, p.XButton2);
        }
        static HashSet<Entity> _abilityTargets;     // what the selected ability's first subject can be, among things in the scene

        static string Pretty(string id)
        {
            string s = id.Replace('_', ' ');
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        /// <summary>The scene things the ability's first subject accepts, or null if it takes none or nothing in the scene fits.</summary>
        static HashSet<Entity> AbilityTargets(string id)
        {
            if (!Game1.RecognizedCommands.TryGetValue(id, out var cmd) || cmd.Item2.Count == 0 || string.IsNullOrEmpty(cmd.Item2[0])) return null;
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
            if (_active == null) return;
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
            if (_active == null) return;
            int w = 300, h = 40;
            int x = (int)_active.C.X - w / 2, y = (int)_active.C.Y + Size / 2 + 40;
            foreach (var s in _skills.Take(12))
            {
                _skillRows.Add((s, new Rectangle(x, y, w, h - 4)));
                y += h;
            }
        }

        // ------------------------------------------------------------------ drawing
        /// <summary>Called near the end of Game1.Draw, after the scene has filled InteractionWheel.SceneHitboxes.</summary>
        public static void Draw(SpriteBatch sb)
        {
            _scene.Clear();
            _scene.AddRange(InteractionWheel.SceneHitboxes);
            if (_shown.Count == 0) return;
            if (!CanAct) { DrawButtons(sb, InteractionWheel.Mouse); return; }   // only the fading-out row
            var m = DebugMouse ?? InteractionWheel.Mouse;
            var font = UITheme.Small;

            // overlays under the buttons
            if (_mode == Mode.Strike)
            {
                if (_maps.Count == 0) BuildMaps();
                foreach (var (a, pieces, tl, inRange) in _maps)
                {
                    float flash = Math.Max(0f, 1f - _t * 5f);
                    BodyMap.Draw(sb, pieces, tl, MapPx, a == _hoverOwner ? _hoverPiece : null, inRange ? 1f : 0.5f, inRange ? null : _ => true);
                    if (flash > 0) UITheme.Diamond(sb, tl + new Vector2(BodyMap.Grid * MapPx / 2), BodyMap.Grid * MapPx * 1.25f, Color.White * (0.5f * flash));
                    if (!inRange)
                    {
                        string s = "out of reach";
                        var ss = font.MeasureString(s);
                        sb.DrawString(font, s, tl + new Vector2(BodyMap.Grid * MapPx / 2 - ss.X / 2, BodyMap.Grid * MapPx + 4), UITheme.TextMuted);
                    }
                }
                if (_hoverPiece != null && _hoverOwner != null)
                    Label(sb, _hoverPiece.Label + "   ~" + (int)(Math.Round((_hoverPiece.Group != null ? _hoverPiece.Group.Average(t => t.Exposure) : _hoverPiece.Part.Exposure) / 10.0) * 10) + "% exposed", new Vector2(m.X, m.Y + 34));
            }
            else if (_mode == Mode.Retract)
            {
                var pieces = BodyMap.Build(Me);
                var tl = SelfTL;
                float size = BodyMap.Grid * SelfPx;
                UITheme.Panel(sb, new Rectangle((int)tl.X - 40, (int)tl.Y - 50, (int)size + 80, (int)size + 90), "Retract", true, UITheme.Edge);
                BodyMap.Draw(sb, pieces, tl, SelfPx, _hoverPiece, 1f, p => p.Part == null || p.Part.Exposure <= 0);
                if (_hoverPiece != null) Label(sb, "pull back your " + _hoverPiece.Label, new Vector2(m.X, m.Y + 34));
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
                    if (_icons != null) sb.Draw(_icons, new Rectangle((int)pos.X - 18, (int)pos.Y - 18, 36, 36), Icon(spells ? "spell" : "ability"), sel ? hue : Color.White);
                    string name = label;
                    if (!spells && !AbilityTargeted((string)key)) name += "  (no target)";
                    var ns = font.MeasureString(name);
                    var lp = new Vector2(pos.X - ns.X / 2, pos.Y + 38);
                    UITheme.Fill(sb, new Rectangle((int)lp.X - 6, (int)lp.Y - 2, (int)ns.X + 12, (int)ns.Y + 4), Color.Black * 0.7f);
                    sb.DrawString(font, name, lp, sel ? UITheme.Text : UITheme.TextMuted);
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
                                var nsz = font.MeasureString(num);
                                sb.DrawString(font, num, bp - nsz / 2 + new Vector2(0, 2), Color.Black);
                                break;
                            }
                    string selName = _sel is Entity se ? NameOf(se) : null;
                    if (!_spellSticky)
                    {
                        if (_sel == null) Label(sb, "move onto a spell (or just click the button)", new Vector2(m.X, m.Y + 34));
                        else Label(sb, "let go on a target to cast " + selName + " at it", new Vector2(m.X, m.Y + 34));
                    }
                    else
                    {
                        // Cast button and the objects switch, under the wheel
                        bool ready = _sel != null && _spellTargets.Count > 0;
                        var cb = CastButton; var ot = ObjectsToggle;
                        UITheme.Panel(sb, cb, null, false, ready ? UITheme.Arcane : UITheme.EdgeDim, ready && cb.Contains(m) ? new Color(48, 30, 70, 245) : new Color(12, 12, 18, 235));
                        string ct = ready ? "Cast at " + _spellTargets.Count : _sel == null ? "Pick a spell" : "Pick targets";
                        var cts = font.MeasureString(ct);
                        sb.DrawString(font, ct, new Vector2(cb.Center.X - cts.X / 2, cb.Center.Y - cts.Y / 2 + 2), ready ? UITheme.Text : UITheme.TextFaint);
                        UITheme.Panel(sb, ot, null, false, TargetObjects ? UITheme.Accent : UITheme.EdgeDim, ot.Contains(m) ? new Color(28, 26, 40, 245) : new Color(12, 12, 18, 235));
                        UITheme.Diamond(sb, new Vector2(ot.X + 22, ot.Center.Y), 16, TargetObjects ? UITheme.Accent : UITheme.EdgeDim * 0.6f);
                        sb.DrawString(font, "Objects: " + (TargetObjects ? "on" : "off"), new Vector2(ot.X + 40, ot.Center.Y - font.LineSpacing / 2f + 2), TargetObjects ? UITheme.Text : UITheme.TextMuted);
                        string hint = _sel == null ? "click a spell" : _spellTargets.Count == 0 ? "click who to cast " + selName + " at (up to 5)" : "click more targets, click one again to drop it, or Cast";
                        Label(sb, hint + "    right-click / Esc: close", new Vector2(_active.C.X, cb.Bottom + 10));
                    }
                }
                else
                {
                    string id = _sel as string;
                    if (id == null) Label(sb, "move onto an ability, keep holding", new Vector2(m.X, m.Y + 34));
                    else if (!AbilityTargeted(id)) Label(sb, "let go here to use " + Pretty(id), new Vector2(m.X, m.Y + 34));
                    else if (_abilityTargets == null) Label(sb, "let go here to choose what to use " + Pretty(id) + " on", new Vector2(m.X, m.Y + 34));
                    else Label(sb, _hoverTarget != null ? Pretty(id) + ": " + NameOf(_hoverTarget) : "move onto a target", new Vector2(m.X, m.Y + 34));
                    if (_abilityTargets != null)
                        foreach (var (r, e) in _scene)
                            if (_abilityTargets.Contains(e) && e != _hoverTarget)
                                UITheme.Ring(sb, r.Center.ToVector2(), Math.Max(r.Width, r.Height) * 1.05f, UITheme.Accent * 0.35f);
                }
            }
            else if (_mode == Mode.Skill)
            {
                if (_skillRows.Count > 0)
                {
                    var bounds = _skillRows.Aggregate(_skillRows[0].R, (acc, r) => Rectangle.Union(acc, r.R));
                    bounds.Inflate(14, 14); bounds.Y -= 22; bounds.Height += 22;
                    UITheme.Panel(sb, bounds, "Skills", true, UITheme.Edge);
                    foreach (var (s, r) in _skillRows)
                    {
                        bool hov = r.Contains(m);
                        if (hov) UITheme.Fill(sb, r, UITheme.AccentDim * 0.55f);
                        UITheme.Diamond(sb, new Vector2(r.X + 16, r.Center.Y), 10, hov ? UITheme.Accent : UITheme.EdgeDim);
                        sb.DrawString(font, NameOf(s), new Vector2(r.X + 32, r.Y + (r.Height - font.LineSpacing) / 2f + 2), hov ? UITheme.Text : UITheme.Text * 0.85f);
                    }
                }
            }

            if (_hoverTarget != null)
                foreach (var (r, e) in _scene)
                    if (e == _hoverTarget) { UITheme.Ring(sb, r.Center.ToVector2(), Math.Min(r.Width, r.Height) * 0.9f, Color.White * 0.8f); break; }

            DrawButtons(sb, m);

            // dashed line and arrow while dragging
            if (_active != null && (_mode == Mode.Strike || _mode == Mode.Approach || _mode == Mode.Retract
                                    || (_mode == Mode.Spell && _sel != null && !_spellSticky) || (_mode == Mode.Ability && _sel is string aid && AbilityTargeted(aid) && _abilityTargets != null)))
            {
                Vector2 from = _active.C, to = m.ToVector2();
                if (_mode == Mode.Spell || _mode == Mode.Ability) from = _nodes.FirstOrDefault(n => Equals(n.Key, _sel)).Pos;
                if (_mode == Mode.Spell)
                {
                    // the line runs through each chosen target in order, then on to the cursor
                    foreach (var t in _spellTargets)
                        foreach (var (r, e) in _scene)
                            if (e == t) { Dashed(sb, from, r.Center.ToVector2(), 0); from = r.Center.ToVector2(); break; }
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
                if (al <= 0.01f) continue;
                float sz = Size * (0.86f + 0.14f * al);
                bool hov = b.Live && Over(b, m) && _mode == Mode.None;
                bool act = b == _active;
                UITheme.Diamond(sb, b.C, sz, (act ? new Color(46, 40, 72) : hov ? new Color(28, 26, 40) : new Color(12, 12, 18, 235)) * al);
                UITheme.Ring(sb, b.C, sz, (act ? UITheme.Accent : Color.White) * al);
                if (b.Tex != null)
                {
                    int s = b.Tex == _items ? 46 : 42;
                    sb.Draw(b.Tex, new Rectangle((int)b.C.X - s / 2, (int)b.C.Y - s / 2, s, s), b.Src, Color.White * al);
                }
                if (hov) Label(sb, b.Name, new Vector2(b.C.X, b.C.Y + Size / 2 + 6));
            }
        }

        static void Dashed(SpriteBatch sb, Vector2 a, Vector2 b, float stopShort = 14)
        {
            const float dash = 16, gap = 10;
            float len = Vector2.Distance(a, b) - stopShort;   // stop short of the arrow head
            if (len <= 0) return;
            var dir = Vector2.Normalize(b - a);
            for (float s = 0; s < len; s += dash + gap)
                UITheme.Line(sb, a + dir * s, a + dir * Math.Min(len, s + dash), Color.White, 3f);
        }

        static void Label(SpriteBatch sb, string text, Vector2 topCenter)
        {
            var font = UITheme.Small;
            var s = font.MeasureString(text);
            var r = new Rectangle((int)(topCenter.X - s.X / 2 - 10), (int)topCenter.Y, (int)s.X + 20, (int)s.Y + 8);
            r.X = Math.Clamp(r.X, 8, 2552 - r.Width);
            UITheme.Fill(sb, r, Color.Black * 0.8f);
            sb.DrawString(font, text, new Vector2(r.X + 10, r.Y + 5), UITheme.Text);
        }
    }
}
