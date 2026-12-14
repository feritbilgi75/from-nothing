# Performance report

Reference machine: Apple M2 Pro, 16 GB RAM, macOS, Unity 6000.4.9f1 editor (EditMode, Mono, non-optimised editor code).

## Industrial simulation (FactoryStressTests, real game definitions)
Each production cell = windmill → mechanical sawmill → conveyor → crate (4 entities). 100 ticks measured after network build.

| Cells | Entities | Host cost per tick | Share of 10 Hz budget | Planks produced in 10 s |
|---|---|---|---|---|
| 100 | 400 | 0.24 ms | 0.24 % | 1 200 |
| 500 | 2 000 | 1.06 ms | 1.1 % | 6 000 |
| 1 000 | 4 000 | 2.06 ms | 2.1 % | 12 000 |

Scaling is linear; every machine kept full throughput under load. The test fails if a tick exceeds 25 ms.
Network rebuilds (topology changes) are O(n²) only for electrical pole range checks — profile before very large grids.

## World streaming (observed)
Radius 3 (49 chunks, 8 192 terrain triangles each) + feature radius 2 (~1.2–2.8k interactable objects) loads within a few
seconds on the reference machine; chunk generation runs on worker threads.

## Rendering overhaul (2026-12-14, editor Play Mode, 1600×900 render target)
Measured with `VisualBenchmark` on seeds 12345 / 777 / 4242, 40 identical viewpoint/time pairs (VISUAL_BENCHMARK_REPORT.md):
mean frame time 7.26 ms → 8.15 ms (+0.89 ms), SetPass calls 88 → 144, worst view (forest at sunset, seed 777) 12.2 → 18.9 ms avg
in the editor. Costs added: 4096 / 4-cascade shadows to 180 m, SSAO 0.45 m, dense ground cover (High: 1.15 m spacing within 60 m),
water refraction (opaque texture), quarter-res sun shafts, a 64 px sky-only reflection probe re-rendered at most every 6 s.
Per-effect GPU timings were not isolated (no GPU profiler capture in this pass); Low/Medium presets remove SSAO, shafts and
the dense grass and shrink shadows.

## Environmental Fidelity 3.0 (2026-12-14, editor, 1600×900, 24 viewpoint/time pairs on 3 seeds)
Mean 8.28 → 7.85 ms, SetPass 141 → 102 (tree LOD1 + one instanced opaque grass material replacing card tufts). Worst
view after: 14.3 ms avg / 20.4 ms p95 (forest/spawn at sunset). Tree triangles: broadleaf LOD0 3.1k / LOD1 1.3k, birch
2.7k / 0.8k, pine 3.0k / 1.8k. Grass patch LOD0: 110 blades × 5 tris (Short); LOD1 ≈ 18 % of that.

## Standalone development build (Maximum Fidelity 4.0, 2026-12-14)
macOS development build (Mono, `BuildOptions.Development`), Apple M2 Pro 16 GB, windowed, High preset, SMAA High,
seed 12345, noon, clear weather, 300 frames per view. GPU ms comes from `FrameTimingManager` and is **not reliable on
this Metal setup** (it exceeds the frame time in several rows), so frame time is the figure to use.

### 1920×1080
| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 5.14 | 5.66 | 0 | 128 | 0 | 5.16 | 5.83 | 167 | 2.18 | 8.30 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 8.99 | 9.87 | 0 | 268 | 0 | 8.90 | 10.22 | 97 | 4.37 | 16.10 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 6.95 | 7.74 | 0 | 237 | 0 | 6.87 | 8.38 | 118 | 3.49 | 12.28 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 9.35 | 10.43 | 0 | 148 | 0 | 9.26 | 11.00 | 89 | 4.03 | 16.74 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 10.23 | 11.09 | 0 | 231 | 0 | 10.12 | 11.59 | 85 | 4.64 | 18.09 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 10.17 | 11.35 | 0 | 182 | 0 | 10.07 | 12.02 | 82 | 4.47 | 18.12 |
| grass_close | 2409,20.4,3110 | 310/32 | 0.500 | 6.72 | 7.11 | 0 | 186 | 0 | 6.72 | 7.51 | 133 | 3.04 | 15.19 |
| held_tool | 2409,20.4,3110 | 270/12 | 0.500 | 7.10 | 7.85 | 0 | 237 | 0 | 7.11 | 8.34 | 118 | 3.59 | 12.55 |
| held_food | 2409,20.4,3110 | 270/12 | 0.500 | 7.06 | 7.87 | 0 | 239 | 0 | 7.00 | 8.22 | 119 | 3.65 | 12.60 |
| settlement | 2409,19.4,3116 | -110/10 | 0.500 | 7.62 | 8.67 | 0 | 245 | 0 | 7.57 | 9.11 | 109 | 3.75 | 13.24 |

