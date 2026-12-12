# Graphics overhaul (stylized realism) — status and continuation point

Art direction: see ART_DIRECTION.md. Roadmap phases A–J from the overhaul brief (2026-12-12).

| Phase | Item | Status | Evidence / notes |
|---|---|---|---|
| A | Audit, git checkpoint | Verified | checkpoint `558b18eb`; 54/54 tests; console clean |
| B | Poly Haven API fetcher (md5, retry, cache, licence record) | Verified | `Tools/AssetPipeline/polyhaven_fetch.py`, 24 texture sets |
| B | Import rules (normal / linear / aniso) | Implemented | `PbrTextureImporter` |
| B | PBR material library (22 materials) | Implemented | MATERIAL_LIBRARY.md |
| C | Terrain: smooth indexed mesh, per-vertex layer weights, normals seamless across chunks | Implemented | tests `MeshTriangulation_MatchesInterpolation`, `TerrainNormals_MatchAcrossChunkBorder` (not yet run) |
| C | Terrain PBR shader (8 layers, height blend, triplanar rock, macro variation) | Verified | Play Mode screenshots: grassland, beach |
| C | Procedural trees (`TreeGenerator`): broadleaf, birch, pine, palm, stumps — bark tubes + alpha-clipped CC0 leaf/twig cards, crown normals, wind, translucency (`FN_Foliage.shader`) | Verified | Play Mode screenshots (forest, beach, highland). 340–2 400 tris per tree. Same prefab keys/paths → saves & ids unchanged |
| C | Procedural plants: grass tufts, ferns (fibre plant), bushes, berry bushes, flowers (CC0 grass_medium_01, fern_02, celandine_01, island_tree_02 leaves) | Verified | screenshots; stray atlas pieces fixed by tighter rects (re-check) |
| C | Procedural rocks / loose stones / ore deposits (`RockGenerator`, `FN_Rock.shader`: triplanar CC0 rock, moss, mineral veins per ore) | Implemented | 80–320 tris; prefabs validated (290 mesh filters, 0 missing); visual check pending |
| C | Ocean / water upgrade | Not started | existing FN_StylizedWater kept |
| C | Lighting / post (tonemapping, grading, fog) | Not started | |
| C | Benchmark scene | Not started | |
| D | MeshKit: real-world UVs + tangents, PBR material mapping | Verified | walls (weathered planks) and windmill (brick) in Play |
| E | Kenney factory kit re-grade (industrial palette + metallic mask) | In progress | written; Unity locked before it was compiled |
| E | Conveyor / water wheel / processing machine upgrades | Not started | |

## Continuation point
1. Compile; run `ContentBuilder` steps (all except `BuildScene` while Game.unity has the developer's uncommitted
   Canvas/Image/EventSystem); run EditMode tests (the two terrain tests are new).
2. Screenshot the re-graded furnace / press; adjust `BuildIndustrialAtlasMaterial` colour mapping.
3. Water; lighting/post; benchmark scene; conveyor / water wheel / machine models; pine LOD (2.4 k tris).
