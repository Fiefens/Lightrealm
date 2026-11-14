using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    /// <summary>
    /// The path screen (shown on the character screen while you have souls to channel, or while ~ is held):
    /// the eight paths sit in a ring around your absorbed souls. Click a path to see its level ladder
    /// (reached levels lit, the next one marked), then Channel to spend a soul on it. The old keys still work
    /// (Ctrl+letter to channel).
    /// </summary>
    public static class PathScreen
    {
        public class PathInfo
        {
            public string Name, Stat; public Keys Key; public Color Color;
            public Func<Architect, int> Get; public Action<Architect, int> Set; public Action<Architect> RaiseStat;
        }

        public static readonly PathInfo[] Paths =
        {
            new PathInfo { Name = "Shadow", Stat = "AGL", Key = Keys.X, Color = new Color(110, 120, 230), Get = a => a.PathOfShadowLevel, Set = (a, v) => a.PathOfShadowLevel = v, RaiseStat = a => a.Agility++ },
            new PathInfo { Name = "Life", Stat = "CHA", Key = Keys.L, Color = new Color(92, 196, 96), Get = a => a.PathOfLifeLevel, Set = (a, v) => a.PathOfLifeLevel = v, RaiseStat = a => a.Charisma++ },
            new PathInfo { Name = "Death", Stat = "FOC", Key = Keys.D, Color = new Color(206, 60, 64), Get = a => a.PathOfDeathLevel, Set = (a, v) => a.PathOfDeathLevel = v, RaiseStat = a => a.Focus++ },
            new PathInfo { Name = "Stars", Stat = "CRE", Key = Keys.A, Color = new Color(236, 200, 70), Get = a => a.PathOfStarsLevel, Set = (a, v) => a.PathOfStarsLevel = v, RaiseStat = a => a.Creativity++ },
            new PathInfo { Name = "Heat", Stat = "END", Key = Keys.H, Color = new Color(240, 100, 44), Get = a => a.PathOfHeatLevel, Set = (a, v) => a.PathOfHeatLevel = v, RaiseStat = a => a.Endurance++ },
            new PathInfo { Name = "Body", Stat = "STR", Key = Keys.B, Color = new Color(222, 164, 104), Get = a => a.PathOfBodyLevel, Set = (a, v) => a.PathOfBodyLevel = v, RaiseStat = a => a.Strength++ },
            new PathInfo { Name = "Reality", Stat = "DEX", Key = Keys.R, Color = new Color(214, 100, 110), Get = a => a.PathOfRealityLevel, Set = (a, v) => a.PathOfRealityLevel = v, RaiseStat = a => a.Dexterity++ },
            new PathInfo { Name = "Light", Stat = "AGL", Key = Keys.G, Color = new Color(250, 240, 130), Get = a => a.PathOfLightLevel, Set = (a, v) => a.PathOfLightLevel = v, RaiseStat = a => a.Agility++ },
        };

        /// <summary>What each level of each path gives (level needed, text).</summary>
        static readonly Dictionary<string, (int Level, string Text)[]> Ladder = new()
        {
            { "Shadow", new (int, string)[] {
                (1, "LVL 1: +1 AGL. Slight increase to evasion each succeeding level."),
                (2, "LVL 2: Become slightly harder to see and target."),
                (3, "LVL 3: +1 AGL "),
                (4, "LVL 4: \"become one with shadow\" to go invisible but lose energy. Your items are visible."),
                (4, "Constructs can still see you. Attacking makes you visible."),
                (5, "LVL 5: +1 AGL "),
                (6, "LVL 6: Your possessions and clothing become invisible with you."),
                (7, "LVL 7: +1 AGL "),
                (8, "LVL 8: Energy loss from invisibility cut in half."),
                (9, "LVL 9+: +1 AGL "),
            } },
            { "Life", new (int, string)[] {
                (1, "LVL 1: +1 CHA"),
                (2, "LVL 2: Gain a constant regeneration buff. Speak with Extra Races."),
                (3, "LVL 3: +1 CHA"),
                (4, "LVL 4: Full communication with all creatures."),
                (5, "LVL 5: +1 CHA"),
                (6, "LVL 6: Pacify/Tame animals, add to party. Max of Path LVL animals. Use \"pacify ~\""),
                (7, "LVL 7: +1 CHA"),
                (8, "LVL 8: Buff/augment your animals with \"augment ~\"."),
                (9, "LVL 9+: +1 CHA"),
            } },
            { "Death", new (int, string)[] {
                (1, "LVL 1: +1 FOC"),
                (2, "LVL 2: Raise ((LVL/2) rounded down) weakened undead servants with \"raise ~\""),
                (3, "LVL 3: +1 FOC"),
                (4, "LVL 4: Fire spectral bolts with \"spectralize ~\"."),
                (5, "LVL 5: +1 FOC"),
                (6, "LVL 6: Foes slain by bolts may become undead."),
                (7, "LVL 7: +1 FOC"),
                (8, "LVL 8: Revive on death with 30 energy once a day. Your undead fire spectral bolts."),
                (9, "LVL 9+: +1 FOC"),
            } },
            { "Stars", new (int, string)[] {
                (1, "LVL 1: +1 CRE"),
                (2, "LVL 2: Summon a falling star on strike."),
                (3, "LVL 3: +1 CRE"),
                (4, "LVL 4: Starstruck creatures destabilize."),
                (5, "LVL 5: +1 CRE"),
                (6, "LVL 6: Fire stars from your hands with \"starstrike ~\"."),
                (7, "LVL 7: +1 CRE"),
                (8, "LVL 8: Open a portal to a star and fire a laser with \"starsmite ~\"."),
                (9, "LVL 9+: +1 CRE"),
            } },
            { "Heat", new (int, string)[] {
                (1, "LVL 1: +1 END"),
                (2, "LVL 2: Conjure and throw waves of heat with \"flamestrike ~\"."),
                (3, "LVL 3: +1 END"),
                (4, "LVL 4: Heat objects you hold, with \"sear ~\" to increase damage. Become immune to fire."),
                (5, "LVL 5: +1 END"),
                (6, "LVL 6: Conjure larger waves of heat."),
                (7, "LVL 7: +1 END"),
                (8, "LVL 8: Set self on fire at will with \"inflame\". Increases fire abliities."),
                (9, "LVL 9+: +1 END"),
            } },
            { "Body", new (int, string)[] {
                (1, "LVL 1: +1 STR"),
                (2, "LVL 2: Increases to all physical stats."),
                (3, "LVL 3: +1 STR"),
                (4, "LVL 4: Increased unarmed melee capabilities and agility."),
                (5, "LVL 5: +1 STR"),
                (6, "LVL 6: Unarmed strikes channel radiant energy."),
                (7, "LVL 7: +1 STR"),
                (8, "LVL 8: Gain a considerable boost to speed."),
                (9, "LVL 9+: +1 STR"),
            } },
            { "Light", new (int, string)[] {
                (1, "LVL 1: +1 AGL. Summon sparks with \"conjure spark\". Maximum of Path Level."),
                (2, "LVL 2: Use \"evoke blindness\" to consume a spark and blind nearby hostiles."),
                (3, "LVL 3: +1 AGL"),
                (4, "LVL 4: Consume a spark to strike a target with \"evoke strike at ~\"."),
                (5, "LVL 5: +1 AGL"),
                (6, "LVL 6: Use a spark out of combat to fully heal all nearby friendlies with \"evoke healing\"."),
                (7, "LVL 7: +1 AGL"),
                (8, "LVL 8: Use a spark to conjure a temporary loyal photonexus with \"evoke nexus\"."),
                (9, "LVL 9+: +1 AGL"),
            } },
            { "Reality", new (int, string)[] {
                (1, "LVL 1: +1 DEX"),
                (2, "LVL 2: Increase/Decrease integrity, temperature, aerodynamics, and weight of objects once."),
                (3, "LVL 3: +1 DEX"),
                (4, "LVL 4: Liquify objects and structures with \"liquify ~\""),
                (5, "LVL 5: +1 DEX"),
                (6, "LVL 6: Duplicate objects with \"split ~\"."),
                (7, "LVL 7: +1 DEX"),
                (8, "LVL 8: Remove people from reality with \"blip ~\". Requires time and multiple tries."),
                (9, "LVL 9+: +1 DEX"),
            } },
        };

        static int _selected = -1, _hover = -1;
        static bool _hoverChannel;
        static float _t;
        static bool _prevDown;

        static readonly Rectangle Panel = new Rectangle(250, 120, 2060, 1200);
        static readonly Vector2 Center = new Vector2(800, 730);
        const float RingRadius = 370f;
        static readonly Rectangle Detail = new Rectangle(1360, 220, 880, 1030);
        static Rectangle ChannelButton => new Rectangle(Detail.X + 110, Detail.Bottom - 100, Detail.Width - 220, 66);

        static Vector2 NodePos(int i)
        {
            float ang = -MathHelper.PiOver2 + i * MathHelper.TwoPi / Paths.Length;
            return Center + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * RingRadius;
        }

        public static bool Visible(Architect me)
            => me != null && Game1.InInventory && (me.SpendableLevels > 0 || Keyboard.GetState().IsKeyDown(Keys.OemTilde));

        /// <summary>Spends a soul on a path: the same rules as the Ctrl+letter keys (stat up on odd levels and 9+).</summary>
        public static bool Channel(Architect a, PathInfo p)
        {
            if (a == null || a.SpendableLevels <= 0) return false;
            int lv = p.Get(a) + 1;
            p.Set(a, lv);
            a.SpendableLevels -= 1;
            if (lv % 2 != 0 || lv > 8) p.RaiseStat(a);
            Game1.ProgressTutorial(36);
            return true;
        }

        /// <summary>Called early in Update. Handles hover and clicks, and swallows the click so the inventory doesn't see it.</summary>
        public static void Update(Architect me, Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown;
            _prevDown = down;
            if (!Visible(me)) { _hover = -1; return; }

            _hover = -1;
            for (int i = 0; i < Paths.Length; i++)
                if (Vector2.Distance(m.ToVector2(), NodePos(i)) < 78) _hover = i;
            if (_selected < 0) _selected = 0;
            _hoverChannel = ChannelButton.Contains(m);

            if (click)
            {
                if (_hover >= 0) _selected = _hover;
                else if (_hoverChannel && _selected >= 0 && !TurnActions.InterceptOp("path", new { Name = Paths[_selected].Name })) Channel(me, Paths[_selected]);
            }
            if (down && Panel.Contains(m))
            {
                var c = Game1.currentMouseState;
                Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
            }
        }

        /// <summary>Test harness: pick a path as if clicked.</summary>
        public static void DebugSelect(int i) => _selected = i;

        public static void Draw(SpriteBatch sb, Architect me, float dt)
        {
            _t += dt;
            if (_selected < 0) _selected = 0;
            var font = UITheme.Small; var big = UITheme.Large;
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.6f);
            UITheme.Panel(sb, Panel, "Paths", true, null, new Color(8, 8, 14, 250));

            string souls = me.SpendableLevels == 1 ? "1 soul to channel" : me.SpendableLevels + " souls to channel";
            if (me.SpendableLevels <= 0) souls = "No souls to channel (defeat stronger foes to absorb theirs)";
            var ss = big.MeasureString(souls);
            sb.DrawString(big, souls, new Vector2(Center.X - ss.X / 2, Panel.Y + 60), me.SpendableLevels > 0 ? UITheme.Divine : UITheme.TextMuted);

            // the souls: a pulsing core in the middle with motes circling it
            int n = Math.Max(1, me.SpendableLevels);
            float pulse = 1f + 0.06f * (float)Math.Sin(_t * 3);
            UITheme.Diamond(sb, Center, 120 * pulse, new Color(30, 26, 50));
            UITheme.Ring(sb, Center, 130 * pulse, UITheme.Accent * 0.9f);
            UITheme.Diamond(sb, Center, 34 * pulse, me.SpendableLevels > 0 ? Color.White : UITheme.EdgeDim);
            for (int k = 0; k < Math.Min(12, n * 3); k++)
            {
                float a = _t * (0.6f + 0.13f * (k % 4)) + k * 2.1f;
                float r = 90 + 26 * (float)Math.Sin(_t * 0.7 + k);
                var p = Center + new Vector2((float)Math.Cos(a), (float)Math.Sin(a) * 0.8f) * r;
                UITheme.Diamond(sb, p, 8 + (k % 3) * 3, (me.SpendableLevels > 0 ? UITheme.Accent : UITheme.EdgeDim) * 0.8f);
            }

            // spokes and path nodes
            for (int i = 0; i < Paths.Length; i++)
            {
                var p = Paths[i];
                var pos = NodePos(i);
                int lv = p.Get(me);
                bool sel = i == _selected, hov = i == _hover;
                Color col = lv > 0 ? p.Color : UITheme.Mute(p.Color, 0.35f, 0.55f);
                UITheme.Line(sb, Vector2.Lerp(Center, pos, 0.22f), Vector2.Lerp(Center, pos, 0.74f), (sel ? p.Color : UITheme.EdgeDim) * (sel ? 0.8f : 0.4f), sel ? 3f : 2f);
                if (sel && me.SpendableLevels > 0)
                {
                    // a mote travelling from the souls to the selected path
                    float f = (_t * 0.8f) % 1f;
                    UITheme.Diamond(sb, Vector2.Lerp(Center, pos, 0.2f + 0.55f * f), 12, p.Color * (1 - f * 0.5f));
                }
                float size = sel ? 128 : hov ? 118 : 108;
                UITheme.Diamond(sb, pos, size, UITheme.PanelFillSolid);
                UITheme.Ring(sb, pos, size + 6, sel || hov ? p.Color : col * 0.8f);
                // level pips in an arc above the node: one lit per level reached, up to 9
                for (int k = 0; k < 9; k++)
                {
                    float a = MathHelper.Pi * (1.18f + k * 0.08f);
                    var pp = pos + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 84;
                    UITheme.Diamond(sb, pp, 13, k < lv ? p.Color : UITheme.EdgeDim * 0.7f, k >= lv);
                }
                string lvs = lv > 0 ? lv.ToString() : "-";
                var ls = big.MeasureString(lvs);
                sb.DrawString(big, lvs, pos - ls / 2 + new Vector2(0, 2), lv > 0 ? p.Color : UITheme.TextFaint);
                string name = p.Name + "  (" + p.Stat + ")";
                var ns = font.MeasureString(name);
                var np = new Vector2(pos.X - ns.X / 2, pos.Y + size / 2 + 10);
                UITheme.Fill(sb, new Rectangle((int)np.X - 6, (int)np.Y - 2, (int)ns.X + 12, (int)ns.Y + 4), Color.Black * 0.7f);
                sb.DrawString(font, name, np, sel || hov ? UITheme.Text : UITheme.TextMuted);
            }

            // detail: the selected path's ladder
            {
                var p = Paths[_selected];
                int lv = p.Get(me);
                UITheme.Panel(sb, Detail, null, false, p.Color * 0.9f, new Color(12, 12, 20, 250));
                string title = "Path of " + p.Name;
                var ts = big.MeasureString(title);
                sb.DrawString(big, title, new Vector2(Detail.Center.X - ts.X / 2, Detail.Y + 30), p.Color);
                string sub = (lv > 0 ? "Level " + lv : "Not yet channelled") + "    +1 " + p.Stat + " on odd levels and every level from 9";
                var subs = font.MeasureString(sub);
                sb.DrawString(font, sub, new Vector2(Detail.Center.X - subs.X / 2, Detail.Y + 30 + ts.Y + 6), UITheme.TextMuted);

                float y = Detail.Y + 130;
                if (Ladder.TryGetValue(p.Name, out var rows))
                {
                    foreach (var (need, text0) in rows)
                    {
                        string text = text0.Trim();
                        bool reached = lv >= need;
                        bool next = need == lv + 1;
                        var lines = UITheme.Wrap(font, text, Detail.Width - 110);
                        float h = lines.Count * (font.LineSpacing + 2) + 8;
                        if (next) UITheme.Fill(sb, new Rectangle(Detail.X + 24, (int)y - 4, Detail.Width - 48, (int)h), p.Color * 0.16f);
                        bool cont = !text.StartsWith("LVL");
                        if (!cont) UITheme.Diamond(sb, new Vector2(Detail.X + 50, y + font.LineSpacing / 2f), 14, reached ? p.Color : next ? p.Color * 0.6f : UITheme.EdgeDim, !reached);
                        foreach (var l in lines)
                        {
                            sb.DrawString(font, l, new Vector2(Detail.X + 72, y), reached ? UITheme.Text : next ? UITheme.Text * 0.85f : UITheme.TextFaint);
                            y += font.LineSpacing + 2;
                        }
                        y += 12;
                    }
                }

                // Channel button
                bool can = me.SpendableLevels > 0;
                var b = ChannelButton;
                UITheme.Panel(sb, b, null, false, can ? p.Color : UITheme.EdgeDim, can && _hoverChannel ? UITheme.Mute(p.Color, 0.35f, 0.4f) : new Color(14, 14, 22, 250));
                string bt = can ? "Channel a soul into " + p.Name : "No souls to channel";
                var bs = big.MeasureString(bt);
                sb.DrawString(big, bt, new Vector2(b.Center.X - bs.X / 2, b.Center.Y - bs.Y / 2 + 2), can ? UITheme.Text : UITheme.TextFaint);
            }

            string hint = me.SpendableLevels > 0
                ? "Select a path to see what it grants, then channel a soul into it.    Shortcut: Ctrl + the path's letter."
                : "Select a path to see what it grants.    Release tilde (~) to close.";
            var hs = font.MeasureString(hint);
            sb.DrawString(font, hint, new Vector2(Panel.Center.X - hs.X / 2, Panel.Bottom - 46), UITheme.TextMuted);
        }
    }
}
