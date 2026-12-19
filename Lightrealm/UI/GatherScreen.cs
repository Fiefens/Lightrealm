using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Audio;

namespace Lightrealm
{
    public static class GatherScreen
    {
        public static readonly (int Key, string Resource, string Label, Color Color)[] Resources =
        {
            (1, "wood", "Wood", new Color(150, 110, 64)),
            (2, "stone", "Stone", new Color(150, 150, 156)),
            (3, "metal", "Metal", new Color(170, 190, 210)),
            (4, "sand", "Sand", new Color(220, 180, 100)),
            (5, "fiber", "Fiber", new Color(120, 190, 90)),
            (6, "ice", "Ice", new Color(150, 210, 240)),
        };

        public static string ResourceOf(string biome) => biome switch
        {
            "forest" or "lightforest" or "taiga" => "wood",
            "mountain" => "stone",
            "snowpeak" => "metal",
            "desert" => "sand",
            "plains" => "fiber",
            "tundra" or "ice" => "ice",
            _ => null,
        };
        public static string ToolFor(string biome) => biome switch
        {
            "forest" or "lightforest" or "taiga" => "axe",
            "mountain" or "snowpeak" or "tundra" or "ice" => "pickaxe",
            "desert" => "shovel",
            "plains" => Loc.En("game1.scythe_or_sword"),
            _ => null,
        };

        public static int PendingResource;
        public static float YieldMultiplier = 1f;
        public static bool Missed;

        static void Play(SoundEffect s, float volume = 0.6f, float pitch = 0f)
        {
            if (s == null)
            {
                return;
            }
            try { s.Play(volume * (Game1.SoundVolume / 100f), pitch, 0f); } catch { }
        }

        // the sound of a haul of each resource landing in your pack
        public static void PlayHaul(string resource) => Play(resource switch
        {
            "wood" => Game1.Leather,
            "stone" or "metal" => Game1.Metal,
            "ice" or "sand" => Game1.LightMetalOrGlass,
            _ => Game1.Cloth,
        }, 0.55f);

        // swing state
        static int _swingKey;              // 0 = no swing
        static float _pos, _dir = 1, _speed;
        static float _targetCenter, _targetHalf;
        static string _lastGrade; static float _gradeTimer; static Color _gradeColor;
        static float _t;
        static bool _prevDown, _prevSpace;
        static readonly Random _rnd = new Random();

        static readonly Rectangle Panel = new Rectangle(120, 100, 2320, 1240);
        static Rectangle Card(int i) => new Rectangle(200 + (i % 3) * 400, 260 + (i / 3) * 290, 370, 260);
        static readonly Rectangle Track = new Rectangle(240, 960, 1100, 70);
        static readonly Rectangle LeaveButton = new Rectangle(200, 1180, 300, 70);
        public static Rectangle LeaveHitbox => LeaveButton;
        static readonly Rectangle Log = new Rectangle(1440, 230, 920, 880);     // ends above the companion box

        public static bool Swinging => _swingKey != 0;

        public static void DebugSwing(int key, float pos) { StartSwing(key); _pos = pos; _speed = 0; }
        public static void DebugSwingOnTarget(int key) { StartSwing(key); _pos = _targetCenter; _speed = 0; }
        // Test harness: swing at the next update, as if clicked
        public static bool DebugStrikeNext;
        public static float DebugTargetCenter => _targetCenter;

        static void StartSwing(int key)
        {
            _swingKey = key;
            _pos = 0; _dir = 1;
            _speed = 0.75f + (float)_rnd.NextDouble() * 0.35f;      // track lengths per second
            _targetHalf = 0.07f + (float)_rnd.NextDouble() * 0.03f;
            _targetCenter = 0.3f + (float)_rnd.NextDouble() * 0.6f;
            Play(Game1.Holster, 0.45f);                                // readying the tool
        }

