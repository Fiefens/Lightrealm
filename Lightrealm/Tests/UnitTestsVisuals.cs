using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void VisualsTests()
        {
            Test("visuals: worn pairs of one material share a dye; a dyed boot dyes its twin", () =>
            {
                var npc = new Architect("", "male", Me.Race, 30, "peasant", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 1, false);
                var cloth = W.Fibers[0];
                var l = new Object(null, "left boot", new EntityList<Material> { cloth }, null) { DyedColor = "red" };
                var r = new Object(null, "right boot", new EntityList<Material> { cloth }, null) { DyedColor = "blue" };
                var lg = new Object(null, "left gauntlet", new EntityList<Material> { W.Metals[0] }, null);
                var rg = new Object(null, "right gauntlet", new EntityList<Material> { cloth }, null) { DyedColor = "green" };
                npc.Clothing.Clear(); npc.Clothing.Add(l); npc.Clothing.Add(r); npc.Clothing.Add(lg); npc.Clothing.Add(rg);
                npc.MatchPairDyes();
                Expect(l.DyedColor == "blue", $"left boot {l.DyedColor}");
                Expect(lg.DyedColor != "green", "a metal gauntlet took its cloth twin's dye");
                Expect(npc.WornPairOf(r) == l && npc.WornPairOf(l) == r && npc.WornPairOf(lg) == rg, "WornPairOf");
            });

            Test("visuals: druids wear the vines alone (old clothes packed), lime green; the party is left alone", () =>
            {
                var npc = new Architect("", "female", Me.Race, 30, "peasant", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 1, false);
                var shirt = new Object(null, "longsleeve shirt", new EntityList<Material> { W.Fibers[0] }, null);
                npc.Clothing.Clear(); npc.Clothing.Add(shirt);
                ExtraPlaces.DressInVines(npc);
                Expect(npc.Clothing.Count == 1 && ExtraPlaces.WearsVines(npc), string.Join(",", npc.Clothing.Select(o => o.Type)));
                Expect(npc.Inventory.Contains(shirt), "the shirt wasn't packed");
                Expect(npc.Clothing[0].DyedColor == "limegreen", npc.Clothing[0].DyedColor);
                var clothes0 = Me.Clothing.ToList();
                ExtraPlaces.DressInVines(Me);
                Expect(!ExtraPlaces.WearsVines(Me) && Me.Clothing.Count == clothes0.Count, "the player was re-dressed");
            });

            Test("visuals: the vine outfit has its own painted male and female cells", () =>
            {
                foreach (var key in new[] { Loc.En("character_sheet_layout.vine_outfit_male"), Loc.En("character_sheet_layout.vine_outfit_female") })
                {
                    Expect(CharacterSheetLayout.Cells.TryGetValue(key, out var cr), "no cell " + key);
                    Expect(!Rig.RigParts.CellAt(cr.Col, cr.Row).Empty, key + " cell is blank");
                }
            });

            Test("visuals: skirts and kilts are carried whole by the hips (no split hem)", () =>
            {
                foreach (var key in new[] { "skirt", "kilt" })
                {
                    var cr = CharacterSheetLayout.Cells[key];
                    var it = Rig.RigParts.Item(key, Rig.RigParts.CellAt(cr.Col, cr.Row), _ => null);
                    Expect(it.FLeg == null && it.BLeg == null, key + " still split over the legs");
                    Expect(it.Torso != null && !it.Torso.Empty, key + " lost its cloth");
                    // the hem is drawn below the hip
                    Expect(it.Torso.Bounds.Y1 >= 38, $"{key} ends at {it.Torso.Bounds.Y1}");
                }
            });

            Test("visuals: two one-handed blades render in every animation", () =>
            {
                var look = Rig.RigPlayer.LookFor(0, 0, true, new List<(string, Color)>(), "shortsword", Color.White, true, "shortsword", Color.White);
                var (g0, ready) = Rig.RigSeq.Guards("shortsword");
                foreach (var k in Rig.RigData.Anims.Keys.Where(k => k != "turned" && !Rig.RigData.ClassTime.ContainsKey(k)))
                {
                    var seq = Rig.RigSeq.For(k, g0);
                    var img = Rig.RigRenderer.Render(look, seq.Sample(seq.D * .5f), new Rig.RenderOpts { Mode = k, Phase = .5f, Time = seq.D * .5f });
                    Expect(!img.Empty, k + " drew nothing");
                }
            });
        }
    }
}
