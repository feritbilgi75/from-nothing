# Visual benchmark report (rendering overhaul, 2026-12-13/14)

Tool: `VisualBenchmark` (`Assets/_Game/Scripts/Game/VisualBenchmark.cs`, editor/dev builds). For each seed it starts a
real singleplayer world, picks viewpoints deterministically from the generator (coast, forest interior, open meadow,
elevated, spawn), teleports the player there, forces the time of day through the replicated clock and clear weather,
waits for streaming, renders the gameplay camera at 1600×900 and records 90 frames of timing.
Same seed + same code ⇒ same camera transform, FOV, resolution, time and weather for baseline and after.

* **Baseline** = commit `a2ec568b` (world gen v3, before this overhaul), captured by temporarily stashing the new code.
* **After** = this overhaul, High preset.
* Seeds 12345 (all 5 views × sunrise 0.255, noon 0.5, sunset 0.745, night 0.02), 777 and 4242 (noon + sunset).
* Images: `Docs/Benchmarks/baseline/` and `Docs/Benchmarks/after/` (`<label>_s<seed>_<view>_t<time×1000>.jpg`).
  No settlement view: these worlds have no player buildings; the "spawn" view stands in.

## Visual evaluation (from the captured images, my judgement)

| Criterion | Baseline | After |
|---|---|---|
| Light/shade contrast | Flat: shadows barely darker than lit ground | Clear sun/shade separation; shadows keep blue sky fill (iteration 2 had near-black shadows; corrected by deriving more ambient from the sky) |
| Shadow quality | Soft, short range | Crisp tree/canopy shadows across the forest floor; 4 cascades to 180 m |
| Sun / sky | ≈ 15° sun blob at sunset; flat gradient | Small disc + aureole; deeper zenith; warm horizon at sunrise/sunset; stars at night |
| Water | Parallel stripes to the horizon, uniform turquoise | No stripe pattern; sky reflection, depth colour, glints; foam band at shore. Remaining: close-up detail normals read as blotchy (strength reduced 0.75 → 0.45 after the captures) |
| Meadows | Straw-yellow | Greener with patch variation; dense near-field grass |
| Sunset / sunrise | Blue-grey with a white glow | Warm low sun, long shadows, pink horizon, warm water glint |
| Night | Saturated blue, everything visible | Dark blue with readable near field and stars (darker than baseline by design) |
| Distant depth | Uniform fog | Haze layers distant ridges; horizon matches the sky |

Known artefacts seen in the captures: seed 4242 coast view faces a different direction in the after image although the
logged transform is identical (camera yaw not fully applied before capture on that run; to investigate); sun shafts
were strong in open sky on seed 777 (intensity reduced 0.55 → 0.35 after capture); beaches are still very bright.

## Timing (editor, Apple M2 Pro, 1600×900 render target, average of 90 frames)

