using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    /// <summary>
    /// The crafting screen (at a forge): recipes on the left, the materials you carry for the chosen recipe in the
    /// middle, and the recipe card on the right with what it needs, how much you've picked, and a Craft button.
    /// Everything is clickable; the old keys still work (arrows, Right to pick, Enter, Esc). It drives the same
    /// state Game1's crafting code uses (RecipeIndex, CraftingPhase, IndexesForResources), and crafting itself
    /// still happens there: the Craft button just presses Enter for it.
    /// </summary>
    public static class CraftScreen
    {
        /// <summary>Recipe material -> the inventory item type that supplies it (the same as Game1's crafting code).</summary>
        public static readonly Dictionary<string, string> MaterialToObject = new()
        {
            {"cloth", "roll"}, {"wood", "log"}, {"stone", "stone"}, {"metal", "bar"}, {"ore", "ore"},
            {"gemstone", "cut gem"}, {"sand", "pile"}, {"fiber", "bunch"}, {"ice", "block"}, {"glass", "sheet"}
        };

        static readonly Rectangle Panel = new Rectangle(80, 70, 2400, 1300);
        static readonly Rectangle RecipeBox = new Rectangle(120, 150, 760, 1080);
        static readonly Rectangle ItemBox = new Rectangle(920, 150, 700, 1080);
        static readonly Rectangle CardBox = new Rectangle(1660, 150, 780, 1080);
        static Rectangle CraftButton => new Rectangle(CardBox.X + 90, CardBox.Bottom - 110, CardBox.Width - 180, 70);
        static Rectangle AutoButton => new Rectangle(CardBox.X + 90, CardBox.Bottom - 200, CardBox.Width - 180, 60);
        static readonly Rectangle LeaveButton = new Rectangle(120, 1260, 280, 64);
        const int RowH = 34, RecipeRows = 29, ItemRows = 28;
        static int _recipeScroll, _itemScroll;
        static bool _prevDown;
        static int _prevWheel;

        public static string Pretty(string id) => id switch { "roll" => "roll of cloth", "sheet" => "sheet of glass", "bar" => "bar of metal", _ => id };

        static List<Object> RelevantItems(Architect me)
        {
            if (Game1.RecipeIndex < 0 || Game1.RecipeIndex >= Game1.Recipes.Count) return new List<Object>();
            var types = Game1.Recipes[Game1.RecipeIndex].Item2.Distinct().Where(MaterialToObject.ContainsKey).Select(m => MaterialToObject[m]).ToHashSet();
            return me.Inventory.Where(o => types.Contains(o.Type)).ToList();
        }

        static Rectangle RecipeRow(int visibleIndex) => new Rectangle(RecipeBox.X + 20, RecipeBox.Y + 56 + visibleIndex * RowH, RecipeBox.Width - 40, RowH - 4);
        static Rectangle ItemRow(int visibleIndex) => new Rectangle(ItemBox.X + 20, ItemBox.Y + 56 + visibleIndex * RowH, ItemBox.Width - 40, RowH - 4);

        /// <summary>Called first in Game1's crafting update. May push Enter into <paramref name="keys"/> (Craft). Returns true to leave.</summary>
        public static bool Update(Game1 game, Architect me, Point m, List<Keys> keys)
        {
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown; _prevDown = down;
            int wheel = Game1.currentMouseState.ScrollWheelValue; int dw = wheel - _prevWheel; _prevWheel = wheel;

            // keep the keyboard selection in view
            if (Game1.RecipeIndex < _recipeScroll) _recipeScroll = Game1.RecipeIndex;
            if (Game1.RecipeIndex >= _recipeScroll + RecipeRows) _recipeScroll = Game1.RecipeIndex - RecipeRows + 1;
            if (dw != 0)
            {
                if (RecipeBox.Contains(m)) _recipeScroll = Math.Clamp(_recipeScroll - Math.Sign(dw) * 3, 0, Math.Max(0, Game1.Recipes.Count - RecipeRows));
                if (ItemBox.Contains(m)) _itemScroll = Math.Clamp(_itemScroll - Math.Sign(dw) * 3, 0, Math.Max(0, RelevantItems(me).Count - ItemRows));
            }
            if (!click) return false;

            if (LeaveButton.Contains(m)) return true;

            for (int v = 0; v < RecipeRows; v++)
            {
                int i = _recipeScroll + v;
                if (i >= Game1.Recipes.Count) break;
                if (RecipeRow(v).Contains(m))
                {
                    if (i != Game1.RecipeIndex || Game1.CraftingPhase != "selectingredients")
                    {
                        Game1.RecipeIndex = i;
                        Game1.CraftingPhase = "selectingredients";
                        Game1.InventoryCraftingIndex = 0;
                        game.IndexesForResources = new List<int>();
                        _itemScroll = 0;
                    }
                    return false;
                }
            }

            if (Game1.CraftingPhase != "selectingredients") return false;
            var items = RelevantItems(me);
            for (int v = 0; v < ItemRows; v++)
            {
                int k = _itemScroll + v;
                if (k >= items.Count) break;
                if (ItemRow(v).Contains(m))
                {
                    Game1.InventoryCraftingIndex = k;
                    if (game.IndexesForResources.Contains(k)) game.IndexesForResources.Remove(k);
                    else game.IndexesForResources.Add(k);
                    return false;
                }
            }
            if (AutoButton.Contains(m))
            {
                // pick the first items of each needed kind
                game.IndexesForResources = new List<int>();
                foreach (var g in Game1.Recipes[Game1.RecipeIndex].Item2.GroupBy(x => x))
                {
                    if (!MaterialToObject.TryGetValue(g.Key, out var t)) continue;
                    int need = g.Count();
                    for (int k = 0; k < items.Count && need > 0; k++)
                        if (items[k].Type == t && !game.IndexesForResources.Contains(k)) { game.IndexesForResources.Add(k); need--; }
                }
                return false;
            }
            if (CraftButton.Contains(m) && Ready(game, me)) keys.Add(Keys.Enter);
            return false;
        }

        static bool Ready(Game1 game, Architect me)
        {
            if (Game1.CraftingPhase != "selectingredients") return false;
            var items = RelevantItems(me);
            foreach (var g in Game1.Recipes[Game1.RecipeIndex].Item2.GroupBy(x => x))
            {
                if (!MaterialToObject.TryGetValue(g.Key, out var t)) return false;
                int have = game.IndexesForResources.Count(i => i < items.Count && items[i].Type == t);
                if (have < g.Count()) return false;
            }
            return true;
        }

        public static void Draw(SpriteBatch sb, Game1 game, Architect me, Point m)
        {
            var font = UITheme.Small; var big = UITheme.Large;
            UITheme.Panel(sb, Panel, "Crafting", true, null, new Color(8, 8, 14, 248));

            // recipes
            UITheme.Panel(sb, RecipeBox, "Recipes", false, null, new Color(12, 12, 18, 250));
            for (int v = 0; v < RecipeRows; v++)
            {
                int i = _recipeScroll + v;
                if (i >= Game1.Recipes.Count) break;
                var r = RecipeRow(v);
                bool sel = i == Game1.RecipeIndex, hov = r.Contains(m);
                if (sel) UITheme.Fill(sb, r, UITheme.AccentDim * 0.6f);
                else if (hov) UITheme.Fill(sb, r, UITheme.AccentDim * 0.3f);
                UITheme.Diamond(sb, new Vector2(r.X + 14, r.Center.Y), 10, sel ? UITheme.Accent : UITheme.EdgeDim);
                sb.DrawString(font, Pretty(Game1.Recipes[i].Item1), new Vector2(r.X + 32, r.Y + 6), sel ? UITheme.Text : UITheme.Text * 0.85f);
                string mats = string.Join(", ", Game1.Recipes[i].Item2.GroupBy(x => x).Select(g => g.Count() + " " + g.Key));
                var ms = font.MeasureString(mats);
                sb.DrawString(font, mats, new Vector2(r.Right - ms.X - 8, r.Y + 6), UITheme.TextMuted);
            }
            if (Game1.Recipes.Count > RecipeRows)
                sb.DrawString(font, $"{_recipeScroll + 1}-{Math.Min(Game1.Recipes.Count, _recipeScroll + RecipeRows)} of {Game1.Recipes.Count}  (scroll for more)", new Vector2(RecipeBox.X + 24, RecipeBox.Bottom - 34), UITheme.TextFaint);

            bool picking = Game1.CraftingPhase == "selectingredients" && Game1.RecipeIndex >= 0 && Game1.RecipeIndex < Game1.Recipes.Count;
            var items = picking ? RelevantItems(me) : new List<Object>();

            // materials you carry
            UITheme.Panel(sb, ItemBox, "Your Materials", false, null, new Color(12, 12, 18, 250));
            if (!picking)
                UITheme.TextBlockCentered(sb, font, "Click a recipe to see which of your materials it can use.", new Rectangle(ItemBox.X + 40, ItemBox.Y + 200, ItemBox.Width - 80, 200), UITheme.TextMuted);
            else if (items.Count == 0)
                UITheme.TextBlockCentered(sb, font, "You carry nothing this recipe can use. Gather raw resources at empty regions of the world map, and refine them here into bars, rolls and sheets.", new Rectangle(ItemBox.X + 40, ItemBox.Y + 200, ItemBox.Width - 80, 300), UITheme.Notice);
            for (int v = 0; v < ItemRows && picking; v++)
            {
                int k = _itemScroll + v;
                if (k >= items.Count) break;
                var r = ItemRow(v);
                bool on = game.IndexesForResources.Contains(k), hov = r.Contains(m), cur = k == Game1.InventoryCraftingIndex;
                if (on) UITheme.Fill(sb, r, UITheme.Success * 0.22f);
                else if (hov || cur) UITheme.Fill(sb, r, UITheme.AccentDim * 0.3f);
                UITheme.Diamond(sb, new Vector2(r.X + 14, r.Center.Y), 14, on ? UITheme.Success : UITheme.EdgeDim, !on);
                string name = (items[k].Materials.Count > 0 ? items[k].Materials[0].Name + " " : "") + items[k].Type;
                sb.DrawString(font, name, new Vector2(r.X + 34, r.Y + 6), on ? UITheme.Text : UITheme.Text * 0.8f);
            }

            // the recipe card
            UITheme.Panel(sb, CardBox, null, false, picking ? UITheme.Accent : UITheme.EdgeDim, new Color(14, 13, 22, 250));
            if (!picking)
            {
                UITheme.TextBlockCentered(sb, big, "Pick a recipe", new Rectangle(CardBox.X, CardBox.Y + 80, CardBox.Width, 80), UITheme.TextMuted);
            }
            else
            {
                var recipe = Game1.Recipes[Game1.RecipeIndex];
                string title = Pretty(recipe.Item1);
                var ts = big.MeasureString(title);
                sb.DrawString(big, title, new Vector2(CardBox.Center.X - ts.X / 2, CardBox.Y + 40), UITheme.Accent);
                float y = CardBox.Y + 130;
                sb.DrawString(font, "NEEDS", new Vector2(CardBox.X + 60, y), UITheme.TextMuted); y += 40;
                foreach (var g in recipe.Item2.GroupBy(x => x))
                {
                    MaterialToObject.TryGetValue(g.Key, out var t);
                    int need = g.Count();
                    int have = game.IndexesForResources.Count(i => i < items.Count && items[i].Type == t);
                    int carried = items.Count(o => o.Type == t);
                    bool ok = have >= need;
                    sb.DrawString(big, $"{g.Key}", new Vector2(CardBox.X + 60, y), UITheme.Text);
                    string cnt = $"{have} / {need}";
                    var cs = big.MeasureString(cnt);
                    sb.DrawString(big, cnt, new Vector2(CardBox.Right - 60 - cs.X, y), ok ? UITheme.Success : UITheme.Notice);
                    y += big.LineSpacing + 6;
                    // progress pips
                    for (int p = 0; p < need; p++)
                        UITheme.Diamond(sb, new Vector2(CardBox.X + 72 + p * 26, y + 8), 16, p < have ? UITheme.Success : UITheme.EdgeDim, p >= have);
                    sb.DrawString(font, $"(you carry {carried} {t})", new Vector2(CardBox.X + 72 + Math.Max(need, 1) * 26 + 10, y), carried >= need ? UITheme.TextMuted : UITheme.Danger);
                    y += 46;
                }

                bool ready = Ready(game, me);
                bool ah = AutoButton.Contains(m);
                UITheme.Panel(sb, AutoButton, null, false, UITheme.Edge, ah ? new Color(30, 28, 44, 250) : new Color(14, 14, 20, 250));
                var aus = font.MeasureString("Pick materials for me");
                sb.DrawString(font, "Pick materials for me", new Vector2(AutoButton.Center.X - aus.X / 2, AutoButton.Center.Y - aus.Y / 2 + 2), UITheme.Text);
                bool ch = CraftButton.Contains(m) && ready;
                UITheme.Panel(sb, CraftButton, null, false, ready ? UITheme.Success : UITheme.EdgeDim, ch ? new Color(30, 54, 30, 250) : new Color(14, 14, 20, 250));
                string bt = ready ? "Craft " + title : "Pick the materials above";
                var bs = big.MeasureString(bt);
                sb.DrawString(big, bt, new Vector2(CraftButton.Center.X - bs.X / 2, CraftButton.Center.Y - bs.Y / 2 + 2), ready ? UITheme.Text : UITheme.TextFaint);
            }

            bool lh = LeaveButton.Contains(m);
            UITheme.Panel(sb, LeaveButton, null, false, lh ? UITheme.Notice : UITheme.Edge, lh ? new Color(40, 34, 20, 250) : new Color(14, 14, 20, 250));
            var ls = big.MeasureString("Leave");
            sb.DrawString(big, "Leave", new Vector2(LeaveButton.Center.X - ls.X / 2, LeaveButton.Center.Y - ls.Y / 2 + 2), UITheme.Text);
            sb.DrawString(font, "Click a recipe, click materials to use (click again to put back), then Craft.    Keys: arrows, Right to pick, Enter to craft, Esc to go back.",
                new Vector2(LeaveButton.Right + 30, LeaveButton.Center.Y - font.LineSpacing / 2f), UITheme.TextMuted);
        }
    }
}
