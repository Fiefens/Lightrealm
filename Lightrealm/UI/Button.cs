using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public class Button
    {
        public string Text = "";
        public string LocId;
        // language-file ID of a hint shown above the button on hover
        public string HintId;
        // drawn instead of the label (the main menu's language globe)
        public Texture2D Icon;
        public Func<string> LabelFn;
        public string DisplayText => LabelFn != null ? LabelFn() : LocId != null ? Loc.T(LocId) : Loc.Label(Text);
        public Rectangle Hitbox;           // in "virtual" coordinates (2560×1440 space)
        public List<string> GameStates = new List<string>();
        public bool InvisibleLock = false;
        public bool CustomDraw = false;
        public bool Disabled = false;
        // drawn highlighted, for toggle pairs (Singleplayer / Multiplayer)
        public bool Selected = false;
        public static Func<Button, bool> TurnLocked;

        public bool Inactive => Disabled || (TurnLocked != null && TurnLocked(this));

        public bool Visible
        {
            get
            {
                if (InvisibleLock)
                {
                    return false;
                }
                return GameStates.Contains(Game1.GameState) || GameStates.Contains("buttonwildcard");
            }
        }

        // Constructor
        public Button(string text, int X, int Y, int Width, List<string> gameStates)
        {
            Hitbox = new Rectangle(X, Y, Width, 64); // 64 high in virtual space
            Text = text;
            GameStates = gameStates;

            // Add to global list
            Game1.Buttons.Add(this);
        }

        // 1. Adjust Mouse to the Virtual Space ---------------------------------------
        private Point GetAdjustedMousePosition()
        {
            // 1. Real window dimensions
            float windowWidth = Game1.PreferredBackBufferWidth;
            float windowHeight = Game1.PreferredBackBufferHeight;

            // 2. The same scale factors you used in spriteBatch.Begin(...)
            float scaleX = windowWidth / 2560f;
            float scaleY = windowHeight / 1440f;

            // 3. Same offset (letterboxing/pillarboxing)
            int offsetX = (int)((windowWidth - 2560f * scaleX) / 2);
            int offsetY = (int)((windowHeight - 1440f * scaleY) / 2);

            // 4. Invert the transform
            int realMouseX = Game1.currentMouseState.X;
            int realMouseY = Game1.currentMouseState.Y;

            float virtX = (realMouseX - offsetX) / scaleX;
            float virtY = (realMouseY - offsetY) / scaleY;

            return new Point((int)virtX, (int)virtY);
        }

        // 2. Draw: No Manual Scaling! ---------------------------------------
        // we just draw using our 'Hitbox' in the *virtual* coordinate system
        public void Draw(SpriteBatch spriteBatch)
        {
            if (!Visible || CustomDraw)
            {
                return;
            }

            // Check hover by using adjusted mouse
            Point adjustedMousePos = GetAdjustedMousePosition();
            bool hovered = Hitbox.Contains(adjustedMousePos);
            Color buttonColor = hovered ? Color.White : new Color(200, 200, 200);




            if (hovered && Text.StartsWith("Autosave:"))
            {
                spriteBatch.DrawString(Game1.Shibafont, Loc.Show(Autosave.HoverText), new Vector2(50, 1320), Color.White);

                if (Autosave.EveryNLocations != 0)
                {
                    spriteBatch.DrawString(Game1.Shibafont, Loc.T("button.if_saving_games_takes_too_long"), new Vector2(50, 1350), Color.White);
                }
            }
            else if (hovered && Text.StartsWith(Loc.EnLabel("button.edit_appearance")))
            {
                if (!((Game1.MostRecentPartyTurnArchitect.Room != null ? Game1.MostRecentPartyTurnArchitect.Room.Objects : Game1.MostRecentPartyTurnArchitect.Block.Objects).Any(o => o.Type == "chromaweaver")))
                {
                    spriteBatch.DrawString(Game1.Shibafont, Loc.T("button.you_need_to_be_near_a"), new Vector2(50, 1400), Color.White);
                }
            }
            else if (hovered && Text.StartsWith(Loc.EnLabel("button.path_to_exit")))
            {
                Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.order_your_party_to_locate_the"), 2235, 70, Game1.BabyShibafont, Color.White);
                Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.use_all_turns_to_leave_the"), 2235, 100, Game1.BabyShibafont, Color.White);
            }
            else if (hovered && Text == (Loc.EnLabel("button.ascendant")))
            {
                Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.this_mode_provides_no_guidance"), 2060, 700, Game1.BabyShibafont, Color.White);
                Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.please_familiarize_yourself_with_chronicle_before"), 2060, 720, Game1.BabyShibafont, Color.White);
            }
            else if (hovered && Text.StartsWith(Loc.EnLabel("button.sweep_structure_loot")))
            {
                if(Game1.MostRecentPartyTurnArchitect != null && Game1.MostRecentPartyTurnArchitect.Room != null && Game1.MostRecentPartyTurnArchitect.Structure.Type == "market")
                {
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.with_certain_guards_outside_this"), 2235, 70, Game1.BabyShibafont, Color.Pink);
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.action_might_be_unwise"), 2235, 100, Game1.BabyShibafont, Color.Pink);
                }
                else if (Game1.MostRecentPartyTurnArchitect != null && Game1.MostRecentPartyTurnArchitect.Room != null && Game1.MostRecentPartyTurnArchitect.Structure.Type == "prism")
                {
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.with_certain_mines_around_this"), 2235, 70, Game1.BabyShibafont, Color.Pink);
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.action_might_be_unwise"), 2235, 100, Game1.BabyShibafont, Color.Pink);
                }
                else
                {
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.order_your_party_to_carry_all"), 2235, 70, Game1.BabyShibafont, Color.White);
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.inside_this_building_outside_of_the"), 2235, 100, Game1.BabyShibafont, Color.White);
                    Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.this_might_take_a_while_if"), 2235, 130, Game1.BabyShibafont, Color.Pink);
                }
            }
            else if (hovered && Text.StartsWith(Loc.EnLabel("button.drift_again")) && GameStates[0] == "dead")
            {
                Game1.DrawCenteredText(spriteBatch, Loc.T("drift.dead.again_hint_1"), 1000, Game1.BabyShibafont, Color.White);
                Game1.DrawCenteredText(spriteBatch, Loc.T("drift.dead.again_hint_2"), 1030, Game1.BabyShibafont, Color.White);
            }
            else if (hovered && Text.StartsWith(Loc.EnLabel("button.resume_the_cycle")) && GameStates[0] == "dead")
            {
                Game1.DrawCenteredText(spriteBatch, Loc.T("button.you_will_re_enter_your_world"), 1000, Game1.BabyShibafont, Color.White);
                Game1.DrawCenteredText(spriteBatch, Loc.T("button.your_dead_character_s_impact_will"), 1030, Game1.BabyShibafont, Color.White);
            }
            else if (hovered && Text.StartsWith(Loc.EnLabel("button.assemble_raft")))
            {
                Game1.DrawCenteredTextAtPosition(spriteBatch, Loc.T("button.craft_a_heavy_raft_that_allows"), 2150, 900, Game1.BabyShibafont, Color.Cyan);
            }

            else if (hovered && Text.StartsWith(Loc.EnLabel("button.return_to_title")) && GameStates[0] == "dead")
            {
                if(Game1.CombatSimActive)
                {
                }
                else
                {
                    Game1.DrawCenteredText(spriteBatch, Loc.T("button.save_the_world_and_return_to"), 1000, Game1.BabyShibafont, Color.White);
                    Game1.DrawCenteredText(spriteBatch, Loc.T("button.your_dead_character_s_impact_will"), 1030, Game1.BabyShibafont, Color.White);
                }
            }


            // Shared button style (see UITheme.ButtonFrame)
            if (Inactive)
            {
                UITheme.ButtonFrame(spriteBatch, Hitbox, false, false);
                DrawLabel(spriteBatch, UITheme.Text * 0.35f);
                spriteBatch.Draw(UITheme.Pixel, Hitbox, Color.Black * 0.45f);
                return;
            }
            bool pressedNow = hovered && Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            UITheme.ButtonFrame(spriteBatch, Hitbox, hovered || Selected, pressedNow || Selected);

            DrawLabel(spriteBatch, hovered ? UITheme.Text : UITheme.Text * 0.85f);
            if (hovered && !string.IsNullOrEmpty(HintId))
            {
                string hint = Loc.T(HintId);
                Vector2 hs = Game1.BabyShibafont.MeasureString(Loc.Show(hint));
                var at = new Vector2(Math.Min(Hitbox.Center.X - hs.X / 2f, 2540 - hs.X), Hitbox.Y - hs.Y - 8);
                spriteBatch.DrawString(Game1.BabyShibafont, Loc.Show(hint), new Vector2(Math.Max(20, at.X), at.Y), UITheme.Text);
            }
        }

        void DrawLabel(SpriteBatch spriteBatch, Color color)
        {
            if (Icon != null)
            {
                int side = Math.Min(Hitbox.Width, Hitbox.Height) - 12;
                spriteBatch.Draw(Icon, new Rectangle(Hitbox.Center.X - side / 2, Hitbox.Center.Y - side / 2, side, side), color);
                return;
            }
            string text = DisplayText;
            Vector2 textSize = Game1.Shibafont.MeasureString(Loc.Show(text));
            float scale = 1f, room = Hitbox.Width - 16;
            if (textSize.X > room && textSize.X > 0)
            {
                scale = Math.Max(0.6f, room / textSize.X);
            }
            Vector2 textPos = new Vector2(
                Hitbox.X + (Hitbox.Width - textSize.X * scale) / 2f,
                Hitbox.Y + (Hitbox.Height - textSize.Y * scale) / 2f
            );
            spriteBatch.DrawString(Game1.Shibafont, Loc.Show(text), textPos, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        // 3. Clicked & Pressed: Same principle ---------------------------------------
        public bool Clicked()
        {
            if (!Visible || Inactive)
            {
                return false;
            }

            Point adjustedMousePos = GetAdjustedMousePosition();

            bool mouseJustPressed =
                Game1.previousMouseState.LeftButton == ButtonState.Released &&
                Game1.currentMouseState.LeftButton == ButtonState.Pressed;

            if (mouseJustPressed && Hitbox.Contains(adjustedMousePos))
            {
                Game1.MenuSelect.Play(volume: Game1.SoundVolume / 100f, pitch: 0.0f, pan: 0.0f);
                Game1.ClickUsedAt = Game1.UpdateNumber;   // this click is the button's
                return true;
            }
            return false;
        }

        public bool Pressed()
        {
            if (!Visible || Inactive)
            {
                return false;
            }

            Point adjustedMousePos = GetAdjustedMousePosition();

            bool mouseIsDown = (Game1.currentMouseState.LeftButton == ButtonState.Pressed);

            return mouseIsDown && Hitbox.Contains(adjustedMousePos);
        }
    }
}
