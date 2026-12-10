namespace FromNothing.Core
{
    /// <summary>
    /// Platform-independent 64-bit hashing used for seeds, random streams and persistent identifiers.
    /// Never use string.GetHashCode()/object.GetHashCode() for persistent data: they are not stable across runtimes.
    /// </summary>
    public static class StableHash
    {
        public static ulong Mix(ulong x)
        {
            // SplitMix64 finalizer
            x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27; x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return x;
        }

        public static ulong Combine(ulong a, ulong b) => Mix(a ^ Mix(b + 0x9E3779B97F4A7C15UL));
        public static ulong Combine(ulong a, ulong b, ulong c) => Combine(Combine(a, b), c);
        public static ulong Combine(ulong a, ulong b, ulong c, ulong d) => Combine(Combine(Combine(a, b), c), d);
        public static ulong Combine(ulong a, ulong b, ulong c, ulong d, ulong e) => Combine(Combine(Combine(Combine(a, b), c), d), e);

        public static ulong FromInt(int v) => unchecked((ulong)(uint)v);

        /// <summary>FNV-1a 64-bit over UTF-16 code units. Stable for identical strings on every platform.</summary>
        public static ulong FromString(string s)
        {
            unchecked
            {
                ulong h = 0xCBF29CE484222325UL;
                if (s == null) return h;
                for (int i = 0; i < s.Length; i++)
                {
                    h ^= s[i];
                    h *= 0x100000001B3UL;
                }
                return Mix(h);
            }
        }

        /// <summary>Hash of 2D integer lattice coordinates, used by noise. Returns 32 well-mixed bits.</summary>
        public static uint Lattice(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = seed;
                h ^= (uint)x * 0x27D4EB2Du;
                h = (h ^ (h >> 15)) * 0x85EBCA6Bu;
                h ^= (uint)y * 0x165667B1u;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
