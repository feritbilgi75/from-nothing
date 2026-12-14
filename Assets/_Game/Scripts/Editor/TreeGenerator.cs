using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Procedural stylized-realism trees built entirely in the editor (no Blender). Geometry: tapered bark tubes with
    /// real-world UVs + alpha-clipped foliage cards with crown-shaped normals. Textures: CC0 Poly Haven bark / leaf /
    /// twig maps (Tools/AssetPipeline, --model-textures) composited here into leaf-cluster, fir-twig and palm-frond
    /// cards. Output: mesh assets in Art/Generated/Trees, materials in Art/Materials/Vegetation. Deterministic: each
    /// variant is seeded by species + index. Budget ≈ 600–1 600 triangles per tree.
    /// </summary>
    public static class TreeGenerator
    {
        public const string MT = "Assets/ThirdParty/PolyHaven/ModelTextures";
        public const string OutTex = "Assets/_Game/Art/Generated/Textures";
        public const string OutMesh = "Assets/_Game/Art/Generated/Trees";
        public const string OutMat = "Assets/_Game/Art/Materials/Vegetation";

        public enum Species { Broadleaf, Birch, Pine, Palm, Stump, Grass, Fern, Bush, BerryBush, BerryBushPicked, Flower }

        public static bool IsPlant(Species s) => s >= Species.Grass;

        // ------------------------------------------------------------------ public entry points

        /// <summary>Opaque canopy material for far impostors (no alpha: no overdraw), tinted per species.</summary>
        public static Material FarCanopyMaterial(Species s)
        {
            string path = $"{OutMat}/M_FarCanopy_{s}.mat";
            var sh = Shader.Find("FromNothing/StylizedLit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            var c = s == Species.Pine ? new Color(0.11f, 0.19f, 0.09f) : s == Species.Birch ? new Color(0.24f, 0.32f, 0.12f) : s == Species.Palm ? new Color(0.22f, 0.3f, 0.12f) : new Color(0.17f, 0.27f, 0.1f);
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_WrapLighting")) m.SetFloat("_WrapLighting", 0.6f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Age / shape profile per variant (AF6): 0-4 mature (original), 5 old (thick, wide, broken limbs),
        /// 6 young (slender, small crown), 7 leaning / curved trunk. Gameplay (ids, yields) never depends on the mesh.</summary>
        private struct Shape { public float Height, Girth, Crown, Lean, Curve; public int ExtraLimbs; public bool Broken; }
        private static Shape _shape = Default;
        private static readonly Shape Default = new Shape { Height = 1, Girth = 1, Crown = 1, Lean = 1, Curve = 1 };
        public const int VariantsWithAge = 8;
        private static Shape ShapeFor(int variant) => variant switch
        {
            5 => new Shape { Height = 1.12f, Girth = 1.55f, Crown = 1.25f, Lean = 1.2f, Curve = 1.6f, ExtraLimbs = 2, Broken = true },
            6 => new Shape { Height = 0.62f, Girth = 0.55f, Crown = 0.68f, Lean = 0.6f, Curve = 0.8f, ExtraLimbs = -2 },
            7 => new Shape { Height = 0.95f, Girth = 1.05f, Crown = 0.95f, Lean = 3.2f, Curve = 3.0f },
            _ => Default,
        };

        public static (Mesh mesh, Material[] mats) Tree(Species s, int variant, int lod = 0)
        {
            EnsureAssets();
            _shape = (s == Species.Broadleaf || s == Species.Birch || s == Species.Pine) ? ShapeFor(variant) : Default;
            var rng = new System.Random(1000 * (int)s + variant * 7919 + 17);
            var b = new TreeMesh { Lod = lod };
            switch (s)
            {
                case Species.Broadleaf: Broadleaf(b, rng, false); break;
                case Species.Birch: Broadleaf(b, rng, true); break;
                case Species.Pine: Pine(b, rng); break;
                case Species.Palm: Palm(b, rng); break;
                case Species.Stump: Stump(b, rng, variant); break;
                case Species.Grass: GrassTuft(b, rng, variant); break;
                case Species.Fern: Fern(b, rng); break;
                case Species.Bush: case Species.BerryBush: case Species.BerryBushPicked: Bush(b, rng, variant); break;
                case Species.Flower: FlowerTuft(b, rng, variant); break;
            }
            if (lod == 2) b.CanopyHull(variant * 131 + (int)s);
            string meshName = lod == 0 ? $"Tree_{s}_{variant + 1}" : $"Tree_{s}_{variant + 1}_LOD{lod}";
            var mesh = b.Build(meshName);
            EnsureDir(OutMesh);
            string path = $"{OutMesh}/{meshName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, path);
            if (IsPlant(s))
            {
                var pm = s == Species.Grass ? _grass : s == Species.Fern ? _fern : s == Species.Flower ? _flower : s == Species.BerryBush ? _berryLeaves : _bushLeaves;
                return (mesh, new[] { pm });
            }
            Material bark = s == Species.Birch ? _barkBirch : s == Species.Pine ? _barkPine : s == Species.Stump ? (variant == 1 ? _barkPine : _barkBroad) : s == Species.Palm ? _barkPalm : _barkBroad;
            Material leaves = s == Species.Birch ? _leavesBirch : s == Species.Pine ? _needles : s == Species.Palm ? _palm : s == Species.Stump ? _stumpTop : _leavesBroad;
            return (mesh, new[] { bark, leaves });
        }

        // ------------------------------------------------------------------ species

        private static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        private static void Broadleaf(TreeMesh m, System.Random r, bool birch)
        {
            float height = (birch ? R(r, 9f, 12f) : R(r, 7f, 9.5f)) * _shape.Height;
            float baseR = (birch ? R(r, 0.15f, 0.19f) : R(r, 0.24f, 0.32f)) * _shape.Girth;
            float lean = R(r, 0f, 360f);
            var lean2 = Quaternion.Euler(0, lean, 0) * new Vector3(R(r, 0.05f, 0.18f) * _shape.Lean, 0, 0);
            // trunk polyline with gentle curvature
            var trunk = new List<Vector3>(); var radii = new List<float>();
            int segs = 8;
            float split = birch ? 0.55f : R(r, 0.42f, 0.55f);
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float y = t * height * (birch ? 0.92f : split + 0.12f);
                var p = new Vector3(0, y, 0) + lean2 * (t * t * height * 0.35f);
                p += new Vector3(Mathf.Sin(t * 5.1f + lean) * 0.08f, 0, Mathf.Cos(t * 4.3f + lean) * 0.08f) * t * _shape.Curve;
                trunk.Add(p);
                float flare = 1f + Mathf.Pow(1f - Mathf.Clamp01(t * 6f), 2f) * 0.45f;
                radii.Add(Mathf.Lerp(baseR, baseR * (birch ? 0.35f : 0.55f), t) * flare);
            }
            m.Tube(trunk, radii, birch ? 7 : 9, birch ? 0.6f : 1.1f, 1.4f);
            Vector3 crown = new Vector3(trunk[segs].x, height * (birch ? 0.66f : 0.68f), trunk[segs].z);
            float crownR = (birch ? height * 0.22f : height * 0.36f) * _shape.Crown;

            int limbs = Mathf.Max(3, (birch ? r.Next(7, 10) : r.Next(5, 8)) + _shape.ExtraLimbs);
            for (int i = 0; i < limbs; i++)
            {
                float t0 = birch ? R(r, 0.35f, 0.9f) : R(r, 0.65f, 1f);
                int idx = Mathf.Clamp(Mathf.RoundToInt(t0 * segs), 1, segs);
                Vector3 start = trunk[idx];
                float az = (i + R(r, -0.3f, 0.3f)) / limbs * 360f + lean;
                float up = birch ? R(r, 35f, 60f) : R(r, 30f, 62f);
                var dir = Quaternion.Euler(-up, az, 0) * Vector3.forward;
                float len = birch ? R(r, 1.4f, 2.6f) * (1.1f - t0 * 0.5f) : R(r, 2.4f, 3.6f);
                float rr = radii[idx] * (birch ? 0.45f : 0.62f);
                var limb = Branch(m, r, start, dir, len, rr, birch ? 4 : 6, birch ? -0.25f : 0.08f);
                // sub branches + foliage
                int subs = birch ? 2 : r.Next(2, 4);
                for (int k = 0; k < subs; k++)
                {
                    float st = R(r, 0.45f, 0.85f);
                    Vector3 sp = Vector3.Lerp(limb.start, limb.end, st);
                    var sdir = Quaternion.AngleAxis(R(r, -55f, 55f), Vector3.up) * Quaternion.AngleAxis(R(r, -25f, 25f), Vector3.Cross(limb.dir, Vector3.up).normalized) * limb.dir;
                    var sub = Branch(m, r, sp, sdir, len * R(r, 0.45f, 0.65f), rr * 0.5f, 4, birch ? -0.35f : 0.05f);
                    // Third order: short twigs carrying small leaf clusters (natural, broken-up crown edge).
                    int twigs = birch ? 3 : 4;
                    for (int q = 0; q < twigs; q++)
                    {
                        Vector3 tp = Vector3.Lerp(sub.start, sub.end, R(r, 0.3f, 1f));
                        var tdir = (Quaternion.AngleAxis(R(r, -70f, 70f), Vector3.up) * sub.dir + Vector3.up * R(r, -0.1f, 0.5f)).normalized;
                        var tw = Branch(m, r, tp, tdir, len * R(r, 0.18f, 0.3f), rr * 0.22f, 3, birch ? -0.5f : 0.1f, 2);
                        Clump(m, r, tw.end, crown, crownR, birch ? R(r, 0.7f, 0.95f) : R(r, 0.95f, 1.3f), birch);
                        Clump(m, r, Vector3.Lerp(tw.start, tw.end, 0.5f), crown, crownR, birch ? R(r, 0.6f, 0.85f) : R(r, 0.85f, 1.15f), birch);
                    }
                    Clump(m, r, sub.end, crown, crownR, birch ? R(r, 0.8f, 1.05f) : R(r, 1.1f, 1.45f), birch);
                    Clump(m, r, Vector3.Lerp(sub.start, sub.end, 0.5f), crown, crownR, birch ? R(r, 0.7f, 0.95f) : R(r, 1.0f, 1.3f), birch);
                }
                Clump(m, r, limb.end, crown, crownR, birch ? R(r, 0.85f, 1.1f) : R(r, 1.2f, 1.5f), birch);
                Clump(m, r, Vector3.Lerp(limb.start, limb.end, 0.6f), crown, crownR, birch ? R(r, 0.75f, 1.0f) : R(r, 1.05f, 1.35f), birch);
                Clump(m, r, Vector3.Lerp(limb.start, limb.end, 0.85f) + Vector3.up * 0.4f, crown, crownR, birch ? R(r, 0.75f, 1.0f) : R(r, 1.05f, 1.35f), birch);
            }
            // Old trees: a few broken, leafless limb stubs low on the trunk (deadwood character).
            if (_shape.Broken)
                for (int k = 0; k < 3; k++)
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(R(r, 0.25f, 0.55f) * segs), 1, segs - 1);
                    var dir = Quaternion.Euler(-R(r, 5f, 35f), R(r, 0f, 360f), 0) * Vector3.forward;
                    Branch(m, r, trunk[idx], dir, R(r, 0.5f, 1.1f), radii[idx] * 0.35f, 5, -0.1f, 2);
                }
            // fill the crown top / centre with many small clusters (gaps between them let light and sky through)
            int fill = birch ? 22 : 34;
            for (int i = 0; i < fill; i++)
            {
                var p = crown + Vector3.Scale(Random3(r), new Vector3(crownR * 0.75f, crownR * (birch ? 1.25f : 0.62f), crownR * 0.75f)) + Vector3.up * crownR * 0.25f;
                Clump(m, r, p, crown, crownR, birch ? R(r, 0.75f, 1.0f) : R(r, 1.05f, 1.4f), birch);
            }
        }

        private static Vector3 Random3(System.Random r)
        {
            Vector3 v;
            do v = new Vector3(R(r, -1, 1), R(r, -1, 1), R(r, -1, 1)); while (v.sqrMagnitude > 1f);
            return v;
        }

        private struct Seg { public Vector3 start, end, dir; }

        /// <summary>Bendy tapered branch; gravity &lt; 0 droops, &gt; 0 curls upward.</summary>
        private static Seg Branch(TreeMesh m, System.Random r, Vector3 start, Vector3 dir, float len, float radius, int sides, float gravity, int n = 4)
        {
            var pts = new List<Vector3> { start }; var rad = new List<float> { radius };
            Vector3 p = start, d = dir.normalized;
            for (int i = 1; i <= n; i++)
            {
                d = (d + Vector3.up * gravity * 0.35f + new Vector3(R(r, -0.12f, 0.12f), R(r, -0.08f, 0.08f), R(r, -0.12f, 0.12f))).normalized;
                p += d * (len / n);
                pts.Add(p); rad.Add(Mathf.Lerp(radius, radius * 0.25f, i / (float)n));
            }
            m.Tube(pts, rad, sides, 0.5f, 1.2f);
            return new Seg { start = start, end = p, dir = (p - start).normalized };
        }

        /// <summary>Three crossed leaf-cluster cards around a point.</summary>
        private static void Clump(TreeMesh m, System.Random r, Vector3 c, Vector3 crown, float crownR, float size, bool birch)
        {
            for (int k = 0; k < 3; k++)
            {
                var rot = Quaternion.Euler(R(r, -60f, 60f), R(r, 0f, 360f), R(r, -40f, 40f));
                var right = rot * Vector3.right; var upv = rot * Vector3.up;
                if (k == 2) { right = rot * Vector3.right; upv = rot * Vector3.forward; } // one roughly horizontal card
                float s = size * R(r, 0.85f, 1.15f);
                var rect = LeafRects[r.Next(LeafRects.Length)];
                m.Card(c + Random3(r) * size * 0.15f, right, upv, s, s, rect, crown, crownR, (float)r.NextDouble(), (float)r.NextDouble());
            }
        }

        private static void Pine(TreeMesh m, System.Random r)
        {
            float height = R(r, 10f, 14f) * _shape.Height;
            float baseR = R(r, 0.24f, 0.33f) * _shape.Girth;
            var trunk = new List<Vector3>(); var radii = new List<float>();
            int segs = 10;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                trunk.Add(new Vector3(Mathf.Sin(t * 3.7f) * 0.05f * _shape.Curve + t * t * (_shape.Lean - 1f) * 0.12f * height * 0.1f, t * height, Mathf.Cos(t * 2.9f) * 0.05f * _shape.Curve));
                float flare = 1f + Mathf.Pow(1f - Mathf.Clamp01(t * 8f), 2f) * 0.5f;
                radii.Add(Mathf.Lerp(baseR, 0.03f, t) * flare);
            }
            m.Tube(trunk, radii, 9, 1.1f, 1.6f);
            Vector3 crown = new Vector3(0, height * 0.6f, 0);
            float crownR = height * 0.32f;
            float yStart = height * R(r, 0.22f, 0.32f);
            float baseLen = R(r, 2.6f, 3.4f);
            float y = yStart; int whorl = 0;
            while (y < height - 0.6f)
            {
                float t = (y - yStart) / (height - yStart);
                int count = r.Next(5, 8);
                float phase = R(r, 0f, 360f);
                for (int i = 0; i < count; i++)
                {
                    float az = phase + i * 360f / count + R(r, -12f, 12f);
                    float len = Mathf.Lerp(baseLen, 0.6f, Mathf.Pow(t, 0.9f)) * R(r, 0.85f, 1.1f);
                    var dir = Quaternion.Euler(R(r, -8f, 12f) + t * -18f, az, 0) * Vector3.forward; // droop lower, lift upper
                    var tp = trunk[Mathf.Clamp(Mathf.RoundToInt(y / height * segs), 0, segs)]; var start = new Vector3(tp.x, y, tp.z);
                    var br = Branch(m, r, start, dir, len, Mathf.Lerp(0.06f, 0.02f, t), 3, -0.18f, 2);
                    // sprig cards along the branch, pointing outward
                    int cards = Mathf.Max(2, Mathf.RoundToInt(len / 0.4f));
                    for (int c = 0; c < cards; c++)
                    {
                        float ct = (c + 0.6f) / cards;
                        var pos = Vector3.Lerp(br.start, br.end, ct);
                        var outDir = br.dir;
                        var side = Vector3.Cross(Vector3.up, outDir).normalized;
                        var tilt = Quaternion.AngleAxis(R(r, -25f, 25f), outDir);
                        float s = Mathf.Lerp(1.55f, 0.85f, t) * R(r, 0.85f, 1.15f);
                        var rect = FirRects[r.Next(FirRects.Length)];
                        m.Card(pos + outDir * s * 0.15f, tilt * side, outDir, s * 1.2f, s * 1.1f, rect, crown, crownR, (float)r.NextDouble(), (float)r.NextDouble(), bottomAnchored: true);
                        // crossed, steeper second card for volume
                        var tilt2 = Quaternion.AngleAxis(R(r, 55f, 80f), outDir);
                        m.Card(pos, tilt2 * side, outDir, s, s, FirRects[r.Next(FirRects.Length)], crown, crownR, (float)r.NextDouble(), (float)r.NextDouble(), bottomAnchored: true);
                    }
                }
                y += R(r, 0.5f, 0.75f) * Mathf.Lerp(1f, 0.75f, t);
                whorl++;
            }
            // leader at the top
            var top = new Vector3(0, height - 0.9f, 0);
            for (int k = 0; k < 3; k++)
            {
                var side = Quaternion.Euler(0, k * 60f, 0) * Vector3.right;
                m.Card(top + Vector3.up * 0.2f, side, Vector3.up, 1.0f, 1.3f, FirRects[0], crown, crownR, (float)r.NextDouble(), 0.7f, bottomAnchored: true);
            }
        }

        private static void Palm(TreeMesh m, System.Random r)
        {
            float height = R(r, 6f, 8.5f);
            float baseR = R(r, 0.19f, 0.24f);
            float az = R(r, 0f, 360f);
            var bendDir = Quaternion.Euler(0, az, 0) * Vector3.forward;
            float bend = R(r, 0.8f, 2.2f);
            var trunk = new List<Vector3>(); var radii = new List<float>();
            int segs = 12;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                trunk.Add(new Vector3(0, t * height, 0) + bendDir * (t * t * bend));
                float ring = 1f + 0.06f * Mathf.Sin(i * 3.1f);
                radii.Add(Mathf.Lerp(baseR * 1.25f, baseR * 0.8f, Mathf.Sqrt(t)) * ring);
            }
            m.Tube(trunk, radii, 8, 1.0f, 0.9f);
            Vector3 top = trunk[segs];
            Vector3 crown = top;
            int fronds = r.Next(13, 17);
            for (int i = 0; i < fronds; i++)
            {
                float a = az + i * 360f / fronds + R(r, -10f, 10f);
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                float rise = R(r, 15f, 55f);
                float len = R(r, 3.6f, 5.0f);
                m.Frond(top, dir, rise, len, R(r, 1.5f, 1.9f), crown, (float)r.NextDouble());
            }
        }

        private static void Stump(TreeMesh m, System.Random r, int variant)
        {
            float rad = variant == 1 ? 0.3f : 0.34f;
            float h = R(r, 0.45f, 0.65f);
            var pts = new List<Vector3> { Vector3.zero, new Vector3(0, h * 0.5f, 0), new Vector3(0, h, 0) };
            var radii = new List<float> { rad * 1.35f, rad * 1.05f, rad };
            m.Tube(pts, radii, 10, 0.9f, 1.2f, cap: false);
            m.Disc(new Vector3(0, h, 0), rad, 10);
        }

        private static readonly Vector3 PlantCrownOffset = new Vector3(0, -0.3f, 0);

        /// <summary>Crossed, bottom-anchored grass cards (CC0 grass_medium_01 tufts).</summary>
        private static void GrassTuft(TreeMesh m, System.Random r, int variant)
        {
            int cards = 3;
            float h = R(r, 0.45f, 0.75f) * (variant == 3 ? 0.7f : 1f);
            for (int k = 0; k < cards; k++)
            {
                var side = Quaternion.Euler(0, k * 60f + R(r, -15f, 15f), 0) * Vector3.right;
                var rect = GrassRects[(variant + k) % GrassRects.Length];
                float aspect = rect.w / rect.h;
                var up = (Vector3.up + Quaternion.Euler(0, R(r, 0, 360), 0) * Vector3.forward * 0.15f).normalized;
                m.Card(new Vector3(R(r, -0.1f, 0.1f), -0.03f, R(r, -0.1f, 0.1f)), side, up, h * aspect, h, rect, PlantCrownOffset, 0.6f, (float)r.NextDouble(), (float)r.NextDouble(), bottomAnchored: true);
            }
        }

        private static void FlowerTuft(TreeMesh m, System.Random r, int variant)
        {
            for (int k = 0; k < 2; k++)
            {
                var side = Quaternion.Euler(0, k * 90f + R(r, -20f, 20f), 0) * Vector3.right;
                var rect = FlowerRects[(variant + k) % FlowerRects.Length];
                float h = R(r, 0.4f, 0.55f);
                m.Card(Vector3.down * 0.03f, side, Vector3.up, h * rect.w / rect.h, h, rect, PlantCrownOffset, 0.5f, (float)r.NextDouble(), (float)r.NextDouble(), bottomAnchored: true);
            }
        }

        /// <summary>Fronds radiating from the centre and arching outward (CC0 fern_02).</summary>
        private static void Fern(TreeMesh m, System.Random r)
        {
            int fronds = r.Next(7, 10);
            for (int i = 0; i < fronds; i++)
            {
                float az = i * 360f / fronds + R(r, -15f, 15f);
                var outDir = Quaternion.Euler(0, az, 0) * Vector3.forward;
                var side = Quaternion.Euler(0, az, 0) * Vector3.right;
                float tilt = R(r, 35f, 65f);
                var up = Quaternion.AngleAxis(tilt, side) * Vector3.up;
                var rect = FernRects[r.Next(FernRects.Length)];
                float h = R(r, 0.7f, 1.0f);
                m.Card(Vector3.zero, side, up, h * rect.w / rect.h * 1.4f, h, rect, PlantCrownOffset, 0.8f, (float)r.NextDouble(), (float)r.NextDouble(), bottomAnchored: true);
            }
        }

        /// <summary>Low shrub: a dome of leaf-cluster cards with a few hidden twigs.</summary>
        private static void Bush(TreeMesh m, System.Random r, int variant)
        {
            float rad = R(r, 0.55f, 0.85f);
            var centre = new Vector3(0, rad * 0.55f, 0);
            int n = r.Next(9, 13);
            for (int i = 0; i < n; i++)
            {
                var d = Random3(r); d.y = Mathf.Abs(d.y) * 0.8f + 0.1f;
                var p = centre + Vector3.Scale(d, new Vector3(rad, rad * 0.7f, rad));
                var rot = Quaternion.Euler(R(r, -50f, 50f), R(r, 0f, 360f), R(r, -30f, 30f));
                float s = R(r, 0.9f, 1.3f);
                m.Card(p, rot * Vector3.right, rot * Vector3.up, s, s, LeafRects[r.Next(LeafRects.Length)], centre - Vector3.up * 0.2f, rad, (float)r.NextDouble(), (float)r.NextDouble());
            }
        }

        // ------------------------------------------------------------------ texture sources (pixel rects in the 1k maps)

        private struct UvRect { public float x, y, w, h; public UvRect(float px, float py, float pw, float ph) { x = px / 1024f; y = 1f - (py + ph) / 1024f; w = pw / 1024f; h = ph / 1024f; } }

        // fir_tree_01 twig sprigs (stem at the bottom of each rect)
        private static readonly UvRect[] FirRects =
        {
            new UvRect(313, 410, 347, 384), new UvRect(650, 463, 330, 387), new UvRect(668, 41, 292, 337), new UvRect(194, 48, 245, 271),
        };

        // grass_medium_01 tufts (bottom of the atlas)
        private static readonly UvRect[] GrassRects =
        {
            // tightened to exclude neighbouring atlas pieces (a dark leaf, a stray stem line)
            new UvRect(587, 880, 225, 144), new UvRect(198, 757, 300, 150), new UvRect(242, 908, 272, 116), new UvRect(30, 889, 179, 135), new UvRect(595, 772, 240, 112),
        };
        // fern_02 fronds
        private static readonly UvRect[] FernRects =
        {
            new UvRect(88, 111, 156, 863), new UvRect(318, 22, 151, 763), new UvRect(728, 109, 132, 811),
        };
        // generated flower tufts: grass tuft + celandine flowers, 2 cells in a 1024×512 atlas
        private static readonly UvRect[] FlowerRects = { new UvRect(0, 0, 512, 512), new UvRect(512, 0, 512, 512) };

        // generated cluster texture: 2×2 atlas of four different leaf clusters
        private static readonly UvRect[] LeafRects =
        {
            new UvRect(0, 0, 512, 512), new UvRect(512, 0, 512, 512), new UvRect(0, 512, 512, 512), new UvRect(512, 512, 512, 512),
        };

        // island_tree_02 single leaves (tip up, stem down)
        private static readonly RectInt[] IslandLeaves =
        {
            new RectInt(169, 21, 176, 380), new RectInt(222, 591, 141, 433), new RectInt(18, 645, 168, 379), new RectInt(17, 21, 131, 502),
            new RectInt(711, 21, 124, 402), new RectInt(530, 51, 134, 320), new RectInt(433, 618, 142, 406), new RectInt(370, 33, 124, 337),
        };

        private static Material _grass, _fern, _flower, _bushLeaves, _berryLeaves;
        private static Material _barkBroad, _barkPine, _barkBirch, _barkPalm, _leavesBroad, _leavesBirch, _needles, _palm, _stumpTop;

        private static void EnsureDir(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
        }

        private static bool _assetsReady;

        /// <summary>Builds (once per domain) the composite textures and the vegetation materials.</summary>
        public static void EnsureAssets(bool force = false)
        {
            if (_assetsReady && !force && _barkBroad != null) return;
            EnsureDir(OutTex); EnsureDir(OutMat);

            var fir = CompositeRgba($"{MT}/fir_tree_01/fir_tree_01_twig_diff_1k.jpg", $"{MT}/fir_tree_01/fir_tree_01_twig_alpha_1k.png", $"{OutTex}/fir_twigs_rgba.png", 1f);
            var leafSrc = LoadRgba($"{MT}/island_tree_02/island_tree_02_leaves_diff_1k.jpg", $"{MT}/island_tree_02/island_tree_02_leaves_alpha_1k.png", out int lw, out int lh);
            var broad = ClusterAtlas(leafSrc, lw, lh, $"{OutTex}/leaf_clusters_broad.png", 1, 0.17f, 46);
            var birchLeaves = ClusterAtlas(leafSrc, lw, lh, $"{OutTex}/leaf_clusters_birch.png", 2, 0.11f, 70);
            var frond = PalmFrond(leafSrc, lw, lh, $"{OutTex}/palm_frond.png");
            var birchBark = BirchBark($"{OutTex}/birch_bark.png");
            var grassTex = CompositeRgba($"{MT}/grass_medium_01/grass_medium_01_Diffuse_1k.jpg", $"{MT}/grass_medium_01/grass_medium_01_Alpha_1k.jpg", $"{OutTex}/grass_tufts_rgba.png", 1f);
            var fernTex = CompositeRgba($"{MT}/fern_02/fern_02_Diffuse_1k.jpg", $"{MT}/fern_02/fern_02_Alpha_1k.jpg", $"{OutTex}/fern_rgba.png", 1f);
            var flowerTex = FlowerAtlas($"{OutTex}/flower_tufts.png");
            var berryTex = ClusterAtlas(leafSrc, lw, lh, $"{OutTex}/leaf_clusters_berry.png", 3, 0.13f, 55, berries: true);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var fol = Shader.Find("FromNothing/Foliage");
            _barkPine = LitMat("M_Tree_BarkPine", lit, Tex($"{MT}/pine_tree_01/pine_tree_01_bark_diff_1k.jpg"), Tex($"{MT}/pine_tree_01/pine_tree_01_bark_nor_gl_1k.jpg"), Color.white, 0.2f);
            _barkBroad = LitMat("M_Tree_BarkBroadleaf", lit, Tex($"{MT}/island_tree_02/island_tree_02_branches_diff_1k.jpg"), Tex($"{MT}/island_tree_02/island_tree_02_branches_nor_gl_1k.jpg"), new Color(0.92f, 0.88f, 0.84f), 0.2f);
            _barkPalm = LitMat("M_Tree_BarkPalm", lit, Tex($"{MT}/jacaranda_tree/jacaranda_tree_trunk_diff_1k.jpg"), Tex($"{MT}/jacaranda_tree/jacaranda_tree_trunk_nor_gl_1k.jpg"), new Color(0.95f, 0.88f, 0.76f), 0.2f);
            _barkBirch = LitMat("M_Tree_BarkBirch", lit, birchBark, Tex($"{MT}/jacaranda_tree/jacaranda_tree_trunk_nor_gl_1k.jpg"), new Color(0.7f, 0.69f, 0.66f), 0.12f, 0.35f);
            _stumpTop = LitMat("M_Tree_StumpTop", lit, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/rough_wood/rough_wood_diff_1k.jpg"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/rough_wood/rough_wood_nor_gl_1k.jpg"), new Color(0.95f, 0.85f, 0.7f), 0.15f);
            _leavesBroad = FoliageMat("M_Tree_LeavesBroad", fol, broad, new Color(0.86f, 0.95f, 0.78f), 0.45f);
            _leavesBirch = FoliageMat("M_Tree_LeavesBirch", fol, birchLeaves, new Color(1.0f, 1.05f, 0.72f), 0.45f);
            _needles = FoliageMat("M_Tree_Needles", fol, fir, new Color(0.82f, 0.92f, 0.8f), 0.4f);
            _palm = FoliageMat("M_Tree_PalmFrond", fol, frond, new Color(0.95f, 1.0f, 0.8f), 0.4f);
            _grass = FoliageMat("M_Plant_Grass", fol, grassTex, new Color(0.95f, 1.05f, 0.8f), 0.4f);
            _fern = FoliageMat("M_Plant_Fern", fol, fernTex, new Color(0.9f, 1f, 0.85f), 0.4f);
            _flower = FoliageMat("M_Plant_Flower", fol, flowerTex, new Color(0.88f, 0.94f, 0.8f), 0.4f);
            _bushLeaves = FoliageMat("M_Plant_BushLeaves", fol, broad, new Color(0.78f, 0.9f, 0.7f), 0.45f);
            _berryLeaves = FoliageMat("M_Plant_BerryBush", fol, berryTex, new Color(0.8f, 0.92f, 0.72f), 0.45f);
            foreach (var pm in new[] { _grass, _fern, _flower }) { pm.SetFloat("_WindStrength", 1.6f); pm.SetFloat("_Flutter", 0.02f); }
            // Ground cover shades like the ground it grows on (avoids dark blotches seen from above).
            _grass.SetFloat("_NormalUp", 0.7f); _flower.SetFloat("_NormalUp", 0.55f); _fern.SetFloat("_NormalUp", 0.35f);
            foreach (var pm in new[] { _bushLeaves, _berryLeaves }) { pm.SetFloat("_WindStrength", 0.5f); pm.SetFloat("_Flutter", 0.02f); }
            _needles.SetFloat("_WindStrength", 0.03f);
            _palm.SetFloat("_WindStrength", 0.09f); _palm.SetFloat("_Flutter", 0.06f);
            _assetsReady = true;
        }

        private static Texture2D Tex(string path)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) Debug.LogWarning("[TreeGenerator] missing texture " + path);
            return t;
        }

        private static Material LitMat(string name, Shader sh, Texture2D albedo, Texture2D normal, Color tint, float smooth, float normalScale = 1f)
        {
            string path = $"{OutMat}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", albedo); m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", normalScale);
            if (normal != null) m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Cull", 2f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material FoliageMat(string name, Shader sh, Texture2D tex, Color tint, float cutoff)
        {
            string path = $"{OutMat}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", tint); m.SetFloat("_Cutoff", cutoff);
            m.enableInstancing = true;
            m.renderQueue = 2450;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ texture compositing

        private static Color[] LoadRgba(string diffPath, string alphaPath, out int w, out int h)
        {
            var d = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            d.LoadImage(File.ReadAllBytes(diffPath));
            var a = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            a.LoadImage(File.ReadAllBytes(alphaPath));
            w = d.width; h = d.height;
            var dc = d.GetPixels(); var ac = a.GetPixels();
            for (int i = 0; i < dc.Length; i++) dc[i].a = ac[i].r;
            Object.DestroyImmediate(d); Object.DestroyImmediate(a);
            return dc;
        }

        private static Texture2D Save(Color[] px, int w, int h, string path, bool linear = false)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            t.SetPixels(px);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.45f;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.anisoLevel = 2;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D CompositeRgba(string diff, string alpha, string outPath, float bleed)
        {
            var px = LoadRgba(diff, alpha, out int w, out int h);
            return Save(px, w, h, outPath);
        }

        private static Color Sample(Color[] src, int w, int h, float x, float y)
        {
            int x0 = Mathf.Clamp((int)x, 0, w - 1), y0 = Mathf.Clamp((int)y, 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float fx = x - x0, fy = y - y0;
            var a = Color.Lerp(src[y0 * w + x0], src[y0 * w + x1], fx);
            var b = Color.Lerp(src[y1 * w + x0], src[y1 * w + x1], fx);
            return Color.Lerp(a, b, fy);
        }

        /// <summary>Stamps one source sprite (pixel rect, top-left origin) rotated/scaled onto a canvas, alpha-over.</summary>
        private static void Stamp(Color[] dst, int dw, int dh, Color[] src, int sw, int sh, RectInt rect, Vector2 at, float angleDeg, float scale, Color tint)
        {
            // rect is in image (top-left) coordinates; texture rows are bottom-up
            float ca = Mathf.Cos(angleDeg * Mathf.Deg2Rad), sa = Mathf.Sin(angleDeg * Mathf.Deg2Rad);
            float hw = rect.width * scale * 0.5f, hh = rect.height * scale * 0.5f;
            float ext = Mathf.Sqrt(hw * hw + hh * hh);
            int minX = Mathf.Max(0, (int)(at.x - ext)), maxX = Mathf.Min(dw - 1, (int)(at.x + ext));
            int minY = Mathf.Max(0, (int)(at.y - ext)), maxY = Mathf.Min(dh - 1, (int)(at.y + ext));
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - at.x, dy = y - at.y;
                float lx = (dx * ca + dy * sa) / scale, ly = (-dx * sa + dy * ca) / scale; // inverse rotate
                float sx = rect.x + rect.width * 0.5f + lx;
                float syTop = rect.y + rect.height * 0.5f - ly; // image y grows downward
                if (sx < rect.x || sx >= rect.xMax - 1 || syTop < rect.y || syTop >= rect.yMax - 1) continue;
                var c = Sample(src, sw, sh, sx, sh - 1 - syTop);
                if (c.a < 0.02f) continue;
                c.r *= tint.r; c.g *= tint.g; c.b *= tint.b;
                int i = y * dw + x;
                var d = dst[i];
                float oa = c.a + d.a * (1f - c.a);
                dst[i] = new Color((c.r * c.a + d.r * d.a * (1 - c.a)) / Mathf.Max(oa, 1e-4f), (c.g * c.a + d.g * d.a * (1 - c.a)) / Mathf.Max(oa, 1e-4f),
                    (c.b * c.a + d.b * d.a * (1 - c.a)) / Mathf.Max(oa, 1e-4f), oa);
            }
        }

        /// <summary>Fills fully transparent texels with the average opaque colour so mips/bilinear never show dark halos.</summary>
        private static void BleedColour(Color[] px)
        {
            Color sum = Color.clear; int n = 0;
            foreach (var c in px) if (c.a > 0.5f) { sum += c; n++; }
            var avg = n > 0 ? sum / n : Color.green;
            for (int i = 0; i < px.Length; i++) if (px[i].a < 0.02f) px[i] = new Color(avg.r, avg.g, avg.b, 0f);
        }

        /// <summary>2×2 atlas of leaf clusters: leaves radiate from each cell centre (stems inward) with darker inner leaves.</summary>
        private static Texture2D ClusterAtlas(Color[] src, int sw, int sh, string outPath, int seed, float leafScale, int leavesPerCluster, bool berries = false)
        {
            const int W = 1024;
            var px = new Color[W * W];
            var rng = new System.Random(seed * 31 + 5);
            for (int cell = 0; cell < 4; cell++)
            {
                var centre = new Vector2((cell % 2) * 512 + 256, (cell / 2) * 512 + 256);
                // twig skeleton: a few thin dark lines from centre
                for (int b = 0; b < 4; b++)
                {
                    float ang = R(rng, 0, 360) * Mathf.Deg2Rad;
                    for (float t = 0; t < 150; t += 0.5f)
                    {
                        int x = (int)(centre.x + Mathf.Cos(ang) * t), y = (int)(centre.y + Mathf.Sin(ang) * t);
                        for (int ox = -1; ox <= 1; ox++) { int i = Mathf.Clamp(y, 0, W - 1) * W + Mathf.Clamp(x + ox, 0, W - 1); px[i] = new Color(0.25f, 0.2f, 0.14f, 1f); }
                    }
                }
                for (int k = 0; k < leavesPerCluster; k++)
                {
                    float ang = R(rng, 0f, 360f);
                    float dist = Mathf.Sqrt(R(rng, 0.02f, 1f)) * 170f;
                    var pos = centre + new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * dist;
                    var leaf = IslandLeaves[rng.Next(IslandLeaves.Length)];
                    float inner = 1f - dist / 170f;
                    var tint = Color.Lerp(Color.white, new Color(0.62f, 0.7f, 0.55f), inner * 0.7f) * R(rng, 0.9f, 1.08f);
                    // sprite points up (+y); rotate so the tip points away from the centre
                    Stamp(px, W, W, src, sw, sh, leaf, pos, ang - 90f + R(rng, -25f, 25f), leafScale * R(rng, 0.8f, 1.2f), tint);
                }
                if (berries)
                    for (int k = 0; k < 26; k++)
                    {
                        float ang = R(rng, 0f, 360f) * Mathf.Deg2Rad; float dist = Mathf.Sqrt(R(rng, 0f, 1f)) * 150f;
                        var c = centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                        float br = R(rng, 9f, 14f);
                        for (int y = (int)(c.y - br); y <= (int)(c.y + br); y++)
                        for (int x = (int)(c.x - br); x <= (int)(c.x + br); x++)
                        {
                            float dx = (x - c.x) / br, dy = (y - c.y) / br, d2 = dx * dx + dy * dy;
                            if (d2 > 1f || x < 0 || y < 0 || x >= W || y >= W) continue;
                            float shade = 0.55f + 0.45f * Mathf.Clamp01(1f - ((dx + 0.35f) * (dx + 0.35f) + (dy - 0.35f) * (dy - 0.35f)));
                            px[y * W + x] = new Color(0.72f * shade + (d2 < 0.08f ? 0.25f : 0f), 0.08f * shade, 0.12f * shade, 1f);
                        }
                    }
            }
            BleedColour(px);
            return Save(px, W, W, outPath);
        }

        /// <summary>Two flower tufts (grass tuft + CC0 celandine flower heads on stalks) in the top row of a 1024² atlas.</summary>
        private static Texture2D FlowerAtlas(string outPath)
        {
            const int W = 1024;
            var px = new Color[W * W];
            var grass = LoadRgba($"{MT}/grass_medium_01/grass_medium_01_Diffuse_1k.jpg", $"{MT}/grass_medium_01/grass_medium_01_Alpha_1k.jpg", out int gw, out int gh);
            var cel = LoadRgba($"{MT}/celandine_01/celandine_01_Diffuse_1k.jpg", $"{MT}/celandine_01/celandine_01_Alpha_1k.jpg", out int cw, out int ch);
            var rng = new System.Random(3);
            RectInt[] tufts = { new RectInt(587, 880, 225, 144), new RectInt(198, 757, 300, 150) };
            RectInt[] heads = { new RectInt(288, 756, 132, 139), new RectInt(66, 844, 129, 137), new RectInt(466, 833, 112, 117) };
            for (int cell = 0; cell < 2; cell++)
            {
                float cx = cell * 512 + 256;
                // stalks
                for (int k = 0; k < 5; k++)
                {
                    float x0 = cx + R(rng, -150f, 150f), top = 512 + R(rng, 260f, 440f);
                    for (float y = 512; y < top; y += 0.5f)
                        for (int ox = -2; ox <= 2; ox++) { int xi = (int)(x0 + (y - 512) * 0.05f) + ox; px[(int)y * W + Mathf.Clamp(xi, 0, W - 1)] = new Color(0.3f, 0.45f, 0.16f, 1f); }
                    Stamp(px, W, W, cel, cw, ch, heads[rng.Next(heads.Length)], new Vector2(x0 + (top - 512) * 0.05f, top), R(rng, -20f, 20f), R(rng, 0.45f, 0.65f), Color.white);
                }
                Stamp(px, W, W, grass, gw, gh, tufts[cell], new Vector2(cx, 512 + 150), 0f, 1.6f, Color.white);
            }
            BleedColour(px);
            return Save(px, W, W, outPath);
        }

        /// <summary>Palm frond: a rib along U with leaflets on both sides angled toward the tip, tapering.</summary>
        private static Texture2D PalmFrond(Color[] src, int sw, int sh, string outPath)
        {
            const int W = 1024, H = 512;
            var px = new Color[W * H];
            var rng = new System.Random(99);
            int midY = H / 2;
            for (int x = 20; x < W - 10; x++)
                for (int oy = -3; oy <= 3; oy++) px[(midY + oy) * W + x] = new Color(0.45f, 0.42f, 0.22f, 1f);
            for (float x = 40; x < W - 30; x += 11f)
            {
                float t = x / W;
                float len = Mathf.Lerp(1.0f, 0.35f, t * t);
                foreach (int side in new[] { -1, 1 })
                {
                    var leaf = IslandLeaves[rng.Next(IslandLeaves.Length)];
                    float scale = 0.55f * len * R(rng, 0.85f, 1.1f);
                    float angle = side > 0 ? -35f : -145f; // leaflets sweep toward the tip (+x)
                    angle += R(rng, -6f, 6f);
                    float reach = leaf.height * scale * 0.5f;
                    var dir = new Vector2(Mathf.Cos((angle + 90f) * Mathf.Deg2Rad), Mathf.Sin((angle + 90f) * Mathf.Deg2Rad));
                    var pos = new Vector2(x, midY) + dir * reach;
                    Stamp(px, W, H, src, sw, sh, leaf, pos, angle, scale, Color.Lerp(Color.white, new Color(0.85f, 0.95f, 0.7f), t));
                }
            }
            BleedColour(px);
            return Save(px, W, H, outPath);
        }

        /// <summary>Procedural birch bark: cream base, horizontal dark lenticels and a few dark patches.</summary>
        private static Texture2D BirchBark(string outPath)
        {
            const int W = 512;
            var px = new Color[W * W];
            var rng = new System.Random(7);
            for (int y = 0; y < W; y++)
            for (int x = 0; x < W; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.02f, y * 0.004f) * 0.5f + Mathf.PerlinNoise(x * 0.11f, y * 0.03f) * 0.25f;
                float v = 0.78f + n * 0.18f;
                px[y * W + x] = new Color(v, v * 0.97f, v * 0.9f, 1f);
            }
            for (int k = 0; k < 220; k++)
            {
                int cx = rng.Next(W), cy = rng.Next(W);
                int len = rng.Next(8, 40), th = rng.Next(1, 4);
                float dark = R(rng, 0.12f, 0.35f);
                for (int x = 0; x < len; x++) for (int y = 0; y < th; y++)
                    px[((cy + y) % W) * W + (cx + x) % W] = new Color(dark, dark * 0.95f, dark * 0.9f, 1f);
            }
            for (int k = 0; k < 14; k++)
            {
                int cx = rng.Next(W), cy = rng.Next(W); float r0 = R(rng, 6f, 18f);
                for (int y = -20; y <= 20; y++) for (int x = -40; x <= 40; x++)
                {
                    float d = (x * x) / (r0 * r0 * 4f) + (y * y) / (r0 * r0 * 0.6f);
                    if (d < 1f) { int i = ((cy + y + W) % W) * W + (cx + x + W) % W; px[i] = Color.Lerp(px[i], new Color(0.18f, 0.16f, 0.14f), 0.85f * (1f - d)); }
                }
            }
            var t = Save(px, W, W, outPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
            ti.alphaIsTransparency = false; ti.wrapMode = TextureWrapMode.Repeat; ti.mipMapsPreserveCoverage = false; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        // ------------------------------------------------------------------ mesh builder

        private sealed class TreeMesh
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<Color> _c = new List<Color>();
            private readonly List<int> _bark = new List<int>();
            private readonly List<int> _leaves = new List<int>();

            /// <summary>Smooth tapered tube along a polyline. UV: u around (repeats), v along length / vScale metres.</summary>
            /// <summary>0 = full detail, 1 = far LOD: every other leaf card (1.4x larger), half the tube sides, no twigs.
            /// The RNG sequence is unchanged, so the LOD keeps the same silhouette.</summary>
            public int Lod;
            private int _cardCounter, _tubeCounter;
            private bool _hasCrown;
            private Vector3 _crownMin, _crownMax;

            /// <summary>Far LOD: opaque lumpy ellipsoid fitted to the foliage extent (leaf submesh, 48 triangles).</summary>
            public void CanopyHull(int seed)
            {
                if (!_hasCrown) return;
                var c = (_crownMin + _crownMax) * 0.5f;
                var ext = (_crownMax - _crownMin) * 0.5f + Vector3.one * 0.6f;
                var rng = new System.Random(seed);
                const int LAT = 4, LON = 8;
                int start = _v.Count;
                for (int i = 0; i <= LAT; i++)
                for (int j = 0; j <= LON; j++)
                {
                    float th = i / (float)LAT * Mathf.PI, ph = j / (float)LON * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float lump = (j == LON || i == 0 || i == LAT) ? 1f : 0.85f + (float)rng.NextDouble() * 0.3f;
                    _v.Add(c + Vector3.Scale(d, ext) * lump); _n.Add(d); _uv.Add(new Vector2(j / (float)LON, i / (float)LAT)); _c.Add(new Color(0.5f, 0.85f, 0.5f, 1));
                }
                for (int i = 0; i < LAT; i++)
                for (int j = 0; j < LON; j++)
                {
                    int a = start + i * (LON + 1) + j, b = a + LON + 1;
                    _leaves.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }

            public void Tube(List<Vector3> pts, List<float> radii, int sides, float uRepeat, float vScale, bool cap = true)
            {
                if (Lod == 1)
                {
                    if (radii.Count > 0 && radii[0] < 0.035f) return;
                    sides = Mathf.Max(3, sides / 2 + 1);
                }
                else if (Lod == 2)
                {
                    // Far impostor: the main trunk only (first tube), 4 sides, at most 4 rings.
                    if (_tubeCounter++ > 0) return;
                    sides = 4;
                    if (pts.Count > 4)
                    {
                        var p2 = new List<Vector3>(); var r2 = new List<float>();
                        for (int i = 0; i < 4; i++) { int k = Mathf.RoundToInt(i / 3f * (pts.Count - 1)); p2.Add(pts[k]); r2.Add(radii[k]); }
                        pts = p2; radii = r2;
                    }
                    cap = false;
                }
                int start = _v.Count;
                float acc = 0f;
                Vector3 prevSide = Vector3.right;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 dir = i < pts.Count - 1 ? (pts[i + 1] - pts[i]) : (pts[i] - pts[i - 1]);
                    if (i > 0 && i < pts.Count - 1) dir = (pts[i + 1] - pts[i - 1]);
                    dir.Normalize();
                    if (i > 0) acc += Vector3.Distance(pts[i], pts[i - 1]);
                    Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.forward).normalized;
                    if (i > 0 && Vector3.Dot(side, prevSide) < 0) side = -side;
                    prevSide = side;
                    Vector3 other = Vector3.Cross(dir, side);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        Vector3 n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                        _v.Add(pts[i] + n * radii[i]);
                        _n.Add(n);
                        _uv.Add(new Vector2(s / (float)sides * uRepeat, acc / vScale));
                        _c.Add(Color.white);
                    }
                }
                int ring = sides + 1;
                for (int i = 0; i < pts.Count - 1; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = start + i * ring + s, b = a + ring;
                        _bark.Add(a); _bark.Add(b); _bark.Add(a + 1);
                        _bark.Add(a + 1); _bark.Add(b); _bark.Add(b + 1);
                    }
                if (cap)
                {
                    // close the tip
                    int last = start + (pts.Count - 1) * ring;
                    int tip = _v.Count;
                    var tipDir = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
                    _v.Add(pts[pts.Count - 1] + tipDir * radii[pts.Count - 1] * 0.5f); _n.Add(tipDir); _uv.Add(new Vector2(0.5f, acc / vScale)); _c.Add(Color.white);
                    for (int s = 0; s < sides; s++) { _bark.Add(last + s); _bark.Add(tip); _bark.Add(last + s + 1); }
                }
            }

            /// <summary>Flat disc (stump top) on the leaves/second sub-mesh.</summary>
            public void Disc(Vector3 c, float r, int sides)
            {
                int centre = _v.Count;
                _v.Add(c); _n.Add(Vector3.up); _uv.Add(new Vector2(0.5f, 0.5f)); _c.Add(Color.white);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    _v.Add(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r); _n.Add(Vector3.up);
                    _uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f) * 0.6f); _c.Add(Color.white);
                }
                for (int s = 0; s < sides; s++) { _leaves.Add(centre); _leaves.Add(centre + 2 + s); _leaves.Add(centre + 1 + s); }
            }

            /// <summary>One foliage card. Normals bend toward the crown's outward direction (volume lighting).
            /// colour: r = wind phase, g = exposure (0 inner .. 1 outer), b = hue variation.</summary>
            public void Card(Vector3 centre, Vector3 right, Vector3 up, float w, float h, UvRect uv, Vector3 crown, float crownR, float phase, float hue, bool bottomAnchored = false)
            {
                if (Lod == 1)
                {
                    if ((_cardCounter++ & 1) == 1) return;
                    w *= 1.4f; h *= 1.4f;
                }
                else if (Lod == 2)
                {
                    // Far impostor: no alpha cards (overdraw); only record the foliage extent for the canopy hull.
                    var cc = centre + (bottomAnchored ? up.normalized * h * 0.5f : Vector3.zero);
                    if (!_hasCrown) { _crownMin = _crownMax = cc; _hasCrown = true; }
                    _crownMin = Vector3.Min(_crownMin, cc); _crownMax = Vector3.Max(_crownMax, cc);
                    return;
                }
                right.Normalize(); up.Normalize();
                Vector3 origin = bottomAnchored ? centre : centre - up * h * 0.5f;
                Vector3[] p =
                {
                    origin - right * w * 0.5f, origin + right * w * 0.5f,
                    origin + right * w * 0.5f + up * h, origin - right * w * 0.5f + up * h,
                };
                Vector2[] t = { new Vector2(uv.x, uv.y), new Vector2(uv.x + uv.w, uv.y), new Vector2(uv.x + uv.w, uv.y + uv.h), new Vector2(uv.x, uv.y + uv.h) };
                int s0 = _v.Count;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 outward = (p[i] - crown);
                    float exposure = Mathf.Clamp01(outward.magnitude / Mathf.Max(0.1f, crownR));
                    Vector3 n = (outward.normalized + Vector3.up * 0.35f).normalized;
                    _v.Add(p[i]); _n.Add(n); _uv.Add(t[i]);
                    _c.Add(new Color(phase, Mathf.Lerp(0.35f, 1f, exposure), hue, 1f));
                }
                _leaves.Add(s0); _leaves.Add(s0 + 2); _leaves.Add(s0 + 1);
                _leaves.Add(s0); _leaves.Add(s0 + 3); _leaves.Add(s0 + 2);
            }

            /// <summary>Arching palm frond strip (4 segments), texture U along the frond.</summary>
            public void Frond(Vector3 top, Vector3 dir, float riseDeg, float len, float width, Vector3 crown, float phase)
            {
                int segs = 5;
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                int s0 = _v.Count;
                Vector3 p = top;
                Vector3 d = Quaternion.AngleAxis(-riseDeg, side) * dir;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float wv = width * Mathf.Lerp(1f, 0.45f, t);
                    // slight V-fold: edges a bit lower than the rib
                    Vector3 fold = Vector3.down * wv * 0.15f;
                    Vector3 n = Vector3.Cross(d, side).normalized;
                    if (n.y < 0) n = -n;
                    _v.Add(p - side * wv * 0.5f + fold); _n.Add((n + side * -0.2f).normalized); _uv.Add(new Vector2(t * 0.97f + 0.02f, 0f)); _c.Add(new Color(phase, Mathf.Lerp(0.6f, 1f, t), 0.5f, 1));
                    _v.Add(p + side * wv * 0.5f + fold); _n.Add((n + side * 0.2f).normalized); _uv.Add(new Vector2(t * 0.97f + 0.02f, 1f)); _c.Add(new Color(phase, Mathf.Lerp(0.6f, 1f, t), 0.5f, 1));
                    p += d * (len / segs);
                    d = Quaternion.AngleAxis(16f, side) * d; // droop
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = s0 + i * 2;
                    _leaves.Add(a); _leaves.Add(a + 2); _leaves.Add(a + 1);
                    _leaves.Add(a + 1); _leaves.Add(a + 2); _leaves.Add(a + 3);
                }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_v); m.SetNormals(_n); m.SetUVs(0, _uv); m.SetColors(_c);
                if (_bark.Count == 0)
                {
                    m.subMeshCount = 1;
                    m.SetTriangles(_leaves, 0);
                }
                else
                {
                    m.subMeshCount = 2;
                    m.SetTriangles(_bark, 0);
                    m.SetTriangles(_leaves, 1);
                }
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }
    }
}
