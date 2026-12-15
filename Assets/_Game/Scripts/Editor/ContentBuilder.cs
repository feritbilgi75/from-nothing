using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Reproducible content pipeline. Regenerates palette materials, normalised prefabs, data definitions, icons,
    /// network prefabs and the game scene from source assets. Existing assets are updated in place (GUIDs stay
    /// stable) so references and saves remain valid across rebuilds.
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string Root = "Assets/_Game";
        public const string MatDir = Root + "/Art/Materials";
        public const string MeshDir = Root + "/Art/Models";
        public const string IconDir = Root + "/Art/Icons";
        public const string PrefabRes = Root + "/Prefabs/Resources";
        public const string PrefabItems = Root + "/Prefabs/Items";
        public const string DataDir = Root + "/Data";
        public const string QN = "Assets/ThirdParty/Quaternius_UltimateNature/FBX/";
        public const string KS = "Assets/ThirdParty/Kenney_SurvivalKit/Models/FBX format/";
        public const string KN = "Assets/ThirdParty/Kenney_NatureKit/Models/FBX format/";
        public const string KF = "Assets/ThirdParty/Kenney_FoodKit/Models/FBX format/";

        public const int FoliageLayer = 8;

        [MenuItem("From Nothing/Build/Rebuild All Content")]
        public static void BuildAll()
        {
            EnsureFolders();
            EnsureLayersAndTags();
            BuildMaterials();
            BuildAgeMaterials();
            BuildProceduralMeshes();
            BuildResourcePrefabs();
            BuildAgeResourcePrefabs();
            BuildItemPrefabs();
            BuildAgeItemPrefabs();
            BuildBuildablePrefabs();
            BuildAudioLibrary();
            BuildData();
            BuildCharacter();
            BuildNetworkPrefabs();
            BuildScene();
            RenderIcons();
            ViewModelTools.BuildCatalog();
            BuildData(); // re-run so definitions pick up freshly rendered icons
            AssetDatabase.SaveAssets();
            Debug.Log("[ContentBuilder] Rebuild complete.");
        }

        private static void EnsureFolders()
        {
            foreach (var d in new[] { MatDir, MeshDir, IconDir, PrefabRes, PrefabItems, DataDir + "/Items", DataDir + "/Recipes", DataDir + "/Resources", Root + "/Prefabs/Players", Root + "/Prefabs/Network", Root + "/Scenes", Root + "/Art/Animations" })
                Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ layers & tags

        public static void EnsureLayersAndTags()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = tm.FindProperty("tags");
            bool hasTag = false;
            for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == "MenuCamera") hasTag = true;
            if (!hasTag) { tags.InsertArrayElementAtIndex(tags.arraySize); tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "MenuCamera"; }
            var layers = tm.FindProperty("layers");
            layers.GetArrayElementAtIndex(FoliageLayer).stringValue = "Foliage";
            tm.ApplyModifiedPropertiesWithoutUndo();
            // Players walk through small plants / loose items but rays still hit them.
            Physics.IgnoreLayerCollision(2, FoliageLayer, true);
            Physics.IgnoreLayerCollision(0, FoliageLayer, true);
        }

        // ------------------------------------------------------------------ materials

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        public static Material Mat(string name, string hex, float wind = 0f, float vertexColor = 0f, Texture tex = null, string shader = "FromNothing/StylizedLit")
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Hex(hex));
            if (m.HasProperty("_WindStrength")) m.SetFloat("_WindStrength", wind);
            if (m.HasProperty("_VertexColorStrength")) m.SetFloat("_VertexColorStrength", vertexColor);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }

        public static Material M(string name) => Mats.TryGetValue(name, out var m) ? m : AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");

        public static void BuildMaterials()
        {
            var survivalAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(KS + "Textures/colormap.png");
            var foodAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(KF + "Textures/colormap.png");

            // PBR library first: MeshKit maps palette materials onto it, and it owns the terrain material.
            MaterialLibrary.BuildAll();
            Mats["M_Terrain"] = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Terrain.mat");
            Mat("M_Bark", "#8A6243");
            Mat("M_WoodLight", "#B88B5E");
            Mat("M_WoodDark", "#6F4C33");
            Mat("M_BarkBirch", "#EDE8DC");
            Mat("M_BarkDark", "#4D4A47");
            Mat("M_Leaf", "#8FBF5F", wind: 1f);
            Mat("M_LeafDark", "#6A9A4A", wind: 1f);
            Mat("M_LeafBirch", "#B3CC66", wind: 1.2f);
            Mat("M_LeafPine", "#5F9A68", wind: 0.6f);
            Mat("M_LeafPalm", "#86C25A", wind: 1.2f);
            Mat("M_Bush", "#82B65A", wind: 2.5f);
            Mat("M_Grass", "#9CC765", wind: 5f);
            Mat("M_Moss", "#8DB860");
            Mat("M_Rock", "#A9A79F");
            Mat("M_RockDark", "#8E8C86");
            Mat("M_Berry", "#D9475A");
            Mat("M_FlowerBlue", "#6EC6E0", wind: 4f);
            Mat("M_FlowerYellow", "#F2C94C", wind: 4f);
            Mat("M_MushroomTop", "#C9746A");
            Mat("M_MushroomBottom", "#E9D8C4");
            Mat("M_Metal", "#929B9E");
            Mat("M_MetalLight", "#B9BEBF");
            Mat("M_Red", "#C45A4A");
            Mat("M_Fiber", "#D8C27A");
            Mat("M_Kenney", "#FFFFFF", tex: survivalAtlas);
            Mat("M_KenneyFood", "#FFFFFF", tex: foodAtlas);
            var particles = Mat("M_Particles", "#FFFFFF");
            particles.SetFloat("_WrapLighting", 0.8f);

            var water = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Water.mat");
            var wsh = Shader.Find("FromNothing/StylizedWater");
            if (water == null) { water = new Material(wsh); AssetDatabase.CreateAsset(water, $"{MatDir}/M_Water.mat"); }
            water.shader = wsh;
            // Physically motivated water (FN_StylizedWater): deep scatter colour + Beer-Lambert absorption per channel.
            water.SetColor("_ScatterColor", new Color(0.05f, 0.22f, 0.30f));
            water.SetColor("_ShallowTint", new Color(0.55f, 0.85f, 0.80f));
            water.SetVector("_Absorption", new Vector4(0.42f, 0.11f, 0.075f, 0f));
            water.renderQueue = 2990;
            EditorUtility.SetDirty(water);
            Mats["M_Water"] = water;

            var sky = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Sky.mat");
            var ssh = Shader.Find("FromNothing/StylizedSky");
            if (sky == null) { sky = new Material(ssh); AssetDatabase.CreateAsset(sky, $"{MatDir}/M_Sky.mat"); }
            sky.shader = ssh;
            EditorUtility.SetDirty(sky);
            Mats["M_Sky"] = sky;
            EnsureGrassBladeMaterial();
        }

        /// <summary>Instanced blade-grass material, loaded at runtime from Resources by the world streamer.</summary>
        public static Material EnsureGrassBladeMaterial()
        {
            const string dir = "Assets/_Game/Prefabs/Resources/FN";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Game/Prefabs/Resources", "FN");
            string path = dir + "/M_GrassBlades.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("FromNothing/Grass");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_RootColor", new Color(0.15f, 0.2f, 0.055f));
            m.SetColor("_TipColor", new Color(0.30f, 0.42f, 0.11f));
            m.SetColor("_DryColor", new Color(0.52f, 0.47f, 0.24f));
            m.SetFloat("_NormalUp", 0.75f);
            m.SetFloat("_Dryness", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Source material name → palette material. Context overrides apply per prefab family.</summary>
        public static Material Remap(string sourceName, Dictionary<string, string> overrides)
        {
            // Normalise importer-duplicated names such as "White.001" or "Green (Instance)".
            int dot = sourceName.LastIndexOf('.');
            if (dot > 0 && int.TryParse(sourceName.Substring(dot + 1), out _)) sourceName = sourceName.Substring(0, dot);
            sourceName = sourceName.Replace(" (Instance)", "");
            if (overrides != null && overrides.TryGetValue(sourceName, out var o)) return M(o);
            switch (sourceName)
            {
                case "Wood": return M("M_Bark");
                case "LightWood": return M("M_WoodLight");
                case "DarkWood": return M("M_WoodDark");
                case "Green": return M("M_Leaf");
                case "DarkGreen": return M("M_LeafDark");
                case "White": return M("M_BarkBirch");
                case "Black": return M("M_BarkDark");
                case "Rock": case "stone": case "_defaultMat": return M("M_Rock");
                case "Berry": return M("M_Berry");
                case "Cyan": return M("M_FlowerBlue");
                case "Yellow": return M("M_FlowerYellow");
                case "Mushroom_Top": return M("M_MushroomTop");
                case "Mushroom_Bottom": return M("M_MushroomBottom");
                case "LightGrey": return M("M_MetalLight");
                case "Grey": return M("M_Metal");
                case "Red": return M("M_Red");
                case "colormap": return M("M_Kenney");
                default: return null; // caller falls back to a converted copy
            }
        }

        /// <summary>Fallback for unknown source materials: converted copy on the stylized shader keeping colour/texture.</summary>
        public static Material ConvertedCopy(Material src, float wind)
        {
            string name = "M_Src_" + src.name.Replace(" ", "_").Replace("/", "_") + (wind > 0 ? "_Wind" : "");
            if (Mats.TryGetValue(name, out var cached)) return cached;
            var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
            var col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.color;
            return Mat(name, "#" + ColorUtility.ToHtmlStringRGB(col), wind, 0f, tex);
        }

        // ------------------------------------------------------------------ procedural meshes

        public static Mesh StickMesh, CoilMesh;

        public static void BuildProceduralMeshes()
        {
            StickMesh = SaveMesh(BuildStick(), "Mesh_Stick");
            CoilMesh = SaveMesh(BuildCoil(), "Mesh_Cordage");
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshDir}/{name}.asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Faceted, slightly bent branch with a side twig. Pivot at its centre, lying along Z.</summary>
        private static Mesh BuildStick()
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Segment(Vector3 a, Vector3 b, float ra, float rb, int sides)
            {
                Vector3 dir = (b - a).normalized;
                Vector3 side = Vector3.Cross(dir, Vector3.up).sqrMagnitude < 0.01f ? Vector3.right : Vector3.Cross(dir, Vector3.up).normalized;
                Vector3 up = Vector3.Cross(side, dir);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 o0 = side * Mathf.Cos(a0) + up * Mathf.Sin(a0), o1 = side * Mathf.Cos(a1) + up * Mathf.Sin(a1);
                    int s = verts.Count;
                    verts.Add(a + o0 * ra); verts.Add(a + o1 * ra); verts.Add(b + o1 * rb); verts.Add(b + o0 * rb);
                    tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
                int c = verts.Count; // end caps
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    verts.Add(b); verts.Add(b + (side * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * rb); verts.Add(b + (side * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * rb);
                    tris.AddRange(new[] { c + i * 3, c + i * 3 + 1, c + i * 3 + 2 });
                }
            }
            Vector3 p0 = new Vector3(0, 0.03f, -0.45f), p1 = new Vector3(0.03f, 0.035f, 0.02f), p2 = new Vector3(-0.02f, 0.03f, 0.47f);
            Segment(p1, p0, 0.028f, 0.032f, 6);
            Segment(p1, p2, 0.028f, 0.02f, 6);
            Segment(p1 + new Vector3(0, 0, 0.08f), new Vector3(0.17f, 0.05f, 0.24f), 0.014f, 0.008f, 5);
            return Flat(verts, tris, "Stick");
        }

        /// <summary>Coiled plant-fibre cordage (low-poly torus with two turns).</summary>
        private static Mesh BuildCoil()
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            int seg = 28, ring = 5; float R = 0.09f, r = 0.022f;
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < ring; j++)
            {
                Vector3 P(int ii, int jj)
                {
                    float u = ii * Mathf.PI * 4f / seg, v = jj * Mathf.PI * 2f / ring;
                    float lift = ii / (float)seg * 0.05f;
                    Vector3 c = new Vector3(Mathf.Cos(u) * R, lift + r, Mathf.Sin(u) * R);
                    Vector3 n = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u));
                    return c + (n * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v)) * r;
                }
                int s = verts.Count;
                verts.Add(P(i, j)); verts.Add(P(i + 1, j)); verts.Add(P(i + 1, j + 1)); verts.Add(P(i, j + 1));
                tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }
            return Flat(verts, tris, "Cordage");
        }

        private static Mesh Flat(List<Vector3> v, List<int> t, string name)
        {
            var fv = new Vector3[t.Count]; var ft = new int[t.Count];
            for (int i = 0; i < t.Count; i++) { fv[i] = v[t[i]]; ft[i] = i; }
            var m = new Mesh { name = name, vertices = fv, triangles = ft };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
