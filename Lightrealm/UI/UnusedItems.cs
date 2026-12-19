using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    // The bottom of the Imbuements screen: what's in the bag and not channeled, worn or held. Click a name to drop it, or drop them all.
    public static class UnusedItems
    {
        public const string Command = "drop_unused";
        const int Top = 1256, RowHeight = 28, Rows = 3, Left = 260, Right = 2300;
        static readonly Rectangle DropAll = new Rectangle(1080, 1374, 400, 50);
        static readonly List<(Rectangle Rect, Object Item)> _rects = new List<(Rectangle, Object)>();

        static bool Money(Object o) => o.Type == "fragment" || (o.Type == "prism" && o.Materials.Count > 0 && o.Materials[0] == Game1.GameWorld.Vitalium);

        // (money stays in the bag)
        public static List<Object> Of(Architect a) => a?.Inventory == null ? new List<Object>()
            : a.Inventory.Where(o => o != null && !Money(o) && o != a.MainHeldObject && o != a.OffHeldObject && !a.Clothing.Contains(o)
                                     && !o.Imbuements.Any(i => i.IsActive && a.AllImbuements.Contains(i))).ToList();

        // id 0: everything unused. Takes no time, like channeling itself
        public static void Drop(Architect a, int id)
        {
            var items = Of(a);
            if (a == null || !a.IsAlive || (a.Room == null && a.Block == null) || items.Count == 0)
            {
                return;
            }
            int cooldown = a.CooldownCycles;
            if (id == 0)
            {
                CommandProcessor.RunCommand(a, Command, new List<Entity>(), Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "drop unused items");
            }
            else if (items.FirstOrDefault(o => o.ID == id) is Object one)
            {
                CommandProcessor.RunCommand(a, "drop_item", new List<Entity> { one }, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "drop unused item");
            }
            a.CooldownCycles = cooldown;
        }

        public static void Update(Architect a, Point mouse, bool clicked)
        {
            if (!clicked || a == null)
            {
                return;
            }
            int id = DropAll.Contains(mouse) ? 0 : _rects.Where(r => r.Rect.Contains(mouse)).Select(r => r.Item.ID).DefaultIfEmpty(-1).First();
            if (id < 0 || Of(a).Count == 0 || TurnActions.InterceptOp("dropunused", new { Id = id }))
            {
                return;
            }
            Drop(a, id);
        }

        public static void Draw(SpriteBatch sb, Architect a, Point mouse)
        {
            _rects.Clear();
            var items = Of(a);
            if (items.Count == 0)
            {
                return;
            }
            var font = UITheme.Small;
            UITheme.Panel(sb, new Rectangle(228, 1244, 2106, 190));
            string title = Loc.T("unused_items.title");
            sb.DrawString(font, Loc.Show(title), new Vector2(1280 - font.MeasureString(Loc.Show(title)).X / 2, Top), UITheme.TextMuted);

            // names in centred rows; what doesn't fit is counted
            var rows = new List<List<(Object Item, string Text, int Width)>> { new() };
            int x = 0, shown = 0;
            foreach (var o in items)
            {
                string text = Loc.Show(o.ReferredToNames[0]);
                int w = (int)font.MeasureString(text).X + 36;
                if (x + w > Right - Left && rows[^1].Count > 0)
                {
                    if (rows.Count == Rows)
                    {
                        break;
                    }
                    rows.Add(new());
                    x = 0;
                }
                rows[^1].Add((o, text, w));
                x += w; shown++;
            }
            int y = Top + RowHeight + 4;
            foreach (var row in rows)
            {
                int at = 1280 - row.Sum(r => r.Width) / 2;
                foreach (var (item, text, width) in row)
                {
                    var rect = new Rectangle(at, y, width, RowHeight);
                    bool over = rect.Contains(mouse);
                    sb.DrawString(font, text, new Vector2(at + 18, y + 2), over ? UITheme.Danger : UITheme.Text);
                    _rects.Add((rect, item));
                    at += width;
                }
                y += RowHeight;
            }
            UITheme.ButtonFrame(sb, DropAll, DropAll.Contains(mouse));
            string label = Loc.Show(Loc.T("unused_items.drop_all"));
            var size = font.MeasureString(label);
            sb.DrawString(font, label, new Vector2(DropAll.Center.X - size.X / 2, DropAll.Center.Y - size.Y / 2), DropAll.Contains(mouse) ? UITheme.Accent : UITheme.Text);
            if (shown < items.Count)
            {
                sb.DrawString(font, Loc.Show(Loc.T("unused_items.more", ("count", items.Count - shown))), new Vector2(DropAll.Right + 24, DropAll.Center.Y - size.Y / 2), UITheme.TextMuted);
            }
        }
    }
}
