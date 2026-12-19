using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;

namespace Lightrealm
{
    public static class AlbumVisualizer
    {
        public const string State = "albumvisualizer";

        public static readonly HashSet<string> EntryStates = new() { "partyturn", "mainscreen" };

        // hooks Game1 fills in (it owns these)
        public static Action<Architect, int, int, double, bool> DrawCharacter;
        public static Action<SpriteBatch, Rectangle, Color, SpriteEffects> DrawGroundTile;

        // layout (2560 x 1440 virtual pixels)
        const int W = 2560, H = 1440;

        // the platform
        const string PlatformAsset = "Playarea/platforms/forest";
        static readonly Rectangle PlatformSrc = new(195, 203, 250, 116);   // the art plus a little margin
        const float PlatTexCX = 320f, PlatTexCY = 251f, PlatTexRX = 121f, PlatTexRY = 44f;
        const int PlatScale = 9;
        // Where the centre of the grass top lands on screen
        const int PlatCX = 84, PlatCY = 1421;
        const float PlatRX = PlatTexRX * PlatScale, PlatRY = PlatTexRY * PlatScale;

        // the three stand together on the top-right of the grass
        static readonly float[] FootAngles = { 304f, 318f, 336f };
        static readonly float[] FootInsets = { 0.80f, 0.80f, 0.80f };      // 1 = right on the rim

        const double FigureScale = 0.56;             // 168 x 560 body box
        const int FigureHeight = (int)(1000 * FigureScale);
        const int FeetSink = 8;                      // the soles sit a touch into the ground
        const int FigureHalfWidth = (int)(150 * FigureScale);   // box start -> centre of the feet

        // Bottom-right banner block
        const int BannerRight = 2440, BannerTop = 1000, BannerWidth = 640;

        static Texture2D _platform;

        static Vector2 FootPoint(int figure)
        {
            float a = MathHelper.ToRadians(FootAngles[figure]);
            float k = FootInsets[figure];
            return new Vector2(PlatCX + PlatRX * k * (float)Math.Cos(a), PlatCY + PlatRY * k * (float)Math.Sin(a));
        }

        static Texture2D BuildPlatform(GraphicsDevice gd, Texture2D src, Rectangle r, int k)
        {
            var px = new Color[src.Width * src.Height];
            src.GetData(px);
            int ow = r.Width * k, oh = r.Height * k;
            var outPx = new Color[ow * oh];
            for (int y = 0; y < oh; y++)
            {
                int sy = r.Y + y / k;
                for (int x = 0; x < ow; x++) outPx[y * ow + x] = px[sy * src.Width + r.X + x / k];
            }
            var t = new Texture2D(gd, ow, oh);
            t.SetData(outPx);
            return t;
        }

        // state
        static bool _active, _chordHeld;
        static string _returnState = "partyturn";
        static float _masterVolumeBefore = 1f;
        static float _time;
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static double _lastUpdate, _lastDraw;

        // entry / exit
        public static void Update(Game1 game)
        {
            var kb = Keyboard.GetState();
            bool chord = kb.IsKeyDown(Keys.F5) && kb.IsKeyDown(Keys.F12);
            bool fresh = chord && !_chordHeld;       // fires once, when the second key lands
            _chordHeld = chord;

            if (_active && Game1.GameState != State)
            {
                Leave(false);
                return;
            } // something else switched screens

            if (Game1.GameState == State)
            {
                Tick(game);
                return;
            }
            if (fresh && EntryStates.Contains(Game1.GameState))
            {
                Enter(game);
            }
        }

        static void Enter(Game1 game)
        {
            if (Game1.GameWorld == null)
            {
                return;
            }
            EnsureCast();
            _platform ??= BuildPlatform(game.GraphicsDevice, game.Content.Load<Texture2D>(PlatformAsset), PlatformSrc, PlatScale);

            _returnState = Game1.GameState;
            _time = 0;
            _lastUpdate = _lastDraw = _clock.Elapsed.TotalSeconds;
            _masterVolumeBefore = SoundEffect.MasterVolume;
            SilenceGame();
            BuildScene();
            _structures = StructureArt.Items.Where(StructureArt.Has).ToList();
            _structureIndex = _structures.Count > 0 ? new Random().Next(_structures.Count) : 0;
            Loopback.Start();
            _active = true;
            Game1.GameState = State;
        }

