using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    public static class InteractionWheel
    {
        public static bool IsOpen { get; private set; }

        public static readonly List<(Rectangle Rect, Entity Entity)> SceneHitboxes = new List<(Rectangle, Entity)>();
        static readonly List<(Rectangle Rect, Entity Entity)> _lastSceneHitboxes = new List<(Rectangle, Entity)>();
        // the scene hitboxes from the last drawn frame (front-most last)
        public static IReadOnlyList<(Rectangle Rect, Entity Entity)> LastSceneHitboxes => _lastSceneHitboxes;

        class Act { public string Id; public string Label; public int Slot; public Vector2 Node; public Rectangle Hit; }

        static Entity _target;
        static Rectangle _targetRect;
        static Vector2 _center;
        static readonly List<Act> _acts = new List<Act>();
        static int _hoverAct = -1;
        static float _openAnim;

        // Mouse buttons that started a wheel interaction stay "swallowed" until released
        static bool _swallowLeft, _swallowRight;

        const float Radius = 190f;
        const int MaxActs = 10;

        // what counts as common
        static readonly (string Id, string Label)[] CombatActs =
        {
            ("attack_body_part_with_item", "Strike..."), ("cast_spell_at_1", Loc.En("interaction_wheel.cast_spell")), ("approach_target", Loc.En("action_bar.approach")),
            ("distance_from_target", Loc.En("interaction_wheel.back_off")), ("throw_item_at", Loc.En("interaction_wheel.throw_at")), ("shove", Loc.En("interaction_wheel.shove")), ("demand_surrender", Loc.En("interaction_wheel.demand_surrender")),
            ("fire_cannon", Loc.En("interaction_wheel.fire_cannon")),
        };
        static readonly (string Id, string Label)[] PeopleActs =
        {
            ("ask_for_work", Loc.En("interaction_wheel.ask_for_work")), ("examine", "Examine"), ("persuade", Loc.En("interaction_wheel.persuade")), ("ask_name", Loc.En("interaction_wheel.ask_name")), ("ask_about_something", Loc.En("interaction_wheel.ask_about")), ("ask_directions", Loc.En("interaction_wheel.ask_directions")),
            ("ask_trade", "Trade"), ("give_item", Loc.En("interaction_wheel.give_item")), ("ask_them_join", Loc.En("interaction_wheel.ask_them_to_join")), ("pet", "Pet"), ("greet", Loc.En("interaction_wheel.greet")),
            ("join_faction", Loc.En("interaction_wheel.join_faction")), ("leave_faction", Loc.En("interaction_wheel.leave_faction")),
        };
        static readonly (string Id, string Label)[] CaptiveActs =
        {
            ("tie_up", "Tie"), ("let_go", Loc.En("interaction_wheel.let_go")), ("free", "Free"),
        };
        static readonly (string Id, string Label)[] ThingActs =
        {
            ("pick_up_item", Loc.En("interaction_wheel.pick_up")), ("enter", "Enter"), ("examine", "Examine"), ("wield_item", Loc.En("interaction_wheel.wield")), ("wear_item", "Wear"),
            ("consume", "Consume"), ("read_object", "Read"), ("take_item_from", Loc.En("interaction_wheel.take_from")), ("place_item_in", Loc.En("interaction_wheel.place_in")),
            ("toggle_console", Loc.En("interaction_wheel.toggle")), ("knock", "Knock"), ("drop_item", "Drop"), ("buy_vessel", Loc.En("interaction_wheel.buy_vessel")),
        };
        static readonly (string Id, string Label)[] SelfActs =
        {
            ("reposition", Loc.En("action_bar.reposition")), ("retract", Loc.En("interaction_wheel.retract_limb")), ("consume", Loc.En("interaction_wheel.consume_heal")), ("wield_item", Loc.En("interaction_wheel.wield")),
            ("holster_item", Loc.En("interaction_wheel.holster")), ("leave_structure", Loc.En("interaction_wheel.leave_structure")), ("enter_gateway", Loc.En("interaction_wheel.enter_gateway")), ("stand_up", Loc.En("action_bar.stand_up")), ("wait", "Wait"), ("hide", "Hide"),
            ("game_menu", Loc.En("interaction_wheel.game_menu")),
        };

        // update (called early in Game1.Update)
        // Mouse position in the 2560x1440 virtual space, captured each Update
        public static Point Mouse { get; private set; }

        public static void Update(Game1 game, Point mouse)
        {
            Mouse = mouse;

            // Esc closes the wheel/diagram instead of opening the options menu.
            if ((IsOpen || CombatView.TargetingOpen) && game.KeysNewlyPressed.Contains(Keys.Escape))
            {
                game.KeysNewlyPressed.Remove(Keys.Escape);
                if (CombatView.TargetingOpen)
                {
                    CombatView.CancelTargeting();
                }
                Close();
                Swallow(false, false);
                return;
            }

            // Swap scene hitboxes captured by the last Draw.
            _lastSceneHitboxes.Clear();
            _lastSceneHitboxes.AddRange(SceneHitboxes);

            var cur = Game1.currentMouseState;
            var prev = Game1.previousMouseState;
            bool leftDown = cur.LeftButton == ButtonState.Pressed;
            bool rightDown = cur.RightButton == ButtonState.Pressed;
            if (!leftDown)
            {
                _swallowLeft = false;
            }
            if (!rightDown)
            {
                _swallowRight = false;
            }

            // A press we already consumed stays consumed until the button is released.
            bool leftClick = leftDown && prev.LeftButton == ButtonState.Released && !_swallowLeft;
            bool rightClick = rightDown && prev.RightButton == ButtonState.Released && !_swallowRight;

            if (CombatView.TargetingOpen)
            {
                CombatView.UpdateTargeting(game, mouse, leftClick, rightClick);
                Swallow(leftClick, rightClick);
                return;
            }

            bool canAct = Game1.GameState == "partyturn"
                          && !TurnActions.Locked   // multiplayer: not on someone else's turn
                          && Game1.CommandBuilderStage == "none"
                          && !Game1.InInventory
                          && !Game1.PopupOpen   // a popup's buttons take the clicks, not the scene under them
                          && Game1.MostRecentPartyTurnArchitect != null
                          && Game1.GameWorld != null;

            if (IsOpen)
            {
                _openAnim = Math.Min(1f, _openAnim + 0.18f);

                if (!canAct || Keyboard.GetState().IsKeyDown(Keys.Escape))
                {
                    Close();
                    Swallow(leftClick, rightClick);
                    return;
                }

                // interaction
                _hoverAct = -1;
                float best = float.MaxValue;
                for (int i = 0; i < _acts.Count; i++)
                {
                    if (!_acts[i].Hit.Contains(mouse))
                    {
                        continue;
                    }
                    float d = Vector2.DistanceSquared(mouse.ToVector2(), _acts[i].Node);
                    if (d < best)
                    {
                        best = d;
                        _hoverAct = i;
                    }
                }

                if (rightClick)
                {
                    // Right-click another thing re-targets; right-click on the same spot closes.
                    var other = FindEntityAt(mouse);
                    Close();
                    if (other.Entity != null && other.Entity != _target)
                    {
                        Open(other.Entity, other.Rect, mouse);
                    }
                }
                else if (leftClick)
                {
                    if (_hoverAct >= 0)
                    {
                        Execute(_acts[_hoverAct]);
                    }
                    else
                    {
                        Close();
                    }
                }
                Swallow(leftClick, rightClick);
                return;
            }

            if (canAct && rightClick)
            {
                var hit = FindEntityAt(mouse);
                if (hit.Entity != null)
                {
                    Open(hit.Entity, hit.Rect, mouse);
                    Swallow(leftClick, rightClick);
                }
                else if ((mouse.X > 660 && mouse.X < 1900 && mouse.Y > 470 && mouse.Y < 1370))
                {
                    var self = Game1.MostRecentPartyTurnArchitect;
                    Open(self, Rectangle.Empty, mouse);
                    Swallow(leftClick, rightClick);
                }
            }

            // Keep a consumed click swallowed while the button is still held.
            if (_swallowLeft || _swallowRight)
            {
                Swallow(false, false);
            }
        }

        static void Swallow(bool left, bool right)
        {
            if (left)
            {
                _swallowLeft = true;
            }
            if (right)
            {
                _swallowRight = true;
            }
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue,
                _swallowLeft ? ButtonState.Released : c.LeftButton,
                c.MiddleButton,
                _swallowRight ? ButtonState.Released : c.RightButton,
                c.XButton1, c.XButton2);
        }

        static (Entity Entity, Rectangle Rect) FindEntityAt(Point m)
        {
            // Scene sprites: last drawn is front-most.
            for (int i = _lastSceneHitboxes.Count - 1; i >= 0; i--)
                if (_lastSceneHitboxes[i].Rect.Contains(m) && _lastSceneHitboxes[i].Entity != null)
                {
                    return (_lastSceneHitboxes[i].Entity, _lastSceneHitboxes[i].Rect);
                }

            // Names in the side lists and the log.
            Entity best = null;
            Rectangle bestRect = Rectangle.Empty;
            float bestD = float.MaxValue;
            foreach (var (rect, entity) in Game1.EntityHitboxes)
            {
                if (entity == null || !rect.Contains(m))
                {
                    continue;
                }
                float d = Vector2.Distance(m.ToVector2(), rect.Center.ToVector2());
                if (d < bestD)
                {
                    bestD = d;
                    best = entity;
                    bestRect = rect;
                }
            }
            return (best, bestRect);
        }

        // building the wheel
        static void Open(Entity target, Rectangle rect, Point mouse)
        {
            _target = target;
            _targetRect = rect;
            _hoverAct = -1;
            _openAnim = 0f;

            BuildActs();
            if (_acts.Count == 0)
            {
                _target = null;
                return;
            }

            float cx = MathHelper.Clamp(mouse.X, 420, 2560 - 420);
            float cy = MathHelper.Clamp(mouse.Y, 260, 1440 - 260);
            _center = new Vector2(cx, cy);
            var font = UITheme.Small;
            for (int i = 0; i < _acts.Count; i++)
            {
                float ang = -MathHelper.PiOver2 + i * MathHelper.TwoPi / _acts.Count;
                var act = _acts[i];
                act.Node = _center + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * Radius;
                // the click area covers the node and its label
                var lr = LabelRect(act.Node, font.MeasureString(Loc.Show(LabelOf(act))));
                var nr = new Rectangle((int)act.Node.X - 30, (int)act.Node.Y - 30, 60, 60);
                act.Hit = Rectangle.Union(nr, lr);
            }
            IsOpen = true;
        }

        static string LabelOf(Act act) => act.Label + (act.Slot > 0 ? " (...)" : "");

        static Rectangle LabelRect(Vector2 node, Vector2 ls)
        {
            float dx = node.X - _center.X;
            Vector2 lp;
            if (Math.Abs(dx) < 20)
            {
                lp = new Vector2(node.X - ls.X / 2, node.Y + (node.Y < _center.Y ? -60 : 34));
            }
            else
            {
                lp = new Vector2(dx > 0 ? node.X + 34 : node.X - 34 - ls.X, node.Y - ls.Y / 2);
            }
            return new Rectangle((int)lp.X - 8, (int)lp.Y - 4, (int)ls.X + 16, (int)ls.Y + 8);
        }

        // Debug/testing entry point
        public static void DebugOpen(Entity target, Rectangle rect, Point at) => Open(target, rect, at);

        // Test harness: the labels currently on the wheel, in ring order
        public static IReadOnlyList<string> DebugLabels => _acts.Select(a => a.Id).ToList();
        // Test: the open wheel's options and where to click them
        public static IReadOnlyList<(string Id, string Label, Rectangle Hit)> DebugActs => _acts.Select(a => (a.Id, a.Label, a.Hit)).ToList();
        // Test: who the open wheel is for
        public static Entity DebugTarget => IsOpen ? _target : null;

        public static void Close()
        {
            IsOpen = false;
            _target = null;
            _hoverAct = -1;
        }

        static void BuildActs()
        {
            _acts.Clear();
            var player = Game1.MostRecentPartyTurnArchitect;
            bool self = _target == player;

            // which subject types accept the target
            var savedRelevant = new List<Entity>(Game1.RelevantEntities);
            Game1.AllSubjects = Game1.CollectAllSubjects(player, "none");
            var cache = new Dictionary<string, bool>();
            bool Accepts(string type)
            {
                if (cache.TryGetValue(type, out bool ok))
                {
                    return ok;
                }
                Game1.RelevantEntities.Clear();
                try { Game1.SetUpRelevantEntities(type, null); } catch { }
                ok = Game1.RelevantEntities.Contains(_target);
                cache[type] = ok;
                return ok;
            }

            int SlotFor(string id)
            {
                if (!Game1.RecognizedCommands.TryGetValue(id, out var cmd))
                {
                    return -2;
                }
                var types = cmd.Item2;
                if (types.Count == 0)
                {
                    return self ? -1 : -2; // subjectless actions belong on the self wheel
                }
                for (int k = 0; k < types.Count; k++)
                    if (!string.IsNullOrEmpty(types[k]) && Accepts(types[k]))
                    {
                        return k;
                    }
                return -2;
            }

            // subjectless self actions that only apply sometimes
            bool MakesSense(string id) => id switch
            {
                "leave_structure" => player.Structure != null,
                "enter_gateway" => Realms.Realmwalker.CanEnterGateway(player),
                "stand_up" => player.OnGround,
                "retract" or "reposition" => player.BodyParts.Any(b => b.Exposure > 0),
                "toggle_console" => _target is Object tc && (tc.Type ?? "").Contains("console"),
                "buy_vessel" => _target is Object sc && sc.Type == Pirates.ShipCatalog,
                "fire_cannon" => _target is Architect && Pirates.CanFireCannon(player),
                "tie_up" => _target is Architect tt && Captives.CanTie(player, tt, out _),
                "let_go" => _target is Architect tl && tl.DraggedBy == player,
                "free" => _target is Architect tf && tf.Bound,
                "ask_for_work" => _target is Architect tw && (Tutorial.Active ? Tutorial.IsHead(tw) : DriftDirector.IsMember(tw)),
                "join_faction" => _target is Architect tj && FactionJoin.AskHere(player) is Architect aj && FactionLife.FactionOf(aj) == FactionLife.FactionOf(tj),   // (at a faction's core, not one of them)
                "leave_faction" => _target is Architect tq && FactionJoin.LeaveHere(player) != null && DriftDirector.IsMember(tq),   // (Drift: the faction's people; the tutorial: the camp head)
                _ => true,
            };

            void Add((string Id, string Label)[] list)
            {
                foreach (var (id, label) in list)
                {
                    if (_acts.Count >= MaxActs)
                    {
                        return;
                    }
                    if (_acts.Any(x => x.Id == id))
                    {
                        continue;
                    }
                    if (!MakesSense(id))
                    {
                        continue;
                    }
                    int slot = SlotFor(id);
                    if (slot > -2)
                    {
                        _acts.Add(new Act { Id = id, Label = label, Slot = slot });
                    }
                }
            }

            try
            {
                bool hostile = _target is Architect ta && CombatView.IsHostile(ta);
                bool fighting = CombatView.Engaged || hostile;
                if (self)
                {
                    Add(SelfActs);
                }
                else if (_target is Architect)
                {
                    Add(CaptiveActs);
                    if (fighting)
                    {
                        Add(CombatActs);
                        Add(PeopleActs);
                    }
                    else
                    {
                        Add(PeopleActs);
                        Add(CombatActs);
                    }
                }
                else
                {
                    Add(ThingActs);
                }
            }
            finally
            {
                Game1.RelevantEntities.Clear();
                Game1.RelevantEntities.AddRange(savedRelevant);
            }
        }

        static void Execute(Act act)
        {
            var target = _target;
            Close();

            if (act.Id == "attack_body_part_with_item" && target is Architect arch && act.Slot == 0)
            {
                CombatView.OpenTargeting(arch);
                return;
            }

            if (act.Slot < 0)
            {
                Game1.StartCommandWithSubject(act.Id, -1, null);
            }
            else
            {
                Game1.StartCommandWithSubject(act.Id, act.Slot, target);
            }
        }

        // drawing (called near the end of Game1.Draw)
        public static void Draw(SpriteBatch sb)
        {
            if (CombatView.TargetingOpen)
            {
                CombatView.DrawTargeting(sb);
                return;
            }
            if (!IsOpen || _target == null)
            {
                return;
            }

            float a = _openAnim;
            float e = a * a * (3 - 2 * a);
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * (0.5f * e));

            bool hostile = _target is Architect ta && CombatView.IsHostile(ta);
            bool ally = _target is Architect tb && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(tb);
            Color edge = hostile ? UITheme.Hostile : ally ? UITheme.Ally : UITheme.Accent;

            // Mark the target in the scene.
            if (_targetRect != Rectangle.Empty)
            {
                float pulse = 1f + 0.06f * (float)Math.Sin(Environment.TickCount / 160.0);
                float s = Math.Max(_targetRect.Width, _targetRect.Height) * 1.25f * pulse;
                UITheme.Ring(sb, _targetRect.Center.ToVector2(), s, edge * 0.6f);
            }

            // Centre plate with the target's name.
            string name = SafeName(_target);
            string kind = (_target == Game1.MostRecentPartyTurnArchitect ? Loc.T("interaction_wheel.yourself") : (hostile ? Loc.T("interaction_wheel.hostile") : (ally ? Loc.T("interaction_wheel.ally") : (_target is Architect ? Loc.T("interaction_wheel.sentient") : (_target is Structure ? Loc.T("interaction_wheel.structure") : Loc.T("interaction_wheel.object"))))));
            var font = UITheme.Small;
            Vector2 ns = font.MeasureString(Loc.Show(name));
            var plate = new Rectangle((int)(_center.X - Math.Max(ns.X, 120) / 2 - 24), (int)_center.Y - 34, (int)Math.Max(ns.X, 120) + 48, 68);
            UITheme.Panel(sb, plate, null, false, edge);
            sb.DrawString(font, Loc.Show(name), new Vector2(_center.X - ns.X / 2, plate.Y + 12), UITheme.Text);
            Vector2 ks = font.MeasureString(Loc.Show(kind));
            sb.DrawString(font, Loc.Show(kind), new Vector2(_center.X - ks.X / 2, plate.Y + 36), edge);

            // One node per action, its label beside it.
            for (int i = 0; i < _acts.Count; i++)
            {
                var act = _acts[i];
                bool hov = i == _hoverAct;
                Vector2 p = Vector2.Lerp(_center, act.Node, e);
                bool combat = CombatActs.Any(c => c.Id == act.Id);
                Color col = hov ? edge : combat ? UITheme.Hostile * 0.85f : UITheme.Edge;
                UITheme.Line(sb, Vector2.Lerp(_center, p, 0.42f), Vector2.Lerp(_center, p, 0.8f), (hov ? edge : UITheme.EdgeDim) * 0.6f, 2f);
                UITheme.Diamond(sb, p, hov ? 58 : 48, UITheme.PanelFillSolid * 0.95f);
                UITheme.Ring(sb, p, hov ? 62 : 50, col);
                UITheme.Diamond(sb, p, hov ? 18 : 12, col);

                string label = LabelOf(act);
                var lr = LabelRect(p, font.MeasureString(Loc.Show(label)));
                UITheme.Fill(sb, lr, hov ? UITheme.AccentDim * 0.8f : Color.Black * 0.72f);
                sb.DrawString(font, Loc.Show(label), new Vector2(lr.X + 8, lr.Y + 5), (hov ? UITheme.Text : UITheme.Text * 0.88f) * e);
            }

        }

        static string SafeName(Entity e) => Game1.BlindName(e, SafeNameSeen(e));

        static string SafeNameSeen(Entity e)
        {
            try
            {
                var names = e.ReferredToNames;
                if (names != null && names.Count > 0 && !string.IsNullOrEmpty(names[0]))
                {
                    return names[0];
                }
            }
            catch { }
            return e.Name ?? e.Metadata ?? "something";
        }
    }
}