### 2560×1440 (basic views)
| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 8.28 | 8.70 | 0 | 128 | 0 | 8.20 | 8.81 | 112 | 2.40 | 13.67 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 12.71 | 13.47 | 0 | 268 | 0 | 12.73 | 14.00 | 51 | 4.44 | 23.69 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 11.33 | 12.03 | 0 | 230 | 0 | 11.33 | 12.19 | 81 | 3.86 | 21.30 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 13.24 | 13.83 | 0 | 142 | 0 | 13.20 | 14.73 | 67 | 4.14 | 25.03 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 14.40 | 15.22 | 0 | 227 | 0 | 14.34 | 15.72 | 63 | 4.82 | 26.67 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 14.03 | 14.79 | 0 | 180 | 0 | 14.04 | 15.02 | 64 | 4.55 | 26.19 |

1080p: every view averages 5.1–10.2 ms (≈ 98–195 FPS), worst p99 12.0 ms, worst 1 % low 82 FPS → the 60 FPS High
target is met on this machine. 1440p: 8.3–14.4 ms average, worst 1 % low 51 FPS (forest). Not measured: VRAM,
draw calls (counter reads 0), Low/Medium/Ultra/Ultra+ presets, an industrial stress scene, Windows/other GPUs.

## Maximum Fidelity 5.0 standalone (2026-12-14, macOS development build, M2 Pro, 1920×1080, High, SMAA)
Includes 473 photogrammetry props and the SetPass fix. Main table then per-feature sweep (each experimental feature
alone over a base with all MF5 experiments off; same frozen camera):

