# Photogrammetry asset tracker (Maximum Fidelity 5.0)

Source: Poly Haven public API (`/assets?t=models`, `/info/<id>`, `/files/<id>`), fetched by
`Tools/AssetPipeline/polyhaven_models.py` (md5-verified, cache in `AssetCache/polyhaven_models/`, git-ignored).
All Poly Haven assets are CC0 (https://polyhaven.com/license). Resolution: 1k textures (diffuse, GL normal, roughness
→ packed smoothness, AO). Prefabs built by `ScanPropBuilder` (menu *From Nothing/Content/Build Scan Props*), catalog
`Assets/_Game/Prefabs/Resources/FN/ScanPropCatalog.asset`. Source meshes were not modified; LODs come from the scans'
own LOD0-3 meshes or Unity 6's non-destructive importer Mesh LOD generation.

| Asset | Source | Author(s) | Licence | Scan triangles | Prefabs | LOD | Category | Status |
|---|---|---|---|---|---|---|---|---|
| Rock Moss Set 01 (`rock_moss_set_01`) | https://polyhaven.com/a/rock_moss_set_01 | Kless Gyzen | CC0 1.0 | 63,127 | 6 pieces | importer Mesh LOD | Moss rock | Integrated (cosmetic placement) |
| Rock Moss Set 02 (`rock_moss_set_02`) | https://polyhaven.com/a/rock_moss_set_02 | Kless Gyzen | CC0 1.0 | 57,647 | 7 pieces | importer Mesh LOD | Moss rock | Integrated (cosmetic placement) |
| Rock 07 (`rock_07`) | https://polyhaven.com/a/rock_07 | Jenelle van Heerden | CC0 1.0 | 27,830 | 1 | scan LOD0-3 | Small rock | Integrated (cosmetic placement) |
| Rock 09 (`rock_09`) | https://polyhaven.com/a/rock_09 | Jenelle van Heerden | CC0 1.0 | 23,280 | 1 | scan LOD0-3 | Pebble | Integrated (cosmetic placement) |
| Stone 01 (`stone_01`) | https://polyhaven.com/a/stone_01 | Dario Barresi, Rico Cilliers | CC0 1.0 | 71,916 | 1 | scan LOD0-3 | Pebble | Integrated (cosmetic placement) |
| Boulder 01 (`boulder_01`) | https://polyhaven.com/a/boulder_01 | Rico Cilliers | CC0 1.0 | 123,976 | 1 | scan LOD0-3 | Boulder | Integrated (cosmetic placement) |
| Tree Stump 01 (`tree_stump_01`) | https://polyhaven.com/a/tree_stump_01 | Rob Tuytel | CC0 1.0 | 41,046 | 1 | importer Mesh LOD | Stump | Integrated (cosmetic placement) |
| Tree Stump 02 (`tree_stump_02`) | https://polyhaven.com/a/tree_stump_02 | Rob Tuytel | CC0 1.0 | 62,345 | 1 | importer Mesh LOD | Stump | Integrated (cosmetic placement) |
| Dead Tree Trunk (`dead_tree_trunk`) | https://polyhaven.com/a/dead_tree_trunk | Rob Tuytel | CC0 1.0 | 101,802 | 1 | importer Mesh LOD (13 levels) | Fallen log | Integrated (cosmetic placement) |
| Dry Branches Medium 01 (`dry_branches_medium_01`) | https://polyhaven.com/a/dry_branches_medium_01 | Rico Cilliers | CC0 1.0 | 16,803 | 3 | importer Mesh LOD | Branches | Integrated (cosmetic placement) |
| Root Cluster 01 (`root_cluster_01`) | https://polyhaven.com/a/root_cluster_01 | Jenelle van Heerden, Rico Cilliers | CC0 1.0 | 225,261 | 1 | importer Mesh LOD | Roots | Integrated (cosmetic placement) |

Also downloaded (POM experiment): `forest_leaves_02_disp_2k.png`, `aerial_rocks_02_disp_2k.png` (CC0, md5-verified).

## Placement (WorldStreamer.SpawnScanProps)

Deterministic per seed (hash of position + seed), 6 m candidate grid per chunk, biome/woodland/slope/water driven:
woodland → moss rocks, stumps, fallen trunk, branches, roots, small rocks; grassland → rare boulders, rocks, pebbles;
highland/mountain → boulders, moss rocks, rocks; rocky shore → boulders, rocks, pebbles; beach → pebbles, rare log;
river banks / wetland → rocks, pebbles, logs. Never within 2–3 m of a generated resource/tree (gameplay positions),
never in building footprints (rebuilt on placement/removal), never in water or on slopes > 0.6 (large props).
Large props get a box collider (local physics only). Not networked, not saved, not gatherable. 473 props in the loaded
chunks around seed 12345's start.

## Not done

Coastal cliff scans (1–2.9 M triangles) were not used: too heavy without an offline simplifier. No scanned trees
(Poly Haven trees are 0.3–17 M triangles). Scan props do not respond to rain wetness (URP/Lit materials).
