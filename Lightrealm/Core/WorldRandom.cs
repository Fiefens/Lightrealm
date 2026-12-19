using System;

namespace Lightrealm
{
    public sealed class WorldRandom : Random
    {
        static readonly Random _noWorld = new Random();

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
