// FROM NOTHING - Fundamental Realism (HDRP configuration C): lighting/weather presets with the same sun directions as
// the URP game (RefSun), physical light units, physically based sky, volumetric clouds and fog.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FromNothing.Realism
{
    public sealed class HdrpRefLighting : RefLighting
    {
        public Light Sun, Moon;
        public Volume Volume;
        public WaterSurface Ocean, River;

        public override void Apply(string preset)
        {
            var p = Volume.sharedProfile;
            Vector3 dir = RefSun.Direction(TimeOfDay(preset));
            bool night = dir.y < -0.03f;
            Sun.transform.rotation = Quaternion.LookRotation(-dir);
            Sun.enabled = !night && preset != "rain";
            bool overcastSky = preset == "overcast" || preset == "rain";
            // lux at zenith (the physically based sky attenuates it toward the horizon); a closed cloud deck blocks the
            // direct beam, leaving diffuse sky light (approximation: volumetric cloud shadows alone are not enough here)
            Sun.intensity = preset == "rain" ? 0f : overcastSky ? 2500f : 100000f;
            // Fixed exposure per preset (EV100): automatic exposure renormalised rain and night to daylight brightness.
            if (p.TryGet<Exposure>(out var ex))
            {
                ex.mode.Override(ExposureMode.Fixed);
                ex.fixedExposure.Override(preset switch { "morning" => 13.2f, "golden" => 12.6f, "overcast" => 11.8f, "rain" => 11.0f, "night" => 1.5f, _ => 14.6f });
            }
            Moon.enabled = night;
            Moon.transform.rotation = Quaternion.LookRotation(-(Quaternion.AngleAxis(18f, Vector3.right) * -dir).normalized);
            Moon.intensity = 0.6f;

            bool overcast = preset == "overcast" || preset == "rain";
            if (p.TryGet<VolumetricClouds>(out var clouds))
            {
                clouds.enable.Override(true);
                clouds.cloudPreset = preset == "rain" ? VolumetricClouds.CloudPresets.Stormy : overcast ? VolumetricClouds.CloudPresets.Overcast : VolumetricClouds.CloudPresets.Sparse;
            }
            if (p.TryGet<Fog>(out var fog))
            {
                fog.meanFreePath.Override(preset == "rain" ? 350f : overcast ? 900f : preset == "morning" ? 700f : 2500f);
                fog.enableVolumetricFog.Override(true);
            }
            float wind = preset == "rain" ? 1.6f : overcast ? 1.2f : 0.7f;
            if (Ocean) { Ocean.largeWindSpeed = 18f * wind; Ocean.largeChaos = overcast ? 0.9f : 0.7f; }
        }

        public override string Describe() => "HDRP physically based sky, volumetric clouds, volumetric fog, physical light units";
    }
}
