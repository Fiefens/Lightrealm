using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// In-structure backgrounds: the same hollow-diamond language as the outdoor biomes, but each structure type
    /// builds its own abstract interior (scaffolding, shelves, columns, lava, fortress walls, interlocking beams...).
    /// Visible areas are the centre column between the top panels and the floor, and the band along the bottom,
    /// so scenes concentrate their detail there.
    /// </summary>
    public static partial class Backdrop
    {
        static string _interiorType = "";
        static string _interiorRace = "";
        static Color _interiorColor;

        static readonly string[] CalamityTiers = { "tower", "keep", "monument", "fortress", "stronghold" };
        static readonly HashSet<string> GenericDungeon = new HashSet<string> { "observatory", "conservatory", "prison", "tomb", "gallery", "armory" };

        /// <param name="type">Structure.Type</param>
        /// <param name="materialColor">colour of the structure's main material</param>
        /// <param name="race">primary race name of the structure's location (for photonexus, isofractal, shade buildings)</param>
        public static void DrawInterior(SpriteBatch sb, string type, Color materialColor, string race, bool combat, float dt)
        {
            type ??= "";
            race ??= "";
            Switch("int:" + type + ":" + race + ":" + materialColor.PackedValue, true, type, race, materialColor);
            Present(sb, dt, combat);
        }

        /// <summary>Draws one interior scene (sky wash, per-frame pieces and anchors). Particles are handled by Present.</summary>
        static void DrawInteriorBody(SpriteBatch sb, string type, Color materialColor)
        {
            // Black with a faint wash of the building's own colour.
            Color tint = Dim(materialColor, 0.12f);
            const int bands = 24;
            float bandH = H / (float)bands;
            for (int i = 0; i < bands; i++)
            {
                float y = i * bandH + bandH / 2f;
                float t = 1f - Math.Abs(y - 760f) / 900f;
                Color c = Color.Lerp(Color.Black, tint, MathHelper.Clamp(t, 0f, 1f));
                c.A = 255;
                F(sb, new Rectangle(0, (int)(i * bandH), W, (int)Math.Ceiling(bandH) + 1), c);
            }

            _sceneOffset = type == "ship" ? new Vector2((float)Math.Sin(_time * 0.45f) * 6f, (float)Math.Sin(_time * 0.6f) * 12f) : Vector2.Zero;

            if (type == "sanctum") DrawSanctumBeams(sb);
            if (type == "spire") DrawSpireRing(sb, behind: true);
            if (type == "forge") DrawLava(sb);
            if (type == "commune") DrawCommuneHelix(sb);

            DrawAnchors(sb);

            if (type == "spire") { DrawSpireRing(sb, behind: false); DrawSpireStripe(sb); }
            _sceneOffset = Vector2.Zero;
        }

        // ------------------------------------------------------------------ helpers
        static void Chain(Vector2 a, Vector2 b, float spacing, float size, Color c, float alpha, float orbit = 2f, Motion m = Motion.Orbit, float aspect = 0f)
        {
            float len = Vector2.Distance(a, b);
            int n = Math.Max(1, (int)(len / spacing));
            for (int i = 0; i <= n; i++)
                Add(Vector2.Lerp(a, b, i / (float)n), size, c, alpha, orbit, m, 0f, true, aspect);
        }

        static Color Lerp3(Color a, Color b, float t) => Color.Lerp(a, b, MathHelper.Clamp(t, 0f, 1f));

        static string RaceStyle(string type, string race)
        {
            if (type == "heart" || type == "scum") return "shade";
            if (type == "core" || type == "scaffold") return race == "photonexus" ? "photonexus" : "isofractal";
            if (race == "shade" || race == "photonexus" || race == "isofractal")
                return race;
            return null;
        }

        // ------------------------------------------------------------------ scene construction
        static void BuildInterior(string type, Color mat, string race)
        {
            string raceStyle = RaceStyle(type, race);
            if (raceStyle != null && (type == "heart" || type == "scum" || type == "core" || type == "scaffold"))
            {
                BuildRaceField(raceStyle);
                return;
            }

            int tier = Array.IndexOf(CalamityTiers, type);
            if (tier >= 0) { BuildDarkFortress(tier + 1, calamity: true); return; }

            switch (type)
            {
                case "house": BuildScaffold(big: false); break;
                case "big house": BuildScaffold(big: true); break;
                case "shrine": BuildShrine(); break;
                case "library": BuildLibrary(); break;
                case "tavern": BuildTavern(); break;
                case "forge": BuildForge(); break;
                case "watchtower": BuildWatchtower(); break;
                case "market": BuildMarket(); break;
                case "spire": BuildSpire(); break;
                case "outpost": BuildDarkFortress(0, calamity: false); break;
                case "bastion": BuildDarkFortress(1, calamity: false); break;
                case "fort": BuildDarkFortress(1, calamity: false); break;
                case "sanctum": break; // drawn procedurally (DrawSanctumBeams)
                case "monastery": BuildMonastery(); break;
                case "commune": BuildCommune(); break;
                case "hoard": BuildHoard(); break;
                case "dock": BuildDock(ship: false); break;
                case "ship": BuildDock(ship: true); break;
                case "prism": BuildShrine(); break;
                default: BuildGeneric(mat); break;
            }
        }

        // House / big house: wooden scaffolding of beams, posts and braces.
        static void BuildScaffold(bool big)
        {
            Color wood = new Color(132, 88, 52), dark = new Color(92, 60, 36);
            float[] posts = big ? new[] { 690f, 900f, 1110f, 1450f, 1660f, 1870f } : new[] { 720f, 1010f, 1550f, 1840f };
            float[] beams = big ? new[] { 500f, 640f, 790f, 1250f, 1380f } : new[] { 520f, 720f, 1290f };
            foreach (float x in posts) Chain(new Vector2(x, 470), new Vector2(x, 1420), 26f, 20f, dark, 0.75f);
            foreach (float y in beams) Chain(new Vector2(-40, y), new Vector2(W + 40, y), 24f, 18f, wood, 0.8f);
            // Cross braces between some posts
            for (int i = 0; i + 1 < posts.Length; i += big ? 1 : 2)
            {
                float y0 = beams[0], y1 = beams[Math.Min(1, beams.Length - 1)];
                if (Hash(i, 600) < 0.6f)
                {
                    Chain(new Vector2(posts[i], y0), new Vector2(posts[i + 1], y1), 22f, 13f, wood, 0.45f);
                    Chain(new Vector2(posts[i + 1], y0), new Vector2(posts[i], y1), 22f, 13f, wood, 0.45f);
                }
            }
        }

        // Shrine: a few columns of white diamonds that slowly shift.
        static void BuildShrine()
        {
            float[] cols = { 760f, 980f, 1280f, 1580f, 1800f };
            for (int c = 0; c < cols.Length; c++)
            {
                float speed = 6f + Hash(c, 610) * 6f;
                for (float y = 470; y < 1440; y += 36)
                    Add(new Vector2(cols[c], y), 24, Color.White, 0.6f, 3f, Motion.DriftY, speed);
                Add(new Vector2(cols[c], 492), 48, Color.White, 0.8f, 2f);
            }
        }

        // Library: shelf frames packed with books (tall diamonds) and the odd scroll (wide diamond).
        static void BuildLibrary()
        {
            Color frame = new Color(120, 82, 50);
            Color[] spines = { new Color(170, 70, 60), new Color(70, 100, 170), new Color(80, 140, 90), new Color(190, 150, 70), new Color(130, 90, 150) };
            Color parchment = new Color(230, 214, 170);
            var units = new[] { new Rectangle(690, 480, 360, 400), new Rectangle(1100, 480, 360, 400), new Rectangle(1510, 480, 360, 400),
                                new Rectangle(40, 1190, 600, 230), new Rectangle(1920, 1190, 600, 230) };
            int id = 0;
            foreach (var u in units)
            {
                Chain(new Vector2(u.Left, u.Top), new Vector2(u.Right, u.Top), 18f, 14f, frame, 0.8f, 1f);
                Chain(new Vector2(u.Left, u.Bottom), new Vector2(u.Right, u.Bottom), 18f, 14f, frame, 0.8f, 1f);
                Chain(new Vector2(u.Left, u.Top), new Vector2(u.Left, u.Bottom), 18f, 14f, frame, 0.8f, 1f);
                Chain(new Vector2(u.Right, u.Top), new Vector2(u.Right, u.Bottom), 18f, 14f, frame, 0.8f, 1f);
                int shelves = u.Height > 300 ? 4 : 2;
                float shelfH = u.Height / (float)shelves;
                for (int s = 1; s < shelves; s++)
                    Chain(new Vector2(u.Left, u.Top + s * shelfH), new Vector2(u.Right, u.Top + s * shelfH), 18f, 12f, frame, 0.6f, 1f);
                for (int s = 0; s < shelves; s++)
                {
                    float floorY = u.Top + (s + 1) * shelfH - 10;
                    float x = u.Left + 22;
                    while (x < u.Right - 22)
                    {
                        id++;
                        if (Hash(id, 620) < 0.1f)
                        {
                            // scroll lying on the shelf
                            Add(new Vector2(x + 20, floorY - 8), 44, parchment, 0.7f, 1.5f, Motion.Orbit, 0, true, 0.32f);
                            x += 50;
                        }
                        else
                        {
                            float w = 10 + Hash(id, 621) * 6;
                            float h = Math.Min(shelfH - 26, 30 + Hash(id, 622) * 22);
                            Add(new Vector2(x + w / 2, floorY - h / 2), w, spines[(int)(Hash(id, 623) * spines.Length)], 0.7f, 1f, Motion.Orbit, 0, true, h / w);
                            x += w + 4;
                        }
                    }
                }
            }
        }

        // Tavern: hanging lanterns, a bar counter, bottles on a shelf.
        static void BuildTavern()
        {
            Color amber = new Color(240, 170, 80), wood = new Color(130, 86, 50);
            for (int i = 0; i < 5; i++)
            {
                float x = 760 + i * 260;
                Chain(new Vector2(x, 460), new Vector2(x, 520), 18f, 8f, wood, 0.5f, 1f);
                Add(new Vector2(x, 548), 34, amber, 0.95f, 5f, Motion.Flicker);
                Add(new Vector2(x, 548), 64, amber, 0.25f, 5f, Motion.Flicker);
            }
            Chain(new Vector2(700, 690), new Vector2(1860, 690), 20f, 14f, wood, 0.7f, 1f); // bottle shelf
            Color[] glass = { new Color(110, 170, 90), new Color(170, 120, 60), new Color(150, 150, 190) };
            for (int i = 0; i < 40; i++)
            {
                float x = 720 + i * 28 + Hash(i, 630) * 8;
                Add(new Vector2(x, 660), 12, glass[i % 3], 0.75f, 1f, Motion.Orbit, 0, true, 2.2f);
            }
            Chain(new Vector2(-40, 1240), new Vector2(W + 40, 1240), 22f, 18f, wood, 0.8f, 1.5f);  // bar counter
            Chain(new Vector2(-40, 1290), new Vector2(W + 40, 1290), 22f, 14f, wood, 0.5f, 1.5f);
        }

        // Forge: dark rafters and chains; the lava stream and sparks are drawn per frame.
        static void BuildForge()
        {
            Color iron = new Color(80, 80, 90);
            foreach (float y in new[] { 500f, 640f })
                Chain(new Vector2(-40, y), new Vector2(W + 40, y), 26f, 18f, iron, 0.6f);
            for (int i = 0; i < 6; i++)
            {
                float x = 760 + i * 220;
                Chain(new Vector2(x, 640), new Vector2(x, 780 + Hash(i, 640) * 60), 14f, 9f, iron, 0.6f, 3f);
            }
            // Anvils as squat wide diamonds above the stream
            for (int i = 0; i < 3; i++)
                Add(new Vector2(500 + i * 800, 1150), 90, new Color(110, 110, 120), 0.8f, 1f, Motion.Orbit, 0, true, 0.45f);
        }

        // Watchtower: a tall stone shaft with floors and a ladder.
        static void BuildWatchtower()
        {
            Color stone = new Color(130, 128, 120), wood = new Color(130, 90, 54);
            Chain(new Vector2(1100, 460), new Vector2(1100, 1420), 26f, 22f, stone, 0.75f);
            Chain(new Vector2(1460, 460), new Vector2(1460, 1420), 26f, 22f, stone, 0.75f);
            for (float y = 520; y < 1420; y += 140) Chain(new Vector2(1100, y), new Vector2(1460, y), 24f, 16f, stone, 0.55f);
            Chain(new Vector2(1250, 470), new Vector2(1250, 1420), 30f, 12f, wood, 0.6f);
            Chain(new Vector2(1310, 470), new Vector2(1310, 1420), 30f, 12f, wood, 0.6f);
            for (float y = 480; y < 1420; y += 30) Add(new Vector2(1280, y), 10, wood, 0.5f, 1f);
        }

        // Market: striped awnings, poles, hanging goods, crates.
        static void BuildMarket()
        {
            var stripes = new[] { (new Color(200, 70, 60), new Color(230, 220, 200)), (new Color(70, 110, 190), new Color(230, 200, 90)),
                                  (new Color(80, 150, 90), new Color(230, 220, 200)), (new Color(170, 90, 160), new Color(240, 210, 120)) };
            for (int s = 0; s < 4; s++)
            {
                float x0 = 690 + s * 300, x1 = x0 + 260;
                for (int k = 0; k <= 13; k++)
                {
                    float x = MathHelper.Lerp(x0, x1, k / 13f);
                    float y = 520 + (k % 2 == 0 ? 0 : 18);
                    Add(new Vector2(x, y), 22, k % 2 == 0 ? stripes[s].Item1 : stripes[s].Item2, 0.85f, 2f);
                }
                Chain(new Vector2(x0, 540), new Vector2(x0, 880), 24f, 12f, new Color(120, 86, 52), 0.6f, 1f);
                Chain(new Vector2(x1, 540), new Vector2(x1, 880), 24f, 12f, new Color(120, 86, 52), 0.6f, 1f);
                for (int g = 0; g < 4; g++)
                {
                    int id = s * 10 + g;
                    var p = new Vector2(x0 + 40 + g * 60, 600 + Hash(id, 650) * 40);
                    Add(p, 18 + Hash(id, 651) * 10, Vary(new Color(210, 170, 110), 0.3f, Hash(id, 652)), 0.8f, 6f, Motion.Flicker);
                }
            }
            // Crates in the bottom band
            for (int c = 0; c < 10; c++)
            {
                float cx = 120 + c * 250 + Hash(c, 653) * 60;
                for (int k = 0; k < 4; k++)
                    Add(new Vector2(cx + (k % 2) * 34, 1300 - (k / 2) * 34), 30, new Color(140, 100, 60), 0.65f, 1.5f);
            }
        }

        // Spire: a tall glassy pyramid reaching up out of view; its ring and stripe are drawn per frame.
        static void BuildSpire()
        {
            Color glass = new Color(190, 225, 255);
            var apex = new Vector2(1280, 300);
            var left = new Vector2(860, 1420);
            var right = new Vector2(1700, 1420);
            Chain(apex, left, 24f, 18f, glass, 0.75f, 1.5f);
            Chain(apex, right, 24f, 18f, glass, 0.75f, 1.5f);
            // Facets: faint lines from the apex to the base.
            for (int f = 1; f < 4; f++)
                Chain(apex, Vector2.Lerp(left, right, f / 4f), 34f, 10f, glass, 0.25f, 1f);
        }

        // Outposts, bastions, forts, and (with calamity = true) the dark calamity strongholds.
        static void BuildDarkFortress(int tier, bool calamity)
        {
            Color stone = calamity ? new Color(58, 52, 56) : new Color(78, 78, 88);
            float wallY = calamity ? 600 - tier * 20 : 640;
            // Crenellated wall
            for (float x = -20; x < W + 40; x += 26)
            {
                int seg = (int)(x / 78);
                float y = (seg % 2 == 0) ? wallY - 28 : wallY;
                Add(new Vector2(x, y), 22, stone, 0.8f, 1.5f);
                Add(new Vector2(x, wallY + 40), 22, stone, 0.55f, 1.5f);
            }
            // Towers
            int towers = 2 + Math.Max(0, tier);
            for (int t = 0; t < towers; t++)
            {
                float x = towers == 1 ? 1280 : MathHelper.Lerp(720, 1840, t / (float)(towers - 1));
                float top = wallY - 140 - (calamity ? tier * 20 : 0);
                Chain(new Vector2(x - 40, top), new Vector2(x - 40, 1420), 26f, 22f, stone, 0.75f);
                Chain(new Vector2(x + 40, top), new Vector2(x + 40, 1420), 26f, 22f, stone, 0.75f);
                Add(new Vector2(x - 40, top - 26), 22, stone, 0.8f, 1.5f);
                Add(new Vector2(x + 40, top - 26), 22, stone, 0.8f, 1.5f);
                // Arrow slit glowing with torchlight (or red for calamity structures)
                Color glow = calamity ? new Color(255, 0, 0) : new Color(240, 150, 70);
                Add(new Vector2(x, top + 70), 16, glow, calamity ? 0.9f : 0.8f, 1f, Motion.Flicker, 0, true, 2.2f);
            }
            if (!calamity)
                for (int i = 0; i < 4; i++)
                    Add(new Vector2(800 + i * 320, 760), 26, new Color(240, 150, 70), 0.9f, 3f, Motion.Flicker);
            if (calamity && tier >= 3)
                Add(new Vector2(1280, 560), 120 + tier * 20, new Color(255, 0, 0), 0.25f, 0f, Motion.Flicker);
        }

        // Monastery: a quiet arcade and rows of candles.
        static void BuildMonastery()
        {
            Color stone = new Color(170, 160, 140), candle = new Color(250, 200, 120);
            for (int a = 0; a < 4; a++)
            {
                float cx = 820 + a * 300;
                for (int k = 0; k <= 16; k++)
                {
                    float ang = MathHelper.Pi + k / 16f * MathHelper.Pi;
                    Add(new Vector2(cx + (float)Math.Cos(ang) * 120, 640 + (float)Math.Sin(ang) * 120), 16, stone, 0.6f, 1f);
                }
                Chain(new Vector2(cx - 120, 640), new Vector2(cx - 120, 900), 24f, 16f, stone, 0.55f, 1f);
                Chain(new Vector2(cx + 120, 640), new Vector2(cx + 120, 900), 24f, 16f, stone, 0.55f, 1f);
            }
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 26; c++)
                    Add(new Vector2(120 + c * 90 + r * 30, 1250 + r * 50), 12, candle, 0.85f, 1.5f, Motion.Flicker, 0, true, 1.6f);
        }

        // Commune: a steel tower that twists as a double helix with cross links.
        static void BuildCommune()
        {
            Color steel = new Color(160, 180, 200);
            // The twisting helix itself is drawn per frame (DrawCommuneHelix).
            // Loose plates orbiting the tower
            for (int i = 0; i < 30; i++)
                Add(new Vector2(1280 + (Hash(i, 660) - 0.5f) * 700, 500 + Hash(i, 661) * 900), 14 + Hash(i, 662) * 16, Vary(steel, 0.2f, Hash(i, 663)), 0.45f, 22f);
        }

        // Hoard: heaps of scrap.
        static void BuildHoard()
        {
            Color[] scrap = { new Color(140, 90, 60), new Color(120, 120, 130), new Color(170, 140, 80), new Color(90, 90, 90), new Color(200, 170, 70) };
            var heaps = new[] { (new Vector2(1280, 880), 520f, 360f), (new Vector2(300, 1430), 520f, 260f), (new Vector2(2260, 1430), 520f, 260f), (new Vector2(860, 880), 280f, 200f), (new Vector2(1700, 880), 300f, 220f) };
            int id = 0;
            foreach (var (baseC, w, h) in heaps)
            {
                int n = (int)(w * h / 1800);
                for (int i = 0; i < n; i++, id++)
                {
                    float u = Hash(id, 670) * 2 - 1;            // -1..1 across the heap
                    float v = Hash(id, 671);                    // 0..1 up the heap
                    if (v > 1 - Math.Abs(u)) v = 1 - Math.Abs(u); // triangle profile
                    var p = new Vector2(baseC.X + u * w / 2, baseC.Y - v * h);
                    Add(p, 10 + Hash(id, 672) * 22, scrap[(int)(Hash(id, 673) * scrap.Length)], 0.7f, 1f);
                }
            }
        }

        // Dock / ship: planks and posts over rolling water; a ship adds masts and sails and rocks the scene.
        static void BuildDock(bool ship)
        {
            Color wood = new Color(130, 92, 56), water = new Color(50, 110, 190), canvas = new Color(230, 222, 200);
            for (int r = 0; r < 8; r++)
            {
                float t = r / 7f;
                float y = 1180 + r * 34;
                float size = MathHelper.Lerp(14, 34, t);
                for (float x = 0; x < W + 200; x += size * 1.5f)
                    Add(new Vector2(x, y), size, Color.Lerp(water * 0.8f, water, t), 0.7f, 0f, Motion.Wave, t);
            }
            if (ship)
            {
                foreach (float mx in new[] { 900f, 1660f })
                {
                    Chain(new Vector2(mx, 440), new Vector2(mx, 1160), 26f, 16f, wood, 0.8f, 1f);
                    var top = new Vector2(mx, 470); var foot = new Vector2(mx, 880); var tip = new Vector2(mx + (mx < 1280 ? 260 : -260), 840);
                    Chain(top, tip, 24f, 16f, canvas, 0.7f, 2f);
                    Chain(tip, foot, 24f, 16f, canvas, 0.7f, 2f);
                }
                Chain(new Vector2(900, 470), new Vector2(1660, 470), 30f, 8f, wood, 0.45f, 1f); // rigging
                Chain(new Vector2(660, 1140), new Vector2(1900, 1140), 22f, 18f, wood, 0.8f, 1f); // deck rail
            }
            else
            {
                Chain(new Vector2(-40, 1140), new Vector2(W + 40, 1140), 22f, 18f, wood, 0.8f, 1f);
                for (int p = 0; p < 9; p++)
                    Chain(new Vector2(150 + p * 290, 1140), new Vector2(150 + p * 290, 1420), 26f, 16f, wood, 0.7f, 1f);
                // Mooring rope sagging between the posts in view
                for (int p = 0; p < 4; p++)
                {
                    float x0 = 730 + p * 290;
                    for (int k = 0; k <= 10; k++)
                    {
                        float t = k / 10f;
                        Add(new Vector2(x0 + t * 290, 760 + (float)Math.Sin(t * MathHelper.Pi) * 60), 9, new Color(200, 180, 140), 0.55f, 1f);
                    }
                }
            }
        }

        // Generated dungeon-style buildings: generic floating diamonds in the building's colour.
        static void BuildGeneric(Color mat)
        {
            Color c = Color.Lerp(mat, Color.White, 0.25f);
            for (int i = 0; i < 70; i++)
                Add(new Vector2(Hash(i, 680) * W, 460 + Hash(i, 681) * 980), 14 + Hash(i, 682) * 50, Vary(c, 0.25f, Hash(i, 683)), 0.35f + Hash(i, 684) * 0.35f, 10f + Hash(i, 685) * 20f);
        }

        // Photonexus (white, orderly), isofractal (rainbow, looser), shade (very dark grey, chaotic).
        static void BuildRaceField(string style)
        {
            if (style == "photonexus")
            {
                for (float y = 480; y < 1440; y += 80)
                    for (float x = 40; x < W; x += 80)
                        Add(new Vector2(x, y), 18, Color.White, 0.55f, 0f); // pulse handled in InteriorAmbient
            }
            else if (style == "isofractal")
            {
                int i = 0;
                for (float y = 480; y < 1440; y += 90)
                    for (float x = 40; x < W; x += 90, i++)
                        Add(new Vector2(x + (Hash(i, 690) - 0.5f) * 50, y + (Hash(i, 691) - 0.5f) * 50), 14 + Hash(i, 692) * 22, Color.White, 0.6f, 9f);
            }
            else
            {
                for (int i = 0; i < 140; i++)
                    Add(new Vector2(Hash(i, 693) * W, Hash(i, 694) * H), 12 + Hash(i, 695) * 60, new Color(46, 46, 50), 0.9f, 40f + Hash(i, 696) * 60f);
            }
        }

        // ------------------------------------------------------------------ per-frame pieces
        /// <summary>
        /// Sanctum: layers of diagonal beams made of tightly packed diamonds, crossing into V and X shapes.
        /// Back layers are darker, front layers brighter. Every beam is an endless line across the screen:
        /// it drifts sideways and wraps around far off-screen, and its diamonds slide along it, so no beam
        /// ever starts or ends where you can see it.
        /// </summary>
        static void DrawSanctumBeams(SpriteBatch sb)
        {
            const int layers = 4;
            const float period = 3400f;   // wrap distance perpendicular to the beams, wider than the screen diagonal
            var dDown = Vector2.Normalize(new Vector2(1, 1));   // beams running down-right
            var dUp = Vector2.Normalize(new Vector2(1, -1));    // beams running up-right

            for (int L = 0; L < layers; L++)
            {
                float depth = L / (float)(layers - 1);
                Color c = Color.Lerp(new Color(55, 55, 60), new Color(245, 245, 250), depth) * 0.9f;
                float size = MathHelper.Lerp(16f, 24f, depth);
                float spacing = size * 1.05f;
                float slide = (_time * MathHelper.Lerp(6f, 18f, depth)) % spacing;
                float drift = MathHelper.Lerp(5f, 14f, depth) * (L % 2 == 0 ? 1f : -1f);

                for (int k = 0; k < 6; k++)
                {
                    int id = L * 100 + k;
                    bool down = k % 2 == 0;
                    var dir = down ? dDown : dUp;
                    var normal = down ? dUp : dDown;      // perpendicular to dir
                    float o = (Hash(id, 700) * period + _time * drift) % period;
                    if (o < 0) o += period;
                    o -= down ? 1300f : 300f;             // centre the wrap window on the screen for each direction
                    // Points on the line: normal * o + dir * s. Project the screen to find the visible s range.
                    float sMin = float.MaxValue, sMax = float.MinValue;
                    foreach (var corner in new[] { new Vector2(0, 0), new Vector2(W, 0), new Vector2(0, H), new Vector2(W, H) })
                    {
                        float sc = Vector2.Dot(corner, dir);
                        sMin = Math.Min(sMin, sc); sMax = Math.Max(sMax, sc);
                    }
                    float first = (float)Math.Floor((sMin - 60) / spacing) * spacing + slide;
                    for (float sPos = first; sPos < sMax + 60; sPos += spacing)
                    {
                        var p = normal * o + dir * sPos;
                        if (p.X < -40 || p.X > W + 40 || p.Y < -40 || p.Y > H + 40) continue;
                        R(sb, p, size, c);
                    }
                }
            }
        }

        static void DrawSpireRing(SpriteBatch sb, bool behind)
        {
            var center = new Vector2(1280, 500);
            const float rx = 240f, ry = 46f;
            Color purple = new Color(170, 90, 255);
            for (int k = 0; k < 36; k++)
            {
                float ang = k / 36f * MathHelper.TwoPi + _time * 0.5f;
                bool front = Math.Sin(ang) > 0;
                if (front == behind) continue;
                var p = center + new Vector2((float)Math.Cos(ang) * rx, (float)Math.Sin(ang) * ry);
                R(sb, p, front ? 22 : 16, purple * (front ? 0.95f : 0.45f));
            }
        }

        static void DrawSpireStripe(SpriteBatch sb)
        {
            // A band of purple diamonds sweeping across the whole screen, slowly undulating.
            Color purple = new Color(170, 90, 255);
            float head = (_time * 260f) % (W + 1600) - 800;
            for (int k = 0; k < 60; k++)
            {
                float x = head - k * 26;
                if (x < -40 || x > W + 40) continue;
                float y = 640 + (float)Math.Sin(x * 0.004f + _time * 0.3f) * 90;
                float fade = 1f - k / 60f;
                R(sb, new Vector2(x, y), 18, purple * (0.8f * fade));
            }
        }

        /// <summary>Commune: a steel double helix that slowly twists, with cross links between the strands.</summary>
        static void DrawCommuneHelix(SpriteBatch sb)
        {
            Color steel = new Color(160, 180, 200);
            for (float y = 460; y < 1430; y += 22)
            {
                float ph = y * 0.012f + _time * 0.6f;
                float s1 = (float)Math.Sin(ph), c1 = (float)Math.Cos(ph);
                var a = new Vector2(1280 + s1 * 110, y);
                var b = new Vector2(1280 - s1 * 110, y);
                // Depth from the cosine: the strand in front is brighter and larger.
                R(sb, a, 16 + c1 * 4, steel * (0.6f + 0.3f * c1));
                R(sb, b, 16 - c1 * 4, steel * (0.6f - 0.3f * c1));
                if (((int)(y / 22)) % 4 == 0)
                    for (int k = 1; k < 5; k++)
                        R(sb, Vector2.Lerp(a, b, k / 5f), 8, steel * 0.35f);
            }
        }

        static void DrawLava(SpriteBatch sb)
        {
            // A molten river along the bottom: rows flowing right, bright where the surface crests.
            Color deep = new Color(170, 30, 10), hot = new Color(255, 120, 20), white = new Color(255, 230, 120);
            for (int r = 0; r < 6; r++)
            {
                float t = r / 5f;
                float y = 1220 + r * 38;
                float size = MathHelper.Lerp(18, 30, t);
                float spacing = size * 1.25f;
                float offset = (_time * MathHelper.Lerp(20, 45, t)) % spacing;
                for (float x = -spacing + offset; x < W + spacing; x += spacing)
                {
                    float wave = (float)Math.Sin(x * 0.012f - _time * 1.4f + r);
                    Color c = Color.Lerp(deep, hot, 0.5f + 0.5f * wave);
                    if (wave > 0.8f) c = Color.Lerp(hot, white, (wave - 0.8f) * 5f);
                    R(sb, new Vector2(x, y - wave * 6), size, c * 0.9f);
                }
            }
            // Faint heat glow above the stream
            F(sb, new Rectangle(0, 1170, W, 270), new Color(255, 60, 0) * 0.05f);
        }

        // ------------------------------------------------------------------ interior particles
        static void InteriorAmbient(string type, Color mat, string race)
        {
            string raceStyle = RaceStyle(type, race);
            if (raceStyle == "isofractal" && (type == "core" || type == "scaffold"))
            {
                // Recolour the field with a slowly cycling rainbow.
                for (int i = 0; i < _anchors.Count; i++)
                {
                    var a = _anchors[i];
                    float hue = (a.Pos.X * 0.0006f + a.Pos.Y * 0.0004f + _time * 0.05f) % 1f;
                    a.Color = Hue(hue);
                    _anchors[i] = a;
                }
            }

            int tier = Array.IndexOf(CalamityTiers, type);
            if (tier >= 0)
            {
                float rate = 4f * (float)Math.Pow(tier + 1, 1.7);
                Emit("redspark", rate, () => new Particle
                {
                    Pos = new Vector2(_rng.Next(0, W), _rng.Next(900, H + 20)),
                    Vel = new Vector2(_rng.Next(-30, 30), -90 - _rng.Next(0, 160) - tier * 30),
                    Size = 5 + _rng.Next(0, 6), Stretch = 1.6f, Life = 4f, Phase = (float)_rng.NextDouble() * 6f, Sway = 8f,
                    Color = new Color(255, 0, 0), Alpha = 1f, Twinkle = true
                });
                if (type == "stronghold")
                    Emit("redember", 30f, () => new Particle
                    {
                        Pos = new Vector2(-20, _rng.Next(400, H)),
                        Vel = new Vector2(200 + _rng.Next(0, 200), _rng.Next(-60, 20)),
                        Size = 8 + _rng.Next(0, 8), Stretch = 1f, Life = 14f, Phase = (float)_rng.NextDouble() * 6f, Sway = 20f,
                        Color = new Color(255, 0, 0), Alpha = 0.7f
                    });
                return;
            }

            switch (type)
            {
                case "house":
                case "big house":
                case "library":
                    Emit("dust", 6f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(0, W), _rng.Next(460, H)),
                        Vel = new Vector2(_rng.Next(-6, 6), _rng.Next(-6, 4)),
                        Size = 5 + _rng.Next(0, 3), Stretch = 1f, Life = 12f, Phase = (float)_rng.NextDouble() * 6f, Sway = 12f,
                        Color = new Color(220, 205, 180), Alpha = 0.45f, Twinkle = true
                    });
                    break;
                case "shrine":
                case "prism":
                    Emit("light", 3f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(700, 1860), H + 10),
                        Vel = new Vector2(0, -40 - _rng.Next(0, 30)),
                        Size = 8, Stretch = 1f, Life = 30f, Phase = (float)_rng.NextDouble() * 6f, Sway = 6f,
                        Color = Color.White, Alpha = 0.5f, Twinkle = true
                    });
                    break;
                case "tavern":
                    Emit("ember", 5f, () => new Particle
                    {
                        Pos = new Vector2(_rng.NextDouble() < 0.5 ? _rng.Next(0, 640) : _rng.Next(1920, W), H),
                        Vel = new Vector2(_rng.Next(-10, 10), -70 - _rng.Next(0, 50)),
                        Size = 6, Stretch = 1f, Life = 12f, Phase = (float)_rng.NextDouble() * 6f, Sway = 14f,
                        Color = new Color(255, 160, 60), Alpha = 0.8f, Twinkle = true
                    });
                    break;
                case "forge":
                    Emit("spark", 26f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(0, W), 1220 + _rng.Next(0, 40)),
                        Vel = new Vector2(_rng.Next(-60, 60), -120 - _rng.Next(0, 220)),
                        Size = 5 + _rng.Next(0, 4), Stretch = 1.5f, Life = 3f, Phase = (float)_rng.NextDouble() * 6f,
                        Color = _rng.NextDouble() < 0.3 ? new Color(255, 230, 120) : new Color(255, 130, 30), Alpha = 1f, Twinkle = true
                    });
                    break;
                case "watchtower":
                    Emit("wind", 8f, () => new Particle
                    {
                        Pos = new Vector2(-20, _rng.Next(460, H)),
                        Vel = new Vector2(400 + _rng.Next(0, 300), _rng.Next(-10, 10)),
                        Size = 6, Stretch = 0.3f, Life = 8f, Color = new Color(200, 210, 220), Alpha = 0.35f
                    });
                    break;
                case "market":
                    Emit("coin", 4f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(680, 1880), _rng.Next(560, 880)),
                        Vel = new Vector2(0, 8),
                        Size = 8, Stretch = 1f, Life = 3f, Phase = (float)_rng.NextDouble() * 6f,
                        Color = new Color(250, 210, 90), Alpha = 0.9f, Twinkle = true
                    });
                    break;
                case "spire":
                    Emit("glint", 6f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(860, 1700), _rng.Next(460, 1400)),
                        Vel = Vector2.Zero, Size = 7, Stretch = 1f, Life = 2f, Phase = (float)_rng.NextDouble() * 6f,
                        Color = new Color(220, 240, 255), Alpha = 0.9f, Twinkle = true
                    });
                    break;
                case "outpost":
                case "bastion":
                case "fort":
                    Emit("torchember", 3f, () => new Particle
                    {
                        Pos = new Vector2(800 + _rng.Next(0, 4) * 320, 760),
                        Vel = new Vector2(_rng.Next(-8, 8), -40 - _rng.Next(0, 30)),
                        Size = 5, Stretch = 1f, Life = 4f, Phase = (float)_rng.NextDouble() * 6f, Sway = 6f,
                        Color = new Color(250, 160, 70), Alpha = 0.8f, Twinkle = true
                    });
                    break;
                case "monastery":
                    Emit("incense", 3f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(100, W - 100), 1240),
                        Vel = new Vector2(_rng.Next(-4, 4), -22 - _rng.Next(0, 12)),
                        Size = 10 + _rng.Next(0, 10), Stretch = 1f, Life = 26f, Phase = (float)_rng.NextDouble() * 6f, Sway = 30f,
                        Color = new Color(170, 170, 175), Alpha = 0.3f
                    });
                    break;
                case "hoard":
                    Emit("glint", 5f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(0, W), _rng.Next(560, 1420)),
                        Vel = Vector2.Zero, Size = 7, Stretch = 1f, Life = 1.6f, Phase = (float)_rng.NextDouble() * 6f,
                        Color = new Color(255, 230, 140), Alpha = 1f, Twinkle = true
                    });
                    break;
                case "dock":
                case "ship":
                    Emit("spray", 8f, () => new Particle
                    {
                        Pos = new Vector2(_rng.Next(0, W), 1180),
                        Vel = new Vector2(-30 + _rng.Next(0, 20), -50 - _rng.Next(0, 40)),
                        Size = 6, Stretch = 1f, Life = 1.8f, Color = new Color(200, 230, 255), Alpha = 0.7f
                    });
                    break;
                case "commune":
                    break;
                default:
                    if (raceStyle == "shade")
                        Emit("shadow", 6f, () => new Particle
                        {
                            Pos = new Vector2(_rng.Next(0, W), _rng.Next(0, H)),
                            Vel = new Vector2(_rng.Next(-40, 40), _rng.Next(-40, 40)),
                            Size = 10 + _rng.Next(0, 20), Stretch = 1f, Life = 6f, Phase = (float)_rng.NextDouble() * 6f, Sway = 30f,
                            Color = new Color(50, 50, 54), Alpha = 0.9f
                        });
                    else if (raceStyle == "photonexus")
                    {
                        // Photonexus field pulses in a slow, perfectly regular wave.
                        for (int i = 0; i < _anchors.Count; i++)
                        {
                            var a = _anchors[i];
                            a.Alpha = 0.25f + 0.45f * (0.5f + 0.5f * (float)Math.Sin(_time * 1.2f - (a.Pos.X + a.Pos.Y) * 0.006f));
                            _anchors[i] = a;
                        }
                    }
                    else if (GenericDungeon.Contains(type) || raceStyle == null)
                        Emit("mote", 4f, () => new Particle
                        {
                            Pos = new Vector2(_rng.Next(0, W), _rng.Next(460, H)),
                            Vel = new Vector2(_rng.Next(-8, 8), -6 - _rng.Next(0, 10)),
                            Size = 6, Stretch = 1f, Life = 10f, Phase = (float)_rng.NextDouble() * 6f, Sway = 10f,
                            Color = Color.Lerp(mat, Color.White, 0.4f), Alpha = 0.55f, Twinkle = true
                        });
                    break;
            }
        }

        static Color Hue(float h)
        {
            h = (h % 1f + 1f) % 1f * 6f;
            float x = 1f - Math.Abs(h % 2f - 1f);
            Vector3 c = h < 1 ? new Vector3(1, x, 0) : h < 2 ? new Vector3(x, 1, 0) : h < 3 ? new Vector3(0, 1, x)
                      : h < 4 ? new Vector3(0, x, 1) : h < 5 ? new Vector3(x, 0, 1) : new Vector3(1, 0, x);
            return new Color(c.X * 0.85f + 0.15f, c.Y * 0.85f + 0.15f, c.Z * 0.85f + 0.15f);
        }
    }
}
