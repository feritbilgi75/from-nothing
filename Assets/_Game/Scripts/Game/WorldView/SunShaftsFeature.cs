using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace FromNothing.Game
{
    /// <summary>
    /// Optional screen-space sun shafts (High / Ultra): a quarter-resolution mask of bright sky pixels near the sun
    /// (depth-tested, so trees, terrain and buildings occlude it), a radial blur toward the sun's screen position, and
    /// an additive composite. Follows the real sun direction (_FN_SunDir), fades out when the sun is off-screen, low,
    /// behind clouds/overcast or at night. Render Graph (URP 17) passes only.
    /// </summary>
    public sealed class SunShaftsFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public sealed class Settings
        {
            public Shader Shader;
            [Range(0f, 2f)] public float Intensity = 0.55f;
            [Range(0.2f, 1.5f)] public float Length = 0.85f;
            [Range(0.8f, 1f)] public float Decay = 0.965f;
            public RenderPassEvent Event = RenderPassEvent.BeforeRenderingPostProcessing;
        }

        public Settings settings = new Settings();
        /// <summary>Toggled by GraphicsQuality; the feature stays in the renderer but records nothing when off.</summary>
        public static bool Enabled = true;

        private Material _material;
        private Pass _pass;

        public override void Create()
        {
            _pass = new Pass { renderPassEvent = settings.Event };
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!Enabled || settings.Shader == null) return;
            if (_material == null) _material = CoreUtils.CreateEngineMaterial(settings.Shader);
            _pass.Material = _material;
            _pass.Config = settings;
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

        private sealed class Pass : ScriptableRenderPass
        {
            private static readonly int SunScreenId = Shader.PropertyToID("_SunScreen");
            private static readonly int ParamsId = Shader.PropertyToID("_ShaftParams");
            public Material Material;
            public Settings Config;
            private Material _mat;

            private sealed class PassData { public TextureHandle Source; public Material Mat; public int Pass; }

            public bool Setup(Camera cam, Material mat, Settings s)
            {
                _mat = mat;
                Vector4 sd = Shader.GetGlobalVector("_FN_SunDir");
                Vector4 weather = Shader.GetGlobalVector("_FN_Weather");
                var sunDir = new Vector3(sd.x, sd.y, sd.z);
                if (sunDir.sqrMagnitude < 0.5f || sunDir.y < -0.02f) return false;
                float facing = Vector3.Dot(cam.transform.forward, sunDir);
                if (facing < 0.1f) return false;
                Vector3 vp = cam.WorldToViewportPoint(cam.transform.position + sunDir * 1000f);
                // Fade when the sun leaves the frame (shafts still visible a little outside the edge).
                float edge = Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f));
                float onScreen = Mathf.Clamp01((0.95f - edge) / 0.35f) * Mathf.Clamp01((facing - 0.1f) / 0.3f);
                float lowSun = Mathf.Clamp01((sunDir.y + 0.02f) / 0.08f);
                float clear = 1f - weather.y;
                float strength = s.Intensity * onScreen * lowSun * clear;
                if (strength < 0.01f) return false;
                mat.SetVector(SunScreenId, new Vector4(vp.x, vp.y, cam.aspect, 0f));
                mat.SetVector(ParamsId, new Vector4(strength, s.Length, s.Decay, 0f));
                return true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (resources.isActiveTargetBackBuffer || cameraData.isPreviewCamera || cameraData.camera.cameraType != CameraType.Game) return;
                if (Material == null || Config == null || !Setup(cameraData.camera, Material, Config)) return;
                var desc = cameraData.cameraTargetDescriptor;
                desc.width = Mathf.Max(1, desc.width / 4);
                desc.height = Mathf.Max(1, desc.height / 4);
                desc.depthBufferBits = 0;
                desc.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
                desc.msaaSamples = 1;
                var mask = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_SunShaftMask", true, FilterMode.Bilinear);
                var blur = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_SunShaftBlur", true, FilterMode.Bilinear);

                using (var b = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts Mask", out var d))
                {
                    d.Source = resources.activeColorTexture; d.Mat = _mat; d.Pass = 0;
                    b.UseTexture(d.Source);
                    if (resources.cameraDepthTexture.IsValid()) b.UseTexture(resources.cameraDepthTexture);
                    b.SetRenderAttachment(mask, 0);
                    b.SetRenderFunc((PassData p, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, p.Source, new Vector4(1, 1, 0, 0), p.Mat, p.Pass));
                }
                using (var b = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts Blur", out var d))
                {
                    d.Source = mask; d.Mat = _mat; d.Pass = 1;
                    b.UseTexture(mask);
                    b.SetRenderAttachment(blur, 0);
                    b.SetRenderFunc((PassData p, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, p.Source, new Vector4(1, 1, 0, 0), p.Mat, p.Pass));
                }
                using (var b = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts Composite", out var d))
                {
                    d.Source = blur; d.Mat = _mat; d.Pass = 2;
                    b.UseTexture(blur);
                    b.SetRenderAttachment(resources.activeColorTexture, 0);
                    b.SetRenderFunc((PassData p, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, p.Source, new Vector4(1, 1, 0, 0), p.Mat, p.Pass));
                }
            }
        }
    }
}
