# Shader catalog

All custom shaders are hand-written URP HLSL (no Shader Graph dependency) in `Assets/_Game/Art/Shaders/`, SRP-Batcher
compatible (per-material data in `UnityPerMaterial`), with ShadowCaster / DepthOnly / DepthNormals passes where they
are opaque so SSAO and shadows see them.

| Shader | Used by | Key features |
|---|---|---|
| `FN_Atmosphere.hlsl` (include) | sky, water, terrain, foliage, rock, stylised lit | Globals set by EnvironmentController: `_FN_SunDir`, `_FN_MoonDir`, `_FN_SunRadiance`, `_FN_SkyZenith/Horizon/Ground`, `_FN_HazeColor`, `_FN_MieColor`, `_FN_HeightFog`, `_FN_Weather`. `FN_SkyColor(dir)`, `FN_ApplyAtmosphere(color, posWS)` (distance haze + analytic height fog + Mie-tinted in-scatter). |
| `FromNothing/StylizedSky` | `M_Sky` (skybox) | Analytic sky from the shared include; limb-darkened sun disc 0.75° radius (HDR, blooms slightly) + Mie aureole; domain-warped cumulus with large-scale clustering and self-shadowing toward the real sun (2 extra density taps), silver lining (HG g=0.6); thin stretched cirrus; overcast deck; hashed twinkling stars and a moon disc at night. Cloud cover from weather. |
| `FromNothing/StylizedWater` | `M_Water` (ocean ring + inland rivers/lakes) | 5 Gerstner waves (directions spread ±70° around the wind, wavelengths 1, 0.618, 0.413, 0.271, 0.157 × 22 m: no common period), displacement fades beyond 180–440 m; 3 scrolling analytic-derivative noise normal layers (distance-faded); refraction of `_CameraOpaqueTexture` with depth rejection; Beer-Lambert absorption (0.42, 0.11, 0.075 /m) + scatter colour; Schlick Fresnel reflecting the analytic sky; GGX sun glint (shadowed, off under overcast); broken shoreline foam bands + crest foam; aerial perspective; `FN_WATER_SIMPLE` keyword (Low preset) skips refraction. Visual only — swimming, fishing and drinking use the generator's water level. |
| `FromNothing/TerrainPBR` | `M_Terrain` (chunks + far terrain) | 8 Poly Haven PBR layers blended by per-vertex weights, height-aware blending, triplanar rock on slopes, world-space macro brightness + hue variation, rotated 2.7× grass copy mixed by noise and distance (anti-tiling), weather wetness (darker, glossier), far-terrain clip radius. |
| `FromNothing/Foliage` | tree leaves, needles, palm fronds, grass, ferns, flowers, bushes | Alpha-clipped cards (AlphaToMask), crown-shaped normals from TreeGenerator, `_NormalUp` (ground cover shades like the ground), trunk-relative wind sway + flutter, simplified transmission (forward-scattering lobe + diffuse transmission, albedo-filtered, shadowed, scaled by occlusion), `_CoverFade` distance shrink for near-field ground cover (set per draw through a MaterialPropertyBlock), all passes share the wind so shadows match; MF4: hierarchical wind (trunk/branch/leaf) and a MotionVectors pass. |
| `FromNothing/Grass` | instanced blade grass | Opaque narrow curved blades; rounded cross-section normal, vein/margin detail, moisture-driven palette, root occlusion, transmission, sheen; Forward, DepthOnly, DepthNormals, MotionVectors (wind at current/previous time). |
| `FromNothing/Rock` | procedural rocks and ore deposits | PBR with triplanar texture, moss on upward faces. |
| `FromNothing/StylizedLit` | Kenney / palette props, machines, building pieces | Wrap lighting, shadow tint, additional lights (Forward+), wind for small plants, highlight for interaction. |
| `FromNothing/Ghost` | build preview | Unlit transparent. |

## Shader variants

The overhaul added one global keyword (`FN_WATER_SIMPLE`, water only). Everything else is uniform-driven (weather,
time of day), so no variant explosion.

## Maximum Fidelity 5.0
| Shader / keyword | Purpose |
|---|---|
| `Hidden/FromNothing/VolumetricLight` | shadow-aware ray-marched sun scattering (half res) |
| `Hidden/FromNothing/SSGI` | screen-space one-bounce diffuse POC (half res) |
| `FN_WATER_SSR` (water) | screen-space reflections inside the transparent water shader |
| `FN_VOLUMETRIC_CLOUDS` (sky) | 3D-noise ray-marched cloud slab |
| `FN_TERRAIN_POM` (terrain) | parallax occlusion mapping on the forest-floor layer < 12 m |
| Terrain | puddles from weather wetness; `_ForestDisp` height map |
| Grass | moisture from `_FN_MoistureMap`; two-sided sky ambient |
| Foliage / Rock / StylizedLit | skylight transmission; weather wetness response |

