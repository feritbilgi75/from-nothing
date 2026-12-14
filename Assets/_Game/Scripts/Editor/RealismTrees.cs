// FROM NOTHING - Realism production integration: authored FoliMesh trees for the game's broadleaf, birch and pine
// families. Only the visual children of the existing tree prefabs are replaced (root, collider, FeatureView, layer,
// ids and saves are untouched). Per tree: 5 LOD levels re-combined from the authored LODs (no mesh simplification),
// and an 8-view impostor (albedo + view-space normal atlas) baked here, used as the last LOD and by the world
// streamer's instanced distant forest.
//   L0 leaves LOD0 + bark (full LOD0 on Ultra+, authored LOD1 bark otherwise; TreeDetail)  ~19-24 k / 60-155 k tris
//   L1 authored LOD1 (~10-14 k)   L2 authored LOD2 (~3.5-4 k)   L3 authored LOD3 (~1 k)   L4 impostor (2 tris)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FromNothing.Game;
using FromNothing.Realism.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.EditorTools
{
    public static class RealismTrees
    {
        public const string Src = "Assets/Realism/FoliMesh";
        public const string Out = "Assets/_Game/Art/Realism/Trees";
        public const int Views = 8, Cols = 4, Rows = 2, Frame = 512;

        private sealed class Species
        {
            public string File;
            public Color Translucency;
            public readonly Mesh[] Bark = new Mesh[4];
            public readonly Mesh[] Leaves = new Mesh[4];
            public Material BarkMat, LeavesMat, ImpostorMat;
            public Mesh ImpostorQuad;
            public Vector3 TrunkBase;   // authored-mesh space
            public float Height, TrunkRadius, MinY;
        }

        private static readonly Dictionary<TreeGenerator.Species, Species> Cache = new Dictionary<TreeGenerator.Species, Species>();

        public static bool Supports(TreeGenerator.Species s) =>
            (s == TreeGenerator.Species.Broadleaf || s == TreeGenerator.Species.Birch || s == TreeGenerator.Species.Pine) && File.Exists($"{Src}/{FileFor(s)}.glb");

        private static string FileFor(TreeGenerator.Species s) =>
            s == TreeGenerator.Species.Broadleaf ? "oak_s67854" : s == TreeGenerator.Species.Birch ? "birch_s67854" : "spruce_s67854";

        public static void ClearCache() => Cache.Clear();

        private static Species Load(TreeGenerator.Species s)
        {
            if (Cache.TryGetValue(s, out var sp)) return sp;
            sp = new Species { File = FileFor(s) };
            sp.Translucency = s == TreeGenerator.Species.Birch ? new Color(0.42f, 0.55f, 0.2f) : s == TreeGenerator.Species.Pine ? new Color(0.2f, 0.32f, 0.14f) : new Color(0.31f, 0.48f, 0.18f);
            string dir = $"{Out}/{sp.File}";
            Directory.CreateDirectory(dir);
            var imp = GlbImport.Import($"{Src}/{sp.File}.glb", dir);
            foreach (var p in imp.Parts)
            {
                if (p.Lod > 3) continue;
                if (p.Kind.StartsWith("leaves")) sp.Leaves[p.Lod] = p.Mesh;
                else if (p.Kind == "bark") sp.Bark[p.Lod] = p.Mesh;
                // secondary bark parts (e.g. oak "bark2", 45 triangles with their own texture) are left out
            }
            Texture2D T(string n) => imp.Textures.TryGetValue(n, out var path) ? AssetDatabase.LoadAssetAtPath<Texture2D>(path) : null;
            string species = sp.File.Split('_')[0];
            sp.BarkMat = Mat($"{dir}/M_{species}_Bark.mat", "Universal Render Pipeline/Lit", m =>
            {
                m.SetTexture("_BaseMap", T($"{species}_bark_albedo")); m.SetTexture("_BumpMap", T($"{species}_bark_normal")); m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_Metallic", 0f);
                // the authored bark albedo is very light (reads white under daylight); calibrated toward real bark
                // reflectance (~0.15-0.3), birch keeps its pale bark
                m.SetColor("_BaseColor", species == "birch" ? new Color(0.88f, 0.87f, 0.85f) : new Color(0.78f, 0.75f, 0.71f));
            });
            sp.LeavesMat = Mat($"{dir}/M_{species}_Leaves.mat", "FromNothing/Foliage", m =>
            {
                m.SetTexture("_BaseMap", T($"{species}_leaves_albedo")); m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Cutoff", 0.5f); m.SetFloat("_Smoothness", 0.22f); m.SetFloat("_Translucency", 0.6f);
                m.SetColor("_TranslucencyColor", sp.Translucency * 1.6f); m.SetFloat("_WindStrength", 0.05f); m.SetFloat("_Flutter", 0.015f);
            });
            // trunk base, size, trunk radius (authored LOD0 space)
            var bv = sp.Bark[0].vertices;
            var low = bv.Where(v => v.y < 0.6f).ToArray();
            sp.TrunkBase = low.Length > 0 ? new Vector3(low.Average(v => v.x), 0f, low.Average(v => v.z)) : Vector3.zero;
            var ring = bv.Where(v => v.y > 0.4f && v.y < 1.4f).Select(v => new Vector2(v.x - sp.TrunkBase.x, v.z - sp.TrunkBase.z).magnitude).OrderBy(d => d).ToArray();
            sp.TrunkRadius = ring.Length > 0 ? ring[(int)(ring.Length * 0.85f)] : 0.35f;
            var b = sp.Bark[0].bounds; b.Encapsulate(sp.Leaves[0].bounds);
            sp.MinY = b.min.y; sp.Height = b.max.y - b.min.y;
            BakeImpostor(sp, dir, species);
            Cache[s] = sp;
            return sp;
        }

        private static Mesh Merge(Mesh a, Mesh b, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            var m = new Mesh { indexFormat = IndexFormat.UInt32, name = Path.GetFileNameWithoutExtension(path) };
            m.CombineMeshes(new[] { new CombineInstance { mesh = a, transform = Matrix4x4.identity }, new CombineInstance { mesh = b, transform = Matrix4x4.identity } }, true, false);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material Mat(string path, string shader, System.Action<Material> setup)
        {
            var sh = Shader.Find(shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            setup(m);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ impostor bake

        private static void BakeImpostor(Species sp, string dir, string species)
        {
            string albedoPath = $"{dir}/T_{species}_ImpostorAlbedo.png", normalPath = $"{dir}/T_{species}_ImpostorNormal.png";
            // frame: square, centred on the trunk axis, from the lowest point up
            float radius = 0f;
            foreach (var mesh in new[] { sp.Bark[1], sp.Leaves[0] })
                foreach (var v in mesh.vertices) radius = Mathf.Max(radius, new Vector2(v.x - sp.TrunkBase.x, v.z - sp.TrunkBase.z).magnitude);
            float S = Mathf.Max(radius * 2f, sp.Height) * 1.04f;
            if (!File.Exists(albedoPath) || !File.Exists(normalPath))
            {
                var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    var bake = new Material(Shader.Find("Hidden/FromNothing/ImpostorBake"));
                    var barkB = new Material(bake); barkB.SetTexture("_BaseMap", sp.BarkMat.GetTexture("_BaseMap")); barkB.SetTexture("_BumpMap", sp.BarkMat.GetTexture("_BumpMap")); barkB.SetFloat("_UseAlpha", 0f); barkB.SetColor("_Tint", sp.BarkMat.GetColor("_BaseColor"));
                    var leafB = new Material(bake); leafB.SetTexture("_BaseMap", sp.LeavesMat.GetTexture("_BaseMap")); leafB.SetFloat("_Cutoff", 0.5f); leafB.SetFloat("_UseAlpha", 1f); leafB.SetFloat("_CrownAO", 1f);
                    var lb = sp.Leaves[0].bounds;
                    leafB.SetFloat("_SphereBlend", 0.8f);
                    leafB.SetVector("_CrownCenter", new Vector4(lb.center.x - sp.TrunkBase.x, lb.center.y, lb.center.z - sp.TrunkBase.z, Mathf.Max(lb.extents.x, lb.extents.z)));
                    var root = new GameObject("Bake");
                    SceneManager(root, scene);
                    foreach (var (mesh, mat) in new[] { (sp.Bark[1], barkB), (sp.Leaves[0], leafB) })
                    {
                        var c = new GameObject("part");
                        c.transform.SetParent(root.transform, false);
                        c.transform.localPosition = -sp.TrunkBase;
                        c.AddComponent<MeshFilter>().sharedMesh = mesh;
                        c.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    }
                    var camGo = new GameObject("BakeCam");
                    SceneManager(camGo, scene);
                    var cam = camGo.AddComponent<Camera>();
                    cam.scene = scene; cam.orthographic = true; cam.orthographicSize = S * 0.5f;
                    cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
                    cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f; cam.allowHDR = false; cam.allowMSAA = false;
                    var center = new Vector3(0f, sp.MinY + S * 0.5f, 0f);
                    var albedo = new Texture2D(Cols * Frame, Rows * Frame, TextureFormat.RGBA32, false, false);
                    var normal = new Texture2D(Cols * Frame, Rows * Frame, TextureFormat.RGBA32, false, true);
                    for (int pass = 0; pass < 2; pass++)
                    {
                        barkB.SetFloat("_Mode", pass); leafB.SetFloat("_Mode", pass);
                        var rt = new RenderTexture(Frame, Frame, 24, RenderTextureFormat.ARGB32, pass == 0 ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                        cam.targetTexture = rt;
                        var dst = pass == 0 ? albedo : normal;
                        for (int k = 0; k < Views; k++)
                        {
                            float a = k * Mathf.PI * 2f / Views;
                            var dirToCam = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                            cam.transform.position = center + dirToCam * 80f;
                            cam.transform.rotation = Quaternion.LookRotation(-dirToCam, Vector3.up);
                            cam.Render();
                            RenderTexture.active = rt;
                            int col = k % Cols, row = k / Cols;
                            dst.ReadPixels(new Rect(0, 0, Frame, Frame), col * Frame, (Rows - 1 - row) * Frame);
                            RenderTexture.active = null;
                        }
                        dst.Apply();
                        cam.targetTexture = null; Object.DestroyImmediate(rt);
                    }
                    Dilate(albedo, normal);
                    File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
                    File.WriteAllBytes(normalPath, normal.EncodeToPNG());
                    Object.DestroyImmediate(albedo); Object.DestroyImmediate(normal);
                    Object.DestroyImmediate(barkB); Object.DestroyImmediate(leafB); Object.DestroyImmediate(bake);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
                AssetDatabase.ImportAsset(albedoPath); AssetDatabase.ImportAsset(normalPath);
                var ta = (TextureImporter)AssetImporter.GetAtPath(albedoPath);
                ta.alphaIsTransparency = true; ta.mipMapsPreserveCoverage = true; ta.alphaTestReferenceValue = 0.45f; ta.wrapMode = TextureWrapMode.Clamp; ta.SaveAndReimport();
                var tn = (TextureImporter)AssetImporter.GetAtPath(normalPath);
                tn.sRGBTexture = false; tn.wrapMode = TextureWrapMode.Clamp; tn.SaveAndReimport();
            }
            sp.ImpostorMat = Mat($"{dir}/M_{species}_Impostor.mat", "FromNothing/TreeImpostor", m =>
            {
                m.SetTexture("_AlbedoAtlas", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
                m.SetTexture("_NormalAtlas", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                m.SetVector("_Grid", new Vector4(Cols, Rows, Views, 0));
                m.SetVector("_Size", new Vector4(S, S, sp.MinY, 0));
                m.SetFloat("_Cutoff", 0.45f);
                m.SetColor("_TranslucencyColor", sp.Translucency * 1.6f);
                m.SetFloat("_Brightness", 1.1f);
            });
            string quadPath = $"{dir}/{species}_ImpostorQuad.asset";
            var quad = AssetDatabase.LoadAssetAtPath<Mesh>(quadPath);
            if (quad == null)
            {
                quad = new Mesh { name = species + "_ImpostorQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(0.5f, 1, 0), new Vector3(-0.5f, 1, 0) };
                quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                quad.normals = Enumerable.Repeat(Vector3.back, 4).ToArray();
                quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                AssetDatabase.CreateAsset(quad, quadPath);
            }
            // the shader billboards and scales the unit quad; bounds must cover the whole tree from every side
            quad.bounds = new Bounds(new Vector3(0f, sp.MinY + S * 0.5f, 0f), new Vector3(S, S, S));
            EditorUtility.SetDirty(quad);
            sp.ImpostorQuad = quad;
        }

        private static void SceneManager(GameObject go, UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);

        /// <summary>Pushes opaque colours into transparent texels so mipmaps and bilinear filtering do not pull in black.</summary>
        private static void Dilate(Texture2D albedo, Texture2D normal)
        {
            int w = albedo.width, h = albedo.height;
            var a = albedo.GetPixels32(); var n = normal.GetPixels32();
            var filled = new bool[a.Length];
            for (int i = 0; i < a.Length; i++) filled[i] = a[i].a > 10;
            for (int pass = 0; pass < 12; pass++)
            {
                var next = (bool[])filled.Clone();
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (filled[i]) continue;
                    int r = 0, g = 0, bb = 0, nr = 0, ng = 0, nb = 0, c = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                        int j = yy * w + xx;
                        if (!filled[j]) continue;
                        r += a[j].r; g += a[j].g; bb += a[j].b; nr += n[j].r; ng += n[j].g; nb += n[j].b; c++;
                    }
                    if (c == 0) continue;
                    a[i] = new Color32((byte)(r / c), (byte)(g / c), (byte)(bb / c), 0);
                    n[i] = new Color32((byte)(nr / c), (byte)(ng / c), (byte)(nb / c), 0);
                    next[i] = true;
                }
                filled = next;
            }
            for (int i = 0; i < a.Length; i++) if (!filled[i]) { a[i] = new Color32(60, 70, 45, 0); n[i] = new Color32(128, 128, 255, 0); }
            albedo.SetPixels32(a); albedo.Apply(); normal.SetPixels32(n); normal.Apply();
        }

        // ------------------------------------------------------------------ prefab visual replacement

        /// <summary>Replaces the visual children of an existing tree prefab with the authored tree. Called by
        /// ContentBuilder after the root (collider, FeatureView, layer) has been created from the procedural mesh.</summary>
        public static GameObject Apply(string prefabPath, TreeGenerator.Species species, int variant)
        {
            var sp = Load(species);
            var (procMesh, _) = TreeGenerator.Tree(species, variant);
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var oldModel = root.transform.Find("Model");
                float target = procMesh.bounds.size.y * (oldModel != null ? oldModel.localScale.y : 1f);
                // slightly larger than the procedural trees (they read small next to authored crowns), clamp extremes
                float scale = Mathf.Clamp(target * 1.12f / sp.Height, 0.25f, 2f);
                foreach (Transform c in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
                var tilt = variant == 7 ? Quaternion.Euler(5f, 0f, 3f) : Quaternion.identity; // leaning variant
                int layer = root.layer;
                GameObject Part(string name, Transform parent, Mesh mesh, Material mat, ShadowCastingMode shadows)
                {
                    var go = new GameObject(name) { layer = layer };
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat; mr.shadowCastingMode = shadows;
                    return go;
                }
                Transform Level(string name)
                {
                    var t = new GameObject(name) { layer = layer }.transform;
                    t.SetParent(root.transform, false);
                    t.localRotation = tilt;
                    t.localScale = Vector3.one * scale;
                    t.localPosition = tilt * (-sp.TrunkBase * scale);
                    return t;
                }
                var lods = new List<LOD>();
                float[] h = { 0.6f, 0.3f, 0.12f, 0.045f };
                for (int l = 0; l < 4; l++)
                {
                    var t = Level(l == 0 ? "Model" : $"ModelLOD{l}");
                    // Shadows: the near LODs cast through a ShadowsOnly proxy of the authored LOD3 (~1 k triangles)
                    // instead of their 20 k+ alpha-tested meshes in every cascade; dappled shadow shapes are unchanged.
                    var shadows = l == 3 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    var bark = Part("Bark", t, l == 0 ? sp.Bark[1] : sp.Bark[l], sp.BarkMat, shadows);
                    var leaves = Part("Leaves", t, sp.Leaves[l], sp.LeavesMat, shadows);
                    var levelRenderers = new List<Renderer> { bark.GetComponent<Renderer>(), leaves.GetComponent<Renderer>() };
                    if (l < 3)
                    {
                        levelRenderers.Add(Part("ShadowBark", t, sp.Bark[3], sp.BarkMat, ShadowCastingMode.ShadowsOnly).GetComponent<Renderer>());
                        levelRenderers.Add(Part("ShadowLeaves", t, sp.Leaves[3], sp.LeavesMat, ShadowCastingMode.ShadowsOnly).GetComponent<Renderer>());
                    }
                    if (l == 0)
                    {
                        foreach (var old in root.GetComponents<TreeDetail>()) Object.DestroyImmediate(old);
                        var td = root.AddComponent<TreeDetail>();
                        td.Bark = bark.GetComponent<MeshFilter>(); td.Full = sp.Bark[0]; td.Lite = sp.Bark[1];
                    }
                    lods.Add(new LOD(h[l], levelRenderers.ToArray()));
                }
                var impT = new GameObject("Impostor") { layer = layer }.transform;
                impT.SetParent(root.transform, false); impT.localScale = Vector3.one * scale;
                var imp = Part("Quad", impT, sp.ImpostorQuad, sp.ImpostorMat, ShadowCastingMode.Off);
                lods.Add(new LOD(0.004f, new[] { imp.GetComponent<Renderer>() }));
                if (!root.TryGetComponent<LODGroup>(out var group)) group = root.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = false;
                var arr = lods.ToArray();
                for (int i = 0; i < arr.Length; i++) arr[i].fadeTransitionWidth = 0.15f;
                group.SetLODs(arr);
                group.RecalculateBounds();
                // instanced distant forest (WorldStreamer): the same impostor, inactive child outside the LODGroup
                var far = new GameObject("ModelFar") { layer = layer };
                far.transform.SetParent(root.transform, false); far.transform.localScale = Vector3.one * scale;
                far.AddComponent<MeshFilter>().sharedMesh = sp.ImpostorQuad;
                far.AddComponent<MeshRenderer>().sharedMaterial = sp.ImpostorMat;
                far.SetActive(false);
                // trunk collider from the authored trunk (gameplay interaction stays on the trunk)
                if (root.TryGetComponent<CapsuleCollider>(out var cap))
                {
                    cap.radius = Mathf.Clamp(sp.TrunkRadius * scale, 0.2f, 0.7f);
                    cap.height = Mathf.Min(sp.Height * scale, 5f);
                    cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
