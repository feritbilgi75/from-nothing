// FROM NOTHING - Fundamental Realism: URP content provider for reference configurations A (AF6 production look) and
// B (redesigned URP). Config A reuses the game's own environment objects, materials and meshes unchanged.
using System.IO;
using FromNothing.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FromNothing.Realism.EditorTools
{
    public sealed class UrpRefContent : IRefContent
    {
        private const string Gen = RefBuilder.Gen;
        public bool Supports(RefConfig c) => c != RefConfig.C;

        public void SetupEnvironment(RefConfig c, Camera cam)
        {
            var active = EditorSceneManager.GetActiveScene();
            var game = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Game.unity", OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(game);
            var sky = RenderSettings.skybox;
            var ambientMode = RenderSettings.ambientMode;
            EditorSceneManager.SetActiveScene(active);
            GameObject Copy(string name)
            {
                foreach (var g in game.GetRootGameObjects())
                    if (g.name == name) { var cpy = Object.Instantiate(g); cpy.name = name; SceneManagerMove(cpy, active); return cpy; }
                return null;
            }
            var sun = Copy("Sun");
            var env = Copy("Environment");
            var post = Copy("PostProcess");
            var ocean = Copy("Ocean");
            EditorSceneManager.CloseScene(game, true);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.sun = sun.GetComponent<Light>();
            var ec = env.GetComponent<EnvironmentController>();
            ec.Sun = sun.GetComponent<Light>();
            env.AddComponent<UrpRefLighting>();
            var ov = ocean.GetComponent<OceanView>();
            ov.Follow = cam.transform;
            ocean.GetComponent<MeshRenderer>().sharedMaterial = WaterMaterial();
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            if (c == RefConfig.B || c == RefConfig.B2) RedesignLook(post.GetComponent<Volume>(), ec, sun.GetComponent<Light>());
        }

        private static void SceneManagerMove(GameObject g, UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, s);

        /// <summary>Configuration B lighting/post calibration (see FUNDAMENTAL_REALISM_REPORT.md for the reasoning).</summary>
        private static void RedesignLook(Volume vol, EnvironmentController ec, Light sun)
        {
            string path = $"{Gen}/PP_RealismB.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(vol.sharedProfile), path);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p.TryGet<ColorAdjustments>(out var ca)) { ca.saturation.Override(-4f); ca.contrast.Override(4f); ca.postExposure.Override(0f); }
            if (p.TryGet<Vignette>(out var vg)) vg.active = false;
            if (p.TryGet<Bloom>(out var bl)) { bl.intensity.Override(0.06f); bl.threshold.Override(1.4f); }
            if (p.TryGet<Tonemapping>(out var tm)) tm.mode.Override(TonemappingMode.ACES);
            EditorUtility.SetDirty(p);
            vol.sharedProfile = p;
        }

        private static Material WaterMaterial()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null && m.shader != null && m.shader.name == "FromNothing/StylizedWater" && !m.name.Contains("River")) return m;
            }
            return null;
        }

        public Material Terrain(RefConfig c, bool far)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Terrain.mat");
            if (c == RefConfig.A) return src;
            string path = $"{Gen}/M_RefTerrainB.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(src);
            EditorUtility.SetDirty(m);
            return m;
        }

        public Material Stream(RefConfig c)
        {
            string path = $"{Gen}/M_RefRiver_{c}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(WaterMaterial()); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(WaterMaterial());
            // same values as WorldStreamer.RiverMaterial (AF6)
            m.SetFloat("_River", 1f);
            m.SetFloat("_FoamDistance", 0.45f);
            m.SetColor("_ScatterColor", new Color(0.07f, 0.13f, 0.10f));
            m.SetColor("_ShallowTint", new Color(0.55f, 0.62f, 0.48f));
            m.SetVector("_Absorption", new Vector4(0.55f, 0.32f, 0.3f, 0f));
            m.SetFloat("_Clarity", 0.55f);
            m.SetFloat("_DetailStrength", 0.6f);
            if (c == RefConfig.B || c == RefConfig.B2)
            {
                // clearer shallow stream: darker body, less milky tint, bed visible
                m.SetColor("_ShallowTint", new Color(0.34f, 0.4f, 0.3f));
                m.SetColor("_ScatterColor", new Color(0.035f, 0.07f, 0.05f));
                m.SetVector("_Absorption", new Vector4(0.42f, 0.24f, 0.22f, 0f));
                m.SetFloat("_Clarity", 0.85f);
                m.SetFloat("_FoamDistance", 0.12f);
                m.SetColor("_FoamColor", new Color(0.8f, 0.83f, 0.82f, 0.6f));
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Asset(string name, Shader sh)
        {
            string path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            return m;
        }

        public Material Lit(RefConfig c, string name, Texture2D albedo, Texture2D normal, float smoothness, Vector2 tiling)
        {
            var m = Asset(name, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", tiling);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", smoothness); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public Material Leaves(RefConfig c, string name, Texture2D albedo, Texture2D normal, Color transmission)
        {
            var m = Asset(name, Shader.Find("FromNothing/Foliage"));
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Smoothness", 0.22f);
            m.SetFloat("_Translucency", 0.6f);
            m.SetColor("_TranslucencyColor", transmission * 1.6f);
            m.SetFloat("_WindStrength", 0.05f);
            m.SetFloat("_Flutter", 0.015f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public Material GrassCards(RefConfig c, Texture2D atlas, Texture2D normal)
        {
            if (c == RefConfig.B2) return Resources.Load<Material>("FN/M_GrassCards"); // production material
            var m = Asset($"M_{c}_GrassCards", Shader.Find("FromNothing/Foliage"));
            m.SetTexture("_BaseMap", atlas);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cutoff", 0.42f);
            m.SetFloat("_Smoothness", 0.18f);
            m.SetFloat("_Translucency", 0.45f);
            m.SetColor("_TranslucencyColor", new Color(0.7f, 0.85f, 0.35f));
            m.SetFloat("_WindStrength", 0.6f);
            m.SetFloat("_Flutter", 0.01f);
            m.SetFloat("_NormalUp", 0.55f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public GameObject GameTree(RefWorld.Species s, int variant)
        {
            string fam = s == RefWorld.Species.Oak ? "Common" : s == RefWorld.Species.Birch ? "Birch" : "Pine";
            return AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Resources/Tree_{fam}_{variant % 8 + 1}.prefab");
        }

        public RefDecor.Kind[] GameGrass()
        {
            var mat = Resources.Load<Material>("FN/M_GrassBlades");
            var kinds = new[] { GroundCoverMeshes.Kind.Short, GroundCoverMeshes.Kind.Medium, GroundCoverMeshes.Kind.Tall, GroundCoverMeshes.Kind.Medium, GroundCoverMeshes.Kind.Short };
            var r = new RefDecor.Kind[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                string path = $"{Gen}/GameGrass_{kinds[i]}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null) { mesh = Object.Instantiate(GroundCoverMeshes.Get(kinds[i], false)); AssetDatabase.CreateAsset(mesh, path); }
                r[i] = new RefDecor.Kind { Mesh = mesh, Materials = new[] { mat }, Scale = 1f };
            }
            return r;
        }

        public RefDecor.Kind[] GameFarTrees()
        {
            var r = new RefDecor.Kind[3];
            string[] fam = { "Common", "Birch", "Pine" };
            for (int i = 0; i < 3; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Resources/Tree_{fam[i]}_1.prefab");
                var far = prefab.transform.Find("ModelFar");
                var mats = far.GetComponent<MeshRenderer>().sharedMaterials;
                bool impostor = mats.Length > 0 && mats[0] != null && mats[0].shader.name == "FromNothing/TreeImpostor";
                r[i] = new RefDecor.Kind { Mesh = far.GetComponent<MeshFilter>().sharedMesh, Materials = mats, Scale = impostor ? far.localScale.x : 1.25f };
            }
            return r;
        }

        public GameObject Scan(RefConfig c, string id, string variant)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Resources/Scan/Scan_{variant}.prefab");
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            return go;
        }

        public void Finish(RefConfig c, GameObject root) { }
    }
}
