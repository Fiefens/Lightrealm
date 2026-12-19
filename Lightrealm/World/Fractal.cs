using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class Fractal
    {
        public const int Permanent = 999999;

        public enum States { Present, Returning, Stranded, Dead }

        static World W => Game1.GameWorld;

        // Out of the world: in the fractal lists or with cycles still to go
        public static bool IsFractal(Architect a) => a != null && (a.FractalCycles > 0 || W?.FractalArchitects?.Contains(a) == true);

        public static States State(Architect a)
        {
            if (a == null || !a.IsAlive)
            {
                return States.Dead;
            }
            if (!IsFractal(a))
            {
                return States.Present;
            }
            if (a.FractalCycles < Permanent)
            {
                return States.Returning;
            }
            if (a.HeldByVoidOwnerId != 0 && Entity.EntityGetOrNull<Architect>(a.HeldByVoidOwnerId) is Architect owner && owner.IsAlive)
            {
                return States.Returning;
            }
            if (a.VeiledById != 0 && a.VeiledById != a.ID && Entity.EntityGetOrNull<Architect>(a.VeiledById) is Architect veiler && veiler.IsAlive && !IsFractal(veiler))
            {
                return States.Returning;
            }
            return States.Stranded;
        }

        // the loss rule: no party member present and alive, and none returning
        public static bool PartyLost()
        {
            var party = W?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || party.Count == 0)
            {
                return true;
            }
            return !party.Any(a => State(a) == States.Present || State(a) == States.Returning);
        }

        public static bool LostToFractal()
            => W?.GamePlayerAssociation?.ActiveParty?.Architects?.Any(a => State(a) == States.Stranded) == true;

        public static string LostText => Loc.En("fractal.your_party_is_lost_to_the");

        public static bool RoomGone(Room r) => r != null && (r.Structure == null || !r.Structure.Rooms.Contains(r) || Entity.EntityGetOrNull<Room>(r.ID) != r);

        public static void Rematerialize(Architect a)
        {
            var (loc, dist, block, _, room) = a.RematerializeLocation;
            if (RoomGone(room))
            {
                block = room.Structure?.Block ?? block;
                room = null;
            }
            a.Location = loc;
            a.District = dist;
            a.Block = block;
            a.Room = room;
            var list = room != null ? room.Architects : block?.Architects;
            if (list != null && !list.Contains(a))
            {
                list.Add(a);
            }
            a.FractalCycles = 0;
            a.VeiledById = 0;
            a.HeldByVoidOwnerId = 0;
        }

        // Same for an object
        public static void Rematerialize(Object o)
        {
            var (_, _, block, _, room) = o.RematerializeLocation;
            if (RoomGone(room))
            {
                block = room.Structure?.Block ?? block;
                room = null;
            }
            o.Block = block;
            o.Room = room;
            var list = room != null ? room.Objects : block?.Objects;
            if (list != null && !list.Contains(o))
            {
                list.Add(o);
            }
            o.FractalCycles = 0;
            o.VeiledById = 0;
        }

        // the "you are in the fractal realm" overlay
        static Architect _motesFor;
        static Rectangle WaitBtn => new Rectangle(1280 - 160, 900, 320, 72);

        static Architect Viewer => Multiplayer.Active ? (MultiplayerGame.ViewCharacter() ?? Game1.MostRecentPartyTurnArchitect) : Game1.MostRecentPartyTurnArchitect;

        static bool Showing(out Architect v)
        {
            v = Viewer;
            if (W == null || v == null || !v.IsAlive || !IsFractal(v))
            {
                return false;
            }
            return Game1.GameState == "partyturn" || Game1.GameState == "otherturn";
        }

        public static bool OnlyReturningLeft()
        {
            var party = W?.GamePlayerAssociation?.ActiveParty?.Architects;
            return party != null && party.Any(a => a.IsAlive) && party.Where(a => a.IsAlive).All(a => State(a) == States.Returning);
        }

        static bool _prevDown;
        public static bool Update(Point mouse)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown;
            _prevDown = down;
            if (!Showing(out var v))
            {
                _motesFor = null;
                return false;
            }
            if (_motesFor != v)
            {
                _motesFor = v;
                Fx.DiamondFx.Passive("fractalrealm", v);
            }
            if (!click || !OnlyReturningLeft() || !WaitBtn.Contains(mouse))
            {
                return false;
            }
            // single player
            if (!Multiplayer.Active)
            {
                WaitUntilReturn(20000);
            }
            return true;
        }

        public static int WaitUntilReturn(int maxCycles)
        {
            int n = 0;
            var party = W.GamePlayerAssociation.ActiveParty.Architects;
            while (n < maxCycles && !party.Any(a => State(a) == States.Present) && !PartyLost())
            {
                double c = W.Cycle;
                Game1.IncrementAndCycleWorld();
                if (W.Cycle != c)
                {
                    n++;
                }
                if (Game1.GameState == "dead")
                {
                    break;
                }
            }
            return n;
        }

        public static void Draw(SpriteBatch sb, Point mouse)
        {
            if (!Showing(out var v))
            {
                return;
            }
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), new Color(10, 4, 22) * 0.92f);
            string t = Loc.T("fractal.you_are_in_the_fractal_realm");
            var sz = UITheme.Large.MeasureString(Loc.Show(t));
            sb.DrawString(UITheme.Large, Loc.Show(t), new Vector2(1280 - sz.X / 2, 600), new Color(200, 170, 255));
            string sub = (State(v) == States.Returning ? (v.FractalCycles > 0 && v.FractalCycles < Permanent ? Loc.T("fractal.you_will_return_in_s", ("ceiling", Math.Ceiling(v.FractalCycles / 10.0))) : Loc.T("fractal.someone_can_still_bring_you_back")) : Loc.T("fractal.nothing_will_bring_you_back"));
            var s2 = UITheme.Small.MeasureString(Loc.Show(sub));
            sb.DrawString(UITheme.Small, Loc.Show(sub), new Vector2(1280 - s2.X / 2, 680), UITheme.TextMuted);
            if (OnlyReturningLeft() && !Multiplayer.Active)
            {
                bool hov = WaitBtn.Contains(mouse);
                UITheme.ButtonFrame(sb, WaitBtn, hov, false);
                var ws = UITheme.Large.MeasureString(Loc.T("fractal.wait"));
                sb.DrawString(UITheme.Large, Loc.T("fractal.wait"), new Vector2(WaitBtn.Center.X - ws.X / 2, WaitBtn.Center.Y - ws.Y / 2), UITheme.Text);
            }
        }
    }
}
