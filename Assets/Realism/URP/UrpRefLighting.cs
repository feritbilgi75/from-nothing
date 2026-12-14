using FromNothing.Game;
using UnityEngine;

namespace FromNothing.Realism
{
    /// <summary>URP configurations: drives the game's own EnvironmentController (sky, sun, fog, wetness, rain) through
    /// its time/weather overrides, exactly as gameplay does.</summary>
    public sealed class UrpRefLighting : RefLighting
    {
        public override void Apply(string preset)
        {
            EnvironmentController.TimeOfDayOverride = TimeOfDay(preset);
            EnvironmentController.WeatherOverride = preset switch
            {
                "overcast" => new WeatherState { CloudCover = 0.95f, Overcast = 0.9f, Fog = 0.25f },
                "rain" => new WeatherState { CloudCover = 1f, Overcast = 1f, Rain = 0.85f, Fog = 0.5f, Wetness = 1f },
                _ => new WeatherState { CloudCover = 0.3f },
            };
        }

        private void OnDestroy() { EnvironmentController.TimeOfDayOverride = null; EnvironmentController.WeatherOverride = null; }
    }
}
