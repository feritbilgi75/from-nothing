# World generation v2 — natural geography (generator version 3)

"World Generation 2.0" ships as **generator version 3** (`NaturalWorldGenerator`). Version 2 (`WorldGenerator`, the
original algorithm) is kept unchanged as the *legacy* generator: saves store their version and regenerate with it, so
existing worlds are unaffected. New worlds default to v3 (`WorldGenSettings.CurrentGeneratorVersion = 3`);
`WorldGenerators.Create(settings)` picks the implementation. Host replicates seed + version (`WorldSync`).

## Audit of v2 (2026-12-12) — why the world looked artificial
| Symptom | Cause found in code |
|---|---|
| Flat, featureless land | `Sample`: hills ≤ 16 m (`Fbm/340 × 16`), mountains only in a far-inland mask; most land 2–20 m |
| Uniform, repetitive shrubs | `Density`: constant probability per biome on a jittered grid (Bush 0.35 in every forest cell, 0.14 in every grassland cell) |
| Weak ecology | species picked by a single random number per biome; no forest-density, edge or understory logic |
| Homogeneous materials | one biome → one colour/material (now PBR layers, still biome-only before this change) |
| No rivers | none implemented; "lakes" were basins carved below sea level and filled by the sea plane |
| Palms everywhere | `Beach → Palm` in every world |
| Washed-out image | linear fog 110–420 m in a pale colour + Neutral tonemapping with +0.15 EV; terrain beyond ~400 m not rendered at all |
| Toy-like held axe | Kenney block model |

## Pipeline (v3)
All global fields live on an 8 m grid (513²) computed once in the constructor from world coordinates (~1.9 s,
deterministic, independent of chunk order). `Sample(x, z)` then reads them (bicubic) and adds local detail; it is
immutable and thread-safe for worker-thread chunk generation.

1. **Coastline** — rotated layout (mainland band, warped peninsula ellipse with lobes, natural land bridge), domain-warped
   fBm shape noise, ridged-noise *coves* bitten into the shore, sea margin around the map.
2. **Elevation** — regional field (lowland / hill country / ranges), domain-warped medium hills (6–70 m), rolling
   detail, ridged mountain ranges (up to ~260 m) gated by region and distance inland, beach vs cliff coasts.
3. **Erosion** — 18 thermal (talus ≈ 38°) iterations, then 3 stream-power passes (`√A · slope`) with valley-shoulder smoothing.
4. **Hydrology** — priority-flood depression filling (Barnes, deterministic heap), D8 flow on the filled surface,
   flow accumulation. Depressions ≥ 40 cells and ≥ 2.2 m deep become **lakes** (≤ 2 600 cells; larger basins become
   flat sediment plains = buildable lowland); shallow pits are filled. **Rivers**: cells with ≥ 1 400 upstream cells,
   traced from sources to the sea / a lake / a confluence, Chaikin-smoothed, meandered, width from accumulation
   (3–18 m), water level monotone downstream. Spatial buckets (32 m) for fast queries.
5. **Climate & ecology** — moisture (noise + distance to fresh water + valleys − altitude − salt wind),
   temperature (altitude + noise), woodland density (large stands + clearings + moisture − altitude − open coast).
6. **Sampling** — bicubic elevation + calm-near-water detail; lakes and river channels carved with banks settling
   toward the water level (floodplains); `WaterSurface` / `FreshWater` per sample.
7. **Biomes** — Ocean, Lake (incl. river water), Riverbank, Beach, RockyShore, Wetland, Forest (density ≥ 0.5),
   Grassland (meadow), Highland, Mountain (≥ 165 m or very steep). Biome enum values appended only.
8. **Placement** — per kind and chunk, deterministic jittered grids (blue-noise-like spacing, ids = seed/chunk/kind/cell):
   trees by woodland density with species *stands* (conifers up high / dry, birch at edges and wet ground, broadleaf
   lowland; **no palms**), lone meadow trees, forest-edge bushes and berry bushes, ferns under canopy and in damp
   ground, meadow flower patches, reeds/sedge (grass) on banks, sticks under trees, clustered rock outcrops + scree on
   steep ground + pebbles on shores/banks, ore by geological province (clay on banks/wetland).
9. **Spawn** — first 10 valid candidates (resources, freshwater, minerals, peninsula) scored for buildable flatness,
   freshwater distance, coastal view, slight elevation and open ground; best wins (v2 keeps first-valid).

## Rendering / gameplay integration
* Smooth terrain mesh + PBR layer weights (riverbank mud/gravel, wetland, forest leaf litter by canopy density).
* Inland water surfaces (rivers, lakes above sea level) meshed per chunk from `ChunkData.Water`.
* Water level used by swimming, drinking (fresh when river/lake), fishing and water wheels (`IsWater`).
* **Far terrain**: the whole world as one 32 m mesh sampled from the generator (canopy tint for woodland), clipped
  where detailed chunks exist — real distant mountains, no backdrop. Exponential² fog (density 0.00045), ACES tonemapping.

## Debug tools
*From Nothing → World → World Generation Preview…* (seed + version) and *Render Seed Preview Maps*: biomes (spawn red),
relief, slope, moisture, woodland, hydrology (flow accumulation, lakes, rivers), buildability.

## Tuning
Constants are grouped per stage in `NaturalWorldGenerator` (elevation amplitudes, erosion, river threshold, lake
limits, woodland density). Moving them into a ScriptableObject is listed in KNOWN_ISSUES.
