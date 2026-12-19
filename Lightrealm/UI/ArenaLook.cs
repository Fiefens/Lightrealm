using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    // Combat arena, before your first move: two buttons on the right edge (under the pinned tab's icons).
    // Sex: shows the other sex's symbol, click to switch. Race: a flame for the next race in the loop
    // archaix -> luminarch (white flame) -> nightfell (black) -> archaix (gray).
    public static class ArenaLook
    {
        public static long StartCycle = -1;   // set when the arena is made; the buttons go once time moves
        static readonly Rectangle SexRect = new Rectangle(2496, 940, 64, 64);
        static readonly Rectangle RaceRect = new Rectangle(2496, 1012, 64, 64);
        static readonly string[] Loop = { "archaix", "luminarch", "nightfell" };

        static Architect Me => Game1.MostRecentPartyTurnArchitect;

        public static bool Shown => Game1.CombatSimActive && Game1.GameState == "partyturn" && StartCycle >= 0
            && Game1.GameWorld != null && (long)Game1.GameWorld.Cycle == StartCycle && Me != null && Me.IsAlive;

        static string NextRace(Architect a)
        {
            int i = Array.IndexOf(Loop, a.Race?.Name ?? "");
            return Loop[(i + 1) % Loop.Length];
        }

        // true when the click was ours
        public static bool Update(Point mouse, bool clicked)
        {
            if (!Shown || !clicked)
            {
                return false;
            }
            var me = Me;
            if (SexRect.Contains(mouse))
            {
                me.Sex = me.Sex == "male" ? "female" : "male";
                me.UpdateNames();
                return true;
            }
            if (RaceRect.Contains(mouse))
            {
                SetRace(me, Game1.GameWorld.GetRace(NextRace(me)));
                return true;
            }
            return false;
        }

        // a new body of the new race; clothes, gear and learning stay
        static void SetRace(Architect a, Race race)
        {
            if (race == null || race == a.Race)
            {
                return;
            }
            var old = a.Race;
            foreach (var p in old?.Powers ?? Enumerable.Empty<string>())
            {
                a.Powers.Remove(p);
            }
            foreach (var o in a.BodyParts.ToList())
            {
                o.Delete();
            }
            a.BodyParts.Clear();
            a.Race = race;
            a.SelfPopulated = false;
            a.PopulateSelf(false);
            foreach (var p in race.Powers ?? Enumerable.Empty<string>())
            {
                if (!a.Powers.Contains(p))
                {
                    a.Powers.Add(p);
                }
            }
            a.UpdateNames();
        }

        static void Circle(SpriteBatch sb, Vector2 c, float r, Color col)
        {
            const int n = 20;
            for (int i = 0; i < n; i++)
            {
                double a0 = i * Math.PI * 2 / n, a1 = (i + 1) * Math.PI * 2 / n;
                UITheme.Line(sb, c + new Vector2((float)Math.Cos(a0) * r, (float)Math.Sin(a0) * r), c + new Vector2((float)Math.Cos(a1) * r, (float)Math.Sin(a1) * r), col, 3);
            }
        }

        public static void Draw(SpriteBatch sb, Texture2D flame, Point mouse)
        {
            if (!Shown)
            {
                return;
            }
            var me = Me;
            foreach (var r in new[] { SexRect, RaceRect })
            {
                UITheme.ButtonFrame(sb, r, r.Contains(mouse));
            }
            // the other sex's symbol: a ring with a cross below (female) or an arrow up-right (male)
            bool showFemale = me.Sex == "male";
            var c = new Vector2(SexRect.Center.X, SexRect.Center.Y + (showFemale ? -6 : 5));
            var col = showFemale ? new Color(255, 140, 200) : new Color(120, 180, 255);
            Circle(sb, c, 12, col);
            if (showFemale)
            {
                UITheme.Line(sb, c + new Vector2(0, 13), c + new Vector2(0, 29), col, 3);
                UITheme.Line(sb, c + new Vector2(-7, 22), c + new Vector2(7, 22), col, 3);
            }
            else
            {
                var tip = c + new Vector2(20, -20);
                UITheme.Line(sb, c + new Vector2(9, -9), tip, col, 3);
                UITheme.Line(sb, tip, tip + new Vector2(-10, 0), col, 3);
                UITheme.Line(sb, tip, tip + new Vector2(0, 10), col, 3);
            }
            // the next race's flame
            if (flame != null)
            {
                string next = NextRace(me);
                var tint = next == "luminarch" ? Color.White : next == "nightfell" ? new Color(28, 24, 34) : new Color(140, 140, 150);
                var inner = new Rectangle(RaceRect.X + 8, RaceRect.Y + 6, RaceRect.Width - 16, RaceRect.Height - 12);
                float s = Math.Min(inner.Width / (float)flame.Width, inner.Height / (float)flame.Height);
                int w = (int)(flame.Width * s), h = (int)(flame.Height * s);
                sb.Draw(flame, new Rectangle(inner.Center.X - w / 2, inner.Center.Y - h / 2, w, h), tint);
            }
        }
    }
}
