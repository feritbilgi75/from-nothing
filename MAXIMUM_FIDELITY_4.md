# Maximum Fidelity 4.0 — status (2026-12-14, branch `feature/max-fidelity-4`)

Verified starting point: commit `f2b5bcd6` (EF3.0), EditMode 62/62. Baseline images: `Docs/Benchmarks/fid_after`.
After: `Docs/Benchmarks/mf4_after` (editor, 3 seeds), `Docs/Benchmarks/mf4_standalone` (standalone 1080p/1440p),
motion frames in `Docs/Benchmarks/mf4_v1`. Side-by-side sheet: `Docs/Benchmarks/mf4_after/compare_fid_after_vs_mf4_after.jpg`.

## Implemented and verified

| Area | What | Evidence |
|---|---|---|
| Grass 4.0 | Narrow (4–10 mm) curved, twisted, tapered blades with irregular width, 3 segments + pointed tip; species-like classes; mid LOD with fewer, wider single-segment blades; full detail within 14 m (High) | mf4_after meadow / spawn / grass_close vs fid_after |
| Grass shading | Rounded cross-section normal, midrib/margin/vein structure, palette dark green → muted → yellow-green → straw → dead brown driven by tile moisture (biome-weighted) + world patches, root occlusion, transmission, low sheen | same |
| Motion vectors | `MotionVectors` passes for Grass and Foliage with previous-frame wind (`_LastTimeParameters`), instanced grass drawn with object motion vectors | MOTION_VECTOR_REPORT.md |
| TAA | Selectable; history reset on teleport; frame-sequence test → SMAA kept as default (TAA blurs thin blades) | TEMPORAL_RENDERING_REPORT.md |
| Tree wind | Hierarchical: trunk sway, branch motion by distance from trunk axis, leaf flutter | visual only (motion frames) |
| Terrain close range | 18 m detail normal (rotated, 4× finer) + AO-map micro-shadowing of direct light | captures |
| Berries | Real-scale 9 cm procedural sprig (11 glossy berries, pedicels, 3 leaves) replaces the oversized low-poly cherries | held_food capture |
| Grass suppression under real buildings | 13 host-placed entities (foundations, wall, campfire, workbench, windmill): 0 grass instances inside footprints; after removing the workbench grass returns | mf4_after_s12345.md, standalone and multiplayer reports |
| Graphics settings | Ultra+ preset; AA (Off/FXAA/SMAA/TAA), render scale, grass distance, tree detail distance (LOD bias) — all functional, persisted | code; GRAPHICS_SETTINGS.md |
| Standalone performance | macOS development build, 1080p and 1440p, median/p95/p99/1 % low/CPU | PERFORMANCE_REPORT.md |
| Multiplayer | Two standalone instances, host + client on 127.0.0.1: identical seed, terrain hash, 959 feature ids, 5 structures, weather; world time within 1.1 s; client grass suppression 0 | TEST_REPORT.md |
| Old saves | Two pre-existing v2 saves (10 and 48 structures) load with all structures; save folder restored byte-identical after the test | TEST_REPORT.md |
| Regression | EditMode 62/62 | TEST_REPORT.md |

## Not done / rejected / blocked (see EXPERIMENTAL_RENDERING_REPORT.md, KNOWN_ISSUES.md)

Deferred: SSGI, SSR, volumetric lighting, volumetric clouds, GTAO/contact shadows, impostor trees, POM, tree
botanical rework beyond wind, photogrammetry props, weather-responsive materials beyond terrain, animal replacement
(still blocked), player character. HDRP experiment not performed (HDRP_FEASIBILITY_REPORT.md).

Known regressions/limits: mid-distance grass coverage is thinner than the EF3 "ribbon" grass (more soil visible);
SetPass calls roughly doubled (per-tile property blocks) with no measured frame-time cost in standalone; one 458 ms
hitch in one editor capture (meadow, seed 12345) not reproduced in the standalone run.
