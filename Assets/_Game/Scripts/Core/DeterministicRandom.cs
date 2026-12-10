namespace FromNothing.Core
{
    /// <summary>
    /// Small, explicit-state PRNG (SplitMix64). Every persistent generation stream must own its own instance,
    /// seeded from <see cref="StableHash"/> of (world seed, chunk, category). Never use UnityEngine.Random for
    /// persistent content: it is global state and order dependent.
    /// </summary>
    public struct DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed) { _state = seed; }

        public ulong NextULong()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                return StableHash.Mix(_state);
            }
        }

        public uint NextUInt() => (uint)(NextULong() >> 32);

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextULong() >> 40) * (1.0f / 16777216.0f);

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Uniform int in [0, maxExclusive).</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)(NextULong() % (ulong)maxExclusive);
        }

        public int Range(int minInclusive, int maxExclusive) => minInclusive + NextInt(maxExclusive - minInclusive);

        public bool Chance(float probability) => NextFloat() < probability;
    }
}
