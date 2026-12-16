using System;
using System.Collections.Generic;
using System.Linq;
using FromNothing.Game;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Data-driven content for all eight ages: materials, procedural parts, ore / wildlife prefabs, item models,
    /// buildable prefabs, items, recipes, gathering rules, buildables and technologies with achievement milestones.
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string PrefabBuild = Root + "/Prefabs/Buildables";
        public const string KFAC = "Assets/ThirdParty/Kenney_FactoryKit/Models/FBX format/";
        public const string KIND = "Assets/ThirdParty/Kenney_CityKitIndustrial/Models/FBX format/";
        public const string QFARM = "Assets/ThirdParty/Quaternius_FarmBuildings/FBX/";
        public const string QANI = "Assets/ThirdParty/Quaternius_FarmAnimals/FBX/";
        public const string QFISH = "Assets/ThirdParty/Quaternius_CuteFish/FBX/";
        public const string QSURV = "Assets/ThirdParty/Quaternius_Survival/FBX/";

        private static readonly Dictionary<string, string> FactoryKit = new Dictionary<string, string> { { "colormap", "M_KenneyFactory" } };
        private static readonly Dictionary<string, string> IndustrialKit = new Dictionary<string, string> { { "colormap", "M_KenneyIndustrial" } };
        private static readonly Dictionary<string, string> FoodKit = new Dictionary<string, string> { { "colormap", "M_KenneyFood" } };

        // ------------------------------------------------------------------ materials for later ages

        public static void BuildAgeMaterials()
        {
            // Warm tint pulls the factory kit's blue/lavender atlas toward the project palette.
            // Industrial re-grade of the factory kit atlas (URP Lit, metallic mask): see MaterialLibrary.
            MaterialLibrary.BuildIndustrialAtlasMaterial("M_KenneyFactory", KFAC + "Textures/colormap.png", "kenney_factory");
            Mats["M_KenneyFactory"] = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_KenneyFactory.mat");
            Mat("M_KenneyIndustrial", "#FFFFFF", tex: AssetDatabase.LoadAssetAtPath<Texture2D>(KIND + "Textures/colormap.png"));
            // Ores must read apart at a glance: copper shows green malachite, iron rust red, tin pale grey,
            // coal black, clay tan, quartz white.
            Mat("M_Ore_Copper", "#3FAE8E"); Mat("M_Ore_Tin", "#C9D0D6"); Mat("M_Ore_Iron", "#A3361F");
            Mat("M_Ore_Coal", "#2A2725"); Mat("M_Ore_Clay", "#C2A07A"); Mat("M_Ore_Quartz", "#F1F4F8");
            Mat("M_Copper", "#D98A4E"); Mat("M_Tin", "#D6DCE0"); Mat("M_Bronze", "#C99A52"); Mat("M_Iron", "#8E9497");
            Mat("M_Steel", "#B7C1C6"); Mat("M_Silicon", "#4C5560"); Mat("M_Circuit", "#3F8F5A"); Mat("M_Glass", "#BFE6F0");
            Mat("M_Soil", "#7A5A3E"); Mat("M_Plank", "#C39A68"); Mat("M_Brick", "#B8624A"); Mat("M_Wool", "#F4F1EA");
            Mat("M_Flour", "#F3EBD6"); Mat("M_Charcoal", "#3A3634"); Mat("M_Paint", "#DF9A43"); Mat("M_WaterFill", "#73BCD4");
            Mat("M_Light", "#FFF6E0");
            foreach (var n in new[] { "M_Plank", "M_WoodDark", "M_Bark", "M_Steel", "M_Iron", "M_Paint", "M_Soil", "M_Brick", "M_Glass" })
            { var m = M(n); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); }
            var ghost = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Ghost.mat");
            var gsh = Shader.Find("FromNothing/Ghost");
            if (ghost == null) { ghost = new Material(gsh); AssetDatabase.CreateAsset(ghost, $"{MatDir}/M_Ghost.mat"); }
            ghost.shader = gsh;
            Mats["M_Ghost"] = ghost;
        }

        // ------------------------------------------------------------------ prefab helpers

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject Proc(string name, Action<MeshKit> build, Transform parent = null)
        {
            var kit = new MeshKit();
            build(kit);
            var (mesh, mats) = kit.Build("Proc_" + name);
            var meshPath = $"{MeshDir}/Proc_{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); existing.name = mesh.name; EditorUtility.SetDirty(existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            return go;
        }

        /// <summary>Instantiates a source model, remaps materials, and fits it into a footprint (bottom-centred).</summary>
        private static GameObject FitModel(string path, Vector3 footprint, Dictionary<string, string> overrides, Transform parent, float fill = 0.95f, float yawDeg = 0f, bool fitHeight = false)
        {
            var src = Load(path);
            if (src == null) return null;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "Model";
            model.transform.SetParent(parent, false);
            model.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f) * model.transform.localRotation;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = Remap(mats[i].name, overrides) ?? ConvertedCopy(mats[i], 0f);
                r.sharedMaterials = mats;
            }
            var b = RendererBounds(model);
            float s = Mathf.Min(footprint.x / Mathf.Max(0.01f, b.size.x), footprint.z / Mathf.Max(0.01f, b.size.z)) * fill;
            if (fitHeight) s = Mathf.Min(s, footprint.y / Mathf.Max(0.01f, b.size.y));
            model.transform.localScale = model.transform.localScale * s;
            b = RendererBounds(model);
            model.transform.position += new Vector3(parent.position.x - b.center.x, parent.position.y - b.min.y, parent.position.z - b.center.z);
            return model;
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static void AddStatusLight(GameObject root, Vector3 size)
        {
            var light = Proc("StatusLight", k => k.Box(M("M_Light"), Vector3.zero, Vector3.one * 0.14f), root.transform);
            light.name = "StatusLight";
            light.transform.localPosition = new Vector3(size.x * 0.5f - 0.12f, Mathf.Max(0.5f, size.y) + 0.12f, -size.z * 0.5f + 0.12f);
            light.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static readonly HashSet<string> ExactColliders = new HashSet<string>
            { "foundation_wood", "floor_wood", "wall_wood", "doorway_wood", "window_wood", "roof_wood", "stairs_wood", "foundation_steel" };

        private static GameObject Buildable(string id, Vector3Int size, Action<GameObject> build, bool statusLight)
        {
            var root = new GameObject("Build_" + id);
            build(root);
            if (ExactColliders.Contains(id))
            {
                // House pieces collide with their real shape: walk through doorways, up stairs, close to thin walls.
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            else
            {
                var col = root.AddComponent<BoxCollider>();
                col.size = new Vector3(size.x * 0.98f, Mathf.Max(0.35f, size.y * 0.98f), size.z * 0.98f);
                col.center = new Vector3(0f, col.size.y * 0.5f, 0f);
            }
            if (statusLight) AddStatusLight(root, size);
            root.AddComponent<EntityView>();
            return SavePrefab(root, $"{PrefabBuild}/Build_{id}.prefab");
        }

        private static GameObject ModelBuildable(string id, Vector3Int size, string model, Dictionary<string, string> kit, bool statusLight, float fill = 0.95f, float yaw = 0f, bool fitHeight = false)
            => Buildable(id, size, r => FitModel(model, size, kit, r.transform, fill, yaw, fitHeight), statusLight);

        // ------------------------------------------------------------------ resource prefabs for ores & animals

        public static void BuildAgeResourcePrefabs()
        {
            string[] ores = { "Copper", "Tin", "Iron", "Coal", "Clay", "Quartz" };
            foreach (var ore in ores)
            {
                var overrides = new Dictionary<string, string> { { "Rock", "M_Ore_" + ore }, { "Green", "M_Ore_" + ore } };
                var list = new List<GameObject>();
                for (int i = 0; i < 3; i++)
                {
                    var root = new GameObject("Ore_" + ore + "_" + (i + 1));
                    // Procedural boulder with the deposit's mineral veins in the rock shader (FromNothing/Rock).
                    var model = new GameObject("Model");
                    model.transform.SetParent(root.transform, false);
                    var oreMesh = RockGenerator.Rock($"Ore_{ore}_{i + 1}", 500 + i * 17 + ore[0] * 7 + ore.Length * 101, new Vector3(2.4f + i * 0.2f, 1.5f + 0.15f * i, 2.1f + 0.15f * i), 2, 0.3f);
                    model.AddComponent<MeshFilter>().sharedMesh = oreMesh;
                    model.AddComponent<MeshRenderer>().sharedMaterial = RockGenerator.OreMaterial(ore);
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mc.convex = true; }
                    root.AddComponent<FeatureView>();
                    list.Add(SavePrefab(root, $"{PrefabRes}/Ore_{ore}_{i + 1}.prefab"));
                }
                ResourcePrefabs["Ore_" + ore] = list.ToArray();
            }
            foreach (var (key, model, height) in new[] { ("Animal_Sheep", "Sheep", 1.1f), ("Animal_Cow", "Cow", 1.6f), ("Animal_Pig", "Pig", 0.9f) })
            {
                var root = new GameObject(key + "_1");
                var m = FitModel(QANI + model + ".fbx", new Vector3(5f, height, 5f), null, root.transform, 1f, 0f, true);
                ApplyAnimalMaterials(root, model);
                var b = RendererBounds(root);
                var box = root.AddComponent<BoxCollider>();
                box.center = root.transform.InverseTransformPoint(b.center);
                box.size = b.size;
                root.AddComponent<FeatureView>();
                ResourcePrefabs[key] = new[] { SavePrefab(root, $"{PrefabRes}/{key}_1.prefab") };
            }
        }

        /// <summary>Dedicated, muted natural animal materials. The palette remap had matched the source colour names
        /// to tree-bark materials (sheep wool used M_BarkBirch with its bark texture) and kept a cartoon pink.</summary>
        private static void ApplyAnimalMaterials(GameObject root, string model)
        {
            Material Mat(string name, Color c, float smooth)
            {
                string path = $"{MatDir}/Animals/M_Animal_{name}.mat";
                if (!AssetDatabase.IsValidFolder($"{MatDir}/Animals")) AssetDatabase.CreateFolder(MatDir, "Animals");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = sh;
                mat.SetColor("_BaseColor", c); mat.SetFloat("_Smoothness", smooth); mat.SetFloat("_Metallic", 0f);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                return mat;
            }
            // Slots in source order (Quaternius farm animals): light coat first, dark parts / skin after.
            Material[] slots = model switch
            {
                "Sheep" => new[] { Mat("Wool", new Color(0.78f, 0.75f, 0.68f), 0.04f), Mat("SheepFace", new Color(0.16f, 0.14f, 0.13f), 0.12f) },
                "Cow" => new[] { Mat("CowWhite", new Color(0.82f, 0.80f, 0.75f), 0.08f), Mat("CowDark", new Color(0.13f, 0.11f, 0.10f), 0.1f), Mat("CowMuzzle", new Color(0.62f, 0.47f, 0.44f), 0.25f) },
                _ => new[] { Mat("PigSkin", new Color(0.74f, 0.58f, 0.54f), 0.18f), Mat("PigDark", new Color(0.36f, 0.27f, 0.23f), 0.15f) },
            };
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = slots[Mathf.Min(i, slots.Length - 1)];
                r.sharedMaterials = mats;
            }
        }

        // ------------------------------------------------------------------ item models

        private static GameObject ProcItem(string id, Action<MeshKit> build)
        {
            var root = new GameObject("Item_" + id);
            var m = Proc("Item_" + id, build, root.transform);
            m.name = "Model";
            ItemPrefabs[id] = SavePrefab(root, $"{PrefabItems}/Item_{id}.prefab");
            return ItemPrefabs[id];
        }

        private static GameObject ModelItem(string id, string path, Dictionary<string, string> kit, float size = 0.5f, float yaw = 0f)
        {
            var root = new GameObject("Item_" + id);
            FitModel(path, new Vector3(size, size, size), kit, root.transform, 1f, yaw, true);
            ItemPrefabs[id] = SavePrefab(root, $"{PrefabItems}/Item_{id}.prefab");
            return ItemPrefabs[id];
        }

        private static bool ThirdPartyItem(string id, string fbx, float size, float yaw)
        {
            var mat = ThirdPartyIntegrator.SurvivalToolsMaterial();
            string path = $"{ThirdPartyIntegrator.SurvivalTools}/{fbx}";
            if (mat == null || Load(path) == null) return false;
            ThirdPartyIntegrator.ConfigureModel(path, false);
            var root = new GameObject("Item_" + id);
            var model = FitModel(path, new Vector3(size, size, size), null, root.transform, 1f, yaw, true);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterials = new[] { mat };
            ItemPrefabs[id] = SavePrefab(root, $"{PrefabItems}/Item_{id}.prefab");
            return true;
        }

        private static GameObject OreItem(string id, string ore)
        {
            var root = new GameObject("Item_" + id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load(KS + "resource-stone.fbx"));
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale *= 1.8f;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => M("M_Ore_" + ore)).ToArray();
            ItemPrefabs[id] = SavePrefab(root, $"{PrefabItems}/Item_{id}.prefab");
            return ItemPrefabs[id];
        }

        private static void Ingot(MeshKit k, Material m)
        {
            k.Box(m, new Vector3(0, 0.05f, 0), new Vector3(0.3f, 0.1f, 0.14f));
            k.Box(m, new Vector3(0, 0.12f, 0), new Vector3(0.24f, 0.05f, 0.1f));
        }

        public static void BuildAgeItemPrefabs()
        {
            ModelItem("fishing_rod", QFISH + "FishingRod_Lvl1.fbx", null, 0.9f);
            ModelItem("raw_fish", QFISH + "RedSnapper.fbx", null, 0.45f);
            ModelItem("cooked_fish", KF + "fish.fbx", FoodKit, 0.4f);
            ModelItem("raw_meat", KF + "meat-raw.fbx", FoodKit, 0.35f);
            ModelItem("cooked_meat", KF + "meat-cooked.fbx", FoodKit, 0.35f);
            ModelItem("carrot", KF + "carrot.fbx", FoodKit, 0.35f);
            ModelItem("bread", KF + "bread.fbx", FoodKit, 0.35f);
            ModelItem("milk", KF + "soda-bottle.fbx", FoodKit, 0.35f);
            ModelItem("animal_feed", KF + "bag.fbx", FoodKit, 0.4f);
            ModelItem("wheat", QN + "Wheat.fbx", null, 0.5f);
            ModelItem("wheat_seeds", QN + "Plant_2.fbx", null, 0.35f);
            ModelItem("carrot_seeds", QN + "Plant_4.fbx", null, 0.35f);
            ModelItem("sapling", QN + "CommonTree_2.fbx", null, 0.5f);
            ModelItem("plank", KS + "resource-planks.fbx", null, 0.6f);
            ModelItem("wood_chips", KS + "resource-wood.fbx", null, 0.3f);
            ModelItem("sheep", QANI + "Sheep.fbx", null, 0.6f);
            ModelItem("cow", QANI + "Cow.fbx", null, 0.7f);
            ModelItem("gear", KFAC + "cog-a.fbx", FactoryKit, 0.4f);
            // Asset Fidelity 6.0: CC0 OpenGameArt "Survival Tools" (2k PBR iron hatchet / pickaxe) when fetched
            // (Tools/AssetPipeline/opengameart_survival_tools.py); Kenney models otherwise.
            if (!ThirdPartyItem("iron_axe", "Hatchet.fbx", 0.55f, 90f)) ModelItem("iron_axe", KS + "tool-axe-upgraded.fbx", null, 0.65f, 90f);
            if (!ThirdPartyItem("iron_pickaxe", "Pickaxe.fbx", 0.75f, 90f)) ModelItem("iron_pickaxe", KS + "tool-pickaxe-upgraded.fbx", null, 0.65f, 90f);
            foreach (var (id, ore) in new[] { ("copper_ore", "Copper"), ("tin_ore", "Tin"), ("iron_ore", "Iron"), ("coal", "Coal"), ("clay", "Clay"), ("quartz", "Quartz") }) OreItem(id, ore);
            ProcItem("charcoal", k => { k.Box(M("M_Charcoal"), new Vector3(0, 0.06f, 0), new Vector3(0.22f, 0.12f, 0.18f), 12f); k.Box(M("M_Charcoal"), new Vector3(0.08f, 0.15f, 0.02f), new Vector3(0.12f, 0.08f, 0.1f), 40f); });
            ProcItem("brick", k => k.Box(M("M_Brick"), new Vector3(0, 0.05f, 0), new Vector3(0.24f, 0.1f, 0.12f)));
            ProcItem("copper_ingot", k => Ingot(k, M("M_Copper")));
            ProcItem("tin_ingot", k => Ingot(k, M("M_Tin")));
            ProcItem("bronze_ingot", k => Ingot(k, M("M_Bronze")));
            ProcItem("iron_ingot", k => Ingot(k, M("M_Iron")));
            ProcItem("steel_ingot", k => Ingot(k, M("M_Steel")));
            ProcItem("iron_plate", k => k.Box(M("M_Iron"), new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.04f, 0.3f)));
            ProcItem("steel_plate", k => k.Box(M("M_Steel"), new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.04f, 0.3f)));
            ProcItem("iron_rod", k => k.Cylinder(M("M_Iron"), new Vector3(0, 0.03f, -0.25f), new Vector3(0, 0.03f, 0.25f), 0.025f, 6));
            ProcItem("glass", k => k.Box(M("M_Glass"), new Vector3(0, 0.015f, 0), new Vector3(0.3f, 0.03f, 0.25f)));
            ProcItem("silicon", k => { k.Box(M("M_Silicon"), new Vector3(0, 0.03f, 0), new Vector3(0.2f, 0.06f, 0.2f)); k.Box(M("M_Glass"), new Vector3(0, 0.065f, 0), new Vector3(0.14f, 0.01f, 0.14f)); });
            ProcItem("copper_wire", k => { for (int i = 0; i < 5; i++) k.Cylinder(M("M_Copper"), new Vector3(-0.1f + i * 0.05f, 0.08f, -0.08f), new Vector3(-0.1f + i * 0.05f, 0.08f, 0.08f), 0.06f, 6, false); });
            ProcItem("electric_motor", k => { k.Cylinder(M("M_Iron"), new Vector3(0, 0.1f, -0.12f), new Vector3(0, 0.1f, 0.12f), 0.1f, 8); k.Cylinder(M("M_Steel"), new Vector3(0, 0.1f, 0.12f), new Vector3(0, 0.1f, 0.2f), 0.02f, 6); k.Box(M("M_Copper"), new Vector3(0, 0.02f, 0), new Vector3(0.16f, 0.04f, 0.2f)); });
            ProcItem("battery_cell", k => { k.Cylinder(M("M_Paint"), new Vector3(0, 0, 0), new Vector3(0, 0.22f, 0), 0.06f, 8); k.Cylinder(M("M_Steel"), new Vector3(0, 0.22f, 0), new Vector3(0, 0.25f, 0), 0.025f, 6); });
            ProcItem("relay", k => { k.Box(M("M_Silicon"), new Vector3(0, 0.03f, 0), new Vector3(0.14f, 0.06f, 0.1f)); k.Box(M("M_Copper"), new Vector3(0, 0.075f, 0), new Vector3(0.06f, 0.03f, 0.06f)); });
            ProcItem("circuit_board", k => { k.Box(M("M_Circuit"), new Vector3(0, 0.01f, 0), new Vector3(0.28f, 0.02f, 0.2f)); k.Box(M("M_Silicon"), new Vector3(0.04f, 0.03f, 0.02f), new Vector3(0.08f, 0.02f, 0.08f)); k.Box(M("M_Copper"), new Vector3(-0.08f, 0.025f, -0.05f), new Vector3(0.06f, 0.01f, 0.04f)); });
            ProcItem("processor", k => { k.Box(M("M_Circuit"), new Vector3(0, 0.01f, 0), new Vector3(0.18f, 0.02f, 0.18f)); k.Box(M("M_Silicon"), new Vector3(0, 0.035f, 0), new Vector3(0.12f, 0.03f, 0.12f)); });
            ProcItem("radio_module", k => { k.Box(M("M_Steel"), new Vector3(0, 0.06f, 0), new Vector3(0.22f, 0.12f, 0.16f)); k.Cylinder(M("M_Iron"), new Vector3(0.07f, 0.12f, 0), new Vector3(0.07f, 0.38f, 0), 0.012f, 5); });
            ProcItem("signal_log", k => { k.Box(M("M_Paint"), new Vector3(0, 0.04f, 0), new Vector3(0.22f, 0.08f, 0.3f)); k.Box(M("M_Plank"), new Vector3(0, 0.085f, 0), new Vector3(0.18f, 0.01f, 0.26f)); });
            ProcItem("torch", k => k.Box(M("M_WoodLight"), new Vector3(0, 0.25f, 0), new Vector3(0.04f, 0.5f, 0.04f)));
            if (ScansAvailable) RebuildItem("torch", Vector3.zero, a => TorchItem(a));
            ProcItem("wool", k => { k.Box(M("M_Wool"), new Vector3(0, 0.08f, 0), new Vector3(0.24f, 0.16f, 0.2f), 20f); k.Box(M("M_Wool"), new Vector3(0.05f, 0.18f, 0.02f), new Vector3(0.14f, 0.1f, 0.12f), 50f); });
            ProcItem("flour", k => { k.Box(M("M_Flour"), new Vector3(0, 0.1f, 0), new Vector3(0.2f, 0.2f, 0.14f)); k.Box(M("M_Plank"), new Vector3(0, 0.21f, 0), new Vector3(0.08f, 0.03f, 0.08f)); });
        }

        // ------------------------------------------------------------------ buildable prefabs

        private static void PlankFloor(MeshKit k, Vector3 size, float topY, Material side)
        {
            k.Box(side, new Vector3(0, topY - 1.5f, 0), new Vector3(size.x, 3f, size.z), 0f, M("M_Plank"));
            for (int i = 1; i < (int)(size.x * 3); i++)
                k.Box(M("M_WoodDark"), new Vector3(-size.x / 2 + i / 3f, topY + 0.004f, 0), new Vector3(0.02f, 0.01f, size.z * 0.98f));
        }

        public static void BuildBuildablePrefabs()
        {
            System.IO.Directory.CreateDirectory(PrefabBuild);
            var wood = M("M_Bark"); var plank = M("M_Plank"); var dark = M("M_WoodDark"); var steel = M("M_Steel"); var iron = M("M_Iron"); var paint = M("M_Paint");

            // ---- Structures
            // Wall panels sit on the outer (+z) edge of their 1 m cell row, i.e. on the 2 m building-grid line.
            const float WallZ = 0.4f;
            Buildable("foundation_wood", new Vector3Int(2, 1, 2), r => Proc("foundation_wood", k => PlankFloor(k, new Vector3(2, 1, 2), 1.15f, dark), r.transform), false);
            Buildable("wall_wood", new Vector3Int(2, 3, 1), r => Proc("wall_wood", k =>
            {
                k.Box(plank, new Vector3(0, 1.5f, WallZ), new Vector3(2f, 3f, 0.18f));
                k.Box(wood, new Vector3(-0.95f, 1.5f, WallZ), new Vector3(0.14f, 3f, 0.24f)); k.Box(wood, new Vector3(0.95f, 1.5f, WallZ), new Vector3(0.14f, 3f, 0.24f));
                k.Box(wood, new Vector3(0, 2.93f, WallZ), new Vector3(2f, 0.14f, 0.24f));
            }, r.transform), false);
            Buildable("doorway_wood", new Vector3Int(2, 3, 1), r => Proc("doorway_wood", k =>
            {
                // 1.4 m wide, 2.5 m high opening with a flush threshold (the player is 0.7 m wide, 1.8 m tall).
                k.Box(plank, new Vector3(-0.85f, 1.5f, WallZ), new Vector3(0.3f, 3f, 0.18f)); k.Box(plank, new Vector3(0.85f, 1.5f, WallZ), new Vector3(0.3f, 3f, 0.18f));
                k.Box(plank, new Vector3(0, 2.75f, WallZ), new Vector3(1.4f, 0.5f, 0.18f)); k.Box(wood, new Vector3(0, 2.5f, WallZ), new Vector3(1.5f, 0.12f, 0.24f));
                k.Box(wood, new Vector3(-0.72f, 1.25f, WallZ), new Vector3(0.06f, 2.5f, 0.22f)); k.Box(wood, new Vector3(0.72f, 1.25f, WallZ), new Vector3(0.06f, 2.5f, 0.22f));
            }, r.transform), false);
            Buildable("window_wood", new Vector3Int(2, 3, 1), r => Proc("window_wood", k =>
            {
                k.Box(plank, new Vector3(0, 0.6f, WallZ), new Vector3(2f, 1.2f, 0.18f)); k.Box(plank, new Vector3(0, 2.65f, WallZ), new Vector3(2f, 0.7f, 0.18f));
                k.Box(plank, new Vector3(-0.85f, 1.75f, WallZ), new Vector3(0.3f, 1.1f, 0.18f)); k.Box(plank, new Vector3(0.85f, 1.75f, WallZ), new Vector3(0.3f, 1.1f, 0.18f));
                k.Box(wood, new Vector3(0, 1.75f, WallZ), new Vector3(1.4f, 0.06f, 0.06f));
            }, r.transform), false);
            // Lean-to section rising 1 m towards local +z; two rows facing each other make a gable roof.
            Buildable("roof_wood", new Vector3Int(2, 1, 2), r => Proc("roof_wood", k => { k.Slope(M("M_Brick"), new Vector3(0, 0.5f, -0.1f), new Vector3(2.04f, 1f, 2.2f), plank); }, r.transform), false);
            Buildable("floor_wood", new Vector3Int(2, 1, 2), r => Proc("floor_wood", k => { k.Box(dark, new Vector3(0, 0.08f, 0), new Vector3(2f, 0.16f, 2f), 0f, plank); }, r.transform), false);
            Buildable("stairs_wood", new Vector3Int(2, 2, 2), r => Proc("stairs_wood", k => { for (int i = 0; i < 4; i++) k.Box(plank, new Vector3(0, (i + 1) * 0.25f, -0.75f + i * 0.5f), new Vector3(2f, (i + 1) * 0.5f, 0.5f)); }, r.transform), false);
            Buildable("fence_wood", new Vector3Int(2, 1, 1), r => FitModel(KS + "fence.fbx", new Vector3(2, 1, 1), null, r.transform), false);
            Buildable("foundation_steel", new Vector3Int(2, 1, 2), r => Proc("foundation_steel", k => { k.Box(iron, new Vector3(0, -0.5f, 0), new Vector3(2f, 3f, 2f), 0f, steel); k.Box(paint, new Vector3(0, 1.005f, -0.95f), new Vector3(2f, 0.01f, 0.1f)); }, r.transform), false);
            ModelBuildable("wall_steel", new Vector3Int(2, 3, 1), KFAC + "structure-wall.fbx", FactoryKit, false, 1f, 0f);
            ModelBuildable("window_steel", new Vector3Int(2, 3, 1), KFAC + "structure-window.fbx", FactoryKit, false, 1f, 0f);
            ModelBuildable("doorway_steel", new Vector3Int(2, 3, 1), KFAC + "structure-doorway.fbx", FactoryKit, false, 1f, 0f);

            // ---- Stations & storage
            Buildable("campfire", new Vector3Int(1, 1, 1), r => CampfireModel(r.transform), true);
            Buildable("standing_torch", new Vector3Int(1, 1, 1), r => StandingTorchModel(r.transform), false);
            Buildable("bedroll", new Vector3Int(1, 1, 2), r => BedrollModel(r.transform), false);
            ModelBuildable("workbench", new Vector3Int(2, 1, 1), KS + "workbench.fbx", null, true);
            ModelBuildable("kiln", new Vector3Int(2, 2, 2), KFAC + "hopper-round.fbx", FactoryKit, true);
            ModelBuildable("furnace", new Vector3Int(2, 2, 2), KFAC + "machine-window.fbx", FactoryKit, true);
            ModelBuildable("anvil", new Vector3Int(1, 1, 1), KS + "workbench-anvil.fbx", null, true);
            ModelBuildable("butcher", new Vector3Int(2, 1, 1), KS + "workbench-grind.fbx", null, true);
            ModelBuildable("chest_wood", new Vector3Int(1, 1, 1), KS + "chest.fbx", null, false);
            ModelBuildable("crate", new Vector3Int(1, 1, 1), KFAC + "box-large.fbx", FactoryKit, false);
            ModelBuildable("warehouse", new Vector3Int(3, 2, 2), KIND + "shipping-container-a.fbx", IndustrialKit, false);
            Buildable("water_trough", new Vector3Int(2, 1, 1), r => Proc("water_trough", k =>
            {
                k.Box(plank, new Vector3(0, 0.05f, 0), new Vector3(2f, 0.1f, 0.9f));
                k.Box(plank, new Vector3(0, 0.3f, 0.42f), new Vector3(2f, 0.5f, 0.08f)); k.Box(plank, new Vector3(0, 0.3f, -0.42f), new Vector3(2f, 0.5f, 0.08f));
                k.Box(plank, new Vector3(0.96f, 0.3f, 0), new Vector3(0.08f, 0.5f, 0.9f)); k.Box(plank, new Vector3(-0.96f, 0.3f, 0), new Vector3(0.08f, 0.5f, 0.9f));
                k.Box(M("M_WaterFill"), new Vector3(0, 0.45f, 0), new Vector3(1.84f, 0.02f, 0.76f));
            }, r.transform), true);

            // ---- Farming, animals, fishing
            Buildable("crop_plot", new Vector3Int(2, 1, 2), r =>
            {
                Proc("crop_plot", k => { k.Box(M("M_Soil"), new Vector3(0, 0.1f, 0), new Vector3(2f, 0.2f, 2f)); for (int i = 0; i < 4; i++) k.Box(dark, new Vector3(-0.75f + i * 0.5f, 0.21f, 0), new Vector3(0.08f, 0.04f, 1.9f)); }, r.transform);
                var crop = new GameObject("Crop"); crop.transform.SetParent(r.transform, false); crop.transform.localPosition = new Vector3(0, 0.2f, 0);
                for (int x = 0; x < 3; x++) for (int z = 0; z < 3; z++)
                {
                    var w = (GameObject)PrefabUtility.InstantiatePrefab(Load(QN + "Wheat.fbx"));
                    w.transform.SetParent(crop.transform, false);
                    w.transform.localPosition = new Vector3(-0.6f + x * 0.6f, 0, -0.6f + z * 0.6f);
                    w.transform.localScale *= 0.55f;
                    foreach (var rr in w.GetComponentsInChildren<Renderer>()) rr.sharedMaterials = rr.sharedMaterials.Select(_ => M("M_FlowerYellow")).ToArray();
                }
            }, true);
            Buildable("tree_plot", new Vector3Int(2, 1, 2), r =>
            {
                Proc("tree_plot", k => k.Box(M("M_Soil"), new Vector3(0, 0.1f, 0), new Vector3(2f, 0.2f, 2f)), r.transform);
                var crop = new GameObject("Crop"); crop.transform.SetParent(r.transform, false); crop.transform.localPosition = new Vector3(0, 0.2f, 0);
                var t = (GameObject)PrefabUtility.InstantiatePrefab(Load(QN + "CommonTree_2.fbx"));
                t.transform.SetParent(crop.transform, false);
                t.transform.localScale *= 1.6f;
            }, true);
            Buildable("animal_pen", new Vector3Int(4, 1, 4), r =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var f = (GameObject)PrefabUtility.InstantiatePrefab(Load(QFARM + "Fence.fbx"));
                    f.transform.SetParent(r.transform, false);
                    var b = RendererBounds(f);
                    f.transform.localScale *= 4f / Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
                    f.transform.localRotation = Quaternion.Euler(0, i * 90f, 0) * f.transform.localRotation;
                    f.transform.localPosition = Quaternion.Euler(0, i * 90f, 0) * new Vector3(0, 0, 1.9f);
                    foreach (var rr in f.GetComponentsInChildren<Renderer>()) rr.sharedMaterials = rr.sharedMaterials.Select(m => m == null ? null : Remap(m.name, null) ?? ConvertedCopy(m, 0f)).ToArray();
                }
                var a = new GameObject("Animal"); a.transform.SetParent(r.transform, false);
                FitModel(QANI + "Sheep.fbx", new Vector3(1.6f, 1.1f, 1.6f), null, a.transform, 1f, 30f, true);
            }, true);
            ModelBuildable("fish_trap", new Vector3Int(1, 1, 1), KFAC + "box-small.fbx", FactoryKit, true, 0.8f);
            Buildable("fish_farm", new Vector3Int(3, 1, 3), r =>
            {
                FitModel(QFISH + "Dock_Wide.fbx", new Vector3(3, 1, 3), null, r.transform);
                var fish = FitModel(QFISH + "Tuna.fbx", new Vector3(0.8f, 0.4f, 0.8f), null, r.transform, 1f);
                if (fish != null) fish.transform.localPosition += new Vector3(0.4f, 0.1f, 0.3f);
            }, true);
            Buildable("well", new Vector3Int(2, 2, 2), r => FitModel(QFARM + "Well.fbx", new Vector3(2, 2, 2), null, r.transform), true);

            // ---- Mechanical
            // Undershot water wheel: wheel in the X/Y plane turning on a Z axle (EntityView spins rotors about local Z),
            // two rims with radial spokes, radial paddles between the rims, A-frame trestles on both sides of the wheel.
            Buildable("water_wheel", new Vector3Int(2, 3, 1), r =>
            {
                const float R = 0.92f, hubY = 1.12f;
                Proc("water_wheel_frame", k =>
                {
                    foreach (float z in new[] { -0.44f, 0.44f })
                    {
                        k.Beam(wood, new Vector3(-0.62f, 0f, z), new Vector3(0f, hubY + 0.05f, z), 0.11f, 0.11f, Vector3.forward);
                        k.Beam(wood, new Vector3(0.62f, 0f, z), new Vector3(0f, hubY + 0.05f, z), 0.11f, 0.11f, Vector3.forward);
                        k.Box(wood, new Vector3(0f, 0.35f, z), new Vector3(0.9f, 0.08f, 0.08f));          // tie beam
                        k.Box(dark, new Vector3(0f, hubY, z), new Vector3(0.26f, 0.2f, 0.12f));           // bearing block
                    }
                    k.Box(wood, new Vector3(-0.62f, 0.04f, 0f), new Vector3(0.12f, 0.08f, 1f));
                    k.Box(wood, new Vector3(0.62f, 0.04f, 0f), new Vector3(0.12f, 0.08f, 1f));
                }, r.transform);
                var rotor = Proc("water_wheel_rotor", k =>
                {
                    k.Cylinder(dark, new Vector3(0, 0, -0.5f), new Vector3(0, 0, 0.5f), 0.06f, 8);      // iron axle
                    k.Cylinder(wood, new Vector3(0, 0, -0.3f), new Vector3(0, 0, 0.3f), 0.15f, 8);      // hub
                    const int rimSegs = 16, spokes = 8, paddles = 12;
                    float seg = 2f * Mathf.PI * R / rimSegs * 1.04f;
                    foreach (float z in new[] { -0.27f, 0.27f })
                    {
                        for (int i = 0; i < rimSegs; i++)
                        {
                            float ang = (i + 0.5f) * 360f / rimSegs;
                            var dir = Quaternion.Euler(0, 0, ang) * Vector3.right;
                            k.OrientedBox(plank, dir * R + new Vector3(0, 0, z), new Vector3(seg, 0.09f, 0.06f), Quaternion.Euler(0, 0, ang + 90f));
                        }
                        for (int i = 0; i < spokes; i++)
                        {
                            float ang = i * 360f / spokes;
                            var dir = Quaternion.Euler(0, 0, ang) * Vector3.right;
                            k.OrientedBox(plank, dir * (R * 0.5f) + new Vector3(0, 0, z), new Vector3(0.06f, R, 0.05f), Quaternion.Euler(0, 0, ang - 90f));
                        }
                    }
                    for (int i = 0; i < paddles; i++)
                    {
                        float ang = i * 360f / paddles;
                        var dir = Quaternion.Euler(0, 0, ang) * Vector3.right;
                        k.OrientedBox(plank, dir * (R + 0.06f), new Vector3(0.045f, 0.36f, 0.62f), Quaternion.Euler(0, 0, ang - 90f));
                    }
                }, r.transform);
                rotor.name = "Rotor";
                rotor.transform.localPosition = new Vector3(0, hubY, 0);
            }, true);
            // Tower mill: tapered octagonal tower, timber cap, four lattice sails on a slightly tilted windshaft.
            Buildable("windmill", new Vector3Int(2, 6, 2), r =>
            {
                Proc("windmill_tower", k =>
                {
                    k.Frustum(M("M_Brick"), Vector3.zero, 0.98f, 4.5f, 0.66f, 8);
                    k.Frustum(dark, new Vector3(0, 4.5f, 0), 0.78f, 0.12f, 0.78f, 8);                        // curb
                    k.Frustum(wood, new Vector3(0, 4.62f, 0), 0.74f, 0.75f, 0.05f, 8);                       // cap roof
                    k.Box(dark, new Vector3(0, 0.55f, 0.92f), new Vector3(0.5f, 1.1f, 0.12f));                   // door
                    k.Box(dark, new Vector3(0, 2.6f, 0.8f), new Vector3(0.3f, 0.4f, 0.1f));                    // window
                    k.Beam(dark, new Vector3(0, 4.9f, 0.1f), new Vector3(0, 5.0f, 0.95f), 0.16f, 0.16f, Vector3.up); // windshaft stub
                    k.Beam(wood, new Vector3(0, 4.62f, -0.6f), new Vector3(0, 1.2f, -1.55f), 0.1f, 0.1f, Vector3.up); // tail pole
                }, r.transform);
                var rotor = Proc("windmill_rotor", k =>
                {
                    k.Cylinder(dark, new Vector3(0, 0, -0.15f), new Vector3(0, 0, 0.2f), 0.2f, 8);
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Quaternion.Euler(0, 0, i * 90f);
                        // stock (spar) from hub to tip
                        k.OrientedBox(wood, q * new Vector3(0, 1.55f, 0.12f), new Vector3(0.12f, 3.1f, 0.1f), q);
                        // sail cloth on the trailing side, framed by bars
                        k.OrientedBox(M("M_Wool"), q * new Vector3(0.34f, 1.85f, 0.1f), new Vector3(0.56f, 2.3f, 0.02f), q);
                        for (int b2 = 0; b2 < 5; b2++)
                            k.OrientedBox(plank, q * new Vector3(0.34f, 0.75f + b2 * 0.55f, 0.13f), new Vector3(0.62f, 0.035f, 0.035f), q);
                        k.OrientedBox(plank, q * new Vector3(0.63f, 1.85f, 0.13f), new Vector3(0.035f, 2.3f, 0.035f), q);
                    }
                }, r.transform);
                rotor.name = "Rotor";
                rotor.transform.localPosition = new Vector3(0, 5.0f, 1.0f);
                rotor.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f); // windshafts are tilted up a few degrees
            }, true);
            Buildable("shaft", new Vector3Int(1, 1, 1), r =>
            {
                var rotor = Proc("shaft_rotor", k => { k.Cylinder(iron, new Vector3(0, 0, -0.5f), new Vector3(0, 0, 0.5f), 0.07f, 8); k.Box(dark, new Vector3(0, 0, 0), new Vector3(0.2f, 0.2f, 0.06f)); }, r.transform);
                rotor.name = "Rotor"; rotor.transform.localPosition = new Vector3(0, 0.5f, 0);
                Proc("shaft_stand", k => k.Box(wood, new Vector3(0, 0.22f, 0), new Vector3(0.14f, 0.44f, 0.14f)), r.transform);
            }, false);
            // Gearbox: cast case with input shaft at the back and an exposed output gear pair on the front face.
            // The rotor (large gear + shaft stub) turns about local Z like every other rotor.
            foreach (var (id, color, big) in new[] { ("gearbox_up", "M_Paint", false), ("gearbox_down", "M_Ore_Tin", true) })
                Buildable(id, new Vector3Int(1, 1, 1), r =>
                {
                    Proc(id + "_case", k =>
                    {
                        k.Box(M(color), new Vector3(0, 0.36f, 0), new Vector3(0.78f, 0.62f, 0.7f));
                        k.Box(dark, new Vector3(0, 0.04f, 0), new Vector3(0.9f, 0.08f, 0.8f));                      // base plate
                        k.Box(dark, new Vector3(0, 0.69f, 0), new Vector3(0.6f, 0.06f, 0.5f));                      // lid
                        k.Cylinder(iron, new Vector3(0, 0.5f, -0.5f), new Vector3(0, 0.5f, -0.35f), 0.07f, 8);     // input shaft
                        k.Cylinder(dark, new Vector3(0, 0.5f, -0.37f), new Vector3(0, 0.5f, -0.33f), 0.12f, 8);    // bearing
                    }, r.transform);
                    var rotor = Proc(id + "_gear", k =>
                    {
                        float rad = big ? 0.27f : 0.18f; int teeth = big ? 16 : 11;
                        k.Cylinder(iron, new Vector3(0, 0, 0), new Vector3(0, 0, 0.06f), rad, teeth * 2);
                        for (int i = 0; i < teeth; i++)
                        {
                            var q = Quaternion.Euler(0, 0, i * 360f / teeth);
                            k.OrientedBox(iron, q * new Vector3(0, rad + 0.025f, 0.03f), new Vector3(0.045f, 0.06f, 0.06f), q);
                        }
                        k.Cylinder(dark, new Vector3(0, 0, -0.02f), new Vector3(0, 0, 0.16f), 0.07f, 8);            // output shaft stub
                        for (int i = 0; i < 4; i++)
                        {
                            var q = Quaternion.Euler(0, 0, i * 90f + 45f);
                            k.OrientedBox(dark, q * new Vector3(0, rad * 0.55f, 0.065f), new Vector3(0.03f, rad * 0.7f, 0.01f), q);
                        }
                    }, r.transform);
                    rotor.name = "Rotor";
                    rotor.transform.localPosition = new Vector3(0, 0.5f, 0.36f);
                }, false);
            ModelBuildable("sawmill", new Vector3Int(2, 2, 3), KFAC + "machine-bed.fbx", FactoryKit, true);
            ModelBuildable("grain_mill", new Vector3Int(2, 3, 2), KFAC + "hopper-high-round.fbx", FactoryKit, true);
            ModelBuildable("mech_press", new Vector3Int(2, 2, 2), KFAC + "piston-square.fbx", FactoryKit, true);
            ModelBuildable("mech_pump", new Vector3Int(1, 1, 1), KFAC + "pipe-large-bump.fbx", FactoryKit, true);
            ModelBuildable("conveyor_wood", new Vector3Int(1, 1, 1), KFAC + "conveyor.fbx", FactoryKit, false, 1f);

            // ---- Fluids & steam
            Buildable("wooden_trough_pipe", new Vector3Int(1, 1, 1), r => Proc("trough_pipe", k =>
            {
                k.Box(plank, new Vector3(0, 0.15f, 0), new Vector3(0.5f, 0.06f, 1f)); k.Box(plank, new Vector3(0.24f, 0.25f, 0), new Vector3(0.05f, 0.2f, 1f)); k.Box(plank, new Vector3(-0.24f, 0.25f, 0), new Vector3(0.05f, 0.2f, 1f));
                k.Box(wood, new Vector3(0, 0.06f, 0), new Vector3(0.1f, 0.12f, 0.1f));
            }, r.transform), false);
            Buildable("iron_pipe", new Vector3Int(1, 1, 1), r => Proc("iron_pipe", k => { k.Cylinder(iron, new Vector3(0, 0.5f, -0.5f), new Vector3(0, 0.5f, 0.5f), 0.16f, 8); k.Box(steel, new Vector3(0, 0.5f, 0), new Vector3(0.42f, 0.42f, 0.42f)); }, r.transform), false);
            ModelBuildable("valve", new Vector3Int(1, 1, 1), KFAC + "pipe-large-valve.fbx", FactoryKit, true);
            ModelBuildable("fluid_tank", new Vector3Int(2, 3, 2), KIND + "detail-tank-large.fbx", IndustrialKit, true);
            ModelBuildable("boiler", new Vector3Int(2, 2, 2), KIND + "detail-tank.fbx", IndustrialKit, true);
            ModelBuildable("steam_engine", new Vector3Int(2, 2, 2), KFAC + "machine-connection-pipe.fbx", FactoryKit, true);
            ModelBuildable("blast_furnace", new Vector3Int(2, 4, 2), KIND + "chimney-large.fbx", IndustrialKit, true);
            ModelBuildable("steam_hammer", new Vector3Int(2, 2, 2), KFAC + "piston-round.fbx", FactoryKit, true);
            ModelBuildable("steam_drill", new Vector3Int(2, 2, 2), KFAC + "piston-thin-round.fbx", FactoryKit, true);

            // ---- Electrical
            Buildable("power_pole", new Vector3Int(1, 6, 1), r => Proc("power_pole", k =>
            {
                k.Box(wood, new Vector3(0, 3f, 0), new Vector3(0.18f, 6f, 0.18f));
                k.Box(dark, new Vector3(0, 5.6f, 0), new Vector3(1.4f, 0.12f, 0.12f));
                k.Box(M("M_Glass"), new Vector3(0.6f, 5.72f, 0), new Vector3(0.08f, 0.14f, 0.08f)); k.Box(M("M_Glass"), new Vector3(-0.6f, 5.72f, 0), new Vector3(0.08f, 0.14f, 0.08f));
            }, r.transform), false);
            ModelBuildable("dynamo", new Vector3Int(1, 1, 1), KFAC + "machine-window-bar.fbx", FactoryKit, true);
            ModelBuildable("steam_turbine", new Vector3Int(3, 2, 2), KFAC + "machine-connection-hole.fbx", FactoryKit, true);
            ModelBuildable("battery_bank", new Vector3Int(2, 2, 1), KFAC + "box-wide.fbx", FactoryKit, true);
            Buildable("wind_turbine", new Vector3Int(2, 12, 2), r =>
            {
                Proc("turbine_mast", k => { k.Cylinder(M("M_Wool"), new Vector3(0, 0, 0), new Vector3(0, 11f, 0), 0.28f, 8); k.Box(M("M_Wool"), new Vector3(0, 11.2f, 0.1f), new Vector3(0.6f, 0.6f, 1.4f)); }, r.transform);
                var rotor = Proc("turbine_rotor", k =>
                {
                    k.Cylinder(steel, new Vector3(0, 0, -0.1f), new Vector3(0, 0, 0.45f), 0.28f, 10);
                    for (int i = 0; i < 3; i++)
                    {
                        var q = Quaternion.Euler(0, 0, i * 120f);
                        // tapered blade: wide root, narrow tip, pitched slightly about its own axis
                        var pitch = q * Quaternion.Euler(0, 12f, 0);
                        k.OrientedBox(M("M_Wool"), q * new Vector3(0, 1.3f, 0.2f), new Vector3(0.42f, 2.2f, 0.07f), pitch);
                        k.OrientedBox(M("M_Wool"), q * new Vector3(0, 3.5f, 0.2f), new Vector3(0.24f, 2.3f, 0.05f), pitch);
                    }
                }, r.transform);
                rotor.name = "Rotor"; rotor.transform.localPosition = new Vector3(0, 11.2f, 0.85f);
            }, true);
            ModelBuildable("solar_panel", new Vector3Int(2, 1, 2), KIND + "solar-panel-flat.fbx", IndustrialKit, true);
            ModelBuildable("fuel_generator", new Vector3Int(2, 2, 1), KFAC + "machine.fbx", FactoryKit, true);
            ModelBuildable("electric_pump", new Vector3Int(1, 1, 1), KFAC + "pipe-glass-large-bump.fbx", FactoryKit, true);
            ModelBuildable("electric_drill", new Vector3Int(2, 3, 2), KFAC + "scanner-high.fbx", FactoryKit, true);
            ModelBuildable("arc_furnace", new Vector3Int(2, 2, 2), KFAC + "machine-fortified.fbx", FactoryKit, true);
            ModelBuildable("assembler", new Vector3Int(2, 2, 2), KFAC + "machine.fbx", FactoryKit, true);
            ModelBuildable("conveyor_fast", new Vector3Int(1, 1, 1), KFAC + "conveyor-stripe.fbx", FactoryKit, false, 1f);

            // ---- Automation
            ModelBuildable("inserter", new Vector3Int(1, 1, 1), KFAC + "robot-arm-a.fbx", FactoryKit, true);
            ModelBuildable("robot_arm", new Vector3Int(1, 1, 1), KFAC + "robot-arm-b.fbx", FactoryKit, true);
            ModelBuildable("splitter", new Vector3Int(1, 1, 1), KFAC + "conveyor-cross.fbx", FactoryKit, false, 1f);
            ModelBuildable("sorter", new Vector3Int(1, 1, 1), KFAC + "conveyor-junction-t.fbx", FactoryKit, false, 1f);
            ModelBuildable("logic_controller", new Vector3Int(1, 1, 1), KFAC + "lever-double.fbx", FactoryKit, true);
            ModelBuildable("harvester", new Vector3Int(2, 3, 2), KFAC + "crane-magnet.fbx", FactoryKit, true);

            // ---- Information age
            ModelBuildable("electronics_assembler", new Vector3Int(2, 2, 2), KFAC + "scanner-low.fbx", FactoryKit, true);
            ModelBuildable("computer_terminal", new Vector3Int(2, 2, 1), KFAC + "screen-wide.fbx", FactoryKit, true);
            ModelBuildable("conveyor_express", new Vector3Int(1, 1, 1), KFAC + "conveyor-bars-stripe.fbx", FactoryKit, false, 1f);
            Buildable("communication_station", new Vector3Int(3, 14, 3), r =>
            {
                FitModel(KFAC + "machine-fortified.fbx", new Vector3(3, 2, 3), FactoryKit, r.transform);
                Proc("comm_mast", k =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f + 45f;
                        var p = Quaternion.Euler(0, a, 0) * new Vector3(0.55f, 0, 0);
                        k.Cylinder(steel, p + new Vector3(0, 2f, 0), p * 0.2f + new Vector3(0, 13.5f, 0), 0.06f, 5);
                    }
                    for (int h = 3; h < 13; h += 2) k.Box(paint, new Vector3(0, h, 0), new Vector3(1.1f - h * 0.06f, 0.08f, 1.1f - h * 0.06f));
                    k.Box(M("M_Light"), new Vector3(0, 13.7f, 0), new Vector3(0.25f, 0.25f, 0.25f));
                }, r.transform);
                var dish = Proc("comm_dish", k => { k.Cylinder(M("M_Wool"), new Vector3(0, 0, 0), new Vector3(0, 0, 0.15f), 1.2f, 10); k.Cylinder(steel, new Vector3(0, 0, 0.15f), new Vector3(0, 0, 0.9f), 0.04f, 5); }, r.transform);
                dish.name = "Rotor";
                dish.transform.localPosition = new Vector3(0, 9f, 0.7f);
                dish.transform.localRotation = Quaternion.Euler(-25f, 0, 0);
            }, true);
        }
    }
}
