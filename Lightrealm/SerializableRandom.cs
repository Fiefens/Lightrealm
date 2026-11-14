using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    [Serializable]
    public class SerializableRandom
    {
        private int seed;
        public int Seed => seed;

        [Newtonsoft.Json.JsonProperty] private long usageCount;     // saved with the rest (GameRandom.json), so the count carries on after loading
        public long UsageCount => usageCount;

        [NonSerialized]
        private Random random;

        public bool IsTracking = true;
        public List<double> TrackedNumbers = new List<double>();
        public string TrackedString => string.Join(" ", TrackedNumbers);

        public enum RandomOp { Next, NextMax, NextRange, NextDouble, NextLong }
        public List<RandomOp> OperationHistory = new List<RandomOp>();

        /// <summary>Test-only (DeterminismTest): when set, every draw reports the call site, to find code that rolls the
        /// world's dice outside of actions (for example while drawing), which breaks lockstep.</summary>
        [NonSerialized] public static Action<string> Watch;
        static void Report() { if (Watch != null) Watch(Environment.StackTrace); }

        public SerializableRandom(int seed)
        {
            this.seed = seed;
            this.usageCount = 0;
            this.random = new Random(seed);
        }

        public int Next()
        {
            usageCount++;
            OperationHistory.Add(RandomOp.Next);
            Report();
            return random.Next();
        }

        public int Next(int maxValue)
        {
            usageCount++;
            OperationHistory.Add(RandomOp.NextMax);
            Report();
            return random.Next(maxValue);
        }

        public int Next(int minValue, int maxValue)
        {
            usageCount++;
            OperationHistory.Add(RandomOp.NextRange);
            Report();
            return random.Next(minValue, maxValue);
        }

        public double NextDouble()
        {
            usageCount++;
            OperationHistory.Add(RandomOp.NextDouble);
            Report();
            return random.NextDouble();
        }

        public long NextLong(long minValue, long maxValue)
        {
            if (minValue >= maxValue)
                throw new ArgumentOutOfRangeException(nameof(minValue), "minValue must be less than maxValue");

            usageCount++;
            Report();

            ulong range = (ulong)(maxValue - minValue);
            ulong ulongRand;

            byte[] buf = new byte[8];
            do
            {
                // one history entry per draw: the loop can retry, and Initialize() replays the history draw for draw
                OperationHistory.Add(RandomOp.NextLong);
                random.NextBytes(buf);
                ulongRand = BitConverter.ToUInt64(buf, 0);
            }
            while (ulongRand > ulong.MaxValue - ((ulong.MaxValue % range) + 1) % range);

            long result = (long)(ulongRand % range + (ulong)minValue);
            /*
            if (IsTracking)
            {
                TrackedNumbers.Add(result); // You may need to cast to double
            }
            */
            return result;
        }

        public void Initialize()
        {
            random = new Random(seed);

            foreach (var op in OperationHistory)
            {
                switch (op)
                {
                    case RandomOp.Next:
                        random.Next();
                        break;
                    case RandomOp.NextMax:
                        random.Next(100);
                        break;
                    case RandomOp.NextRange:
                        random.Next(0, 100);
                        break;
                    case RandomOp.NextDouble:
                        random.NextDouble();
                        break;
                    case RandomOp.NextLong:
                        byte[] dummy = new byte[8];
                        random.NextBytes(dummy); // advance RNG for NextLong
                        break;
                }
            }
        }
    }
}
