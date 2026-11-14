using System;

namespace Lightrealm
{
    /// <summary>
    /// What Game1.r hands out: a System.Random whose numbers come from the world's seeded, saved generator
    /// (GameWorld.rnd), or from Game1.TemporaryRand while a world is being generated. Code that takes a Random
    /// (CommandProcessor.RunCommand and friends) keeps working, but its rolls are now part of the world: the same
    /// world plus the same actions gives the same results on every copy, and a saved game carries on rolling exactly
    /// where it left off. Only falls back to an unseeded generator when there is no world at all (menus).
    /// </summary>
    public sealed class WorldRandom : Random
    {
        static readonly Random _noWorld = new Random();

        /// <summary>Set while a new world is being generated, so generation code rolls the new world's dice and not
        /// the previous world's.</summary>
        public static SerializableRandom Generating;

        static SerializableRandom Source => Generating ?? Game1.GameWorld?.rnd ?? Game1.TemporaryRand;

        public override int Next() { var s = Source; return s != null ? s.Next() : _noWorld.Next(); }
        public override int Next(int maxValue) { var s = Source; return s != null ? s.Next(maxValue) : _noWorld.Next(maxValue); }
        public override int Next(int minValue, int maxValue) { var s = Source; return s != null ? s.Next(minValue, maxValue) : _noWorld.Next(minValue, maxValue); }
        public override double NextDouble() { var s = Source; return s != null ? s.NextDouble() : _noWorld.NextDouble(); }
        protected override double Sample() => NextDouble();

        public override void NextBytes(byte[] buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)Next(256);
        }
        public override void NextBytes(Span<byte> buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)Next(256);
        }
        public override long NextInt64() => ((long)Next() << 31) ^ Next();
        public override long NextInt64(long maxValue) => maxValue <= int.MaxValue ? Next((int)maxValue) : (long)(NextDouble() * maxValue);
        public override long NextInt64(long minValue, long maxValue) => minValue + NextInt64(maxValue - minValue);
        public override float NextSingle() => (float)NextDouble();
    }
}
