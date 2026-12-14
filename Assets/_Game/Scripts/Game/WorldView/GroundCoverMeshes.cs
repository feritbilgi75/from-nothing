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
        private static Mesh _mushroom;
        private static Material[] _mushroomMats;
        /// <summary>Small woodland mushroom (stem submesh 0, cap submesh 1), ~8 cm.</summary>
        public static Mesh Mushroom { get { if (_mushroom == null) _mushroom = BuildMushroom(); return _mushroom; } }
        public static Material[] MushroomMaterials
        {
            get
            {
                if (_mushroomMats != null) return _mushroomMats;
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) return null;
                var stem = new Material(sh) { name = "M_MushroomStem", enableInstancing = true };
                stem.SetColor("_BaseColor", new Color(0.78f, 0.74f, 0.66f)); stem.SetFloat("_Smoothness", 0.25f);
                var cap = new Material(sh) { name = "M_MushroomCap", enableInstancing = true };
                cap.SetColor("_BaseColor", new Color(0.42f, 0.27f, 0.16f)); cap.SetFloat("_Smoothness", 0.45f);
                return _mushroomMats = new[] { stem, cap };
            }
        }

        private static Mesh BuildMushroom()
        {
            var v = new List<Vector3>(); var t0 = new List<int>(); var t1 = new List<int>();
            const int S = 8;
            // stem: tapered tube 0..0.06 m
            for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i <= S; i++)
            {
                float a = i / (float)S * Mathf.PI * 2f, r = ring == 0 ? 0.011f : 0.008f;
                v.Add(new Vector3(Mathf.Cos(a) * r, ring * 0.06f, Mathf.Sin(a) * r));
            }
            for (int i = 0; i < S; i++) { int a = i, b = i + 1, c = i + S + 1, d = i + S + 2; t0.AddRange(new[] { a, c, b, b, c, d }); }
            // cap: shallow dome (radius 3.5 cm) + underside
            int baseCap = v.Count;
            const int RINGS = 4;
            for (int ring = 0; ring <= RINGS; ring++)
            {
                float f = ring / (float)RINGS;
                float rr = 0.035f * Mathf.Sin(f * Mathf.PI * 0.5f);
                float y = 0.06f + 0.022f * Mathf.Cos(f * Mathf.PI * 0.5f) - 0.006f;
                for (int i = 0; i <= S; i++) { float a = i / (float)S * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr)); }
            }
            for (int ring = 0; ring < RINGS; ring++)
            for (int i = 0; i < S; i++)
            {
                int a = baseCap + ring * (S + 1) + i, b = a + 1, c = a + S + 1, d = c + 1;
                t1.AddRange(new[] { a, b, c, b, d, c });
            }
            int under = v.Count; v.Add(new Vector3(0, 0.05f, 0));
            int rim = baseCap + RINGS * (S + 1);
            for (int i = 0; i < S; i++) t0.AddRange(new[] { under, rim + i, rim + i + 1 });
            var m = new Mesh { name = "Mushroom", subMeshCount = 2 };
            m.SetVertices(v); m.SetTriangles(t0, 0); m.SetTriangles(t1, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
        public static Mesh Twig { get { if (_twig == null) _twig = BuildTwig(); return _twig; } }

        private struct Spec { public int Blades; public float Radius, HMin, HMax, WMin, WMax, Curl, Dry, Twist; }

        // Grass 4.0: natural blade widths (4-10 mm), more blades, curved, twisted, tapered, species-like proportions.
        private static Spec SpecFor(Kind k) => k switch
        {
            // Short sward: fine meadow grass incl. 3-8 cm micro blades.
            Kind.Short => new Spec { Blades = 150, Radius = 0.62f, HMin = 0.04f, HMax = 0.2f, WMin = 0.004f, WMax = 0.008f, Curl = 0.35f, Dry = 0.45f, Twist = 0.6f },
            // Medium: broader leaves (like cocksfoot / ryegrass).
            Kind.Medium => new Spec { Blades = 95, Radius = 0.55f, HMin = 0.14f, HMax = 0.36f, WMin = 0.005f, WMax = 0.01f, Curl = 0.45f, Dry = 0.5f, Twist = 0.8f },
            // Tall: long arching leaves.
            Kind.Tall => new Spec { Blades = 60, Radius = 0.45f, HMin = 0.3f, HMax = 0.7f, WMin = 0.006f, WMax = 0.011f, Curl = 0.55f, Dry = 0.62f, Twist = 1.0f },
            // Reeds: straight, stiff, wider.
            _ => new Spec { Blades = 26, Radius = 0.3f, HMin = 0.7f, HMax = 1.3f, WMin = 0.009f, WMax = 0.015f, Curl = 0.12f, Dry = 0.3f, Twist = 0.3f },
        };

        /// <summary>Fundamental Realism: photographic grass-clump cards (Poly Haven grass_medium_01 atlas) instead of
        /// procedural blades. Same patch radius/heights per kind, so placement density and suppression are unchanged.</summary>
        public static bool PhotoCards = true;

        // Clump billboards in the atlas (pixel rects in a 1024 image, top-left origin).
        private static readonly RectInt[] Clumps =
        {
            new RectInt(200, 765, 270, 127), new RectInt(602, 778, 236, 107), new RectInt(22, 898, 176, 102),
            new RectInt(248, 908, 260, 92), new RectInt(592, 888, 206, 112),
        };

        private static void Build()
        {
            _lod0 = new Mesh[KindCount]; _lod1 = new Mesh[KindCount];
            if (PhotoCards)
            {
                for (int k = 0; k < KindCount; k++)
                {
                    var s = SpecFor((Kind)k);
                    _lod0[k] = BuildCards(s, k, 5, 3, $"GrassCards_{(Kind)k}_LOD0");
                    _lod1[k] = BuildCards(s, k, 3, 2, $"GrassCards_{(Kind)k}_LOD1");
                }
                return;
            }
            for (int k = 0; k < KindCount; k++)
            {
                var s = SpecFor((Kind)k);
                _lod0[k] = BuildPatch(s, 1f, 1f, 3, 7919 + k * 31, $"Grass_{(Kind)k}_LOD0");
                // Mid/far LOD: 45 % of the blades, 2.8x wider, one segment (sub-pixel blades would only shimmer;
                // wider blades keep the sward's coverage at distance).
                _lod1[k] = BuildPatch(s, 0.45f, 2.8f, 1, 7919 + k * 31, $"Grass_{(Kind)k}_LOD1");
            }
        }

        /// <summary>A patch of photographic clumps: each clump is 'planes' vertical cards crossing at equal angles,
        /// normals bent toward up (the sward shades like a canopy), colour.r = wind phase, colour.g = 1 (no crown AO).</summary>
        private static Mesh BuildCards(Spec s, int kind, int clumps, int planes, string name)
        {
            var r = new System.Random(4211 + kind * 97);
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var uv = new List<Vector2>();
            float hScale = kind == (int)Kind.Reed ? 1.25f : 1f;
            for (int q = 0; q < clumps; q++)
            {
                var rect = Clumps[(kind * 2 + q * 3) % Clumps.Length];
                float h = R(Mathf.Max(0.16f, s.HMin), Mathf.Max(0.22f, s.HMax)) * 1.15f * hScale;
                float w = h * rect.width / rect.height * (kind == (int)Kind.Reed ? 0.55f : 1f);
                float rad = s.Radius * 0.95f * Mathf.Sqrt((float)r.NextDouble());
                float ang = R(0, Mathf.PI * 2f);
                var centre = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                float rot = R(0, Mathf.PI);
                float u0 = rect.x / 1024f, u1 = (rect.x + rect.width) / 1024f, vb = 1f - (rect.y + rect.height) / 1024f, vt = 1f - rect.y / 1024f;
                float phase = (float)r.NextDouble();
                for (int p = 0; p < planes; p++)
                {
                    float a = rot + p * Mathf.PI / planes;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (w * 0.5f);
                    var face = Vector3.Cross(dir.normalized, Vector3.up);
                    var nn = (face * 0.35f + Vector3.up).normalized;
                    int b0 = v.Count;
                    v.Add(centre - dir + Vector3.down * 0.03f); v.Add(centre + dir + Vector3.down * 0.03f); v.Add(centre + dir + Vector3.up * h); v.Add(centre - dir + Vector3.up * h);
                    for (int i = 0; i < 4; i++) n.Add(nn);
                    uv.Add(new Vector2(u0, vb)); uv.Add(new Vector2(u1, vb)); uv.Add(new Vector2(u1, vt)); uv.Add(new Vector2(u0, vt));
                    c.Add(new Color(phase, 1f, 0.5f, 1f)); c.Add(new Color(phase, 1f, 0.5f, 1f)); c.Add(new Color(phase, 1f, 0.5f, 1f)); c.Add(new Color(phase, 1f, 0.5f, 1f));
                    t.Add(b0); t.Add(b0 + 2); t.Add(b0 + 1); t.Add(b0); t.Add(b0 + 3); t.Add(b0 + 2);
                }
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildPatch(Spec s, float bladeFraction, float widthMul, int segments, int seed, string name)
        {
            var r = new System.Random(seed);
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            var uv = new List<Vector2>(); var tg = new List<Vector4>();
            int blades = Mathf.Max(4, Mathf.RoundToInt(s.Blades * bladeFraction));
            for (int b = 0; b < blades; b++)
            {
                // Uniform-in-area roots: overlapping patches form a continuous sward.
                float rad = s.Radius * Mathf.Sqrt((float)r.NextDouble());
                float ang = R(0, Mathf.PI * 2f);
                var root = new Vector3(Mathf.Cos(ang) * rad, 0, Mathf.Sin(ang) * rad);
                float h = Mathf.Lerp(s.HMin, s.HMax, Mathf.Pow((float)r.NextDouble(), 0.9f));
                float w = R(s.WMin, s.WMax) * widthMul;
                float facing = R(0, Mathf.PI * 2f);
                // Lean: mostly outward from the tuft centre, random strength; tall blades arch more.
                var outward = rad > 0.01f ? root / rad : new Vector3(Mathf.Cos(facing), 0, Mathf.Sin(facing));
                var leanDir = (outward * 0.7f + new Vector3(Mathf.Cos(facing), 0, Mathf.Sin(facing)) * 0.5f).normalized;
                float curl = s.Curl * R(0.4f, 1.4f);
                float twist = s.Twist * R(-1f, 1f);
                float rnd = (float)r.NextDouble(), dryBias = Mathf.Clamp01(s.Dry + R(-0.3f, 0.3f)), stiff = R(0.3f, 1f);
                float bulge = R(0.2f, 0.45f);
                int baseIdx = v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float f = i / (float)segments;
                    // Arching centre line: rises, then bends over (quadratic lean grows with height).
                    var p = root + Vector3.up * (h * (f - curl * 0.35f * f * f)) + leanDir * (curl * h * f * f);
                    var tangentUp = (Vector3.up * (1f - curl * 0.7f * f) + leanDir * (2f * curl * f)).normalized;
                    float yaw = facing + twist * f;
                    var side = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                    side = (side - tangentUp * Vector3.Dot(side, tangentUp)).normalized;
                    // Irregular width: widest around 20-45 % of the length, tapering to a fine tip.
                    float profile = Mathf.Sin(Mathf.Clamp01(f / (bulge * 2f)) * Mathf.PI * 0.5f) * (1f - Mathf.Pow(f, 1.6f) * 0.85f);
                    float width = w * Mathf.Max(0.25f, profile);
                    var nrm = Vector3.Cross(side, tangentUp).normalized;
                    var col = new Color(f, rnd, dryBias, stiff);
                    v.Add(p - side * width); n.Add(nrm); c.Add(col); uv.Add(new Vector2(0, f)); tg.Add(new Vector4(side.x, side.y, side.z, 1));
                    v.Add(p + side * width); n.Add(nrm); c.Add(col); uv.Add(new Vector2(1, f)); tg.Add(new Vector4(side.x, side.y, side.z, 1));
                }
                // Pointed tip.
                {
                    float f = 1.06f;
                    var tip = root + Vector3.up * (h * (f - curl * 0.35f * f * f)) + leanDir * (curl * h * f * f);
                    var tu = (Vector3.up * (1f - curl * 0.7f) + leanDir * (2f * curl)).normalized;
                    var side = new Vector3(Mathf.Cos(facing + twist), 0, Mathf.Sin(facing + twist));
                    v.Add(tip); n.Add(Vector3.Cross(side, tu).normalized); c.Add(new Color(1f, rnd, dryBias, stiff)); uv.Add(new Vector2(0.5f, 1f)); tg.Add(new Vector4(side.x, side.y, side.z, 1));
                }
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
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetTangents(tg); m.SetTriangles(t, 0);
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