        static void Strike()
        {
            float d = Math.Abs(_pos - _targetCenter);
            Missed = false;
            var swings = new[] { Game1.Swing, Game1.Swing2, Game1.Swing3 };
            Play(swings[_rnd.Next(swings.Length)], 0.6f);
            if (d <= _targetHalf * 0.3f)
            {
                YieldMultiplier = 2f;
                _lastGrade = "Perfect!";
                _gradeColor = UITheme.Divine;
                Play(Game1.Parry, 0.6f, 0.2f);
            }
            else if (d <= _targetHalf * 0.65f)
            {
                YieldMultiplier = 1.25f;
                _lastGrade = "Good";
                _gradeColor = UITheme.Success;
                Play(Game1.Block, 0.55f);
            }
            else if (d <= _targetHalf)
            {
                YieldMultiplier = 1f;
                _lastGrade = "Okay";
                _gradeColor = UITheme.Text;
                Play(Game1.Block, 0.4f, -0.3f);
            }
            else
            {
                YieldMultiplier = 0f;
                Missed = true;
                _lastGrade = Loc.En("gather_screen.missed_your_tool_breaks");
                _gradeColor = UITheme.Danger;
                Play(Game1.Shatter, 0.7f);
            }
            _gradeTimer = 1.4f;
            PendingResource = _swingKey;
            _swingKey = 0;
        }

        public static readonly Queue<(int Key, float Mult, bool Missed, int Player)> Injected = new();
        public static int ActingPlayer = -1;
        // Is this party member gathering for the swing being harvested?
        public static bool Gathers(Architect a) => ActingPlayer < 0 || !Multiplayer.Active || Math.Max(0, MultiplayerGame.OwnerOf(a)) == ActingPlayer;

        public static bool Update(Point m, List<Keys> newlyPressed, float dt, string biome)
        {
            bool leave = UpdateCore(m, newlyPressed, dt, biome);
            ActingPlayer = -1;
            if (Multiplayer.Active && !Lightrealm.MultiplayerGame.Applying)
            {
                // every player swings on their own screen
                if (PendingResource != 0)
                {
                    TurnActions.SendGather(PendingResource, YieldMultiplier, Missed);
                }
                PendingResource = 0;
                if (Injected.Count > 0)
                {
                    var (k, mult, missed, who) = Injected.Dequeue();
                    PendingResource = k;
                    YieldMultiplier = mult;
                    Missed = missed;
                    ActingPlayer = who;
                }
            }
            return leave;
        }

        static bool UpdateCore(Point m, List<Keys> newlyPressed, float dt, string biome)
        {
            PendingResource = 0;
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown; _prevDown = down;
            bool space = TurnActions.Keyboard.IsKeyDown(Keys.Space);
            bool spacePress = space && !_prevSpace; _prevSpace = space;

            if (_swingKey != 0)
            {
                _pos += _dir * _speed * dt;
                if (_pos > 1)
                {
                    _pos = 2 - _pos;
                    _dir = -1;
                }
                if (_pos < 0)
                {
                    _pos = -_pos;
                    _dir = 1;
                }
                if (click || spacePress || newlyPressed.Contains(Keys.Enter) || DebugStrikeNext)
                {
                    DebugStrikeNext = false;
                    Strike();
                }
                return false;
            }

            if (click && LeaveButton.Contains(m))
            {
                return true;
            }
            for (int i = 0; i < Resources.Length; i++)
            {
                var r = Resources[i];
                bool pressed = newlyPressed.Contains((Keys)Enum.Parse(typeof(Keys), "D" + r.Key)) || (click && Card(i).Contains(m));
                if (!pressed)
                {
                    continue;
                }
                YieldMultiplier = 1f; Missed = false;
                if (ResourceOf(biome) == r.Resource)
                {
                    StartSwing(r.Key);
                }
                else
                {
                    PendingResource = r.Key; // let the game say why not ("There is no ... here")
                }
            }
            return false;
        }

        static readonly Dictionary<string, string[]> ToolAliases = new() { { "sword", new[] { "longsword", "shortsword" } }, { "axe", new[] { "greataxe", "battle axe", "work axe" } } };

        // whether
        public static bool IsTool(Object o, string req)
        {
            if (o == null || string.IsNullOrEmpty(req))
            {
                return false;
            }
            foreach (string t in req.Split(new[] { ", ", " or " }, StringSplitOptions.RemoveEmptyEntries))
                if (string.Equals(o.Type, t, StringComparison.OrdinalIgnoreCase) || (ToolAliases.TryGetValue(t, out var al) && al.Any(x => string.Equals(o.Type, x, StringComparison.OrdinalIgnoreCase))))
                {
                    return true;
                }
            return false;
        }

