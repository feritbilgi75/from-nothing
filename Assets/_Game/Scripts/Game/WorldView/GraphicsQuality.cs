using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FromNothing.Game
{
    public enum GraphicsPreset { Low = 0, Medium = 1, High = 2, Ultra = 3, UltraPlus = 4 }

    /// <summary>Camera anti-aliasing choice (persisted as int in GameSettings).</summary>
    public enum AaMode { Off = 0, Fxaa = 1, Smaa = 2, Taa = 3 }

    /// <summary>
    /// Scalable rendering presets (shadows, SSAO, ground-cover density/distance, water quality). Purely visual:
    /// gameplay never reads these. Values are applied to the active URP asset in memory; the original asset values
    /// are restored when the application quits so editor play sessions never leave the asset modified.
    /// </summary>
    public static class GraphicsQuality
    {
        public struct Profile
        {
            public int ShadowResolution;
            public float ShadowDistance;
            public int Cascades;
            public Vector3 CascadeSplit;
            public SoftShadowQuality SoftShadows;
            public bool Ssao;
            /// <summary>Metres between near-field ground-cover candidates (0 disables the dense layer).</summary>
            public float GroundCoverSpacing;
            public float GroundCoverDistance;
            /// <summary>Full-detail grass blades within this distance; simplified blades beyond.</summary>
            public float GrassLod0Distance;
            public bool SimpleWater;
            public float DecorDistance;
            /// <summary>Screen-space sun shafts (SunShaftsFeature).</summary>
            public bool SunShafts;
            /// <summary>QualitySettings.lodBias: how far trees keep their full-detail LOD (and are drawn at all).</summary>
            public float LodBias;
            /// <summary>Photogrammetry decoration (ScanPropCatalog).</summary>
            public bool ScanProps;
            /// <summary>Distant tree impostors drawn out to this many chunks (128 m) from the player (0 = off).</summary>
            public int FarTreeChunks;
            // Maximum Fidelity 5.0 experimental features (preset defaults; each can be forced on/off in settings).
            public bool VolumetricLight, Ssgi, WaterSsr, VolumetricClouds, Pom;
        }

        public static readonly Profile[] Profiles =
        {
            // Low
            new Profile { ShadowResolution = 1024, ShadowDistance = 70f, Cascades = 2, CascadeSplit = new Vector3(0.25f, 0.5f, 0.75f), SoftShadows = SoftShadowQuality.Low,
                          Ssao = false, GroundCoverSpacing = 0f, GroundCoverDistance = 0f, SimpleWater = true, DecorDistance = 70f, SunShafts = false, LodBias = 0.6f, FarTreeChunks = 0 },
            // Medium
            new Profile { ShadowResolution = 2048, ShadowDistance = 120f, Cascades = 3, CascadeSplit = new Vector3(0.12f, 0.38f, 0.75f), SoftShadows = SoftShadowQuality.Medium,
                          Ssao = true, GroundCoverSpacing = 1.3f, GroundCoverDistance = 42f, GrassLod0Distance = 8f, SimpleWater = false, DecorDistance = 95f, SunShafts = false, LodBias = 0.9f, ScanProps = true, FarTreeChunks = 3 },
            // High
            new Profile { ShadowResolution = 4096, ShadowDistance = 180f, Cascades = 4, CascadeSplit = new Vector3(0.067f, 0.2f, 0.47f), SoftShadows = SoftShadowQuality.High,
                          Ssao = true, GroundCoverSpacing = 0.9f, GroundCoverDistance = 60f, GrassLod0Distance = 14f, SimpleWater = false, DecorDistance = 110f, SunShafts = true, LodBias = 1.0f, ScanProps = true, FarTreeChunks = 5 },
            // Ultra
            new Profile { ShadowResolution = 4096, ShadowDistance = 230f, Cascades = 4, CascadeSplit = new Vector3(0.05f, 0.16f, 0.42f), SoftShadows = SoftShadowQuality.High,
                          Ssao = true, GroundCoverSpacing = 0.72f, GroundCoverDistance = 80f, GrassLod0Distance = 22f, SimpleWater = false, DecorDistance = 140f, SunShafts = true, LodBias = 1.6f, ScanProps = true, FarTreeChunks = 7 },
            // Ultra+ (experimental, quality over frame rate): longer shadows, denser and farther grass, full-detail
            // blades to 32 m, trees keep full detail twice as far.
            new Profile { ShadowResolution = 4096, ShadowDistance = 300f, Cascades = 4, CascadeSplit = new Vector3(0.04f, 0.13f, 0.38f), SoftShadows = SoftShadowQuality.High,
                          Ssao = true, GroundCoverSpacing = 0.6f, GroundCoverDistance = 100f, GrassLod0Distance = 32f, SimpleWater = false, DecorDistance = 160f, SunShafts = true, LodBias = 2.2f, ScanProps = true, FarTreeChunks = 9, VolumetricLight = true, WaterSsr = true, Pom = true },
        };

        public static GraphicsPreset Preset { get; private set; } = GraphicsPreset.High;
        public static Profile Current { get; private set; } = Profiles[(int)GraphicsPreset.High];
        /// <summary>Raised after settings change; ground cover rebuilds on it.</summary>
        public static event Action Changed;

        private static bool _captured;
        private static int _origRes, _origCascades;
        private static float _origDist, _origScale = 1f;
        private static Vector3 _origSplit;
        private static readonly List<(ScriptableRendererFeature f, bool active)> _origFeatures = new List<(ScriptableRendererFeature, bool)>();

        /// <summary>Applies the player's saved settings (preset + independent overrides).</summary>
        public static void ApplyFromSettings()
        {
            var s = GameSettings.Current;
            var p = Profiles[Mathf.Clamp(s.GraphicsPreset, 0, Profiles.Length - 1)];
            p.Ssao = p.Ssao && s.AmbientOcclusion;
            float density = Mathf.Clamp(s.GroundCoverDensity, 0f, 1.5f);
            if (density <= 0.01f || p.GroundCoverSpacing <= 0f) p.GroundCoverSpacing = 0f;
            else p.GroundCoverSpacing /= Mathf.Sqrt(density);
            if (p.GroundCoverDistance > 0f) p.GroundCoverDistance *= Mathf.Clamp(s.GrassDistance, 0.5f, 1.5f);
            p.LodBias *= Mathf.Clamp(s.TreeDetailDistance, 0.5f, 2f);
            p.VolumetricLight = Tri(s.VolumetricLight, p.VolumetricLight);
            p.Ssgi = Tri(s.Ssgi, p.Ssgi);
            p.WaterSsr = Tri(s.WaterReflections, p.WaterSsr);
            p.VolumetricClouds = Tri(s.VolumetricClouds, p.VolumetricClouds);
            p.Pom = Tri(s.Parallax, p.Pom);
            Apply((GraphicsPreset)Mathf.Clamp(s.GraphicsPreset, 0, Profiles.Length - 1), p);
            RenderScale = Mathf.Clamp(s.RenderScale, 0.5f, 1f);
            Aa = (AaMode)Mathf.Clamp(s.AntiAliasing, 0, 3);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) urp.renderScale = RenderScale;
            ApplyCamera(Camera.main);
        }

        /// <summary>-1 = preset default, 0 = off, 1 = on.</summary>
        private static bool Tri(int v, bool preset) => v < 0 ? preset : v > 0;

        public static AaMode Aa { get; private set; } = AaMode.Smaa;
        public static float RenderScale { get; private set; } = 1f;
        private static Camera _aaCamera;
        private static AaMode _aaApplied = (AaMode)(-1);

        /// <summary>Applies the anti-aliasing choice to a camera (call when the active camera changes).</summary>
        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            if (cam == _aaCamera && _aaApplied == Aa) return;
            _aaCamera = cam; _aaApplied = Aa;
            var data = cam.GetUniversalAdditionalCameraData();
            switch (Aa)
            {
                case AaMode.Off: data.antialiasing = AntialiasingMode.None; break;
                case AaMode.Fxaa: data.antialiasing = AntialiasingMode.FastApproximateAntialiasing; break;
                case AaMode.Smaa: data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High; break;
                case AaMode.Taa:
                    data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                    data.taaSettings = TemporalAA.Settings.Create();
                    var t = data.taaSettings; t.quality = TemporalAAQuality.High; t.baseBlendFactor = 0.88f; t.varianceClampScale = 0.9f; t.contrastAdaptiveSharpening = 0.25f;
                    data.taaSettings = t;
                    break;
            }
        }

        /// <summary>Clears TAA history (teleports, respawn, camera cuts) so the previous view never ghosts in.</summary>
        public static void ResetTemporalHistory(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data.antialiasing == AntialiasingMode.TemporalAntiAliasing) data.resetHistory = true;
        }

        public static void Apply(GraphicsPreset preset, Profile p) => Apply(preset, p, true);

        /// <summary>notify = false: rendering-only change (benchmark feature sweeps) without rebuilding ground cover.</summary>
        public static void Apply(GraphicsPreset preset, Profile p, bool notify)
        {
            QualitySettings.lodBias = p.LodBias > 0f ? p.LodBias : 1f;
            TreeDetail.UseFull = preset == GraphicsPreset.UltraPlus; // Ultra+: authored full-detail bark on the nearest tree LOD
            foreach (var td in UnityEngine.Object.FindObjectsByType<TreeDetail>(FindObjectsInactive.Include)) td.Refresh();
            Preset = preset;
            Current = p;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                Capture(urp);
                urp.mainLightShadowmapResolution = p.ShadowResolution;
                urp.shadowDistance = p.ShadowDistance;
                urp.shadowCascadeCount = p.Cascades;
                if (p.Cascades == 4) urp.cascade4Split = p.CascadeSplit;
                else if (p.Cascades == 3) urp.cascade3Split = new Vector2(p.CascadeSplit.x, p.CascadeSplit.y);
                else if (p.Cascades == 2) urp.cascade2Split = p.CascadeSplit.x;
                foreach (var f in RendererFeatures(urp))
                    if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") f.SetActive(p.Ssao);
            }
            var sun = RenderSettings.sun;
            if (sun != null && sun.TryGetComponent<UniversalAdditionalLightData>(out var ald)) ald.softShadowQuality = p.SoftShadows;
            if (p.SimpleWater) Shader.EnableKeyword("FN_WATER_SIMPLE"); else Shader.DisableKeyword("FN_WATER_SIMPLE");
            SunShaftsFeature.Enabled = p.SunShafts;
            ScreenEffectsFeature.VolumetricEnabled = p.VolumetricLight;
            ScreenEffectsFeature.SsgiEnabled = p.Ssgi;
            Keyword("FN_WATER_SSR", p.WaterSsr && !p.SimpleWater);
            Keyword("FN_VOLUMETRIC_CLOUDS", p.VolumetricClouds);
            Keyword("FN_TERRAIN_POM", p.Pom);
            if (notify) Changed?.Invoke();
        }

        private static void Keyword(string k, bool on) { if (on) Shader.EnableKeyword(k); else Shader.DisableKeyword(k); }

        private static IEnumerable<ScriptableRendererFeature> RendererFeatures(UniversalRenderPipelineAsset urp)
        {
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field?.GetValue(urp) is ScriptableRendererData[] list)
                foreach (var d in list)
                    if (d != null) foreach (var f in d.rendererFeatures) yield return f;
        }

        private static void Capture(UniversalRenderPipelineAsset urp)
        {
            if (_captured) return;
            _captured = true;
            _origRes = urp.mainLightShadowmapResolution;
            _origDist = urp.shadowDistance;
            _origCascades = urp.shadowCascadeCount;
            _origSplit = urp.cascade4Split;
            _origScale = urp.renderScale;
            foreach (var f in RendererFeatures(urp)) if (f != null) _origFeatures.Add((f, f.isActive));
            Application.quitting += Restore;
        }

        private static void Restore()
        {
            Application.quitting -= Restore;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null && _captured)
            {
                urp.mainLightShadowmapResolution = _origRes;
                urp.shadowDistance = _origDist;
                urp.shadowCascadeCount = _origCascades;
                urp.cascade4Split = _origSplit;
                urp.renderScale = _origScale;
            }
            foreach (var (f, active) in _origFeatures) if (f != null) f.SetActive(active);
            _origFeatures.Clear();
            Shader.DisableKeyword("FN_WATER_SIMPLE");
            foreach (var k in new[] { "FN_WATER_SSR", "FN_VOLUMETRIC_CLOUDS", "FN_TERRAIN_POM" }) Shader.DisableKeyword(k);
            _captured = false;
        }
    }
}
