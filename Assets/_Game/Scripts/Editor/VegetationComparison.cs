using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Builds Assets/_Game/Scenes/Test/VegetationComparison.unity: the game's procedural trees and ground cover next to
    /// candidate third-party vegetation on the same forest-floor ground under one sun, and renders comparison shots to
    /// Docs/Benchmarks/af6_vegetation. Candidates that are not in the project are skipped. Reopens the previous scene.
    /// </summary>
    public static class VegetationComparison
    {
        private const string ScenePath = "Assets/_Game/Scenes/Test/VegetationComparison.unity";
        private const string Out = "Docs/Benchmarks/af6_vegetation";
        private const string Enp = "Assets/Polyeler/EssentialNaturePack/Prefabs/";
        private const string Botd = "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/";
        private const string Res = "Assets/_Game/Prefabs/Resources/";

        private static readonly (string label, string path, float scale)[] Broadleaf =
        {
            ("FN Common 1", Res + "Tree_Common_1.prefab", 1f), ("FN Common 5 (old)", Res + "Tree_Common_5.prefab", 1f),
            ("FN Birch 1", Res + "Tree_Birch_1.prefab", 1f), ("ENP SawtoothOak", Enp + "SawtoothOak.prefab", 1f),
            ("ENP PlaneTree", Enp + "PlaneTree.prefab", 1f), ("ENP CherryBlossom", Enp + "CherryBlossom.prefab", 1f),
        };
        private static readonly (string label, string path, float scale)[] Conifers =
        {
            ("FN Pine 1", Res + "Tree_Pine_1.prefab", 1f), ("FN Pine 5 (old)", Res + "Tree_Pine_5.prefab", 1f),
            ("BOTD Tall", Botd + "PF Conifer Tall BOTD URP.prefab", 1f), ("BOTD Medium", Botd + "PF Conifer Medium BOTD URP.prefab", 1f),
            ("ENP Pine", Enp + "Pine.prefab", 1f), ("ENP JapaneseCedar", Enp + "JapaneseCedar.prefab", 1f),
        };
        private static readonly (string label, string path, float scale)[] Understory =
        {
            ("FN Bush", Res + "Bush_1.prefab", 1f), ("FN FiberPlant", Res + "FiberPlant_1.prefab", 1f),
            ("PH fern_02", Res + "Scan/Scan_fern_02_b.prefab", 1.5f), ("PH shrub_02", Res + "Scan/Scan_shrub_02_a.prefab", 0.8f),
            ("PH nettle x3", Res + "Scan/Scan_nettle_plant_tall_a.prefab", 3f), ("PH shrub_04 x2.5", Res + "Scan/Scan_shrub_04_d.prefab", 2.5f),
            ("ENP Mugwort", Enp + "Mugwort.prefab", 1f), ("ENP JapaneseLaurel", Enp + "JapaneseLaurel.prefab", 1f),
            ("ENP Viola", Enp + "ViolaGrypoceras.prefab", 1f), ("ENP FallenLeaves", Enp + "FallenLeaves.prefab", 1f),
        };

        [MenuItem("From Nothing/Content/Vegetation Comparison Scene")]
        public static string Run()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Scenes/Test")) AssetDatabase.CreateFolder("Assets/_Game/Scenes", "Test");
            Directory.CreateDirectory(Out);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.35f; sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.8f); RenderSettings.ambientEquatorColor = new Color(0.45f, 0.48f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.16f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "ForestFloor"; ground.transform.localScale = new Vector3(20f, 1f, 8f);
            ground.transform.position = new Vector3(60f, 0f, 0f);
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gm.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/forest_leaves_02/forest_leaves_02_diff_2k.jpg"));
            gm.SetTextureScale("_BaseMap", new Vector2(80f, 32f)); gm.SetFloat("_Smoothness", 0.1f);
            ground.GetComponent<Renderer>().sharedMaterial = gm;

            var log = new System.Text.StringBuilder();
            Row(Broadleaf, new Vector3(0f, 0f, 0f), 10f, "broadleaf", 13f, log);
            Row(Conifers, new Vector3(70f, 0f, 0f), 10f, "conifer", 15f, log);
            Row(Understory, new Vector3(140f, 0f, 0f), 2.2f, "understory", 3.2f, log);

            EditorSceneManager.SaveScene(scene, ScenePath);
            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            File.WriteAllText($"{Out}/comparison_log.md", log.ToString());
            return log.ToString();
        }

        private static void Row((string label, string path, float scale)[] items, Vector3 origin, float spacing, string name, float viewHeight, System.Text.StringBuilder log)
        {
            int placed = 0;
            for (int i = 0; i < items.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(items[i].path);
                if (prefab == null) { log.AppendLine($"- {items[i].label}: not in project ({items[i].path})"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.name = items[i].label;
                go.transform.position = origin + new Vector3(i * spacing, 0f, 0f);
                go.transform.localScale *= items[i].scale;
                go.transform.rotation = Quaternion.Euler(0f, 30f * i, 0f);
                float h = 0f; foreach (var r in go.GetComponentsInChildren<Renderer>()) h = Mathf.Max(h, r.bounds.max.y);
                log.AppendLine($"- {items[i].label}: height {h:0.0} m");
                // Close-up from eye height (bark / leaf detail).
                var p = go.transform.position;
                float d = Mathf.Max(1.6f, h * 0.45f);
                PreviewRenderer.Shot(p + new Vector3(0.4f, 1.6f, -d), p + new Vector3(0f, Mathf.Min(h * 0.45f, 3f), 0f), $"{Out}/{name}_{i}_close.png", 55f, 1280, 720);
                placed++;
            }
            float mid = (items.Length - 1) * spacing * 0.5f;
            var c = origin + new Vector3(mid, 0f, 0f);
            float dist = items.Length * spacing * (spacing > 5f ? 0.42f : 0.38f);
            PreviewRenderer.Shot(c + new Vector3(0f, 1.7f, -dist), c + new Vector3(0f, viewHeight * 0.35f, 0f), $"{Out}/{name}_row.png", 50f, 1920, 820);
        }
    }
}
