using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using System.Diagnostics;

namespace Lightrealm
{
    public static partial class Backdrop
    {
        const int W = 2560;
        const int H = 1440;

        static float _time;
        static string _biome = null;
        static string _warmed;   // the biome its ambient particles were last filled in for
        static List<Anchor> _anchors = new List<Anchor>();   // the scene currently being built or drawn
        static readonly List<Particle> _particles = new List<Particle>();
        static readonly Random _rng = new Random(9137);
        static readonly Dictionary<string, float> _emitAcc = new Dictionary<string, float>();

        enum Motion : byte { Orbit, Wave, Drift, Star, Flicker, DriftY }

        struct Anchor
        {
            public Vector2 Pos;
            public float Size, Alpha, OrbitR, OrbitSpeed, Phase, Param;
            public Color Color;
            public Motion Motion;
            public bool Lit;
            public float Aspect;  // height / width
        }

        struct Particle
        {
            public Vector2 Pos, Vel;
            public float Size, Stretch, Age, Life, Phase, Sway, Alpha;
            public Color Color;
            public bool Twinkle;
        }

        // palette
        public struct BiomePalette
        {
            public Color Ground;               // platform diamonds
            public Color Primary, Secondary, Accent;
            public Color Tint;                 // faint colour mixed into the black sky gradient
        }

        public static BiomePalette Palette(string biome)
        {
            switch (biome)
            {
                case "plains": return new BiomePalette { Ground = new Color(96, 168, 82), Primary = new Color(84, 190, 88), Secondary = new Color(150, 200, 96), Accent = new Color(236, 224, 150), Tint = new Color(20, 40, 24) };
                case "forest": return new BiomePalette { Ground = new Color(70, 140, 66), Primary = new Color(60, 196, 84), Secondary = new Color(122, 78, 44), Accent = new Color(176, 220, 110), Tint = new Color(10, 32, 16) };
                case "lightforest": return new BiomePalette { Ground = new Color(104, 170, 84), Primary = new Color(110, 214, 100), Secondary = new Color(150, 104, 62), Accent = new Color(240, 220, 140), Tint = new Color(24, 40, 20) };
                case "taiga": return new BiomePalette { Ground = new Color(110, 150, 138), Primary = new Color(70, 160, 140), Secondary = new Color(110, 78, 56), Accent = new Color(226, 238, 246), Tint = new Color(12, 26, 30) };
                case "tundra": return new BiomePalette { Ground = new Color(186, 200, 210), Primary = new Color(190, 210, 226), Secondary = new Color(120, 150, 180), Accent = new Color(244, 250, 255), Tint = new Color(22, 28, 40) };
                case "desert": return new BiomePalette { Ground = new Color(206, 166, 104), Primary = new Color(226, 188, 120), Secondary = new Color(180, 130, 76), Accent = new Color(250, 222, 166), Tint = new Color(40, 28, 14) };
                case "snowpeak": return new BiomePalette { Ground = new Color(140, 160, 168), Primary = new Color(130, 150, 172), Secondary = new Color(100, 116, 136), Accent = new Color(240, 246, 255), Tint = new Color(18, 24, 36) };
                case "mountain": return new BiomePalette { Ground = new Color(120, 140, 128), Primary = new Color(130, 144, 150), Secondary = new Color(96, 110, 112), Accent = new Color(190, 200, 206), Tint = new Color(18, 22, 26) };
                case "ocean": return new BiomePalette { Ground = new Color(80, 130, 186), Primary = new Color(36, 92, 196), Secondary = new Color(70, 146, 230), Accent = new Color(190, 228, 255), Tint = new Color(6, 16, 40) };
                default: return new BiomePalette { Ground = new Color(130, 136, 160), Primary = new Color(140, 130, 220), Secondary = new Color(110, 110, 150), Accent = new Color(210, 200, 255), Tint = new Color(18, 16, 30) };
            }
        }

        // Kept for callers that tint things by biome
        public static Color GroundColor(string biome) => Palette(biome).Ground;

        public static Color PlatformColor(string biome) => UITheme.Mute(Palette(biome).Ground, 0.7f, 0.72f);

