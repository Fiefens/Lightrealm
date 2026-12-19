using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    // the automation menu: an "A" button under the Activated Abilities lens that opens three checkboxes
    // (auto heal, auto pick up weapons, estimated energy). Off in beta builds (Game1.beta)
    public static class HudToggles
    {
        public static bool AutoPickupPref, ShowEnergyPref;
        public static Texture2D OrbTex;   // Game1.HealthGuiT (set at load)

        public static bool Open;

        const int Gap = 6, RowH = 60, RowW = 396;   // narrow enough to stay left of the centre buttons (Trade, Craft...)
        public static Rectangle MenuButton => new Rectangle(Game1.AbilityLensRect.X, Game1.AbilityLensRect.Bottom + Gap, Game1.AbilityLensRect.Width, Game1.AbilityLensRect.Height);
        static Rectangle Menu => new Rectangle(MenuButton.X, MenuButton.Bottom + Gap, RowW + 2 * Gap, 3 * RowH + 4 * Gap);
        public static Rectangle Row(int i) => new Rectangle(Menu.X + Gap, Menu.Y + Gap + i * (RowH + Gap), RowW, RowH);

        static long _shownAt = -10;   // update number when last drawn (clicks only count while shown)
        static readonly HashSet<int> _applied = new();

        static string Hint(int i) => i switch
        {
            0 => Loc.T("hud_toggles.auto_heal"),
            1 => Loc.T("hud_toggles.auto_pickup"),
            _ => Loc.T("hud_toggles.show_energy"),
        };

        static bool On(Architect me, int i) => i switch
        {
            0 => me.AutoHeal,
            1 => me.AutoPickup,
            _ => ShowEnergyPref,
        };

        // every frame in Game1.Update (party turn)
        public static void Update(Game1 g, Architect me, Point mouse, bool click)
        {
            if (Game1.beta || me == null)
            {
                return;
            }
            // your characters take on the saved preference once each
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party != null)
            {
                foreach (var a in party.ToList())
                {
                    if (a != null && MultiplayerGame.IsMine(a) && _applied.Add(a.ID))
                    {
                        a.AutoPickup = AutoPickupPref;
                    }
                }
            }
            // put away once the HUD has been gone a moment (a few updates without a draw is only a slow frame)
            if (_shownAt < Game1.UpdateNumber - 30)
            {
                Open = false;
            }
            if (!click || _shownAt < Game1.UpdateNumber - 6)
            {
                return;
            }
            if (MenuButton.Contains(mouse))
            {
                Open = !Open;
                Game1.ClickUsedAt = Game1.UpdateNumber;
                return;
            }
            if (!Open)
            {
                return;
            }
            if (!Menu.Contains(mouse))
            {
                Open = false;   // a click elsewhere closes it and still does its own thing
                return;
            }
            Game1.ClickUsedAt = Game1.UpdateNumber;
            for (int i = 0; i < 3; i++)
            {
                if (!Row(i).Contains(mouse))
                {
                    continue;
                }
                if (i == 0)
                {
                    bool on = !me.AutoHeal;
                    TurnActions.SendAutoHeal(me, on);
                    Game1.AutoHealPref = on;
                }
                else if (i == 1)
                {
                    me.AutoPickup = !me.AutoPickup;
                    AutoPickupPref = me.AutoPickup;
                }
                else
                {
                    ShowEnergyPref = !ShowEnergyPref;
                }
                g.SaveSettingsPublic();
                return;
            }
        }

        public static void Draw(SpriteBatch sb, Architect me, Point mouse)
        {
            if (Game1.beta || me == null)
            {
                return;
            }
            _shownAt = Game1.UpdateNumber;
            var font = Game1.BabyShibafont;

            var mb = MenuButton;
            bool overButton = mb.Contains(mouse);
            UITheme.ButtonFrame(sb, mb, overButton, Open);
            var letter = Game1.Shibafont.MeasureString("A");
            sb.DrawString(Game1.Shibafont, "A", new Vector2(mb.Center.X - letter.X / 2 + 2, mb.Center.Y - letter.Y / 2 + 4), overButton || Open ? UITheme.Accent : UITheme.Text);
            if (On(me, 0) || On(me, 1) || On(me, 2))
            {
                UITheme.Fill(sb, new Rectangle(mb.Right - 18, mb.Y + 10, 8, 8), UITheme.Accent);   // something in here is on
            }
            if (overButton && !Open)
            {
                string name = Loc.T("hud_toggles.automation");
                var sz = font.MeasureString(Loc.Show(name));
                var box = new Rectangle(mb.Right + 12, mb.Center.Y - (int)sz.Y / 2 - 4, (int)sz.X + 16, (int)sz.Y + 8);
                UITheme.Fill(sb, box, new Color(10, 10, 16, 240));
                UITheme.Outline(sb, box, UITheme.EdgeDim);
                sb.DrawString(font, Loc.Show(name), new Vector2(box.X + 8, box.Y + 4), UITheme.Text);
            }
            if (!Open)
            {
                return;
            }

            UITheme.Panel(sb, Menu, null, false, UITheme.EdgeDim, new Color(10, 10, 16, 245));
            for (int i = 0; i < 3; i++)
            {
                var r = Row(i);
                bool on = On(me, i), hover = r.Contains(mouse);
                if (hover)
                {
                    UITheme.Fill(sb, r, UITheme.Accent * 0.12f);
                }
                var c = new Vector2(r.X + 32, r.Center.Y);
                Color ink = on ? UITheme.Text : UITheme.TextFaint;
                if (i == 0)
                {
                    Heart(sb, c, 15, on ? new Color(240, 90, 110) : ink);
                }
                else if (i == 1)
                {
                    // a blade and an up arrow: pick it back up
                    UITheme.Line(sb, c + new Vector2(-12, 14), c + new Vector2(10, -8), ink, 3f);
                    UITheme.Line(sb, c + new Vector2(-6, 2), c + new Vector2(2, 10), ink, 3f);
                    UITheme.Line(sb, c + new Vector2(14, -2), c + new Vector2(14, -16), on ? UITheme.Accent : ink, 2f);
                    UITheme.Line(sb, c + new Vector2(14, -16), c + new Vector2(9, -11), on ? UITheme.Accent : ink, 2f);
                    UITheme.Line(sb, c + new Vector2(14, -16), c + new Vector2(19, -11), on ? UITheme.Accent : ink, 2f);
                }
                else
                {
                    EstimateOrb(sb, new Rectangle((int)c.X - 17, (int)c.Y - 17, 34, 34), on ? 3 : 2);
                }

                // the checkbox
                var tick = new Rectangle(r.Right - 38, r.Center.Y - 13, 26, 26);
                UITheme.Outline(sb, tick, hover ? UITheme.Accent : UITheme.EdgeDim);
                if (on)
                {
                    UITheme.Fill(sb, new Rectangle(tick.X + 6, tick.Y + 6, 14, 14), UITheme.Accent);
                }

                var lines = UITheme.Wrap(font, Loc.Show(Hint(i)), tick.X - r.X - 72);
                float y = r.Center.Y - lines.Count * font.LineSpacing / 2f;
                foreach (string line in lines)
                {
                    sb.DrawString(font, line, new Vector2(r.X + 62, y), on || hover ? UITheme.Text : UITheme.TextMuted);
                    y += font.LineSpacing;
                }
            }
        }

        // an outline heart from two arcs and a point
        static void Heart(SpriteBatch sb, Vector2 c, float r, Color col)
        {
            Vector2 P(double t)
            {
                double x = 16 * Math.Pow(Math.Sin(t), 3);
                double y = 13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t);
                return c + new Vector2((float)(x / 16 * r), (float)(-y / 16 * r) - 2);
            }
            const int n = 28;
            for (int k = 0; k < n; k++)
            {
                UITheme.Line(sb, P(k * Math.PI * 2 / n), P((k + 1) * Math.PI * 2 / n), col, 2.5f);
            }
        }

        // energy rounded to four steps (1..4), like examining: never the true number
        public static int Band(Architect a)
        {
            if (a.MaxEnergy <= 0)
            {
                return 1;
            }
            double f = Math.Clamp((double)(a.Energy / a.MaxEnergy), 0, 1);
            return f < 0.25 ? 1 : f < 0.5 ? 2 : f < 0.75 ? 3 : 4;
        }

        public static void EstimateOrb(SpriteBatch sb, Rectangle r, int band)
        {
            int v = 40 + band * 50;   // dark (1) to near white (4), like the energy orb
            HudSkin.OrbBorder(sb, r);
            if (OrbTex != null)
            {
                sb.Draw(OrbTex, r, new Color(v, v, v, 255));
            }
            var font = Game1.BabyShibafont;
            var q = font.MeasureString("?");
            float s = r.Height / (q.Y * 1.05f);
            sb.DrawString(font, "?", new Vector2(r.Center.X - q.X * s / 2, r.Center.Y - q.Y * s / 2), band >= 3 ? new Color(30, 30, 40) : Color.White, 0, Vector2.Zero, s, SpriteEffects.None, 0);
        }

        // over everyone's heads in the scene (yours too), before SpeechBubbles.Draw clears the figures
        public static void DrawEnergyEstimates(SpriteBatch sb, IReadOnlyDictionary<Architect, Rectangle> figures)
        {
            if (Game1.beta || !ShowEnergyPref || figures == null)
            {
                return;
            }
            foreach (var (a, fig) in figures)
            {
                if (a == null || !a.IsAlive)
                {
                    continue;
                }
                var head = SpeechBubbles.HeadOf(fig);
                const int d = 30;
                EstimateOrb(sb, new Rectangle(head.X - d / 2, head.Y - 70, d, d), Band(a));
            }
        }

        // auto pick up: the fight's weapons, back in the hands they were in (after auto heal; tried once)
        public static void TryAutoPickup(Architect me)
        {
            if (me == null || !me.PendingAutoPickup || me.HealTryCycles > 0 || me.CombatCycles > 0 || !me.IsAlive)
            {
                return;
            }
            me.PendingAutoPickup = false;
            var here = me.Room != null ? me.Room.Objects : me.Block?.Objects;
            if (here == null)
            {
                return;
            }
            bool acted = false;
            foreach (int id in new[] { me.FightMainWeaponId, me.FightOffWeaponId })
            {
                if (id == 0 || me.MainHeldObject?.ID == id || me.OffHeldObject?.ID == id)
                {
                    continue;
                }
                var o = here.FirstOrDefault(x => x != null && x.ID == id);
                if (o == null)
                {
                    continue;
                }
                CommandProcessor.RunCommand(me, "pick_up_item", new List<Entity> { o }, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "auto pick up");
                acted = true;
                if (me.Inventory.Contains(o))
                {
                    CommandProcessor.RunCommand(me, "wield_item", new List<Entity> { o }, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "auto wield");
                }
            }
            if (acted && me.CooldownCycles > 0)
            {
                Game1.IncrementAndCycleWorld();
            }
        }
    }
}
