// Test aid
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Rig
{
    public static class RigDump
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            // comparison set
            {
                var look = RigPlayer.LookFor(0, 0, true, new List<(string, Color)> { ("shorts", Color.White), (Loc.En("character_sheet_layout.shortsleeve_shirt_male"), Color.White) }, "longsword", Color.White, true);
                look.Hair = null;
                var (g0, _) = RigSeq.Guards("longsword");
                foreach (var m in new[] { "idle", "duck", "legsweep", "parry", "spell", "prone", "backflip", "roll", "block" })
                    foreach (var u in new[] { .3f, .5f })
                    {
                        var seq = RigSeq.For(m, g0); float t = seq.D * u;
                        var img = RigRenderer.Render(look, seq.Sample(t, loop: true), new RenderOpts { Mode = m, Phase = u, Time = t });
                        using var f = File.Create(Path.Combine(dir, $"cmp_{m}_{u:0.0}.rgba"));
                        foreach (var c in img.D) { f.WriteByte(c.R); f.WriteByte(c.G); f.WriteByte(c.B); f.WriteByte(c.A); }
                    }
            }
            // armour check
            foreach (var (tag, layersA) in new[] { ("pants", new List<(string, Color)> { ("pants", new Color(60, 90, 255)), (Loc.En("character_sheet_layout.chestplate_male"), new Color(255, 60, 60)) }),
                                                   ("leggings", new List<(string, Color)> { ("leggings", new Color(60, 255, 90)), (Loc.En("character_sheet_layout.chestplate_male"), new Color(255, 60, 60)) }) })
            {
                var look = RigPlayer.LookFor(1, 0, true, layersA, null, Color.White, true);
                look.Hair = null;
                var (g0, _) = RigSeq.Guards(null);
                foreach (var m in new[] { "idle", "spell", "block", "backflip", "jump", "duck" })
                    foreach (var u in new[] { .3f, .5f })
                    {
                        var seq = RigSeq.For(m, g0); float t = seq.D * u;
                        var img = RigRenderer.Render(look, seq.Sample(t, loop: true), new RenderOpts { Mode = m, Phase = u, Time = t });
                        using var f = File.Create(Path.Combine(dir, $"armor_{tag}_{m}_{u:0.0}.rgba"));
                        foreach (var c in img.D) { f.WriteByte(c.R); f.WriteByte(c.G); f.WriteByte(c.B); f.WriteByte(c.A); }
                    }
            }
            // tied up (Captives): the rest pose and the bound pose side by side
            foreach (var wpn in new string[] { null, "longsword" })
            {
                var look = RigPlayer.LookFor(0, 0, true, new List<(string, Color)> { ("shorts", Color.White), (Loc.En("character_sheet_layout.shortsleeve_shirt_male"), Color.White) }, wpn, Color.White, true);
                look.Hair = null;
                foreach (var (tag, pose) in new[] { ("rest", RigData.Rest), ("bound", RigPlayer.Bound(RigData.Rest)) })
                {
                    var img = RigRenderer.Render(look, pose, new RenderOpts { Mode = "idle" });
                    using var f = File.Create(Path.Combine(dir, $"cmp_{tag}_{wpn ?? "unarmed"}.rgba"));
                    foreach (var c in img.D) { f.WriteByte(c.R); f.WriteByte(c.G); f.WriteByte(c.B); f.WriteByte(c.A); }
                }
            }
            var layers = new List<(string, Color)> { ("undergarment", Color.White), (Loc.En("character_sheet_layout.shortsleeve_shirt_male"), Color.White), ("shorts", Color.White) };
            var phases = new[] { .1f, .25f, .4f, .5f, .6f, .75f, .9f };
            // "caped": unarmed, with a cape
            var caped = new List<(string, Color)> { (Loc.En("character_sheet_layout.cape_back"), new Color(150, 40, 40)) };
            caped.AddRange(layers); caped.Add(("cape", new Color(150, 40, 40)));
            foreach (var weapon in new string[] { null, "longsword", "greataxe", "battleaxe", "whip", "shield", "caped", "dual", "robed", "skirted", "kilted", "vines" })
            {
                var look = weapon == "caped" ? RigPlayer.LookFor(0, 0, true, caped, null, Color.White, true)
                         : weapon == "robed" ? RigPlayer.LookFor(0, 0, true, new List<(string, Color)> { (Loc.En("character_sheet_layout.robe_male"), new Color(120, 80, 200)) }, null, Color.White, true)
                         : weapon == "skirted" ? RigPlayer.LookFor(0, 1, true, new List<(string, Color)> { (Loc.En("character_sheet_layout.shortsleeve_shirt_female"), Color.White), ("skirt", new Color(200, 60, 60)) }, null, Color.White, true)
                         : weapon == "kilted" ? RigPlayer.LookFor(0, 0, true, new List<(string, Color)> { ("kilt", new Color(60, 120, 200)) }, null, Color.White, true)
                         : weapon == "vines" ? RigPlayer.LookFor(0, 1, true, new List<(string, Color)> { (Loc.En("character_sheet_layout.vine_outfit_female"), Color.LimeGreen) }, null, Color.White, true)
                         : weapon == "dual" ? RigPlayer.LookFor(0, 0, true, layers, "shortsword", Color.White, true, "shortsword", Color.White)   // two shortswords
                                             : RigPlayer.LookFor(0, 0, true, layers, weapon, Color.White, weapon != "shield");   // (a shield: in the off hand)
                look.Hair = RigPlayer.HairCell("vibrant_gray", 0);
                var held = weapon is "caped" or "robed" or "skirted" or "kilted" or "vines" ? null : weapon == "dual" ? "shortsword" : weapon;
                var (g0, ready) = RigSeq.Guards(held);
                var anims = new List<(string Name, Seq Seq, string Mode)> { ("strike", RigSeq.Strike(held, g0, ready, false, out _), "strike") };
                foreach (var k in RigData.Anims.Keys.Where(k => k != "turned" && !RigData.ClassTime.ContainsKey(k)))
                    anims.Add((k, RigSeq.For(k, g0), k));
                foreach (var (name, seq, mode) in anims)
                {
                    using var f = File.Create(Path.Combine(dir, $"{weapon ?? "unarmed"}_{name}.raw"));
                    var hdr = new byte[] { (byte)RigRenderer.W, (byte)RigRenderer.H, (byte)phases.Length };
                    f.Write(hdr);
                    foreach (var u in phases)
                    {
                        float t = seq.D * u;
                        var o = new RenderOpts { Mode = mode, Phase = u, Time = t, Magic = new Color(236, 200, 70) };
                        var img = RigRenderer.Render(look, seq.Sample(t), o);
                        foreach (var c in img.D) { f.WriteByte(c.R); f.WriteByte(c.G); f.WriteByte(c.B); f.WriteByte(c.A); }
                    }
                }
            }
        }
    }
}
