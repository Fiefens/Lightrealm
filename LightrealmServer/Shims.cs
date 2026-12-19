// The few game types the shared realm code touches, as the server sees them.

namespace Lightrealm
{
    public static class Game1
    {
        /// <summary>The newest game version this server knows. Realms are validated against their own version.</summary>
        public static string Version = "alpha3";
    }
}

namespace Microsoft.Xna.Framework
{
    /// <summary>Stand-in for MonoGame's Color (the server only moves pixels around, it never draws).</summary>
    public struct Color : System.IEquatable<Color>
    {
        public byte R, G, B, A;
        public Color(byte r, byte g, byte b, byte a) { R = r; G = g; B = b; A = a; }
        public Color(int r, int g, int b, int a) { R = (byte)r; G = (byte)g; B = (byte)b; A = (byte)a; }
        public static Color Transparent => new(0, 0, 0, 0);
        public bool Equals(Color o) => R == o.R && G == o.G && B == o.B && A == o.A;
        public override bool Equals(object obj) => obj is Color c && Equals(c);
        public override int GetHashCode() => System.HashCode.Combine(R, G, B, A);
        public static bool operator ==(Color a, Color b) => a.Equals(b);
        public static bool operator !=(Color a, Color b) => !a.Equals(b);
    }
}