        // helpers
        static float Hash(int i, int salt)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + salt * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static float Smooth(float e0, float e1, float x)
        {
            float t = MathHelper.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        static Color Vary(Color c, float amount, float h)
        {
            float m = 1f + (h - 0.5f) * 2f * amount;
            return new Color((byte)MathHelper.Clamp(c.R * m, 0, 255), (byte)MathHelper.Clamp(c.G * m, 0, 255), (byte)MathHelper.Clamp(c.B * m, 0, 255));
        }

        static Color Dim(Color c, float m) => new Color((byte)(c.R * m), (byte)(c.G * m), (byte)(c.B * m));

        static int _seq;
        static void Add(Vector2 pos, float size, Color c, float alpha, float orbit = 4f, Motion m = Motion.Orbit, float param = 0f, bool lit = true, float aspect = 0f)
        {
            int i = _seq++;
            _anchors.Add(new Anchor
            {
                Pos = pos, Size = size, Color = c, Alpha = alpha, OrbitR = orbit,
                OrbitSpeed = 0.35f + Hash(i, 501) * 0.7f, Phase = Hash(i, 502) * MathHelper.TwoPi,
                Motion = m, Param = param, Lit = lit, Aspect = aspect
            });
        }

        static Vector2 _sceneOffset;

        // Light state for the current frame
        static float _day, _dusk, _light, _weather;

        // entry point
        public static void Draw(SpriteBatch sb, string biome, float hour, long dayIndex, bool combat, float dt)
        {
            biome ??= "";
            _hour = hour;
            _dayIndex = dayIndex;
            Switch(Loc.En("backdrop.out") + biome, false, biome, "", default);
            Present(sb, dt, combat);
        }

        // scenes and crossfading
        class Scene
        {
            public string Key;
            public bool Interior;
            public string Name;   // biome, or structure type
            public string Race;
            public Color Mat;
            public List<Anchor> Anchors = new List<Anchor>();
        }

        static Scene _cur, _prev;
        static float _fade = 1f;
        const float FadeSeconds = 1.6f;
        static float _hour = 12f;
        static long _dayIndex;

        static float _alphaMul = 1f;
        static void R(SpriteBatch sb, Vector2 p, float size, Color c) => UITheme.Ring(sb, p, size, c * _alphaMul);
        static void R(SpriteBatch sb, Vector2 p, float w, float h, Color c) => UITheme.Ring(sb, p, w, h, c * _alphaMul);
        static void F(SpriteBatch sb, Rectangle r, Color c) => UITheme.Fill(sb, r, c * _alphaMul);

        static void Switch(string key, bool interior, string name, string race, Color mat)
        {
            if (_cur != null && _cur.Key == key)
            {
                return;
            }
            var scene = new Scene { Key = key, Interior = interior, Name = name ?? "", Race = race ?? "", Mat = mat };
            // If we're mid-fade
            if (_cur != null && (_prev == null || _fade >= 0.5f))
            {
                _prev = _cur;
            }
            _cur = scene;
            _fade = _prev == null ? 1f : 0f;
            _emitAcc.Clear();
            // the old place's weather
            for (int i = 0; i < _particles.Count; i++)
            {
                var pt = _particles[i];
                pt.Life = Math.Min(pt.Life, pt.Age + 0.9f);
                _particles[i] = pt;
            }
            _anchors = scene.Anchors;
            _seq = 0;
            if (interior)
            {
                BuildInterior(scene.Name, mat, scene.Race);
            }
            else
            {
                BuildScene(scene.Name);
            }
        }

        static void DrawSceneBody(SpriteBatch sb, Scene scene)
        {
            _anchors = scene.Anchors;
            _biome = scene.Interior ? scene.Key : scene.Name;
            if (scene.Interior)
            {
                _interiorType = scene.Name; _interiorRace = scene.Race; _interiorColor = scene.Mat;
                _day = 1f; _dusk = 0f; _light = 1f; _weather = 0f;
            }
            else
            {
                _day = Smooth(5f, 7.5f, _hour) * (1f - Smooth(18f, 20.5f, _hour));
                _dusk = MathHelper.Clamp(Math.Max(1f - Math.Abs(_hour - 6.25f) / 1.6f, 1f - Math.Abs(_hour - 19.25f) / 1.6f), 0f, 1f);
                _light = MathHelper.Lerp(0.5f, 1f, _day);
                string b = scene.Name;
                float wroll = Hash((int)(_dayIndex % 100000), b.Length * 131 + (b.Length > 0 ? b[0] : 0));
                _weather = wroll < WeatherChance(b) ? MathHelper.Lerp(0.4f, 1f, Hash((int)_dayIndex, 77)) : 0f;
            }
            if (scene.Interior)
            {
                DrawInteriorBody(sb, scene.Name, scene.Mat);
            }
            else
            {
                DrawSky(sb, Palette(scene.Name));
                DrawAnchors(sb);
            }
        }

        static void Present(SpriteBatch sb, float dt, bool combat)
        {
            _time += dt * (combat ? 1.6f : 1f);
            _fade = Math.Min(1f, _fade + dt / FadeSeconds);

            if (_prev != null && _fade < 1f)
            {
                _alphaMul = 1f;
                DrawSceneBody(sb, _prev);
                _alphaMul = Smooth(0f, 1f, _fade);
            }
            else
            {
                _prev = null;
                _alphaMul = 1f;
            }

            DrawSceneBody(sb, _cur);
            _alphaMul = 1f;

            // Only the current scene emits new particles; ones already in the air finish their lives.
            if (_cur.Interior)
            {
                _warmed = null;
                InteriorAmbient(_cur.Name, _cur.Mat, _cur.Race);
            }
            else
            {
                Ambient(Palette(_cur.Name));
            }
            UpdateParticles(sb, dt);
        }

        static float WeatherChance(string biome) => biome switch
        {
            "plains" => 0.28f, "forest" => 0.34f, "lightforest" => 0.26f, "ocean" => 0.34f, "taiga" => 0.45f,
            "tundra" => 0.6f, "snowpeak" => 0.55f, "mountain" => 0.25f, "desert" => 0.18f, _ => 0.1f
        };

        static float Horizon(string biome) => biome switch
        {
            "ocean" => 520f, "desert" => 540f, "tundra" => 600f, _ => 580f
        };

        // sky: black with a faint biome gradient
        static void DrawSky(SpriteBatch sb, BiomePalette pal)
        {
            float horizon = Horizon(_biome);
            Color tint = Color.Lerp(pal.Tint * 0.45f, pal.Tint, _day);
            tint = Color.Lerp(tint, new Color(46, 20, 18), _dusk * 0.5f);

            const int bands = 32;
            float bandH = H / (float)bands;
            for (int i = 0; i < bands; i++)
            {
                float y = i * bandH + bandH / 2f;
                // 0 at the top, 1 at the horizon, easing back toward black at the bottom.
                float t = y < horizon ? (float)Math.Pow(y / horizon, 1.6) : 1f - (y - horizon) / (H - horizon) * 0.6f;
                Color c = Color.Lerp(Color.Black, tint, MathHelper.Clamp(t, 0f, 1f));
                c.A = 255;
                F(sb, new Rectangle(0, (int)(i * bandH), W, (int)Math.Ceiling(bandH) + 1), c);
            }

            // Sun or moon: concentric hollow diamonds.
            if (_day < 0.5f)
            {
                var p = new Vector2(1790, 560);
                float pulse = 1f + 0.03f * (float)Math.Sin(_time * 0.6f);
                R(sb, p, 46 * pulse, new Color(220, 228, 250) * 0.7f);
                R(sb, p, 82 * pulse, new Color(200, 210, 245) * 0.3f);
                R(sb, p, 128 * pulse, new Color(180, 190, 240) * 0.12f);
            }
            else
            {
                var p = new Vector2(770, 560);
                for (int k = 0; k < 4; k++)
                {
                    float s = 50 + k * 42 + 6 * (float)Math.Sin(_time * 0.5f + k);
                    R(sb, p, s, pal.Accent * (0.45f / (k + 1) * _day));
                }
            }
        }

        // scene construction
        static void BuildScene(string biome)
        {
            _anchors.Clear();
            _seq = 0;
            var pal = Palette(biome);
            float horizon = Horizon(biome);

            // Stars (only visible at night)
            for (int i = 0; i < 130; i++)
                Add(new Vector2(Hash(i, 1) * W, Hash(i, 2) * (horizon - 60)), 5 + Hash(i, 3) * 5, Color.White, 0.8f, 0f, Motion.Star, lit: false);

            switch (biome)
            {
                case "forest": BuildForest(pal, light: false); break;
                case "lightforest": BuildForest(pal, light: true); break;
                case "plains": BuildPlains(pal, horizon); break;
                case "ocean": BuildOcean(pal, horizon); break;
                case "desert": BuildDesert(pal, horizon); break;
                case "taiga": BuildTaiga(pal, horizon); break;
                case "tundra": BuildTundra(pal, horizon); break;
                case "mountain": BuildMountains(pal, horizon, snow: false); break;
                case "snowpeak": BuildMountains(pal, horizon, snow: true); break;
                default: BuildDrift(pal); break;
            }
        }

        static void Tree(Vector2 canopy, float scale, BiomePalette pal, float alpha, int id)
        {
            // Canopy: a loose cluster of hollow diamonds.
            int leaves = 9 + (int)(Hash(id, 10) * 6);
            for (int k = 0; k < leaves; k++)
            {
                float a = Hash(id * 50 + k, 11) * MathHelper.TwoPi;
                float r = (float)Math.Sqrt(Hash(id * 50 + k, 12));
                var p = canopy + new Vector2((float)Math.Cos(a) * 120 * r, (float)Math.Sin(a) * 80 * r) * scale;
                float size = (28 + Hash(id * 50 + k, 13) * 40) * scale;
                Color c = Hash(id * 50 + k, 14) < 0.25f ? pal.Accent : Vary(pal.Primary, 0.18f, Hash(id * 50 + k, 15));
                Add(p, size, c, alpha * (0.7f + Hash(id * 50 + k, 16) * 0.3f), 5f * scale);
            }
            // Trunk: a few small diamonds stepping down, slightly staggered.
            int segs = 4 + (int)(Hash(id, 17) * 2);
            for (int k = 0; k < segs; k++)
            {
                var p = canopy + new Vector2((Hash(id * 50 + k, 18) - 0.5f) * 26, 110 + k * 56) * scale;
                Add(p, (24 + Hash(id * 50 + k, 19) * 10) * scale, pal.Secondary, alpha * 0.9f, 3f * scale);
            }
        }

        static void GroundScatter(BiomePalette pal, float top, int count, float minSize, float maxSize, float alpha, int salt)
        {
            for (int i = 0; i < count; i++)
            {
                float t = (float)Math.Pow(Hash(i, salt), 0.8);       // denser further down
                float y = MathHelper.Lerp(top, H - 20, t);
                float x = Hash(i, salt + 1) * W;
                float size = MathHelper.Lerp(minSize, maxSize, t) * (0.8f + Hash(i, salt + 2) * 0.4f);
                Color c = Hash(i, salt + 3) < 0.2f ? pal.Secondary : Vary(pal.Primary, 0.2f, Hash(i, salt + 4));
                Add(new Vector2(x, y), size, c, alpha * MathHelper.Lerp(0.45f, 0.9f, t), 3f);
            }
        }

        static void BuildForest(BiomePalette pal, bool light)
        {
            // Back row: smaller, dimmer trees; front row: larger.
            int back = light ? 6 : 8, front = light ? 4 : 6;
            for (int i = 0; i < back; i++)
                Tree(new Vector2((i + 0.5f) / back * W + (Hash(i, 30) - 0.5f) * 180, 500 + Hash(i, 31) * 60), 0.62f, pal, 0.42f, i + 100);
            for (int i = 0; i < front; i++)
                Tree(new Vector2((i + 0.5f) / front * W + (Hash(i, 32) - 0.5f) * 220, 560 + Hash(i, 33) * 70), 1f, pal, 0.85f, i + 200);
            GroundScatter(pal, 900, 170, 10, 22, 0.8f, 40);
        }

        static void BuildPlains(BiomePalette pal, float horizon)
        {
            // Low bushes along the horizon
            for (int b = 0; b < 7; b++)
            {
                var c = new Vector2((b + 0.5f) / 7 * W + (Hash(b, 50) - 0.5f) * 200, horizon + 20 + Hash(b, 51) * 60);
                for (int k = 0; k < 5; k++)
                    Add(c + new Vector2((Hash(b * 10 + k, 52) - 0.5f) * 90, (Hash(b * 10 + k, 53) - 0.5f) * 30), 18 + Hash(b * 10 + k, 54) * 18,
                        Vary(pal.Primary, 0.2f, Hash(b * 10 + k, 55)), 0.55f, 3f);
            }
            // Clouds drifting slowly: horizontal clusters of faint diamonds
            for (int cl = 0; cl < 6; cl++)
            {
                var c = new Vector2(Hash(cl, 56) * W, 480 + Hash(cl, 57) * 70);
                float speed = 6 + Hash(cl, 58) * 8;
                for (int k = 0; k < 8; k++)
                    Add(c + new Vector2((k - 3.5f) * 34 + (Hash(cl * 10 + k, 59) - 0.5f) * 20, (Hash(cl * 10 + k, 60) - 0.5f) * 30),
                        24 + Hash(cl * 10 + k, 61) * 30, new Color(210, 220, 236), 0.22f, 4f, Motion.Drift, speed);
            }
            GroundScatter(pal, horizon + 60, 320, 6, 22, 0.85f, 62);
        }

        static void BuildOcean(BiomePalette pal, float horizon)
        {
            // Rows of diamonds
            const int rows = 22;
            for (int r = 0; r < rows; r++)
            {
                float t = r / (float)(rows - 1);
                float y = horizon + (H + 40 - horizon) * (float)Math.Pow(t, 1.6);
                float size = MathHelper.Lerp(7f, 74f, (float)Math.Pow(t, 1.3));
                float spacing = size * 1.55f;
                int cols = (int)((W + 200) / spacing) + 1;
                Color c = Color.Lerp(pal.Primary * 0.8f, pal.Secondary, t);
                for (int k = 0; k < cols; k++)
                {
                    float x = k * spacing + (r % 2) * spacing * 0.5f;
                    Add(new Vector2(x, y), size, c, MathHelper.Lerp(0.35f, 0.9f, t), 0f, Motion.Wave, t);
                }
            }
        }

        static void BuildDesert(BiomePalette pal, float horizon)
        {
            for (int band = 0; band < 4; band++)
            {
                float depth = band / 3f;
                float baseY = horizon + 30 + band * 160;
                float amp = MathHelper.Lerp(22f, 60f, depth);
                float freq = MathHelper.Lerp(0.0032f, 0.0018f, depth);
                float spacing = MathHelper.Lerp(18f, 30f, depth);
                float drift = MathHelper.Lerp(4f, 12f, depth);
                int cols = (int)((W + 200) / spacing);
                for (int k = 0; k < cols; k++)
                {
                    float x = k * spacing;
                    float crest = baseY + amp * (float)Math.Sin(x * freq + band * 1.7f);
                    int stack = 2 + (int)(Hash(k + band * 1000, 70) * 3);
                    for (int s = 0; s < stack; s++)
                    {
                        int id = k * 7 + s + band * 5000;
                        float y = crest + s * spacing * 0.9f + (Hash(id, 71) - 0.5f) * 10;
                        float size = MathHelper.Lerp(7f, 15f, depth) * (0.8f + Hash(id, 72) * 0.4f);
                        Color c = s == 0 ? pal.Accent : Vary(Color.Lerp(pal.Secondary, pal.Primary, depth), 0.15f, Hash(id, 73));
                        Add(new Vector2(x + (Hash(id, 74) - 0.5f) * spacing * 0.5f, y), size, c,
                            MathHelper.Lerp(0.4f, 0.85f, depth) * (1f - s * 0.18f), 2f, Motion.Drift, drift);
                    }
                }
            }
        }

        static void BuildTaiga(BiomePalette pal, float horizon)
        {
            for (int i = 0; i < 12; i++)
            {
                float far = Hash(i, 80);
                float scale = MathHelper.Lerp(1f, 0.6f, far);
                float alpha = MathHelper.Lerp(0.85f, 0.45f, far);
                var baseP = new Vector2(Hash(i, 81) * W, horizon + 230 + (1 - far) * 110);
                const int tiers = 7;
                for (int k = 0; k < tiers; k++)
                {
                    int across = tiers - k;
                    float y = baseP.Y - k * 46 * scale;
                    for (int j = 0; j < across; j++)
                    {
                        float x = baseP.X + (j - (across - 1) / 2f) * 30 * scale;
                        Color c = k == tiers - 1 ? pal.Accent : Vary(pal.Primary, 0.15f, Hash(i * 100 + k * 10 + j, 82));
                        Add(new Vector2(x, y), 24 * scale, c, alpha, 3f * scale);
                    }
                }
                Add(baseP + new Vector2(0, 46 * scale), 20 * scale, pal.Secondary, alpha, 2f);
            }
            GroundScatter(pal, horizon + 260, 120, 8, 18, 0.55f, 84);
        }

        static void BuildTundra(BiomePalette pal, float horizon)
        {
            // Thin ice lines of small diamonds
            for (int line = 0; line < 9; line++)
            {
                float y = horizon + 40 + line * 70 + Hash(line, 90) * 30;
                float x0 = Hash(line, 91) * W * 0.6f;
                float len = 500 + Hash(line, 92) * 1200;
                for (float x = x0; x < x0 + len; x += 26)
                    Add(new Vector2(x, y + (float)Math.Sin(x * 0.01f) * 6), 10 + Hash((int)x + line * 9000, 93) * 6, pal.Primary, 0.5f, 2f);
            }
            // Aurora: two slow waving ribbons, only visible at night.
            for (int band = 0; band < 2; band++)
            {
                Color c = band == 0 ? new Color(110, 240, 180) : new Color(170, 130, 250);
                for (int k = 0; k < 60; k++)
                    Add(new Vector2(k * (W / 59f), 500 + band * 50), 34 + Hash(k + band * 100, 94) * 20, c, 0.55f, 0f, Motion.Wave, -1f - band, lit: false);
            }
        }

        static void BuildMountains(BiomePalette pal, float horizon, bool snow)
        {
            for (int layer = 0; layer < 3; layer++)
            {
                float depth = layer / 2f;
                int peaks = 3 + layer;
                float alpha = MathHelper.Lerp(0.35f, 0.85f, depth);
                Color c = Color.Lerp(pal.Secondary, pal.Primary, depth);
                for (int p = 0; p < peaks; p++)
                {
                    int id = p + layer * 100;
                    float cx = (p + 0.5f) / peaks * W + (Hash(id, 100) - 0.5f) * 240;
                    float halfW = MathHelper.Lerp(520, 380, depth) * (0.8f + Hash(id, 101) * 0.4f);
                    float h = halfW * (0.55f + Hash(id, 102) * 0.35f);
                    float baseY = horizon + 320 + layer * 90;
                    var apex = new Vector2(cx, baseY - h);
                    // Outline the two slopes with hollow diamonds.
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var foot = new Vector2(cx + side * halfW, baseY);
                        float len = Vector2.Distance(apex, foot);
                        int steps = (int)(len / 34f);
                        for (int s = 0; s <= steps; s++)
                        {
                            float t = s / (float)steps;
                            var pos = Vector2.Lerp(apex, foot, t);
                            bool cap = t < 0.22f && (snow || Hash(id, 103) < 0.35f);
                            Add(pos, MathHelper.Lerp(22, 30, depth), cap ? pal.Accent : c, alpha, 2.5f);
                        }
                    }
                    // A few loose diamonds inside the peak for texture.
                    for (int k = 0; k < 6; k++)
                    {
                        float ty = 0.3f + Hash(id * 10 + k, 104) * 0.65f;
                        float tx = (Hash(id * 10 + k, 105) - 0.5f) * ty;
                        Add(new Vector2(cx + tx * halfW * 1.6f, apex.Y + ty * h), 14, c, alpha * 0.5f, 3f);
                    }
                }
            }
        }

