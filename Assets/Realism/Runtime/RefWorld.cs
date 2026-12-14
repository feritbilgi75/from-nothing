// FROM NOTHING - Fundamental Realism reference environment: one deterministic landscape shared by every rendering
// configuration (A: AF6 URP, B: redesigned URP, C: HDRP). Pure functions of position + a fixed seed, so all pipelines
// place identical terrain, stream, trees, ground cover, rocks and viewpoints.
using System.Collections.Generic;
using UnityEngine;

namespace FromNothing.Realism
{
    public static class RefWorld
    {
        public const float Half = 60f;          // detailed area: 120 x 120 m (the 100 x 100 m test area + margin)
        public const float FarHalf = 1400f;     // surrounding landscape
        public const int Seed = 4217;
        /// <summary>Real (LOD) trees out to this half-size, like the game's feature radius; impostors beyond.</summary>
        public const float TreeRadius = 150f;

        // ---------------------------------------------------------------- noise
        private static float N(float x, float z) => Mathf.PerlinNoise(x + 1000.37f, z + 733.11f) * 2f - 1f;
        public static float Fbm(float x, float z, int oct = 4)
        {
            float a = 0.5f, s = 0f, f = 1f;
            for (int i = 0; i < oct; i++) { s += a * N(x * f, z * f); f *= 2.03f; a *= 0.5f; }
            return s;
        }
        private static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        // ---------------------------------------------------------------- stream
        /// <summary>Stream centre-line x at a given z (flows from the northern hill (+z) south to the sea).</summary>
        public static float StreamX(float z) => 9f * Mathf.Sin(z / 21f) + 4f * Mathf.Sin(z / 9.5f + 1.3f) + 0.12f * z - 6f;
        public static float StreamDist(float x, float z) => Mathf.Abs(x - StreamX(z)) * 0.97f;

        /// <summary>Smooth large-scale height (no small noise): coast in the south, hill in the north, mountains around.</summary>
        public static float MacroHeight(float x, float z)
        {
            float h = 7f + 15f * Smooth(12f, 95f, z) + 6f * Smooth(90f, 220f, z);
            float r = Mathf.Sqrt(x * x + z * z);
            float mountains = Smooth(230f, 750f, r) * (55f + 75f * (Fbm(x / 420f, z / 420f, 3) * 0.5f + 0.5f)) * Smooth(-260f, -60f, z);
            h += mountains;
            h += 10f * Fbm(x / 160f, z / 160f, 3) * Smooth(70f, 180f, r);
            float coast = Smooth(-48f, -175f, z + 18f * Fbm(x / 120f, 3.1f, 2));
            return Mathf.Lerp(h, -7f, coast);
        }

        public static float StreamBed(float z) => MacroHeight(StreamX(z), z) - 0.95f;
        public static float StreamWater(float z) => StreamBed(z) + 0.32f;

        public static float Height(float x, float z)
        {
            float macro = MacroHeight(x, z);
            float d = StreamDist(x, z);
            float detailMask = Smooth(1.5f, 9f, d);
            float h = macro + detailMask * (1.6f * Fbm(x / 34f, z / 34f) + 0.35f * Fbm(x / 7f, z / 7f));
            // small natural depressions and mounds near the camera area
            h += detailMask * 0.25f * Fbm(x / 2.6f, z / 2.6f, 2);
            if (z > -150f)
            {
                float bed = StreamBed(z);
                float ch = d < 1.7f ? bed + 0.28f * (d / 1.7f) * (d / 1.7f) : bed + 0.28f + (d - 1.7f) * 0.42f;
                h = Mathf.Min(h, ch);
            }
            return h;
        }

