# FROM NOTHING — Fundamental Realism Report (decision gate)

Branch `feature/fundamental-realism` (from AF6 `9592acd3`); main, MF4, MF5 and AF6 untouched; nothing merged; no user saves
touched. The isolated HDRP project (`/Users/feritbilgi/FromNothing_HDRP_Experiment`, outside the repository) holds
configuration C; its two HDRP-only scripts are mirrored in `Tools/HDRP_Reference/`.

Status legend: **Implemented** (code exists), **Tested** (rendered/measured), **Experimental** (reference scene only,
not in the procedural game), **Blocked**.

## 1. What was built

| Item | Status |
|---|---|
| Deterministic reference environment (`Assets/Realism`): 120 m detailed area + 2.8 km landscape; forest, meadow, flowing stream, coast/sea, northern hillside, mountains, log shelter + fire ring, 1 839 real trees out to 150 m (the game's real-tree radius), distant forest instanced beyond | Implemented, Tested |
| Same content in three configurations: **A** AF6 production URP (game trees, blade grass, FN terrain/water/sky/post, game EnvironmentController), **B** redesigned URP, **C** HDRP 17.4 in the isolated project | Implemented, Tested |
| Runtime capture (`RefCapture`): 6 viewpoints × 6 lighting presets (midday, morning, golden hour, overcast, rain, night) + 10 s moving-camera walk, frame timing (avg/median/p95/p99/1 % low, CPU main/render, SetPass, triangles) at 1920×1080 in standalone development players | Implemented, Tested |
| Pipeline-agnostic glTF importer (`GlbImport`) for the FoliMesh trees; HDRP sync script (`Tools/AssetPipeline/sync_realism_hdrp.sh`, packs HDRP mask maps) | Implemented |
| Canopy sky-visibility map (`FN_Canopy.hlsl` + `RefCanopy`): ambient/sky light reduced under tree crowns in FN terrain, grass and foliage shaders (inert unless enabled) | Experimental (B only) |

Evidence: `Docs/Benchmarks/fundamental_baseline/` (A + real AF6 game shots in `game_af6/`), `fundamental_urp/` (B),
`fundamental_hdrp/` (C), `fundamental_comparison/` (`key_midday_ABC.jpg`, `sheet_<preset>.jpg` = A | B | C per view,
`moving_<cfg>.jpg`). Per-frame tables: `ref_A.md`, `ref_B.md`, `ref_C.md`.

## 2. Visual diagnosis of AF6 (configuration A and the real game)

Ranked by how much each makes the image read as "procedural Unity":
1. **Trees**: tube trunks with flat crown cards; trunks too thin and uniform, crowns read as green blobs at 30–80 m and as
   lollipop hulls beyond (`sheet_golden.jpg`, coast view). Largest single deficiency.
2. **Grass**: uniform, saturated single-colour blades in dense even coverage; no clumping, no dry/green mix at the
   clump scale.
3. **Lighting**: flat ambient everywhere — the forest interior is as bright as the meadow in shade; no sky occlusion
   under canopy; post adds +10 contrast / +6 saturation and a vignette.
4. **Water**: the stream is milky/opaque with white foam blobs at the banks.
5. **Sky**: stylised gradient; fine at golden hour, artificial at midday.
6. Terrain textures are good photogrammetry already; their problem is the flat lighting, not the maps.

## 3. Results (1920×1080, Apple M2 Pro, Metal, standalone development players, render scale 1)

Visual (see `fundamental_comparison/key_midday_ABC.jpg` and the per-preset sheets):

| Aspect | A (AF6) | B (redesigned URP) | C (HDRP) |
|---|---|---|---|
| Vegetation | procedural, blob crowns | authored trees with real branch structure, photographic grass clumps | same assets as B, translucent foliage (diffusion profile) |
| Lighting | flat | canopy occlusion darkens forest floor, less saturated grade | strongest sun/shade contrast, physically based light units; most photographic sunlit patches |
| Sky / atmosphere | stylised | same as A | physically based sky + volumetric clouds; midday sky renders very dark navy (calibration not solved) |
| Water | milky stream, foam blobs | clear shallow stream, bed visible | HDRP water: ocean good; river surface reads dark at midday |
| Night / rain | game look | game look | fixed-exposure presets (see §5) |

Performance, midday average frame time (ms):

| View | A | B | C |
|---|---|---|---|
| 1 forest interior | 17.8 | 37.4 | 42.0 |
| 2 ground close-up | 17.3 | 10.6 | 14.6 |
| 3 canopy/sun | 14.0 | 12.1 | 18.9 |
| 4 stream | 19.8 | 35.7 | 36.1 |
| 5 meadow | 23.1 | 28.6 | 29.2 (one 139 ms p99 hitch) |
| 6 coast/distance | 7.8 | 6.8 | 9.6 |
| moving camera | 15.4 | 11.0 | 15.6 |

GPU time from FrameTimingManager is 0/unreliable on Metal and is not used. CPU main thread is 5–12 ms in all three; the
differences are GPU-bound. B's forest/stream cost comes from the FoliMesh LOD0 meshes (126–151 k triangles per tree;
96 M triangles submitted in the forest view vs 48 M in A) — no tree impostors or LOD tuning were applied yet.

## 4. Findings per area