        static void BuildDrift(BiomePalette pal)
        {
            for (int i = 0; i < 50; i++)
                Add(new Vector2(Hash(i, 110) * W, Hash(i, 111) * H), 30 + Hash(i, 112) * 140, pal.Primary, 0.25f, 30f);
        }

        // drawing anchors
        static void DrawAnchors(SpriteBatch sb)
        {
            float night = 1f - _day;
            foreach (var a in _anchors)
            {
                Vector2 p = a.Pos;
                float size = a.Size;
                float alpha = a.Alpha;

                switch (a.Motion)
                {
                    case Motion.Orbit:
                        p += new Vector2((float)Math.Cos(_time * a.OrbitSpeed + a.Phase), (float)Math.Sin(_time * a.OrbitSpeed * 1.3f + a.Phase) * 0.8f) * a.OrbitR;
                        size *= 1f + 0.05f * (float)Math.Sin(_time * 0.9f + a.Phase);
                        break;

                    case Motion.Drift:
                    {
                        float span = W + 200;
                        float x = (a.Pos.X + _time * a.Param) % span;
                        if (x < 0)
                        {
                            x += span;
                        }
                        p = new Vector2(x - 100, a.Pos.Y) + new Vector2((float)Math.Cos(_time * a.OrbitSpeed + a.Phase), (float)Math.Sin(_time * a.OrbitSpeed + a.Phase)) * a.OrbitR;
                        break;
                    }

                    case Motion.Wave:
                        if (a.Param >= 0f)
                        {
                            // Ocean: rows roll left and lift up-left; nearer rows move faster and higher.
                            float t = a.Param;
                            float span = W + 200;
                            float x = (a.Pos.X - _time * MathHelper.Lerp(8f, 60f, t)) % span;
                            if (x < 0)
                            {
                                x += span;
                            }
                            x -= 100;
                            float phase = x * 0.006f / Math.Max(0.25f, t) * 0.4f + _time * 1.2f + a.Pos.Y * 0.02f;
                            float wave = (float)Math.Sin(phase);
                            p = new Vector2(x - wave * size * 0.25f, a.Pos.Y - wave * size * 0.35f);
                            if (wave > 0.75f)
                            {
                                alpha = Math.Min(1f, alpha + (wave - 0.75f) * 2f);
                            }
                        }
                        else
                        {
                            // Aurora ribbon: slow sine across the sky, night only.
                            float band = -a.Param - 1f;
                            p = new Vector2(a.Pos.X, a.Pos.Y + (float)Math.Sin(a.Pos.X * 0.003f + _time * 0.35f + band) * 70);
                            alpha *= Smooth(0.2f, 1f, night) * (0.6f + 0.4f * (float)Math.Sin(_time * 0.9f + a.Pos.X * 0.01f));
                        }
                        break;

                    case Motion.Star:
                        alpha *= Smooth(0.4f, 1f, night) * (0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(_time * (0.8f + a.Phase) + a.Phase * 7f)));
                        break;

                    case Motion.Flicker:
                        // Torches and candles: a small sway and an uneven brightness.
                        p += new Vector2((float)Math.Sin(_time * 2.1f + a.Phase), (float)Math.Sin(_time * 1.7f + a.Phase * 2f)) * a.OrbitR;
                        alpha *= 0.55f + 0.45f * (0.5f + 0.5f * (float)Math.Sin(_time * 7.3f + a.Phase * 9f) * (float)Math.Sin(_time * 3.1f + a.Phase));
                        break;

                    case Motion.DriftY:
                    {
                        // Vertical drift that wraps (columns sliding, rising light).
                        float span = H + 200;
                        float y = (a.Pos.Y - _time * a.Param) % span;
                        if (y < 0)
                        {
                            y += span;
                        }
                        p = new Vector2(a.Pos.X, y - 100) + new Vector2((float)Math.Cos(_time * a.OrbitSpeed + a.Phase), 0) * a.OrbitR;
                        break;
                    }
                }

                if (alpha <= 0.01f)
                {
                    continue;
                }
                p += _sceneOffset;
                Color c = a.Lit ? Dim(a.Color, _light) : a.Color;
                if (a.Aspect > 0f && a.Aspect != 1f)
                {
                    R(sb, p, size, size * a.Aspect, c * alpha);
                }
                else
                {
                    R(sb, p, size, c * alpha);
                }
            }
        }

