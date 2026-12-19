using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class Captives
    {
        static World W => Game1.GameWorld;

        // whether `by` can tie `t` up right now, and why not
        public static bool CanTie(Architect by, Architect t, out string why)
        {
            why = null;
            if (t == null || by == null)
            {
                why = Loc.En("captives.there_s_nobody_to_tie_up");
                return false;
            }
            if (!t.IsAlive)
            {
                why = Loc.En("captives.there_s_no_need_to_tie");
                return false;
            }
            if (t == by)
            {
                why = Loc.En("captives.you_can_t_tie_yourself_up");
                return false;
            } // teammates are architects like any other
            if (t.DraggedBy == by)
            {
                why = Loc.En("captives.is_already_at_the_end_of", ("T", Game1.Capitalize(t.ReferredToNames[0])));
                return false;
            }
            if (t.Block != by.Block || t.Room != by.Room)
            {
                why = Loc.En("captives.they_re_not_close_enough");
                return false;
            }
            if (t.IsColossal)
            {
                why = Loc.En("captives.no_rope_would_hold_something_that");
                return false;
            }
            // only someone who has surrendered
            bool yielded = t.Bound || t.ArchitectsWhoISurrenderedTo.Any(a => a == by || (W?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true));
            if (!yielded)
            {
                why = Loc.En("captives.won_t_let_you_they_have", ("T", Game1.Capitalize(t.ReferredToNames[0])));
                return false;
            }
            return true;
        }

        public static void Tie(Architect by, Architect t)
        {
            t.Bound = true;
            t.DraggedBy = by;
            Stabilize(t);   // tying them up, you bind their wounds too
            t.Task = ""; t.TargetArchitect = null; t.CyclesLeftInTask = 0; t.CombatCycles = 0;
            t.NextMigrationLocation = null;
            // a captive is kept, not swept away when a district unloads
            t.Transient = false; t.AddToNumberOnReload = false; t.Significant = true;
            if (by.Room != null ? !by.Room.Architects.Contains(t) : !by.Block.Architects.Contains(t))
            {
                MoveTo(t, by);
            }
            Quests.QuestRuntime.Interacted(by, t, "tie");
        }

        public static void LetGo(Architect t) => t.DraggedBy = null;

        static void Stabilize(Architect t)
        {
            t.Bleeding = 0;
            decimal floor = Math.Max(1, t.MaxEnergy * 0.05m);
            if (t.Energy < floor)
            {
                t.Energy = floor;
            }
        }

        // Everyone being led by this architect
        public static IEnumerable<Architect> LedBy(Architect by) =>
            W?.AllHistoricalArchitects == null || by == null ? Enumerable.Empty<Architect>()
            : Game1.LoadedArchitects.Where(a => a != null && a.DraggedBy == by).Concat(W.AllHistoricalArchitects.Where(a => a != null && a.DraggedBy == by)).Distinct();

        public static void Follow(Architect t)
        {
            var by = t.DraggedBy;
            if (by == null)
            {
                return;
            }
            if (!t.IsAlive || !t.Bound)
            {
                t.DraggedBy = null;
                return;
            }
            Stabilize(t);
            // tied: nobody to go after any more
            if (t.TargetArchitect != null)
            {
                t.TargetArchitect = null;
                t.Task = "";
                t.CyclesLeftInTask = 0;
            }
            // the one holding the rope went down: the captive stays here, tied
            if (!by.IsAlive || by.UnconsciousCycles > 0)
            {
                t.DraggedBy = null;
                return;
            }
            // on the way somewhere
            if (by.Block == null || by.District != t.District)
            {
                return;
            }
            if (t.Block != by.Block || t.Room != by.Room)
            {
                MoveTo(t, by);
            }
            if (by.GetDistance(t) > 1)
            {
                by.ModifyDistance(t, 1 - by.GetDistance(t));
            }
        }

        static void MoveTo(Architect t, Architect by)
        {
            t.Room?.Architects.Remove(t); t.Block?.Architects.Remove(t);
            t.Block = by.Block; t.Room = by.Room;
            if (by.Room != null)
            {
                by.Room.Architects.Add(t);
            }
            else
            {
                by.Block.Architects.Add(t);
            }
        }

        public static void Travelled(Location l, District d)
        {
            var party = W?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || d == null)
            {
                return;
            }
            // anyone on a party member's rope, wherever they were left listed
            var led = W.AllHistoricalArchitects.Concat(Game1.LoadedArchitects).Concat(W.AllLocations.Where(x => x?.Districts != null).SelectMany(x => x.Districts).SelectMany(x => x.DistrictArchitects))
                       .Where(a => a != null && a.IsAlive && a.DraggedBy != null && party.Contains(a.DraggedBy)).Distinct().OrderBy(a => a.ID).ToList();
            foreach (var t in led)
            {
                t.District?.DistrictArchitects.Remove(t);
                Game1.LoadedArchitects.Remove(t);
                t.Room?.Architects.Remove(t); t.Block?.Architects.Remove(t);
                t.Room = null; t.Block = null;
                t.Location = l; t.District = d;
                if (!d.DistrictArchitects.Contains(t))
                {
                    d.DistrictArchitects.Add(t);
                }
                t.NextMigrationLocation = null;
            }
        }

        // drawing
        public static void DrawRopes(SpriteBatch sb)
        {
            var px = UITheme.Pixel;
            if (px == null || W == null)
            {
                return;
            }
            foreach (var t in Game1.LoadedArchitects)
            {
                if (t?.DraggedBy == null || !t.IsAlive)
                {
                    continue;
                }
                if (!Fx.DiamondFx.TryHand(t, out var from) || !Fx.DiamondFx.TryHand(t.DraggedBy, out var to))
                {
                    continue;
                }
                // a little slack: the rope sags in the middle
                var mid = (from + to) / 2 + new Vector2(0, Math.Min(60, Vector2.Distance(from, to) * 0.15f));
                Segment(sb, px, from, mid); Segment(sb, px, mid, to);
            }
        }

        public static void DrawChains(SpriteBatch sb)
        {
            if (UITheme.Pixel == null || W == null)
            {
                return;
            }
            foreach (var t in Game1.LoadedArchitects)
            {
                if (t == null || !t.Bound || !t.IsAlive)
                {
                    continue;
                }
                if (!Fx.DiamondFx.TryBox(t, out var box) || box.Width <= 0)
                {
                    continue;
                }
                float p = Math.Max(1f, box.Height / (float)CharacterSheets.CellH);   // one art pixel on screen
                int gw = (int)Math.Round(box.Width / p), gh = (int)Math.Round(box.Height / p);
                int L = (int)(gw * 0.15f), R = gw - 1 - (int)(gw * 0.15f), T = (int)(gh * 0.36f), B = (int)(gh * 0.62f);
                Chain(sb, box, p, L, T, R, B); Chain(sb, box, p, R, T, L, B);
                int wy = (int)(gh * 0.55f);
                Chain(sb, box, p, (int)(gw * 0.05f), wy, gw - 1 - (int)(gw * 0.05f), wy);
            }
        }

        static void Chain(SpriteBatch sb, Rectangle box, float p, int x0, int y0, int x1, int y1)
        {
            var dark = new Color(38, 38, 44); var steel = new Color(168, 172, 184); var shade = new Color(104, 108, 122);
            var pts = new System.Collections.Generic.List<Point>();
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, err = dx + dy;
            for (int x = x0, y = y0; ; )
            {
                pts.Add(new Point(x, y));
                if (x == x1 && y == y1)
                {
                    break;
                }
                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x += sx;
                }
                if (e2 <= dx)
                {
                    err += dx;
                    y += sy;
                }
            }
            foreach (var q in pts) Px(sb, box, p, q.X, q.Y + 1, dark);   // shadow first, so the links sit on it
            for (int i = 0; i < pts.Count; i++) Px(sb, box, p, pts[i].X, pts[i].Y, (i / 2) % 2 == 0 ? steel : shade);
        }

        static void Px(SpriteBatch sb, Rectangle box, float p, int gx, int gy, Color c)
        {
            int xa = box.X + (int)Math.Round(gx * p), xb = box.X + (int)Math.Round((gx + 1) * p);
            int ya = box.Y + (int)Math.Round(gy * p), yb = box.Y + (int)Math.Round((gy + 1) * p);
            UITheme.Fill(sb, new Rectangle(xa, ya, Math.Max(1, xb - xa), Math.Max(1, yb - ya)), c);
        }

        static void Segment(SpriteBatch sb, Texture2D px, Vector2 a, Vector2 b)
        {
            var d = b - a; float len = d.Length();
            if (len < 1)
            {
                return;
            }
            float ang = (float)Math.Atan2(d.Y, d.X);
            sb.Draw(px, a, null, new Color(40, 28, 16), ang, Vector2.Zero, new Vector2(len, 6), SpriteEffects.None, 0);
            sb.Draw(px, a + new Vector2(0, 1), null, new Color(150, 115, 70), ang, Vector2.Zero, new Vector2(len, 3), SpriteEffects.None, 0);
        }
    }
}
