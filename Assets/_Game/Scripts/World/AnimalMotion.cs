using UnityEngine;

namespace FromNothing.World
{
    /// <summary>
    /// Deterministic wandering for wild animals: position is a pure function of the animal's feature id, its home
    /// position and world time. Host and clients evaluate the same function on the replicated world clock, so animals
    /// roam without any per-frame network traffic, and the host can validate taming/hunting reach against the
    /// animal's current position.
    /// Each leg: walk at a calm pace to a random point within <see cref="Radius"/> of home (never into water),
    /// then stand and graze for the rest of the leg.
    /// </summary>
    public static class AnimalMotion
    {
        public const float LegSeconds = 14f;
        public const float Radius = 9f;
        public const float WalkSpeed = 1.15f;

        public struct Pose
        {
            public Vector3 Position; // y is the home height; callers snap to terrain
            public float Yaw;
            public bool Walking;
            public float Speed;
        }

        public static Pose Evaluate(in FeatureInstance f, double worldTime, IWorldGenerator gen)
        {
            double t = worldTime + Rand01(f.Id, 0, 7) * LegSeconds; // desynchronise the herd
            long k = (long)System.Math.Floor(t / LegSeconds);
            float u = (float)(t - k * (double)LegSeconds);
            var from = Target(f, k - 1, gen);
            var to = Target(f, k, gen);
            var delta = to - from;
            float dist = delta.magnitude;
            float walk = Mathf.Min(dist / WalkSpeed, LegSeconds * 0.7f);
            var pose = new Pose();
            if (dist > 0.05f && u < walk)
            {
                float s = u / walk;
                float e = s * s * (3f - 2f * s); // ease in/out
                var p = Vector2.Lerp(from, to, e);
                pose.Position = new Vector3(p.x, f.Position.y, p.y);
                pose.Walking = true;
                pose.Speed = dist / walk * 6f * s * (1f - s) * 1.0f; // derivative of the ease, for animation
            }
            else pose.Position = new Vector3(to.x, f.Position.y, to.y);
            pose.Yaw = dist > 0.05f ? Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg : f.Yaw;
            return pose;
        }

        private static Vector2 Target(in FeatureInstance f, long leg, IWorldGenerator gen)
        {
            var home = new Vector2(f.Position.x, f.Position.z);
            // Every fifth leg returns home so herds never drift apart for long.
            if (leg % 5 == 0) return home;
            float a = Rand01(f.Id, leg, 1) * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Rand01(f.Id, leg, 2)) * Radius;
            var p = home + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            if (gen != null)
            {
                var s = gen.Sample(p.x, p.y);
                if (s.Height < 0.4f || Mathf.Abs(s.Height - f.Position.y) > 3.5f) return home; // no swimming, no cliffs
            }
            return p;
        }

        /// <summary>Stateless hash → [0,1) (SplitMix64 finaliser); identical on every platform.</summary>
        private static float Rand01(ulong id, long leg, int salt)
        {
            unchecked
            {
                ulong x = id ^ ((ulong)leg * 0x9E3779B97F4A7C15UL) ^ ((ulong)salt * 0xD1B54A32D192ED03UL);
                x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 27; x *= 0x94D049BB133111EBUL;
                x ^= x >> 31;
                return (x >> 40) / 16777216f;
            }
        }
    }
}
