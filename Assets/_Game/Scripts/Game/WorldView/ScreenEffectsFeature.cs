using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace FromNothing.Game
{
    /// <summary>
    /// Maximum Fidelity 5.0 experimental screen effects (Render Graph, URP 17), each independently toggled by
    /// GraphicsQuality and off by default:
    ///  * Volumetric light: shadow-aware ray-marched sun scattering (FN_VolumetricLight.shader), half resolution.
    ///  * SSGI (proof of concept): half-resolution screen-space diffuse ray march gathering one bounce of on-screen
    ///    lighting, depth-aware blur, added as colour bleeding (FN_SSGI.shader). Not full GI: off-screen and occluded
    ///    light is missing; no temporal accumulation.
    /// </summary>
    public sealed class ScreenEffectsFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public sealed class Settings
        {
            public Shader VolumetricShader;
            public Shader SsgiShader;
            [Range(0f, 4f)] public float VolumetricIntensity = 1.2f;
            public float VolumetricDistance = 160f;
            [Range(8, 64)] public int VolumetricSteps = 32;
            [Range(0f, 0.95f)] public float Anisotropy = 0.6f;
            [Range(0f, 3f)] public float SsgiIntensity = 1.0f;
            public float SsgiRadius = 3f;
        }

        public Settings settings = new Settings();
        public static bool VolumetricEnabled;
        public static bool SsgiEnabled;

        private Material _vl, _gi;
        private VolumetricPass _vlPass;
        private SsgiPass _giPass;

        public override void Create()
        {
            _vlPass = new VolumetricPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
            _vlPass.ConfigureInput(ScriptableRenderPassInput.Depth);
            _giPass = new SsgiPass { renderPassEvent = RenderPassEvent.AfterRenderingSkybox };
            _giPass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (SsgiEnabled && settings.SsgiShader != null)
            {
                if (_gi == null) _gi = CoreUtils.CreateEngineMaterial(settings.SsgiShader);
                _giPass.Material = _gi; _giPass.Config = settings;
                renderer.EnqueuePass(_giPass);
            }
            if (VolumetricEnabled && settings.VolumetricShader != null)
            {
                if (_vl == null) _vl = CoreUtils.CreateEngineMaterial(settings.VolumetricShader);
                _vlPass.Material = _vl; _vlPass.Config = settings;
                renderer.EnqueuePass(_vlPass);
            }
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(_vl); CoreUtils.Destroy(_gi); }

        private sealed class PassData { public TextureHandle Source; public Material Mat; public int Pass; }

        private static TextureHandle Tex(RenderGraph rg, UniversalCameraData cam, int div, string name, RenderTextureFormat fmt)
        {
            var d = cam.cameraTargetDescriptor;
            d.width = Mathf.Max(1, d.width / div); d.height = Mathf.Max(1, d.height / div);
            d.depthBufferBits = 0; d.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None; d.msaaSamples = 1;
            d.colorFormat = fmt;
            return UniversalRenderer.CreateRenderGraphTexture(rg, d, name, false, FilterMode.Bilinear);
        }

        private static void Blit(RenderGraph rg, string name, TextureHandle src, TextureHandle dst, Material m, int pass, TextureHandle extra, bool globals)
        {
            using var b = rg.AddRasterRenderPass<PassData>(name, out var d);
            d.Source = src; d.Mat = m; d.Pass = pass;
            b.UseTexture(src);
            if (extra.IsValid()) b.UseTexture(extra);
            if (globals) b.UseAllGlobalTextures(true);
            b.SetRenderAttachment(dst, 0);
            b.SetRenderFunc((PassData p, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, p.Source, new Vector4(1, 1, 0, 0), p.Mat, p.Pass));
        }

        private sealed class VolumetricPass : ScriptableRenderPass
        {
            public Material Material; public Settings Config;
            private static readonly int ParamsId = Shader.PropertyToID("_VLParams");

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                var cam = frameData.Get<UniversalCameraData>();
                if (res.isActiveTargetBackBuffer || cam.camera.cameraType != CameraType.Game || Material == null) return;
                Material.SetVector(ParamsId, new Vector4(Config.VolumetricIntensity, Config.VolumetricDistance, Config.VolumetricSteps, Config.Anisotropy));
                var march = Tex(rg, cam, 2, "_VLMarch", RenderTextureFormat.RGHalf);
                var blur = Tex(rg, cam, 2, "_VLBlur", RenderTextureFormat.RHalf);
                Blit(rg, "Volumetric Light March", res.activeColorTexture, march, Material, 0, res.cameraDepthTexture, true);
                Blit(rg, "Volumetric Light Blur", march, blur, Material, 1, res.cameraDepthTexture, true);
                Blit(rg, "Volumetric Light Composite", blur, res.activeColorTexture, Material, 2, TextureHandle.nullHandle, false);
            }
        }

        private sealed class SsgiPass : ScriptableRenderPass
        {
            public Material Material; public Settings Config;
            private static readonly int ParamsId = Shader.PropertyToID("_GIParams");

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                var cam = frameData.Get<UniversalCameraData>();
                if (res.isActiveTargetBackBuffer || cam.camera.cameraType != CameraType.Game || Material == null) return;
                Material.SetVector(ParamsId, new Vector4(Config.SsgiIntensity, Config.SsgiRadius, 0, 0));
                var colorCopy = Tex(rg, cam, 2, "_GISource", RenderTextureFormat.ARGBHalf);
                var gather = Tex(rg, cam, 2, "_GIGather", RenderTextureFormat.ARGBHalf);
                var blur = Tex(rg, cam, 2, "_GIBlur", RenderTextureFormat.ARGBHalf);
                Blit(rg, "SSGI Downsample", res.activeColorTexture, colorCopy, Material, 0, TextureHandle.nullHandle, false);
                Blit(rg, "SSGI Gather", colorCopy, gather, Material, 1, res.cameraDepthTexture, true);
                Blit(rg, "SSGI Blur", gather, blur, Material, 2, res.cameraDepthTexture, true);
                // Composite needs the full-res scene colour (albedo estimate) and the blurred gather.
                var full = Tex(rg, cam, 1, "_GIComposite", RenderTextureFormat.ARGBHalf);
                using (var b = rg.AddRasterRenderPass<PassData>("SSGI Composite", out var d))
                {
                    d.Source = res.activeColorTexture; d.Mat = Material; d.Pass = 3;
                    b.UseTexture(res.activeColorTexture);
                    b.UseTexture(blur);
                    b.SetRenderAttachment(full, 0);
                    var blurH = blur;
                    b.SetRenderFunc((PassData p, RasterGraphContext c) =>
                    {
                        p.Mat.SetTexture("_GITex", blurH);
                        Blitter.BlitTexture(c.cmd, p.Source, new Vector4(1, 1, 0, 0), p.Mat, p.Pass);
                    });
                }
                Blit(rg, "SSGI Copy Back", full, res.activeColorTexture, Material, 4, TextureHandle.nullHandle, false);
            }
        }
    }
}
