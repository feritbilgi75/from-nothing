# World generation (generator version 1)

Implemented in `FromNothing.World.WorldGenerator`. Deterministic, thread-safe, no global random state, no platform trig
on persisted data (16 precomputed rotation directions, integer lattice hashing).

## Settings
`WorldGenSettings`: seed (ulong), world size 4096 m, chunk size 128 m (32×32 chunks), cell size 2 m (64×64 quads per
chunk), resource abundance, generator version. Unsupported versions throw `NotSupportedException` (tested).

## Pipeline per sample
1. **Layout** (per seed): rotation (16 directions), mainland band edge, peninsula centre/radii/tilt, land-bridge segment.
2. **Land field**: domain-warped coordinates → max(mainland band, warped/tilted peninsula ellipse with low-frequency
   lobes, land bridge capsule). Non-mainland map edges are forced to ocean. Output ≈ signed distance to coast (m).
3. **Height**: shelving seabed offshore; beach ramp (cliff noise makes rocky coastlines steeper); inland hills (fBm);
   ridged mountains masked by low-frequency noise and distance from coast; **lakes** carved below sea level inland.
4. **Moisture / temperature** fields (fBm).
5. **Biome**: Ocean, Lake, Beach, RockyShore, Grassland, Forest, Highland, Mountain.

## Chunks
`GenerateChunk` samples (65×65) vertex heights/biomes/moisture and features. Edges are computed from identical world
coordinates, so chunks are seamless (tested). `ChunkMeshBuilder` produces flat-shaded, vertex-coloured triangles;
its triangulation matches `InterpolateGrid` exactly so features sit on the rendered surface (tested).

## Features
One jittered grid per category with a dedicated `DeterministicRandom` stream per (seed, chunk, category). Each cell
always consumes the same random values, so rejections never shift other cells. ID =
`StableHash(seed, chunkX, chunkZ, kind, cellIndex)` (tested unique and order-independent).
Categories: Tree (Common/Birch/Pine/Palm), Rock (plain/mossy), Bush, BerryBush, FiberPlant, LooseStick, LooseStone,
Grass, Flower (Grass/Flower are decor: instanced, not persisted/networked).

## Spawn validation
`SpawnFinder` searches deterministic candidates on the **peninsula**, 25–260 m inland, gentle slope, and requires within
45 m: ≥4 trees, ≥4 stone sources, ≥2 sticks, ≥2 fibre plants; ≥1 berry bush within 140 m; a **freshwater lake**
within 450 m. Invalid seeds are repaired by deterministic derivation (host logs it). Test: 40 seeds all valid.

## Not yet implemented
Rivers / hydrological routing, caves, ore deposits (Phase 3 uses surface deposits), temperature-driven snow biomes,
terrain LOD for distant chunks, wildlife habitats, offshore fishing zones. Tracked in IMPLEMENTATION_TRACKER.md.

Preview: **From Nothing ▸ World ▸ Render Seed Preview Maps** writes `Logs/FromNothing_SeedMaps.png`.
