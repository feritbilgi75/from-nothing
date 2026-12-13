using FromNothing.Core;
using UnityEngine;

namespace FromNothing.Game
{
    public struct WeatherState
    {
        /// <summary>0..1 sky fraction covered by cumulus.</summary>
        public float CloudCover;
        /// <summary>0..1 uniform cloud deck (soft light, no hard shadows).</summary>
        public float Overcast;
        /// <summary>0..1 rain intensity.</summary>
        public float Rain;
        /// <summary>0..1 extra low fog.</summary>
        public float Fog;
        /// <summary>0..1 surface wetness (lags rain, dries over a few minutes).</summary>
        public float Wetness;

        public static WeatherState Lerp(in WeatherState a, in WeatherState b, float t) => new WeatherState
        {
            CloudCover = Mathf.Lerp(a.CloudCover, b.CloudCover, t),
            Overcast = Mathf.Lerp(a.Overcast, b.Overcast, t),
            Rain = Mathf.Lerp(a.Rain, b.Rain, t),
            Fog = Mathf.Lerp(a.Fog, b.Fog, t),
        };
    }

    /// <summary>
    /// Weather as a pure, deterministic function of (world seed, world time). World time is host-authoritative and
    /// replicated, and every client knows the seed, so all players see the same weather without extra network state.
    /// Weather is cosmetic: it changes lighting, sky, fog, water and wetness, never gameplay rules.
    /// </summary>
    public static class WeatherModel
    {
        /// <summary>Length of one weather period in world seconds (a day is 1200 s).</summary>
        public const double PeriodSeconds = 840.0;
        private const float TransitionFraction = 0.3f;

        public static WeatherState Evaluate(double worldTime, ulong seed)
        {
            var w = Raw(worldTime, seed);
            // Wetness lags the rain and dries over ~6 minutes (sampled history, still deterministic).
            float wet = w.Rain;
            for (int k = 1; k <= 6; k++) wet = Mathf.Max(wet, Raw(worldTime - k * 60.0, seed).Rain * (1f - k / 7f));
            w.Wetness = Mathf.Clamp01(wet * 1.2f);
            return w;
        }

        private static WeatherState Raw(double worldTime, ulong seed)
        {
            if (worldTime < 0) worldTime = 0;
            double c = worldTime / PeriodSeconds;
            long i = (long)System.Math.Floor(c);
            float f = (float)(c - i);
            var a = StateFor(seed, i);
            if (f < 1f - TransitionFraction) return a;
            var b = StateFor(seed, i + 1);
            float t = Mathf.SmoothStep(0f, 1f, (f - (1f - TransitionFraction)) / TransitionFraction);
            return WeatherState.Lerp(a, b, t);
        }

        /// <summary>Weather of one period. The first period of a world is always fair.</summary>
        public static WeatherState StateFor(ulong seed, long period)
        {
            ulong h = StableHash.Combine(seed, 0x57EA7E5UL, (ulong)period);
            float r = (h & 0xFFFFFF) / (float)0x1000000;
            float v = ((h >> 24) & 0xFFFF) / 65535f;
            if (period <= 0) r = 0.1f;
            if (r < 0.46f) return new WeatherState { CloudCover = Mathf.Lerp(0.12f, 0.35f, v) };                       // clear / fair
            if (r < 0.72f) return new WeatherState { CloudCover = Mathf.Lerp(0.45f, 0.62f, v), Overcast = 0.1f };       // partly cloudy
            if (r < 0.88f) return new WeatherState { CloudCover = 0.85f, Overcast = Mathf.Lerp(0.6f, 0.85f, v), Fog = 0.25f }; // overcast
            return new WeatherState { CloudCover = 0.95f, Overcast = 1f, Rain = Mathf.Lerp(0.55f, 1f, v), Fog = 0.55f };     // rain
        }
    }
}