* **Vegetation (largest visible gain)**: replacing geometry with professionally authored trees (FoliMesh, LOD0–3, PBR
  bark/leaf textures) and photographic grass-clump cards (Poly Haven `grass_medium_01` atlas, 3-plane cards with
  up-bent normals) changed the image more than any rendering feature tested in MF4–AF6. Triangle count did not create
  realism: the 192-triangle-per-clump cards look better than AF6's blade meshes.
* **Canopy sky visibility (URP)**: cheap (a 256² texture, one sample per pixel) and transferable to the procedural
  world (build per streamed area from tree features, like the moisture map); visibly deepens forest interiors.
* **HDRP**: works on M2 Pro/Metal without ray tracing (SSGI, SSR, volumetric clouds/fog, contact shadows, HDRP water,
  TAA all ran). It gives the most physically coherent direct lighting and foliage transmission. It also showed one
  multi-second stall in the first midday run (p99 19 s at the canopy view, not reproduced later), a dark midday sky
  that needs calibration, and ~1.1–1.5× B's frame time on the same content.
* **Water**: B's calibrated river material removed the milky look at no cost. HDRP's river surface on a custom mesh
  renders but needs per-reach current maps to follow a curving channel (a single orientation was used).
* **World generation (rivers)**: the AF6 report's "no river within 2.5 km" was wrong. Rivers exist (2 184–2 984
  segments per 4 km map; flowing water 34 m from spawn for seed 12345, 70 m for 777) but submerged river cells are
  classified `Biome.Lake` (`NaturalWorldGenerator`: `submerged ? (fresh ? Lake : Ocean)`), and the benchmark search
  excluded `Lake`. The benchmark now detects flowing water by water-surface slope. A proper `River` classification
  changes biome-dependent generation, so it needs a generator version bump (not done).

## 5. Limitations of this comparison

* **C weather/night presets are not valid in this pass**: volumetric clouds never appeared in the HDRP player, and the
  physically based sky stayed lit at night and in rain even with the sun disabled and fixed exposure (EV 1.5 night,
  11.0 rain). C is therefore only comparable for midday, morning and golden hour; its rain/night sheets show the
  misconfiguration, not HDRP's capability. HDRP has no rain particles (rain = overcast + clouds + fog only).
* C's midday sky renders dark navy at fixed EV 14.6 as well; sky calibration is unresolved.
* The reference scene uses one model per tree species (scale/rotation variation only); the game has 8 variants.
* B and C share B's assets; C differs in rendering only. A uses the AF6 game assets unchanged.
* Windows/high-end PC performance was not measured.

## 6. Recommendation (for developer review — no migration performed)

**Keep URP for production and integrate configuration B's approach into the procedural game; keep HDRP as an
isolated reference.** Evidence:

1. The recognisable change between AF6 and the redesigned scenes comes from **asset representation** — authored trees
   with real branch structure, photographic grass clumps, calibrated water — and these work identically in URP (B) and
   HDRP (C). The pipeline is not what limits vegetation realism; the assets were.
2. HDRP's contribution in this test is better direct-light contrast and foliage transmission. It also brought an
   uncalibrated sky, clouds that did not render, broken night/rain presets, frame times equal to or above B
   (ground close-up 14.6 vs 10.6 ms, canopy view 18.9 vs 12.1 ms, forest 42 vs 37 ms) and stalls. On this hardware it
   is not a clear win.
3. Migrating the game would mean rewriting every custom FN shader (terrain, grass, foliage, rock, stylised lit,
   water, sky, volumetric light, SSGI, sun shafts), the render features and the EnvironmentController for HDRP.
4. Honest ceiling: with one free model per tree species (AI-assisted) and CC0 scans, B is clearly more natural than
   AF6 but is not at the level of Kingdom Come II / RDR2; reaching that needs far more authored vegetation variety
   (several species/age models with impostors), which is an asset problem, not a renderer problem.

Revisit HDRP only if the target becomes high-end Windows PCs, after a second HDRP calibration pass (sky, clouds,
night) shows a clear gain on identical content. B's cost must come down before integration: the FoliMesh LOD0 trees
(126–151 k triangles) double A's frame time in dense forest; target ≤ 16 ms at 1080p High through LOD budgets and
impostors beyond ~60 m.

## 7. Production integration work (after approval)

1. Vegetation pipeline: author/import tree families with LODs (FoliMesh-style) and map them onto the existing tree
   feature ids and variants (prefab roots, colliders, harvest unchanged); add impostors for 150 m+; budget LOD0 to
   ≤ 40 k triangles per tree.
2. Ground cover: replace blade meshes with photographic clump cards in the existing instanced grass system (same
   placement/suppression logic).
3. Canopy sky-visibility map built per streamed area from tree features; enable in FN shaders.
4. River material calibration (B) as the default; `Biome.River` + generator version bump if biome-correct rivers are
   wanted.
5. Lighting/post calibration (neutral grade, no vignette) and a sky pass.
6. Re-run the procedural benchmark on several seeds; regression (EditMode, standalone, multiplayer, saves).

## 8. Licences

FoliMesh starter trees (itch.io): page states "Free for personal and commercial projects", no licence file, marked
AI-assisted — keep the download page record; a written confirmation from FoliMesh is advisable before shipping.
Poly Haven assets: CC0. Unity Asset Store packages in the repository (Conifers BOTD, Essential Nature Pack, Tree10)
must not be redistributed as source; the repository's collaborator list should be limited to the licence holder's
team — this could not be verified from here (a private repository alone is not proof of compliance).