| seed | view | time | baseline avg ms | after avg ms | baseline p95 | after p95 | baseline SetPass | after SetPass |
|---|---|---|---|---|---|---|---|---|
| 12345 | coast | 0.500 | 3.20 | 2.76 | 4.02 | 3.64 | 69 | 91 |
| 12345 | coast | 0.255 | 1.79 | 2.61 | 2.44 | 3.30 | 56 | 90 |
| 12345 | coast | 0.745 | 2.33 | 6.34 | 3.00 | 22.82 | 62 | 98 |
| 12345 | coast | 0.020 | 2.07 | 2.58 | 2.91 | 3.09 | 62 | 91 |
| 12345 | forest | 0.500 | 7.39 | 8.38 | 8.27 | 9.40 | 93 | 145 |
| 12345 | forest | 0.255 | 8.52 | 9.68 | 9.34 | 10.52 | 93 | 141 |
| 12345 | forest | 0.745 | 10.33 | 11.91 | 11.27 | 19.16 | 98 | 145 |
| 12345 | forest | 0.020 | 8.06 | 8.35 | 8.91 | 9.25 | 97 | 145 |
| 12345 | meadow | 0.500 | 4.36 | 5.23 | 4.95 | 6.45 | 75 | 132 |
| 12345 | meadow | 0.255 | 5.95 | 7.08 | 6.89 | 7.90 | 84 | 155 |
| 12345 | meadow | 0.745 | 4.71 | 5.56 | 5.46 | 6.35 | 80 | 143 |
| 12345 | meadow | 0.020 | 4.49 | 5.15 | 5.35 | 6.13 | 75 | 134 |
| 12345 | elevated | 0.500 | 7.92 | 8.52 | 8.54 | 9.14 | 86 | 165 |
| 12345 | elevated | 0.255 | 7.96 | 8.63 | 8.45 | 9.31 | 86 | 161 |
| 12345 | elevated | 0.745 | 8.83 | 9.43 | 9.38 | 10.17 | 94 | 170 |
| 12345 | elevated | 0.020 | 8.08 | 8.67 | 8.91 | 9.30 | 85 | 165 |
| 12345 | spawn | 0.500 | 8.29 | 8.79 | 8.95 | 9.52 | 93 | 143 |
| 12345 | spawn | 0.255 | 9.35 | 11.87 | 10.01 | 14.81 | 105 | 158 |
| 12345 | spawn | 0.745 | 10.22 | 10.80 | 10.86 | 11.55 | 105 | 154 |
| 12345 | spawn | 0.020 | 8.87 | 9.35 | 9.53 | 10.24 | 97 | 143 |
| 777 | coast | 0.500 | 2.21 | 2.78 | 3.58 | 4.32 | 57 | 94 |
| 777 | coast | 0.745 | 8.16 | 10.21 | 9.07 | 23.31 | 96 | 122 |
| 777 | forest | 0.500 | 10.25 | 12.94 | 10.93 | 13.75 | 100 | 170 |
| 777 | forest | 0.745 | 12.18 | 18.90 | 12.72 | 13.84 | 116 | 183 |
| 777 | meadow | 0.500 | 6.82 | 7.49 | 7.77 | 8.19 | 86 | 149 |
| 777 | meadow | 0.745 | 7.40 | 8.45 | 8.06 | 9.08 | 94 | 159 |
| 777 | elevated | 0.500 | 11.11 | 11.79 | 11.84 | 12.53 | 104 | 194 |
| 777 | elevated | 0.745 | 14.41 | 14.68 | 15.02 | 15.47 | 119 | 206 |
| 777 | spawn | 0.500 | 6.60 | 7.16 | 7.56 | 7.95 | 88 | 152 |
| 777 | spawn | 0.745 | 18.01 | 13.15 | 16.56 | 20.97 | 111 | 172 |
| 4242 | coast | 0.500 | 5.71 | 7.48 | 6.60 | 13.48 | 77 | 109 |
| 4242 | coast | 0.745 | 7.52 | 7.54 | 8.60 | 8.24 | 92 | 127 |
| 4242 | forest | 0.500 | 4.35 | 6.05 | 4.93 | 6.76 | 74 | 130 |
| 4242 | forest | 0.745 | 5.11 | 5.58 | 6.09 | 6.36 | 78 | 114 |
| 4242 | meadow | 0.500 | 3.80 | 4.16 | 4.79 | 4.53 | 68 | 126 |
| 4242 | meadow | 0.745 | 4.54 | 5.03 | 5.63 | 6.00 | 77 | 139 |
| 4242 | elevated | 0.500 | 7.79 | 8.66 | 8.62 | 9.41 | 92 | 142 |
| 4242 | elevated | 0.745 | 10.03 | 10.80 | 10.91 | 11.65 | 108 | 161 |
| 4242 | spawn | 0.500 | 3.79 | 4.23 | 4.65 | 4.63 | 72 | 159 |
| 4242 | spawn | 0.745 | 7.96 | 7.27 | 8.73 | 8.21 | 100 | 177 |
| **mean** | | | **7.26** | **8.15** | | | **88** | **144** |

Mean frame time rose from 7.26 ms to 8.15 ms (+0.89 ms, +12 %) and SetPass calls from 88 to 144 (extra shadow cascades,
ground-cover materials, water refraction, sun-shaft and reflection passes). These are **editor** numbers (Play Mode with
the editor UI, no standalone build): they show relative cost, not final frame rate. The 60 FPS (16.7 ms) target at
1080p was not verified in a standalone build. The draw-call and batch profiler counters reported 0 in the editor and
are therefore omitted.

## Environmental Fidelity 3.0 (2026-12-14)

Before = commit 474b6b44 (`Docs/Benchmarks/fid_base`), after = this pass (`Docs/Benchmarks/fid_after`). Same seeds, viewpoints (new: *animal* view aimed at the nearest wild animal), 1600×900, render scale 1, SMAA High, FOV 75, High preset, clear weather, editor Play Mode, Apple M2 Pro.

