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

## MF5 gap closure (2026-12-14, fresh MF5 build with corrected SSR shader, seed 12345, standalone, M2 Pro)
Window size = render size (render scale 1, SMAA High). Avg / p95 ms per view (coast, forest, meadow, elevated, animal, spawn):

### 1920×1080 High
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 5.14 | 5.40 | 0 | 66 | 0 | 5.13 | 5.60 | 178 | 1.96 | 9.00 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 9.03 | 9.75 | 0 | 104 | 0 | 8.91 | 10.22 | 97 | 4.15 | 16.10 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 7.21 | 8.12 | 0 | 101 | 0 | 6.96 | 8.31 | 118 | 3.13 | 12.59 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 9.08 | 9.74 | 0 | 94 | 0 | 9.14 | 10.89 | 89 | 4.38 | 16.33 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 9.96 | 10.73 | 0 | 108 | 0 | 9.89 | 11.22 | 89 | 4.46 | 17.60 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 9.91 | 10.58 | 0 | 109 | 0 | 9.87 | 10.92 | 91 | 4.13 | 17.61 |

### 1920×1080 Ultra+
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 6.41 | 6.74 | 0 | 68 | 0 | 6.39 | 6.85 | 145 | 2.66 | 10.43 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 12.14 | 14.28 | 0 | 111 | 0 | 11.39 | 14.71 | 68 | 5.07 | 18.84 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 14.13 | 16.17 | 0 | 119 | 0 | 13.83 | 17.05 | 57 | 5.15 | 21.69 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 11.72 | 13.61 | 0 | 126 | 0 | 10.99 | 14.16 | 70 | 5.17 | 19.83 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 15.50 | 18.11 | 0 | 124 | 0 | 15.41 | 18.91 | 52 | 6.30 | 24.31 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 13.09 | 14.97 | 0 | 127 | 0 | 12.44 | 15.23 | 65 | 5.34 | 21.84 |

### 2560×1440 High
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 8.48 | 8.95 | 0 | 65 | 0 | 8.40 | 9.13 | 109 | 2.43 | 13.95 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 12.97 | 13.73 | 0 | 105 | 0 | 13.04 | 13.94 | 72 | 4.36 | 24.03 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 11.70 | 12.61 | 0 | 102 | 0 | 11.62 | 12.78 | 78 | 3.83 | 21.68 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 13.55 | 14.25 | 0 | 95 | 0 | 13.46 | 14.43 | 69 | 4.23 | 25.44 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 14.72 | 15.53 | 0 | 108 | 0 | 14.74 | 16.07 | 62 | 4.83 | 27.03 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 14.22 | 15.07 | 0 | 109 | 0 | 14.13 | 15.30 | 64 | 4.56 | 26.29 |

### 2560×1440 Ultra+
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 10.77 | 11.33 | 0 | 69 | 0 | 10.81 | 11.48 | 87 | 3.03 | 18.01 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 17.24 | 19.52 | 0 | 112 | 0 | 16.57 | 19.86 | 50 | 5.63 | 28.92 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 18.84 | 21.39 | 0 | 120 | 0 | 18.26 | 21.66 | 46 | 5.48 | 31.18 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 17.33 | 18.99 | 0 | 125 | 0 | 16.97 | 19.28 | 51 | 5.70 | 30.88 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 20.24 | 23.11 | 0 | 124 | 0 | 19.44 | 23.53 | 42 | 6.46 | 34.35 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 18.81 | 20.69 | 0 | 127 | 0 | 18.52 | 21.05 | 47 | 5.89 | 33.19 |

Ultra+ at 1440p (42–87 FPS 1 % low) misses 60 FPS in five of six views; High at 1080p and 1440p meets it.