        static void Leave(bool restoreScreen)
        {
            _active = false;
            Loopback.Stop();
            SoundEffect.MasterVolume = _masterVolumeBefore;
            if (restoreScreen)
            {
                Game1.GameState = _returnState;
            }
        }

        static void SilenceGame()
        {
            if (SoundEffect.MasterVolume != 0f)
            {
                SoundEffect.MasterVolume = 0f;
            }
            if (MediaPlayer.State != MediaState.Stopped)
            {
                MediaPlayer.Stop();
            }
        }

        // per-frame logic
        static void Tick(Game1 game)
        {
            double now = _clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, now - _lastUpdate);
            _lastUpdate = now;
            _time += dt;

            if (game.KeysNewlyPressed.Contains(Keys.Escape))
            {
                ScreenKit.Consume(game);
                Leave(true);
                return;
            }

            SilenceGame();
            StepStructure(game);
            Loopback.Pump(dt);
            KeepAnimating((float)now);
            ScreenKit.Consume(game);   // nothing underneath hears the keyboard or the mouse
        }

        // the cast
        static Architect _nightfell, _luminarch, _archaix;
        static World _castWorld;
        static string _castId;

        // the nightfell holds the rig's TURNED pose
        const float CastHoldFrom = 0.33f, CastHoldTo = 0.60f;
        static readonly Color SpellLime = new Color(0, 255, 0);   // the spell's motes and core: bright lime green

        static void EnsureCast()
        {
            var world = Game1.GameWorld;
            if (_castWorld == world && _nightfell != null)
            {
                return;
            }

            // Building Architects rolls the world's dice
            var realRnd = world.rnd;
            world.rnd = new SerializableRandom(0x0A1B0);
            try
            {
                var steel = world.Metals.FirstOrDefault(m => m.Name == "steel" && Game1.ColorConverter.ContainsKey(m.Color ?? ""))
                         ?? world.Metals.FirstOrDefault(m => Game1.ColorConverter.ContainsKey(m.Color ?? ""))
                         ?? world.Metals[0];
                var cloth = world.Cloths[0];

                _nightfell = Make(world, "nightfell", "male", hair: 1 /* windswept */, brand: "watcher", brandColor: "blue", id: 900001);
                Wear(_nightfell, cloth, ("hood", "black"), ("longsleeve shirt", "gray"), ("pants", "black"),
                     ("left boot", "black"), ("right boot", "black"), ("left glove", "black"), ("right glove", "black"));
                Hold(_nightfell, main: Weapon("longsword", steel), off: null);

                _luminarch = Make(world, "luminarch", "female", hair: 0, brand: Loc.En("world.guardian"), brandColor: "yellow", id: 900002);
                Wear(_luminarch, cloth, ("shortsleeve shirt", null), ("pants", "brown"), ("left boot", "brown"), ("right boot", "brown"));
                Hold(_luminarch, main: Weapon("shield", steel), off: Weapon("pike", steel));

                _archaix = Make(world, "archaix", "male", hair: 3, brand: "arc", brandColor: "purple", id: 900003);
                Wear(_archaix, cloth, ("robe", "purple"));
            }
            finally { world.rnd = realRnd; }

            _castWorld = world;
            _castId = FirstTaken(_archaix, "animatecast", "extractcast", "waterboltcast", "flashflamecast", "iceshockcast", "chaosflarecast");

            Architect Make(World w, string raceName, string sex, int hair, string brand, string brandColor, int id)
            {
                var race = w.HumanoidRaces.FirstOrDefault(r => r.Name == raceName) ?? w.HumanoidRaces[0];
                var a = new Architect("", sex, race, 25, "mercenary", new EntityList<Object>(), null, null, null, "", 1, false);
                w.UniqueNameCatalogue.Remove(a.FalsifiedName);   // the constructor registered a name; these aren't citizens
                a.ID = id;                                       // distinct hair/blink rhythms, distinct rig state
                a.Name = "the " + raceName;
                a.PopulateSelf(false);
                a.MainInteractionAppendage = a.FindBodyPart(a.Race.MainInteractionAppendage);   // right-handed, always
                a.OffInteractionAppendage = a.FindBodyPart(a.Race.OffInteractionAppendage);
                a.Clothing.Clear();
                a.HairID = hair;
                a.Brand = brand;
                a.BrandColor = brandColor;
                return a;
            }

            void Wear(Architect a, Material fabric, params (string type, string dye)[] pieces)
            {
                foreach (var (type, dye) in pieces)
                {
                    var o = new Object(null, type, new EntityList<Material>() { fabric }, null);
                    if (dye != null)
                    {
                        o.DyedColor = dye;
                    }
                    a.Clothing.Add(o);
                }
            }

            Object Weapon(string type, Material m) => new Object(null, type, new EntityList<Material>() { m }, null);

            void Hold(Architect a, Object main, Object off) { a.MainHeldObject = main; a.OffHeldObject = off; }
        }

