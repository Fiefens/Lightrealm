using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class PathScreen
    {
        public class PathInfo
        {
            public string Name, Stat; public Keys Key; public Color Color;
            public Func<Architect, int> Get; public Action<Architect, int> Set; public Action<Architect> RaiseStat;
            // 0 = inner ring (the original eight), 1 = outer ring (the newer eight)
            public int Ring;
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
            new PathInfo { Name = "Time", Stat = "FOC", Key = Keys.T, Color = new Color(120, 210, 200), Ring = 1, Get = a => a.PathOfTimeLevel, Set = (a, v) => a.PathOfTimeLevel = v, RaiseStat = a => a.Focus++ },
            new PathInfo { Name = "Illusions", Stat = "CHA", Key = Keys.I, Color = new Color(220, 130, 230), Ring = 1, Get = a => a.PathOfIllusionsLevel, Set = (a, v) => a.PathOfIllusionsLevel = v, RaiseStat = a => a.Charisma++ },
            new PathInfo { Name = "Ethereality", Stat = "DEX", Key = Keys.E, Color = new Color(160, 120, 210), Ring = 1, Get = a => a.PathOfEtherealityLevel, Set = (a, v) => a.PathOfEtherealityLevel = v, RaiseStat = a => a.Dexterity++ },
            new PathInfo { Name = "Void", Stat = "CRE", Key = Keys.V, Color = new Color(130, 70, 190), Ring = 1, Get = a => a.PathOfVoidLevel, Set = (a, v) => a.PathOfVoidLevel = v, RaiseStat = a => a.Creativity++ },
            new PathInfo { Name = "Storms", Stat = "STR", Key = Keys.S, Color = new Color(170, 210, 255), Ring = 1, Get = a => a.PathOfStormsLevel, Set = (a, v) => a.PathOfStormsLevel = v, RaiseStat = a => a.Strength++ },
            new PathInfo { Name = "Forge", Stat = "END", Key = Keys.F, Color = new Color(235, 130, 60), Ring = 1, Get = a => a.PathOfForgeLevel, Set = (a, v) => a.PathOfForgeLevel = v, RaiseStat = a => a.Endurance++ },
            new PathInfo { Name = Loc.En("path_screen.lore"), Stat = "FOC", Key = Keys.O, Color = new Color(120, 120, 230), Ring = 1, Get = a => a.PathOfLoreLevel, Set = (a, v) => a.PathOfLoreLevel = v, RaiseStat = a => a.Focus++ },
            new PathInfo { Name = "Soul", Stat = "END", Key = Keys.U, Color = new Color(110, 230, 240), Ring = 1, Get = a => a.PathOfSoulLevel, Set = (a, v) => a.PathOfSoulLevel = v, RaiseStat = a => a.Endurance++ },
        };

        // What each level of each path gives (level needed, text)
        static readonly Dictionary<string, (int Level, string Text)[]> Ladder = new()
        {
            { "Shadow", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_agl_each_level")),
                (2, Loc.En("path_screen.lvl_2_a_10_chance_each")),
                (3, (Loc.En("path_screen.lvl_3_1_agl") + " ")),
                (4, Loc.En("path_screen.lvl_4_become_one_with_shadow")),
                (4, Loc.En("path_screen.constructs_can_still_see_you_attacking")),
                (5, (Loc.En("path_screen.lvl_5_1_agl") + " ")),
                (6, Loc.En("path_screen.lvl_6_your_possessions_and_clothing")),
                (7, (Loc.En("path_screen.lvl_7_1_agl") + " ")),
                (8, Loc.En("path_screen.lvl_8_energy_loss_from_invisibility")),
                (9, (Loc.En("path_screen.lvl_9_1_agl") + " ")),
            } },
            { "Life", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_cha")),
                (2, Loc.En("path_screen.lvl_2_speak_with_the_extra")),
                (3, Loc.En("path_screen.lvl_3_1_cha")),
                (4, Loc.En("path_screen.lvl_4_full_communication_with_all")),
                (5, Loc.En("path_screen.lvl_5_1_cha")),
                (6, Loc.En("path_screen.lvl_6_tame_animals_into_your")),
                (7, Loc.En("path_screen.lvl_7_1_cha")),
                (8, Loc.En("path_screen.lvl_8_buff_augment_your_animals")),
                (9, Loc.En("path_screen.lvl_9_1_cha")),
            } },
            { "Death", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_foc")),
                (2, Loc.En("path_screen.lvl_2_raise_corpses_as_weakened")),
                (3, Loc.En("path_screen.lvl_3_1_foc")),
                (4, Loc.En("path_screen.lvl_4_fire_spectral_bolts_with")),
                (5, Loc.En("path_screen.lvl_5_1_foc")),
                (6, Loc.En("path_screen.lvl_6_more_undead_servants_the")),
                (7, Loc.En("path_screen.lvl_7_1_foc")),
                (8, Loc.En("path_screen.lvl_8_revive_on_death_with")),
                (9, Loc.En("path_screen.lvl_9_1_foc")),
            } },
            { "Stars", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_cre")),
                (2, Loc.En("path_screen.lvl_2_your_strikes_may_call")),
                (3, Loc.En("path_screen.lvl_3_1_cre")),
                (4, Loc.En("path_screen.lvl_4_starstruck_creatures_destabilize")),
                (5, Loc.En("path_screen.lvl_5_1_cre")),
                (6, Loc.En("path_screen.lvl_6_fire_stars_from_your")),
                (7, Loc.En("path_screen.lvl_7_1_cre")),
                (8, Loc.En("path_screen.lvl_8_open_a_portal_to")),
                (9, Loc.En("path_screen.lvl_9_1_cre")),
            } },
            { "Heat", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_end")),
                (2, Loc.En("path_screen.lvl_2_conjure_and_throw_waves")),
                (3, Loc.En("path_screen.lvl_3_1_end")),
                (4, Loc.En("path_screen.lvl_4_heat_objects_you_hold")),
                (5, Loc.En("path_screen.lvl_5_1_end")),
                (6, Loc.En("path_screen.lvl_6_your_flame_strikes_set")),
                (7, Loc.En("path_screen.lvl_7_1_end")),
                (8, Loc.En("path_screen.lvl_8_fire_no_longer_hurts")),
                (9, Loc.En("path_screen.lvl_9_1_end")),
            } },
            { "Body", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_str")),
                (2, Loc.En("path_screen.lvl_2_1_str_dex_agl")),
                (3, Loc.En("path_screen.lvl_3_1_str")),
                (4, Loc.En("path_screen.lvl_4_2_agl_once_and")),
                (5, Loc.En("path_screen.lvl_5_1_str")),
                (6, Loc.En("path_screen.lvl_6_unarmed_strikes_channel_radiant")),
                (7, Loc.En("path_screen.lvl_7_1_str")),
                (8, Loc.En("path_screen.lvl_8_gain_a_considerable_boost")),
                (9, Loc.En("path_screen.lvl_9_1_str")),
            } },
            { "Light", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_agl_summon_sparks")),
                (2, Loc.En("path_screen.lvl_2_use_evoke_blindness_to")),
                (3, Loc.En("path_screen.lvl_3_1_agl")),
                (4, Loc.En("path_screen.lvl_4_consume_a_spark_to")),
                (5, Loc.En("path_screen.lvl_5_1_agl")),
                (6, Loc.En("path_screen.lvl_6_use_a_spark_to")),
                (7, Loc.En("path_screen.lvl_7_1_agl")),
                (8, Loc.En("path_screen.lvl_8_use_a_spark_to")),
                (9, Loc.En("path_screen.lvl_9_1_agl")),
            } },
            { "Reality", new (int, string)[] {
                (1, Loc.En("path_screen.lvl_1_1_dex")),
                (2, Loc.En("path_screen.lvl_2_increase_decrease_integrity_temperature")),
                (3, Loc.En("path_screen.lvl_3_1_dex")),
                (4, Loc.En("path_screen.lvl_4_liquify_objects_and_structures")),
                (5, Loc.En("path_screen.lvl_5_1_dex")),
                (6, Loc.En("path_screen.lvl_6_duplicate_objects_with_split")),
                (7, Loc.En("path_screen.lvl_7_1_dex")),
                (8, Loc.En("path_screen.lvl_8_remove_people_from_reality")),
                (9, Loc.En("path_screen.lvl_9_1_dex")),
            } },
            { "Time", Std("FOC",
                Loc.En("path_screen.quickened_5_speed"),
                Loc.En("path_screen.mark_a_moment_then_rewind_within"),
                Loc.En("path_screen.stall_lengthen_a_target_s_cooldown"),
                Loc.En("path_screen.stop_everyone_but_you_freezes_for")) },
            { "Illusions", Std("CHA",
                Loc.En("path_screen.mirror_an_illusory_double_of_you"),
                Loc.En("path_screen.shifting_body_8_of_strikes_miss"),
                Loc.En("path_screen.phantasm_an_illusory_beast_that_fights"),
                Loc.En("path_screen.displacement_reaction_trade_an_incoming_strike")) },
            { "Ethereality", Std("DEX",
                Loc.En("path_screen.thinning_10_of_physical_strikes_pass"),
                Loc.En("path_screen.phase_slip_into_the_fractal_realm"),
                "\"veil ~\" / \"unveil ~\": send a touched object or willing person into the fractal realm and bring them back.",
                Loc.En("path_screen.crossing_once_per_day_take_your")) },
            { "Void", Std("CRE",
                Loc.En("path_screen.open_void_a_void_in_this"),
                Loc.En("path_screen.eject_fire_what_the_void_holds"),
                Loc.En("path_screen.devour_a_creature_below_a_third"),
                Loc.En("path_screen.the_deep_voids_are_permanent_and")) },
            { "Storms", Std("STR",
                Loc.En("path_screen.thunderstrike_spend_charge_and_energy_on"),
                Loc.En("path_screen.channel_pour_charge_into_someone_else"),
                Loc.En("path_screen.overcharge_charge_holds_up_to_150"),
                Loc.En("path_screen.stormform_15_s_of_arcing_lightning"),
                Loc.En("path_screen.1_str_you_carry_a_storm")) },
            { "Forge", Std("END",
                Loc.En("path_screen.temper_a_held_weapon_hits_harder"),
                Loc.En("path_screen.artisan_s_blessing_weapons_you_craft"),
                Loc.En("path_screen.reforge_open_the_reforge_screen_and"),
                Loc.En("path_screen.expand_reforge_to_allow_copying_imbuements")) },
            { Loc.En("path_screen.lore"), Std("FOC",
                Loc.En("path_screen.choose_2_of_4_constellations"),
                Loc.En("path_screen.choose_2_of_4_constellations"),
                Loc.En("path_screen.choose_2_of_4_constellations"),
                Loc.En("path_screen.choose_2_of_4_constellations")) },
            { "Soul", Std("END",
                Loc.En("path_screen.inner_light_1_foc_cre_and"),
                Loc.En("path_screen.harvest_a_soul_from_each_kill"),
                Loc.En("path_screen.project_your_soul_leaves_your_body"),
                Loc.En("path_screen.phylactery_bind_your_soul_to_an")) },
        };

        static (int, string)[] Std(string stat, string l2, string l4, string l6, string l8, string lvl1 = null) => new (int, string)[]
        {
            (1, (Loc.En("path_screen.lvl_1") + " ") + (lvl1 ?? "+1 " + stat)), (2, (Loc.En("path_screen.lvl_2") + " ") + l2), (3, (Loc.En("path_screen.lvl_3_1") + " ") + stat), (4, (Loc.En("path_screen.lvl_4") + " ") + l4),
            (5, (Loc.En("path_screen.lvl_5_1") + " ") + stat), (6, (Loc.En("path_screen.lvl_6") + " ") + l6), (7, (Loc.En("path_screen.lvl_7_1") + " ") + stat), (8, (Loc.En("path_screen.lvl_8") + " ") + l8), (9, (Loc.En("path_screen.lvl_9_1") + " ") + stat),
        };

        public static IEnumerable<(int Level, string Text)> LadderFor(string name)
            => Ladder.TryGetValue(name, out var rows) ? rows : Array.Empty<(int, string)>();

        static int _selected = -1, _hover = -1;
        static bool _hoverChannel;
        static float _t;
        static bool _prevDown;

        static readonly Rectangle Panel = new Rectangle(250, 120, 2060, 1200);
        static readonly Vector2 Center = new Vector2(800, 730);
        const float InnerRadius = 240f, OuterRadius = 470f;
        static readonly Rectangle Detail = new Rectangle(1360, 220, 880, 1030);
        static Rectangle ChannelButton => new Rectangle(Detail.X + 110, Detail.Bottom - 100, Detail.Width - 220, 66);

        static Vector2 NodePos(int i)
        {
            // inner ring
            bool outer = i >= 8;
            float ang = -MathHelper.PiOver2 + (outer ? MathHelper.PiOver4 / 2 + (i - 8) * MathHelper.PiOver4 : i * MathHelper.PiOver4);
            return Center + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * (outer ? OuterRadius : InnerRadius);
        }

        public static bool Open;
        static bool _hoverOpen, _hoverClose;
        // the Paths button beside Return on the character screen (2560x1440)
        public static Rectangle OpenButton => new Rectangle(Game1.MenuRowX(1), 232, 212, 64);
        static Rectangle CloseButton => new Rectangle(Panel.Right - 84, Panel.Y + 18, 60, 60);

        public static bool Visible(Architect me) => me != null && Game1.InInventory && Open && !OtherScreenUp;

        static bool OtherScreenUp => FreeScreens.Is(Game1.GameState) || FreeScreens.Is(Game1.StateToSwitchTo);

        public static bool CloseOnEscape()
        {
            if (!Open)
            {
                return false;
            }
            Open = false;
            return true;
        }

        public static void DrawOpenButton(SpriteBatch sb, Architect me)
        {
            if (me == null || !Game1.InInventory || Open)
            {
                return;
            }
            var b = OpenButton;
            bool souls = me.SpendableLevels > 0;
            float glow = souls ? 0.5f + 0.5f * (float)Math.Sin(_t * 4) : 0f;
            _t += 1f / 60f;
            UITheme.ButtonFrame(sb, b, _hoverOpen);
            if (souls)
            {
                UITheme.Ring(sb, new Vector2(b.Right - 4, b.Y + 4), 10 + 3 * glow, UITheme.Divine); // souls waiting: a pulsing mark
            }
            string t = souls ? Loc.T("path_screen.paths_souls", ("n", me.SpendableLevels)) : Loc.T("path_screen.paths_button");
            var f = UITheme.Large; var ts = f.MeasureString(Loc.Show(t));
            if (ts.X > b.Width - 20)
            {
                f = UITheme.Small;
                ts = f.MeasureString(Loc.Show(t));
            }
            sb.DrawString(f, Loc.Show(t), new Vector2(b.Center.X - ts.X / 2, b.Center.Y - ts.Y / 2 + 2), souls ? UITheme.Divine : UITheme.Text);
        }

        public static bool Channel(Architect a, PathInfo p)
        {
            if (a == null || a.SpendableLevels <= 0)
            {
                return false;
            }
            int lv = p.Get(a) + 1;
            p.Set(a, lv);
            a.SpendableLevels -= 1;
            if (lv % 2 != 0 || lv > 8)
            {
                p.RaiseStat(a);
                a.NoteLevelStat(p.Stat);
            }
            if (p.Name == Loc.En("path_screen.lore"))
            {
                PathLore.OnLevel(a, lv); // path rework P7: a draw of constellations at 2/4/6/8
            }
            return true;
        }

        public static void Update(Architect me, Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown;
            _prevDown = down;
            if (!Game1.InInventory || me == null || OtherScreenUp)
            {
                Open = false;
            }
            if (Game1.InInventory)
            {
                Game1.Inventory.Hitbox.X = Game1.MenuRowX(0); // Return: the row re-centres when Notes appears
            }
            _hoverOpen = !Open && me != null && Game1.InInventory && Game1.GameState == "partyturn" && OpenButton.Contains(m);   // (only where its button is drawn)
            if (_hoverOpen && click)
            {
                Open = true;
                SwallowClick();
                return;
            }
            if (!Visible(me))
            {
                _hover = -1;
                return;
            }
            _hoverClose = CloseButton.Contains(m);
            if (click && (_hoverClose || !Panel.Contains(m)))
            {
                Open = false;
                SwallowClick();
                return;
            }

            _hover = -1;
            for (int i = 0; i < Paths.Length; i++)
                if (Vector2.Distance(m.ToVector2(), NodePos(i)) < 62)
                {
                    _hover = i;
                }
            if (_selected < 0)
            {
                _selected = 0;
            }
            _hoverChannel = ChannelButton.Contains(m);

            bool lore = _selected >= 0 && Paths[_selected].Name == Loc.En("path_screen.lore");
            if (lore)
            {
                PathLore.UpdateChart(me, Detail, m, click && _hover < 0 && !_hoverChannel);
            }
            if (click)
            {
                if (_hover >= 0)
                {
                    _selected = _hover;
                }
                else if (_hoverChannel && _selected >= 0 && !TurnActions.InterceptOp("path", new { Name = Paths[_selected].Name }))
                {
                    Channel(me, Paths[_selected]);
                }
            }
            if (down)
            {
                SwallowClick(); // the screen is modal: nothing under it sees the mouse
            }
        }

        static void SwallowClick()
        {
            var c = Game1.currentMouseState;
            Game1.currentMouseState = new MouseState(c.X, c.Y, c.ScrollWheelValue, ButtonState.Released, c.MiddleButton, c.RightButton, c.XButton1, c.XButton2);
        }

        public static Point NodeCenter(string path) { int i = Array.FindIndex(Paths, p => p.Name == path); return i < 0 ? Point.Zero : NodePos(i).ToPoint(); }
        public static Point ChannelCenter => ChannelButton.Center;

        // Test harness: pick a path as if clicked
        public static void DebugSelect(int i) => _selected = i;

        public static void Draw(SpriteBatch sb, Architect me, float dt)
        {
            _t += dt;
            if (_selected < 0)
            {
                _selected = 0;
            }
            var font = UITheme.Small; var big = UITheme.Large;
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.6f);
            UITheme.Panel(sb, Panel, Loc.En("path_screen.paths"), true, null, new Color(8, 8, 14, 250));
            {
                var cb = CloseButton;
                UITheme.Panel(sb, cb, null, false, _hoverClose ? UITheme.Accent : UITheme.Edge, _hoverClose ? UITheme.Mute(UITheme.Accent, 0.35f, 0.4f) : new Color(14, 14, 22, 250));
                var xs = big.MeasureString("X");
                sb.DrawString(big, "X", new Vector2(cb.Center.X - xs.X / 2, cb.Center.Y - xs.Y / 2 + 2), _hoverClose ? UITheme.Text : UITheme.TextMuted);
            }

            string souls = (me.SpendableLevels == 1 ? Loc.T("path_screen.1_soul_to_channel") : Loc.T("path_screen.souls_to_channel", ("spendable_levels", me.SpendableLevels)));
            if (me.SpendableLevels <= 0)
            {
                souls = Loc.T("path_screen.no_souls_to_channel_defeat_stronger");
            }
            var ss = big.MeasureString(Loc.Show(souls));
            sb.DrawString(big, Loc.Show(souls), new Vector2(Center.X - ss.X / 2, Panel.Y + 60), me.SpendableLevels > 0 ? UITheme.Divine : UITheme.TextMuted);

            // the souls: a pulsing core in the middle with motes circling it
            int n = Math.Max(1, me.SpendableLevels);
            float pulse = 1f + 0.06f * (float)Math.Sin(_t * 3);
            UITheme.Diamond(sb, Center, 80 * pulse, new Color(30, 26, 50));
            UITheme.Ring(sb, Center, 90 * pulse, UITheme.Accent * 0.9f);
            UITheme.Diamond(sb, Center, 26 * pulse, me.SpendableLevels > 0 ? Color.White : UITheme.EdgeDim);
            for (int k = 0; k < Math.Min(12, n * 3); k++)
            {
                float a = _t * (0.6f + 0.13f * (k % 4)) + k * 2.1f;
                float r = 62 + 18 * (float)Math.Sin(_t * 0.7 + k);
                var p = Center + new Vector2((float)Math.Cos(a), (float)Math.Sin(a) * 0.8f) * r;
                UITheme.Diamond(sb, p, 8 + (k % 3) * 3, (me.SpendableLevels > 0 ? UITheme.Accent : UITheme.EdgeDim) * 0.8f);
            }

            // highest-stat paths (PathSuggest)
            var suggested = PathSuggest.Suggest(me);

            // spokes and path nodes
            for (int i = 0; i < Paths.Length; i++)
            {
                var p = Paths[i];
                var pos = NodePos(i);
                int lv = p.Get(me);
                bool sel = i == _selected, hov = i == _hover;
                Color col = lv > 0 ? p.Color : UITheme.Mute(p.Color, 0.35f, 0.55f);
                float spokeEnd = p.Ring == 1 ? 0.88f : 0.80f;
                UITheme.Line(sb, Vector2.Lerp(Center, pos, 0.30f), Vector2.Lerp(Center, pos, spokeEnd), (sel ? p.Color : UITheme.EdgeDim) * (sel ? 0.8f : 0.4f), sel ? 3f : 2f);
                if (sel && me.SpendableLevels > 0)
                {
                    // a mote travelling from the souls to the selected path
                    float f = (_t * 0.8f) % 1f;
                    UITheme.Diamond(sb, Vector2.Lerp(Center, pos, 0.30f + (spokeEnd - 0.30f) * f), 12, p.Color * (1 - f * 0.5f));
                }
                float size = sel ? 108 : hov ? 100 : 92;
                var sug = suggested.FirstOrDefault(s => s.Path == p);
                if (sug != null)
                {
                    UITheme.Ring(sb, pos, size + 22 + 3 * (float)Math.Sin(_t * 2.4), UITheme.Divine * 0.85f);
                }
                else if (lv > 0)
                {
                    UITheme.Ring(sb, pos, size + 22 + 3 * (float)Math.Sin(_t * 2.4), p.Color * 0.85f);   // a path already walked
                }
                UITheme.Diamond(sb, pos, size, UITheme.PanelFillSolid);
                UITheme.Ring(sb, pos, size + 6, sel || hov ? p.Color : col * 0.8f);
                // level pips in an arc above the node: one lit per level reached, up to 9
                for (int k = 0; k < 9; k++)
                {
                    float a = MathHelper.Pi * (1.18f + k * 0.08f);
                    var pp = pos + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 70;
                    UITheme.Diamond(sb, pp, 13, k < lv ? p.Color : UITheme.EdgeDim * 0.7f, k >= lv);
                }
                string lvs = lv > 0 ? lv.ToString() : "-";
                var lf = big.MeasureString(Loc.Show(lvs)).X > size * 0.6f ? font : big;
                var ls = lf.MeasureString(Loc.Show(lvs));
                sb.DrawString(lf, Loc.Show(lvs), pos - ls / 2 + new Vector2(0, 2), lv > 0 ? p.Color : UITheme.TextFaint);
                string name = p.Name + "  (" + p.Stat + ")";
                var ns = font.MeasureString(Loc.Show(name));
                var np = new Vector2(pos.X - ns.X / 2, pos.Y + size / 2 + 10);
                UITheme.Fill(sb, new Rectangle((int)np.X - 6, (int)np.Y - 2, (int)ns.X + 12, (int)ns.Y + 4), Color.Black * 0.7f);
                sb.DrawString(font, Loc.Show(name), np, sel || hov ? UITheme.Text : UITheme.TextMuted);
                if (sug != null)
                {
                    string tag = Loc.T(sug.OffStat ? "path_suggest.tag_next" : "path_suggest.tag_highest");
                    var tsz = font.MeasureString(Loc.Show(tag));
                    sb.DrawString(font, Loc.Show(tag), new Vector2(pos.X - tsz.X / 2, np.Y + ns.Y + 4), UITheme.Divine);
                }
            }

            // detail: the selected path's ladder
            {
                var p = Paths[_selected];
                int lv = p.Get(me);
                UITheme.Panel(sb, Detail, null, false, p.Color * 0.9f, new Color(12, 12, 20, 250));
                if (p.Name == Loc.En("path_screen.lore"))
                {
                    PathLore.DrawChart(sb, me, Detail, _t); // path rework P7: the star chart replaces the ladder
                }
                string title = (p.Name == Loc.En("path_screen.lore") ? "" : Loc.T("path_screen.path_of", ("name", p.Name)));
                var ts = big.MeasureString(Loc.Show(title));
                if (p.Name != Loc.En("path_screen.lore"))
                {
                    sb.DrawString(big, Loc.Show(title), new Vector2(Detail.Center.X - ts.X / 2, Detail.Y + 30), p.Color);
                    string sub = Loc.T("path_screen.1_on_odd_levels_and_every", ("choice", (lv > 0 ? Loc.T("path_screen.level", ("lv", lv)) : Loc.T("path_screen.not_yet_channelled"))), ("stat", p.Stat));
                    var subs = font.MeasureString(Loc.Show(sub));
                    sb.DrawString(font, Loc.Show(sub), new Vector2(Detail.Center.X - subs.X / 2, Detail.Y + 30 + ts.Y + 6), UITheme.TextMuted);
                }

                float y = Detail.Y + 130;
                // why it's shown: the stat it comes from
                if (suggested.FirstOrDefault(s => s.Path == p) is PathSuggest.Pick why)
                {
                    string wl = why.Reason;
                    var wls = font.MeasureString(Loc.Show(wl));
                    sb.DrawString(font, Loc.Show(wl), new Vector2(Detail.Center.X - wls.X / 2, Detail.Y + 92), UITheme.Divine);
                    y += 20;
                }
                if (p.Name != Loc.En("path_screen.lore") && Ladder.TryGetValue(p.Name, out var rows))
                {
                    foreach (var (need, text0) in rows)
                    {
                        string text = text0.Trim();
                        bool reached = lv >= need;
                        bool next = need == lv + 1;
                        var lines = UITheme.Wrap(font, text, Detail.Width - 110);
                        float h = lines.Count * (font.LineSpacing + 2) + 8;
                        if (next)
                        {
                            UITheme.Fill(sb, new Rectangle(Detail.X + 24, (int)y - 4, Detail.Width - 48, (int)h), p.Color * 0.16f);
                        }
                        bool cont = !text.StartsWith("LVL");
                        if (!cont)
                        {
                            UITheme.Diamond(sb, new Vector2(Detail.X + 50, y + font.LineSpacing / 2f), 14, reached ? p.Color : next ? p.Color * 0.6f : UITheme.EdgeDim, !reached);
                        }
                        foreach (var l in lines)
                        {
                            sb.DrawString(font, Loc.Show(l), new Vector2(Detail.X + 72, y), reached ? UITheme.Text : next ? UITheme.Text * 0.85f : UITheme.TextFaint);
                            y += font.LineSpacing + 2;
                        }
                        y += 12;
                    }
                }

                // Channel button
                bool can = me.SpendableLevels > 0;
                var b = ChannelButton;
                UITheme.Panel(sb, b, null, false, can ? p.Color : UITheme.EdgeDim, can && _hoverChannel ? UITheme.Mute(p.Color, 0.35f, 0.4f) : new Color(14, 14, 22, 250));
                string bt = (can ? Loc.T("path_screen.channel_a_soul_into", ("name", p.Name)) : Loc.T("path_screen.no_souls_to_channel"));
                var bs = big.MeasureString(Loc.Show(bt));
                sb.DrawString(big, Loc.Show(bt), new Vector2(b.Center.X - bs.X / 2, b.Center.Y - bs.Y / 2 + 2), can ? UITheme.Text : UITheme.TextFaint);
            }

            string hint = (me.SpendableLevels > 0 ? Loc.T("path_screen.select_a_path_to_see_what") : Loc.T("path_screen.select_a_path_to_see_what_2"));
            var hs = font.MeasureString(Loc.Show(hint));
            sb.DrawString(font, Loc.Show(hint), new Vector2(Panel.Center.X - hs.X / 2, Panel.Bottom - 46), UITheme.TextMuted);
        }
    }
}