        public static Vector3 Normal(float x, float z, float e = 0.35f)
        {
            float hx = Height(x + e, z) - Height(x - e, z), hz = Height(x, z + e) - Height(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        // ---------------------------------------------------------------- ecology
        /// <summary>Woodland density 0..1: dense forest north/west, open meadow south-east, clearing at the cabin.</summary>
        public static float Forest(float x, float z)
        {
            float f = 0.55f + 0.5f * Fbm(x / 55f + 3f, z / 55f - 7f, 3) + 0.35f * Smooth(-10f, 40f, z) - 0.55f * Smooth(-5f, 30f, x - z * 0.4f) * Smooth(10f, -35f, z);
            f -= 0.9f * Smooth(14f, 6f, Vector2.Distance(new Vector2(x, z), Cabin));
            if (Height(x, z) < 1.6f) f = 0f;
            return Mathf.Clamp01(f);
        }

        public static readonly Vector2 Cabin = new Vector2(19f, -14f);
        public const float CabinYaw = 205f;

        public static float Rock(float x, float z)
        {
            var n = Normal(x, z);
            float steep = Smooth(0.82f, 0.62f, n.y);
            float outcrop = Smooth(0.45f, 0.75f, Fbm(x / 23f + 11f, z / 23f, 3) * 0.5f + 0.5f) * Smooth(-10f, 25f, z);
            return Mathf.Clamp01(Mathf.Max(steep, outcrop * 0.9f));
        }

        /// <summary>Terrain layer weights: x grass, y forest floor, z rock, w wet mud (sand/sea handled by height).</summary>
        public static Vector4 Layers(float x, float z)
        {
            float f = Forest(x, z), r = Rock(x, z), d = StreamDist(x, z);
            float wet = Smooth(3.2f, 1.2f, d) * (z > -150f ? 1f : 0f);
            float floor = Smooth(0.25f, 0.65f, f);
            var w = new Vector4((1f - floor), floor, 0f, 0f);
            w = Vector4.Lerp(w, new Vector4(0, 0, 1, 0), r);
            w = Vector4.Lerp(w, new Vector4(0, 0, 0, 1), wet);
            return w;
        }

        public static float Sand(float x, float z) { float h = Height(x, z); return Smooth(2.4f, 1.0f, h); }

        // ---------------------------------------------------------------- placement
        public struct Placement { public Vector3 Position; public float Yaw, Scale; public int Kind, Variant; }

        private static uint Hash(int x, int z, int salt)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(salt * 83492791) ^ (uint)Seed;
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return h;
        }
        private static float H01(int x, int z, int salt) => (Hash(x, z, salt) & 0xFFFFFF) / 16777215f;

        public enum Species { Oak = 0, Birch = 1, Spruce = 2 }

        /// <summary>Trees in the detailed area: jittered 4.2 m grid by woodland density; spruce on the hill, birch by the
        /// stream, oak elsewhere. Kind = species.</summary>
        public static List<Placement> Trees()
        {
            var l = new List<Placement>();
            const float step = 4.2f;
            int nn = Mathf.CeilToInt(TreeRadius / step);
            for (int j = -nn; j <= nn; j++)
            for (int i = -nn; i <= nn; i++)
            {
                float x = (i + H01(i, j, 1) * 0.8f - 0.4f) * step, z = (j + H01(i, j, 2) * 0.8f - 0.4f) * step;
                if (Mathf.Abs(x) > TreeRadius || Mathf.Abs(z) > TreeRadius) continue;
                if (Height(x, z) < 2.5f) continue;
                float f = Forest(x, z);
                if (H01(i, j, 3) > f * f * 0.95f) continue;
                if (StreamDist(x, z) < 2.8f) continue;
                if (Rock(x, z) > 0.75f) continue;
                bool nearView = false;
                foreach (var v in Views) if (new Vector2(v.Position.x - x, v.Position.z - z).sqrMagnitude < 6.5f * 6.5f) nearView = true;
                if (nearView) continue;
                Species s = z > 22f + 10f * Fbm(x / 30f, 1f) ? Species.Spruce : StreamDist(x, z) < 9f && H01(i, j, 4) < 0.6f ? Species.Birch : H01(i, j, 5) < 0.22f ? Species.Birch : Species.Oak;
                if (s != Species.Spruce && z > 8f && H01(i, j, 6) < 0.3f) s = Species.Spruce;
                l.Add(new Placement { Position = new Vector3(x, Height(x, z) - 0.15f, z), Yaw = H01(i, j, 7) * 360f, Scale = 0.75f + 0.45f * H01(i, j, 8), Kind = (int)s, Variant = (int)(H01(i, j, 9) * 8f) });
            }
            return l;
        }

        /// <summary>Distant forest: jittered 13 m grid outside the detailed area, on land below the tree line.</summary>
        public static List<Placement> FarTrees()
        {
            var l = new List<Placement>();
            const float step = 13f;
            int n = Mathf.CeilToInt(900f / step);
            for (int j = -n; j <= n; j++)
            for (int i = -n; i <= n; i++)
            {
                float x = (i + H01(i, j, 11) - 0.5f) * step, z = (j + H01(i, j, 12) - 0.5f) * step;
                if (Mathf.Abs(x) < TreeRadius && Mathf.Abs(z) < TreeRadius) continue;
                float h = Height(x, z);
                if (h < 2.5f || h > 150f) continue;
                float dens = 0.55f + 0.6f * Fbm(x / 140f + 5f, z / 140f, 3);
                if (H01(i, j, 13) > dens) continue;
                if (Normal(x, z, 3f).y < 0.72f) continue;
                Species s = h > 35f || (z > 30f && H01(i, j, 14) < 0.6f) ? Species.Spruce : H01(i, j, 15) < 0.3f ? Species.Birch : Species.Oak;
                l.Add(new Placement { Position = new Vector3(x, h - 0.3f, z), Yaw = H01(i, j, 16) * 360f, Scale = 0.8f + 0.5f * H01(i, j, 17), Kind = (int)s });
            }
            return l;
        }

        /// <summary>Grass clumps: jittered 0.42 m grid; dense in the meadow, sparse under canopy, none in water/rock.</summary>
        public static List<Placement> Grass()
        {
            var l = new List<Placement>();
            const float step = 0.42f;
            int n = Mathf.CeilToInt((Half - 1f) / step);
            for (int j = -n; j <= n; j++)
            for (int i = -n; i <= n; i++)
            {
                float x = (i + H01(i, j, 21) - 0.5f) * step, z = (j + H01(i, j, 22) - 0.5f) * step;
                float w = 1f - Forest(x, z) * 0.85f;
                w *= 1f - Rock(x, z);
                if (StreamDist(x, z) < 1.9f) w = 0f;
                if (Height(x, z) < 1.8f) w = 0f;
                if (Vector2.Distance(new Vector2(x, z), Cabin) < 4.2f) w *= 0.15f;
                float patch = Fbm(x / 6f, z / 6f, 2) * 0.5f + 0.5f;
                if (H01(i, j, 23) > w * (0.45f + 0.75f * patch)) continue;
                l.Add(new Placement { Position = new Vector3(x, Height(x, z) - 0.02f, z), Yaw = H01(i, j, 24) * 360f, Scale = 0.7f + 0.6f * H01(i, j, 25) * (0.6f + patch), Variant = (int)(H01(i, j, 26) * 5f) });
            }
            return l;
        }

        /// <summary>Forest-floor and bank props: Kind 0 fern, 1 shrub, 2 moss rock, 3 small rock, 4 branches, 5 stump,
        /// 6 fallen trunk, 7 roots, 8 stream stone, 9 herb.</summary>
        public static List<Placement> Props()
        {
            var l = new List<Placement>();
            const float step = 2.1f;
            int n = Mathf.CeilToInt((Half - 2f) / step);
            for (int j = -n; j <= n; j++)
            for (int i = -n; i <= n; i++)
            {
                float x = (i + H01(i, j, 31) * 0.9f - 0.45f) * step, z = (j + H01(i, j, 32) * 0.9f - 0.45f) * step;
                float f = Forest(x, z), d = StreamDist(x, z), r = Rock(x, z);
                float u = H01(i, j, 33);
                int kind = -1;
                if (d < 1.4f && z > -45f) { if (u < 0.55f) kind = 8; }
                else if (d < 4.5f) { if (u < 0.22f) kind = 9; else if (u < 0.36f) kind = 0; else if (u < 0.46f) kind = 1; else if (u < 0.55f) kind = 3; }
                else if (r > 0.5f) { if (u < 0.3f) kind = 2; else if (u < 0.5f) kind = 3; }
                else if (f > 0.45f)
                {
                    if (u < 0.30f) kind = 0; else if (u < 0.37f) kind = 1; else if (u < 0.43f) kind = 4; else if (u < 0.47f) kind = 2;
                    else if (u < 0.49f) kind = 5; else if (u < 0.505f) kind = 6; else if (u < 0.53f) kind = 7; else if (u < 0.58f) kind = 9;
                }
                else if (u < 0.03f) kind = 3; else if (u < 0.05f) kind = 9;
                if (kind < 0) continue;
                if (Vector2.Distance(new Vector2(x, z), Cabin) < 4.5f) continue;
                if (Height(x, z) < 1.8f) continue;
                l.Add(new Placement { Position = new Vector3(x, Height(x, z), z), Yaw = H01(i, j, 34) * 360f, Scale = 0.8f + 0.5f * H01(i, j, 35), Kind = kind, Variant = (int)(H01(i, j, 36) * 16f) });
            }
            return l;
        }

        // ---------------------------------------------------------------- viewpoints (first-person eye height 1.7 m)
        public struct View { public string Name; public Vector3 Position; public float Yaw, Pitch; }

        public static Vector3 Eye(float x, float z) => new Vector3(x, Height(x, z) + 1.7f, z);

        public static View[] Views => new[]
        {
            new View { Name = "1_forest_interior", Position = Eye(-24f, 16f), Yaw = 35f, Pitch = 2f },
            new View { Name = "2_ground_closeup", Position = Eye(-14f, 6f), Yaw = 140f, Pitch = 38f },
            new View { Name = "3_canopy_sun", Position = Eye(-30f, 24f), Yaw = 200f, Pitch = 32f },
            new View { Name = "4_stream_rocks", Position = Eye(StreamX(-8f) + 3.2f, -8f), Yaw = 330f, Pitch = 16f },
            new View { Name = "5_meadow", Position = Eye(28f, -32f), Yaw = 310f, Pitch = 3f },
            new View { Name = "6_coast_distant", Position = Eye(12f, -47f), Yaw = 192f, Pitch = 1f },
        };

        /// <summary>Moving-camera path (walk through forest, along the stream, out to the meadow): position at t 0..1.</summary>
        public static void Path(float t, out Vector3 pos, out float yaw)
        {
            var pts = new[] { new Vector2(-30f, 30f), new Vector2(-20f, 14f), new Vector2(-8f, 2f), new Vector2(StreamX(-12f) + 3f, -12f), new Vector2(12f, -26f), new Vector2(30f, -36f) };
            float f = Mathf.Clamp01(t) * (pts.Length - 1);
            int k = Mathf.Min(pts.Length - 2, (int)f);
            float u = f - k;
            var p = Vector2.Lerp(pts[k], pts[k + 1], u);
            var dir = pts[k + 1] - pts[k];
            pos = Eye(p.x, p.y);
            yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        }
    }
}
