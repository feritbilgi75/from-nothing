# Vegetation architecture

Three tiers, all presentation-only (never networked, never saved, no colliders), driven by the generator's
deterministic fields, so every client sees the same vegetation for a seed.

## 1. Authoritative features (unchanged)

Trees, bushes, berry bushes, fibre plants (ferns), loose sticks/stones, ores and animals are generator features with
stable IDs, `FeatureView` GameObjects within the feature radius (2 chunks), gathering, regrowth and persistence.
Positions and IDs were **not** changed in Environmental Fidelity 3.0.

* Trees: procedural (`TreeGenerator`): broadleaf, birch, pine, palm, 5 variants each (palm 4), CC0 Poly Haven
  bark/leaf textures. EF3.0: third branching order (twigs), leaf clusters reduced from 2.2–3.6 m to 0.95–1.5 m cards
  (birch 0.6–1.1 m), crown fill 12 → 34 clusters, pine sprigs 1.2–2.3 m → 0.85–1.55 m at 0.4 m spacing.
  Triangles: broadleaf ~3.1k, birch ~2.7k, pine ~3.0k (LOD0).
* **Tree LOD** (new): `LODGroup` on every tree prefab; LOD1 is generated from the same RNG sequence (same silhouette)
  with every other leaf card enlarged 1.4×, half the tube sides and no twigs (broadleaf 1.3k, birch 0.8k, pine 1.8k
  triangles); LOD0 above 12 % screen height, culled below 0.6 %. Prefab roots, colliders and FeatureView unchanged.

## 2. Layered ground cover (`WorldStreamer.BuildGroundCover`, new in EF3.0)

Generated per chunk on the main thread when a chunk is built (deterministic jittered grid, seed-keyed hash), grouped
in 32 m tiles, drawn with `Graphics.RenderMeshInstanced` (GPU instancing, ≤ 1023 per call).

| Layer | Implementation | Where |
|---|---|---|
| A base terrain | `FN_TerrainPBR` 8 PBR layers; EF3.0 adds bare soil/litter where `FN_GrassCover` is low, rock strata + geological hue provinces | everywhere |
| B micro (3–8 cm) | lowest blades of the *Short* patch (4–22 cm range) | grassland, forest clearings, highland |
| C standard (8–25 cm) | *Short* (110 blades, r 0.7 m) and *Medium* (70 blades, 14–38 cm) patches | by biome × moisture × `FN_GrassCover` |
| D tall (25–60 cm) | *Tall* patches (44 blades, 32–72 cm) only in noise-defined clusters | moist meadows, clearings, dunes |
| E understory | reeds (22 blades, 0.7–1.3 m) within 1.3 m above river/lake water; existing ferns, bushes (features) and flowers (near-field instanced) | riverbanks, wetlands, meadows |
| F details | procedural pebbles (flat-shaded icosahedron, stone material) and twigs (bark material) | shores, highland, forest floor |

* **Blade grass**: opaque geometry (no alpha → no overdraw, no alpha shimmer, TAA-friendly), shader `FromNothing/Grass`:
  wind bend with travelling gusts, per-blade/per-patch colour (lush/dry patches), normals bent toward the ground
  (lawn shading), transmission, SSAO, receives shadows, casts none. DepthOnly + DepthNormals passes.
* **LOD**: tiles within ~42 m (High) use LOD0 (2 segments per blade); beyond, LOD1 (30 % of the blades, 1.8× wider,
  1 segment). Instances shrink into the ground over the last 30 % of the draw distance (no pop).
* **Shared field**: `FN_GroundCover.hlsl` and its exact C# port `GroundCoverField` define where the sward thins, so the
  terrain shows soil exactly where grass is sparse.
* **Exclusions**: water (sea level and river/lake level), slopes > 0.8, and building footprints (+1 m) from the
  factory's entities. Placing or removing a building rebuilds the decor of the touched chunks (one chunk per frame).
* The old 3-card grass tufts (generated `Grass` decor features) are hidden while the blade layer is active; Low
  preset (blade layer off) still shows them. They are decor only, so nothing gameplay-related changes.

## 3. Quality scaling

`GraphicsQuality` profiles: spacing Low off / Medium 1.3 m / High 0.9 m / Ultra 0.72 m; distance 0 / 42 / 60 / 80 m;
grass density slider divides spacing by √density. See GRAPHICS_SETTINGS.md.

## Maximum Fidelity 4.0 changes

* Blades: 4–10 mm wide, curved (arching), twisted along the length, widest at 20–45 % then tapering to a point,
  3 segments; per class: Short 150 blades (4–20 cm), Medium 95 (14–36 cm), Tall 60 (30–70 cm), Reeds 26.
  LOD1: 45 % of the blades, 2.8× wider, one segment; LOD0 within 8/14/22/32 m (Medium/High/Ultra/Ultra+).
* Tiles are now 16 m; each grass tile has a property block with its biome-weighted moisture (`_TileMoist`).
* Grass and foliage write motion vectors (wind at current and previous frame time).
* Foliage wind is hierarchical (trunk, branch by radial distance, leaf flutter).

## Asset Fidelity 6.0 changes
* Trees: 8 variants per woodland species (0–4 mature, 5 old with broken limb stubs, 6 young, 7 leaning/curved).
* Understory (woodland, by density × moisture, rolled on grass cells): saplings = young-variant LOD1 meshes 0.38–0.62×,
  forest herbs = bush meshes, decor ferns, procedural mushrooms in clusters of 1–3. Herbs/ferns/mushrooms use the
  short detail distance; saplings the grass distance.
* Far impostors: opaque hull + trunk (88 triangles) per tree variant, every third generator tree beyond the feature
  radius (Ultra+).
