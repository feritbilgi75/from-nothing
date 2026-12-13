# Lighting architecture

URP 17.4 (Forward+), linear colour space, HDR. No baked lighting: worlds are procedural and the player builds anywhere,
so all lighting is dynamic and the same for every seed.

## Ownership

| Concern | Owner | Notes |
|---|---|---|
| Time of day | `GameContext.WorldTime` (host-authoritative, replicated by `WorldSync`) | `TimeOfDay` 0.25 sunrise, 0.5 noon, 0.75 sunset. No second clock. |
| Weather | `WeatherModel.Evaluate(worldTime, seed)` | Pure function of replicated time + world seed, so every client computes the same weather with no extra network state. 840 s periods: fair 46 %, partly cloudy 26 %, overcast 16 %, rain 12 %; 30 % cross-fade; the first period of every world is fair. Wetness lags rain (6 min dry-out). Cosmetic only. |
| Lighting, sky, fog, reflections, rain | `EnvironmentController` (one per scene) | Evaluated every frame (a few dozen float ops + ~12 `Shader.SetGlobal*`); the reflection probe re-renders only when the sun moved > 3° or every 6 s, time-sliced over faces. |
| Quality | `GraphicsQuality` (from `GameSettings`) | See GRAPHICS_SETTINGS.md. |

## Sun and moon

* **Solar path**: hour angle from `TimeOfDay`, latitude 40°, declination 10° (late spring). Noon elevation 60°; the sun
  rises north of east and sets north of west, so shadows sweep naturally. The same direction feeds the light and
  the sky shader (`_FN_SunDir`), so the disc always matches the shadows.
* **Colour**: per-channel atmospheric extinction `exp(-τ·airmass)`, τ = (0.035, 0.072, 0.16), airmass ≈ 1/sin(elevation).
  Midday is near-neutral; low sun is warm orange without hand-picked gradients. Intensity is normalised luminance ×
  `SunIntensity` (3.2 at zenith) and fades to 0 just below the horizon.
* **Overcast**: direct light × (1 − 0.82·overcast), colour cools to (0.92, 0.95, 1), shadow strength down to 0.35.
* **Moon**: one directional light only. Below −2° solar elevation the same light becomes the moon (0.5, cool blue),
  roughly opposite the sun; it fades in with moon height so there is no shadow flip at full brightness.

## Ambient (indirect) light

Trilight ambient derived from the live sky colours, not constants:

* sky = zenith × `AmbientSkyScale` + horizon × 0.15
* equator = horizon × `AmbientSkyScale` × 0.85
* ground = bounce from the lit ground (0.42, 0.38, 0.28) × `GroundBounce` × direct irradiance + a little horizon.

SSAO (URP renderer feature, depth-normals, 0.9 intensity, 0.45 m radius, 0.3 direct-light strength) adds contact
occlusion. This is an approximation of global illumination, **not** GI: there is no multi-bounce, no colour bleeding
between objects and no occlusion of the ambient term by large structures beyond SSAO's screen-space radius.

## Reflections

A sky-only realtime `ReflectionProbe` (64 px, HDR, culling mask none, 20 km box) follows the camera and re-renders when
the sky changes. Valid for any seed and any player-built layout because it contains only the sky. Water does not use
it: water computes the analytic sky reflection per pixel (same function as the skybox).

## Atmosphere (`FN_Atmosphere.hlsl`)

* **Sky**: Rayleigh-like zenith→horizon gradient (colours set per frame by the controller), Henyey-Greenstein Mie
  aureole (g = 0.78) and a broad sun-side horizon glow that strengthens at sunrise/sunset.
* **Aerial perspective** on terrain, foliage, rocks, stylised props and water: distance haze
  `1 − exp(−(ρd)²/2 − ρd/4)` (ρ = 1/3000 m clear, ×1.8 overcast, ×3.2 heavy rain) plus analytic exponential
  height fog (Quilez integral) for morning valley mist (peaks ~0.27 time of day) and weather fog. The in-scattered colour
  is the horizon colour warmed toward the sun by a Mie lobe, so the haze matches the sky at the horizon.
* URP/Lit materials (28 PBR library materials) still use Unity's built-in exp² fog; the controller sets its colour and
  density to match the haze so both families blend at distance.

## Rain

A world-space particle system (≤ 6 000 stretched billboards) follows the camera, emission ∝ rain. Surfaces respond
through `_FN_Weather.w` (wetness): terrain albedo darkens up to 38 % and roughness drops by 55 % (rock less). Rain also
raises haze and height fog, flattens direct light and greys the sky.

## Local lights

Not changed in this pass. Existing campfire / furnace / lamp lights use URP Forward+ additional lights (per-pixel, no
shadows). See KNOWN_ISSUES.md for the follow-up (light prioritisation and machine-state-driven emission).