## Asset Fidelity 6.0 standalone (AF6 build, M2 Pro)
### 1920×1080 High, seed 12345 (17 views incl. understory, tree variants, scan, held items, rain, night, machinery)
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 5.03 | 5.31 | 0 | 65 | 0 | 4.98 | 5.35 | 186 | 2.08 | 8.73 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 8.51 | 9.05 | 0 | 125 | 0 | 8.43 | 9.15 | 109 | 4.97 | 15.00 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 6.89 | 7.81 | 0 | 113 | 0 | 6.65 | 7.90 | 126 | 3.11 | 12.00 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 9.00 | 9.57 | 0 | 106 | 0 | 8.93 | 9.82 | 101 | 3.71 | 16.23 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 10.10 | 10.60 | 0 | 133 | 0 | 9.80 | 10.71 | 31 | 5.49 | 17.51 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 9.90 | 10.61 | 0 | 130 | 0 | 9.83 | 10.79 | 92 | 4.77 | 17.48 |
| forest_floor | 2985,8.7,2870 | 276/16 | 0.500 | 8.99 | 9.95 | 0 | 138 | 0 | 8.92 | 10.12 | 98 | 5.67 | 15.23 |
| scan_near | 2985,8.7,2870 | 0/8 | 0.500 | 11.29 | 12.05 | 0 | 139 | 0 | 10.98 | 12.18 | 34 | 6.20 | 19.01 |
| scan_far | 2985,8.7,2870 | 0/4 | 0.500 | 11.44 | 12.17 | 0 | 144 | 0 | 11.02 | 12.37 | 24 | 5.97 | 19.25 |
| grass_close | 2409,20.4,3110 | 310/32 | 0.500 | 6.76 | 7.11 | 0 | 88 | 0 | 6.73 | 7.15 | 140 | 2.68 | 15.99 |
| held_tool | 2409,20.4,3110 | 270/12 | 0.500 | 7.05 | 7.96 | 0 | 113 | 0 | 6.83 | 8.01 | 124 | 3.11 | 12.23 |
| held_food | 2409,20.4,3110 | 270/12 | 0.500 | 7.08 | 7.97 | 0 | 117 | 0 | 6.85 | 8.05 | 124 | 3.12 | 12.29 |
| held_fibre | 2409,20.4,3110 | 270/12 | 0.500 | 7.05 | 7.96 | 0 | 116 | 0 | 6.85 | 8.02 | 124 | 3.12 | 12.25 |
| meadow_rain | 2409,20.4,3110 | 270/1 | 0.500 | 6.80 | 7.72 | 0 | 113 | 0 | 6.57 | 7.80 | 128 | 3.12 | 11.83 |
| settlement | 2409,19.4,3116 | -110/10 | 0.500 | 7.44 | 8.39 | 0 | 121 | 0 | 7.12 | 8.48 | 117 | 3.41 | 12.71 |
| settlement_night | 2409,19.4,3116 | -110/10 | 0.020 | 7.32 | 8.31 | 0 | 122 | 0 | 7.04 | 8.41 | 119 | 3.36 | 12.55 |
| machinery | 2396,21.2,3107 | -40/-12 | 0.500 | 5.81 | 6.24 | 0 | 70 | 0 | 5.75 | 6.28 | 158 | 2.54 | 9.44 |

