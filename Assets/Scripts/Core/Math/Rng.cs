using System;

namespace Technomancer.Core
{
    /// <summary>
    /// Small deterministic PRNG (PCG32). Identical sequences on every platform,
    /// which keeps map seeds and wave generation reproducible.
    /// </summary>
    public sealed class Rng
    {
        private ulong _state;
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        public Rng(int seed) : this(unchecked((ulong)(uint)seed)) { }

        public Rng(ulong seed)
        {
            _state = 0;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        /// <summary>Derives an independent stream from a seed and a salt (e.g. wave number).</summary>
        public static Rng Derive(int seed, int salt)
        {
            ulong s = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)salt * 0xC2B2AE3D27D4EB4FUL);
            return new Rng(s);
        }

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + Increment);
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Uniform int in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min) return min;
            return min + (int)(NextUInt() % (uint)(maxExclusive - min));
        }

        public bool Chance(float probability) => NextFloat() < probability;

        public float Sign() => Chance(0.5f) ? 1f : -1f;

        public void Shuffle<T>(System.Collections.Generic.IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        /// <summary>Creates a new random, positive map seed from a time-based value.</summary>
        public static int NewSeed()
        {
            long ticks = DateTime.UtcNow.Ticks;
            var r = new Rng(unchecked((ulong)ticks));
            return (int)(r.NextUInt() & 0x7FFFFFFF);
        }
    }
}
