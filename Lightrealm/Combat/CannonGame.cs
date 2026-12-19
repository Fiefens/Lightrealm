using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class CannonGame
    {
        public const string HitTag = " [hit]", MissTag = " [miss]";
        // the ball's whole flight across the diamond, seconds
        public const float Flight = 1.5f;
        const float ShowResult = .55f;
        public static readonly Point Centre = new Point(1280, 640);
        const int Half = 300, TargetHalf = 34, BallHalf = 12;

        static Architect _by;
        static List<Entity> _subjects;
        static string _typed;
        static float _t, _target, _resultT;
        static bool? _result;
        static Random _r = new Random();

        public static bool Active => _by != null;
        public static bool OnTarget => Active && _result == null && Vector2.Distance(Ball(_t), Ball(_target)) <= Tolerance;
        static float Tolerance => TargetHalf + BallHalf * .5f + Math.Min(12, (_by?.Dexterity ?? 0) * .6f);

        static Vector2 Ball(float t)
        {
            float u = MathHelper.Clamp(t / Flight, 0, 1);
            float x = Centre.X - Half + 40 + u * (2 * Half - 80);
            float y = Centre.Y + 20 - MathF.Sin(u * MathF.PI) * 200;   // (corner to corner, inside the diamond all the way)
            return new Vector2(x, y);
        }

        public static bool Begin(Architect by, List<Entity> subjects, string typed)
        {
            if (by == null || typed != null && (typed.EndsWith(HitTag) || typed.EndsWith(MissTag)))
            {
                return false;
            }
            if (by != Game1.MostRecentPartyTurnArchitect || !MultiplayerGame.IsMine(by))
            {
                return false;
            }
            var target = subjects?.OfType<Architect>().FirstOrDefault();
            if (!Pirates.CanFireAt(by, target, true))
            {
                return true;
            }
            _by = by; _subjects = new List<Entity>(subjects); _typed = typed ?? Loc.En("cannon_game.fire_cannon");
            _t = 0; _result = null; _resultT = 0;
            _target = Flight * (.3f + (float)_r.NextDouble() * .5f);   // somewhere on the middle of the arc
            return true;
        }

        public static void Cancel() { _by = null; _subjects = null; }

        public static bool Update(float dt)
        {
            if (!Active)
            {
                return false;
            }
            dt = Math.Min(dt, 1 / 30f);
            if (Game1.GameState != "partyturn" || !_by.IsAlive)
            {
                Cancel();
                return false;
            }
            bool click = Game1.currentMouseState.LeftButton == ButtonState.Pressed && Game1.previousMouseState.LeftButton == ButtonState.Released;
            if (_result == null)
            {
                _t += dt;
                if (click)
                {
                    Resolve(OnTarget);
                }
                else if (_t > Flight + .1f)
                {
                    Resolve(false);
                }
            }
            else if ((_resultT += dt) >= ShowResult)
            {
                var by = _by; var subs = _subjects; string typed = _typed + (_result == true ? HitTag : MissTag);
                Cancel();
                CommandProcessor.RunCommand(by, "fire_cannon", subs, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, typed);
            }
            if (click)
            {
                Game1.previousMouseState = Game1.currentMouseState;
                Game1.ClickUsedAt = Game1.UpdateNumber;
            }
            return true;
        }

        public static int Hits, Misses;

        static void Resolve(bool hit)
        {
            _result = hit; _resultT = 0;
            if (hit)
            {
                Hits++;
            }
            else
            {
                Misses++;
            }
            Game1.SFX.Add(hit ? Game1.FlameStrike : Game1.MenuSelect);
        }

        static void Diamond(SpriteBatch sb, Texture2D white, Vector2 c, float half, Color fill)
        {
            // drawn as horizontal rows (a filled rhombus), so it stays crisp at any size
            int h = (int)half;
            for (int dy = -h; dy <= h; dy += 2)
            {
                int w = h - Math.Abs(dy);
                sb.Draw(white, new Rectangle((int)c.X - w, (int)c.Y + dy, Math.Max(1, w * 2), 2), fill);
            }
        }

        public static void Draw(SpriteBatch sb, Texture2D white)
        {
            if (!Active || sb == null || white == null)
            {
                return;
            }
            var c = new Vector2(Centre.X, Centre.Y);
            sb.Draw(white, new Rectangle(0, 0, 2560, 1440), Color.Black * .35f);
            Diamond(sb, white, c, Half + 8, Color.White);
            Diamond(sb, white, c, Half, Color.Black);
            // the arc, dotted faintly
            for (float t = 0; t <= Flight; t += Flight / 40) { var p = Ball(t); sb.Draw(white, new Rectangle((int)p.X - 2, (int)p.Y - 2, 4, 4), Color.White * .18f); }
            var tc = Ball(_target);
            Color red = _result == true ? new Color(255, 210, 80) : new Color(220, 40, 40);
            Diamond(sb, white, tc, TargetHalf + 3, Color.White * .8f);
            Diamond(sb, white, tc, TargetHalf, red);
            var b = Ball(_result == null ? _t : Math.Min(_t, Flight));
            Diamond(sb, white, b, BallHalf + 2, Color.Black);
            Diamond(sb, white, b, BallHalf, OnTarget ? new Color(255, 240, 160) : Color.White);
            string line = _result == null ? Loc.T("cannon_game.click") : _result == true ? Loc.T("cannon_game.hit") : Loc.T("cannon_game.miss");
            var font = Game1.BabyShibafont;
            if (font != null)
            {
                var size = font.MeasureString(Loc.Show(line));
                sb.DrawString(font, Loc.Show(line), new Vector2(c.X - size.X / 2, c.Y + Half + 30), _result == false ? new Color(160, 200, 255) : _result == true ? new Color(255, 210, 80) : Color.White);
            }
        }
    }
}
