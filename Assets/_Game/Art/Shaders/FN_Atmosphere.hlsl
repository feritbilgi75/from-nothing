// From Nothing - shared analytic atmosphere: sky radiance, aerial perspective (distance haze + height fog with
// sun-side forward scattering) and weather globals. Driven by EnvironmentController (C#) so the sky, the water's
// reflections and the fog on terrain/foliage/rocks all agree with the real directional light.
//
// Not a physical atmosphere simulation: a cheap single-scattering approximation (Rayleigh-like zenith/horizon
// gradient + Henyey-Greenstein Mie lobe + analytic exponential height fog, Quilez 2010).
#ifndef FN_ATMOSPHERE_INCLUDED
#define FN_ATMOSPHERE_INCLUDED

float4 _FN_SunDir;        // xyz: direction TO the sun (world), w: sun elevation sin
float4 _FN_MoonDir;       // xyz: direction TO the moon, w: night factor 0..1
float4 _FN_SunRadiance;   // rgb: sun colour * intensity seen in sky (linear), a: unused
float4 _FN_SkyZenith;     // rgb: zenith colour (linear)
float4 _FN_SkyHorizon;    // rgb: horizon colour (linear)
float4 _FN_SkyGround;     // rgb: below-horizon colour (linear)
float4 _FN_HazeColor;     // rgb: in-scattered haze colour away from the sun (linear), a: haze density (1/m)
float4 _FN_MieColor;      // rgb: forward-scatter tint toward the sun (linear), a: Mie strength
float4 _FN_HeightFog;     // x: density at base, y: base height (m), z: falloff (1/m), w: max opacity
float4 _FN_Weather;       // x: cloud cover, y: overcast, z: rain, w: wetness (surfaces)

// Henyey-Greenstein phase, normalised so the peak stays bounded.
float FN_HG(float cosTheta, float g)
{
    float g2 = g * g;
    return (1.0 - g2) / (4.0 * 3.14159265 * pow(max(1e-4, 1.0 + g2 - 2.0 * g * cosTheta), 1.5));
}

// Sky radiance for a view direction (no clouds, no sun disc). Used by the skybox and by water reflections.
float3 FN_SkyColor(float3 dir)
{
    float h = dir.y;
    float up = saturate(h);
    // Rayleigh-like: horizon brightens and whitens, zenith deepens. exp falloff keeps a thick bright band.
    float t = 1.0 - exp(-up * 5.5);
    float3 sky = lerp(_FN_SkyHorizon.rgb, _FN_SkyZenith.rgb, t);
    float cosT = dot(dir, _FN_SunDir.xyz);
    // Mie aureole around the sun + broad warm horizon glow on the sun side (strong at sunrise/sunset).
    float mie = FN_HG(cosT, 0.78) * _FN_MieColor.a;
    float sideGlow = pow(saturate(cosT * 0.5 + 0.5), 3.0) * (1.0 - t) * _FN_MieColor.a * 0.35;
    sky += _FN_MieColor.rgb * (mie * 0.12 + sideGlow);
    // Below the horizon blend toward the ground/haze colour.
    if (h < 0.0) sky = lerp(sky, _FN_SkyGround.rgb, saturate(-h * 6.0));
    return max(sky, 0.0);
}

// In-scattered colour for a view direction (what haze/fog adds): horizon colour, warmed toward the sun.
float3 FN_InscatterColor(float3 viewDir)
{
    float cosT = dot(viewDir, _FN_SunDir.xyz);
    float mie = FN_HG(cosT, 0.65) * _FN_MieColor.a;
    return _FN_HazeColor.rgb + _FN_MieColor.rgb * mie * 0.35;
}

// Aerial perspective for a world position seen from the camera. Returns colour with haze applied.
float3 FN_ApplyAtmosphere(float3 color, float3 positionWS)
{
    float3 cam = _WorldSpaceCameraPos.xyz;
    float3 ray = positionWS - cam;
    float dist = length(ray);
    if (dist < 1e-3) return color;
    float3 dir = ray / dist;

    // Distance haze (exp²-like toe keeps the foreground crisp).
    float hz = _FN_HazeColor.a * dist;
    float haze = 1.0 - exp(-hz * hz * 0.5 - hz * 0.25);

    // Exponential height fog (valley mist, rain): analytic integral along the ray.
    float b = max(_FN_HeightFog.z, 1e-4);
    float camRel = cam.y - _FN_HeightFog.y;
    float dy = ray.y;
    float k = abs(dy * b) > 1e-3 ? (1.0 - exp(-dy * b)) / (dy * b) : 1.0;
    float optical = _FN_HeightFog.x * exp(-camRel * b) * dist * k;
    float fog = min(1.0 - exp(-max(optical, 0.0)), _FN_HeightFog.w);

    float amount = saturate(1.0 - (1.0 - haze) * (1.0 - fog));
    return lerp(color, FN_InscatterColor(dir), amount);
}

#endif