### 1920×1080 High, seed 777
| coast | 2835,2.1,2786 | 143/3 | 0.500 | 5.12 | 5.28 | 0 | 61 | 0 | 5.11 | 5.40 | 185 | 1.94 | 9.02 |
| forest | 2675,10.0,2758 | 336/2 | 0.500 | 10.42 | 11.55 | 0 | 144 | 0 | 10.12 | 11.81 | 84 | 6.26 | 17.67 |
| meadow | 2687,3.7,3298 | 135/1 | 0.500 | 7.64 | 8.83 | 0 | 138 | 0 | 7.20 | 9.70 | 71 | 4.50 | 12.54 |
| elevated | 2515,38.1,2790 | 88/9 | 0.500 | 12.59 | 13.84 | 0 | 159 | 0 | 12.45 | 14.25 | 69 | 6.08 | 21.58 |
| animal | 2765,7.9,2785 | -130/6 | 0.500 | 19.42 | 36.27 | 0 | 137 | 0 | 12.49 | 161.58 | 4 | 14.12 | 15.05 |
| spawn | 2787,6.9,2798 | 23/4 | 0.500 | 8.72 | 9.29 | 0 | 130 | 0 | 8.48 | 13.04 | 37 | 5.62 | 15.26 |
| forest_floor | 2675,10.0,2758 | 426/16 | 0.500 | 9.45 | 10.36 | 0 | 126 | 0 | 9.36 | 10.72 | 93 | 5.18 | 16.73 |
| scan_near | 2675,10.0,2758 | 0/8 | 0.500 | 9.59 | 10.42 | 0 | 132 | 0 | 9.51 | 10.97 | 91 | 5.64 | 16.95 |
| scan_far | 2675,10.0,2758 | 0/4 | 0.500 | 9.78 | 10.33 | 0 | 132 | 0 | 9.74 | 10.96 | 90 | 5.45 | 17.20 |
| grass_close | 2687,3.7,3298 | 175/32 | 0.500 | 8.82 | 10.44 | 0 | 135 | 0 | 8.25 | 10.62 | 91 | 5.25 | 14.02 |
| held_tool | 2687,3.7,3298 | 135/12 | 0.500 | 7.78 | 8.97 | 0 | 139 | 0 | 7.45 | 9.19 | 105 | 4.29 | 12.83 |
| held_food | 2687,3.7,3298 | 135/12 | 0.500 | 7.65 | 8.88 | 0 | 140 | 0 | 7.32 | 10.39 | 64 | 4.43 | 12.66 |
| held_fibre | 2687,3.7,3298 | 135/12 | 0.500 | 7.66 | 8.86 | 0 | 140 | 0 | 7.34 | 8.99 | 110 | 4.28 | 12.70 |
| meadow_rain | 2687,3.7,3298 | 135/1 | 0.500 | 7.52 | 8.72 | 0 | 137 | 0 | 7.06 | 9.56 | 99 | 4.44 | 12.38 |
| settlement | 2687,3.7,3297 | 115/10 | 0.500 | 6.65 | 7.59 | 0 | 123 | 0 | 6.42 | 7.68 | 130 | 3.45 | 11.35 |
| settlement_night | 2687,3.7,3297 | 115/10 | 0.020 | 6.85 | 7.55 | 0 | 125 | 0 | 6.31 | 8.32 | 37 | 3.53 | 11.43 |
| machinery | 2696,4.5,3287 | -40/-12 | 0.500 | 5.59 | 5.94 | 0 | 106 | 0 | 5.57 | 6.23 | 160 | 2.63 | 8.50 |
(seed 777 animal view had a 161 ms p99 hitch, not investigated.)

### 1920×1080 Ultra+ (with far impostors), seed 12345
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 6.28 | 6.43 | 0 | 69 | 0 | 6.29 | 6.48 | 153 | 2.85 | 10.22 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 14.65 | 15.21 | 0 | 141 | 0 | 14.61 | 16.31 | 61 | 14.64 | 14.12 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 13.81 | 15.81 | 0 | 136 | 0 | 13.28 | 15.94 | 62 | 7.63 | 21.17 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 11.75 | 13.66 | 0 | 137 | 0 | 11.02 | 13.88 | 72 | 8.43 | 19.66 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 15.84 | 16.63 | 0 | 151 | 0 | 15.71 | 19.07 | 45 | 15.85 | 18.55 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 13.45 | 14.57 | 0 | 152 | 0 | 13.24 | 14.93 | 65 | 13.00 | 22.35 |

Far impostor cost (Ultra+ sweep, avg ms base → fartrees_off): coast 5.33 → 5.32, forest 14.51 → 12.51, meadow 12.64 → 12.80,
elevated 10.76 → 10.65.

### 2560×1440 High, seed 12345
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 8.38 | 8.46 | 0 | 66 | 0 | 8.38 | 8.64 | 115 | 2.43 | 13.80 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 12.55 | 13.09 | 0 | 124 | 0 | 12.46 | 13.69 | 72 | 5.10 | 23.33 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 11.47 | 12.15 | 0 | 101 | 0 | 11.38 | 12.35 | 81 | 3.51 | 21.16 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 14.00 | 14.39 | 0 | 96 | 0 | 13.62 | 31.56 | 20 | 4.34 | 25.81 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 14.74 | 15.31 | 0 | 127 | 0 | 14.60 | 16.53 | 38 | 5.83 | 26.96 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 14.11 | 14.94 | 0 | 124 | 0 | 14.04 | 15.58 | 64 | 4.96 | 26.19 |

## Not yet measured
Frame rate in a standalone release build at 1080p, GPU cost, GC allocations per frame, network bandwidth with many
clients (state batches currently go to every client for every entity — see KNOWN_ISSUES #13).
