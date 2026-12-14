# Graphics settings

Pause menu → **Graphics quality** (Low / Medium / High / Ultra / Ultra+ experimental), **Ambient occlusion**,
**Grass density** (0–1.5×), **Anti-aliasing** (Off/FXAA/SMAA/TAA, default SMAA), **Grass distance** (0.5–1.5×),
**Tree detail distance** (0.5–2×, scales `QualitySettings.lodBias`) and **Render scale** (0.5–1). Saved in PlayerPrefs (`GameSettings`). Applied by `GraphicsQuality.ApplyFromSettings()` at the first frame
and on every change. Purely visual: gameplay, networking and saves never read these values.

| Setting | Low | Medium | High (default) | Ultra |
|---|---|---|---|---|
| Main shadow map | 1024 | 2048 | 4096 | 4096 |
| Shadow distance | 70 m | 120 m | 180 m | 230 m |
| Cascades (splits) | 2 (25 %) | 3 (12 / 38 %) | 4 (6.7 / 20 / 47 %) | 4 (5 / 16 / 42 %) |
| Soft shadow quality | Low | Medium | High | High |
| SSAO | off | on | on | on |
| Blade ground-cover spacing / distance | off (card tufts) | 1.3 m / 42 m | 0.9 m / 60 m | 0.72 m / 80 m |
| Generated grass & flowers (features) draw distance | 70 m | 95 m | 110 m | 140 m |
| Water | simple (no refraction) | full | full | full |
| Full-detail grass blades within | — | 8 m | 14 m | 22 m |
| LOD bias (tree detail distance) | 0.6 | 0.9 | 1.2 | 1.6 |

Ultra+ (experimental): shadows 300 m, grass spacing 0.6 m to 100 m, full-detail blades to 32 m, LOD bias 2.2. Not
benchmarked yet.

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

* Sun shafts are screen-space only (High/Ultra); no volumetric fog.
* Planar or screen-space reflections: not implemented; water reflects the analytic sky only (no terrain or buildings
  in reflections).
* Dynamic resolution: not implemented (render scale is a fixed setting).

## Maximum Fidelity 5.0 additions

Menu (each: Preset / Off / On, saved in `GameSettings`): **Volumetric light**, **Water reflections (SSR)**, **Volumetric
clouds (experimental)**, **Screen-space GI (experimental)**, **Ground parallax (experimental)**. Ultra+ turns on
volumetric light, water SSR and parallax by default; nothing new is on in Low–Ultra. Photogrammetry props are on from
Medium upward. Costs: PERFORMANCE_REPORT.md (MF5 sweep).

## Asset Fidelity 6.0 additions
* **Distant tree impostors**: Ultra+ only (6 chunks ≈ 770 m), off in Low–Ultra (IMPOSTOR_EXPERIMENT_REPORT.md).
* **Show Next Discovery panel** (pause menu toggle; the handbook keeps the information).
* Forest understory is part of the blade ground-cover layer (Medium and above).
* Command line (development builds): `-fnPreset <0..4>` selects the preset for automated runs without saving it.
