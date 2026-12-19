using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public sealed class CharacterSheetSet
    {
        public string State;
        public Texture2D Texture;
        // bodies, clothing and "shadow", keyed by their item / body name
        public readonly Dictionary<string, Rectangle> Layers = new();
        public readonly Dictionary<string, Rectangle> Brands = new();
        public readonly Dictionary<string, Rectangle> Weapons = new();
        public readonly Dictionary<string, Rectangle> Eyes = new();
        // Hair animation frames per hair key ("vibrant_gray" ...)
        public readonly Dictionary<string, Rectangle[]> Hair = new();
    }

    public static class CharacterSheets
    {
        public const string Idle = "idle";

        public static Color[] Raw;
        public static int RawWidth, RawHeight;

        public const int ArtScale = 10;
        public const int CellW = 51, CellH = 50;

        // Hair burns at this many game frames per animation frame
        public const int HairTicksPerFrame = 7;
        public const int BlinkFrames = 7;

        static readonly Dictionary<string, CharacterSheetSet> _sets = new();
        public static Texture2D Special;
        public static readonly Dictionary<string, Rectangle> SpecialRects = new();

        public static CharacterSheetSet IdleSet => _sets[Idle];

        public static void Load(ContentManager content, GraphicsDevice gd, Func<Texture2D, int, Texture2D> upscale)
        {
            _sets.Clear();
            Texture2D raw = content.Load<Texture2D>("character art/character_sheet_" + Idle);
            RawWidth = raw.Width; RawHeight = raw.Height;
            Raw = new Color[RawWidth * RawHeight];
            raw.GetData(Raw);
            _sets[Idle] = Build(Idle, upscale(raw, ArtScale));

            Special = upscale(content.Load<Texture2D>("character art/character_sheet_special"), ArtScale);
            SpecialRects.Clear();
            for (int i = 0; i < CharacterSheetLayout.SpecialCells.Length; i++)
                SpecialRects[CharacterSheetLayout.SpecialCells[i]] = Cell(i, 0);
        }

        static Rectangle Cell(int col, int row) =>
            new Rectangle(col * CellW * ArtScale, row * CellH * ArtScale, CellW * ArtScale, CellH * ArtScale);

        static CharacterSheetSet Build(string state, Texture2D tex)
        {
            var set = new CharacterSheetSet { State = state, Texture = tex };
            var hair = new Dictionary<string, Rectangle[]>();
            foreach (var (name, (col, row)) in CharacterSheetLayout.Cells)
            {
                var r = Cell(col, row);
                if (name.StartsWith(Loc.En("game1.brand")))
                {
                    set.Brands[name.Substring(6)] = r;
                }
                else if (name.StartsWith("weapon:"))
                {
                    set.Weapons[name.Substring(7)] = r;
                }
                else if (name.StartsWith("eye_"))
                {
                    set.Eyes[name.Substring(4)] = r;
                }
                else if (name.Contains('#'))
                {
                    int hash = name.IndexOf('#');
                    string key = name.Substring(0, hash);
                    int frame = int.Parse(name.Substring(hash + 1));
                    if (!hair.TryGetValue(key, out var frames))
                    {
                        hair[key] = frames = new Rectangle[CharacterSheetLayout.HairFrames];
                    }
                    frames[frame] = r;
                }
                else
                {
                    set.Layers[name] = r;
                }
            }
            foreach (var kv in hair) set.Hair[kv.Key] = kv.Value;
            return set;
        }

        // the sheet set a character is drawn with (there is one: idle)
        public static CharacterSheetSet For(Architect a, long tick) => _sets[Idle];

        public static int HairFrame(Architect a, long tick)
        {
            long t = tick / HairTicksPerFrame + (a?.ID ?? 0) * 3L;
            return (int)(((t % CharacterSheetLayout.HairFrames) + CharacterSheetLayout.HairFrames) % CharacterSheetLayout.HairFrames);
        }

        public static bool IsBlinking(Architect a, long tick)
        {
            int id = a?.ID ?? 0;
            long period = 150 + ((id * 2654435761L) & 0xFF) * 210 / 255;   // 150..360 frames
            long phase = (id * 97L) % period;
            return ((tick + phase) % period) < BlinkFrames;
        }
    }
}
