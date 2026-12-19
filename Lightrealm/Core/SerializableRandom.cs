using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

namespace Lightrealm
{
    [Serializable]
    public class SerializableRandom
    {
        private int seed;
        public int Seed => seed;

        [Newtonsoft.Json.JsonProperty] private long usageCount;     // saved with the rest
        public long UsageCount => usageCount;

        [NonSerialized]
        private Random random;

        public bool IsTracking = true;
        public List<double> TrackedNumbers = new List<double>();
        public string TrackedString => string.Join(" ", TrackedNumbers);

        public enum RandomOp { Next, NextMax, NextRange, NextDouble, NextLong }
        public List<RandomOp> OperationHistory = new List<RandomOp>();

        [NonSerialized] public static Action<string> Watch;
        static void Report()
        {
            if (Watch != null)
            {
                Watch(Environment.StackTrace);
            }
        }

        public SerializableRandom(int seed)
        {
            this.seed = seed;
            this.usageCount = 0;
            this.random = new Random(seed);
        }

        public int Next()
        {
            usageCount++;
            if (!CanSnapshot)
            {
                OperationHistory.Add(RandomOp.Next);
            }
            Report();
            return random.Next();
        }

        public int Next(int maxValue)
        {
            usageCount++;
            if (!CanSnapshot)
            {
                OperationHistory.Add(RandomOp.NextMax);
            }
            Report();
            return random.Next(maxValue);
        }

        public int Next(int minValue, int maxValue)
        {
            usageCount++;
            if (!CanSnapshot)
            {
                OperationHistory.Add(RandomOp.NextRange);
            }
            Report();
            return random.Next(minValue, maxValue);
        }

        public double NextDouble()
        {
            usageCount++;
            if (!CanSnapshot)
            {
                OperationHistory.Add(RandomOp.NextDouble);
            }
            Report();
            return random.NextDouble();
        }

        public long NextLong(long minValue, long maxValue)
        {
            if (minValue >= maxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(minValue), "minValue must be less than maxValue");
            }

            usageCount++;
            Report();

            ulong range = (ulong)(maxValue - minValue);
            ulong ulongRand;

            byte[] buf = new byte[8];
            do
            {
                // one history entry per draw
                if (!CanSnapshot)
                {
                    OperationHistory.Add(RandomOp.NextLong);
                }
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

        // state snapshot
        // the history above
        public int[] StateSeedArray;
        public int StateInext, StateInextp;

        static FieldInfo _implF, _prngF, _seedArrayF, _inextF, _inextpF;
        static readonly bool CanSnapshot = Probe();

        static bool Probe()
        {
            try
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                _implF = typeof(Random).GetField("_impl", F);
                var impl = _implF?.GetValue(new Random(1));
                _prngF = impl?.GetType().GetField("_prng", F);
                var prngT = _prngF?.FieldType;
                _seedArrayF = prngT?.GetField("_seedArray", F);
                _inextF = prngT?.GetField("_inext", F);
                _inextpF = prngT?.GetField("_inextp", F);
                if (_seedArrayF == null || _inextF == null || _inextpF == null)
                {
                    return false;
                }
                // proof: a restored copy carries on with the very same numbers
                var a = new Random(77); for (int i = 0; i < 123; i++) a.Next();
                var (arr, i1, i2) = Read(a);
                var b = new Random(5); Write(b, arr, i1, i2);
                for (int i = 0; i < 50; i++)
                {
                    if (a.Next() != b.Next())
                    {
                        return false;
                    }
                }
                return true;
            }
            catch { return false; }
        }

        static (int[] arr, int inext, int inextp) Read(Random r)
        {
            var prng = _prngF.GetValue(_implF.GetValue(r));
            return ((int[])((int[])_seedArrayF.GetValue(prng)).Clone(), (int)_inextF.GetValue(prng), (int)_inextpF.GetValue(prng));
        }

        static void Write(Random r, int[] arr, int inext, int inextp)
        {
            var impl = _implF.GetValue(r);
            object prng = _prngF.GetValue(impl);   // (a boxed copy of the struct: changed, then put back)
            Array.Copy(arr, (int[])_seedArrayF.GetValue(prng), arr.Length);
            _inextF.SetValue(prng, inext);
            _inextpF.SetValue(prng, inextp);
            _prngF.SetValue(impl, prng);
        }

        public void Capture()
        {
            if (!CanSnapshot || random == null)
            {
                return;
            }
            (StateSeedArray, StateInext, StateInextp) = Read(random);
            OperationHistory.Clear();   // (an old save's history: the snapshot replaces it)
        }

        [OnSerializing]
        void OnSerializing(StreamingContext context) => Capture();

        public void Initialize()
        {
            random = new Random(seed);

            if (CanSnapshot && StateSeedArray != null && StateSeedArray.Length == 56)
            {
                Write(random, StateSeedArray, StateInext, StateInextp);
                return;
            }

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
