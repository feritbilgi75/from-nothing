using System;

namespace FromNothing.Core
{
    /// <summary>
    /// Deterministic seeded 2D gradient noise. Uses only + - * / and integer hashing (no trig / pow from the C runtime)
    /// so the same seed produces the same values on every supported platform.
    /// Output of <see cref="Gradient"/> is approximately in [-1, 1].
    /// </summary>
    public static class Noise
    {
        // 16 unit-ish gradient directions (precomputed, avoids sin/cos).
        private static readonly float[] Gx = { 1f, 0.9239f, 0.7071f, 0.3827f, 0f, -0.3827f, -0.7071f, -0.9239f, -1f, -0.9239f, -0.7071f, -0.3827f, 0f, 0.3827f, 0.7071f, 0.9239f };
        private static readonly float[] Gy = { 0f, 0.3827f, 0.7071f, 0.9239f, 1f, 0.9239f, 0.7071f, 0.3827f, 0f, -0.3827f, -0.7071f, -0.9239f, -1f, -0.9239f, -0.7071f, -0.3827f };

        private static int FastFloor(float v) { int i = (int)v; return v < i ? i - 1 : i; }
        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Grad(int ix, int iy, uint seed, float dx, float dy)
        {
            uint h = StableHash.Lattice(ix, iy, seed) & 15u;
            return Gx[h] * dx + Gy[h] * dy;
        }

        public static float Gradient(float x, float y, uint seed)
        {
            int x0 = FastFloor(x), y0 = FastFloor(y);
            float fx = x - x0, fy = y - y0;
            float n00 = Grad(x0, y0, seed, fx, fy);
            float n10 = Grad(x0 + 1, y0, seed, fx - 1f, fy);
            float n01 = Grad(x0, y0 + 1, seed, fx, fy - 1f);
            float n11 = Grad(x0 + 1, y0 + 1, seed, fx - 1f, fy - 1f);
            float u = Fade(fx), v = Fade(fy);
            return Lerp(Lerp(n00, n10, u), Lerp(n01, n11, u), v) * 1.414f;
        }

        /// <summary>Fractal Brownian motion, normalized to roughly [-1, 1].</summary>
        public static float Fbm(float x, float y, uint seed, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f, freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Gradient(x * freq, y * freq, seed + (uint)i * 1013u) * amp;
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return sum / norm;
        }

        /// <summary>Ridged multifractal in [0, 1], good for mountain ridges.</summary>
        public static float Ridged(float x, float y, uint seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f, prev = 1f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - Math.Abs(Gradient(x * freq, y * freq, seed + (uint)i * 7919u));
                n *= n;
                sum += n * amp * prev;
                norm += amp;
                prev = n;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
