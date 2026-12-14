// FROM NOTHING - Fundamental Realism: HDRP content provider (configuration C) and batch entry point.
// Same RefWorld content as URP configuration B: FoliMesh trees, Poly Haven grass cards / scans / terrain textures,
// log shelter; HDRP materials (translucent foliage with the Foliage diffusion profile, LayeredLit terrain with the same
// four Poly Haven layers as the game's terrain shader), physically based sky, volumetric clouds/fog, SSGI, SSR,
// contact shadows, HDRP water (ocean + river surface on the stream mesh), TAA, automatic exposure.
// Run: Unity -batchmode -projectPath <HDRP project> -executeMethod FromNothing.Realism.EditorTools.HdrpRefBatch.Run
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FromNothing.Realism.EditorTools
{
    public sealed class HdrpRefContent : IRefContent
    {
        private const string Gen = RefBuilder.Gen;
        private static readonly HashSet<string> Plants = new HashSet<string> { "fern_02", "shrub_02", "nettle_plant" };
        private HdrpRefLighting _lighting;
        private Volume _volume;

        public bool Supports(RefConfig c) => c == RefConfig.C;

        public void SetupEnvironment(RefConfig c, Camera cam)
        {
            var asset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>("Assets/HDRPAsset.asset");
            var s = asset.currentPlatformRenderPipelineSettings;
            s.supportSSGI = true; s.supportSSR = true; s.supportVolumetrics = true; s.supportVolumetricClouds = true;
            s.supportSSAO = true; s.supportMotionVectors = true; s.supportWater = true; s.supportTransparentBackface = true;
            s.hdShadowInitParams.maxDirectionalShadowMapResolution = 4096;
            asset.currentPlatformRenderPipelineSettings = s;
            EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset; QualitySettings.renderPipeline = asset;

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
            var hdSun = sunGo.AddComponent<HDAdditionalLightData>();
            hdSun.SetShadowResolution(4096);
            hdSun.interactsWithSky = true; hdSun.angularDiameter = 0.53f;
            var moonGo = new GameObject("Moon");
            var moon = moonGo.AddComponent<Light>(); moon.type = LightType.Directional; moon.shadows = LightShadows.Soft;
            moon.color = new Color(0.72f, 0.8f, 1f);
            var hdMoon = moonGo.AddComponent<HDAdditionalLightData>(); hdMoon.interactsWithSky = false;
            RenderSettings.sun = sun;

            var hdCam = cam.gameObject.AddComponent<HDAdditionalCameraData>();
            hdCam.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hdCam.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;

            var volGo = new GameObject("Volume");
            _volume = volGo.AddComponent<Volume>(); _volume.isGlobal = true;
            string pp = $"{Gen}/HDRP_RefProfile.asset";
            AssetDatabase.DeleteAsset(pp);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, pp);
            var ve = profile.Add<VisualEnvironment>(true); ve.skyType.Override((int)SkyType.PhysicallyBased); ve.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            profile.Add<PhysicallyBasedSky>(false);
            var ex = profile.Add<Exposure>(false);
            ex.mode.Override(ExposureMode.AutomaticHistogram); ex.limitMin.Override(3f); ex.limitMax.Override(15f);
            ex.adaptationSpeedDarkToLight.Override(8f); ex.adaptationSpeedLightToDark.Override(8f); ex.compensation.Override(0.3f);
            profile.Add<Tonemapping>(false).mode.Override(TonemappingMode.ACES);
            var fog = profile.Add<Fog>(false); fog.enabled.Override(true); fog.meanFreePath.Override(2500f); fog.maximumHeight.Override(180f); fog.enableVolumetricFog.Override(true);
            var clouds = profile.Add<VolumetricClouds>(false); clouds.enable.Override(true);
            profile.Add<GlobalIllumination>(false).enable.Override(true);
            profile.Add<ScreenSpaceReflection>(false).enabled.Override(true);
            profile.Add<ScreenSpaceAmbientOcclusion>(false).intensity.Override(0.9f);
            var cs = profile.Add<ContactShadows>(false); cs.enable.Override(true); cs.length.Override(0.2f);
            var sh = profile.Add<HDShadowSettings>(false); sh.maxShadowDistance.Override(160f);
            var bloom = profile.Add<Bloom>(false); bloom.intensity.Override(0.06f);
            profile.Add<WaterRendering>(false).enable.Override(true);
            var dpl = profile.Add<DiffusionProfileList>(true);
            dpl.diffusionProfiles.Override(new[] { Foliage() });
            EditorUtility.SetDirty(profile);
            _volume.sharedProfile = profile;

            _lighting = volGo.AddComponent<HdrpRefLighting>();
            _lighting.Sun = sun; _lighting.Moon = moon; _lighting.Volume = _volume;
            _lighting.Apply("midday");
        }

        private static DiffusionProfileSettings Foliage()
        {
            var p = AssetDatabase.FindAssets("FoliageDiffusionProfile t:DiffusionProfileSettings").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            return p != null ? AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(p) : null;
        }

        private static Material Asset(string name, string shader)
        {
            Directory.CreateDirectory(Gen);
            string path = $"{Gen}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Texture2D T(string path, bool normal = false, bool linear = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (!normal && linear && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public Material Terrain(RefConfig c, bool far)
        {
            var m = Asset(far ? "M_C_TerrainFar" : "M_C_TerrainNear", "HDRP/LayeredLit");
            // layer 0 grass, 1 forest floor, 2 rock, 3 mud (near) / sand (far); same textures and tiling as M_Terrain
            var layers = new[] { ("leafy_grass", 3.5f), ("forest_leaves_02", 4f), ("aerial_rocks_02", 9f), far ? ("sand_01", 4f) : ("brown_mud_02", 3f) };
            m.SetFloat("_LayerCount", 4f);
            m.SetFloat("_VertexColorMode", 1f);
            for (int i = 0; i < 4; i++)
            {
                string d = $"Assets/Realism/Terrain/{layers[i].Item1}";
                m.SetTexture("_BaseColorMap" + i, T($"{d}_diff.jpg"));
                m.SetTexture("_NormalMap" + i, T($"{d}_nor_gl.jpg", true));
                m.SetTexture("_MaskMap" + i, T($"{d}_mask.png", false, true));
                m.SetFloat("_NormalScale" + i, 1f);
                m.SetFloat("_UVBase" + i, 4f); // planar (world xz)
                m.SetFloat("_TexWorldScale" + i, 1f / layers[i].Item2);
                m.SetFloat("_SmoothnessRemapMax" + i, 0.7f);
            }
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        public Material Stream(RefConfig c) => null; // HDRP water surface added in Finish

        public Material Lit(RefConfig c, string name, Texture2D albedo, Texture2D normal, float smoothness, Vector2 tiling)
        {
            var m = Asset(name, "HDRP/Lit");
            m.SetTexture("_BaseColorMap", albedo); m.SetTextureScale("_BaseColorMap", tiling);
            if (normal != null) { m.SetTexture("_NormalMap", normal); m.SetFloat("_NormalScale", 1f); }
            m.SetFloat("_Smoothness", smoothness); m.SetFloat("_Metallic", 0f);
            HDMaterial.ValidateMaterial(m);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        public Material Leaves(RefConfig c, string name, Texture2D albedo, Texture2D normal, Color transmission)
        {
            var m = Lit(c, name, albedo, normal, 0.35f, Vector2.one);
            Foliage(m, 0.5f);
            return m;
        }

        private static void Foliage(Material m, float cutoff)
        {
            m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", cutoff);
            m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_DoubleSidedNormalMode", 1f); m.SetFloat("_CullMode", 0f);
            m.SetFloat("_MaterialID", 5f); m.SetFloat("_TransmissionEnable", 1f); m.SetFloat("_Thickness", 0.35f);
            var fp = Foliage();
            if (fp != null) HDMaterial.SetDiffusionProfile(m, fp);
            HDMaterial.ValidateMaterial(m);
            m.enableInstancing = true; // ValidateMaterial can reset it; required by RefDecor (RenderMeshInstanced)
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
        }

        public Material GrassCards(RefConfig c, Texture2D atlas, Texture2D normal)
        {
            var m = Lit(c, "M_C_GrassCards", atlas, normal, 0.3f, Vector2.one);
            Foliage(m, 0.42f);
            return m;
        }

        public GameObject GameTree(RefWorld.Species s, int variant) => null;
        public RefDecor.Kind[] GameGrass() => Array.Empty<RefDecor.Kind>();
        public RefDecor.Kind[] GameFarTrees() => Array.Empty<RefDecor.Kind>();

        private readonly Dictionary<string, Material> _scanMats = new Dictionary<string, Material>();

        public GameObject Scan(RefConfig c, string id, string variant)
        {
            string dir = $"Assets/Realism/Scans/{id}";
            string fbx = $"{dir}/{id}.fbx";
            if (AssetImporter.GetAtPath(fbx) is ModelImporter imp && (imp.materialImportMode != ModelImporterMaterialImportMode.None || !imp.generateMeshLods))
            { imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.importAnimation = false; imp.generateMeshLods = true; imp.SaveAndReimport(); }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) return null;
            var mf = model.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == variant || f.name == variant + "_LOD0");
            if (mf == null) return null;
            if (!_scanMats.TryGetValue(id, out var mat))
            {
                bool plant = Plants.Contains(id);
                mat = Lit(c, "M_C_Scan_" + id, T(plant ? $"{dir}/{id}_baseA.png" : $"{dir}/{id}_diff.jpg"), T($"{dir}/{id}_nor_gl.jpg", true), 0.5f, Vector2.one);
                var mask = T($"{dir}/{id}_mask.png", false, true);
                if (mask != null) { mat.SetTexture("_MaskMap", mask); mat.SetFloat("_SmoothnessRemapMax", 1f); mat.SetFloat("_AORemapMax", 1f); }
                if (plant) Foliage(mat, 0.5f); else { HDMaterial.ValidateMaterial(mat); mat.enableInstancing = true; }
                _scanMats[id] = mat;
            }
            var root = new GameObject("Scan_" + variant);
            var child = new GameObject("Model");
            child.transform.SetParent(root.transform, false);
            child.transform.localRotation = mf.transform.rotation;
            child.transform.localScale = mf.transform.lossyScale;
            child.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var b = child.GetComponent<MeshRenderer>().bounds;
            child.transform.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z);
            return root;
        }

        public void Finish(RefConfig c, GameObject root)
        {
            var stream = root.transform.Find("Terrain_Stream");
            var river = stream.gameObject.AddComponent<WaterSurface>();
            river.surfaceType = WaterSurfaceType.River;
            river.geometryType = WaterGeometryType.Custom;
            var mr = stream.GetComponent<MeshRenderer>();
            mr.enabled = false;
            river.meshRenderers = new List<MeshRenderer> { mr };
            river.repetitionSize = 40f; river.largeWindSpeed = 8f; river.largeChaos = 0.6f;
            river.largeOrientationValue = 270f; river.largeCurrentSpeedValue = 0.7f;
            river.refractionColor = new Color(0.32f, 0.38f, 0.26f); river.scatteringColor = new Color(0.05f, 0.11f, 0.07f);
            river.absorptionDistance = 1.2f; river.maxRefractionDistance = 0.6f;
            river.foam = true; river.simulationFoamAmount = 0.15f;
            river.tessellation = false;

            var oceanGo = new GameObject("Ocean");
            oceanGo.transform.position = Vector3.zero;
            var ocean = oceanGo.AddComponent<WaterSurface>();
            ocean.surfaceType = WaterSurfaceType.OceanSeaLake;
            ocean.geometryType = WaterGeometryType.Infinite;
            ocean.largeWindSpeed = 14f; ocean.largeChaos = 0.75f; ocean.repetitionSize = 500f;
            ocean.foam = true; ocean.simulationFoamAmount = 0.25f;

            _lighting.Ocean = ocean; _lighting.River = river;
        }
    }

    public static class HdrpRefBatch
    {
        public static void Run()
        {
            var log = new List<string>();
            try
            {
                if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
                log.Add($"Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}, compute={SystemInfo.supportsComputeShaders}, raytracing={SystemInfo.supportsRayTracing}");
                log.Add(RefBuilder.Build(RefConfig.C));
                AssetDatabase.SaveAssets();
                string outPath = Environment.GetEnvironmentVariable("REF_BUILD") ?? "/Users/feritbilgi/From Nothing/Builds/RefC/RefC.app";
                PlayerSettings.productName = "RefC";
                PlayerSettings.runInBackground = true; // capture must not pause when the window loses focus
                PlayerSettings.visibleInBackground = true;
                var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { RefBuilder.ScenePath(RefConfig.C) }, locationPathName = outPath, target = BuildTarget.StandaloneOSX, options = BuildOptions.Development });
                log.Add("build " + r.summary.result + " " + r.summary.totalSize);
            }
            catch (Exception e) { log.Add("EXCEPTION " + e); }
            File.WriteAllLines(Path.Combine(Application.dataPath, "../Results/ref_c_log.txt"), log);
            EditorApplication.Exit(0);
        }
    }
}
