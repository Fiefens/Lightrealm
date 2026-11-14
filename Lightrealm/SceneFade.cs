using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    /// <summary>
    /// Crossfades the scene (floor, structures, people, objects) when the player moves to another block or room.
    /// The scene is drawn into an offscreen target each frame; when the place changes, the last frame of the old
    /// place is kept and faded out while the new one fades in.
    /// Needs the back buffer to keep its contents when render targets are switched (PreserveContents, set in Game1).
    /// </summary>
    public static class SceneFade
    {
        const float Duration = 0.45f;
        static RenderTarget2D _cur, _prev, _mix;
        /// <summary>dst + src with no alpha weighting (BlendState.Additive multiplies by source alpha again, which
        /// squares the weights and dims everything halfway through the fade).</summary>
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
            int w = gd.PresentationParameters.BackBufferWidth, h = gd.PresentationParameters.BackBufferHeight;
            if (_cur != null && _cur.Width == w && _cur.Height == h && !_cur.IsDisposed) return;
            _cur?.Dispose(); _prev?.Dispose(); _mix?.Dispose();
            _cur = new RenderTarget2D(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _prev = new RenderTarget2D(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _mix = new RenderTarget2D(gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _t = 1f;
        }

        /// <summary>Ends the open batch and redirects drawing into the scene target. <paramref name="key"/> names the place.</summary>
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
            else if (_t < 1f) _t = Math.Min(1f, _t + dt / Duration);
            _key = key;
            gd.SetRenderTarget(_cur);
            gd.Clear(Color.Transparent);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, sampler, null, null, null, matrix);
            _open = true;
        }

        /// <summary>Test harness: start a fade as if the place changed (the "old" scene is the last frame).</summary>
        public static void DebugForceFade() => _key = "debug-forced";

        /// <summary>Safety net: if a frame left the scene target bound (End not reached), unbind it.</summary>
        public static void Reset(GraphicsDevice gd)
        {
            if (!_open) return;
            _open = false;
            gd.SetRenderTarget(null);
        }

        /// <summary>Puts the scene on screen (crossfaded if a move just happened) and reopens the normal batch.</summary>
        public static void End(SpriteBatch sb, GraphicsDevice gd)
        {
            if (!_open) return;
            _open = false;
            sb.End();
            float e = _t * _t * (3 - 2 * _t);
            var shown = _cur;
            if (e < 1f)
            {
                // Mix old and new as old*(1-e) + new*e (premultiplied, additive into a clear target), then put that on
                // screen once. Pixels the two scenes share, like the same ground, stay exactly as they are; drawing
                // one over the other instead would dim them halfway through.
                gd.SetRenderTarget(_mix);
                gd.Clear(Color.Transparent);
                sb.Begin(SpriteSortMode.Deferred, Sum, SamplerState.PointClamp);
                sb.Draw(_prev, Vector2.Zero, Color.White * (1f - e));
                sb.Draw(_cur, Vector2.Zero, Color.White * e);
                sb.End();
                shown = _mix;
            }
            gd.SetRenderTarget(null);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            sb.Draw(shown, Vector2.Zero, Color.White);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, _sampler, null, null, null, _matrix);
        }
    }
}
