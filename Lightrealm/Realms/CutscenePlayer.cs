using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms
{
    public static class CutscenePlayer
    {
        static RealmCutscene _cut;
        static Func<string, RealmTextureData> _texture;
        static Func<string, RealmSound> _sound;
        static int _frame;
        static double _t, _last;
        static readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        static readonly Dictionary<string, SoundEffect> _sounds = new();

        public static bool Playing => _cut != null;

        public static void Play(RealmCutscene c, Func<string, RealmTextureData> texture, Func<string, RealmSound> sound)
        {
            if (c == null || c.Frames.Count == 0)
            {
                return;
            }
            _cut = c; _texture = texture; _sound = sound; _frame = 0; _t = 0; _last = _clock.Elapsed.TotalSeconds;
            StartFrame();
        }

        public static void Stop() => _cut = null;

        static RealmCutsceneFrame Frame => _cut == null || _frame >= _cut.Frames.Count ? null : _cut.Frames[_frame];
        static float Seconds(RealmCutsceneFrame f) => Math.Max(0.1f, f.Tenths / 10f);

        static void StartFrame()
        {
            _t = 0;
            var f = Frame;
            if (f == null)
            {
                _cut = null;
                return;
            }
            if (!string.IsNullOrEmpty(f.Sound) && _sound?.Invoke(f.Sound) is RealmSound s)
            {
                PlaySound(s);
            }
        }

        // plays a realm sound (a bad one is silent: it never stops a scene)
        public static void PlaySound(RealmSound s)
        {
            if (string.IsNullOrEmpty(s?.Data))
            {
                return;
            }
            try
            {
                if (!_sounds.TryGetValue(s.Id + "|" + s.Data.Length, out var fx))
                {
                    _sounds[s.Id + "|" + s.Data.Length] = fx = SoundEffect.FromStream(new MemoryStream(Convert.FromBase64String(s.Data)));
                }
                fx.Play();
            }
            catch { }
        }

        static void Next() { _frame++; StartFrame(); }

        public static bool Update(Game1 game)
        {
            if (_cut == null)
            {
                return false;
            }
            double now = _clock.Elapsed.TotalSeconds;
            _t += Math.Min(0.1, now - _last); _last = now;
            if (ScreenKit.Key(Keys.Escape))
            {
                _cut = null;
                ScreenKit.Consume(game);
                return true;
            }
            if (ScreenKit.Click || ScreenKit.Key(Keys.Space) || ScreenKit.Key(Keys.Enter))
            {
                Next();
            }
            else if (Frame is RealmCutsceneFrame f && _t >= Seconds(f))
            {
                Next();
            }
            ScreenKit.Consume(game);
            return true;
        }

        public static void Draw(SpriteBatch sb)
        {
            var f = Frame;
            if (f == null)
            {
                return;
            }
            var gd = sb.GraphicsDevice;
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black);
            float dur = Seconds(f), p = (float)Math.Clamp(_t / dur, 0, 1);
            float tin = Math.Min(0.45f, dur / 3);   // how long the transition in takes
            float a = f.Transition is "fade" or "crossfade" ? (float)Math.Clamp(_t / tin, 0, 1) : 1;
            // the picture before, under a crossfade
            if (f.Transition == "crossfade" && _frame > 0 && a < 1)
            {
                DrawPicture(sb, gd, _cut.Frames[_frame - 1], 1, 1f);
            }
            DrawPicture(sb, gd, f, p, a);
            if (f.Transition == "flash" && _t < tin)
            {
                UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.White * (float)(1 - _t / tin));
            }
            // caption, typed out over the first part of the frame
            if (!string.IsNullOrWhiteSpace(f.Caption))
            {
                int shown = (int)Math.Clamp(f.Caption.Length * _t / Math.Max(0.3, dur * 0.5), 0, f.Caption.Length);
                var band = new Rectangle(0, 1440 - 250, 2560, 250);
                UITheme.Fill(sb, band, Color.Black * 0.6f);
                ScreenKit.Wrapped(sb, Game1.Shibafont, f.Caption.Substring(0, shown), new Rectangle(300, band.Y + 50, 1960, 180), Color.White, center: true);
            }
            ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("cutscene_player.click_next_esc_skip", ("frame", _frame + 1), ("frames", _cut.Frames.Count)), new Vector2(40, 30), Color.White * 0.35f);
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RgbaTexture, Texture2D> _big = new();

        static Texture2D Big(RgbaTexture t, GraphicsDevice gd)
        {
            if (_big.TryGetValue(t, out var cached) && !cached.IsDisposed)
            {
                return cached;
            }
            int k = Math.Max(1, Math.Min(8, 1600 / Math.Max(t.Width, t.Height)));
            var data = new Color[t.Width * k * t.Height * k];
            for (int y = 0; y < t.Height * k; y++)
                for (int x = 0; x < t.Width * k; x++)
                    data[y * t.Width * k + x] = t.GetPixel(x / k, y / k);
            var tex = new Texture2D(gd, t.Width * k, t.Height * k);
            tex.SetData(data);
            _big.AddOrUpdate(t, tex);
            return tex;
        }

        static void DrawPicture(SpriteBatch sb, GraphicsDevice gd, RealmCutsceneFrame f, float p, float alpha)
        {
            var td = string.IsNullOrEmpty(f.Texture) ? null : _texture?.Invoke(f.Texture);
            if (td == null)
            {
                return;
            }
            var tex = Big(Creator.PixelEditor.Cached(td), gd);
            float fit = Math.Min(2560f / tex.Width, 1440f / tex.Height);
            float zoom = f.Motion switch { "zoom in" => 1 + 0.15f * p, "zoom out" => 1.15f - 0.15f * p, "pan left" or "pan right" or "pan up" or "pan down" => 1.12f, _ => 1 };
            float w = tex.Width * fit * zoom, h = tex.Height * fit * zoom;
            float slack = (zoom - 1) / zoom;   // how far a pan can go without showing an edge
            var c = new Vector2(1280, 720) + f.Motion switch
            {
                "pan left" => new Vector2(w * slack * (0.5f - p), 0),
                "pan right" => new Vector2(w * slack * (p - 0.5f), 0),
                "pan up" => new Vector2(0, h * slack * (0.5f - p)),
                "pan down" => new Vector2(0, h * slack * (p - 0.5f)),
                "shake" => new Vector2(MathF.Sin((float)_t * 53) * 14, MathF.Cos((float)_t * 41) * 10) * (1 - p),
                _ => Vector2.Zero,
            };
            sb.Draw(tex, new Rectangle((int)(c.X - w / 2), (int)(c.Y - h / 2), (int)w, (int)h), Color.White * alpha);
        }
    }
}
