using UnityEngine;

namespace FromNothing.Realism
{
    /// <summary>Pipeline-specific lighting/weather driver for the reference capture. Presets: morning, midday, golden,
    /// overcast, rain, night (same sun directions in every pipeline: RefWorld.SunDirection).</summary>
    public abstract class RefLighting : MonoBehaviour
    {
        public static readonly string[] Presets = { "midday", "morning", "golden", "overcast", "rain", "night" };

        public static float TimeOfDay(string preset) => preset switch
        {
            "morning" => 0.315f, "golden" => 0.705f, "night" => 0.98f, "overcast" => 0.46f, "rain" => 0.46f, _ => 0.5f,
        };

        public abstract void Apply(string preset);
        public virtual string Describe() => GetType().Name;
    }

    public static class RefSun
    {
        /// <summary>Same latitude/declination model as the game's EnvironmentController (lat 40, decl 10, 0.5 = noon).</summary>
        public static Vector3 Direction(float tod, float latitude = 40f, float declination = 10f)
        {
            float H = (tod - 0.5f) * Mathf.PI * 2f;
            float phi = latitude * Mathf.Deg2Rad, d = declination * Mathf.Deg2Rad;
            float east = -Mathf.Cos(d) * Mathf.Sin(H);
            float north = Mathf.Sin(d) * Mathf.Cos(phi) - Mathf.Cos(d) * Mathf.Cos(H) * Mathf.Sin(phi);
            float up = Mathf.Sin(d) * Mathf.Sin(phi) + Mathf.Cos(d) * Mathf.Cos(H) * Mathf.Cos(phi);
            return new Vector3(east, up, north).normalized;
        }
    }
}
