// FROM NOTHING - Fundamental Realism: builds the reference scene for a rendering configuration.
//   A = AF6 production URP look (game trees, blade grass, game terrain/water/sky/post)
//   B = redesigned URP (authored trees, photographic grass cards, calibrated materials/lighting)
//   C = HDRP (same content as B with HDRP materials, physically based sky, volumetrics, HDRP water)
// Pipeline-specific work goes through IRefContent (UrpRefContent in the game project, HdrpRefContent in the HDRP
// experiment project), so this file compiles in both projects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Realism.EditorTools
{
    public enum RefConfig { A, B, C, B2 }

    public interface IRefContent
    {
        bool Supports(RefConfig c);
        /// <summary>Sun, sky, volumes, post, ocean, lighting driver; camera components.</summary>
        void SetupEnvironment(RefConfig c, Camera cam);
        Material Terrain(RefConfig c, bool far);
        Material Stream(RefConfig c);
        Material Lit(RefConfig c, string name, Texture2D albedo, Texture2D normal, float smoothness, Vector2 tiling);
        Material Leaves(RefConfig c, string name, Texture2D albedo, Texture2D normal, Color transmission);
        Material GrassCards(RefConfig c, Texture2D atlas, Texture2D normal);
        /// <summary>Config A only: the game's own tree prefab for a species/variant (null when not available).</summary>
        GameObject GameTree(RefWorld.Species s, int variant);
        /// <summary>Config A only: blade-grass kinds and distant-tree kinds of the game.</summary>
        RefDecor.Kind[] GameGrass();
        RefDecor.Kind[] GameFarTrees();
        /// <summary>Photogrammetry prop instance (Poly Haven scan) for a scan id and mesh-name prefix.</summary>
        GameObject Scan(RefConfig c, string id, string variant);
        void Finish(RefConfig c, GameObject root);
    }

    public static class RefBuilder
    {
        public const string Gen = "Assets/Realism/Generated";
        public const string FoliMeshDir = "Assets/Realism/FoliMesh";
        public const string GrassAtlas = "Assets/_Game/Art/Realism/Grass/grass_medium_01_BaseA.png";
        public const string GrassNormal = "Assets/_Game/Art/Realism/Grass/grass_medium_01_nor_gl.png";

        public static IRefContent Content()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types; try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                    if (!t.IsAbstract && typeof(IRefContent).IsAssignableFrom(t)) return (IRefContent)Activator.CreateInstance(t);
            }
            throw new Exception("No IRefContent implementation in this project");
        }

        [MenuItem("From Nothing/Realism/Build Reference A (AF6 URP)")] public static void MenuA() => Build(RefConfig.A);
        [MenuItem("From Nothing/Realism/Build Reference B (redesigned URP)")] public static void MenuB() => Build(RefConfig.B);
        [MenuItem("From Nothing/Realism/Build Reference C (HDRP)")] public static void MenuC() => Build(RefConfig.C);
        [MenuItem("From Nothing/Realism/Build Reference B2 (optimised production B)")] public static void MenuB2() => Build(RefConfig.B2);

        public static string ScenePath(RefConfig c) => $"Assets/Realism/Scenes/Ref_{c}.unity";

        public static string Build(RefConfig cfg)
        {
            var content = Content();
            if (!content.Supports(cfg)) throw new Exception($"config {cfg} not supported by {content.GetType().Name}");
            var log = new System.Text.StringBuilder($"Reference scene {cfg}\n");
            Directory.CreateDirectory(Gen); Directory.CreateDirectory("Assets/Realism/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Reference");

            var camGo = new GameObject("RefCamera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f; cam.nearClipPlane = 0.08f; cam.farClipPlane = 4000f;
            var v0 = RefWorld.Views[0];
            camGo.transform.SetPositionAndRotation(v0.Position, Quaternion.Euler(v0.Pitch, v0.Yaw, 0f));
            camGo.AddComponent<RefCapture>().Label = "ref_" + cfg;
            content.SetupEnvironment(cfg, cam);

            // terrain + stream
            Terrain(root, RefTerrain.Part.Near, content.Terrain(cfg, false), cfg == RefConfig.C);
            Terrain(root, RefTerrain.Part.Far, content.Terrain(cfg, true), cfg == RefConfig.C);
            var streamMat = content.Stream(cfg);
            var stream = Terrain(root, RefTerrain.Part.Stream, streamMat, false);
            stream.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            stream.layer = 4;

            // trees
            var trees = RefWorld.Trees();
            var treesRoot = new GameObject("Trees").transform; treesRoot.SetParent(root.transform);
            Dictionary<RefWorld.Species, GameObject> authored = null;
            if (cfg == RefConfig.B || cfg == RefConfig.C) authored = FoliMeshTrees(content, cfg, log);
            foreach (var p in trees)
            {
                var s = (RefWorld.Species)p.Kind;
                GameObject go;
                if (cfg == RefConfig.A || cfg == RefConfig.B2)
                {
                    var prefab = content.GameTree(s, p.Variant);
                    if (prefab == null) continue;
                    go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, treesRoot);
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                        if (mb.GetType().Name != "TreeDetail") UnityEngine.Object.DestroyImmediate(mb); // keep the LOD-detail switch
                }
                else
                {
                    go = (GameObject)PrefabUtility.InstantiatePrefab(authored[s], treesRoot);
                }
                go.transform.SetPositionAndRotation(p.Position, Quaternion.Euler(0f, p.Yaw, 0f));
                go.transform.localScale = Vector3.one * p.Scale;
            }
            log.AppendLine($"trees {trees.Count}");

            // dense layers
            var grass = new GameObject("Grass").AddComponent<RefDecor>();
            grass.transform.SetParent(root.transform);
            grass.Layer = RefDecor.Source.Grass; grass.MaxDistance = 70f; grass.CellSize = 8f; grass.Shadows = ShadowCastingMode.Off;
            grass.Kinds = cfg == RefConfig.A ? content.GameGrass() : GrassCardKinds(content, cfg);
            var far = new GameObject("FarForest").AddComponent<RefDecor>();
            far.transform.SetParent(root.transform);
            far.Layer = RefDecor.Source.FarTrees; far.MaxDistance = 3000f; far.CellSize = 64f; far.Shadows = ShadowCastingMode.Off;
            far.Kinds = cfg == RefConfig.A || cfg == RefConfig.B2 ? content.GameFarTrees() : FarKinds(authored);

            // forest floor, rocks, roots, stream stones
            Props(root, content, cfg, log);
            Cabin(root, content, cfg);

            if (cfg == RefConfig.B || cfg == RefConfig.B2) root.AddComponent<RefCanopy>();
            content.Finish(cfg, root);
            EditorSceneManager.SaveScene(scene, ScenePath(cfg));
            log.AppendLine("saved " + ScenePath(cfg));
            Debug.Log(log.ToString());
            return log.ToString();
        }

        private static GameObject Terrain(GameObject root, RefTerrain.Part part, Material mat, bool masks)
        {
            var go = new GameObject("Terrain_" + part);
            go.transform.SetParent(root.transform);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var rt = go.AddComponent<RefTerrain>();
            rt.Kind = part; rt.LayerMasks = masks;
            go.GetComponent<MeshFilter>().sharedMesh = RefTerrain.Build(part, masks);
            if (mat == null) mr.enabled = false;
            return go;
        }

        // ------------------------------------------------------------------ FoliMesh trees (B, C)
        private static readonly (RefWorld.Species s, string file, Color trans)[] FoliMesh =
        {
            (RefWorld.Species.Oak, "oak_s67854", new Color(0.31f, 0.48f, 0.18f)),
            (RefWorld.Species.Birch, "birch_s67854", new Color(0.42f, 0.55f, 0.2f)),
            (RefWorld.Species.Spruce, "spruce_s67854", new Color(0.2f, 0.32f, 0.14f)),
        };

        public static Dictionary<RefWorld.Species, GameObject> FoliMeshTrees(IRefContent content, RefConfig cfg, System.Text.StringBuilder log)
        {
            var result = new Dictionary<RefWorld.Species, GameObject>();
            foreach (var (s, file, trans) in FoliMesh)
            {
                var glb = $"{FoliMeshDir}/{file}.glb";
                var imp = GlbImport.Import(glb, $"{Gen}/{file}");
                Texture2D T(string n) => imp.Textures.TryGetValue(n, out var p) ? AssetDatabase.LoadAssetAtPath<Texture2D>(p) : null;
                var mats = new Dictionary<string, Material>();
                foreach (var kv in imp.Materials)
                {
                    string baseName = file.Split('_')[0];
                    string mname = kv.Key;
                    bool leaves = mname.Contains("leaves");
                    string albedo = mname + "_albedo", normal = mname + "_normal";
                    mats[mname] = leaves
                        ? content.Leaves(cfg, $"M_{cfg}_{mname}", T(albedo), T(normal), trans)
                        : content.Lit(cfg, $"M_{cfg}_{mname}", T(albedo), T(normal), 0.12f, Vector2.one);
                }
                var root = new GameObject(file);
                var lodGroup = root.AddComponent<LODGroup>();
                int maxLod = imp.Parts.Max(p => p.Lod);
                var lods = new List<LOD>();
                float[] h = { 0.55f, 0.24f, 0.08f, 0.012f };
                for (int l = 0; l <= maxLod; l++)
                {
                    var rs = new List<Renderer>();
                    foreach (var part in imp.Parts.Where(p => p.Lod == l))
                    {
                        var child = new GameObject(part.Node);
                        child.transform.SetParent(root.transform, false);
                        child.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                        var mr = child.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mats[part.Material];
                        mr.shadowCastingMode = l >= 3 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                        rs.Add(mr);
                    }
                    lods.Add(new LOD(l < h.Length ? h[l] : 0.005f, rs.ToArray()));
                }
                lodGroup.SetLODs(lods.ToArray());
                lodGroup.RecalculateBounds();
                var path = $"{Gen}/Tree_{cfg}_{file}.prefab";
                result[s] = PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEngine.Object.DestroyImmediate(root);
                log.AppendLine($"tree {file}: {imp.Parts.Count} parts, LOD0 tris {imp.Parts.Where(p => p.Lod == 0).Sum(p => p.Mesh.triangles.Length / 3)}");
            }
            return result;
        }

        private static RefDecor.Kind[] FarKinds(Dictionary<RefWorld.Species, GameObject> trees)
        {
            var kinds = new RefDecor.Kind[3];
            foreach (var kv in trees)
            {
                // lowest LOD: bark + leaves combined into one two-submesh mesh
                var lg = kv.Value.GetComponent<LODGroup>();
                var last = lg.GetLODs().Last().renderers;
                var mesh = new Mesh { name = kv.Value.name + "_far" };
                var ci = last.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = Matrix4x4.identity }).ToArray();
                mesh.CombineMeshes(ci, false, false);
                var path = $"{Gen}/{mesh.name}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                kinds[(int)kv.Key] = new RefDecor.Kind { Mesh = mesh, Materials = last.Select(r => r.sharedMaterial).ToArray(), Scale = 1f };
            }
            return kinds;
        }

        // ------------------------------------------------------------------ photographic grass cards (B, C)
        // Clump billboards in the Poly Haven grass_medium_01 atlas (pixel rects in a 1024 image, top-left origin).
        private static readonly RectInt[] Clumps =
        {
            new RectInt(200, 765, 270, 127), new RectInt(602, 778, 236, 107), new RectInt(22, 898, 176, 102),
            new RectInt(248, 908, 260, 92), new RectInt(592, 888, 206, 112),
        };

        private static RefDecor.Kind[] GrassCardKinds(IRefContent content, RefConfig cfg)
        {
            if (AssetImporter.GetAtPath(GrassAtlas) is TextureImporter ti && !ti.mipMapsPreserveCoverage)
            { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.42f; ti.SaveAndReimport(); }
            if (AssetImporter.GetAtPath(GrassNormal) is TextureImporter tn && tn.textureType != TextureImporterType.NormalMap)
            { tn.textureType = TextureImporterType.NormalMap; tn.SaveAndReimport(); }
            var mat = content.GrassCards(cfg, AssetDatabase.LoadAssetAtPath<Texture2D>(GrassAtlas), AssetDatabase.LoadAssetAtPath<Texture2D>(GrassNormal));
            var kinds = new RefDecor.Kind[Clumps.Length];
            for (int k = 0; k < Clumps.Length; k++)
            {
                var r = Clumps[k];
                float height = 0.42f * Mathf.Lerp(0.85f, 1.15f, k / 4f);
                float width = height * r.width / r.height;
                var path = $"{Gen}/GrassCard_{k}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null) { mesh = CardMesh(r, width, height); mesh.name = "GrassCard_" + k; AssetDatabase.CreateAsset(mesh, path); }
                kinds[k] = new RefDecor.Kind { Mesh = mesh, Materials = new[] { mat }, Scale = 1f };
            }
            return kinds;
        }

        /// <summary>Three vertical quads crossing at 60 degrees; normals bent toward up so clumps shade like a canopy.</summary>
        private static Mesh CardMesh(RectInt r, float w, float h)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var col = new List<Color>();
            float u0 = r.x / 1024f, u1 = (r.x + r.width) / 1024f, vb = 1f - (r.y + r.height) / 1024f, vt = 1f - r.y / 1024f;
            for (int q = 0; q < 3; q++)
            {
                float a = q * 60f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (w * 0.5f);
                var face = Vector3.Cross(dir.normalized, Vector3.up);
                var nn = (face * 0.35f + Vector3.up).normalized;
                int b = v.Count;
                v.Add(-dir + Vector3.down * 0.03f); v.Add(dir + Vector3.down * 0.03f); v.Add(dir + Vector3.up * h); v.Add(-dir + Vector3.up * h);
                for (int i = 0; i < 4; i++) n.Add(nn);
                uv.Add(new Vector2(u0, vb)); uv.Add(new Vector2(u1, vb)); uv.Add(new Vector2(u1, vt)); uv.Add(new Vector2(u0, vt));
                col.Add(new Color(q * 0.3f, 0, 0, 1)); col.Add(new Color(q * 0.3f, 0, 0, 1)); col.Add(new Color(q * 0.3f, 1, 0, 1)); col.Add(new Color(q * 0.3f, 1, 0, 1));
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ props
        // kind -> (scan id, mesh variant prefixes, scale)
        private static readonly (string id, string[] variants, float scale, float sink)[] PropKinds =
        {
            ("fern_02", new[] { "fern_02_a", "fern_02_b", "fern_02_c", "fern_02_d" }, 1.6f, 0.0f),              // 0 fern
            ("shrub_02", new[] { "shrub_02_a", "shrub_02_b", "shrub_02_c", "shrub_02_d" }, 0.7f, 0.02f),         // 1 shrub
            ("rock_moss_set_01", new[] { "rock_moss_set_01_rock01", "rock_moss_set_01_rock03", "rock_moss_set_01_rock04", "rock_moss_set_01_rock06" }, 0.55f, 0.3f), // 2 moss rock
            ("rock_07", new[] { "rock_07" }, 2.2f, 0.25f),                                                     // 3 small rock
            ("dry_branches_medium_01", new[] { "dry_branches_medium_01_a", "dry_branches_medium_01_b", "dry_branches_medium_01_c" }, 1.1f, 0.03f), // 4 branches
            ("tree_stump_01", new[] { "tree_stump_01" }, 0.85f, 0.12f),                                         // 5 stump
            ("dead_tree_trunk", new[] { "dead_tree_trunk" }, 1.1f, 0.22f),                                     // 6 fallen trunk
            ("root_cluster_01", new[] { "root_cluster_01" }, 0.6f, 0.35f),                                     // 7 roots
            ("stone_01", new[] { "stone_01", "rock_09" }, 3.2f, 0.35f),                                        // 8 stream stone
            ("nettle_plant", new[] { "nettle_plant_tall_a", "nettle_plant_tall_b", "nettle_plant_medium_a", "nettle_plant_medium_b" }, 3.6f, 0.0f), // 9 herb
        };

        private static void Props(GameObject root, IRefContent content, RefConfig cfg, System.Text.StringBuilder log)
        {
            var parent = new GameObject("ForestFloor").transform; parent.SetParent(root.transform);
            int n = 0;
            foreach (var p in RefWorld.Props())
            {
                var k = PropKinds[p.Kind];
                string variant = k.variants[p.Variant % k.variants.Length];
                string id = variant.StartsWith("rock_09") ? "rock_09" : k.id;
                var go = content.Scan(cfg, id, variant);
                if (go == null) continue;
                go.transform.SetParent(parent, true);
                float s = p.Scale * k.scale;
                go.transform.localScale = Vector3.one * s;
                float hgt = 0.3f; var rr = go.GetComponentInChildren<Renderer>(); if (rr) hgt = rr.bounds.size.y;
                go.transform.SetPositionAndRotation(p.Position - Vector3.up * hgt * k.sink, Quaternion.Euler(0f, p.Yaw, 0f));
                n++;
            }
            log.AppendLine($"props {n}");
        }

        // ------------------------------------------------------------------ primitive log shelter + fire ring
        private static void Cabin(GameObject root, IRefContent content, RefConfig cfg)
        {
            var barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Realism/Textures/pine_bark_diff.jpg");
            var barkNor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Realism/Textures/pine_bark_nor_gl.jpg");
            var woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Realism/Textures/weathered_planks_diff.jpg");
            var woodNor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Realism/Textures/weathered_planks_nor_gl.jpg");
            var bark = content.Lit(cfg, $"M_{cfg}_CabinBark", barkTex, barkNor, 0.1f, new Vector2(1f, 2f));
            var planks = content.Lit(cfg, $"M_{cfg}_CabinPlanks", woodTex, woodNor, 0.15f, new Vector2(1f, 1f));
            var cabin = new GameObject("Shelter").transform;
            cabin.SetParent(root.transform);
            var c = RefWorld.Cabin;
            float gy = Mathf.Min(RefWorld.Height(c.x - 2f, c.y - 1.5f), RefWorld.Height(c.x + 2f, c.y - 1.5f), RefWorld.Height(c.x - 2f, c.y + 1.5f), RefWorld.Height(c.x + 2f, c.y + 1.5f));
            cabin.SetPositionAndRotation(new Vector3(c.x, gy, c.y), Quaternion.Euler(0f, RefWorld.CabinYaw, 0f));
            void Log(Vector3 a, Vector3 b, float r, Material m)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(cabin, false);
                go.transform.localPosition = (a + b) * 0.5f;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                go.transform.localScale = new Vector3(r * 2f, (b - a).magnitude * 0.5f, r * 2f);
                go.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            const float W = 2.2f, D = 1.6f;
            // corner posts
            foreach (var (x, z, h) in new[] { (-W, -D, 2.1f), (W, -D, 2.1f), (-W, D, 1.4f), (W, D, 1.4f) }) Log(new Vector3(x, -0.4f, z), new Vector3(x, h, z), 0.11f, bark);
            // stacked back and side walls (back = +z, lower side)
            for (int i = 0; i < 6; i++)
            {
                float y = 0.12f + i * 0.22f;
                Log(new Vector3(-W - 0.25f, y, D), new Vector3(W + 0.25f, y, D), 0.115f, bark);
                if (i < 5) { Log(new Vector3(-W, y + 0.1f, -D - 0.2f), new Vector3(-W, y + 0.1f, D + 0.2f), 0.1f, bark); Log(new Vector3(W, y + 0.1f, -D - 0.2f), new Vector3(W, y + 0.1f, D + 0.2f), 0.1f, bark); }
            }
            // sloped roof of split planks on two purlins
            Log(new Vector3(-W - 0.4f, 2.15f, -D), new Vector3(W + 0.4f, 2.15f, -D), 0.09f, bark);
            Log(new Vector3(-W - 0.4f, 1.45f, D), new Vector3(W + 0.4f, 1.45f, D), 0.09f, bark);
            for (int i = 0; i < 12; i++)
            {
                float x = -W - 0.25f + i * ((2f * W + 0.5f) / 11f);
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(plank.GetComponent<Collider>());
                plank.transform.SetParent(cabin, false);
                plank.transform.localPosition = new Vector3(x, 1.88f + 0.04f * (i % 2), 0f);
                plank.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(0.7f, 2f * D) * Mathf.Rad2Deg, (i * 37 % 7) - 3f, 0f);
                plank.transform.localScale = new Vector3(0.36f, 0.05f, 2f * D + 0.9f);
                plank.GetComponent<MeshRenderer>().sharedMaterial = planks;
            }
            // fire ring in front of the shelter
            var fire = new Vector3(0f, 0f, -D - 1.8f);
            for (int i = 0; i < 9; i++)
            {
                var stone = content.Scan(cfg, "stone_01", "stone_01");
                if (stone == null) break;
                float a = i / 9f * Mathf.PI * 2f;
                stone.transform.SetParent(cabin, false);
                stone.transform.localPosition = fire + new Vector3(Mathf.Cos(a) * 0.55f, -0.05f, Mathf.Sin(a) * 0.55f);
                stone.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
                stone.transform.localScale = Vector3.one * 2.2f;
            }
            Log(fire + new Vector3(-0.35f, 0.08f, -0.1f), fire + new Vector3(0.3f, 0.12f, 0.15f), 0.06f, bark);
            Log(fire + new Vector3(-0.1f, 0.08f, -0.35f), fire + new Vector3(0.12f, 0.14f, 0.32f), 0.055f, bark);
        }
    }
}
