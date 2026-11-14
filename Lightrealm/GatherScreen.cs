using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Audio;

namespace Lightrealm
{
    /// <summary>
    /// The gathering screen (world map, "Stop and gather"): one card per raw resource, lit when this land has it.
    /// Picking one (click or 1-6) starts a swing: a marker sweeps along a track with a target silhouette on it,
    /// and you click (or press Space) as it crosses the target. Timing scales the haul:
    /// perfect x2, good x1.25, okay x1; a miss breaks the swinger's tool and gathers nothing. The harvest itself is Game1's gathering code, which reads
    /// <see cref="PendingResource"/> and <see cref="YieldMultiplier"/>.
    /// </summary>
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

        /// <summary>Which biome gives which resource (the same as the harvesting code), and the tool it needs.</summary>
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
            "plains" => "scythe or sword",
            _ => null,
        };

        /// <summary>Set when a swing lands: the resource key (1-6) to harvest this frame, and how well it went.</summary>
        public static int PendingResource;
        public static float YieldMultiplier = 1f;
        /// <summary>The swing missed the target entirely: the swinger's tool breaks and nothing is gathered.</summary>
        public static bool Missed;

        static void Play(SoundEffect s, float volume = 0.6f, float pitch = 0f)
        {
            if (s == null) return;
            try { s.Play(volume * (Game1.SoundVolume / 100f), pitch, 0f); } catch { }
        }

        /// <summary>The sound of a haul of each resource landing in your pack.</summary>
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
        static readonly Rectangle Log = new Rectangle(1440, 230, 920, 880);     // ends above the companion box

        public static bool Swinging => _swingKey != 0;

        /// <summary>Test harness: start a swing and park the marker at a fraction of the track.</summary>
        public static void DebugSwing(int key, float pos) { StartSwing(key); _pos = pos; _speed = 0; }
        /// <summary>Test harness: swing at the next update, as if clicked.</summary>
        public static bool DebugStrikeNext;
        /// <summary>Test harness: where the target is, so a test can aim at it or away from it.</summary>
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
            if (d <= _targetHalf * 0.3f) { YieldMultiplier = 2f; _lastGrade = "Perfect!"; _gradeColor = UITheme.Divine; Play(Game1.Parry, 0.6f, 0.2f); }
            else if (d <= _targetHalf * 0.65f) { YieldMultiplier = 1.25f; _lastGrade = "Good"; _gradeColor = UITheme.Success; Play(Game1.Block, 0.55f); }
            else if (d <= _targetHalf) { YieldMultiplier = 1f; _lastGrade = "Okay"; _gradeColor = UITheme.Text; Play(Game1.Block, 0.4f, -0.3f); }
            else { YieldMultiplier = 0f; Missed = true; _lastGrade = "Missed! Your tool breaks."; _gradeColor = UITheme.Danger; Play(Game1.Shatter, 0.7f); }
            _gradeTimer = 1.4f;
            PendingResource = _swingKey;
            _swingKey = 0;
        }

        /// <summary>Multiplayer: the host's swing result, applied on every copy (set by the shared action).</summary>
        public static (int Key, float Mult, bool Missed)? Injected;

        /// <summary>Called from Game1's gathering update before the harvest code. Returns true to leave.</summary>
        public static bool Update(Point m, List<Keys> newlyPressed, float dt, string biome)
        {
            bool leave = UpdateCore(m, newlyPressed, dt, biome);
            if (Multiplayer.Active && !Lightrealm.MultiplayerGame.Applying)
            {
                // only the host's swing counts, and it reaches every copy as an action; each copy's own swing is just for show
                if (PendingResource != 0 && Multiplayer.IsHost) TurnActions.SendGather(PendingResource, YieldMultiplier, Missed);
                PendingResource = 0;
                if (Injected is var (k, mult, missed)) { PendingResource = k; YieldMultiplier = mult; Missed = missed; Injected = null; }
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
                if (_pos > 1) { _pos = 2 - _pos; _dir = -1; }
                if (_pos < 0) { _pos = -_pos; _dir = 1; }
                if (click || spacePress || newlyPressed.Contains(Keys.Enter) || DebugStrikeNext) { DebugStrikeNext = false; Strike(); }
                return false;
            }

            if (click && LeaveButton.Contains(m)) return true;
            for (int i = 0; i < Resources.Length; i++)
            {
                var r = Resources[i];
                bool pressed = newlyPressed.Contains((Keys)Enum.Parse(typeof(Keys), "D" + r.Key)) || (click && Card(i).Contains(m));
                if (!pressed) continue;
                YieldMultiplier = 1f; Missed = false;
                if (ResourceOf(biome) == r.Resource) StartSwing(r.Key);
                else PendingResource = r.Key;           // let the game say why not ("There is no ... here")
            }
            return false;
        }

        static readonly Dictionary<string, string[]> ToolAliases = new() { { "sword", new[] { "longsword", "shortsword" } }, { "axe", new[] { "greataxe", "battle axe", "work axe" } } };

        /// <summary>Whether <paramref name="o"/> satisfies a tool requirement like "scythe or sword".</summary>
        public static bool IsTool(Object o, string req)
        {
            if (o == null || string.IsNullOrEmpty(req)) return false;
            foreach (string t in req.Split(new[] { ", ", " or " }, StringSplitOptions.RemoveEmptyEntries))
                if (string.Equals(o.Type, t, StringComparison.OrdinalIgnoreCase) || (ToolAliases.TryGetValue(t, out var al) && al.Any(x => string.Equals(o.Type, x, StringComparison.OrdinalIgnoreCase))))
                    return true;
            return false;
        }

        /// <summary>Whether anyone in the party carries or holds a tool that satisfies <paramref name="req"/> ("scythe or sword").</summary>
        public static bool PartyHasTool(IEnumerable<Architect> party, string req)
            => string.IsNullOrEmpty(req) || party.Any(a => a.Inventory.Any(o => IsTool(o, req)) || IsTool(a.MainHeldObject, req) || IsTool(a.OffHeldObject, req));

        /// <summary>
        /// A missed swing: the swinger's tool breaks. The swinger is <paramref name="preferred"/> if they have a tool
        /// (a held one first), else the first party member who does. The tool is removed and deleted.
        /// Returns who broke what, or (null, null) if nobody had a tool.
        /// </summary>
        public static (Architect Who, string ToolName) BreakTool(IEnumerable<Architect> party, Architect preferred, string req)
        {
            var order = new List<Architect>();
            if (preferred != null && party.Contains(preferred)) order.Add(preferred);
            order.AddRange(party.Where(a => a != preferred));
            foreach (var a in order)
            {
                Object tool = IsTool(a.MainHeldObject, req) ? a.MainHeldObject : IsTool(a.OffHeldObject, req) ? a.OffHeldObject : a.Inventory.FirstOrDefault(o => IsTool(o, req));
                if (tool == null) continue;
                string name = (tool.Materials.Count > 0 ? tool.Materials[0].Name + " " : "") + tool.Type;
                if (a.MainHeldObject == tool) a.MainHeldObject = null;
                if (a.OffHeldObject == tool) a.OffHeldObject = null;
                a.Inventory.Remove(tool);
                tool.Delete();
                return (a, name);
            }
            return (null, null);
        }

        public static void Draw(SpriteBatch sb, Point m, float dt, string biome, IEnumerable<Architect> party, List<TextStorage> log)
        {
            _t += dt;
            if (_gradeTimer > 0) _gradeTimer -= dt;
            var font = UITheme.Small; var big = UITheme.Large;
            UITheme.Panel(sb, Panel, "Gathering", true, null, new Color(8, 8, 14, 245));

            string here = ResourceOf(biome);
            string tool = ToolFor(biome);
            string head = here == null ? "Nothing to gather in this " + biome + "." : "This " + biome + " has " + here + ". You need " + (tool.StartsWith("a") ? "an " : "a ") + tool + " to gather it.";
            sb.DrawString(big, head, new Vector2(200, 180), here == null ? UITheme.TextMuted : UITheme.Text);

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
                var ls = big.MeasureString(label);
                sb.DrawString(big, label, new Vector2(c.Center.X - ls.X / 2, c.Y + 150), avail ? UITheme.Text : UITheme.TextFaint);
                string sub = !avail ? "not found here" : hasTool ? "click to gather" : (tool.StartsWith("a") ? "needs an " : "needs a ") + tool;
                var ss = font.MeasureString(sub);
                sb.DrawString(font, sub, new Vector2(c.Center.X - ss.X / 2, c.Y + 200), !avail ? UITheme.TextFaint : hasTool ? UITheme.Success : UITheme.Notice);
            }

            // the swing track
            var tr = Track;
            UITheme.Panel(sb, new Rectangle(tr.X - 30, tr.Y - 70, tr.Width + 60, tr.Height + 110), null, false, Swinging ? UITheme.Accent : UITheme.EdgeDim, new Color(12, 12, 18, 250));
            string ti = Swinging ? "Click (or Space) on the target! A miss breaks your tool." : _gradeTimer > 0 ? _lastGrade : "Pick a resource to swing";
            var tis = big.MeasureString(ti);
            sb.DrawString(big, ti, new Vector2(tr.Center.X - tis.X / 2, tr.Y - 56), Swinging ? UITheme.Text : _gradeTimer > 0 ? _gradeColor * Math.Min(1f, _gradeTimer * 2) : UITheme.TextMuted);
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
            var lvs = big.MeasureString("[X] Leave");
            sb.DrawString(big, "[X] Leave", new Vector2(LeaveButton.Center.X - lvs.X / 2, LeaveButton.Center.Y - lvs.Y / 2 + 2), UITheme.Text);
            sb.DrawString(font, "Better timing brings back more. Missing the target breaks your tool.", new Vector2(LeaveButton.Right + 30, LeaveButton.Center.Y - font.LineSpacing / 2f), UITheme.TextMuted);

            // log
            UITheme.Panel(sb, Log, "Haul", false, null, new Color(10, 10, 16, 245));
            int line = 0;
            foreach (var t in Enumerable.Reverse(log).Take(30))
            {
                foreach (var l in UITheme.Wrap(font, t.Data, Log.Width - 60))
                {
                    if (line >= 28) break;
                    sb.DrawString(font, l, new Vector2(Log.X + 30, Log.Y + 60 + line * (font.LineSpacing + 4)), t.Color);
                    line++;
                }
            }
        }
    }
}
