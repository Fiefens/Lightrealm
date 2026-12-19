using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class Companion
    {
        // playtest 12-09: "Guide me" (2) is gone for good; 1 = only when stuck, 0 = off
        public static int Mode = 1;
        public static bool Enabled { get => Mode > 0; set => Mode = value ? 1 : 0; }
        public static string ModeName => Loc.T(Mode >= 1 ? "companion.mode.on" : "companion.mode.off");
        public static bool AskAtStart = true;

        class Pending
        {
            public string Id, Text;
            public Architect Who;
            public int LocationId, StructureId;
            public double QueuedAt;
            public Func<bool> Still;     // CompanionDirector: the rule still applies
            public Func<bool> Live;      // checked while it's on screen too: it goes as soon as it stops applying (playtest 12-09)
            public bool Critical;        // what to do right now: goes ahead of the rest, replacing a lesser line
            public Action Missed;        // dropped before it was read: it may be said again
            public bool Now;             // an idea the player clicked: shown at once
        }

        static readonly List<Pending> _queue = new();
        static double _clock, _shownSince = -1, _nextAllowed;
        static string _showingId;
        static Pending _showing;

        // tips about where you are
        static readonly HashSet<string> Ambient = new()
        {
            "shadowstorage", "chromaweaver", "howtoenter", "enchromalite", "shrine", "craft", "lootplsfrags", "explainloot",
            "explainquickexit", "freebound", "buystuff", "askaround", "superiorarmor", "pylondefense", "dangerousapproach",
            "pinkexclamation", "hookrequiresofferassistance", "hookrequiresread", "hookrequiresexamine", "shopping", "howtoleave",
            "advisemarketleave", "claimstructure", "fire", "device",
        };
        // tips about something happening right now
        static readonly HashSet<string> Urgent = new()
        {
            "fallendown", "blind", "unconscious", "orbheal", "pain", "bleeding", "reactions", "messagetoyou", "trymakeattack",
            "paindropweapon", "lowenergy", "repositionorretract", "rafttravel", "debtshibadeath", "alldeath", "strikediagram",
            "bodyslamready", "surrender", "captive", "fire",
        };

        // long: a line stays up for half a minute, and the ones behind it wait their turn
        static double MaxWait(string id) => Urgent.Contains(id) ? 90 : Ambient.Contains(id) ? 270 : id.StartsWith(Loc.En("companion_director.idea")) ? 60 : 900;

        // Is this tip still worth showing (checked when its turn comes)?
        static bool StillRelevant(Pending p)
        {
            var a = p.Who;
            if (_clock - p.QueuedAt > MaxWait(p.Id))
            {
                return false;
            }
            if (p.Still != null && !p.Still())
            {
                return false;
            }
            if (a == null)
            {
                return true;
            }
            if (Ambient.Contains(p.Id) && ((a.Location?.ID ?? -1) != p.LocationId || (a.Structure?.ID ?? -1) != p.StructureId))
            {
                return false;
            }
            switch (p.Id)
            {
                case "fallendown": return a.OnGround;
                case "blind": return a.BlindCycles > 0;
                case "unconscious": return a.UnconsciousCycles > 0;
                case "orbheal": return a.CombatCycles == 0 && (a.Pain > 20 || a.Energy < a.MaxEnergy - 40);
                case "pain": return a.Pain > 40;
                case "bleeding": return a.Bleeding > 4;
                case "lowenergy": return a.Energy < a.MaxEnergy / 3;
                case "messagetoyou": return Game1.GameState == "messagereply";
                case "bodyslamready": return a.BodySlamReady;
                case "surrender": case "strikediagram": case "repositionorretract": return a.CombatCycles > 0;
                case "fire": return a.Room != null && Fire.Burning(a.Room);
            }
            return true;
        }

        // still on screen: is it still true? (the orb-heal line stayed up into the next fight)
        static bool LiveRelevant(Pending p)
        {
            if (p == null || p.Now)
            {
                return true;
            }
            try
            {
                if (p.Live != null && !p.Live())
                {
                    return false;
                }
            }
            catch { return false; }
            var a = p.Who;
            switch (a == null ? null : p.Id)
            {
                case "fallendown": return a.OnGround;
                case "blind": return a.BlindCycles > 0;
                case "unconscious": return a.UnconsciousCycles > 0;
                case "orbheal": return a.CombatCycles == 0;
                case "bodyslamready": return a.BodySlamReady;
                case "surrender": case "strikediagram": case "repositionorretract": return a.CombatCycles > 0;
                case "fire": return a.Room != null && Fire.Burning(a.Room);
            }
            return true;
        }

        public static void Queue(Architect who, string id, string text, Func<bool> still = null, Func<bool> live = null, bool critical = false, Action missed = null)
        {
            if (!Enabled || string.IsNullOrEmpty(text))
            {
                return;
            }
            if (Tutorial.Active && !Tutorial.LetsThrough(id))
            {
                return; // the tutorial does the talking (Tutorial/Tutorial.cs)
            }
            // multiplayer
            if (!Game1.LocalUi(who))
            {
                return;
            }
            if (_showingId == id || _queue.Any(q => q.Id == id))
            {
                return; // (a whole party sees the same tip once)
            }
            var p = new Pending { Id = id, Text = text, Who = who, LocationId = who?.Location?.ID ?? -1, StructureId = who?.Structure?.ID ?? -1, QueuedAt = _clock, Still = still, Live = live, Critical = critical || Urgent.Contains(id), Missed = missed };
            if (p.Critical)
            {
                _queue.Insert(_queue.TakeWhile(q => q.Critical).Count(), p);
            }
            else
            {
                _queue.Add(p);
            }
            CompanionDirector.Log?.Invoke($"queued {id}");
        }

        // an idea the player clicked: replaces whatever is showing, at once
        public static void ShowNow(Architect who, string id, string text)
        {
            if (!Enabled || string.IsNullOrEmpty(text) || !Game1.LocalUi(who))
            {
                return;
            }
            _queue.RemoveAll(q => q.Id == id);
            Game1.CompanionMessages.Clear(); _showingId = null; _showing = null; _shownSince = -1;
            _queue.Insert(0, new Pending { Id = id, Text = text, Who = who, LocationId = who?.Location?.ID ?? -1, StructureId = who?.Structure?.ID ?? -1, QueuedAt = _clock, Now = true });
        }

        internal static IEnumerable<string> TestQueueIds => _queue.Select(q => q.Id);
        internal static double TestReadTime(string text) => ReadTime(text);
        internal static int TestQueued => _queue.Count;

        public static void Clear() { _queue.Clear(); _showingId = null; _showing = null; _shownSince = -1; Game1.CompanionMessages.Clear(); CompanionDirector.Clear(); }

        // layout
        public static int Top => Math.Max(Math.Max(560, ActionBar.Bottom > 0 ? ActionBar.Bottom + 70 : 560), PlaceButtonsBottom());   // under the quick action buttons (and the turn strip)

        static int PlaceButtonsBottom()
        {
            int bottom = 0;
            foreach (var b in new[] { Game1.TradeButton, Game1.OfferItemButton, Game1.CraftButton, Game1.AskDirectionsButton,
                                      Game1.BuyVesselButton, Game1.AskForWorkButton, Game1.JoinFactionButton, Game1.SummonArchitectButton, Game1.AppearanceButton, Game1.TakeSealButton })
                if (b != null && b.Visible)
                {
                    bottom = Math.Max(bottom, b.Hitbox.Bottom + 16);
                }
            return bottom;
        }
        static Rectangle Box(string text) => CompanionPanel.Box(text, Top);

        public static bool Visible => Game1.CompanionMessages.Count > 0 && Enabled && !Game1.CompanionVoidGameStates.Contains(Game1.GameState)
                               && !InteractionWheel.IsOpen && !Game1.InInventory;

        // playtest 12-09: the popup only takes clicks that land on it; the scene stays usable around it
        static Point _mouse;
        public static bool UnderMouse => Visible && Game1.CompanionMessages.Count > 0 && Box(Game1.CompanionMessages[0]).Contains(_mouse);

        static double ReadTime(string text) => Math.Max(27, (text ?? "").Split(' ').Length * 1.2);

        // how many lines are behind this one
        static int Waiting => _queue.Count(q => StillRelevant(q));

        // update (early in Game1.Update)
        public static void Update(Game1 game, float dt, Point mouse)
        {
            dt = (float)(dt * CompanionDirector.Speed);   // (1 in the game; test runs speed it up)
            _clock += dt;
            _mouse = mouse;
            HoldSwallow();
            if (!Enabled)
            {
                _queue.Clear();
                Game1.CompanionMessages.Clear();
                return;
            }

            if (Game1.CompanionMessages.Count > 0)
            {
                if (!Visible)
                {
                    return; // paused while a menu or the interaction wheel is up
                }
                string text = Game1.CompanionMessages[0];
                var box = Box(text);
                if (_shownSince < 0)
                {
                    _shownSince = _clock;
                }
                bool hover = box.Contains(mouse);
                bool click = Game1.currentMouseState.LeftButton == ButtonState.Pressed && Game1.previousMouseState.LeftButton == ButtonState.Released;
                bool done = false;
                // what to do right now can't wait behind a lesser line (or an older one that's been up a while); that one comes back after
                if (_showing != null && !_showing.Now && (!_showing.Critical || _clock - _shownSince > 6) && _queue.Any(q => q.Critical && StillRelevant(q)))
                {
                    var put = _showing;
                    put.QueuedAt = _clock;
                    Game1.CompanionMessages.Clear();
                    _showingId = null; _showing = null; _shownSince = -1;
                    if (!put.Critical)
                    {
                        _queue.Insert(_queue.TakeWhile(q => q.Critical).Count(), put);   // (an old "right now" is past)
                    }
                    return;
                }
                if (!LiveRelevant(_showing))
                {
                    done = true;   // no longer true: it goes at once
                }
                else if (click && CompanionPanel.GotIt(box).Contains(mouse))
                {
                    done = true;
                    Swallow();
                }
                else if (click && hover)
                {
                    Swallow(); // a click anywhere on the popup stays on it
                }
                else if (!hover && _clock - _shownSince > ReadTime(text))
                {
                    done = true; // read long enough: it goes by itself
                }
                else if (hover)
                {
                    _shownSince = Math.Max(_shownSince, _clock - ReadTime(text) + 2); // hovering keeps it up
                }
                if (done)
                {
                    Game1.CompanionMessages.RemoveAt(0);
                    _showingId = null; _showing = null; _shownSince = -1;
                    _nextAllowed = _clock + 1.5;   // a short breath between lines
                }
                return;
            }

            // pick the next tip that's still worth saying (urgent ones don't wait out the pause)
            for (int i = 0; i < _queue.Count; i++)
            {
                var p = _queue[i];
                if (!StillRelevant(p))
                {
                    _queue.RemoveAt(i);
                    p.Missed?.Invoke();
                    i--;
                    continue;
                }
                if (_clock < _nextAllowed && !p.Critical && !p.Now)
                {
                    continue;
                }
                if (((p.Who ?? CompanionDirector.Me)?.BlindCycles ?? 0) > 0 && !p.Id.Contains("blind"))
                {
                    continue; // blind: only blindness tips (the rest wait, or lapse)
                }
                _queue.RemoveAt(i);
                Game1.CompanionMessages.Add(p.Text);
                _showingId = p.Id; _showing = p; _shownSince = -1;
                break;
            }
        }

        static void Swallow()
        {
            // the press is gone for this frame
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            var p = Game1.previousMouseState;
            Game1.previousMouseState = new MouseState(p.X, p.Y, p.ScrollWheelValue, ButtonState.Released, p.MiddleButton, p.RightButton, p.XButton1, p.XButton2);
            _swallowRelease = true;
        }
        static bool _swallowRelease;

        static void HoldSwallow()
        {
            if (!_swallowRelease)
            {
                return;
            }
            if (Game1.currentMouseState.LeftButton == ButtonState.Released)
            {
                _swallowRelease = false;
                return;
            }
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
        }

        // draw (near the end of Game1.Draw)
        public static void Draw(SpriteBatch sb, Texture2D flame, Color flameColor, Point mouse)
        {
            if (!Visible)
            {
                return;
            }
            string text = Game1.CompanionMessages[0];
            var box = Box(text);
            float fade = _shownSince < 0 ? 0 : (float)Math.Clamp((_clock - _shownSince) / 0.25, 0, 1);
            double left = _shownSince < 0 ? 99 : ReadTime(text) - (_clock - _shownSince);
            if (left < 1)
            {
                fade *= (float)Math.Max(0.15, left);
            }
            // a thin bar showing how long until it goes by itself
            float timer = _shownSince >= 0 && !box.Contains(mouse) ? (float)Math.Clamp(left / ReadTime(text), 0, 1) : -1;
            CompanionPanel.Draw(sb, box, text, flame, flameColor, fade, true, timer, 0, Waiting);
        }
    }
}
