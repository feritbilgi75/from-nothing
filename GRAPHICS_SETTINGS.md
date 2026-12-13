# Graphics settings

Pause menu → **Graphics quality** (Low / Medium / High / Ultra), **Ambient occlusion** (on/off) and **Grass density**
(0–1.5×). Saved in PlayerPrefs (`GameSettings`). Applied by `GraphicsQuality.ApplyFromSettings()` at the first frame
and on every change. Purely visual: gameplay, networking and saves never read these values.

| Setting | Low | Medium | High (default) | Ultra |
|---|---|---|---|---|
| Main shadow map | 1024 | 2048 | 4096 | 4096 |
| Shadow distance | 70 m | 120 m | 180 m | 230 m |
| Cascades (splits) | 2 (25 %) | 3 (12 / 38 %) | 4 (6.7 / 20 / 47 %) | 4 (5 / 16 / 42 %) |
| Soft shadow quality | Low | Medium | High | High |
| SSAO | off | on | on | on |
| Near ground-cover spacing / distance | off | 1.7 m / 42 m | 1.15 m / 60 m | 0.85 m / 80 m |
| Generated grass & flowers (features) draw distance | 70 m | 95 m | 110 m | 140 m |
| Water | simple (no refraction) | full | full | full |

The grass density slider divides the spacing by √density (1.5× → ~18 % closer spacing); 0 disables the dense layer.
Turning AO off overrides the preset.

## How it is applied

* URP asset values (shadow resolution, distance, cascades) and the SSAO renderer feature are changed **in memory** on
  the active pipeline asset. The original values are captured first and restored on `Application.quitting`, so an
  editor play session never leaves the project asset modified.
* Soft-shadow quality is set per light (`UniversalAdditionalLightData.softShadowQuality`) on the sun.
* The water keyword is global (`Shader.EnableKeyword("FN_WATER_SIMPLE")`).
* Ground cover rebuilds incrementally (nearest chunk first, one chunk per frame) when settings change.

## Not implemented (honest list)

* Volumetric light / sun shafts: not implemented. No Ultra-only volumetric effect exists yet.
* Planar or screen-space reflections: not implemented; water reflects the analytic sky only (no terrain or buildings
  in reflections).
* Render scale / dynamic resolution: unchanged (1.0).
