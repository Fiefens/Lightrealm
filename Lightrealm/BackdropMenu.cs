using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Diagnostics;

namespace Lightrealm
{
    /// <summary>
    /// Menu flow: the ambient layer for every non-gameplay screen (title, credits, settings, world creation,
    /// character creation, loading/saving, and any page with a plain background). Large faint hollow diamonds
    /// drift slowly upward, with scattered twinkles.
    /// It runs on real time, so it keeps moving even while the game is busy (e.g. during an async save).
    /// </summary>
    public static partial class Backdrop
    {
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
                if (y < 0) y += H + 600;
                y -= 300;
                float x = Hash(i, 912) * W + (float)Math.Sin(t * 0.1f + i) * 40;
                float size = 120 + Hash(i, 913) * 260;
                UITheme.Ring(sb, new Vector2(x, y), size, (i % 3 == 0 ? violet : white) * (0.05f * intensity));
            }

            // Twinkles
            for (int i = 0; i < 60; i++)
            {
                float tw = (float)Math.Sin(t * (0.6f + Hash(i, 920) * 1.4f) + i * 3.1f);
                if (tw < 0.4f) continue;
                var p = new Vector2(Hash(i, 921) * W, Hash(i, 922) * H);
                UITheme.Ring(sb, p, 6 + Hash(i, 923) * 4, white * ((tw - 0.4f) * 0.9f * intensity));
            }
        }
    }
}
