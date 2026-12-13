using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Environment: sun, ambient gradient, distance fog and global foliage wind, driven by the replicated world clock
    /// (GameContext.TimeOfDay). Nights are cosy moonlit blue rather than black.
    /// </summary>
    [ExecuteAlways]
    public sealed class EnvironmentController : MonoBehaviour
    {
        private static readonly int GlobalWindId = Shader.PropertyToID("_FN_GlobalWind");

        public Light Sun;
        [Header("Sky & ambient")]
        public Color SkyColor = new Color(0.62f, 0.80f, 0.93f);
        public Color EquatorColor = new Color(0.86f, 0.90f, 0.88f);
        public Color GroundColor = new Color(0.55f, 0.55f, 0.47f);
        [Header("Fog")]
        public Color FogColor = new Color(0.80f, 0.89f, 0.94f);
        public float FogStart = 110f;   // legacy (linear fog), unused
        public float FogEnd = 420f;     // legacy (linear fog), unused
        public float FogDensity = 0.00045f;
        [Header("Wind")]
        public Vector2 WindDirection = new Vector2(0.8f, 0.6f);
        [Range(0, 2)] public float WindStrength = 1f;

        [Header("Day / night")]
        public Color NightSky = new Color(0.16f, 0.22f, 0.36f);
        public Color NightFog = new Color(0.18f, 0.24f, 0.36f);
        public Color SunsetLight = new Color(1f, 0.68f, 0.45f);
        public Color MoonLight = new Color(0.55f, 0.65f, 0.95f);

        private void OnEnable() => Apply();

        private void Update()
        {
            if (!Application.isPlaying || Sun == null) return;
            var ctx = GameContext.Current;
            if (ctx == null || !ctx.WorldReady) return;
            float t = ctx.TimeOfDay;                       // 0.25 sunrise, 0.5 noon, 0.75 sunset
            float elevation = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f);
            float day = Mathf.Clamp01(elevation * 3f + 0.25f);
            float golden = Mathf.Clamp01(1f - Mathf.Abs(elevation) * 4f) * day;
            bool isDay = elevation > -0.08f;
            // Sun by day, moon (opposite side) by night: one shadow-casting light.
            float pitch = isDay ? Mathf.Lerp(8f, 62f, Mathf.Clamp01(elevation)) : Mathf.Lerp(15f, 45f, Mathf.Clamp01(-elevation));
            float yaw = Mathf.Lerp(-110f, 110f, Mathf.Repeat(t - 0.25f, 0.5f) / 0.5f);
            Sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            Sun.color = isDay ? Color.Lerp(new Color(1f, 0.94f, 0.85f), SunsetLight, golden) : MoonLight;
            Sun.intensity = isDay ? Mathf.Lerp(0.35f, 1.35f, day) : 0.28f;
            RenderSettings.ambientSkyColor = Color.Lerp(NightSky, SkyColor, day);
            RenderSettings.ambientEquatorColor = Color.Lerp(NightSky * 0.9f, Color.Lerp(EquatorColor, SunsetLight, golden * 0.4f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(NightSky * 0.6f, GroundColor, day);
            RenderSettings.fogColor = Color.Lerp(NightFog, Color.Lerp(FogColor, SunsetLight, golden * 0.25f), day);
            Shader.SetGlobalVector(GlobalWindId, new Vector4(WindDirection.x, 0f, WindDirection.y, Mathf.Lerp(0.5f, 1.6f, ctx.WindStrength)));
            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_ZenithColor"))
            {
                if (!_skyCaptured)
                {
                    _dayZenith = sky.GetColor("_ZenithColor"); _dayHorizon = sky.GetColor("_HorizonColor");
                    _dayCloud = sky.GetColor("_CloudColor"); _dayCloudShadow = sky.GetColor("_CloudShadow");
                    _skyCaptured = true;
                }
                sky.SetColor("_ZenithColor", Color.Lerp(new Color(0.06f, 0.09f, 0.2f), _dayZenith, day));
                sky.SetColor("_HorizonColor", Color.Lerp(NightFog, Color.Lerp(_dayHorizon, SunsetLight, golden * 0.5f), day));
                sky.SetColor("_CloudColor", Color.Lerp(new Color(0.3f, 0.35f, 0.48f), Color.Lerp(_dayCloud, new Color(1f, 0.85f, 0.75f), golden * 0.6f), day));
                sky.SetColor("_CloudShadow", Color.Lerp(new Color(0.17f, 0.21f, 0.32f), _dayCloudShadow, day));
            }
            if (Water != null && Water.HasProperty("_FoamColor"))
            {
                if (!_waterCaptured) { _dayFoam = Water.GetColor("_FoamColor"); _waterCaptured = true; }
                Water.SetColor("_FoamColor", Color.Lerp(new Color(0.4f, 0.47f, 0.6f), _dayFoam, day));
            }
        }

        public Material Water;
        private bool _skyCaptured, _waterCaptured;
        private Color _dayZenith, _dayHorizon, _dayCloud, _dayCloudShadow, _dayFoam;

        private void OnDisable()
        {
            // Restore the shared sky material so play-mode tinting never leaks into the asset.
            var sky = RenderSettings.skybox;
            if (_skyCaptured && sky != null)
            {
                sky.SetColor("_ZenithColor", _dayZenith); sky.SetColor("_HorizonColor", _dayHorizon);
                sky.SetColor("_CloudColor", _dayCloud); sky.SetColor("_CloudShadow", _dayCloudShadow);
            }
            if (_waterCaptured && Water != null) Water.SetColor("_FoamColor", _dayFoam);
        }
        private void OnValidate() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SkyColor;
            RenderSettings.ambientEquatorColor = EquatorColor;
            RenderSettings.ambientGroundColor = GroundColor;
            // Atmospheric depth, not a wall: exponential² haze keeps landmarks kilometres away readable
            // (≈80 % visible at 1 km, ≈30 % at 2.5 km). The old linear 110–420 m fog washed out the world.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogColor = FogColor;
            if (Sun != null) RenderSettings.sun = Sun;
            Shader.SetGlobalVector(GlobalWindId, new Vector4(WindDirection.x, 0f, WindDirection.y, WindStrength));
        }
    }
}