        // whether anyone in the party carries or holds a tool that satisfies
        public static bool PartyHasTool(IEnumerable<Architect> party, string req)
            => string.IsNullOrEmpty(req) || party.Any(a => a.Inventory.Any(o => IsTool(o, req)) || IsTool(a.MainHeldObject, req) || IsTool(a.OffHeldObject, req));

        public static (Architect Who, string ToolName) BreakTool(IEnumerable<Architect> party, Architect preferred, string req)
        {
            var order = new List<Architect>();
            if (preferred != null && party.Contains(preferred))
            {
                order.Add(preferred);
            }
            order.AddRange(party.Where(a => a != preferred));
            foreach (var a in order)
            {
                Object tool = IsTool(a.MainHeldObject, req) ? a.MainHeldObject : IsTool(a.OffHeldObject, req) ? a.OffHeldObject : a.Inventory.FirstOrDefault(o => IsTool(o, req));
                if (tool == null)
                {
                    continue;
                }
                string name = (tool.Materials.Count > 0 ? tool.Materials[0].Name + " " : "") + tool.Type;
                if (a.MainHeldObject == tool)
                {
                    a.MainHeldObject = null;
                }
                if (a.OffHeldObject == tool)
                {
                    a.OffHeldObject = null;
                }
                a.Inventory.Remove(tool);
                tool.Delete();
                return (a, name);
            }
            return (null, null);
        }

