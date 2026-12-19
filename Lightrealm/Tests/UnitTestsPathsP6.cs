using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        // A pack item with exactly
        static Object Imbued(string type, int n)
        {
            var o = Item(type, W.Metals[0]);
            o.Imbuements.Clear();
            for (int i = 0; i < n; i++) o.Imbuements.Add(new Imbuement(false, "always", "+attack", 0, 2 + i, o));
            return o;
        }

        static void P6Tests()
        {
            Test("paths: reforge moves an imbuement for 5 energy, never above 3 (items may naturally have more), and the cap re-runs", () =>
            {
                int lv = Me.PathOfForgeLevel, cre = Me.Creativity; decimal e0 = Me.Energy; bool auto = Game1.AutoTurnOn;
                var made = new List<Object>();
                try
                {
                    var a = Imbued("bar", 2); var b = Imbued("bar", 3); var c = Imbued("bar", 0); var d = Imbued("bar", 5);
                    made.AddRange(new[] { a, b, c, d });
                    Me.PathOfForgeLevel = 4; Me.Energy = 100;
                    Expect(!PathForge.Move(Me, a, 0, c) && c.Imbuements.Count == 0, "moved below LVL 6");
                    Me.PathOfForgeLevel = 6;
                    Expect(!PathForge.Move(Me, a, 0, b) && b.Imbuements.Count == 3 && a.Imbuements.Count == 2 && Me.Energy == 100, "moved into an item that already has 3");
                    var imb = a.Imbuements[0];
                    Expect(PathForge.Move(Me, a, 0, c), "a plain move refused");
                    Expect(a.Imbuements.Count == 1 && c.Imbuements.Count == 1 && c.Imbuements[0] == imb && imb.Source == c, "the imbuement didn't move");
                    Expect(Me.Energy == 100 - PathForge.MoveCost, $"move cost {100 - Me.Energy}");
                    Expect(Me.AllImbuements.Contains(imb), "the moved imbuement isn't counted right away");
                    Expect(PathForge.Move(Me, d, 0, a) && d.Imbuements.Count == 4 && a.Imbuements.Count == 2, "couldn't take one from an item with 5");
                    Expect(!PathForge.Move(Me, a, 0, d) && d.Imbuements.Count == 4, "pushed an item with 4 up to 5");
                    var stranger = new Object(null, "bar", new EntityList<Material>() { W.Metals[0] }, null);
                    Expect(!PathForge.Move(Me, a, 0, stranger) && stranger.Imbuements.Count == 0, "moved onto an item you don't hold");
                    // the active cap: Creativity + 3 over everything counted, recomputed by the edit itself
                    Game1.AutoTurnOn = true; Me.Creativity = -1;   // cap 2
                    Expect(PathForge.Move(Me, d, 0, c), "second move refused");
                    int cap = Me.Creativity + 3, on = Me.AllImbuements.Count(i => i.IsActive);
                    Expect(on == System.Math.Min(cap, Me.AllImbuements.Count), $"{on} active after a move with cap {cap} ({Me.AllImbuements.Count} counted)");
                    // the screen path does the same (single player: applied at once)
                    ReforgeScreen.Open(Me);
                    Expect(ReforgeScreen.IsOpen && PhaseScreen.AnyModalOpen(Me), "the Reforge screen doesn't block typing");
                    var cols = ReforgeScreen.Columns();
                    int imbuedNow = PathForge.Carried(Me).Count(o => o.Imbuements.Count > 0);
                    Expect(cols.Count == System.Math.Min(PathForge.MaxColumns, imbuedNow) && (cols.Contains(a) || cols.Count == PathForge.MaxColumns),
                        $"the screen shows {cols.Count} columns for {imbuedNow} imbued items");
                    Expect(ReforgeScreen.Do("move", a, 0, c, Vector2.Zero, Vector2.Zero) && c.Imbuements.Count == 3, "the screen's move failed");
                    Expect(!ReforgeScreen.Do("move", a, 0, c, Vector2.Zero, Vector2.Zero) && c.Imbuements.Count == 3, "the screen pushed past 3");
                }
                finally
                {
                    ReforgeScreen.Close();
                    foreach (var o in made) Me.Inventory.Remove(o);
                    Me.PathOfForgeLevel = lv; Me.Creativity = cre; Me.Energy = e0; Game1.AutoTurnOn = auto;
                    PathForge.Refresh(Me);
                }
            });

            Test("paths: reforge LVL 8 copies for 10 fragments (same 3-cap) and deletes", () =>
            {
                int lv = Me.PathOfForgeLevel; decimal e0 = Me.Energy;
                var made = new List<Object>();
                var purse = Me.Inventory.Where(o => o.Type == "fragment" || o.Type == "prism").ToList();
                try
                {
                    var a = Imbued("bar", 1); var c = Imbued("bar", 2); var full = Imbued("bar", 3);
                    made.AddRange(new[] { a, c, full });
                    for (int i = 0; i < 15; i++) { var f = new Object(null, "fragment", new EntityList<Material>() { W.Vitalium }, null); Me.Inventory.Add(f); made.Add(f); }
                    Me.PathOfForgeLevel = 6; Me.Energy = 100;
                    Expect(!PathForge.Copy(Me, a, 0, c) && c.Imbuements.Count == 2, "copied below LVL 8");
                    Me.PathOfForgeLevel = 8;
                    int worth = PathForge.FragmentWorth(Me);
                    Expect(PathForge.Copy(Me, a, 0, c), "copy refused");
                    Expect(a.Imbuements.Count == 1 && c.Imbuements.Count == 3 && c.Imbuements[2] != a.Imbuements[0] && c.Imbuements[2].Source == c
                        && c.Imbuements[2].BuffOrResult == a.Imbuements[0].BuffOrResult && c.Imbuements[2].SecondPower == a.Imbuements[0].SecondPower, "not a faithful copy");
                    Expect(PathForge.FragmentWorth(Me) == worth - PathForge.CopyFragments, $"fragments {worth} -> {PathForge.FragmentWorth(Me)}");
                    Expect(Me.Energy == 100, "a copy cost energy");
                    Expect(!PathForge.Copy(Me, a, 0, full) && full.Imbuements.Count == 3 && PathForge.FragmentWorth(Me) == worth - PathForge.CopyFragments, "copied onto an item with 3, or charged for it");
                    // too poor: every fragment and prism out of the pack
                    var all = Me.Inventory.Where(o => o.Type == "fragment" || o.Type == "prism").ToList();
                    foreach (var f in all) Me.Inventory.Remove(f);
                    Expect(!PathForge.Copy(Me, a, 0, full) && !PathForge.Copy(Me, c, 0, a) && a.Imbuements.Count == 1, "copied with no fragments");
                    Me.Inventory.AddRange(all);
                    var gone = c.Imbuements[0];
                    Expect(PathForge.Delete(Me, c, 0) && c.Imbuements.Count == 2 && !c.Imbuements.Contains(gone) && !Me.AllImbuements.Contains(gone), "delete didn't remove it");
                    Me.PathOfForgeLevel = 6;
                    Expect(!PathForge.Delete(Me, c, 0) && c.Imbuements.Count == 2, "deleted below LVL 8");
                }
                finally
                {
                    foreach (var o in made) Me.Inventory.Remove(o);
                    foreach (var o in purse) if (!Me.Inventory.Contains(o)) Me.Inventory.Add(o);
                    Me.PathOfForgeLevel = lv; Me.Energy = e0;
                    PathForge.Refresh(Me);
                }
            });

            Test("paths: Artisan's Blessing - crafted weapons start at level 1 and level up only on higher-level kills (no cap)", () =>
            {
                // any real
                var npc = Game1.LoadedArchitects.Where(x => x != null && x != Me && x.IsAlive && !x.IsIllusion).OrderBy(x => x.ID).FirstOrDefault();
                Need(npc != null, "no other real character loaded");
                int lv = Me.PathOfForgeLevel, nlv = npc.Level;
                try
                {
                    var plain = new Object(null, "longsword", new EntityList<Material>() { W.Metals[0] }, Me);
                    Me.PathOfForgeLevel = 2;
                    PathForge.OnCrafted(Me, plain);
                    Expect(plain.ItemLevel == 0, "blessed below LVL 4");
                    var w = new Object(null, "longsword", new EntityList<Material>() { W.Metals[0] }, Me);
                    var bar = new Object(null, "bar", new EntityList<Material>() { W.Metals[0] }, Me);
                    Me.PathOfForgeLevel = 4;
                    PathForge.OnCrafted(Me, w); PathForge.OnCrafted(Me, bar);
                    Expect(w.ItemLevel == 1 && w.BlessedById == Me.ID && bar.ItemLevel == 0, $"blessing: weapon {w.ItemLevel}, bar {bar.ItemLevel}");
                    Expect(PathForge.BlessLine(w) is string bl && bl.Contains("level 1") && bl.Contains(Me.Name), "examine line: " + PathForge.BlessLine(w));
                    npc.Level = 1;
                    PathForge.NoteHit(npc, Me, w); PathForge.OnKilled(npc);
                    Expect(w.ItemLevel == 1, "levelled on a kill of the same level");
                    npc.Level = 5;
                    PathForge.NoteHit(npc, Me, w); npc.ForgeLastHitCycle = W.Cycle - PathForge.HitMemoryCycles - 1; PathForge.OnKilled(npc);
                    Expect(w.ItemLevel == 1, "levelled on a blow struck long before the death");
                    PathForge.NoteHit(npc, Me, w); PathForge.OnKilled(npc);
                    Expect(w.ItemLevel == 2, "didn't level on a higher-level kill");
                    PathForge.OnKilled(npc);
                    Expect(w.ItemLevel == 2, "one blow levelled it twice");
                    PathForge.NoteHit(npc, Me, StrikeWith(Me)); PathForge.OnKilled(npc);
                    Expect(w.ItemLevel == 2, "levelled when another weapon struck the last blow");
                    npc.Level = 500; w.ItemLevel = 40;
                    PathForge.NoteHit(npc, Me, w); PathForge.OnKilled(npc);
                    Expect(w.ItemLevel == 41, "capped");
                    w.ItemLevel = 2;
                    Expect(System.Math.Abs(PathForge.DamageMultiplier(w) - 1.03) < 1e-9, $"level 2 damage x{PathForge.DamageMultiplier(w)}");
                }
                finally { Me.PathOfForgeLevel = lv; npc.Level = nlv; npc.ForgeLastWeaponId = 0; }
            });

            Test("paths: temper gives +5% for 600 cycles; at a forge it mends - never a phylactery", () =>
            {
                int lv = Me.PathOfForgeLevel; decimal e0 = Me.Energy; var held0 = Me.MainHeldObject; var off0 = Me.OffHeldObject; int cd0 = Me.CooldownCycles;
                var here = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                Object forge = null;
                var w = new Object(null, "longsword", new EntityList<Material>() { W.Metals[0] }, Me);
                try
                {
                    Need(PathForge.ForgeHere(Me) == null, "already standing at a forge");
                    Me.MainHeldObject = w; Me.Energy = 100;
                    Me.PathOfForgeLevel = 0;
                    Expect(Said(Run("temper", w), "don't know how") && !PathForge.Tempered(w), "tempered below LVL 2");
                    Me.PathOfForgeLevel = 2;
                    w.Integrity = 40;
                    Run("temper", w);
                    double c0 = W.Cycle;
                    Expect(PathForge.Tempered(w) && w.TemperUntilCycle > W.Cycle && w.TemperUntilCycle <= W.Cycle + PathForge.TemperCycles, $"not tempered for 600 cycles ({w.TemperUntilCycle - W.Cycle})");
                    Expect(System.Math.Abs(PathForge.DamageMultiplier(w) - 1.05) < 1e-9, $"tempered damage x{PathForge.DamageMultiplier(w)}");
                    Expect(Me.Energy == 100 - PathForge.TemperCost, $"temper cost {100 - Me.Energy}");
                    Expect(w.Integrity == 40, "mended away from a forge");
                    forge = new Object(null, "forge", new EntityList<Material>() { W.Metals[0] }, null);
                    here.Add(forge);
                    Run("temper");   // no subject: the weapon in hand
                    Expect(w.Integrity == 100, $"not mended at the forge ({w.Integrity})");
                    w.Integrity = 40; w.PhylacteryOf = Me.ID;
                    var said = Run("temper", w);
                    Expect(w.Integrity == 40 && Said(said, "can't repair"), $"a phylactery was mended at the forge ({w.Integrity})");
                    Expect(PathForge.Tempered(w), "the phylactery wasn't tempered at all");
                    W.Cycle = w.TemperUntilCycle;
                    Expect(!PathForge.Tempered(w) && PathForge.DamageMultiplier(w) == 1, "temper didn't wear off");
                    W.Cycle = c0;
                    Me.MainHeldObject = null; Me.OffHeldObject = null;
                    var said2 = Run("temper");
                    Expect(Said(said2, "weapon in your hand"), "tempered with nothing in hand");
                }
                finally
                {
                    w.PhylacteryOf = 0;
                    if (forge != null)
                    {
                        here.Remove(forge);
                    }
                    Me.MainHeldObject = held0; Me.OffHeldObject = off0; Me.PathOfForgeLevel = lv; Me.Energy = e0; Me.CooldownCycles = cd0;
                }
            });

            Test("paths: reforge opens the screen from LVL 6 only; the ladder lists the Forge abilities", () =>
            {
                int lv = Me.PathOfForgeLevel;
                Object o = null;
                try
                {
                    o = Imbued("bar", 1);
                    Me.PathOfForgeLevel = 4;
                    Run("reforge");
                    Expect(!ReforgeScreen.IsOpen, "opened below LVL 6");
                    Me.PathOfForgeLevel = 6;
                    Run("reforge");
                    Expect(ReforgeScreen.IsOpen, "the Reforge screen didn't open");
                    Expect(Game1.GetUnlockedPathAbilities(Me).Any(s => s.Contains("reforge")) && Game1.GetUnlockedPathAbilities(Me).Any(s => s.Contains("temper")), "the ability list misses temper / reforge");
                }
                finally { ReforgeScreen.Close(); if (o != null) Me.Inventory.Remove(o); Me.PathOfForgeLevel = lv; PathForge.Refresh(Me); }
            });
        }
    }
}
