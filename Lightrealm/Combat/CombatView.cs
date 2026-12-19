using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    public static class CombatView
    {
        public static bool Engaged { get; private set; }
        public static bool DebugForceEngaged;

        static readonly Dictionary<int, Vector2> _shownPos = new Dictionary<int, Vector2>();
        static readonly Dictionary<int, Rectangle> _lastRect = new Dictionary<int, Rectangle>();
        static readonly Dictionary<int, int> _lastIntegrity = new Dictionary<int, int>(); // body part id -> integrity
        static readonly List<FloatText> _floats = new List<FloatText>();
        static readonly Random _floatRng = new Random();   // display only (where a number floats)
        static readonly List<Burst> _bursts = new List<Burst>();
        static List<Architect> _here = new List<Architect>();
        static HashSet<Architect> _party = new HashSet<Architect>();
        static object _roomKey;

        struct FloatText { public Vector2 Pos; public string Text; public Color Color; public float Age; }
        struct Burst { public Vector2 Pos; public Color Color; public float Age; }

        // hostility
        public static bool IsHostile(Architect a)
        {
            if (a == null || !a.IsAlive)
            {
                return false;
            }
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || party.Contains(a))
            {
                return false;
            }
            if (a.TargetArchitect != null && party.Contains(a.TargetArchitect))
            {
                return true;
            }
            if (a.CombatCycles > 0 && party.Any(p => p.TargetArchitect == a))
            {
                return true;
            }
            return false;
        }

        public static void Refresh()
        {
            var player = Game1.MostRecentPartyTurnArchitect;
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (player == null || party == null || player.Block == null)
            {
                Engaged = false;
                _here.Clear();
                return;
            }

            object roomKey = (object)player.Room ?? player.Block;
            bool sameRoom = ReferenceEquals(roomKey, _roomKey);
            if (!sameRoom)
            {
                // New room: forget old positions so nobody slides in from another place.
                _roomKey = roomKey;
                _shownPos.Clear();
                _lastIntegrity.Clear();
                _foesHere.Clear();
            }

            var list = player.Room != null ? player.Room.Architects : player.Block.Architects;
            _here = list.Where(a => a != null && a.IsAlive).ToList();
            _party = new HashSet<Architect>(party);

            // Someone you were fighting walked out: say where, so they don't just vanish.
            if (sameRoom)
            {
                foreach (var gone in _foesHere.Where(f => f.IsAlive && !_here.Contains(f)).ToList())
                {
                    string where = WhereTheyWent(player, gone);
                    // noticed while drawing, so it's this player's own log line, not part of the shared game
                    if (where != null)
                    {
                        Game1.MakeLocalObservation(Loc.Cat(Name(gone), " ", where, "."), Color.Orange, new EntityList<Entity> { gone });
                    }
                }
            }
            _foesHere.Clear();
            foreach (var a in _here)
                if (!_party.Contains(a) && (IsHostile(a) || a.CombatCycles > 0 && _party.Any(p => p.TargetArchitect == a)))
                {
                    _foesHere.Add(a);
                }

            bool anyHostile = _here.Any(IsHostile);
            bool partyFighting = _here.Any(a => _party.Contains(a) && a.CombatCycles > 0)
                                 && _here.Any(a => !_party.Contains(a) && a.CombatCycles > 0);
            Engaged = anyHostile || partyFighting || DebugForceEngaged;

            // single player
            var front = !Multiplayer.Active && Game1.TurnHolderWhileDrawing is Architect th && _party.Contains(th) && _here.Contains(th) ? th : player;
            ComputeLayout(front);
        }

        static readonly HashSet<Architect> _foesHere = new HashSet<Architect>();

        static string Name(Architect a) => Game1.BlindName(a, NameSeen(a));

        static string NameSeen(Architect a)
        {
            string n = null;
            try { n = a.ReferredToNames.Count > 0 ? a.ReferredToNames[0] : a.Name; } catch { }
            n ??= a.Name ?? "Someone";
            return n.Length > 0 ? char.ToUpperInvariant(n[0]) + n.Substring(1) : n;
        }

        static string WhereTheyWent(Architect player, Architect a)
        {
            if (a.Block == null)
            {
                return Loc.En("combat_view.is_gone");
            }
            if (player.Room != null)
            {
                if (a.Room == null)
                {
                    return Loc.En("combat_view.left_the_structure");
                }
                if (a.Room.Structure == player.Room.Structure)
                {
                    return Loc.En("combat_view.went_through_a_door_into_another");
                }
                return Loc.En("combat_view.left_the_structure");
            }
            if (a.Block == player.Block)
            {
                return a.Room?.Structure != null ? (Loc.En("combat_view.went_into") + " ") + (a.Room.Structure.Name ?? Loc.En("combat_view.a_structure")) : null;
            }
            if (a.Block.District != player.Block.District)
            {
                return Loc.En("combat_view.left_the_district");
            }
            int dx = Math.Sign(a.Block.X - player.Block.X), dz = Math.Sign(a.Block.Z - player.Block.Z);
            string dir = (dz < 0 ? "north" : dz > 0 ? "south" : "") + (dx > 0 ? "east" : dx < 0 ? "west" : "");
            return dir.Length == 0 ? Loc.En("combat_view.left_the_block") : (Loc.En("combat_view.left_the_block_headed") + " ") + dir;
        }

        // distance-aware layout
        // Feet positions (bottom-centre) each combatant should glide toward while engaged.
        static readonly Dictionary<int, Vector2> _targetFeet = new Dictionary<int, Vector2>();
        static readonly List<(Architect Foe, int? Distance)> _foes = new List<(Architect, int?)>();
        static Architect _active;

        // Pixels per unit of in-game distance on the platform
        const float PxPerUnit = 64f;
        const float PlatformLeft = 860f, PlatformRight = 1720f;

        // Feet line while engaged: the middle of the platform's top face
        const float FeetY = 1065f;

        public static int? KnownDistance(Architect from, Architect to)
        {
            if (from == null || to == null)
            {
                return null;
            }
            if (from == to)
            {
                return 0;
            }
            try
            {
                if (from.PinnedDistance.Contains(to))
                {
                    return 0;
                }
                return from.GetDistances().TryGetValue(to, out int d) ? d : (int?)null;
            }
            catch { return null; }
        }

        static void ComputeLayout(Architect active)
        {
            _targetFeet.Clear();
            _foes.Clear();
            _active = active;
            if (!Engaged || active == null)
            {
                return;
            }

            foreach (var a in _here)
                if (!_party.Contains(a) && IsHostile(a))
                {
                    _foes.Add((a, KnownDistance(active, a)));
                }
            _foes.Sort((x, y) =>
            {
                int c = (x.Distance ?? 99).CompareTo(y.Distance ?? 99);
                return c != 0 ? c : x.Foe.ID.CompareTo(y.Foe.ID);
            });

            // straddle the centre
            const float centerX = 1290f;
            const float minGap = 125f;         // distance 0
            const float usableWidth = PlatformRight - PlatformLeft - 40f;

            var known = _foes.Where(f => f.Distance.HasValue).Select(f => f.Distance.Value).ToList();
            float fallback = known.Count > 0 ? (float)known.Average() : 4f;   // unknown distances sit at the average
            float D(int? d) => d.HasValue ? d.Value : fallback;

            float maxD = _foes.Count > 0 ? _foes.Max(f => D(f.Distance)) : 0f;
            float k = maxD > 0 ? Math.Min(PxPerUnit, (usableWidth - minGap) / maxD) : PxPerUnit;
            float meanOffset = _foes.Count > 0 ? _foes.Average(f => minGap + k * D(f.Distance)) : 0f;
            float x = centerX - meanOffset / 2f;

            // Keep the farthest hostile on the platform, then the active member.
            float farthest = x + minGap + k * maxD;
            if (farthest > PlatformRight - 20f)
            {
                x -= farthest - (PlatformRight - 20f);
            }
            x = Math.Max(x, PlatformLeft);
            _targetFeet[active.ID] = new Vector2(x, FeetY);

            // Hostiles at the same distance share a column and fan into rows so nobody overlaps.
            var rowsAtDistance = new Dictionary<float, int>();
            foreach (var (foe, dist) in _foes)
            {
                float d = D(dist);
                rowsAtDistance.TryGetValue(d, out int r);
                rowsAtDistance[d] = r + 1;
                float fy = FeetY + (r % 2 == 0 ? 1 : -1) * ((r + 1) / 2) * 52f;   // 0, -52, +52, -104...
                float fx = x + minGap + k * d + (r / 3) * 34f;
                _targetFeet[foe.ID] = new Vector2(fx, MathHelper.Clamp(fy, FeetY - 110, FeetY + 110));
            }

            // Rest of the party behind the active member, wrapping into rows near the edge.
            int j = 0;
            foreach (var a in _here.Where(p => _party.Contains(p) && p != active).OrderBy(p => p.ID))
            {
                int row = j % 3;
                float px = x - 95f * (j / 3 + 1) - row * 26f;
                if (px < PlatformLeft - 40)
                {
                    px = PlatformLeft - 40 + row * 30;
                }
                _targetFeet[a.ID] = new Vector2(px, FeetY - 40 + row * 50);
                j++;
            }
        }

        public static void DrawRulers(SpriteBatch sb)
        {
            if (!Engaged || _active == null || !_lastRect.ContainsKey(_active.ID))
            {
                return;
            }
            var from = Feet(_lastRect[_active.ID]) + new Vector2(0, 6);
            Point m = InteractionWheel.Mouse;

            foreach (var (foe, dist) in _foes)
            {
                if (!_lastRect.TryGetValue(foe.ID, out var fr))
                {
                    continue;
                }
                var to = Feet(fr) + new Vector2(0, 6);
                bool hot = fr.Contains(m);
                float baseA = hot ? 1f : 0.7f;

                if (dist is int d && d > 0)
                {
                    int marks = Math.Min(d, 40);
                    for (int k = 1; k < marks; k++)
                    {
                        var p = Vector2.Lerp(from, to, k / (float)marks);
                        bool major = (k % 5 == 0);
                        UITheme.Ring(sb, p, major ? 22 : 16, UITheme.Hostile * (major ? baseA : baseA * 0.8f));
                    }
                }
                else
                {
                    // Unknown or zero distance: a short faint hint only.
                    for (int k = 1; k < 6; k++)
                        UITheme.Ring(sb, Vector2.Lerp(from, to, k / 6f), 7, UITheme.TextFaint * baseA);
                }
            }
        }

        static Vector2 Feet(Rectangle r) => new Vector2(r.Center.X, r.Bottom);

        static void DrawDistanceBadges(SpriteBatch sb)
        {
            if (!Engaged || _active == null)
            {
                return;
            }
            Point m = InteractionWheel.Mouse;
            var font = UITheme.Small;
            foreach (var (foe, dist) in _foes)
            {
                if (!_lastRect.TryGetValue(foe.ID, out var fr))
                {
                    continue;
                }
                bool hot = fr.Contains(m);
                string text = dist.HasValue ? dist.Value.ToString() : "?";
                Vector2 ts = font.MeasureString(Loc.Show(text));
                int w = (int)Math.Max(ts.X, 14) + 28;
                var badge = new Rectangle(fr.Center.X - w / 2, fr.Bottom + 12, w, 32);
                UITheme.Panel(sb, badge, null, false, hot ? UITheme.Accent : UITheme.Hostile, new Color(12, 8, 10, 235));
                sb.DrawString(font, Loc.Show(text), new Vector2(badge.Center.X - ts.X / 2, badge.Y + 7), UITheme.Text);
                if (hot)
                {
                    string tip = (dist.HasValue ? (dist.Value == 0 ? Loc.T("combat_view.adjacent") : Loc.T("combat_view.distance", ("dist", dist.Value))) : Loc.T("combat_view.distance_unknown"));
                    Vector2 tsz = font.MeasureString(Loc.Show(tip));
                    var tipR = new Rectangle((int)(badge.Center.X - tsz.X / 2 - 10), badge.Bottom + 4, (int)tsz.X + 20, 28);
                    UITheme.Fill(sb, tipR, Color.Black * 0.75f);
                    sb.DrawString(font, Loc.Show(tip), new Vector2(tipR.X + 10, tipR.Y + 5), UITheme.TextMuted);
                }
            }
        }

        // layout
        public static Rectangle AdjustArchitectRect(Architect a, Rectangle natural)
        {
            if (natural == Rectangle.Empty)
            {
                return natural;
            }
            Vector2 target = natural.Location.ToVector2();

            if (Engaged && _targetFeet.TryGetValue(a.ID, out var feet))
            {
                target = new Vector2(feet.X - natural.Width / 2f, feet.Y - natural.Height);
            }

            if (!_shownPos.TryGetValue(a.ID, out var shown))
            {
                shown = target;
            }
            shown = Vector2.Lerp(shown, target, 0.14f);
            if (Vector2.DistanceSquared(shown, target) < 0.25f)
            {
                shown = target;
            }
            _shownPos[a.ID] = shown;

            var r = new Rectangle((int)shown.X, (int)shown.Y, natural.Width, natural.Height);
            _lastRect[a.ID] = r;
            return r;
        }

        // turn order + feedback
        static readonly List<(Rectangle Rect, Architect Who)> _chips = new List<(Rectangle, Architect)>();

        public static void DrawOverlay(SpriteBatch sb, float dt)
        {
            TrackDamage();

            // Hit feedback
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Age += dt;
                if (b.Age > 0.5f)
                {
                    _bursts.RemoveAt(i);
                    continue;
                }
                _bursts[i] = b;
                float t = b.Age / 0.5f;
                for (int k = 0; k < 6; k++)
                {
                    float ang = k * MathHelper.TwoPi / 6 + t;
                    var p = b.Pos + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * (12 + t * 60);
                    UITheme.Ring(sb, p, 14 - t * 6, b.Color * (1 - t));
                }
                UITheme.Ring(sb, b.Pos, 30 + t * 50, b.Color * (0.6f * (1 - t)));
            }
            for (int i = _floats.Count - 1; i >= 0; i--)
            {
                var f = _floats[i];
                f.Age += dt;
                if (f.Age > 1.4f)
                {
                    _floats.RemoveAt(i);
                    continue;
                }
                _floats[i] = f;
                float t = f.Age / 1.4f;
                var font = UITheme.Small;
                Vector2 s = font.MeasureString(Loc.Show(f.Text));
                var p = f.Pos + new Vector2(-s.X / 2, -t * 60);
                sb.DrawString(font, Loc.Show(f.Text), p + new Vector2(2, 2), Color.Black * (1 - t));
                sb.DrawString(font, Loc.Show(f.Text), p, f.Color * (1 - t * t));
            }

            DrawDistanceBadges(sb);

            _chips.Clear();
            if (!Engaged)
            {
                return;
            }

            // Turn order: soonest to act first. Party breaks ties.
            var order = _here.OrderBy(a => a.CooldownCycles).ThenBy(a => _party.Contains(a) ? 0 : 1).ThenBy(a => a.ID).Take(8).ToList();
            // the strip stays over the scene
            const int chipH = 56, gap = 10, sceneLeft = 664, sceneWidth = 1232;
            int chipW = Math.Min(200, (sceneWidth - gap * Math.Max(0, order.Count - 1)) / Math.Max(1, order.Count));
            int total = order.Count * chipW + (order.Count - 1) * gap;
            int x = 1280 - total / 2;
            int y = ActionBar.Bottom > 0 ? ActionBar.Bottom + 8 : 466;   // below the quick action buttons when they show

            var label = Loc.Show(Loc.En("combat_view.turn_order"));
            UITheme.DrawSpaced(sb, UITheme.Small, label, new Vector2(x, y - 2), UITheme.TextMuted, 2f);
            y += 20;

            Architect current = null;
            if (Game1.LoadedArchitects.Count > 0 && Game1.ArchitectIndex >= 0 && Game1.ArchitectIndex < Game1.LoadedArchitects.Count)
            {
                current = Game1.LoadedArchitects[Game1.ArchitectIndex];
            }

            foreach (var a in order)
            {
                var r = new Rectangle(x, y, chipW, chipH);
                bool ally = _party.Contains(a);
                Color edge = ally ? UITheme.Ally : IsHostile(a) ? UITheme.Hostile : UITheme.Neutral;
                bool acting = a == current || a == Game1.MostRecentPartyTurnArchitect && Game1.GameState == "partyturn";
                UITheme.Panel(sb, r, null, false, acting ? UITheme.Accent : edge, new Color(10, 10, 15, 230));

                string name = ShortName(a);
                while (name.Length > 3 && UITheme.Small.MeasureString(Loc.Show(name)).X > chipW - 44) name = name.Substring(0, name.Length - 2) + ".";
                // a foe's name in its threat colour against you (Threat.cs: grey easy ... red beyond you)
                Color nameCol = UITheme.Text;
                sb.DrawString(UITheme.Small, Loc.Show(name), new Vector2(r.X + 14, r.Y + 10), nameCol);
                string cd = (a.CooldownCycles <= 0 ? Loc.T("combat_view.ready") : Loc.T("combat_view.cd", ("cooldown_cycles", a.CooldownCycles)));
                sb.DrawString(UITheme.Small, Loc.Show(cd), new Vector2(r.X + 14, r.Y + 30), a.CooldownCycles <= 0 ? UITheme.Success : UITheme.TextMuted);
                UITheme.Diamond(sb, new Vector2(r.Right - 18, r.Y + 18), 12, edge);
                if (acting)
                {
                    UITheme.Ring(sb, new Vector2(r.Right - 18, r.Y + 18), 22, UITheme.Accent);
                }

                _chips.Add((r, a));
                InteractionWheel.SceneHitboxes.Add((r, a));
                x += chipW + gap;
            }
        }

        static string ShortName(Architect a) => Game1.BlindName(a, ShortNameSeen(a));

        static string ShortNameSeen(Architect a)
        {
            string n = null;
            try { n = a.ReferredToNames.Count > 0 ? a.ReferredToNames[0] : a.Name; } catch { }
            n ??= a.Name ?? "?";
            if (n.StartsWith("the "))
            {
                n = n.Substring(4);
            }
            if (n.Length > 15)
            {
                n = n.Substring(0, 14) + ".";
            }
            return n;
        }

        static void TrackDamage()
        {
            foreach (var a in _here)
            {
                if (!_lastRect.TryGetValue(a.ID, out var rect))
                {
                    continue;
                }
                foreach (var part in a.BodyParts)
                {
                    if (part == null)
                    {
                        continue;
                    }
                    int now = part.Integrity;
                    if (_lastIntegrity.TryGetValue(part.ID, out int before) && now < before)
                    {
                        int d = before - now;
                        // several wounds at once
                        int stacked = _floats.Count(f => f.Age < 0.9f && Math.Abs(f.Pos.X - rect.Center.X) < 160 && f.Pos.Y < rect.Y + 20 && f.Pos.Y > rect.Y - 400);
                        var pos = new Vector2(rect.Center.X + _floatRng.Next(-70, 71), rect.Y - 10 - stacked * 34 - _floatRng.Next(0, 10));
                        _floats.Add(new FloatText { Pos = pos, Text = "-" + d + " " + part.Type, Color = _party.Contains(a) ? UITheme.Danger : UITheme.Combat });
                        _bursts.Add(new Burst { Pos = new Vector2(rect.Center.X, rect.Y + rect.Height * PartHeight(part.Type)), Color = UITheme.Danger });
                    }
                    _lastIntegrity[part.ID] = now;
                }
            }
        }

        static float PartHeight(string type)
        {
            type ??= "";
            if (type.Contains("head") || type.Contains("eye") || type.Contains("horn") || type.Contains("ear"))
            {
                return 0.12f;
            }
            if (type.Contains("neck"))
            {
                return 0.22f;
            }
            if (type.Contains("shoulder") || type.Contains("wing"))
            {
                return 0.3f;
            }
            if (type.Contains("torso") || type.Contains("chest") || type.Contains("arm"))
            {
                return 0.4f;
            }
            if (type.Contains("hand") || type.Contains("tail"))
            {
                return 0.55f;
            }
            if (type.Contains("leg"))
            {
                return 0.75f;
            }
            if (type.Contains("foot"))
            {
                return 0.95f;
            }
            return 0.5f;
        }

        // strike diagram
        public static bool TargetingOpen { get; private set; }
        static Architect _strikeTarget;
        static Object _hoverPart, _selectedPart;
        static Entity _selectedWeapon;
        static readonly List<(Rectangle Rect, Object Part)> _partRows = new List<(Rectangle, Object)>();
        static readonly List<(Rectangle Rect, Entity Weapon)> _weaponChips = new List<(Rectangle, Entity)>();
        static Rectangle _strikeButton, _cancelButton, _panel;
        static Game1 _game;
        static Dictionary<string, (Texture2D Tex, Rectangle Bounds)> _masks;

        public static IReadOnlyList<(Rectangle Rect, Object Part)> DebugPartRows => _partRows.ToList();
        public static Rectangle DebugStrikeButton => _strikeButton;

        public static void OpenTargeting(Architect target)
        {
            _strikeTarget = target;
            _hoverPart = null;
            _selectedPart = null;
            var me = Game1.MostRecentPartyTurnArchitect;
            _selectedWeapon = (Entity)me.MainHeldObject ?? (Entity)me.OffHeldObject ?? me.BodyParts.FirstOrDefault(p => p.Type != null && p.Type.Contains("hand"));
            TargetingOpen = true;
        }

        public static void CancelTargeting() => CloseTargeting();

        static void CloseTargeting()
        {
            TargetingOpen = false;
            _strikeTarget = null;
        }

        static void EnsureMasks(Game1 game)
        {
            if (_masks != null || game == null)
            {
                return;
            }
            _masks = new Dictionary<string, (Texture2D, Rectangle)>();
            void Add(string type, Texture2D t)
            {
                if (t == null)
                {
                    return;
                }
                var data = new Color[t.Width * t.Height];
                t.GetData(data);
                int minX = t.Width, minY = t.Height, maxX = -1, maxY = -1;
                for (int y = 0; y < t.Height; y++)
                    for (int x = 0; x < t.Width; x++)
                        if (data[y * t.Width + x].A > 10)
                        {
                            if (x < minX)
                            {
                                minX = x;
                            }
                            if (y < minY)
                            {
                                minY = y;
                            }
                            if (x > maxX)
                            {
                                maxX = x;
                            }
                            if (y > maxY)
                            {
                                maxY = y;
                            }
                        }
                if (maxX >= 0)
                {
                    _masks[type] = (t, new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
                }
            }
            Add("head", game.HeadRepT); Add("neck", game.NeckRepT); Add("torso", game.TorsoT);
            Add("left arm", game.LeftArmRepT); Add("right arm", game.RightArmRepT);
            Add("left hand", game.LeftHandRepT); Add("right hand", game.RightHandRepT);
            Add("left leg", game.LeftLegT); Add("right leg", game.RightLegT);
            Add("left foot", game.LeftFootRepT); Add("right foot", game.RightFootLeftT);
            Add("left shoulder", game.LeftShoulderT); Add("right shoulder", game.RightShoulderT);
        }

        const float DiagramScale = 1.7f;
        static Vector2 DiagramOrigin => new Vector2(_panel.X + 60, _panel.Y + 90);

        static Rectangle MaskScreenRect(Rectangle bounds) =>
            new Rectangle((int)(DiagramOrigin.X + bounds.X * DiagramScale), (int)(DiagramOrigin.Y + bounds.Y * DiagramScale),
                          (int)(bounds.Width * DiagramScale), (int)(bounds.Height * DiagramScale));

        public static void UpdateTargeting(Game1 game, Point m, bool leftClick, bool rightClick)
        {
            _game = game;
            EnsureMasks(game);
            if (_strikeTarget == null || !_strikeTarget.IsAlive || Game1.GameState != "partyturn" || Keyboard.GetState().IsKeyDown(Keys.Escape) || rightClick)
            {
                CloseTargeting();
                return;
            }

            Layout();
            _hoverPart = null;
            foreach (var (rect, part) in _partRows)
                if (rect.Contains(m))
                {
                    _hoverPart = part;
                }
            if (_hoverPart == null && _masks != null)
            {
                foreach (var part in _strikeTarget.BodyParts)
                    if (part?.Type != null && _masks.TryGetValue(part.Type, out var mk) && MaskScreenRect(mk.Bounds).Contains(m))
                    {
                        _hoverPart = part;
                    }
            }

            if (!leftClick)
            {
                return;
            }

            if (_hoverPart != null)
            {
                _selectedPart = _hoverPart;
                return;
            }
            foreach (var (rect, w) in _weaponChips)
                if (rect.Contains(m))
                {
                    _selectedWeapon = w;
                    return;
                }
            if (_cancelButton.Contains(m))
            {
                CloseTargeting();
                return;
            }
            if (_strikeButton.Contains(m) && _selectedPart != null && _selectedWeapon != null)
            {
                Strike();
                return;
            }
            if (!_panel.Contains(m))
            {
                CloseTargeting();
            }
        }

        static void Strike()
        {
            var target = _strikeTarget;
            var part = _selectedPart;
            var weapon = _selectedWeapon;
            CloseTargeting();

            Game1.AllSubjects = Game1.CollectAllSubjects(Game1.MostRecentPartyTurnArchitect, "none");
            var partType = Game1.AllSubjects.FirstOrDefault(e => e.Metadata == part.Type);
            if (partType != null)
            {
                Game1.RunCommandWithSubjects("attack_body_part_with_item", new List<Entity> { target, partType, weapon });
            }
            else
            {
                Game1.StartCommandWithSubject("attack_body_part_with_item", 0, target); // fall back to the normal lists
            }
        }

        static void Layout()
        {
            _panel = new Rectangle(1280 - 640, 160, 1280, 1000);
            _partRows.Clear();
            _weaponChips.Clear();
            if (_strikeTarget == null)
            {
                return;
            }

            int x = _panel.X + 660, y = _panel.Y + 90;
            foreach (var part in _strikeTarget.BodyParts)
            {
                if (part == null)
                {
                    continue;
                }
                _partRows.Add((new Rectangle(x, y, 560, 34), part));
                y += 38;
                if (y > _panel.Bottom - 230)
                {
                    break;
                }
            }

            var me = Game1.MostRecentPartyTurnArchitect;
            var weapons = new List<Entity>();
            if (me.MainHeldObject != null)
            {
                weapons.Add(me.MainHeldObject);
            }
            if (me.OffHeldObject != null)
            {
                weapons.Add(me.OffHeldObject);
            }
            foreach (var bp in me.BodyParts)
            {
                if (bp?.Type == null)
                {
                    continue;
                }
                string t = bp.Type;
                if (t.Contains("hand") || t.Contains("foot") || t.Contains("head") || t.Contains("claw") || t.Contains("tail")
                    || t.Contains("fang") || t.Contains("horn") || t.Contains("tentacle") || t.Contains("wing") || t.Contains("beak"))
                {
                    weapons.Add(bp);
                }
                if (weapons.Count >= 8)
                {
                    break;
                }
            }
            int wx = _panel.X + 60, wy = _panel.Bottom - 190;
            foreach (var w in weapons)
            {
                string name = WeaponName(w);
                int width = (int)UITheme.Small.MeasureString(Loc.Show(name)).X + 40;
                if (wx + width > _panel.Right - 60)
                {
                    wx = _panel.X + 60;
                    wy += 46;
                }
                _weaponChips.Add((new Rectangle(wx, wy, width, 38), w));
                wx += width + 10;
            }

            _strikeButton = new Rectangle(_panel.Right - 330, _panel.Bottom - 80, 270, 54);
            _cancelButton = new Rectangle(_panel.Right - 560, _panel.Bottom - 80, 210, 54);
        }

        static string WeaponName(Entity w)
        {
            try
            {
                var me = Game1.MostRecentPartyTurnArchitect;
                if (w is Object o && me.BodyParts.Contains(o))
                {
                    return Loc.T("combat_view.my", ("type", o.Type));
                }
                return w.ReferredToNames.Count > 0 ? w.ReferredToNames[0] : (w.Name ?? "weapon");
            }
            catch { return w.Name ?? "weapon"; }
        }

        public static void DrawTargeting(SpriteBatch sb)
        {
            if (!TargetingOpen || _strikeTarget == null)
            {
                return;
            }
            EnsureMasks(_game);
            Layout();
            var font = UITheme.Small;
            var mouse = Game1.currentMouseState;

            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.55f);
            UITheme.Panel(sb, _panel, "Strike " + ShortName(_strikeTarget), true, UITheme.Hostile);

            // Body diagram (humanoid masks where the target has matching parts).
            if (_masks != null && _game?.BodyFrameT != null)
            {
                sb.Draw(_game.BodyFrameT, DiagramOrigin, null, UITheme.EdgeDim, 0f, Vector2.Zero, DiagramScale, SpriteEffects.None, 0f);
                foreach (var part in _strikeTarget.BodyParts)
                {
                    if (part?.Type == null || !_masks.TryGetValue(part.Type, out var mk))
                    {
                        continue;
                    }
                    Color c = IntegrityColor(part.Integrity);
                    if (part == _selectedPart)
                    {
                        c = UITheme.Accent;
                    }
                    else if (part == _hoverPart)
                    {
                        c = Color.Lerp(c, Color.White, 0.5f);
                    }
                    sb.Draw(mk.Tex, DiagramOrigin, null, c, 0f, Vector2.Zero, DiagramScale, SpriteEffects.None, 0f);
                }
                bool humanoid = _strikeTarget.BodyParts.Any(p => p?.Type != null && _masks.ContainsKey(p.Type));
                if (!humanoid)
                {
                    UITheme.TextBlockCentered(sb, font, Loc.En("combat_view.this_creature_s_body_doesn_t"),
                        new Rectangle(_panel.X + 60, _panel.Y + 300, 540, 200), UITheme.TextMuted);
                }
            }

            // Part list
            sb.DrawString(font, Loc.T("combat_view.part"), new Vector2(_panel.X + 690, _panel.Y + 60), UITheme.TextMuted);
            sb.DrawString(font, Loc.T("combat_view.condition"), new Vector2(_panel.X + 930, _panel.Y + 60), UITheme.TextMuted);
            sb.DrawString(font, Loc.T("combat_view.exposure"), new Vector2(_panel.X + 1110, _panel.Y + 60), UITheme.TextMuted);
            foreach (var (r, part) in _partRows)
            {
                bool sel = part == _selectedPart, hov = part == _hoverPart;
                if (sel)
                {
                    UITheme.Fill(sb, r, UITheme.AccentDim * 0.6f);
                }
                else if (hov)
                {
                    UITheme.Fill(sb, r, UITheme.AccentDim * 0.3f);
                }
                UITheme.Diamond(sb, new Vector2(r.X + 14, r.Center.Y), 10, sel ? UITheme.Accent : IntegrityColor(part.Integrity));
                sb.DrawString(font, Loc.Show(part.Type ?? "?"), new Vector2(r.X + 30, r.Y + 7), UITheme.Text);

                // Condition bar, deliberately coarse (5 pips).
                int pips = (int)Math.Ceiling(MathHelper.Clamp(part.Integrity, 0, 100) / 20f);
                for (int k = 0; k < 5; k++)
                    UITheme.Diamond(sb, new Vector2(r.X + 300 + k * 22, r.Center.Y), 14, k < pips ? IntegrityColor(part.Integrity) : UITheme.EdgeDim * 0.6f);
                sb.DrawString(font, Loc.Show("~" + ((int)(Math.Round(part.Exposure / 10.0) * 10)) + "%"), new Vector2(r.X + 450, r.Y + 7), UITheme.TextMuted);
            }

            // Weapons
            sb.DrawString(font, Loc.T("combat_view.with"), new Vector2(_panel.X + 60, _panel.Bottom - 222), UITheme.TextMuted);
            foreach (var (r, w) in _weaponChips)
            {
                bool sel = w == _selectedWeapon;
                bool hov = r.Contains(VirtualMouse());
                UITheme.Panel(sb, r, null, false, sel ? UITheme.Accent : hov ? UITheme.Edge : UITheme.EdgeDim, sel ? new Color(40, 34, 64, 240) : (Color?)null);
                sb.DrawString(font, Loc.Show(WeaponName(w)), new Vector2(r.X + 20, r.Y + 9), sel ? UITheme.Text : UITheme.Text * 0.8f);
            }

            // Buttons
            bool ready = _selectedPart != null && _selectedWeapon != null;
            var vm = VirtualMouse();
            UITheme.ButtonFrame(sb, _cancelButton, _cancelButton.Contains(vm));
            DrawCentered(sb, Loc.T("combat_view.cancel"), _cancelButton, UITheme.Text);
            UITheme.Panel(sb, _strikeButton, null, false, ready ? UITheme.Hostile : UITheme.EdgeDim, ready && _strikeButton.Contains(vm) ? new Color(70, 24, 24, 245) : (Color?)null);
            DrawCentered(sb, (ready ? Loc.T("combat_view.strike") : Loc.T("combat_view.pick_a_part")), _strikeButton, ready ? UITheme.Text : UITheme.TextFaint);

            string hint = Loc.T("combat_view.exact_odds_stay_hidden_exposure_is");
            Vector2 hs = font.MeasureString(Loc.Show(hint));
            sb.DrawString(font, Loc.Show(hint), new Vector2(1280 - hs.X / 2, _panel.Bottom + 16), UITheme.TextFaint);
        }

        static Point VirtualMouse() => InteractionWheel.Mouse;

        static void DrawCentered(SpriteBatch sb, string text, Rectangle r, Color c)
        {
            Vector2 s = UITheme.Small.MeasureString(Loc.Show(text));
            sb.DrawString(UITheme.Small, Loc.Show(text), new Vector2(r.Center.X - s.X / 2, r.Center.Y - s.Y / 2 + 2), c);
        }

        static Color IntegrityColor(int integrity)
        {
            float t = MathHelper.Clamp(integrity / 100f, 0f, 1f);
            return t > 0.5f ? Color.Lerp(UITheme.Notice, UITheme.Success, (t - 0.5f) * 2f) : Color.Lerp(UITheme.Danger, UITheme.Notice, t * 2f);
        }
    }
}
