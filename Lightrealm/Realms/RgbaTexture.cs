using System;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;
#if !SERVER
using Microsoft.Xna.Framework.Graphics;
using System.Runtime.CompilerServices;
#endif

namespace Lightrealm.Realms
{
    public enum TextureKind
    {
        Architect = 0,   // custom architect, one flat texture
        Race = 1,        // custom "other" character or race, one flat texture
        Furniture = 2,
        Item = 3,
        Structure = 4,
        Cutscene = 5,    // a cutscene's picture (16:9; PNGs are imported at this size)
    }

    [Serializable]
    public sealed class RgbaTexture
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }

#if !SERVER
        [NonSerialized] Texture2D _gpu;
#endif

        public RgbaTexture(int width, int height)
        {
            if (width <= 0 || height <= 0 || width > 1024 || height > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(width), Loc.En("rgba_texture.texture_size_out_of_range"));
            }
            Width = width; Height = height;
            Pixels = new byte[width * height * 4];
        }

        RgbaTexture(int width, int height, byte[] pixels)
        {
            Width = width; Height = height; Pixels = pixels;
        }

        // the exact size every texture of this kind must have
        public static (int w, int h) SizeFor(TextureKind kind) => kind switch
        {
            TextureKind.Architect => (51, 50),
            TextureKind.Race => (55, 55),
            TextureKind.Furniture => (48, 48),
            TextureKind.Item => (16, 16),
            TextureKind.Structure => (80, 80),
            TextureKind.Cutscene => (192, 108),
            _ => (16, 16),
        };

        public static RgbaTexture Blank(TextureKind kind) { var (w, h) = SizeFor(kind); return new RgbaTexture(w, h); }

        public Color GetPixel(int x, int y)
        {
            int i = (y * Width + x) * 4;
            return new Color(Pixels[i], Pixels[i + 1], Pixels[i + 2], Pixels[i + 3]);
        }

        public void SetPixel(int x, int y, Color c)
        {
            int i = (y * Width + x) * 4;
            Pixels[i] = c.R; Pixels[i + 1] = c.G; Pixels[i + 2] = c.B; Pixels[i + 3] = c.A;
#if !SERVER
            _gpu = null;
#endif
        }

        // copies a rectangle out (for cut/copy in the editor)
        public RgbaTexture Crop(int x, int y, int w, int h)
        {
            var r = new RgbaTexture(w, h);
            for (int yy = 0; yy < h; yy++)
                for (int xx = 0; xx < w; xx++)
                    if (x + xx >= 0 && y + yy >= 0 && x + xx < Width && y + yy < Height)
                    {
                        r.SetPixel(xx, yy, GetPixel(x + xx, y + yy));
                    }
            return r;
        }

        public void Paste(RgbaTexture src, int x, int y)
        {
            for (int yy = 0; yy < src.Height; yy++)
                for (int xx = 0; xx < src.Width; xx++)
                    if (x + xx >= 0 && y + yy >= 0 && x + xx < Width && y + yy < Height)
                    {
                        SetPixel(x + xx, y + yy, src.GetPixel(xx, yy));
                    }
        }

        // storage

        public byte[] Compress()
        {
            using var ms = new MemoryStream();
            using (var z = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(Pixels, 0, Pixels.Length);
            return ms.ToArray();
        }

        public static RgbaTexture FromCompressed(int width, int height, byte[] data)
        {
            if (width <= 0 || height <= 0 || width > 1024 || height > 1024)
            {
                throw new InvalidDataException($"texture size {width}x{height} out of range");
            }
            int expected = width * height * 4;
            var pixels = new byte[expected];
            using var z = new DeflateStream(new MemoryStream(data ?? Array.Empty<byte>()), CompressionMode.Decompress);
            int read = 0;
            while (read < expected)
            {
                int n = z.Read(pixels, read, expected - read);
                if (n == 0)
                {
                    break;
                }
                read += n;
            }
            if (read != expected || z.ReadByte() != -1)
            {
                throw new InvalidDataException($"texture data is not {width}x{height} RGBA");
            }
            return new RgbaTexture(width, height, pixels);
        }

        public RealmTextureData ToData(string id, TextureKind kind) => new()
        {
            Id = id, Kind = kind, Width = Width, Height = Height, Data = Convert.ToBase64String(Compress())
        };

#if !SERVER
        // the GPU copy for drawing (made once, rebuilt after edits)
        public Texture2D ToTexture2D(GraphicsDevice device)
        {
            if (_gpu != null && !_gpu.IsDisposed)
            {
                return _gpu;
            }
            var colors = new Color[Width * Height];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = new Color(Pixels[i * 4], Pixels[i * 4 + 1], Pixels[i * 4 + 2], Pixels[i * 4 + 3]);
            _gpu = new Texture2D(device, Width, Height);
            _gpu.SetData(colors);
            return _gpu;
        }

        public static RgbaTexture FromTexture2D(Texture2D t)
        {
            var colors = new Color[t.Width * t.Height];
            t.GetData(colors);
            var r = new RgbaTexture(t.Width, t.Height);
            for (int i = 0; i < colors.Length; i++)
            {
                r.Pixels[i * 4] = colors[i].R; r.Pixels[i * 4 + 1] = colors[i].G; r.Pixels[i * 4 + 2] = colors[i].B; r.Pixels[i * 4 + 3] = colors[i].A;
            }
            return r;
        }
#endif
    }

    public static class RealmTextures
    {
        static readonly ConditionalWeakTable<RgbaTexture, Texture2D> _cache = new();

        public static Texture2D Get(RgbaTexture t, GraphicsDevice device)
        {
            if (_cache.TryGetValue(t, out var tex) && !tex.IsDisposed)
            {
                return tex;
            }
            tex = t.ToTexture2D(device);
            _cache.AddOrUpdate(t, tex);
            return tex;
        }

        // the editor changed a texture's pixels: draw the new ones
        public static void Invalidate(RgbaTexture t)
        {
            if (_cache.TryGetValue(t, out var tex))
            {
                _cache.Remove(t);
                tex.Dispose();
            }
        }
    }
}