| coast | 2965,2.2,2934 | 19/3 | 0.500 | 5.06 | 5.40 | 0 | 66 | 0 | 5.01 | 5.58 | 179 | 1.96 | 8.14 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 8.69 | 9.25 | 0 | 105 | 0 | 8.65 | 9.57 | 104 | 4.15 | 15.29 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 7.00 | 7.90 | 0 | 108 | 0 | 6.75 | 8.18 | 121 | 3.32 | 12.21 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 9.04 | 9.66 | 0 | 98 | 0 | 9.01 | 9.88 | 101 | 3.96 | 16.25 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 9.83 | 10.61 | 0 | 111 | 0 | 9.76 | 10.90 | 90 | 4.54 | 17.28 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 9.88 | 10.56 | 0 | 113 | 0 | 9.83 | 10.89 | 91 | 4.39 | 17.56 |
| forest_floor | 2985,8.7,2870 | 276/16 | 0.500 | 9.17 | 10.19 | 0 | 116 | 0 | 9.02 | 10.46 | 95 | 4.87 | 15.69 |
| grass_close | 2409,20.4,3110 | 310/32 | 0.500 | 6.70 | 7.21 | 0 | 83 | 0 | 6.66 | 7.40 | 134 | 2.84 | 15.41 |
| held_tool | 2409,20.4,3110 | 270/12 | 0.500 | 7.18 | 8.06 | 0 | 107 | 0 | 6.97 | 8.36 | 119 | 3.44 | 12.48 |
| held_food | 2409,20.4,3110 | 270/12 | 0.500 | 7.19 | 8.06 | 0 | 110 | 0 | 6.96 | 8.36 | 119 | 3.43 | 12.49 |
| settlement | 2409,19.4,3116 | -110/10 | 0.500 | 7.49 | 8.52 | 0 | 108 | 0 | 7.20 | 8.80 | 113 | 3.58 | 12.86 |
| coast | base | 5.02 | 5.00 | 5.30 | 5.49 | 66 |
| coast | vollight | 5.85 | 5.81 | 6.11 | 6.29 | 69 |
| coast | ssgi | 7.08 | 7.06 | 7.39 | 7.58 | 71 |
| coast | ssr | 5.30 | 5.27 | 5.60 | 5.74 | 66 |
| coast | vclouds | 15.19 | 15.17 | 15.55 | 15.80 | 66 |
| coast | pom | 5.16 | 5.13 | 5.47 | 5.60 | 66 |
| coast | ao_off | 4.29 | 4.26 | 4.55 | 4.70 | 56 |
| coast | shafts_off | 5.02 | 4.99 | 5.29 | 5.44 | 66 |
| coast | rain | 4.94 | 4.89 | 5.20 | 5.41 | 65 |
| forest | base | 8.58 | 8.50 | 9.29 | 9.53 | 106 |
| forest | vollight | 9.44 | 9.43 | 10.11 | 10.29 | 109 |
| forest | ssgi | 11.23 | 11.20 | 11.93 | 12.09 | 111 |
| forest | ssr | 8.56 | 8.48 | 9.25 | 9.55 | 106 |
| forest | vclouds | 10.52 | 10.40 | 11.23 | 11.45 | 105 |
| forest | pom | 9.08 | 9.00 | 9.67 | 9.93 | 106 |
| forest | ao_off | 6.77 | 6.71 | 7.59 | 7.89 | 87 |
| forest | shafts_off | 8.61 | 8.51 | 9.26 | 9.48 | 106 |
| forest | rain | 8.51 | 8.48 | 9.09 | 9.41 | 106 |
| meadow | base | 7.06 | 6.79 | 7.94 | 8.18 | 109 |
| meadow | vollight | 7.88 | 7.63 | 8.85 | 9.05 | 112 |
| meadow | ssgi | 9.20 | 8.99 | 10.15 | 10.38 | 118 |
| meadow | ssr | 7.32 | 7.05 | 8.22 | 8.55 | 113 |
| meadow | vclouds | 19.15 | 18.98 | 20.86 | 21.46 | 113 |
| meadow | pom | 7.20 | 6.89 | 8.11 | 8.37 | 113 |
| meadow | ao_off | 6.04 | 5.82 | 7.06 | 7.35 | 85 |
| meadow | shafts_off | 7.10 | 6.83 | 8.01 | 8.28 | 113 |
| meadow | rain | 7.07 | 6.74 | 8.03 | 8.26 | 112 |
| elevated | base | 9.12 | 9.07 | 9.74 | 9.92 | 100 |
| elevated | vollight | 9.80 | 9.72 | 10.38 | 10.63 | 103 |
| elevated | ssgi | 11.34 | 11.28 | 12.05 | 12.40 | 105 |
| elevated | ssr | 9.29 | 9.20 | 9.91 | 10.33 | 100 |
| elevated | vclouds | 14.53 | 14.46 | 15.28 | 15.82 | 100 |
| elevated | pom | 9.37 | 9.34 | 9.97 | 10.39 | 100 |
| elevated | ao_off | 7.25 | 6.93 | 8.43 | 8.70 | 78 |
| elevated | shafts_off | 9.04 | 8.99 | 9.69 | 10.08 | 100 |
| elevated | rain | 9.06 | 8.99 | 9.68 | 9.85 | 100 |

Per-feature cost (sweep, avg ms vs base): volumetric light +0.7–0.9, SSGI +2.1–2.7, water SSR +0.0–0.3, POM +0.1–0.5,
volumetric clouds +1.9–12.1 (proportional to visible sky), SSAO 0.7–2.1, sun shafts ≈ 0, rain ≈ 0. GPU timing column is
FrameTimingManager on Metal and remains unreliable. 1440p, Ultra+ as a whole, and a factory stress scene were not
measured in this pass.

## Not yet measured
Frame rate in a standalone release build at 1080p, GPU cost, GC allocations per frame, network bandwidth with many
clients (state batches currently go to every client for every entity — see KNOWN_ISSUES #13).
