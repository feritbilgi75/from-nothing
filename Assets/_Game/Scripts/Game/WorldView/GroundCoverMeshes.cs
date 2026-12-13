using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Game
{
    /// <summary>
    /// Procedural ground-cover meshes built once at runtime (no assets): grass patches made of tapered, curved blade
    /// strips (opaque geometry), in several height classes with a cheaper far LOD each, plus pebbles and twigs.
    /// Vertex colour: r = height along blade, g = blade random, b = dryness bias, a = stiffness (see FN_Grass.shader).
    /// </summary>
    public static class GroundCoverMeshes
    {
        public enum Kind { Short = 0, Medium = 1, Tall = 2, Reed = 3 }
        public const int KindCount = 4;

        private static Mesh[] _lod0, _lod1;
        private static Mesh _pebble, _twig;

        public static Mesh Get(Kind k, bool far)
        {
            if (_lod0 == null) Build();
            return far ? _lod1[(int)k] : _lod0[(int)k];
        }

        public static Mesh Pebble { get { if (_pebble == null) _pebble = BuildPebble(); return _pebble; } }
        public static Mesh Twig { get { if (_twig == null) _twig = BuildTwig(); return _twig; } }

        private struct Spec { public int Blades; public float Radius, HMin, HMax, WMin, WMax, Curl, Dry; }

        private static Spec SpecFor(Kind k) => k switch
        {
            // Short sward incl. micro blades (3-8 cm) that hide the terrain texture between taller blades.
            Kind.Short => new Spec { Blades = 110, Radius = 0.7f, HMin = 0.05f, HMax = 0.22f, WMin = 0.016f, WMax = 0.028f, Curl = 0.3f, Dry = 0.45f },
            Kind.Medium => new Spec { Blades = 70, Radius = 0.6f, HMin = 0.14f, HMax = 0.38f, WMin = 0.018f, WMax = 0.032f, Curl = 0.38f, Dry = 0.5f },
            Kind.Tall => new Spec { Blades = 44, Radius = 0.5f, HMin = 0.32f, HMax = 0.72f, WMin = 0.02f, WMax = 0.035f, Curl = 0.45f, Dry = 0.62f },
            _ => new Spec { Blades = 22, Radius = 0.3f, HMin = 0.7f, HMax = 1.3f, WMin = 0.02f, WMax = 0.03f, Curl = 0.12f, Dry = 0.3f },
        };

        private static void Build()
        {
            _lod0 = new Mesh[KindCount]; _lod1 = new Mesh[KindCount];
            for (int k = 0; k < KindCount; k++)
            {
                var s = SpecFor((Kind)k);
                _lod0[k] = BuildPatch(s, 1f, 1f, 2, 7919 + k * 31, $"Grass_{(Kind)k}_LOD0");
                // Far LOD: 30 % of the blades, 1.8x wider, single segment: similar coverage, ~18 % of the triangles.
                _lod1[k] = BuildPatch(s, 0.3f, 1.8f, 1, 7919 + k * 31, $"Grass_{(Kind)k}_LOD1");
            }
        }

        private static Mesh BuildPatch(Spec s, float bladeFraction, float widthMul, int segments, int seed, string name)
        {
            var r = new System.Random(seed);
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            int blades = Mathf.Max(4, Mathf.RoundToInt(s.Blades * bladeFraction));
            for (int b = 0; b < blades; b++)
            {
                // Denser toward the centre, a few outliers: patches merge into a continuous sward when instanced.
                float rad = s.Radius * Mathf.Sqrt((float)r.NextDouble());
                float ang = R(0, Mathf.PI * 2f);
                var root = new Vector3(Mathf.Cos(ang) * rad, 0, Mathf.Sin(ang) * rad);
                float h = Mathf.Lerp(s.HMin, s.HMax, Mathf.Pow((float)r.NextDouble(), 0.8f));
                float w = R(s.WMin, s.WMax) * widthMul;
                float facing = R(0, Mathf.PI * 2f);
                var side = new Vector3(Mathf.Cos(facing), 0, Mathf.Sin(facing));
                var bendDir = Vector3.Cross(side, Vector3.up).normalized * (r.NextDouble() < 0.5 ? -1 : 1);
                bendDir = (bendDir + root.normalized * 0.6f).normalized; // lean outward
                float curl = s.Curl * R(0.5f, 1.3f);
                float rnd = (float)r.NextDouble(), dryBias = Mathf.Clamp01(s.Dry + R(-0.3f, 0.3f)), stiff = R(0.3f, 1f);
                int baseIdx = v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float f = i / (float)segments;
                    var p = root + Vector3.up * (h * f) + bendDir * (curl * h * f * f);
                    float width = w * (1f - f * 0.85f);
                    var nrm = Vector3.Cross(side, (bendDir * curl * 2f * f + Vector3.up).normalized).normalized;
                    var col = new Color(f, rnd, dryBias, stiff);
                    v.Add(p - side * width); n.Add(nrm); c.Add(col);
                    v.Add(p + side * width); n.Add(nrm); c.Add(col);
                }
                // tip
                var tip = root + Vector3.up * (h * 1.08f) + bendDir * (curl * h * 1.15f);
                v.Add(tip); n.Add(Vector3.Cross(side, (bendDir * curl * 2f + Vector3.up).normalized).normalized); c.Add(new Color(1f, rnd, dryBias, stiff));
                for (int i = 0; i < segments; i++)
                {
                    int a = baseIdx + i * 2;
                    t.Add(a); t.Add(a + 2); t.Add(a + 1);
                    t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
                }
                int last = baseIdx + segments * 2;
                t.Add(last); t.Add(v.Count - 1); t.Add(last + 1);
            }
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            var bb = m.bounds; bb.Expand(new Vector3(0.6f, 0.2f, 0.6f)); m.bounds = bb; // wind displacement
            return m;
        }

        /// <summary>Small flattened low-poly stone (~10 cm), random-ish shape baked in (rotation varies per instance).</summary>
        private static Mesh BuildPebble()
        {
            var r = new System.Random(4242);
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i].normalized * (1f + ((float)r.NextDouble() - 0.5f) * 0.35f);
                v[i] = new Vector3(p.x * 0.06f, p.y * 0.032f + 0.012f, p.z * 0.045f);
            }
            // flat-shaded
            var fv = new List<Vector3>(); var ft = new List<int>(); var fuv = new List<Vector2>();
            for (int i = 0; i < f.Length; i += 3)
            {
                fv.Add(v[f[i]]); fv.Add(v[f[i + 1]]); fv.Add(v[f[i + 2]]);
                for (int k = 0; k < 3; k++) { ft.Add(fv.Count - 3 + k); fuv.Add(new Vector2(fv[fv.Count - 3 + k].x * 8f, fv[fv.Count - 3 + k].z * 8f)); }
            }
            var m = new Mesh { name = "Pebble" };
            m.SetVertices(fv); m.SetTriangles(ft, 0); m.SetUVs(0, fuv);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Fallen twig: a bent 5-sided tube (~0.7 m) with two side shoots.</summary>
        private static Mesh BuildTwig()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Tube(Vector3 a, Vector3 b, float r0, float r1)
            {
                var d = (b - a).normalized;
                var s = Vector3.Cross(d, Vector3.up).normalized; if (s.sqrMagnitude < 0.01f) s = Vector3.right;
                var u = Vector3.Cross(s, d);
                int start = v.Count;
                for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i <= 5; i++)
                {
                    float ang = i / 5f * Mathf.PI * 2f;
                    var o = (s * Mathf.Cos(ang) + u * Mathf.Sin(ang)) * (ring == 0 ? r0 : r1);
                    v.Add((ring == 0 ? a : b) + o); uv.Add(new Vector2(i / 5f, ring * (b - a).magnitude * 4f));
                }
                for (int i = 0; i < 5; i++)
                {
                    int p0 = start + i, p1 = start + i + 1, q0 = start + 6 + i, q1 = start + 7 + i;
                    t.Add(p0); t.Add(q0); t.Add(p1); t.Add(p1); t.Add(q0); t.Add(q1);
                }
            }
            var p0 = new Vector3(-0.35f, 0.02f, 0); var p1 = new Vector3(0f, 0.035f, 0.04f); var p2 = new Vector3(0.38f, 0.02f, -0.02f);
            Tube(p0, p1, 0.016f, 0.013f); Tube(p1, p2, 0.013f, 0.007f);
            Tube(new Vector3(-0.1f, 0.03f, 0.02f), new Vector3(0.02f, 0.05f, 0.2f), 0.008f, 0.004f);
            Tube(new Vector3(0.15f, 0.03f, 0.02f), new Vector3(0.25f, 0.04f, -0.16f), 0.007f, 0.003f);
            var m = new Mesh { name = "Twig" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>C# port of FN_GroundCover.hlsl (same hash and interpolation) so grass placement and the terrain's
    /// bare-soil patches agree.</summary>
    public static class GroundCoverField
    {
        private static float Frac(float x) => x - Mathf.Floor(x);

        public static float Hash(float px, float py)
        {
            float x = Frac(px * 0.1031f), y = Frac(py * 0.1031f), z = Frac(px * 0.1031f);
            float d = x * (y + 33.33f) + y * (z + 33.33f) + z * (x + 33.33f);
            x += d; y += d; z += d;
            return Frac((x + y) * z);
        }

        public static float Noise(float px, float py)
        {
            float ix = Mathf.Floor(px), iy = Mathf.Floor(py), fx = px - ix, fy = py - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        /// <summary>0 = bare soil patch, 1 = thick sward (matches FN_GrassCover).</summary>
        public static float Cover(float x, float z)
        {
            float n = Noise(x / 23f + 17.3f, z / 23f + 5.1f) * 0.7f + Noise(x / 7f + 3.7f, z / 7f + 41.9f) * 0.3f;
            float t = Mathf.Clamp01((n - 0.28f) / (0.5f - 0.28f));
            return t * t * (3f - 2f * t);
        }
    }
}