        static string FirstTaken(Architect a, params string[] ids)
        {
            foreach (var id in ids)
            {
                if (Rig.RigPlayer.Takes(a, id))
                {
                    return id;
                }
            }
            return ids[0];
        }

        static void KeepAnimating(float now)
        {
            // CombatCycles > 0 is what puts a humanoid on the rig's ready stance in the field.
            foreach (var a in new[] { _nightfell, _luminarch, _archaix }) a.CombatCycles = 1000;

            Rig.RigPlayer.Hold(_nightfell, "turned", 0f, 1f);
            Rig.RigPlayer.Hold(_archaix, _castId, CastHoldFrom, CastHoldTo, SpellLime);
        }

        // scene data
        struct Star { public Vector2 Pos; public float Size, Base, Phase, Rate; public int Band; }
        struct Drop { public Vector2 Pos; public float Speed, Length, Alpha; public bool Front; }

        static Star[] _stars;
        static Drop[] _drops;
        static Random _rng;

        const int BackDrops = 0, FrontDrops = 0;
        static readonly Vector2 RainDir = Vector2.Normalize(new Vector2(-0.09f, 1f));

        static void BuildScene()
        {
            _rng = new Random(20261117);   // its own dice; never the world's

            var stars = new List<Star>();
            while (stars.Count < 260)
            {
                var p = new Vector2(_rng.Next(0, W), _rng.Next(0, 1150));
                bool hero = stars.Count % 22 == 0;                          // a few larger, still faint
                stars.Add(new Star
                {
                    Pos = p,
                    Size = hero ? 11 + (float)_rng.NextDouble() * 6 : 3 + (float)_rng.NextDouble() * 5,
                    Base = hero ? 0.16f : 0.07f + (float)_rng.NextDouble() * 0.14f,
                    Phase = (float)_rng.NextDouble() * 6.283f,
                    Band = _rng.Next(4),
                    Rate = 0.35f + (float)_rng.NextDouble() * 0.5f   // each star's own slow cycle: about 7 to 18 seconds
                });
            }
            _stars = stars.ToArray();

            _drops = new Drop[BackDrops + FrontDrops];
            for (int i = 0; i < _drops.Length; i++)
            {
                _drops[i] = NewDrop(i >= BackDrops);
                _drops[i].Pos.Y = (float)_rng.NextDouble() * H;   // already mid-fall on the first frame
            }
        }

        static Drop NewDrop(bool front)
        {
            float speed = (front ? 1500f : 1150f) * (0.85f + (float)_rng.NextDouble() * 0.3f);
            return new Drop
            {
                Front = front,
                Speed = speed,
                Length = front ? 70 + _rng.Next(50) : 34 + _rng.Next(34),
                Alpha = front ? 0.20f + (float)_rng.NextDouble() * 0.15f : 0.10f + (float)_rng.NextDouble() * 0.14f,
                Pos = new Vector2(_rng.Next(-200, W + 400), -_rng.Next(20, 400))
            };
        }

        // drawing
        public static void Draw(SpriteBatch sb, Game1 game)
        {
            if (_stars == null)
            {
                BuildScene();
            }

            double now = _clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, now - _lastDraw);
            _lastDraw = now;
            StepRain(dt);

            DrawSky(sb);
            DrawStars(sb);
            DrawRain(sb, front: false);
            DrawSpire(sb);
            // the pre-enlarged texture goes down 1:1 at whole pixels, so it stays crisp
            int x = (int)(PlatCX + (PlatformSrc.X - PlatTexCX) * PlatScale);
            int y = (int)(PlatCY + (PlatformSrc.Y - PlatTexCY) * PlatScale);
            // a cool, rain-lit cast over the daylight grass
            sb.Draw(_platform, new Vector2(x, y), new Color(165, 185, 235));
            DrawStructure(sb, game);
            DrawFigures(sb);
            DrawRain(sb, front: true);
            DrawBanner(sb, game);