        // ambient & weather particles
        static void Ambient(BiomePalette pal)
        {
            bool snowy = _biome == "taiga" || _biome == "tundra" || _biome == "snowpeak";

            if (_biome == "forest" || _biome == "lightforest")
            {
                // Leaves: drift down very slowly from the canopies, swaying.
                Emit("leaf", _biome == "lightforest" ? 4.5f : 3f, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(0, W), _rng.Next(470, 640)),
                    Vel = new Vector2(_rng.Next(-6, 6), 12 + _rng.Next(0, 14)),
                    Size = 10 + _rng.Next(0, 8), Stretch = 1f, Life = 60f, Phase = (float)_rng.NextDouble() * 6f, Sway = 28f,
                    Color = _rng.NextDouble() < 0.2 ? pal.Accent : pal.Primary, Alpha = 0.8f
                });
            }

            if (_biome == "desert" && _warmed != _cur?.Key)
            {
                // arriving in the desert
                float rate = 30f + _weather * 220f;
                int n = Math.Min(400, (int)(rate * 7));
                for (int i = 0; i < n && _particles.Count < 700; i++)
                    _particles.Add(new Particle
                    {
                        Pos = new Vector2(_rng.Next(-20, W), _rng.Next(600, H)),
                        Vel = new Vector2(180 + _rng.Next(0, 220) + _weather * 260, _rng.Next(-15, 15)),
                        Size = 6 + _rng.Next(0, 5), Stretch = 1f, Life = 16f, Age = 0.6f + (float)_rng.NextDouble() * 5f, Phase = (float)_rng.NextDouble() * 6f, Sway = 10f,
                        Color = pal.Accent, Alpha = 0.5f
                    });
            }
            _warmed = _cur?.Key;
            if (_biome == "desert")
            {
                Emit("sand", 30f + _weather * 220f, () => new Particle
                {
                    Pos = new Vector2(-20, _rng.Next(600, H)),
                    Vel = new Vector2(180 + _rng.Next(0, 220) + _weather * 260, _rng.Next(-15, 15)),
                    Size = 6 + _rng.Next(0, 5), Stretch = 1f, Life = 16f, Phase = (float)_rng.NextDouble() * 6f, Sway = 10f,
                    Color = pal.Accent, Alpha = 0.5f
                });
            }

            if (_biome == "ocean")
            {
                Emit("foam", 10f, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(0, W), _rng.Next(900, H)),
                    Vel = new Vector2(-35 - _rng.Next(0, 25), -18 - _rng.Next(0, 18)),
                    Size = 8 + _rng.Next(0, 6), Stretch = 1f, Life = 2.2f, Color = pal.Accent, Alpha = 0.6f
                });
            }

            if (_biome == "plains" && _day > 0.4f)
            {
                Emit("pollen", 5f, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(0, W), _rng.Next(900, H)),
                    Vel = new Vector2(_rng.Next(-6, 10), -10 - _rng.Next(0, 10)),
                    Size = 6, Stretch = 1f, Life = 10f, Phase = (float)_rng.NextDouble() * 6f, Sway = 10f,
                    Color = pal.Accent, Alpha = 0.6f, Twinkle = true
                });
            }

            if (_day < 0.4f && (_biome == "plains" || _biome == "forest" || _biome == "lightforest"))
            {
                Emit("firefly", 1.5f, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(300, W - 300), _rng.Next(700, 1350)),
                    Vel = new Vector2(_rng.Next(-12, 12), _rng.Next(-8, 4)),
                    Size = 8, Stretch = 1f, Life = 8f, Phase = (float)_rng.NextDouble() * 6f, Sway = 20f,
                    Color = new Color(220, 245, 120), Alpha = 0.9f, Twinkle = true
                });
            }

            if (snowy)
            {
                float wind = _biome == "tundra" ? 90f : 25f;
                Emit("snow", 14f + _weather * 120f, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(-200, W), -10),
                    Vel = new Vector2(wind * (0.6f + (float)_rng.NextDouble()), 40 + _rng.Next(0, 60)),
                    Size = 6 + _rng.Next(0, 6), Stretch = 1f, Life = 40f, Phase = (float)_rng.NextDouble() * 6f, Sway = 14f,
                    Color = Color.White, Alpha = 0.75f
                });
            }
            else if (_weather > 0 && _biome != "desert")
            {
                // Rain: tall thin hollow diamonds falling fast.
                Emit("rain", 120f * _weather, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(0, W + 200), -30),
                    Vel = new Vector2(-90, 1000 + _rng.Next(0, 300)),
                    Size = 6, Stretch = 4f, Life = 3f, Color = new Color(170, 196, 236), Alpha = 0.45f
                });
            }
        }

        static void UpdateParticles(SpriteBatch sb, float dt)
        {
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.Age += dt;
                p.Pos += p.Vel * dt;
                if (p.Age > p.Life || p.Pos.Y > H + 60 || p.Pos.X > W + 80 || p.Pos.X < -260)
                {
                    _particles.RemoveAt(i);
                    continue;
                }
                _particles[i] = p;

                float a = p.Alpha * MathHelper.Clamp(p.Age / 0.6f, 0f, 1f) * MathHelper.Clamp((p.Life - p.Age) / 0.9f, 0f, 1f);
                if (p.Twinkle)
                {
                    a *= 0.45f + 0.55f * (0.5f + 0.5f * (float)Math.Sin(_time * 3f + p.Phase * 5f));
                }
                float sway = p.Sway > 0 ? (float)Math.Sin(_time * 1.3f + p.Phase) * p.Sway : 0f;
                R(sb, new Vector2(p.Pos.X + sway, p.Pos.Y), p.Size, p.Size * p.Stretch, p.Color * a);
            }
        }

        static void Emit(string key, float perSecond, Func<Particle> make)
        {
            if (_particles.Count > 700)
            {
                return;
            }
            _emitAcc.TryGetValue(key, out float acc);
            acc += perSecond * (1f / 60f);
            while (acc >= 1f)
            {
                _particles.Add(make());
                acc -= 1f;
            }
            _emitAcc[key] = acc;
        }

        // platform
        public static void DrawPlatform(SpriteBatch sb, string biome, int seed, int yOffset)
        {
            var pal = Palette(biome);
            Vector2 center = new Vector2(1282, 1011 + yOffset);
            const float rx = 486f, ry = 182f;
            const float step = 17f;

            // Thickness: rows of darker diamonds under the front rim, back to front.
            for (int layer = 5; layer >= 1; layer--)
            {
                Color c = Dim(pal.Ground, MathHelper.Lerp(0.85f, 0.4f, layer / 5f));
                for (float ang = 0.05f; ang < MathHelper.Pi - 0.05f; ang += 0.032f)
                {
                    var p = center + new Vector2((float)Math.Cos(ang) * rx, (float)Math.Sin(ang) * ry + layer * 13f);
                    int id = (int)(ang * 1000) + layer * 7919;
                    float wob = (float)Math.Sin(_time * 0.8f + id) * 1.2f;
                    R(sb, p + new Vector2(wob, 0), 15, c * 0.9f);
                }
            }

            // Top face: staggered grid clipped to the ellipse.
            int row = 0;
            for (float y = -ry; y <= ry; y += step * 0.6f, row++)
            {
                float span = rx * (float)Math.Sqrt(Math.Max(0, 1 - (y * y) / (ry * ry)));
                float offset = (row % 2) * step * 0.5f;
                for (float x = -span + offset; x <= span; x += step)
                {
                    int id = (int)(x * 13 + y * 7919) + seed * 31;
                    float h = Hash(id, 120);
                    float depth = (y + ry) / (2 * ry); // 0 back .. 1 front
                    Color c = Vary(pal.Ground, 0.22f, h);
                    if (Hash(id, 121) < 0.05f)
                    {
                        c = pal.Accent;
                    }
                    float alpha = MathHelper.Lerp(0.55f, 0.95f, depth);
                    var p = center + new Vector2(x, y) + new Vector2((float)Math.Cos(_time * 0.7f + h * 20f), (float)Math.Sin(_time * 0.9f + h * 20f)) * 1.3f;
                    R(sb, p, MathHelper.Lerp(12f, 17f, depth) * (0.85f + Hash(id, 122) * 0.3f), c * alpha);
                }
            }
        }

        // old name kept so existing calls still compile
        public static void DrawPlatformDetail(SpriteBatch sb, string biome, int seed, int yOffset) => DrawPlatform(sb, biome, seed, yOffset);
        static readonly Stopwatch _menuClock = Stopwatch.StartNew();

        public static void DrawMenu(SpriteBatch sb, float intensity = 1f)
        {
            float t = (float)_menuClock.Elapsed.TotalSeconds;
            Color white = new Color(235, 232, 245);
            Color violet = UITheme.Accent;

            // Large, very faint diamonds drifting upward.
            for (int i = 0; i < 14; i++)
            {
                float speed = 8 + Hash(i, 910) * 12;
                float y = (Hash(i, 911) * (H + 600) - t * speed) % (H + 600);
                if (y < 0)
                {
                    y += H + 600;
                }
                y -= 300;
                float x = Hash(i, 912) * W + (float)Math.Sin(t * 0.1f + i) * 40;
                float size = 120 + Hash(i, 913) * 260;
                UITheme.Ring(sb, new Vector2(x, y), size, (i % 3 == 0 ? violet : white) * (0.05f * intensity));
            }

            // Twinkles
            for (int i = 0; i < 60; i++)
            {
                float tw = (float)Math.Sin(t * (0.6f + Hash(i, 920) * 1.4f) + i * 3.1f);
                if (tw < 0.4f)
                {
                    continue;
                }
                var p = new Vector2(Hash(i, 921) * W, Hash(i, 922) * H);
                UITheme.Ring(sb, p, 6 + Hash(i, 923) * 4, white * ((tw - 0.4f) * 0.9f * intensity));
            }
        }
    }
}
