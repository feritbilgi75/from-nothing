using System.Collections.Generic;
using FromNothing.Game;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    public static partial class ContentBuilder
    {
        public enum ColliderKind { None, TrunkCapsule, ConvexMesh, Box }

        private static readonly Dictionary<string, string> RockOverrides = new Dictionary<string, string> { { "Green", "M_Moss" } };
        private static readonly Dictionary<string, string> BirchOverrides = new Dictionary<string, string> { { "Green", "M_LeafBirch" }, { "DarkGreen", "M_LeafBirch" } };
        private static readonly Dictionary<string, string> PineOverrides = new Dictionary<string, string> { { "Green", "M_LeafPine" }, { "Wood", "M_WoodDark" } };
        private static readonly Dictionary<string, string> PalmOverrides = new Dictionary<string, string> { { "Green", "M_LeafPalm" }, { "Wood", "M_WoodLight" } };
        private static readonly Dictionary<string, string> BushOverrides = new Dictionary<string, string> { { "Green", "M_Bush" } };
        private static readonly Dictionary<string, string> GrassOverrides = new Dictionary<string, string> { { "Green", "M_Grass" } };
        private static readonly Dictionary<string, string> StumpOverrides = new Dictionary<string, string> { { "Green", "M_Moss" } };

        /// <summary>
        /// Wraps a source model in a normalised prefab: palette materials, uniform scale, pivot at ground, collider.
        /// </summary>
        public static GameObject MakePrefab(string path, GameObject model, float scale, Dictionary<string, string> overrides,
            ColliderKind collider, int layer, bool featureView, Mesh proceduralMesh = null, Material proceduralMat = null, float windForUnknown = 0f)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            GameObject child;
            if (proceduralMesh != null)
            {
                child = new GameObject("Model");
                child.AddComponent<MeshFilter>().sharedMesh = proceduralMesh;
                child.AddComponent<MeshRenderer>().sharedMaterial = proceduralMat;
            }
            else
            {
                child = (GameObject)PrefabUtility.InstantiatePrefab(model);
                child.name = "Model";
            }
            child.transform.SetParent(root.transform, false);
            child.transform.localScale = child.transform.localScale * scale; // keep importer root scale (Blender FBX roots are often x100)

            foreach (var r in child.GetComponentsInChildren<Renderer>())
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    if (src[i] == null) continue;
                    if (proceduralMesh != null) { dst[i] = src[i]; continue; }
                    dst[i] = Remap(src[i].name, overrides) ?? ConvertedCopy(src[i], windForUnknown);
                }
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // Bounds in root space (for colliders).
            Bounds b = new Bounds(Vector3.zero, Vector3.zero); bool init = false;
            foreach (var r in child.GetComponentsInChildren<Renderer>())
            {
                if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
            }

            switch (collider)
            {
                case ColliderKind.TrunkCapsule:
                    var cap = root.AddComponent<CapsuleCollider>();
                    cap.radius = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.09f, 0.25f, 0.55f);
                    cap.height = Mathf.Min(b.size.y, 5f);
                    cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
                    break;
                case ColliderKind.ConvexMesh:
                    foreach (var mf in child.GetComponentsInChildren<MeshFilter>())
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = true;
                    }
                    break;
                case ColliderKind.Box:
                    var box = root.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = Vector3.Max(b.size, new Vector3(0.35f, 0.25f, 0.35f));
                    break;
            }

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            if (featureView) root.AddComponent<FeatureView>();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject Load(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) Debug.LogError("[ContentBuilder] Missing source model: " + path);
            return go;
        }

        public static readonly Dictionary<string, GameObject[]> ResourcePrefabs = new Dictionary<string, GameObject[]>();

        private static GameObject[] Family(string key, string[] models, float scale, Dictionary<string, string> overrides, ColliderKind col, int layer, bool featureView, float scaleJitter = 0f, float windForUnknown = 0f)
        {
            var list = new List<GameObject>();
            for (int i = 0; i < models.Length; i++)
            {
                var src = Load(models[i]);
                if (src == null) continue;
                list.Add(MakePrefab($"{PrefabRes}/{key}_{i + 1}.prefab", src, scale * (1f + scaleJitter * (i % 3 - 1)), overrides, col, layer, featureView, null, null, windForUnknown));
            }
            ResourcePrefabs[key] = list.ToArray();
            return ResourcePrefabs[key];
        }

        private static string[] Seq(string dir, string prefix, int count, string ext = ".fbx")
        {
            var a = new string[count];
            for (int i = 0; i < count; i++) a[i] = $"{dir}{prefix}{i + 1}{ext}";
            return a;
        }

        public static void BuildResourcePrefabs()
        {
            Family("Tree_Common", Seq(QN, "CommonTree_", 5), 3.4f, null, ColliderKind.TrunkCapsule, 0, true, 0.06f);
            Family("Tree_Birch", Seq(QN, "BirchTree_", 5), 3.2f, BirchOverrides, ColliderKind.TrunkCapsule, 0, true, 0.06f);
            Family("Tree_Pine", Seq(QN, "PineTree_", 5), 3.6f, PineOverrides, ColliderKind.TrunkCapsule, 0, true, 0.06f);
            Family("Tree_Palm", Seq(QN, "PalmTree_", 4), 2.3f, PalmOverrides, ColliderKind.TrunkCapsule, 0, true, 0.05f);
            Family("Tree_Stump", new[] { QN + "TreeStump.fbx", QN + "TreeStump_Moss.fbx" }, 1.5f, StumpOverrides, ColliderKind.Box, 0, true);
            Family("Rock", Seq(QN, "Rock_", 7), 2.3f, RockOverrides, ColliderKind.ConvexMesh, 0, true);
            Family("Rock_Moss", Seq(QN, "Rock_Moss_", 7), 2.3f, RockOverrides, ColliderKind.ConvexMesh, 0, true);
            Family("Bush", new[] { QN + "Bush_1.fbx", QN + "Bush_2.fbx", KN + "plant_bushLarge.fbx", KN + "plant_bushDetailed.fbx" }, 1.15f, BushOverrides, ColliderKind.None, 0, false, 0f, 2.5f);
            Family("BerryBush", new[] { QN + "BushBerries_1.fbx", QN + "BushBerries_2.fbx" }, 1.15f, BushOverrides, ColliderKind.Box, FoliageLayer, true);
            Family("BerryBush_Picked", new[] { QN + "Bush_1.fbx" }, 1.15f, BushOverrides, ColliderKind.Box, FoliageLayer, true);
            Family("FiberPlant", Seq(QN, "Plant_", 5), 0.95f, BushOverrides, ColliderKind.Box, FoliageLayer, true);
            Family("Grass", new[] { QN + "Grass.fbx", QN + "Grass_2.fbx", QN + "Grass_Short.fbx", QN + "Grass_Short.fbx" }, 0.75f, GrassOverrides, ColliderKind.None, 0, false);
            Family("Flower", new[] { QN + "Flowers.fbx", KN + "flower_yellowA.fbx", KN + "flower_purpleA.fbx", KN + "flower_redA.fbx" }, 0.9f, GrassOverrides, ColliderKind.None, 0, false, 0f, 4f);

            // Loose pickups: procedural stick, Kenney stone.
            var sticks = new List<GameObject>();
            for (int i = 0; i < 2; i++)
                sticks.Add(MakePrefab($"{PrefabRes}/LooseStick_{i + 1}.prefab", null, 1.1f + i * 0.15f, null, ColliderKind.Box, FoliageLayer, true, StickMesh, M("M_WoodLight")));
            ResourcePrefabs["LooseStick"] = sticks.ToArray();
            Family("LooseStone", new[] { KS + "resource-stone.fbx", KS + "rock-sand-a.fbx" }, 2.2f, null, ColliderKind.Box, FoliageLayer, true);
        }

        public static readonly Dictionary<string, GameObject> ItemPrefabs = new Dictionary<string, GameObject>();

        public static void BuildItemPrefabs()
        {
            GameObject Item(string id, GameObject model, float scale, Vector3 euler, Mesh mesh = null, Material mat = null, Dictionary<string, string> overrides = null)
            {
                var go = MakePrefab($"{PrefabItems}/Item_{id}.prefab", model, scale, overrides, ColliderKind.None, 0, false, mesh, mat);
                // Orientation for held / icon presentation lives on the Model child.
                var contents = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(go));
                contents.transform.Find("Model").localEulerAngles = euler;
                PrefabUtility.SaveAsPrefabAsset(contents, AssetDatabase.GetAssetPath(go));
                PrefabUtility.UnloadPrefabContents(contents);
                ItemPrefabs[id] = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(go));
                return ItemPrefabs[id];
            }

            Item("stick", null, 0.9f, new Vector3(0, 20, 0), StickMesh, M("M_WoodLight"));
            Item("stone", Load(KS + "resource-stone.fbx"), 1.8f, Vector3.zero);
            Item("log", Load(KS + "tree-log.fbx"), 0.9f, new Vector3(0, 30, 0));
            Item("plant_fiber", Load(QN + "Wheat.fbx"), 0.4f, new Vector3(0, 0, 25));
            Item("berries", Load(KF + "cherries.fbx"), 1.6f, Vector3.zero, null, null, new Dictionary<string, string> { { "colormap", "M_KenneyFood" } });
            Item("cordage", null, 1.6f, Vector3.zero, CoilMesh, M("M_Fiber"));
            Item("stone_axe", Load(KS + "tool-axe.fbx"), 2.3f, new Vector3(0, 90, 0));
            Item("stone_pickaxe", Load(KS + "tool-pickaxe.fbx"), 2.3f, new Vector3(0, 90, 0));
        }
    }
}