            float fade = 1f - MathHelper.Clamp(_time / 1.6f, 0f, 1f);   // in from black
            if (fade > 0f)
            {
                UITheme.Fill(sb, new Rectangle(0, 0, W, H), Color.Black * fade);
            }
        }

        static void StepRain(float dt)
        {
            for (int i = 0; i < _drops.Length; i++)
            {
                ref var d = ref _drops[i];
                d.Pos += RainDir * d.Speed * dt;
                if (d.Pos.Y - d.Length > H || d.Pos.X < -300)
                {
                    bool front = d.Front;
                    d = NewDrop(front);
                }
            }
        }

        static void DrawSky(SpriteBatch sb)
        {
            var top = new Color(3, 4, 12); var bottom = new Color(16, 22, 46);
            const int step = 24;
            for (int y = 0; y < H; y += step)
                UITheme.Fill(sb, new Rectangle(0, y, W, step), Color.Lerp(top, bottom, (float)y / H));

            // a pale moon-glow behind the rain; it breathes with the low end
            if (UITheme.DiamondGlow != null)
            {
                float bass = Loopback.Levels[0];
                float size = 720 + bass * 60;
                var c = new Color(120, 140, 210) * (0.10f + bass * 0.05f);
                sb.Draw(UITheme.DiamondGlow, new Rectangle((int)(2020 - size / 2), (int)(250 - size / 2), (int)size, (int)size), c);
            }
        }

        static void DrawStars(SpriteBatch sb)
        {
            foreach (var s in _stars)
            {
                // each star slowly twinkles in and out of existence on its own cycle
                float w = 0.5f + 0.5f * (float)Math.Sin(_time * s.Rate + s.Phase);
                float t = MathHelper.Clamp((w - 0.3f) / 0.55f, 0f, 1f);
                float v = t * t * (3f - 2f * t);
                if (v <= 0.004f)
                {
                    continue;
                }

                float a = v * (0.25f + s.Base * 1.2f);
                float size = s.Size * (0.5f + 0.6f * v);

                var c = new Color(190, 205, 255);
                if (UITheme.DiamondGlow != null && v > 0.4f)
                {
                    sb.Draw(UITheme.DiamondGlow, new Rectangle((int)(s.Pos.X - size * 1.2f), (int)(s.Pos.Y - size * 1.2f), (int)(size * 2.4f), (int)(size * 2.4f)), c * (a * 0.3f));
                }
                UITheme.Diamond(sb, s.Pos, size, c * a);
            }
        }

        static void DrawRain(SpriteBatch sb, bool front)
        {
            float shimmer = 1f + Loopback.Levels[3] * 0.2f;   // the high end makes the rain glint
            // the game's rain
            var tint = front ? new Color(190, 212, 250) : new Color(170, 196, 236);
            float w = front ? 9f : 6f;
            int start = front ? BackDrops : 0, end = front ? _drops.Length : BackDrops;
            for (int i = start; i < end; i++)
            {
                var d = _drops[i];
                float a = front ? 0.6f : 0.45f;
                UITheme.Ring(sb, d.Pos, w, w * 4f, tint * Math.Min(0.9f, a * shimmer));
            }
        }

        static void DrawFigures(SpriteBatch sb)
        {
            if (DrawCharacter == null || _nightfell == null)
            {
                return;
            }

            var feet = new[] { FootPoint(0), FootPoint(1), FootPoint(2) };

            // back to front
            DrawCharacter(_nightfell, (int)feet[0].X - FigureHalfWidth, (int)feet[0].Y - FigureHeight + FeetSink, FigureScale, true);
            DrawCharacter(_luminarch, (int)feet[1].X - FigureHalfWidth, (int)feet[1].Y - FigureHeight + FeetSink, FigureScale, false);
            DrawCharacter(_archaix, (int)feet[2].X - FigureHalfWidth, (int)feet[2].Y - FigureHeight + FeetSink, FigureScale, false);
        }

        // the spire (from the game's spire backdrop)
        // the interior "spire" backdrop
        static void DrawSpire(SpriteBatch sb)
        {
            var glass = new Color(190, 225, 255);
            var apex = new Vector2(2060, 110);
            var left = new Vector2(1760, 1000);
            var right = new Vector2(2360, 1000);
            float pulse = 1f + Loopback.Levels[1] * 0.12f + Loopback.Beat * 0.03f;

            // moon-like glow around the tip
            if (UITheme.DiamondGlow != null)
            {
                float g = 360 + Loopback.Levels[0] * 40;
                sb.Draw(UITheme.DiamondGlow, new Rectangle((int)(apex.X - g / 2), (int)(apex.Y + 60 - g / 2), (int)g, (int)g), new Color(150, 190, 255) * 0.16f);
            }

            SpireChain(sb, apex, left, 24f, 18f, glass, 0.75f * pulse);
            SpireChain(sb, apex, right, 24f, 18f, glass, 0.75f * pulse);
            for (int f = 1; f < 4; f++)
                SpireChain(sb, apex, Vector2.Lerp(left, right, f / 4f), 34f, 10f, glass, 0.25f * pulse);

            // the tip: a bright diamond
            UITheme.Diamond(sb, apex, 30 * pulse, glass * 0.6f);

            // the purple ring, back half then front half, turning
            var center = new Vector2(2060, 400);
            const float rx = 150f, ry = 30f;
            var purple = new Color(170, 90, 255);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int k = 0; k < 36; k++)
                {
                    float ang = k / 36f * MathHelper.TwoPi + _time * 0.5f;
                    bool front = Math.Sin(ang) > 0;
                    if (front != (pass == 1))
                    {
                        continue;
                    }
                    var p = center + new Vector2((float)Math.Cos(ang) * rx, (float)Math.Sin(ang) * ry);
                    UITheme.Ring(sb, p, (front ? 22 : 16) * pulse, purple * (front ? 0.95f : 0.45f));
                }
            }
        }

        static void SpireChain(SpriteBatch sb, Vector2 a, Vector2 b, float spacing, float size, Color c, float alpha)
        {
            int n = Math.Max(1, (int)(Vector2.Distance(a, b) / spacing));
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;
                var p = Vector2.Lerp(a, b, u);
                p += new Vector2((float)Math.Sin(_time * 0.9f + i * 1.3f), (float)Math.Cos(_time * 0.7f + i * 0.9f)) * 1.5f;
                float fade = 1f - 0.85f * u * u;
                UITheme.Ring(sb, p, size, c * Math.Min(1f, alpha * fade));
            }
        }

        // the structure behind them
        // Any structure from the game's structure sheet
        static List<string> _structures;
        static int _structureIndex;
        static readonly Dictionary<string, Texture2D> _structureTex = new();
        const float StructAngle = 295f, StructInset = 0.62f;
        const int StructOffFrac = 4;

        static void StepStructure(Game1 game)
        {
            if (_structures == null || _structures.Count == 0)
            {
                return;
            }
            if (game.KeysNewlyPressed.Contains(Keys.Right))
            {
                _structureIndex = (_structureIndex + 1) % _structures.Count;
            }
            if (game.KeysNewlyPressed.Contains(Keys.Left))
            {
                _structureIndex = (_structureIndex + _structures.Count - 1) % _structures.Count;
            }
        }

        static Texture2D StructureTexture(GraphicsDevice gd, string key)
        {
            if (_structureTex.TryGetValue(key, out var t) && !t.IsDisposed)
            {
                return t;
            }
            var src = StructureArt.Get(key, Color.Gray);
            var px = new Color[src.Width * src.Height];
            src.GetData(px);
            int cell = StructureArt.Cell, from = StructureArt.PixelScale, k = PlatScale;
            var outPx = new Color[cell * k * cell * k];
            for (int y = 0; y < cell * k; y++)
            {
                int sy = (y / k) * from;
                for (int x = 0; x < cell * k; x++) outPx[y * cell * k + x] = px[sy * src.Width + (x / k) * from];
            }
            t = new Texture2D(gd, cell * k, cell * k);
            t.SetData(outPx);
            _structureTex[key] = t;
            return t;
        }

        static void DrawStructure(SpriteBatch sb, Game1 game)
        {
            if (_structures == null || _structures.Count == 0)
            {
                return;
            }
            string key = _structures[_structureIndex];
            var tex = StructureTexture(sb.GraphicsDevice, key);

            float a = MathHelper.ToRadians(StructAngle);
            float fx = PlatCX + PlatRX * StructInset * (float)Math.Cos(a);
            float fy = PlatCY + PlatRY * StructInset * (float)Math.Sin(a);
            int x = -tex.Width * StructOffFrac / 9;      // 4/9 of its width is off the left edge of the screen
            int y = (int)fy - 79 * PlatScale;          // the art's foot row (StructureArt.FootRow)
            sb.Draw(tex, new Vector2(x, y), new Color(190, 205, 245));   // the same cool, rain-lit cast as the platform

            // a faint hint of which one it is, and that the arrows change it
            //string label = "<  " + key + "  >";
            //var font = Game1.Shibafont;
            //sb.DrawString(font, label, new Vector2(40, 40), UITheme.TextMuted * 0.45f, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
        }

        static void DrawBanner(SpriteBatch sb, Game1 game)
        {
            float glow = 0.92f + Loopback.Beat * 0.04f;
            int bh = game.Title != null ? BannerWidth * game.Title.Height / game.Title.Width : 186;
            var banner = new Rectangle(BannerRight - BannerWidth, BannerTop, BannerWidth, bh);
            if (game.Title != null)
            {
                sb.Draw(game.Title, banner, Color.White * glow);
            }

            var font = Game1.Shibafont;

            // "OST (preview)": below the banner and to the right, small
            const string ost = "trying to make orchestral be like";
            DrawRight(sb, font, ost, BannerRight, banner.Bottom + 4, 1.1f, UITheme.Text);
            float ostH = font.MeasureString(ost).Y * 1.1f;

            // "by revenantentertainment": below that
            DrawRight(sb, font, Loc.T("album_visualizer.revenant_eventide"), BannerRight, banner.Bottom + 4 + (int)ostH + 6, 0.9f, UITheme.TextMuted);
        }

        static void DrawRight(SpriteBatch sb, SpriteFont font, string text, int right, int y, float scale, Color c)
        {
            var size = font.MeasureString(text) * scale;
            sb.DrawString(font, text, new Vector2(right - size.X, y), c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        // listening to the computer's audio
        static class Loopback
        {
            public static readonly float[] Levels = new float[4];   // bass, low-mid, mid, treble: 0..1, smoothed
            public static readonly float[] Hits = new float[4];     // per band: 1 on a transient (a drum hit), dropping away fast
            public static float Beat;                                // 1 on a bass hit, decaying

            const int N = 2048;                                      // FFT window (finer low end)
            static readonly float[] _ring = new float[N], _re = new float[N], _im = new float[N], _window = new float[N];
            static int _write;
            static readonly float[] _peak = { 1e-3f, 1e-3f, 1e-3f, 1e-3f };
            static readonly float[][] Bands = { new[] { 40f, 150f }, new[] { 150f, 500f }, new[] { 500f, 2500f }, new[] { 2500f, 10000f } };
            static readonly float[] _avg = new float[4];             // each band's recent average energy, to spot jumps above it
            static float _beatCooldown, _idleTime;

            static IAudioClient _client; static IAudioCaptureClient _capture;
            static int _channels, _bits, _rate; static bool _float;
            static float[] _scratchF = new float[0]; static short[] _scratchS = new short[0];
            static bool _live;

            static Loopback()
            {
                for (int i = 0; i < N; i++) _window[i] = 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * i / (N - 1));
            }

            public static void Start()
            {
                Stop();
                Array.Clear(Levels, 0, Levels.Length); Array.Clear(Hits, 0, Hits.Length); Array.Clear(_avg, 0, _avg.Length); Beat = 0; _write = 0; Array.Clear(_ring, 0, N);
                if (!OperatingSystem.IsWindows())
                {
                    return;
                }
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                Check(enumerator.GetDefaultAudioEndpoint(0 /* render */, 0 /* console */, out var device));
                var iidClient = new Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
                Check(device.Activate(ref iidClient, 23 /* CLSCTX_ALL */, IntPtr.Zero, out object o));
                _client = (IAudioClient)o;
                Marshal.ReleaseComObject(device);        // only needed to hand over the client
                Marshal.ReleaseComObject(enumerator);

                Check(_client.GetMixFormat(out IntPtr fmt));
                try
                {
                    int tag = (ushort)Marshal.ReadInt16(fmt, 0);
                    _channels = Marshal.ReadInt16(fmt, 2);
                    _rate = Marshal.ReadInt32(fmt, 4);
                    _bits = Marshal.ReadInt16(fmt, 14);
                    _float = tag == 3;
                    if (tag == 0xFFFE)
                    {
                        _float = Marshal.ReadInt16(fmt, 24) == 3; // extensible: the sub-format says which
                    }
                    if (_channels < 1 || !((_float && _bits == 32) || (!_float && _bits == 16)))
                    {
                        throw new NotSupportedException("mix format " + tag + "/" + _bits);
                    }
                    // shared mode, loopback flag: we hear what the device is playing
                    Check(_client.Initialize(0, 0x00020000, 10_000_000L, 0L, fmt, IntPtr.Zero));
                }
                finally { Marshal.FreeCoTaskMem(fmt); }

                var iidCapture = new Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
                Check(_client.GetService(ref iidCapture, out object cap));
                _capture = (IAudioCaptureClient)cap;
                Check(_client.Start());
                _live = true;
            }

            public static void Stop()
            {
                _live = false;
                _client?.Stop();
                if (_capture != null)
                {
                    Marshal.ReleaseComObject(_capture);
                }
                if (_client != null)
                {
                    Marshal.ReleaseComObject(_client);
                }
                _capture = null; _client = null;
            }

            static void Check(int hr)
            {
                if (hr < 0)
                {
                    throw new COMException("WASAPI call failed: 0x" + hr.ToString("X8"), hr);
                }
            }

            // drains what's been played since last frame and updates the levels
            public static void Pump(float dt)
            {
                bool heard = false;
                if (_live)
                {
                    heard = Drain();
                }

                if (_live)
                {
                    Analyse(dt, heard);
                }
                else
                {
                    Idle(dt);
                }
            }

            static bool Drain()
            {
                bool any = false;
                for (int packets = 0; packets < 64; packets++)
                {
                    Check(_capture.GetNextPacketSize(out uint size));
                    if (size == 0)
                    {
                        break;
                    }
                    Check(_capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _));
                    try
                    {
                        int n = (int)frames, ch = _channels;
                        bool silent = (flags & 0x2) != 0;     // AUDCLNT_BUFFERFLAGS_SILENT
                        if (silent)
                        {
                            for (int f = 0; f < n; f++) Push(0f);
                        }
                        else if (_float)
                        {
                            if (_scratchF.Length < n * ch)
                            {
                                _scratchF = new float[n * ch];
                            }
                            Marshal.Copy(data, _scratchF, 0, n * ch);
                            for (int f = 0; f < n; f++) { float s = 0; for (int c = 0; c < ch; c++) s += _scratchF[f * ch + c]; Push(s / ch); }
                            any = true;
                        }
                        else
                        {
                            if (_scratchS.Length < n * ch)
                            {
                                _scratchS = new short[n * ch];
                            }
                            Marshal.Copy(data, _scratchS, 0, n * ch);
                            for (int f = 0; f < n; f++) { float s = 0; for (int c = 0; c < ch; c++) s += _scratchS[f * ch + c]; Push(s / ch / 32768f); }
                            any = true;
                        }
                    }
                    finally { _capture.ReleaseBuffer(frames); }
                }
                return any;
            }

            static void Push(float s) { _ring[_write] = s; _write = (_write + 1) % N; }

            static void Analyse(float dt, bool heard)
            {
                // the most recent N samples, oldest first, windowed
                double energy = 0;
                for (int i = 0; i < N; i++)
                {
                    float s = _ring[(_write + i) % N];
                    energy += s * s;
                    _re[i] = s * _window[i]; _im[i] = 0;
                }
                bool audible = Math.Sqrt(energy / N) > 0.0008;   // below this it's silence, not a quiet song
                Fft(_re, _im);

                float binHz = _rate / (float)N;
                float hitDecay = (float)Math.Exp(-dt * 4f);       // a hit eases away over about half a second
                float avgRate = 1f - (float)Math.Exp(-dt / 0.2f);
                for (int b = 0; b < 4; b++)
                {
                    int lo = Math.Max(1, (int)(Bands[b][0] / binHz)), hi = Math.Min(N / 2 - 1, Math.Max(lo, (int)(Bands[b][1] / binHz)));
                    float sum = 0;
                    for (int k = lo; k <= hi; k++) sum += (float)Math.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]);
                    float e = sum / (hi - lo + 1) / N * 4f;

                    _peak[b] = Math.Max(Math.Max(_peak[b] * (1f - 0.12f * dt), e), 1e-4f);   // slow auto-gain, so quiet and loud tracks both fill the range

                    // continuous level, contrast-stretched so it sits low between hits
                    float level = audible ? (float)Math.Pow(Math.Min(1f, e / _peak[b]), 2.0) : 0f;
                    Levels[b] += (level - Levels[b]) * (level > Levels[b] ? 0.3f : 0.08f);

                    // transient: how far this band just jumped above its own recent average
                    float rise = e - _avg[b] * 1.15f;
                    float hit = audible ? MathHelper.Clamp(rise / (_peak[b] * 0.3f), 0f, 1f) : 0f;
                    _avg[b] += (e - _avg[b]) * avgRate;
                    Hits[b] = Math.Max(Hits[b] * hitDecay, hit);   // instant attack, fast fall
                }

                _beatCooldown -= dt;
                if (_beatCooldown <= 0 && Hits[0] > 0.6f)
                {
                    Beat = 1f;
                    _beatCooldown = 0.12f;
                }
                Beat = Math.Max(0f, Beat - dt * 3f);
            }

            // No audio source: a faint, slow breathing
            static void Idle(float dt)
            {
                _idleTime += dt;
                float hitDecay = (float)Math.Exp(-dt * 8f);
                for (int b = 0; b < 4; b++)
                {
                    float target = 0.04f + 0.03f * (float)Math.Sin(_idleTime * (0.5f + b * 0.17f) + b);
                    Levels[b] += (target - Levels[b]) * 0.05f;
                    Hits[b] *= hitDecay;
                }
                Beat = Math.Max(0f, Beat - dt * 4.5f);
            }

            static void Fft(float[] re, float[] im)
            {
                int n = re.Length;
                for (int i = 1, j = 0; i < n; i++)
                {
                    int bit = n >> 1;
                    for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                    j ^= bit;
                    if (i < j)
                    {
                        (re[i], re[j]) = (re[j], re[i]);
                        (im[i], im[j]) = (im[j], im[i]);
                    }
                }
                for (int len = 2; len <= n; len <<= 1)
                {
                    float ang = -2f * (float)Math.PI / len, wr = (float)Math.Cos(ang), wi = (float)Math.Sin(ang);
                    for (int i = 0; i < n; i += len)
                    {
                        float cr = 1, ci = 0;
                        for (int k = 0; k < len / 2; k++)
                        {
                            int u = i + k, v = i + k + len / 2;
                            float xr = re[v] * cr - im[v] * ci, xi = re[v] * ci + im[v] * cr;
                            re[v] = re[u] - xr; im[v] = im[u] - xi;
                            re[u] += xr; im[u] += xi;
                            float ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
                        }
                    }
                }
            }

            // the few WASAPI COM interfaces this needs (vtable order matters)
            [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorComObject { }

            [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IMMDeviceEnumerator
            {
                [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
                [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
                [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
                [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
                [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
            }

            [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IMMDevice
            {
                [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
                [PreserveSig] int OpenPropertyStore(int access, out IntPtr properties);
                [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
                [PreserveSig] int GetState(out int state);
            }

            [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioClient
            {
                [PreserveSig] int Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
                [PreserveSig] int GetBufferSize(out uint frames);
                [PreserveSig] int GetStreamLatency(out long latency);
                [PreserveSig] int GetCurrentPadding(out uint padding);
                [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
                [PreserveSig] int GetMixFormat(out IntPtr format);
                [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
                [PreserveSig] int Start();
                [PreserveSig] int Stop();
                [PreserveSig] int Reset();
                [PreserveSig] int SetEventHandle(IntPtr eventHandle);
                [PreserveSig] int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
            }

            [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IAudioCaptureClient
            {
                [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
                [PreserveSig] int ReleaseBuffer(uint frames);
                [PreserveSig] int GetNextPacketSize(out uint frames);
            }
        }
    }

    /* ======================================================================================================
     * HOOKS (Game1.cs) - three small additions; everything else is in this file.
     *
     * 1) Update(): right next to CombatSim.Update(this) / Realms.RealmwalkerScreens.Update(this):
     *
     *        AlbumVisualizer.Update(this);   // F5 + F12 -> the album visualizer (AlbumVisualizer.cs)
     *
     * 2) DrawFrame(): in the screen chain, e.g. just before  else if (GameState == "combatsim") ...
     *    (DrawCharacter is a local function of DrawFrame, which is why it's handed over here, the same way
     *    AscendantView.DrawPortrait is):
     *
     *        else if (GameState == AlbumVisualizer.State)
     *        {
     *            AlbumVisualizer.DrawCharacter = (a, x, y, s, inverted) => DrawCharacter(a, x, y, s, inverted, false, field: true);
     *            AlbumVisualizer.DrawGroundTile = (sb, r, c, fx) => sb.Draw(Tiles96, r, TileRects96["forest"], c, 0f, Vector2.Zero, fx, 0f);
     *            AlbumVisualizer.Draw(_spriteBatch, this);
     *        }
     * ====================================================================================================== */
}
