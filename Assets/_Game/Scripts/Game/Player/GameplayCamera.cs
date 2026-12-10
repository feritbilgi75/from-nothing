using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Camera trauma shake scaled by the accessibility setting (0 disables).</summary>
    public static class GameplayCamera
    {
        public static float Trauma { get; private set; }
        public static void Shake(float amount) => Trauma = Mathf.Clamp01(Trauma + amount * GameSettings.Current.CameraShake);

        public static Vector3 Sample(float dt)
        {
            if (Trauma <= 0f) return Vector3.zero;
            float t = Time.time * 30f;
            float s = Trauma * Trauma;
            Trauma = Mathf.Max(0f, Trauma - dt * 1.8f);
            return new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, t) - 0.5f, 0f) * (s * 3f);
        }
    }
}
