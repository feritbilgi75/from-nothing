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
            ColliderKind collider, int layer, bool featureView, Mesh proceduralMesh = null, Material proceduralMat = null, float windForUnknown = 0f,
            Material[] proceduralMats = null)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            GameObject child;
            if (proceduralMesh != null)
            {
                child = new GameObject("Model");
                child.AddComponent<MeshFilter>().sharedMesh = proceduralMesh;
                var pmr = child.AddComponent<MeshRenderer>();
                if (proceduralMats != null) pmr.sharedMaterials = proceduralMats; else pmr.sharedMaterial = proceduralMat;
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

        private static GameObject[] TreeFamily(string key, TreeGenerator.Species species, int count, ColliderKind col, int layer = 0, bool featureView = true)
        {
            var list = new List<GameObject>();
            for (int i = 0; i < count; i++)
            {
                var (mesh, mats) = TreeGenerator.Tree(species, i);
                string path = $"{PrefabRes}/{key}_{i + 1}.prefab";
                var prefab = MakePrefab(path, null, 1f, null, col, layer, featureView, mesh, null, 0f, mats);
                if (!TreeGenerator.IsPlant(species) && species != TreeGenerator.Species.Stump) prefab = AddTreeLod(path, species, i);
                list.Add(prefab);
            }
            ResourcePrefabs[key] = list.ToArray();
            return ResourcePrefabs[key];
        }

        /// <summary>Adds a far LOD (same silhouette, half the leaf cards, simpler branches) and a LODGroup. Root,
        /// colliders and FeatureView are untouched, so gameplay, IDs and saves are unaffected.</summary>
        private static GameObject AddTreeLod(string path, TreeGenerator.Species species, int variant)
        {
            // Fundamental Realism (approved configuration B): authored trees with LODs + impostor replace the visuals.
            if (RealismTrees.Supports(species)) return RealismTrees.Apply(path, species, variant);
            var (lodMesh, mats) = TreeGenerator.Tree(species, variant, 1);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var model = root.transform.Find("Model");
                var old = root.transform.Find("ModelLOD1");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var lod1 = new GameObject("ModelLOD1");
                lod1.transform.SetParent(root.transform, false);
                lod1.transform.localPosition = model.localPosition; lod1.transform.localRotation = model.localRotation; lod1.transform.localScale = model.localScale;
                lod1.layer = model.gameObject.layer;
                lod1.AddComponent<MeshFilter>().sharedMesh = lodMesh;
                var mr = lod1.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (!root.TryGetComponent<LODGroup>(out var group)) group = root.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.None;
                group.SetLODs(new[]
                {
                    new LOD(0.12f, model.GetComponentsInChildren<Renderer>()),
                    new LOD(0.006f, new Renderer[] { mr }),
                });
                group.RecalculateBounds();
                // Far impostor mesh (inactive child, outside the LODGroup): drawn instanced by WorldStreamer on distant
                // terrain where real tree GameObjects are not streamed. Never rendered as part of this prefab.
                var (farMesh, farMats) = TreeGenerator.Tree(species, variant, 2);
                var oldFar = root.transform.Find("ModelFar");
                if (oldFar != null) Object.DestroyImmediate(oldFar.gameObject);
                var far = new GameObject("ModelFar");
                far.transform.SetParent(root.transform, false);
                far.transform.localPosition = model.localPosition; far.transform.localRotation = model.localRotation; far.transform.localScale = model.localScale;
                far.AddComponent<MeshFilter>().sharedMesh = farMesh;
                far.AddComponent<MeshRenderer>().sharedMaterials = new[] { farMats[0], TreeGenerator.FarCanopyMaterial(species) };
                far.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static GameObject[] RockFamily(string key, int count, Material mat, int seed, Vector3 size, ColliderKind col, int layer, int subdiv = 2)
        {
            var list = new List<GameObject>();
            for (int i = 0; i < count; i++)
            {
                float k = 0.8f + 0.12f * (i % 4);
                var sz = new Vector3(size.x * k, size.y * (0.75f + 0.1f * ((i * 3) % 5)), size.z * (0.85f + 0.08f * (i % 3)));
                var mesh = RockGenerator.Rock($"{key}_{i + 1}", seed + i * 13, sz, subdiv, 0.28f);
                list.Add(MakePrefab($"{PrefabRes}/{key}_{i + 1}.prefab", null, 1f, null, col, layer, true, mesh, mat));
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
            // Procedural stylized-realism trees (TreeGenerator); same keys, counts and prefab paths as before.
            TreeFamily("Tree_Common", TreeGenerator.Species.Broadleaf, TreeGenerator.VariantsWithAge, ColliderKind.TrunkCapsule);
            TreeFamily("Tree_Birch", TreeGenerator.Species.Birch, TreeGenerator.VariantsWithAge, ColliderKind.TrunkCapsule);
            TreeFamily("Tree_Pine", TreeGenerator.Species.Pine, TreeGenerator.VariantsWithAge, ColliderKind.TrunkCapsule);
            TreeFamily("Tree_Palm", TreeGenerator.Species.Palm, 4, ColliderKind.TrunkCapsule);
            TreeFamily("Tree_Stump", TreeGenerator.Species.Stump, 2, ColliderKind.Box);
            RockFamily("Rock", 7, RockGenerator.RockMaterial("M_Rock_Natural", 0.12f, Color.white), 101, new Vector3(2.0f, 1.3f, 1.8f), ColliderKind.ConvexMesh, 0);
            RockFamily("Rock_Moss", 7, RockGenerator.RockMaterial("M_Rock_Mossy", 0.75f, new Color(0.95f, 0.95f, 0.92f)), 202, new Vector3(2.2f, 1.4f, 2.0f), ColliderKind.ConvexMesh, 0);
            // Procedural CC0-textured plants (same keys / counts / paths as the low-poly packs they replace).
            TreeFamily("Bush", TreeGenerator.Species.Bush, 4, ColliderKind.None, 0, false);
            TreeFamily("BerryBush", TreeGenerator.Species.BerryBush, 2, ColliderKind.Box, FoliageLayer);
            TreeFamily("BerryBush_Picked", TreeGenerator.Species.BerryBushPicked, 1, ColliderKind.Box, FoliageLayer);
            TreeFamily("FiberPlant", TreeGenerator.Species.Fern, 5, ColliderKind.Box, FoliageLayer);
            if (ScansAvailable) FibrePlants(); // SC7: nettle identity, distinct from decorative ferns
            TreeFamily("Grass", TreeGenerator.Species.Grass, 4, ColliderKind.None, 0, false);
            TreeFamily("Flower", TreeGenerator.Species.Flower, 4, ColliderKind.None, 0, false);

            // Loose pickups: procedural stick, Kenney stone.
            var sticks = new List<GameObject>();
            for (int i = 0; i < 2; i++)
                sticks.Add(MakePrefab($"{PrefabRes}/LooseStick_{i + 1}.prefab", null, 1.1f + i * 0.15f, null, ColliderKind.Box, FoliageLayer, true, StickMesh, M("M_WoodLight")));
            ResourcePrefabs["LooseStick"] = sticks.ToArray();
            RockFamily("LooseStone", 2, RockGenerator.RockMaterial("M_Rock_Natural", 0.12f, Color.white), 303, new Vector3(0.42f, 0.24f, 0.36f), ColliderKind.Box, FoliageLayer, subdiv: 1);
        }

        public static readonly Dictionary<string, GameObject> ItemPrefabs = new Dictionary<string, GameObject>();

        public static void BuildItemPrefabs()
        {
            GameObject Item(string id, GameObject model, float scale, Vector3 euler, Mesh mesh = null, Material mat = null, Dictionary<string, string> overrides = null, Material[] mats = null)
            {
                var go = MakePrefab($"{PrefabItems}/Item_{id}.prefab", model, scale, overrides, ColliderKind.None, 0, false, mesh, mat, 0f, mats);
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
            // Procedural fibre bundle (was a Quaternius wheat model).
            var fibre = ToolGenerator.FibreBundle();
            Item("plant_fiber", null, 1f, new Vector3(0, 0, 20), fibre.mesh, null, null, fibre.mats);
            // Real-scale procedural berry sprig (was an oversized low-poly cherry model).
            var berry = ToolGenerator.BerrySprig();
            Item("berries", null, 1f, new Vector3(0, 0, 15), berry.mesh, null, null, berry.mats);
            Item("cordage", null, 1.6f, Vector3.zero, CoilMesh, M("M_Fiber"));
            // Knapped stone heads on wooden hafts with fibre lashing (ToolGenerator); 2.3 × 0.256 m Kenney height ≈ 0.6 m.
            var axe = ToolGenerator.StoneAxe();
            Item("stone_axe", null, 0.95f, new Vector3(0, 90, 0), axe.mesh, null, null, axe.mats);
            var pick = ToolGenerator.StonePickaxe();
            Item("stone_pickaxe", null, 0.95f, new Vector3(0, 90, 0), pick.mesh, null, null, pick.mats);
            // Survival & Civilization 7.0: photogrammetry-based primitive items (same ids / prefabs).
            RealismItems();
        }
    }
}
