using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Pleasant-daylight environment: sun, ambient gradient, distance fog and global foliage wind.
    /// Time of day is fixed for the Phase 1 slice (day/night cycle is tracked in IMPLEMENTATION_TRACKER.md).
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
        public float FogStart = 110f;
        public float FogEnd = 420f;
        [Header("Wind")]
        public Vector2 WindDirection = new Vector2(0.8f, 0.6f);
        [Range(0, 2)] public float WindStrength = 1f;

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SkyColor;
            RenderSettings.ambientEquatorColor = EquatorColor;
            RenderSettings.ambientGroundColor = GroundColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            if (Sun != null) RenderSettings.sun = Sun;
            Shader.SetGlobalVector(GlobalWindId, new Vector4(WindDirection.x, 0f, WindDirection.y, WindStrength));
        }
    }
}