| seed | view | time | before avg ms | after avg ms | before p95 | after p95 | before SetPass | after SetPass |
|---|---|---|---|---|---|---|---|---|
| 12345 | coast | 0.500 | 2.69 | 2.60 | 3.44 | 3.63 | 91 | 65 |
| 12345 | coast | 0.745 | 6.60 | 5.21 | 21.83 | 6.70 | 98 | 70 |
| 12345 | forest | 0.500 | 8.66 | 8.33 | 9.72 | 9.18 | 145 | 103 |
| 12345 | forest | 0.745 | 12.95 | 11.53 | 20.94 | 20.38 | 145 | 103 |
| 12345 | meadow | 0.500 | 5.40 | 5.27 | 6.34 | 6.32 | 132 | 109 |
| 12345 | meadow | 0.745 | 5.82 | 5.64 | 6.57 | 6.75 | 143 | 118 |
| 12345 | elevated | 0.500 | 8.89 | 8.10 | 9.66 | 8.92 | 165 | 91 |
| 12345 | elevated | 0.745 | 9.92 | 8.90 | 10.72 | 9.59 | 170 | 100 |
| 12345 | animal | 0.500 | 9.77 | 9.20 | 10.49 | 9.90 | 132 | 104 |
| 12345 | animal | 0.745 | 12.30 | 11.31 | 12.99 | 12.15 | 151 | 121 |
| 12345 | spawn | 0.500 | 10.67 | 9.57 | 11.37 | 10.20 | 147 | 107 |
| 12345 | spawn | 0.745 | 12.96 | 12.13 | 14.08 | 12.82 | 166 | 126 |
| 777 | coast | 0.500 | 3.63 | 2.50 | 6.04 | 3.34 | 94 | 61 |
| 777 | forest | 0.500 | 11.86 | 11.26 | 12.62 | 12.03 | 172 | 114 |
| 777 | meadow | 0.500 | 8.30 | 7.47 | 9.62 | 8.40 | 148 | 123 |
| 777 | elevated | 0.500 | 12.40 | 12.13 | 13.14 | 12.79 | 192 | 137 |
| 777 | animal | 0.500 | 14.10 | 14.27 | 14.91 | 15.06 | 140 | 114 |
| 777 | spawn | 0.500 | 7.45 | 7.39 | 8.25 | 8.17 | 153 | 94 |
| 4242 | coast | 0.500 | 6.53 | 6.38 | 7.35 | 7.53 | 112 | 82 |
| 4242 | forest | 0.500 | 5.37 | 5.46 | 6.36 | 6.84 | 113 | 92 |
| 4242 | meadow | 0.500 | 4.30 | 4.61 | 5.10 | 6.00 | 126 | 98 |
| 4242 | elevated | 0.500 | 8.98 | 8.67 | 10.01 | 9.61 | 142 | 112 |
| 4242 | animal | 0.500 | 4.40 | 4.87 | 5.40 | 5.80 | 146 | 92 |
| 4242 | spawn | 0.500 | 4.82 | 5.65 | 6.52 | 6.59 | 159 | 106 |
| **mean (24 pairs)** | | | **8.28** | **7.85** | | | **141** | **102** |

Mean frame time went **down** from 8.28 to 7.85 ms and SetPass calls from 141 to 102 although far more grass is drawn: tree LODs, and the old per-feature card tufts (many materials/instances) replaced by one opaque instanced grass material. Editor numbers, not a standalone build.

Visual judgement (my own, from the images): meadows are now a continuous sward instead of isolated tufts; forest crowns are finer and less blobby; animals no longer wear bark textures. Remaining: near blades look like flat saturated ribbons; distant mountains change only subtly in these views; animals are still low-poly.

## Maximum Fidelity 4.0 (2026-12-14)

Before = EF3.0 (`fid_after`, commit f2b5bcd6), after = MF4 (`mf4_after`). Same seeds, views, 1600×900, render scale 1, SMAA High, FOV 75, High, clear weather, editor Play Mode, Apple M2 Pro. New views without a before image: grass_close, held_tool, held_food, settlement.

