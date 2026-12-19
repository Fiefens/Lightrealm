using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class SceneFade
    {
        const float Duration = 0.45f;
        static RenderTarget2D _cur, _prev, _mix;
        static readonly BlendState Sum = new BlendState
        {
            ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, ColorBlendFunction = BlendFunction.Add,
            AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One, AlphaBlendFunction = BlendFunction.Add,
        };
        static string _key;
        static float _t = 1f;
        static bool _open;
        static Matrix _matrix;
        static SamplerState _sampler;

        static void Ensure(GraphicsDevice gd)
        {
            int w = Game1.PreferredBackBufferWidth, h = Game1.PreferredBackBufferHeight;   // the 16:9 picture
            if (_cur != null && _cur.Width == w && _cur.Height == h && !_cur.IsDisposed)
            {
                return;
            }
            _cur?.Dispose(); _prev?.Dispose(); _mix?.Dispose();
            _cur = new RenderTarget2D(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _prev = new RenderTarget2D(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _mix = new RenderTarget2D(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _t = 1f;
        }

        // ends the open batch and redirects drawing into the scene target
        public static void Begin(SpriteBatch sb, GraphicsDevice gd, string key, Matrix matrix, SamplerState sampler, float dt)
        {
            _matrix = matrix; _sampler = sampler;
            sb.End();
            Ensure(gd);
            if (_key != null && key != _key)
            {
                // keep the old place's last frame
                (_cur, _prev) = (_prev, _cur);
                _t = 0f;
            }
            else if (_t < 1f)
            {
                _t = Math.Min(1f, _t + dt / Duration);
            }
            _key = key;
            gd.SetRenderTarget(_cur);
            gd.Clear(Color.Transparent);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, sampler, null, null, null, matrix);
            _open = true;
        }

        public static void DebugForceFade() => _key = "debug-forced";

        public static void Reset(GraphicsDevice gd)
        {
            if (!_open)
            {
                return;
            }
            _open = false;
            gd.SetRenderTarget(Game1.FrameTarget);
        }

        public static void End(SpriteBatch sb, GraphicsDevice gd)
        {
            if (!_open)
            {
                return;
            }
            _open = false;
            sb.End();
            float e = _t * _t * (3 - 2 * _t);
            var shown = _cur;
            if (e < 1f)
            {
                // mix old and new as old*(1-e) + new*e
                gd.SetRenderTarget(_mix);
                gd.Clear(Color.Transparent);
                sb.Begin(SpriteSortMode.Deferred, Sum, SamplerState.PointClamp);
                sb.Draw(_prev, Vector2.Zero, Color.White * (1f - e));
                sb.Draw(_cur, Vector2.Zero, Color.White * e);
                sb.End();
                shown = _mix;
            }
            gd.SetRenderTarget(Game1.FrameTarget);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            sb.Draw(shown, Vector2.Zero, Color.White);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, _sampler, null, null, null, _matrix);
        }
    }

    public static class LevelFlash
    {
        const float FastHz = 4f, SlowHz = 0.7f, SlowAfter = 12f;
        static int _lastSouls;
        static float _since, _phase;

        public static void Draw(SpriteBatch sb, Architect me, float dt)
        {
            int souls = me?.SpendableLevels ?? 0;
            if (souls > _lastSouls)
            {
                _since = 0;
                _phase = 0;
            } // a new level: swift again
            _lastSouls = souls;
            if (souls <= 0 || Game1.GameState != "partyturn")
            {
                return;
            }

            Rectangle r = Rectangle.Empty;
            if (!Game1.InInventory)
            {
                if (Game1.Inventory.Visible)
                {
                    r = Game1.Inventory.Hitbox;
                }
            }
            else if (!PathScreen.Open)
            {
                r = PathScreen.OpenButton;
            }
            if (r.IsEmpty)
            {
                return;
            }

            _since += dt;
            float hz = MathHelper.Lerp(FastHz, SlowHz, Math.Clamp(_since / SlowAfter, 0f, 1f));
            _phase += dt * hz * MathHelper.TwoPi;
            float k = 0.5f + 0.5f * (float)Math.Sin(_phase);

            var rr = r; rr.Inflate(4 + (int)(4 * k), 4 + (int)(4 * k));
            Color c = UITheme.Divine * (0.25f + 0.75f * k);
            UITheme.Fill(sb, rr, UITheme.Divine * (0.12f * k));
            UITheme.Fill(sb, new Rectangle(rr.X, rr.Y, rr.Width, 3), c);
            UITheme.Fill(sb, new Rectangle(rr.X, rr.Bottom - 3, rr.Width, 3), c);
            UITheme.Fill(sb, new Rectangle(rr.X, rr.Y, 3, rr.Height), c);
            UITheme.Fill(sb, new Rectangle(rr.Right - 3, rr.Y, 3, rr.Height), c);
        }
    }
}
