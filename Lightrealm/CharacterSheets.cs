using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    /// <summary>
    /// One full set of character art for one animation state: bodies (closed eyes), eyes, hair animation frames,
    /// clothing, brands and held weapons, all on character_sheet_&lt;state&gt;.png in the shared
    /// <see cref="CharacterSheetLayout"/>. Rectangles are in the loaded (upscaled) texture's pixels.
    /// </summary>
    public sealed class CharacterSheetSet
    {
        public string State;
        public Texture2D Texture;
        /// <summary>Bodies, clothing and "shadow", keyed by their item / body name.</summary>
        public readonly Dictionary<string, Rectangle> Layers = new();
        public readonly Dictionary<string, Rectangle> Brands = new();
        /// <summary>Held weapons: "&lt;weapon&gt;l" (back hand) and "&lt;weapon&gt;r" (front hand), spaces removed.</summary>
        public readonly Dictionary<string, Rectangle> Weapons = new();
        /// <summary>Open eyes per race ("archaix", "luminarch", "nightfell"). Bodies are drawn with their eyes shut.</summary>
        public readonly Dictionary<string, Rectangle> Eyes = new();
        /// <summary>Hair animation frames per hair key ("vibrant_gray" ...).</summary>
        public readonly Dictionary<string, Rectangle[]> Hair = new();
    }

    /// <summary>
    /// Loads and hands out the per-state character sheets, plus the shared special sheet (corpse, shibas, and the
    /// placeholder drawn for beasts and constructs without art).
    ///
    /// Adding a state: draw character_sheet_&lt;state&gt;.png with the same layout as the idle sheet, add the state to
    /// <see cref="States"/> and to Content.mgcb, then put a character in it with <see cref="Architect.SetSheetState"/>.
    /// A state whose sheet is missing falls back to idle.
    /// </summary>
    public static class CharacterSheets
    {
        public const string Idle = "idle";
        /// <summary>Kneeling low with a hand toward the ground; used automatically while a character is OnGround.</summary>
        public const string Prone = "prone";
        public static readonly string[] States = { Idle, Prone };

        /// <summary>Texture pixels per art pixel once loaded (the art is upscaled on load so it stays crisp when scaled up).</summary>
        public const int ArtScale = 10;
        public const int CellW = 51, CellH = 50;

        // Hair burns at this many game frames per animation frame; eyes blink for BlinkFrames every few seconds.
        public const int HairTicksPerFrame = 7;
        public const int BlinkFrames = 7;

        static readonly Dictionary<string, CharacterSheetSet> _sets = new();
        public static Texture2D Special;
        public static readonly Dictionary<string, Rectangle> SpecialRects = new();

        public static CharacterSheetSet IdleSet => _sets[Idle];

        public static void Load(ContentManager content, GraphicsDevice gd, Func<Texture2D, int, Texture2D> upscale)
        {
            _sets.Clear();
            foreach (var state in States)
            {
                Texture2D raw;
                try { raw = content.Load<Texture2D>("character art/character_sheet_" + state); }
                catch (ContentLoadException) { if (state == Idle) throw; continue; }
                _sets[state] = Build(state, upscale(raw, ArtScale));
            }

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
                if (name.StartsWith("brand:")) set.Brands[name.Substring(6)] = r;
                else if (name.StartsWith("weapon:")) set.Weapons[name.Substring(7)] = r;
                else if (name.StartsWith("eye_")) set.Eyes[name.Substring(4)] = r;
                else if (name.Contains('#'))
                {
                    int hash = name.IndexOf('#');
                    string key = name.Substring(0, hash);
                    int frame = int.Parse(name.Substring(hash + 1));
                    if (!hair.TryGetValue(key, out var frames)) hair[key] = frames = new Rectangle[CharacterSheetLayout.HairFrames];
                    frames[frame] = r;
                }
                else set.Layers[name] = r;
            }
            foreach (var kv in hair) set.Hair[kv.Key] = kv.Value;
            return set;
        }

        /// <summary>The sheet set a character is drawn with right now (its state, or idle once a timed state runs out).</summary>
        public static CharacterSheetSet For(Architect a, long tick)
        {
            string state = a?.CurrentSheetState(tick) ?? Idle;
            // Posture picks the default: someone on the ground kneels unless a state was set explicitly.
            if (state == Idle && a != null && a.OnGround) state = Prone;
            return _sets.TryGetValue(state, out var set) ? set : _sets[Idle];
        }

        /// <summary>Which hair frame to draw. Each character burns out of step with the others.</summary>
        public static int HairFrame(Architect a, long tick)
        {
            long t = tick / HairTicksPerFrame + (a?.ID ?? 0) * 3L;
            return (int)(((t % CharacterSheetLayout.HairFrames) + CharacterSheetLayout.HairFrames) % CharacterSheetLayout.HairFrames);
        }

        /// <summary>True for the few frames of a blink. Each character blinks every 2.5 to 6 seconds on its own rhythm.</summary>
        public static bool IsBlinking(Architect a, long tick)
        {
            int id = a?.ID ?? 0;
            long period = 150 + ((id * 2654435761L) & 0xFF) * 210 / 255;   // 150..360 frames
            long phase = (id * 97L) % period;
            return ((tick + phase) % period) < BlinkFrames;
        }
    }
}
