using System;
using System.IO;

namespace Lightrealm.Realms
{
    public static class ScreenTour
    {
        static int _frames, _step = -1, _waited;
        static string Dir => Environment.GetEnvironmentVariable("LIGHTREALM_SHOTDIR") ?? "rwshots";

        public static void Tick(Game1 game)
        {
            if (_step < 0)
            {
                if (Game1.GameState != "mainscreen")
                {
                    return;
                }
                try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
                Directory.CreateDirectory(Dir);
                _step = 0; _frames = 0;
            }
            _frames++;
            if (_frames == 5)
            {
                RealmwalkerScreens.TourWait = null;
                string name = RealmwalkerScreens.TourStep(_step);
                if (name == null)
                {
                    game.Exit();
                    return;
                }
                UIPreview.ShotName = Path.Combine(Dir, $"{_step}_{name}.png");
                _waited = 0;
            }
            // a step that needs the game to get somewhere first (keys pressed for it, up to 30 s)
            if (_frames == 6 && RealmwalkerScreens.TourWait != null && !RealmwalkerScreens.TourWait(_waited++) && _waited < 1800)
            {
                _frames = 5;
                return;
            }
            if (_frames == 40)
            {
                UIPreview.ExitAfterShot = false;
                UIPreview.ReadyToShoot = true;
            }
            if (_frames == 45)
            {
                _step++;
                _frames = 0;
            }
        }
    }
}
