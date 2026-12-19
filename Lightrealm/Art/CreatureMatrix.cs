using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class CreatureMatrix
    {
        static List<string> Pair(string kind) => new() { $"left {kind}", $"right {kind}" };
        static List<string> Four(string kind) => new() { Loc.En("creature_matrix.front_left", ("kind", kind)), Loc.En("creature_matrix.front_right", ("kind", kind)), Loc.En("creature_matrix.back_left", ("kind", kind)), Loc.En("creature_matrix.back_right", ("kind", kind)) };
        static List<string> Six(string kind) => new() { Loc.En("creature_matrix.front_left", ("kind", kind)), Loc.En("creature_matrix.front_center", ("kind", kind)), Loc.En("creature_matrix.front_right", ("kind", kind)), Loc.En("creature_matrix.back_left", ("kind", kind)), Loc.En("creature_matrix.back_center", ("kind", kind)), Loc.En("creature_matrix.back_right", ("kind", kind)) };
        static List<string> Num(string kind, int n) => Enumerable.Range(1, n).Select(i => $"{kind} {i}").ToList();
        static List<string> P(params object[] bits) => bits.SelectMany(b => b is string s ? new List<string> { s } : (List<string>)b).ToList();

        static readonly (string Label, string Size, List<string> Parts)[] Beasts =
        {
            ("biped", "average", P("head", "body", Pair("leg"), Pair("eye"))),
            (Loc.En("creature_matrix.quadruped_tail"), "average", P("head", "body", Four("leg"), Pair("eye"), "tail")),
            ("hexapod", "average", P("head", "body", Six("leg"), Num("eye", 4))),
            ("octopod", "average", P("head", "body", Num("leg", 8), Num("eye", 3))),
            (Loc.En("creature_matrix.decapod_horned"), "average", P("head", "body", Num("leg", 10), "horn 1", Num("eye", 5))),
            (Loc.En("creature_matrix.winged_quadruped"), "average", P("head", "body", Four("leg"), Pair("wing"), Pair("eye"), "tail")),
            ("bird", "small", P("head", "body", Pair("leg"), Pair("wing"), "eye 1", "tail")),
            (Loc.En("creature_matrix.horns_tusks_teeth"), "large", P("head", "body", Four("leg"), Pair("horn"), Pair("tusk"), Pair("eye"), Num("tooth", 20))),
            (Loc.En("creature_matrix.antennae_six_eyes"), "small", P("head", "body", Six("leg"), Pair("antenna"), Num("eye", 6))),
            (Loc.En("creature_matrix.humps_spikes"), "large", P("head", "body", Four("leg"), Num("hump", 2), Num("spike", 5), Num("tail", 2), Pair("eye"))),
            (Loc.En("creature_matrix.finned_swimmer"), "average", P("head", "body", Num("fin", 3), Pair("fin"), "tail", Pair("eye"))),
            (Loc.En("creature_matrix.tentacled_floater"), "average", P("head", "body", Num("tentacle", 4), Pair("eye"))),
            (Loc.En("creature_matrix.tentacled_walker"), "average", P("head", "body", Four("leg"), Four("tentacle"), Pair("eye"))),
            ("sludge", "large", Num("sludge", 6)),
            (Loc.En("creature_matrix.bell_jellyfish"), "large", P("bell", "mantle", Enumerable.Range(1, 8).Select(i => $"tentacle{i}").ToList())),
        };

        static readonly (string Label, string Size, List<string> Parts)[] Constructs =
        {
            (Loc.En("creature_matrix.floating_core"), "average", P("head", "body")),
            ("biped", "average", P("head", "body", Pair("leg"))),
            ("tripod", "average", P("head", "body", Loc.En("creature_matrix.front_leg"), Loc.En("creature_matrix.left_back_leg"), Loc.En("creature_matrix.right_back_leg"))),
            (Loc.En("creature_matrix.quad_tail"), "average", P("head", "body", Four("leg"), "tail")),
            ("hexapod", "average", P("head", "body", Num("leg", 6))),
            (Loc.En("creature_matrix.armed_biped"), "average", P("head", "body", Pair("leg"), Pair("arm"))),
            (Loc.En("creature_matrix.many_arms"), "large", P("head", "body", Four("leg"), Num("arm", 6))),
            (Loc.En("creature_matrix.winged_walker"), "average", P("head", "body", Pair("leg"), Num("wing", 4))),
            (Loc.En("creature_matrix.seraph_wings_no_legs"), "large", P("head", "body", Num("wing", 8), Pair("arm"))),
            (Loc.En("creature_matrix.finned_tail"), "average", P("head", "body", Four("fin"), "tail")),
            ("tentacled", "average", P("head", "body", Num("tentacle", 6))),
            ("everything", "large", P("head", "body", Four("leg"), Pair("arm"), Num("wing", 4), Pair("fin"), Pair("tentacle"), "tail")),
            (Loc.En("creature_matrix.core_spheres"), "small", P("core", Num("sphere", 6))),
            (Loc.En("creature_matrix.core_shards"), "average", P("core", Num("shard", 9))),
            (Loc.En("creature_matrix.core_many_shards"), "huge", P("core", Num("shard", 30))),
        };

        static readonly string[] Sizes = { "miniscule", "smaller", "small", "medium", "average", "large", "huge", "colossal" };

        public static void Draw(Game1 game, string basePath)
        {
            Sheet(game, Path.ChangeExtension(basePath, null) + "_beasts.png", Loc.T("creature_matrix.beasts_creatureart_living_side_views"), Beasts, false,
                  (Loc.En("creature_matrix.quadruped_tail"), Beasts[1].Parts));
            Sheet(game, Path.ChangeExtension(basePath, null) + "_constructs.png", Loc.T("creature_matrix.constructs_constructart_symmetric_cores_branching_parts"), Constructs, true,
                  (Loc.En("creature_matrix.armed_biped"), Constructs[5].Parts));
        }

        static void Sheet(Game1 game, string path, string title, (string Label, string Size, List<string> Parts)[] rows, bool construct, (string Label, List<string> Parts) sizeRow)
        {
            var gd = game.GraphicsDevice;
            var colors = Game1.Colors;
            const int k = 3, labelW = 300, cellW = 170, cellH = 170, headH = 90;
            int W = labelW + colors.Count * cellW, H = headH + (rows.Length + 1) * cellH;
            using var rt = new RenderTarget2D(gd, W, H);
            using var sb = new SpriteBatch(gd);
            var px = new Texture2D(gd, 1, 1); px.SetData(new[] { Color.White });
            gd.SetRenderTarget(rt);
            gd.Clear(new Color(24, 24, 32));
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            var font = Game1.BabyShibafont;
            sb.DrawString(Game1.Shibafont, Loc.Show(title), new Vector2(16, 14), Color.White);
            for (int c = 0; c < colors.Count; c++)
                sb.DrawString(font, Loc.Show(colors[c]), new Vector2(labelW + c * cellW + 8, headH - 28), new Color(200, 200, 210));

            void Cell(int row, int col, string name, string size, List<string> parts, Color tint, int kk = k, float fixedScale = 0)
            {
                int x0 = labelW + col * cellW, y0 = headH + row * cellH;
                sb.Draw(px, new Rectangle(x0 + 2, y0 + 2, cellW - 4, cellH - 4), new Color(32, 32, 42));
                var b = CreatureArt.GetForMatrix(gd, name, size, construct, parts, kk);
                if (b == null)
                {
                    return;
                }
                float scale = fixedScale > 0 ? fixedScale : Math.Min(1f, Math.Min((cellW - 12f) / b.Width, (cellH - 12f) / b.Height));
                int w = (int)(b.Width * scale), h = (int)(b.Height * scale);
                sb.Draw(b, new Rectangle(x0 + (cellW - w) / 2, y0 + cellH - 6 - h, w, h), tint);
            }

            for (int r = 0; r < rows.Length; r++)
            {
                var (label, size, parts) = rows[r];
                int y0 = headH + r * cellH;
                sb.DrawString(font, Loc.Show(label), new Vector2(12, y0 + 40), Color.White);
                sb.DrawString(font, Loc.T("creature_matrix.parts", ("size", size), ("parts_count", parts.Count)), new Vector2(12, y0 + 66), new Color(150, 150, 165));
                for (int c = 0; c < colors.Count; c++)
                    Cell(r, c, (construct ? (Loc.En("creature_matrix.matrix_guardian") + " ") : (Loc.En("creature_matrix.matrix_beast") + " ")) + r, size, parts, Game1.ColorConverter.TryGetValue(colors[c], out var tc) ? tc : Color.White);
            }
            // sizes: the same plan at each size, in one colour
            int sr = rows.Length;
            sb.DrawString(font, Loc.T("creature_matrix.sizes", ("label", sizeRow.Label)), new Vector2(12, headH + sr * cellH + 40), Color.White);
            sb.DrawString(font, Loc.T("creature_matrix.miniscule_colossal"), new Vector2(12, headH + sr * cellH + 66), new Color(150, 150, 165));
            // one scale for the whole row (whatever fits the colossal), so the sizes compare truly
            string sizeName = (construct ? (Loc.En("creature_matrix.matrix_guardian") + " ") : (Loc.En("creature_matrix.matrix_beast") + " ")) + "size";
            var big = CreatureArt.GetForMatrix(gd, sizeName, Sizes[^1], construct, sizeRow.Parts, k);
            float rowScale = big == null ? 1f : Math.Min(1f, Math.Min((cellW - 12f) / big.Width, (cellH - 24f) / big.Height));
            for (int i = 0; i < Sizes.Length; i++)
            {
                Cell(sr, i, (construct ? (Loc.En("creature_matrix.matrix_guardian") + " ") : (Loc.En("creature_matrix.matrix_beast") + " ")) + "size", Sizes[i], sizeRow.Parts, construct ? Game1.ColorConverter["lightblue"] : Game1.ColorConverter["orange"], k, rowScale);   // one texel per art pixel, unscaled: true relative sizes
                sb.DrawString(font, Loc.Show(Sizes[i]), new Vector2(labelW + i * cellW + 8, headH + sr * cellH + 6), new Color(150, 150, 165));
            }
            sb.End();
            gd.SetRenderTarget(null);
            using (var fs = File.Create(path)) rt.SaveAsPng(fs, W, H);
            px.Dispose();
        }
    }
}
