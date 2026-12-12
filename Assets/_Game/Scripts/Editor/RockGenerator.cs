using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Procedural boulders / stones / ore deposits (no external modelling tool): a subdivided icosphere displaced by
    /// layered 3D noise, squashed into a natural resting shape with a flat buried base, smooth normals. Shaded by
    /// FromNothing/Rock (triplanar CC0 rock texture, moss, mineral veins). Mesh assets → Art/Generated/Rocks.
    /// </summary>
    public static class RockGenerator
    {
        public const string OutMesh = "Assets/_Game/Art/Generated/Rocks";
        public const string OutMat = "Assets/_Game/Art/Materials/Rocks";

        public static Mesh Rock(string name, int seed, Vector3 size, int subdiv, float roughness)
        {
            var rng = new System.Random(seed);
            var (verts, tris) = Icosphere(subdiv);
            Vector3 off = new Vector3((float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f);
            for (int i = 0; i < verts.Count; i++)
            {
                var d = verts[i];
                float n = Fbm(d * 1.3f + off, 4) * roughness;
                // a couple of planar "cleavage" cuts make it read as stone rather than a blob
                float r = 1f + n;
                var p = d * r;
                p = Vector3.Scale(p, new Vector3(size.x * 0.5f, size.y * 0.75f, size.z * 0.5f));
                // flat, slightly buried base: visible height ≈ size.y
                if (p.y < -size.y * 0.25f) p.y = -size.y * 0.25f - (p.y + size.y * 0.25f) * 0.08f;
                p.y += size.y * 0.2f; // pivot near ground, a few cm buried
                verts[i] = p;
            }
            // cleavage planes
            for (int c = 0; c < 2; c++)
            {
                var pn = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.6f, (float)rng.NextDouble() - 0.5f).normalized;
                float dist = Vector3.Scale(pn, size * 0.5f).magnitude * (0.55f + (float)rng.NextDouble() * 0.2f);
                for (int i = 0; i < verts.Count; i++)
                {
                    float h = Vector3.Dot(verts[i] - Vector3.up * size.y * 0.3f, pn);
                    if (h > dist) verts[i] -= pn * (h - dist) * 0.85f;
                }
            }
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return Save(m, name);
        }

        /// <summary>Writes the mesh asset in place (keeps its GUID) and returns the persistent asset.</summary>
        private static Mesh Save(Mesh m, string name)
        {
            EnsureDir(OutMesh);
            string path = $"{OutMesh}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(m, path); return m; }
            existing.Clear();
            EditorUtility.CopySerialized(m, existing);
            Object.DestroyImmediate(m);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static float Fbm(Vector3 p, int oct)
        {
            float a = 0.5f, s = 0f;
            for (int i = 0; i < oct; i++) { s += a * (Perlin3(p) - 0.5f) * 2f; p *= 2.07f; a *= 0.5f; }
            return s;
        }

        private static float Perlin3(Vector3 p)
        {
            float xy = Mathf.PerlinNoise(p.x, p.y), yz = Mathf.PerlinNoise(p.y + 31.7f, p.z), xz = Mathf.PerlinNoise(p.x + 71.3f, p.z + 13.1f);
            return (xy + yz + xz) / 3f;
        }

        private static (List<Vector3>, List<int>) Icosphere(int subdiv)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                    3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdiv; s++)
            {
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    cache[key] = v.Count - 1;
                    return v.Count - 1;
                }
                var nf = new List<int>();
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            return (v, f);
        }

        private static void EnsureDir(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = System.IO.Path.GetDirectoryName(dir).Replace('\\', '/');
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(dir));
        }

        // ------------------------------------------------------------------ materials

        private const string TX = "Assets/ThirdParty/PolyHaven/Textures/";

        public static Material RockMaterial(string name, float moss, Color tint)
        {
            EnsureDir(OutMat);
            string path = $"{OutMat}/{name}.mat";
            var sh = Shader.Find("FromNothing/Rock");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_RockAlbedo", AssetDatabase.LoadAssetAtPath<Texture2D>(TX + "aerial_rocks_02/aerial_rocks_02_diff_2k.jpg"));
            m.SetTexture("_RockNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(TX + "aerial_rocks_02/aerial_rocks_02_nor_gl_2k.jpg"));
            m.SetTexture("_RockARM", AssetDatabase.LoadAssetAtPath<Texture2D>(TX + "aerial_rocks_02/aerial_rocks_02_arm_2k.jpg"));
            m.SetTexture("_MossAlbedo", AssetDatabase.LoadAssetAtPath<Texture2D>(TX + "forest_leaves_02/forest_leaves_02_diff_2k.jpg"));
            m.SetColor("_RockTint", tint);
            m.SetFloat("_MossAmount", moss);
            m.SetFloat("_OreAmount", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material OreMaterial(string ore)
        {
            var m = RockMaterial("M_RockOre_" + ore, 0.15f, new Color(0.9f, 0.9f, 0.9f));
            // (vein colour, darker vein colour, amount, smoothness, metallic, scale)
            (string c1, string c2, float amt, float sm, float met, float sc) spec = ore switch
            {
                "Copper" => ("#3FAE8E", "#1D6B52", 0.85f, 0.55f, 0.1f, 1.6f),   // malachite
                "Tin" => ("#D7DDE2", "#6B7075", 0.8f, 0.7f, 0.6f, 1.9f),        // cassiterite / pale metal
                "Iron" => ("#B0452A", "#5A1E12", 0.9f, 0.35f, 0.25f, 1.4f),      // haematite rust
                "Coal" => ("#2A2725", "#141312", 1.0f, 0.72f, 0.05f, 1.2f),      // glossy black seams
                "Clay" => ("#C2A07A", "#9C7752", 1.0f, 0.2f, 0f, 0.8f),          // tan earthy bands
                _ => ("#F4F7FA", "#BFD6E2", 0.75f, 0.9f, 0f, 2.2f),              // quartz crystals
            };
            ColorUtility.TryParseHtmlString(spec.c1, out var a); ColorUtility.TryParseHtmlString(spec.c2, out var b);
            m.SetColor("_OreColor", a); m.SetColor("_OreColor2", b);
            m.SetFloat("_OreAmount", spec.amt); m.SetFloat("_OreSmoothness", spec.sm); m.SetFloat("_OreMetallic", spec.met); m.SetFloat("_OreScale", spec.sc);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
