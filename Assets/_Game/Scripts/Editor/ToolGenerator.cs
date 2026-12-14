using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Primitive hand tools built in the editor (no Blender): a slightly bent wooden haft, an irregular knapped stone
    /// head and fibre lashing. Same item ids / prefab paths as before, so stats, recipes, saves and grips are unchanged.
    /// Modelled with the haft along +Y (butt at 0) and the working edge toward -X, like the Kenney tools they replace.
    /// </summary>
    public static class ToolGenerator
    {
        private const string OutMesh = "Assets/_Game/Art/Generated/Tools";

        private sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>(); public readonly List<int>[] Sub = { new List<int>(), new List<int>(), new List<int>() };

            public void Tube(IList<Vector3> pts, IList<float> radii, int sides, int sub, float uRepeat, float vScale)
            {
                int start = V.Count; float acc = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    var dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                    if (i > 0) acc += Vector3.Distance(pts[i], pts[i - 1]);
                    var side = Vector3.Cross(dir, Vector3.forward).normalized; if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                    var other = Vector3.Cross(dir, side);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        var n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                        V.Add(pts[i] + n * radii[i]); N.Add(n); UV.Add(new Vector2(s / (float)sides * uRepeat, acc / vScale));
                    }
                }
                int ring = sides + 1;
                for (int i = 0; i < pts.Count - 1; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = start + i * ring + s, b = a + ring;
                        Sub[sub].AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }

            /// <summary>Irregular faceted stone: a squashed, noise-displaced sphere, box-projected UVs, flat facets.</summary>
            public void Stone(Vector3 centre, Vector3 size, Quaternion rot, int seed, float sharpenX)
            {
                var rng = new System.Random(seed);
                const int lat = 6, lon = 10;
                var grid = new Vector3[lat + 1, lon];
                for (int i = 0; i <= lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    float th = i / (float)lat * Mathf.PI, ph = j / (float)lon * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float r = 1f + ((float)rng.NextDouble() - 0.5f) * 0.28f;
                    var p = Vector3.Scale(d * r, size * 0.5f);
                    // knapped edge: the +X side tapers to a thin blade / point
                    if (p.x > 0f) { p.z *= Mathf.Lerp(1f, 0.18f, Mathf.Clamp01(p.x / (size.x * 0.5f)) * sharpenX); p.y *= Mathf.Lerp(1f, 0.75f, Mathf.Clamp01(p.x / (size.x * 0.5f)) * sharpenX * 0.5f); }
                    grid[i, j] = centre + rot * p;
                }
                for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int jn = (j + 1) % lon;
                    Facet(grid[i, j], grid[i + 1, j], grid[i + 1, jn]);
                    if (i > 0) Facet(grid[i, j], grid[i + 1, jn], grid[i, jn]);
                }
            }

            private void Facet(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                int s = V.Count;
                foreach (var p in new[] { a, b, c })
                {
                    V.Add(p); N.Add(n);
                    float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y);
                    UV.Add(ax > ay ? new Vector2(p.z, p.y) * 3f : new Vector2(p.x, p.z) * 3f);
                }
                Sub[1].AddRange(new[] { s, s + 1, s + 2 });
            }

            /// <summary>Lashing: a few tight wraps (small tori) around the haft, crossing the head.</summary>
            public void Wraps(Vector3 centre, float radius, int count, float spacing, float tilt)
            {
                for (int w = 0; w < count; w++)
                {
                    var c = centre + Vector3.up * ((w - (count - 1) * 0.5f) * spacing);
                    var q = Quaternion.Euler(0f, 0f, tilt * (w % 2 == 0 ? 1f : -1f));
                    var pts = new List<Vector3>(); var rad = new List<float>();
                    for (int k = 0; k <= 12; k++)
                    {
                        float a = k / 12f * Mathf.PI * 2f;
                        pts.Add(c + q * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                        rad.Add(0.0055f);
                    }
                    Tube(pts, rad, 4, 2, 1f, 0.05f);
                }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV);
                m.subMeshCount = 3;
                for (int i = 0; i < 3; i++) m.SetTriangles(Sub[i], i);
                m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        /// <summary>Wild berry sprig at real scale (~9 cm): a bent stem with short pedicels, 11 glossy 7-10 mm
        /// berries (submesh 1) and three small leaves (submesh 2), replacing the oversized low-poly cherry model.</summary>
        public static (Mesh mesh, Material[] mats) BerrySprig()
        {
            var b = new Builder();
            var rng = new System.Random(77);
            float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);
            var stem = new List<Vector3>(); var sr = new List<float>();
            for (int i = 0; i <= 6; i++) { float t = i / 6f; stem.Add(new Vector3(Mathf.Sin(t * 2.2f) * 0.012f, t * 0.085f, t * t * 0.01f)); sr.Add(Mathf.Lerp(0.0016f, 0.0009f, t)); }
            b.Tube(stem, sr, 5, 0, 1f, 0.05f);
            for (int k = 0; k < 11; k++)
            {
                float t = R(0.35f, 1f);
                var at = Vector3.Lerp(stem[Mathf.FloorToInt(t * 5.99f)], stem[Mathf.Min(6, Mathf.FloorToInt(t * 5.99f) + 1)], 0.5f);
                var dir = Quaternion.Euler(R(-60f, 60f), R(0f, 360f), 0f) * Vector3.forward;
                dir.y -= 0.35f; dir.Normalize();
                var end = at + dir * R(0.008f, 0.016f);
                b.Tube(new List<Vector3> { at, end }, new List<float> { 0.0007f, 0.0006f }, 4, 0, 1f, 0.05f);
                float br = R(0.0035f, 0.005f);
                Sphere(b, end + dir * br * 0.8f, br, 1);
            }
            for (int l = 0; l < 3; l++)
            {
                var at = stem[2 + l];
                var dir = Quaternion.Euler(0f, l * 130f + 20f, 0f) * new Vector3(1f, 0.25f, 0f);
                Leaf(b, at, dir.normalized, R(0.022f, 0.03f), R(0.009f, 0.012f), 2);
            }
            var mesh = b.Build("Item_BerrySprig");
            if (!AssetDatabase.IsValidFolder(OutMesh)) AssetDatabase.CreateFolder("Assets/_Game/Art/Generated", "Tools");
            string path = $"{OutMesh}/Item_BerrySprig.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh, path);
            else { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(existing); }
            return (mesh, new[] { LitMat("M_BerryStem", new Color(0.22f, 0.2f, 0.1f), 0.2f), LitMat("M_Berry", new Color(0.16f, 0.02f, 0.06f), 0.78f), LitMat("M_BerryLeaf", new Color(0.1f, 0.2f, 0.05f), 0.35f) });
        }

        private static Material LitMat(string name, Color c, float smooth)
        {
            string dir = "Assets/_Game/Art/Materials/Items";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Materials", "Items");
            string path = $"{dir}/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Sphere(Builder b, Vector3 c, float r, int sub)
        {
            const int lat = 6, lon = 8;
            int start = b.V.Count;
            for (int i = 0; i <= lat; i++)
            for (int j = 0; j <= lon; j++)
            {
                float th = i / (float)lat * Mathf.PI, ph = j / (float)lon * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                b.V.Add(c + n * r * (1f + 0.06f * Mathf.Sin(ph * 3f) * Mathf.Sin(th))); b.N.Add(n); b.UV.Add(new Vector2(j / (float)lon, i / (float)lat));
            }
            for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = start + i * (lon + 1) + j, d = a + lon + 1;
                b.Sub[sub].AddRange(new[] { a, a + 1, d, a + 1, d + 1, d });
            }
        }

        /// <summary>Small double-sided leaf: elliptic, folded along the midrib.</summary>
        private static void Leaf(Builder b, Vector3 at, Vector3 dir, float len, float width, int sub)
        {
            var side = Vector3.Cross(dir, Vector3.up).normalized;
            var up = Vector3.Cross(side, dir).normalized;
            const int seg = 5;
            int start = b.V.Count;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float w = Mathf.Sin(t * Mathf.PI) * width * 0.5f;
                var p = at + dir * (t * len) - up * (t * t * len * 0.25f);
                foreach (float sgn in new[] { -1f, 0f, 1f })
                {
                    b.V.Add(p + side * (w * sgn) + up * (Mathf.Abs(sgn) * w * 0.35f));
                    b.N.Add((up - side * sgn * 0.3f).normalized); b.UV.Add(new Vector2(sgn * 0.5f + 0.5f, t));
                }
            }
            for (int i = 0; i < seg; i++)
            for (int k = 0; k < 2; k++)
            {
                int a = start + i * 3 + k, d = a + 3;
                b.Sub[sub].AddRange(new[] { a, d, a + 1, a + 1, d, d + 1, a, a + 1, d, a + 1, d + 1, d }); // both faces
            }
        }

        /// <summary>Plant fibre bundle (~32 cm): 46 thin, slightly curved, tapered double-sided strands of varying length
        /// and colour (vertex colour unused; strands split between two materials: green-straw and dry straw), tied in the
        /// middle by a twisted band. Replaces the Quaternius wheat model that read as a cereal crop.</summary>
        public static (Mesh mesh, Material[] mats) FibreBundle()
        {
            var b = new Builder();
            var rng = new System.Random(311);
            float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);
            for (int k = 0; k < 46; k++)
            {
                int sub = k % 3 == 0 ? 2 : 1;                             // a third of the strands dry
                float ang = R(0, Mathf.PI * 2), rad = Mathf.Sqrt((float)rng.NextDouble()) * 0.012f;
                var centre = new Vector3(Mathf.Cos(ang) * rad, 0.16f, Mathf.Sin(ang) * rad);
                float len = R(0.26f, 0.36f), w = R(0.0018f, 0.0032f);
                var bend = new Vector3(R(-1, 1), 0, R(-1, 1)).normalized * R(0.01f, 0.05f);
                float twist = R(0, Mathf.PI);
                const int SEG = 6;
                int start = b.V.Count;
                for (int i = 0; i <= SEG; i++)
                {
                    float t = i / (float)SEG, u = t * 2f - 1f;                 // -1 bottom .. 1 top, tied at 0
                    var p = centre + new Vector3(0, u * len * 0.5f, 0) + bend * (u * u) + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * Mathf.Abs(u) * 0.018f;
                    var side = new Vector3(Mathf.Cos(twist + u), 0, Mathf.Sin(twist + u));
                    float ww = w * (1f - Mathf.Pow(Mathf.Abs(u), 3f) * 0.7f);
                    var n = Vector3.Cross(side, Vector3.up).normalized;
                    b.V.Add(p - side * ww); b.N.Add(n); b.UV.Add(new Vector2(0, t));
                    b.V.Add(p + side * ww); b.N.Add(n); b.UV.Add(new Vector2(1, t));
                }
                for (int i = 0; i < SEG; i++)
                {
                    int a0 = start + i * 2;
                    b.Sub[sub].AddRange(new[] { a0, a0 + 2, a0 + 1, a0 + 1, a0 + 2, a0 + 3, a0, a0 + 1, a0 + 2, a0 + 1, a0 + 3, a0 + 2 });
                }
            }
            // tie: two twisted wraps around the waist
            for (int wv = 0; wv < 2; wv++)
            {
                var pts = new List<Vector3>(); var rad = new List<float>();
                for (int k = 0; k <= 12; k++) { float a = k / 12f * Mathf.PI * 2f; pts.Add(new Vector3(Mathf.Cos(a) * 0.017f, 0.16f + (wv - 0.5f) * 0.008f, Mathf.Sin(a) * 0.017f)); rad.Add(0.0028f); }
                b.Tube(pts, rad, 4, 0, 1f, 0.05f);
            }
            var mesh = b.Build("Item_FibreBundle");
            if (!AssetDatabase.IsValidFolder(OutMesh)) AssetDatabase.CreateFolder("Assets/_Game/Art/Generated", "Tools");
            string path = $"{OutMesh}/Item_FibreBundle.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh, path);
            else { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(existing); }
            return (mesh, new[] { LitMat("M_FibreTie", new Color(0.36f, 0.3f, 0.2f), 0.15f), LitMat("M_FibreGreen", new Color(0.42f, 0.45f, 0.24f), 0.25f), LitMat("M_FibreDry", new Color(0.62f, 0.55f, 0.36f), 0.2f) });
        }

        public static (Mesh mesh, Material[] mats) StoneAxe() => Tool("Tool_StoneAxe", true);
        public static (Mesh mesh, Material[] mats) StonePickaxe() => Tool("Tool_StonePickaxe", false);

        private static (Mesh, Material[]) Tool(string name, bool axe)
        {
            var b = new Builder();
            // haft: 0.62 m, thicker at the butt, gentle bend
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                pts.Add(new Vector3(Mathf.Sin(t * Mathf.PI) * 0.018f, t * 0.62f, 0f));
                rad.Add(Mathf.Lerp(0.017f, 0.014f, t) * (i == 0 ? 0.9f : 1f));
            }
            b.Tube(pts, rad, 8, 0, 1f, 0.35f);
            var top = pts[pts.Count - 1];
            Vector3 headCentre = top + new Vector3(axe ? -0.035f : 0f, -0.05f, 0f);
            if (axe)
                b.Stone(headCentre, new Vector3(0.15f, 0.085f, 0.055f), Quaternion.Euler(0f, 180f, -6f), 7, 1f);   // wedge blade toward -X
            else
            {
                b.Stone(headCentre - new Vector3(0.07f, 0f, 0f), new Vector3(0.16f, 0.05f, 0.045f), Quaternion.Euler(0f, 180f, -10f), 11, 1f);   // pick point -X
                b.Stone(headCentre + new Vector3(0.05f, 0f, 0f), new Vector3(0.1f, 0.06f, 0.05f), Quaternion.Euler(0f, 0f, 8f), 13, 0f);      // blunt back
            }
            b.Wraps(headCentre + new Vector3(0f, 0f, 0f), 0.02f, 4, 0.012f, 22f);
            var mesh = b.Build(name);
            if (!AssetDatabase.IsValidFolder(OutMesh)) AssetDatabase.CreateFolder("Assets/_Game/Art/Generated", "Tools");
            string path = $"{OutMesh}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh, path);
            else { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(existing); }
            var mats = new[]
            {
                MaterialLibrary.Get("Timber") ?? ContentBuilder.M("M_WoodLight"),
                MaterialLibrary.Get("Stone") ?? ContentBuilder.M("M_Rock"),
                MaterialLibrary.Get("Thatch") ?? ContentBuilder.M("M_Fiber"),
            };
            return (mesh, mats);
        }
    }
}
