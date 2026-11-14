using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// Replacements for the old full-screen "baked" GUI textures (gui.png, inventory gui.png, ...).
    /// Each layout lists the panels that texture used to contain, in that texture's own pixel space,
    /// and is drawn with UITheme.Panel so every screen shares one frame style and real-text titles.
    /// The rectangles were measured from the original images, so existing text positions still line up.
    /// </summary>
    public static class UILayouts
    {
        public class PanelSpec
        {
            public Rectangle Rect;
            public string Title;
            public bool CenteredTitle;
            public string Body;       // optional help text drawn inside, centred
            public string Key;        // optional id so callers can find a panel (e.g. to show an empty note)

            public PanelSpec(int x, int y, int w, int h, string title = null, bool centered = false, string key = null, string body = null)
            {
                Rect = new Rectangle(x, y, w, h);
                Title = title;
                CenteredTitle = centered;
                Key = key;
                Body = body;
            }
        }

        public class Layout
        {
            public int SourceWidth;
            public int SourceHeight;
            public List<PanelSpec> Panels = new List<PanelSpec>();
            public Layout(int w, int h, params PanelSpec[] panels) { SourceWidth = w; SourceHeight = h; Panels.AddRange(panels); }
        }

        // ------------------------------------------------------------------ main play screen
        public static readonly Layout Main = new Layout(2560, 1440,
            new PanelSpec(30, 30, 620, 269, "Character Info", key: "character"),
            new PanelSpec(664, 31, 1232, 427, "Nearby Sentients", key: "sentients"),
            new PanelSpec(1910, 30, 620, 269, "Structures", key: "structures"),
            new PanelSpec(30, 314, 620, 851, "Observations", key: "log"),
            new PanelSpec(1910, 314, 620, 851, "Objects", key: "objects"));

        public static readonly Layout InStructure = new Layout(2560, 1440,
            new PanelSpec(30, 30, 620, 269, "Character Info", key: "character"),
            new PanelSpec(664, 31, 1232, 427, "Nearby Sentients", key: "sentients"),
            new PanelSpec(30, 314, 620, 851, "Observations", key: "log"),
            new PanelSpec(1910, 314, 620, 851, "Objects", key: "objects"));

        public static readonly Layout Abilities = new Layout(2560, 1440,
            new PanelSpec(664, 31, 1232, 427, "All Abilities"));

        public static readonly Layout Inventory = new Layout(2560, 1440,
            new PanelSpec(30, 31, 548, 404, "Proficiencies"),
            new PanelSpec(620, 29, 1325, 276, "General"),
            new PanelSpec(2026, 31, 478, 1372, "Inventory"),
            new PanelSpec(622, 359, 634, 1037, "Imbuements"),
            new PanelSpec(1309, 357, 636, 672, "Apparel"),
            new PanelSpec(30, 476, 548, 644, "Shortcuts"),
            new PanelSpec(1309, 1091, 636, 313, "Intrigue"));

        public static readonly Layout Message = new Layout(2560, 1440,
            new PanelSpec(545, 209, 1476, 1030));

        public static readonly Layout CombatLens = new Layout(2560, 1440,
            new PanelSpec(225, 209, 2110, 1030));

        public static readonly Layout Reaction = new Layout(2560, 1440,
            new PanelSpec(686, 187, 1173, 1030));

        public const string ReactionHelpText =
            "All chances increase with proficiency, and decrease with destabilization, atypical apparel, attacker proficiency, exposure, and carried weight. " +
            "Chances are affected by a modifier reflecting general surrounding conditions. It is easier to react to attacks at body parts you need to survive.\n\n" +
            "Sustain: Take the hit normally. Does not expose you.\n\n" +
            "Parry: Parry the attack, requires a weapon or shield. More effective with 1 or 2 parry weapons (shortswords, greatswords, battle axes, rapiers, maces). Exposes the utilized arm and hand.\n\n" +
            "Block: Block the attack, requires a shield. Effective, but exposes ALL unblocked body parts.\n\n" +
            "Duck: Duck under the attack. Effectiveness reduced against lower body attacks. Exposes the head greatly, the neck slightly, and the torso very slightly.\n\n" +
            "Jump: Jump over the attack. Effectiveness reduced against upper body attacks. Exposes feet and legs.\n\n" +
            "Roll: Roll away from the attack. Less effective in general, but repositions you, decreasing exposure.\n\n" +
            "Disarm: Attempt to remove the attacker's weapon. Won't cancel the attack, but may cause them to lose their weapon. Does not expose.\n\n" +
            "Redirect: Redirect the attacker's weapon. Slightly less likely, but a success will expose the limb used in the attack.";

        public static readonly Layout ReactionHelp = new Layout(2560, 1440,
            new PanelSpec(430, 110, 1700, 1220, "Reactions", body: ReactionHelpText));

        public const string GettingStartedText =
            "Your continent is divided into districts, 7x7 pockets of importance in the world.\n" +
            "There is a map of your current district in the bottom left. Click the pad on the bottom left to move throughout the area. " +
            "You can also use the numpad, or L-CTRL + QWEADZXC.\n\n" +
            "Right-click anyone or anything, in the scene or in a list, to see what you can do with it.\n\n" +
            "Explore the bottom tab list for further options, and find many different ways to interact with your world. " +
            "Leave for a different location and/or district by moving your character outside of the bottom-left district grid.\n\n" +
            "Conversate, fight, gather, loot, compose, recite, learn, eat, and drink your way to victory, whatever that may be.";

        public static readonly Layout GettingStarted = new Layout(2560, 1440,
            new PanelSpec(690, 202, 1140, 997, "Getting Started", centered: true, body: GettingStartedText));

        // ------------------------------------------------------------------ smaller pieces
        public static readonly Layout ThisList = new Layout(438, 600,
            new PanelSpec(17, 67, 405, 515, "This List", centered: true));

        public static readonly Layout SkillPullUp = new Layout(420, 560, new PanelSpec(30, 60, 351, 500, "Skills", centered: true));
        public static readonly Layout SpellPullUp = new Layout(420, 560, new PanelSpec(41, 60, 351, 500, "Spells", centered: true));
        public static readonly Layout BodyPartPullUp = new Layout(420, 560, new PanelSpec(30, 60, 351, 500, "Body Parts", centered: true));

        public static readonly Layout Companion = new Layout(613, 135, new PanelSpec(0, 0, 613, 135));

        /// <summary>Pinned-actions tab: small icon box, header, and body.</summary>
        public static readonly Layout Favorites = new Layout(256, 720,
            new PanelSpec(2, 2, 65, 59),
            new PanelSpec(66, 2, 188, 59),
            new PanelSpec(66, 60, 188, 658));

        /// <summary>One bottom action tab: header plus the pull-up body.</summary>
        public static readonly Layout CommandTab = new Layout(192, 1440,
            new PanelSpec(2, 2, 188, 59),
            new PanelSpec(2, 60, 188, 1380));

        public static readonly Layout RepositionBase = new Layout(320, 320, new PanelSpec(55, 4, 210, 312));

        public static readonly Layout Frame = new Layout(176, 176, new PanelSpec(0, 0, 176, 176));

        // ------------------------------------------------------------------ drawing
        public static void Draw(SpriteBatch sb, Layout layout, Rectangle dest, Color? tint = null)
        {
            float sx = dest.Width / (float)layout.SourceWidth;
            float sy = dest.Height / (float)layout.SourceHeight;
            Color? edge = tint.HasValue && tint.Value != Color.White ? UITheme.Mute(UITheme.Edge, 0.5f, 0.6f) : (Color?)null;

            foreach (var p in layout.Panels)
            {
                Rectangle r = Map(p.Rect, dest, sx, sy);
                UITheme.Panel(sb, r, null, false, edge);

                if (!string.IsNullOrEmpty(p.Body))
                {
                    var area = new Rectangle(r.X + 60, r.Y + 70, r.Width - 120, r.Height - 110);
                    UITheme.TextBlockCentered(sb, UITheme.Small, p.Body, area, UITheme.Text);
                }
            }

            // Titles go on top of every panel so overlapping panels never cover a plate.
            foreach (var p in layout.Panels)
            {
                if (string.IsNullOrEmpty(p.Title)) continue;
                Rectangle r = Map(p.Rect, dest, sx, sy);
                UITheme.Title(sb, r, p.Title, p.CenteredTitle);
            }
        }

        public static void Draw(SpriteBatch sb, Layout layout, Vector2 position, float scale, Color? tint = null)
        {
            var dest = new Rectangle((int)position.X, (int)position.Y, (int)(layout.SourceWidth * scale), (int)(layout.SourceHeight * scale));
            Draw(sb, layout, dest, tint);
        }

        public static Rectangle PanelRect(Layout layout, string key, Rectangle dest)
        {
            float sx = dest.Width / (float)layout.SourceWidth;
            float sy = dest.Height / (float)layout.SourceHeight;
            foreach (var p in layout.Panels)
                if (p.Key == key) return Map(p.Rect, dest, sx, sy);
            return Rectangle.Empty;
        }

        static Rectangle Map(Rectangle r, Rectangle dest, float sx, float sy) =>
            new Rectangle(dest.X + (int)Math.Round(r.X * sx), dest.Y + (int)Math.Round(r.Y * sy),
                          (int)Math.Round(r.Width * sx), (int)Math.Round(r.Height * sy));
    }
}
