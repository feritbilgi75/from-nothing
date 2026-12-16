using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FromNothing.Game
{
    /// <summary>
    /// Centralised environment lighting, driven by the replicated world clock (GameContext.WorldTime) and the
    /// deterministic weather (WeatherModel): solar path (latitude/declination model), one shadow-casting directional
    /// light (sun by day, moon by night), colour temperature, sky/ambient/haze colours, height fog, a sky-only
    /// realtime reflection probe, global shader parameters for the analytic atmosphere (FN_Atmosphere.hlsl), wind and
    /// rain. Purely cosmetic: lighting is interpolated locally, the clock and weather come from the host.
    /// </summary>
    [ExecuteAlways]
    public sealed class EnvironmentController : MonoBehaviour
    {
        private static readonly int GlobalWindId = Shader.PropertyToID("_FN_GlobalWind");
        private static readonly int SunDirId = Shader.PropertyToID("_FN_SunDir");
        private static readonly int MoonDirId = Shader.PropertyToID("_FN_MoonDir");
        private static readonly int SunRadId = Shader.PropertyToID("_FN_SunRadiance");
        private static readonly int ZenithId = Shader.PropertyToID("_FN_SkyZenith");
        private static readonly int HorizonId = Shader.PropertyToID("_FN_SkyHorizon");
        private static readonly int GroundId = Shader.PropertyToID("_FN_SkyGround");
        private static readonly int HazeId = Shader.PropertyToID("_FN_HazeColor");
        private static readonly int MieId = Shader.PropertyToID("_FN_MieColor");
        private static readonly int HeightFogId = Shader.PropertyToID("_FN_HeightFog");
        private static readonly int WeatherId = Shader.PropertyToID("_FN_Weather");

        public Light Sun;
        public Material Water; // kept for scene compatibility (water reads global parameters now)

        [Header("Solar model")]
        [Range(0, 70)] public float Latitude = 40f;
        [Range(-23.5f, 23.5f)] public float Declination = 10f;
        [Tooltip("Direct sun intensity at zenith in a clear sky (URP linear units).")]
        public float SunIntensity = 3.2f;
        public float MoonIntensity = 0.7f;

        [Header("Sky (linear, clear noon)")]
        public Color ZenithDay = new Color(0.16f, 0.36f, 0.85f);
        public Color HorizonDay = new Color(0.68f, 0.82f, 1.0f);
        public Color HorizonSunset = new Color(1.05f, 0.55f, 0.28f);
        public Color ZenithNight = new Color(0.018f, 0.028f, 0.065f);
        public Color HorizonNight = new Color(0.040f, 0.055f, 0.095f);
        public Color OvercastSky = new Color(0.52f, 0.56f, 0.6f);

        [Header("Ambient (trilight) scale relative to sky")]
        public float AmbientSkyScale = 1.6f;
        [Tooltip("Night ambient fill added on top of the very dark night sky colour. NOTE: RenderSettings ambient colours are\n" +
                 "gamma-space (converted to linear by Unity), so 0.15 here is ~0.02 linear.")]
        public Color NightAmbient = new Color(0.2f, 0.235f, 0.32f);
        [Tooltip("Eye adaptation at night: post exposure (EV) added at full night, scaled by the Night visibility setting. 0 by day.")]
        public float NightExposure = 1.0f;
        private Volume _nightVolume;
        private ColorAdjustments _nightGrade;
        public float GroundBounce = 0.16f;

        [Header("Aerial perspective")]
        [Tooltip("Distance haze density (1/m). 1/3000 keeps ~87 % visibility at 1 km and layers distant ridges.")]
        public float HazeDensity = 1f / 3000f;
        public float SeaLevel = 0f;

        [Header("Wind")]
        public Vector2 WindDirection = new Vector2(0.8f, 0.6f);
        [Range(0, 2)] public float WindStrength = 1f;

        /// <summary>Development / benchmark override of the weather (null = deterministic weather).</summary>
        public static WeatherState? WeatherOverride;
        /// <summary>Development / benchmark override of the time of day 0..1 (null = world clock).</summary>
        public static float? TimeOfDayOverride;

        public WeatherState CurrentWeather { get; private set; }
        public float SunElevation { get; private set; }

        private ReflectionProbe _probe;
        private float _probeTimer;
        private Vector3 _probeSunDir;
        private ParticleSystem _rain;
        private Material _rainMat;
        private bool _qualityApplied;

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!_qualityApplied) { _qualityApplied = true; GraphicsQuality.ApplyFromSettings(); }
            GraphicsQuality.ApplyCamera(Camera.main);
            var ctx = GameContext.Current;
            float tod = TimeOfDayOverride ?? (ctx != null && ctx.WorldReady ? ctx.TimeOfDay : 0.42f);
            WeatherState w;
            if (WeatherOverride.HasValue) w = WeatherOverride.Value;
            else if (ctx != null && ctx.WorldReady) w = WeatherModel.Evaluate(ctx.WorldTime, ctx.Generator.Settings.Seed);
            else w = new WeatherState { CloudCover = 0.3f };
            CurrentWeather = w;
            float wind = ctx != null && ctx.WorldReady ? Mathf.Lerp(0.5f, 1.6f, Mathf.Max(ctx.WindStrength, w.Rain * 0.8f)) : WindStrength;
            Evaluate(tod, w, wind, true);
            UpdateReflections();
            UpdateRain(w.Rain);
        }

        /// <summary>Editor / menu preview: fair-weather mid-morning.</summary>
        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (Sun != null) RenderSettings.sun = Sun;
            Evaluate(0.40f, new WeatherState { CloudCover = 0.3f }, WindStrength, Application.isPlaying);
        }

        // ------------------------------------------------------------------ core model

        /// <summary>Direction toward the sun for a time of day (0.5 = solar noon) using a latitude/declination model.</summary>
        public Vector3 SunDirection(float tod)
        {
            float H = (tod - 0.5f) * Mathf.PI * 2f;
            float phi = Latitude * Mathf.Deg2Rad, d = Declination * Mathf.Deg2Rad;
            float east = -Mathf.Cos(d) * Mathf.Sin(H);
            float north = Mathf.Sin(d) * Mathf.Cos(phi) - Mathf.Cos(d) * Mathf.Cos(H) * Mathf.Sin(phi);
            float up = Mathf.Sin(d) * Mathf.Sin(phi) + Mathf.Cos(d) * Mathf.Cos(H) * Mathf.Cos(phi);
            return new Vector3(east, up, north).normalized;
        }

        /// <summary>
        /// Night eye adaptation through a dedicated high-priority global volume that only overrides post exposure (the
        /// production grade sets 0 EV), so the whole night scene — moonlit ground, shadowed forest and fires alike — is
        /// lifted proportionally instead of flattening it with ambient light. 0 EV by day.
        /// </summary>
        private void ApplyNightExposure(float ev)
        {
            if (_nightVolume == null)
            {
                var go = new GameObject("NightAdaptationVolume");
                go.transform.SetParent(transform, false);
                _nightVolume = go.AddComponent<Volume>();
                _nightVolume.isGlobal = true;
                _nightVolume.priority = 50f;
                _nightVolume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _nightGrade = _nightVolume.sharedProfile.Add<ColorAdjustments>(true);
                foreach (var p in _nightGrade.parameters) p.overrideState = false;
                _nightGrade.postExposure.overrideState = true;
            }
            _nightGrade.postExposure.value = ev;
            _nightVolume.weight = ev > 0.001f ? 1f : 0f;
        }

        /// <summary>Diagnostics: night factor of the last evaluation (0 day .. 1 night).</summary>
        public float LastNight { get; private set; }
        /// <summary>Diagnostics / tests: evaluate lighting for a time of day with clear weather.</summary>
        public void EvaluateAt(float tod) => Evaluate(tod, new WeatherState { CloudCover = 0.3f }, WindStrength, true);

        private void Evaluate(float tod, WeatherState w, float wind, bool driveLight)
        {
            Vector3 sunDir = SunDirection(tod);
            // Moon roughly opposite the sun, on a slightly different declination so it is not exactly antipodal.
            Vector3 moonDir = (Quaternion.AngleAxis(18f, Vector3.right) * -sunDir).normalized;
            float se = sunDir.y;
            SunElevation = Mathf.Asin(Mathf.Clamp(se, -1f, 1f)) * Mathf.Rad2Deg;

            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, 0.10f, se));       // 0 night .. 1 day (civil twilight)
            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.16f, -0.02f, se));
            LastNight = night;
            float golden = Mathf.Clamp01(1f - Mathf.Abs(se - 0.04f) / 0.28f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.08f, 0.02f, se));
            float overcast = w.Overcast;

            // --- direct light: atmospheric extinction reddens and dims the low sun (airmass ~ 1/sin(elev)).
            float airmass = 1f / Mathf.Max(0.035f, se + 0.025f);
            Vector3 tau = new Vector3(0.035f, 0.072f, 0.16f);                                     // per-airmass optical depth R,G,B
            Color sunTint = new Color(Mathf.Exp(-tau.x * airmass), Mathf.Exp(-tau.y * airmass), Mathf.Exp(-tau.z * airmass));
            float sunLum = Mathf.Max(sunTint.r * 0.3f + sunTint.g * 0.59f + sunTint.b * 0.11f, 1e-4f);
            Color sunColor = new Color(sunTint.r / sunLum, sunTint.g / sunLum, sunTint.b / sunLum);
            float horizonFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.10f, se));
            float sunI = SunIntensity * sunLum * horizonFade * (1f - overcast * 0.82f) * (1f - w.Rain * 0.1f);

            bool useMoon = se < -0.035f;
            float nightVis = Mathf.Clamp(GameSettings.Current != null ? GameSettings.Current.NightBrightness : 1f, 0.5f, 2f);
            // Night readability: the moonlight never fully disappears while the moon is low (dusk / dawn, when the old
            // curve left a black gap), and it comes from at least ~17 deg so terrain and trunks are lit, not grazed.
            float moonUp = Mathf.Max(0.45f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, moonDir.y)));
            // "dark" = not day: covers civil twilight too (the old night curve left 19:00 / 05:00 with neither sun nor moon)
            float dark = 1f - day;
            float moonI = MoonIntensity * Mathf.Max(night, dark * 0.8f) * moonUp * (1f - overcast * 0.85f) * nightVis;
            Vector3 moonLightDir = moonDir.y < 0.3f ? new Vector3(moonDir.x, 0.3f, moonDir.z).normalized : moonDir;

            if (Sun != null && driveLight)
            {
                Vector3 lightDir = useMoon ? moonLightDir : sunDir;
                Sun.transform.rotation = Quaternion.LookRotation(-lightDir, Vector3.up);
                Sun.useColorTemperature = false;
                Sun.color = useMoon ? new Color(0.62f, 0.72f, 1f) : Color.Lerp(sunColor, new Color(0.92f, 0.95f, 1f), overcast * 0.7f);
                Sun.intensity = useMoon ? moonI : sunI;
                Sun.shadowStrength = Mathf.Lerp(1f, 0.35f, overcast);
                Sun.shadows = (useMoon ? moonI : sunI) > 0.01f ? LightShadows.Soft : LightShadows.None;
                RenderSettings.sun = Sun;
            }

            // --- sky colours (linear). Brightness follows the sun; dusk keeps a deep blue zenith.
            float skyLum = Mathf.Lerp(0f, 1f, day) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(se * 3f));
            Color zenith = Color.Lerp(ZenithNight, ZenithDay * skyLum, day);
            Color horizon = Color.Lerp(HorizonNight, Color.Lerp(HorizonDay * skyLum, HorizonSunset * Mathf.Max(0.35f, skyLum), golden * 0.85f), day);
            // Moonlight brightens the night sky a little.
            zenith += new Color(0.004f, 0.008f, 0.02f) * moonUp * night;
            horizon += new Color(0.008f, 0.012f, 0.025f) * moonUp * night;
            // Overcast: flat grey deck, brightness still follows the day.
            Color grey = OvercastSky * Mathf.Lerp(0.02f, 1f, day) * (1f - w.Rain * 0.35f);
            zenith = Color.Lerp(zenith, grey * 0.9f, overcast);
            horizon = Color.Lerp(horizon, grey, overcast);
            Color ground = horizon * 0.45f;

            // Haze colour: horizon colour away from the sun; Mie: sun colour toward it.
            Color haze = Color.Lerp(horizon, horizon * 0.85f + zenith * 0.15f, 0.5f);
            Color mie = (useMoon ? new Color(0.1f, 0.12f, 0.18f) * moonUp * night : sunColor * (SunIntensity * sunLum * horizonFade * 0.55f)) * (1f - overcast * 0.85f);
            float mieStrength = Mathf.Lerp(0.6f, 1.6f, golden);

            // Height fog: morning valley mist, rain/overcast fog, otherwise a faint low layer.
            float morning = Mathf.Exp(-Mathf.Pow((tod - 0.27f) / 0.035f, 2f));
            float fogDensity = 0.0006f + morning * 0.008f + w.Fog * 0.006f + w.Rain * 0.004f;
            float fogFalloff = Mathf.Lerp(0.09f, 0.03f, Mathf.Max(w.Fog, w.Rain));
            float fogMax = Mathf.Lerp(0.55f, 0.92f, Mathf.Max(morning, w.Fog));
            float hazeDensity = HazeDensity * (1f + overcast * 0.8f + w.Rain * 2.2f);

            Shader.SetGlobalVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, se));
            Shader.SetGlobalVector(MoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, night));
            Color sunRad = sunColor * (SunIntensity * sunLum * horizonFade);
            Shader.SetGlobalVector(SunRadId, new Vector4(sunRad.r, sunRad.g, sunRad.b, 0));
            Shader.SetGlobalVector(ZenithId, (Vector4)zenith);
            Shader.SetGlobalVector(HorizonId, (Vector4)horizon);
            Shader.SetGlobalVector(GroundId, (Vector4)ground);
            Shader.SetGlobalVector(HazeId, new Vector4(haze.r, haze.g, haze.b, hazeDensity));
            Shader.SetGlobalVector(MieId, new Vector4(mie.r, mie.g, mie.b, mieStrength));
            Shader.SetGlobalVector(HeightFogId, new Vector4(fogDensity, SeaLevel + 2f, fogFalloff, fogMax));
            Shader.SetGlobalVector(WeatherId, new Vector4(w.CloudCover, overcast, w.Rain, w.Wetness));
            Shader.SetGlobalVector(GlobalWindId, new Vector4(WindDirection.x, 0f, WindDirection.y, wind));

            // --- ambient: sky dome (upper), horizon (equator), ground bounce from the lit ground.
            float bounce = GroundBounce * (sunI * Mathf.Max(se, 0f) + moonI * Mathf.Max(moonDir.y, 0f) * 0.5f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Cool night fill (airglow + starlight + moonlit sky): keeps silhouettes readable without lifting daytime.
            Color nightFill = NightAmbient * dark * nightVis * (1f - overcast * 0.4f);
            RenderSettings.ambientSkyColor = zenith * AmbientSkyScale + horizon * 0.15f + nightFill;
            RenderSettings.ambientEquatorColor = horizon * AmbientSkyScale * 0.85f + nightFill * 0.8f;
            CanopyField.TimeScale = Mathf.Lerp(1f, 0.35f, dark);
            if (Application.isPlaying) ApplyNightExposure(NightExposure * dark * Mathf.Lerp(0.5f, 1.25f, (nightVis - 0.5f) / 1.5f));
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.38f, 0.28f) * bounce + horizon * 0.08f;
            // Built-in fog only affects URP/Lit materials; match it to the haze so they blend with our shaders.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = haze;
            RenderSettings.fogDensity = hazeDensity * 1.1f;
        }

        // ------------------------------------------------------------------ reflections & rain

        /// <summary>Sky-only realtime reflection probe covering the world, re-rendered when the sky changes noticeably.</summary>
        private void UpdateReflections()
        {
            if (_probe == null)
            {
                var go = new GameObject("SkyReflectionProbe");
                go.transform.SetParent(transform, false);
                _probe = go.AddComponent<ReflectionProbe>();
                _probe.mode = ReflectionProbeMode.Realtime;
                _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                _probe.cullingMask = 0;           // sky only: cheap, valid for any procedural world
                _probe.resolution = 64;
                _probe.hdr = true;
                _probe.size = new Vector3(20000f, 4000f, 20000f);
                _probe.importance = 0;
                _probe.clearFlags = ReflectionProbeClearFlags.Skybox;
                _probeTimer = 999f;
            }
            if (Camera.main != null) _probe.transform.position = Camera.main.transform.position;
            _probeTimer += Time.deltaTime;
            var sd = Shader.GetGlobalVector(SunDirId);
            Vector3 sunNow = new Vector3(sd.x, sd.y, sd.z);
            if (_probeTimer > 6f || Vector3.Angle(sunNow, _probeSunDir) > 3f)
            {
                _probeTimer = 0f;
                _probeSunDir = sunNow;
                _probe.RenderProbe();
            }
        }

        private void UpdateRain(float rain)
        {
            var cam = Camera.main;
            if (rain <= 0.01f && _rain == null) return;
            if (_rain == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) return;
                _rainMat = new Material(shader) { name = "M_RainRuntime" };
                _rainMat.SetColor("_BaseColor", new Color(0.75f, 0.8f, 0.88f, 0.35f));
                _rainMat.SetFloat("_Surface", 1f);
                _rainMat.SetFloat("_Blend", 0f);
                _rainMat.SetOverrideTag("RenderType", "Transparent");
                _rainMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _rainMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _rainMat.SetInt("_ZWrite", 0);
                _rainMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _rainMat.renderQueue = 3100;
                var go = new GameObject("Rain");
                go.transform.SetParent(transform, false);
                _rain = go.AddComponent<ParticleSystem>();
                var main = _rain.main;
                main.loop = true; main.startLifetime = 1.1f; main.startSpeed = 0f; main.maxParticles = 6000;
                main.startSize3D = true; main.startSizeX = 0.012f; main.startSizeY = 0.5f; main.startSizeZ = 0.012f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = 0f;
                var vel = _rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.8f); vel.y = new ParticleSystem.MinMaxCurve(-15f, -13f); vel.z = new ParticleSystem.MinMaxCurve(-0.9f, -0.5f);
                var shape = _rain.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(36f, 1f, 36f);
                go.transform.localRotation = Quaternion.identity;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f;
                r.sharedMaterial = _rainMat;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            if (cam != null) _rain.transform.position = cam.transform.position + Vector3.up * 9f + cam.transform.forward * 6f;
            var em = _rain.emission;
            em.rateOverTime = rain * 4500f;
            if (rain > 0.01f && !_rain.isPlaying) _rain.Play();
            else if (rain <= 0.01f && _rain.isPlaying) _rain.Stop();
        }

        private void OnDestroy()
        {
            if (_rainMat != null) Destroy(_rainMat);
        }
    }
}
