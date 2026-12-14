# HDRP comparison report (Maximum Fidelity 5.0)

**Status: practical experiment performed in an isolated project — partial port. Production project untouched.**

## Setup

* Separate project `~/FromNothing_HDRP_Experiment` (outside the repository), created with the same Unity 6000.4.9f1,
  package `com.unity.render-pipelines.high-definition` 17.4.0 (the version matching URP 17.4.0). Run in batch mode by a
  separate Unity process (`HdrpExperiment.Run`), never on the production project directory.
* Exported from the URP project: 3×3 terrain chunks (seed 12345, 384 m) as vertex data, 994 generated trees with their
  procedural meshes (the same `.asset` meshes), bark/leaf/grass/wood textures, the benchmark "spawn" camera
  (position, yaw 266°, FOV 75) and the noon sun direction.
* HDRP scene: HDRP/Lit terrain (single grass layer, 3.5 m world UVs), bark, alpha-clipped double-sided leaves, a wooden
  platform/wall, a metallic machine cylinder, an ocean plane; Physically Based Sky, 100 000 lux sun, fixed exposure
  EV 13.5, ACES, HDRP SSAO; variants toggling volumetric fog, volumetric clouds, SSGI, SSR, and all together.
* First attempt rendered black: the template project was in Gamma colour space, unsupported by HDRP; switched to Linear.

## Platform capability (measured)

Metal on Apple M2 Pro: compute shaders yes, **ray tracing no** (`SystemInfo.supportsRayTracing = false`), so HDRP
ray-traced effects are unavailable; screen-space SSGI/SSR, volumetric fog and clouds ran.

## Results (`Docs/Benchmarks/hdrp_experiment/`)

| Variant | ms per `Camera.Render` (batch mode, 1600×900, CPU submit + one GPU sync) |
|---|---|
| base | 17.1 |
| volumetric fog | 15.4 |
| volumetric clouds | 15.2 |
| SSGI | 29.7 |
| SSR | 14.0 |
| all | 36.2 |

These batch-mode timings are noisy and not comparable to the URP standalone numbers (no presentation, no streaming,
no gameplay); they indicate relative cost only (SSGI ≈ +12 ms).

Visual (`compare_urp_vs_hdrp.jpg`, URP reference = same view in the game):
* HDRP volumetric clouds look clearly more convincing than our layered and our experimental volumetric clouds.
* The HDRP scene lacks everything implemented in custom URP shaders: blade grass, terrain layer blending, soil/rock
  variation, water shading, atmosphere, foliage transmission, wind, scan props. As a result it looks *worse* than the
  URP game in this view (flat single-texture ground, darker foliage without translucency profiles).
* SSGI/SSR changes are small at this outdoor noon view.

## Migration scope (from this experiment)

Rewrite or port: TerrainPBR, Grass, Foliage, Rock, StylizedLit, StylizedWater, StylizedSky, Ghost; renderer features
(SSAO config, sun shafts, volumetric light, SSGI); `GraphicsQuality` (URP asset/camera/light APIs);
`EnvironmentController` (would map onto HDRP sky/fog volumes); post-processing profile; benchmark tooling. HDRP has no
Low-end mobile/WebGL targets.

## Recommendation

Stay on URP. The only HDRP feature that clearly beat our URP result in this test is volumetric clouds; it does not
justify rewriting every custom shader. No migration without explicit approval.