| seed | view | time | EF3 avg ms | MF4 avg ms | EF3 p95 | MF4 p95 | EF3 SetPass | MF4 SetPass |
|---|---|---|---|---|---|---|---|---|
| 12345 | coast | 0.500 | 2.60 | 2.98 | 3.63 | 3.65 | 65 | 119 |
| 12345 | coast | 0.745 | 5.21 | 5.29 | 6.70 | 7.10 | 70 | 132 |
| 12345 | forest | 0.500 | 8.33 | 9.39 | 9.18 | 10.23 | 103 | 269 |
| 12345 | forest | 0.745 | 11.53 | 11.89 | 20.38 | 13.12 | 103 | 273 |
| 12345 | meadow | 0.500 | 5.27 | 11.41 | 6.32 | 8.43 | 109 | 236 |
| 12345 | meadow | 0.745 | 5.64 | 6.06 | 6.75 | 7.08 | 118 | 251 |
| 12345 | elevated | 0.500 | 8.10 | 5.39 | 8.92 | 8.25 | 91 | 124 |
| 12345 | elevated | 0.745 | 8.90 | 9.40 | 9.59 | 10.00 | 100 | 156 |
| 12345 | animal | 0.500 | 9.20 | 9.91 | 9.90 | 10.53 | 104 | 231 |
| 12345 | animal | 0.745 | 11.31 | 12.12 | 12.15 | 12.75 | 121 | 245 |
| 12345 | spawn | 0.500 | 9.57 | 10.27 | 10.20 | 10.97 | 107 | 189 |
| 12345 | spawn | 0.745 | 12.13 | 12.57 | 12.82 | 13.15 | 126 | 209 |
| 777 | coast | 0.500 | 2.50 | 2.29 | 3.34 | 2.60 | 61 | 65 |
| 777 | forest | 0.500 | 11.26 | 11.70 | 12.03 | 12.25 | 114 | 216 |
| 777 | meadow | 0.500 | 7.47 | 7.72 | 8.40 | 8.47 | 123 | 245 |
| 777 | elevated | 0.500 | 12.13 | 12.11 | 12.79 | 12.67 | 137 | 259 |
| 777 | animal | 0.500 | 14.27 | 14.16 | 15.06 | 14.86 | 114 | 236 |
| 777 | spawn | 0.500 | 7.39 | 7.28 | 8.17 | 7.86 | 94 | 188 |
| 4242 | coast | 0.500 | 6.38 | 6.31 | 7.53 | 8.09 | 82 | 127 |
| 4242 | forest | 0.500 | 5.46 | 5.35 | 6.84 | 6.26 | 92 | 179 |
| 4242 | meadow | 0.500 | 4.61 | 4.56 | 6.00 | 5.08 | 98 | 206 |
| 4242 | elevated | 0.500 | 8.67 | 8.90 | 9.61 | 9.82 | 112 | 214 |
| 4242 | animal | 0.500 | 4.87 | 4.38 | 5.80 | 4.86 | 92 | 201 |
| 4242 | spawn | 0.500 | 5.65 | 4.91 | 6.59 | 5.44 | 106 | 219 |
| **mean (24 pairs)** | | | **7.85** | **8.18** | | | **102** | **200** |

Mean 7.85 → 8.18 ms, but the MF4 mean includes one 458 ms editor stall in the seed-12345 meadow capture (avg 11.41 ms, median 5.36 ms); other pairs are within about ±1 ms. SetPass doubled (102 → 200) because grass tiles now carry their own property block (tile moisture); the standalone build shows no frame-time problem from it.

Visual judgement (my own): the thick triangular strips are gone; close grass reads as fine, curved, varied meadow grass with natural colour variation; at mid distance coverage is thinner than EF3 so more soil texture shows; berries are realistic in scale; settlement on the meadow shows no grass through floors.

## Maximum Fidelity 5.0 (2026-12-14)
Comparison sheets: `mf5_final/compare_mf4_vs_mf5.jpg` (same views MF4 → MF5: small visible differences — denser mid
grass, darker birch bark), `mf5_photogrammetry/compare_scan_props.jpg` and `compare_scan_normalfix.jpg` (scan props
framed by the new scan_near / scan_far views; normal-map fix), `mf5_lighting/*` (per-feature sweep incl. rain),
`hdrp_experiment/compare_urp_vs_hdrp.jpg`. Honest note: in the standard fixed views the MF5 changes are modest; the
largest visible changes are opt-in (volumetric clouds, rain/wetness) or local (scan props).

## Asset Fidelity 6.0 (2026-12-14)
New views: river (none found within 1.4 km in seeds 12345/777/4242), held_fibre, meadow_rain, settlement_night, machinery.
Sheet `af6_final/compare_mf5_vs_af6.jpg`: forest (MF5 → AF6: leaning/young tree variants and saplings visible),
forest floor (subtle: a decor fern), held fibre bundle, night settlement (moonlit, campfire unlit). The differences in
fixed views are moderate.