        public static void Draw(SpriteBatch sb, Point m, float dt, string biome, IEnumerable<Architect> party, List<TextStorage> log)
        {
            _t += dt;
            if (_gradeTimer > 0)
            {
                _gradeTimer -= dt;
            }
            var font = UITheme.Small; var big = UITheme.Large;
            UITheme.Panel(sb, Panel, Loc.En("gather_screen.gathering"), true, null, new Color(8, 8, 14, 245));

            string here = ResourceOf(biome);
            string tool = ToolFor(biome);
            string head = (here == null ? Loc.T("gather_screen.nothing_to_gather_in_this", ("biome", biome)) : Loc.T("gather_screen.this_has_you_need_to_gather", ("biome", biome), ("here", here), ("choice", (tool.StartsWith("a") ? Loc.T("gather_screen.an") : "a ")), ("tool", tool)));
            sb.DrawString(big, Loc.Show(head), new Vector2(200, 180), here == null ? UITheme.TextMuted : UITheme.Text);

            for (int i = 0; i < Resources.Length; i++)
            {
                var r = Resources[i];
                var c = Card(i);
                bool avail = here == r.Resource;
                bool hasTool = avail && PartyHasTool(party, tool);
                bool hov = c.Contains(m) && !Swinging;
                bool active = Swinging && _swingKey == r.Key;
                Color edge = active ? r.Color : avail ? (hov ? r.Color : UITheme.Mute(r.Color, 0.8f, 0.85f)) : UITheme.EdgeDim * 0.7f;
                UITheme.Panel(sb, c, null, false, edge, avail ? (hov ? new Color(26, 24, 36, 250) : new Color(16, 16, 24, 250)) : new Color(10, 10, 14, 230));
                // the resource as a cluster of diamonds
                var ic = new Vector2(c.Center.X, c.Y + 92);
                for (int k = 0; k < 5; k++)
                {
                    float a = k * MathHelper.TwoPi / 5 + (active ? _t * 2 : 0);
                    UITheme.Diamond(sb, ic + new Vector2((float)Math.Cos(a), (float)Math.Sin(a) * 0.6f) * 34, 26, avail ? UITheme.Mute(r.Color, 0.9f, 0.75f) : UITheme.EdgeDim * 0.5f);
                }
                UITheme.Diamond(sb, ic, 40, avail ? r.Color : UITheme.EdgeDim * 0.6f);
                string label = "[" + r.Key + "] " + r.Label;
                var ls = big.MeasureString(Loc.Show(label));
                sb.DrawString(big, Loc.Show(label), new Vector2(c.Center.X - ls.X / 2, c.Y + 150), avail ? UITheme.Text : UITheme.TextFaint);
                string sub = (!avail ? Loc.T("gather_screen.not_found_here") : (hasTool ? Loc.T("gather_screen.click_to_gather") : (tool.StartsWith("a") ? (Loc.En("gather_screen.needs_an") + " ") : (Loc.En("gather_screen.needs_a") + " ")) + tool));
                var ss = font.MeasureString(Loc.Show(sub));
                sb.DrawString(font, Loc.Show(sub), new Vector2(c.Center.X - ss.X / 2, c.Y + 200), !avail ? UITheme.TextFaint : hasTool ? UITheme.Success : UITheme.Notice);
            }

            // the swing track
            var tr = Track;
            UITheme.Panel(sb, new Rectangle(tr.X - 30, tr.Y - 70, tr.Width + 60, tr.Height + 110), null, false, Swinging ? UITheme.Accent : UITheme.EdgeDim, new Color(12, 12, 18, 250));
            string ti = (Swinging ? Loc.T("gather_screen.click_or_space_on_the_target") : (_gradeTimer > 0 ? _lastGrade : Loc.T("gather_screen.pick_a_resource_to_swing")));
            var tis = big.MeasureString(Loc.Show(ti));
            sb.DrawString(big, Loc.Show(ti), new Vector2(tr.Center.X - tis.X / 2, tr.Y - 56), Swinging ? UITheme.Text : _gradeTimer > 0 ? _gradeColor * Math.Min(1f, _gradeTimer * 2) : UITheme.TextMuted);
            UITheme.Fill(sb, new Rectangle(tr.X, tr.Center.Y - 4, tr.Width, 8), UITheme.EdgeDim * 0.6f);
            if (Swinging)
            {
                Color rc = Resources.First(x => x.Key == _swingKey).Color;
                // target silhouette: a dark bar with a brighter sweet spot
                int tx0 = tr.X + (int)((_targetCenter - _targetHalf) * tr.Width), tw = (int)(_targetHalf * 2 * tr.Width);
                UITheme.Fill(sb, new Rectangle(tx0, tr.Y + 6, tw, tr.Height - 12), rc * 0.25f);
                UITheme.Outline(sb, new Rectangle(tx0, tr.Y + 6, tw, tr.Height - 12), rc * 0.8f, 2);
                int sw = (int)(_targetHalf * 0.6f * tr.Width);
                UITheme.Fill(sb, new Rectangle(tr.X + (int)(_targetCenter * tr.Width) - sw / 2, tr.Y + 14, sw, tr.Height - 28), rc * 0.55f);
                // the marker
                int mx = tr.X + (int)(_pos * tr.Width);
                UITheme.Fill(sb, new Rectangle(mx - 4, tr.Y - 6, 8, tr.Height + 12), Color.White);
                UITheme.Diamond(sb, new Vector2(mx, tr.Y - 10), 18, Color.White);
            }

            // leave
            bool lh = LeaveButton.Contains(m) && !Swinging;
            UITheme.Panel(sb, LeaveButton, null, false, lh ? UITheme.Notice : UITheme.Edge, lh ? new Color(40, 34, 20, 250) : new Color(14, 14, 20, 250));
            var lvs = big.MeasureString(Loc.T("gather_screen.x_leave"));
            sb.DrawString(big, Loc.T("gather_screen.x_leave"), new Vector2(LeaveButton.Center.X - lvs.X / 2, LeaveButton.Center.Y - lvs.Y / 2 + 2), UITheme.Text);
            sb.DrawString(font, Loc.T("gather_screen.better_timing_brings_back_more_missing"), new Vector2(LeaveButton.Right + 30, LeaveButton.Center.Y - font.LineSpacing / 2f), UITheme.TextMuted);

            // log
            UITheme.Panel(sb, Log, Loc.En("gather_screen.haul"), false, null, new Color(10, 10, 16, 245));
            int line = 0;
            foreach (var t in Enumerable.Reverse(log).Take(30))
            {
                foreach (var l in UITheme.Wrap(font, t.Display, Log.Width - 60))
                {
                    if (line >= 28)
                    {
                        break;
                    }
                    sb.DrawString(font, Loc.Show(l), new Vector2(Log.X + 30, Log.Y + 60 + line * (font.LineSpacing + 4)), t.Color);
                    line++;
                }
            }
        }
    }
}
