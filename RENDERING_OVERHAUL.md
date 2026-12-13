# Rendering and lighting overhaul (2026-12-13/14)

Pipeline unchanged: Unity 6000.4.9f1, URP 17.4 Forward+, linear, HDR, Render Graph. No new packages, no paid or
downloaded assets (all new work is code and shaders). Details: LIGHTING_ARCHITECTURE.md, SHADER_CATALOG.md,
GRAPHICS_SETTINGS.md, VISUAL_BENCHMARK_REPORT.md, PERFORMANCE_REPORT.md.

## Phase A — audit: actual causes of the observed problems

| Observation | Cause found in the project |
|---|---|
| Washed-out, flat image, weak shade | Trilight ambient (sky 0.62/0.80/0.93, equator 0.86/0.90/0.88 at intensity 1) was almost as strong as the sun (1.35): sun:ambient ≈ 1.6:1. Neutral tonemapping with +0.15 EV. |
| Weak contact shadows | 2048 shadow map over 160 m; SSAO intensity 0.4, radius 0.3 m. |
| Huge overexposed sun | Sky shader sun disc `1 - _SunSize` with 0.035 → ≈ 15° angular radius, plus a wide glow. |
| Repetitive parallel water stripes | Water was 2 sine waves (two directions, one wavelength each) with flat lighting; foam was a hard step. |
| Sky not matching the scene | Sky gradient colours were fixed and only lerped by a day factor; the disc used the light, the colours did not. |
| Yellow, flat meadows | Terrain grass tint + dry tint (1.08, 1.0, 0.78) + 1.05 saturation; macro variation was brightness only. |
| Dark grass blotches | Grass cards used crown-shaped normals, so from above they shaded unlike the ground they stand on; sparse 2.6 m feature spacing. |

## What changed

* **Lighting (Phase B)**: new `EnvironmentController` — latitude/declination solar path, extinction-based sun colour,
  physically ordered intensities (sun 3.2, ambient derived from the live sky), moon as the single night light, sky-only
  realtime reflection probe, deterministic weather (`WeatherModel`), rain particles and wetness. ACES tonemapping,
  −0.1 EV, contrast 10, saturation 6, bloom 0.12 (threshold 1.2), vignette 0.12, white balance +2, slight
  shadows/highlights split. URP: 4096 shadow map, 180 m, 4 cascades (6.7/20/47 %), depth/normal bias 0.6.
* **AO (Phase C)**: SSAO intensity 0.9, radius 0.45 m, direct-light strength 0.3, falloff 80 m; off on Low.
* **Terrain and vegetation (Phase D)**: terrain anti-tiling (rotated 2.7× grass layer), macro hue variation, greener
  grass tint, wetness response. Foliage: `_NormalUp` for ground cover, forward-scattering transmission. New dense
  near-field ground cover (GPU instanced, 32 m tiles, distance shrink-out, skips water/steep ground and building
  footprints, rebuilt when buildings are placed or removed).
* **Water (Phase E)**: rewritten (5 Gerstner waves, detail normals, refraction + absorption, Fresnel sky reflection,
  GGX glint, broken foam). Swimming/fishing logic untouched (generator water level).
* **Sky and atmosphere (Phase F)**: new procedural sky (0.75° sun, Mie aureole, layered self-shadowed clouds, cirrus,
  stars, moon) sharing one atmosphere model with fog/haze and water reflections; height fog for morning mist / rain.
* **Advanced (Phase G)**: optional screen-space sun shafts renderer feature (quarter res, depth-tested, Render Graph),
  High/Ultra only.
* **Scalability (Phase H)**: Low/Medium/High/Ultra presets + AO toggle + grass density slider in the pause menu.
* **Benchmark tooling**: `VisualBenchmark` (dev builds/editor) — deterministic viewpoints per seed, fixed camera,
  resolution, time and weather; writes images + timing tables to `Docs/Benchmarks/`.

## Regression (Phase I)

* EditMode tests: 62/62 pass after the change (world generation v2 + v3, factory, crafting, inventory, persistence,
  progression, house building).
* World generation, save format, IDs and networking code were not modified. Weather is derived from the already
  replicated world clock, so it needs no new network state.
* Not re-verified in this pass: a two-client multiplayer session, building/gathering by hand in the new lighting, and
  a standalone build (only editor measurements exist).
