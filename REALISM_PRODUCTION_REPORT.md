# FROM NOTHING — Fundamental Realism: production integration (configuration B)

Branch `feature/realism-production` (from `feature/fundamental-realism` `e8e1cc8d`). URP kept. Not merged.
`ProjectSettings.asset` (pre-existing developer change) and the BOTD installer's HDRP sub-package folders under
`Assets/Forst/` (imported by `Assets/Forst/Conifers [BOTD]/Installer/Editor/ConifersInstaller.cs` from
`Conifers_HDRP.unitypackage`; package content, not ours) are left untouched and uncommitted.

## What the playable game now uses (Implemented, Tested in standalone builds)

| System | Implementation |
|---|---|
| Trees (broadleaf, birch, pine families; palms unchanged) | FoliMesh oak / birch / spruce replace only the visual children of the existing prefabs (`RealismTrees`, called by `ContentBuilder.AddTreeLod`). Root, FeatureView, layer, ids, yields, saves unchanged; scale normalised to the procedural tree heights ×1.12 per variant (young/old variants keep their size difference, the leaning variant is tilted); trunk capsule fitted to the authored trunk. |
| Tree LODs (no mesh simplification needed) | L0 leaves LOD0 + authored LOD1 bark ≈ 19–24 k tris (Ultra+: authored LOD0 bark, 60–155 k, via `TreeDetail`), L1 authored LOD1 ≈ 10–14 k, L2 ≈ 3.5–4 k, L3 ≈ 1 k, L4 impostor 2 tris. Dithered LOD cross-fade (URP + FN_Foliage + impostor shader). Shadows: L0–L2 cast through a ShadowsOnly proxy of the ~1 k-triangle L3. |
| Distant tree impostors | 8-view impostor per species baked in the editor (albedo + alpha, view-space normal atlas with crown-shaped normals, dilated edges); `FromNothing/TreeImpostor` blends the two nearest views (no single rotating card), lit by sun/shadows/sky + transmission + the shared atmosphere. Used as the last LOD of every tree and by the streamer's instanced distant forest (every tree, 2 triangles; FarTreeChunks Low 0 / Medium 3 / High 5 / Ultra 7 / Ultra+ 9). |
| Photographic grass | `GroundCoverMeshes` builds clump-card patches from the Poly Haven `grass_medium_01` atlas (same patch radius/heights per kind, so placement, biome density and building suppression are unchanged); material `Resources/FN/M_GrassCards` (FromNothing/Foliage). |
| Canopy sky visibility | `CanopyField`: 256 m player-centred window (0.5 m texels) built from streamed tree features on a worker thread; felled trees re-stamp only the cells under their crown; strength 0.55 (Medium+), off on Low; FN terrain/grass/foliage reduce indirect light only. |
| Streams / rivers | Inland water uses configuration B's clear fresh-water values (bed visible, darker body, faint local foam only); fixed a flow-map NaN at water-mesh margins that produced white rectangles. River detection in the benchmark uses water-surface slope (submerged river cells are `Biome.Lake` in generator v3; no generator change). |
| Grade | Production post profile: saturation −4, contrast +4, no vignette, bloom 0.06. |

## Performance (1920×1080, Apple M2 Pro, standalone development builds, render scale 1)

Reference scene, forest view, midday (identical scene and camera):
| Configuration | avg ms |
|---|---|
| A (AF6) | 17.8 |
| B original (unoptimised) | 37.4 |
| B optimised, High | **18.9** (stream 16.8, meadow 14.3, moving camera 9.2) |
| B optimised, Ultra+ | 27.6 |

The 16.67 ms target is met in every reference view except the dense forest interior (18.9 ms) — the remaining cost is
real tree coverage of a dense 1 839-tree stand, not wasted geometry; accepted rather than removing visual detail.

Procedural game (VisualBenchmark), High, avg ms (AF6 build in brackets, same seed/views):
| View | seed 12345 | seed 777 | seed 4242 (earlier RP build) |
|---|---|---|---|
| forest | 8.26 (9.08) | 9.77 | 8.41 |
| forest floor | 8.68 (9.34) | – | – |
| meadow | 6.63 (7.07) | 7.25 | 6.71 |
| river | 6.78 | 9.73 | 7.50 |
| coast | 5.15 (6.42) | 5.07 | 6.34 |
| worst view | 10.87 scan_far | 11.04 animal | 9.11 |
Ultra+ seed 12345: forest 14.98, worst 14.98 ms. Full tables (median, p95, p99, 1 % low, CPU, triangles, SetPass):
`Docs/Benchmarks/realism_production/game_final/*.md`, `reference_b2_opt_*/ref_B2.md`. GPU timing is not reported
(unreliable on Metal). One earlier run was invalid (display sleep: 50–600 ms frames) and was repeated with the
display kept awake; only the repeated numbers are reported.

## Verification
| Test | Result |
|---|---|
| EditMode suite | 62/62 |
| Standalone build | `Builds/RP2` |
| Tree harvest through the server gather path + canopy update | seeds 12345 / 777 / 4242: tree depleted in 3 hits; canopy cover at the trunk 0.80→0.00, 0.96→0.78, 0.83→0.15 (neighbouring crowns remain) |
| Construction + grass suppression | 13 real structures, 0 grass inside footprints |
| Multiplayer host/client | identical seed, terrain hash 99C6748734A3CBE7, feature ids 573C701482E075BF (959), 5 structures; client grass-in-footprint 0 |
| Existing saves | 10- and 48-structure worlds load; save folder restored byte-identical |
| Determinism | feature/resource identities unchanged (visual-only changes) |

## Evidence
`Docs/Benchmarks/realism_production/compare_af6_vs_production.jpg` (AF6 | production, same views),
`game_final/` (all gameplay views incl. settlement, night, rain, held tools), `reference_b2_opt_high/` and
`reference_b2_opt_ultraplus/` (optimised B, midday/golden/rain/night + moving-camera frames),
`Docs/Benchmarks/fundamental_*` (A, original B, C).

## Known limitations
* Meadow grass coverage is patchier than AF6's continuous blade sward at High spacing (clumps with soil between);
  denser spacing costs frame time — tuning item.
* One model per species: variation is scale/rotation/tilt only.
* Some benchmark viewpoints stand inside spruce crowns (wider authored crowns); gameplay unaffected.
* Canopy field ignores player-built roofs.
* HDRP: preserved as evidence only, not developed further.

## Licensing
FoliMesh terms recorded in `Assets/Realism/FoliMesh/LICENSE_EVIDENCE.md` (URL, files, sha256, date, stated terms).
Commercial-release confirmation from FoliMesh is **outstanding**; raw/derived files are not to be redistributed
independently. Replacement path: remove the `.glb` files and re-run *From Nothing/Realism/Apply Production Realism (B)*
→ procedural trees return automatically. Poly Haven grass atlas: CC0.
