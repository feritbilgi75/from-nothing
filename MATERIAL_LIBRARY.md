# Material library

Built by `FromNothing.EditorTools.MaterialLibrary.BuildAll()` (menu *From Nothing → Build PBR Material Library*,
also called from `ContentBuilder.BuildMaterials`). Shader: URP Lit unless noted. MeshKit UVs are box-projected at
1 unit = 1 m, so *Tiling* is repeats per metre.

| Material | Texture (Poly Haven) | Tint | Metal / smoothness | Tiling | Used for |
|---|---|---|---|---|---|
| M_PBR_Planks | brown_planks_03 | – | map | 0.5 | `M_Plank` in procedural meshes |
| M_PBR_WeatheredWood | weathered_planks | – | map | 0.5 | |
| M_PBR_DarkWood | weathered_planks | #8A7563 | map | 0.5 | `M_WoodDark` |
| M_PBR_Timber | rough_wood | – | map | 0.6 | `M_WoodLight` |
| M_PBR_Bark | pine_bark | – | map | 0.8 | `M_Bark` |
| M_PBR_Thatch | thatch_roof_angled | – | map | 0.5 | (roofs, planned) |
| M_PBR_Stone | rustic_stone_wall | – | map | 0.5 | `M_Rock`, `M_RockDark` |
| M_PBR_Brick | red_brick_03 | – | map | 0.5 | `M_Brick` |
| M_PBR_Leather | brown_leather | – | map | 1 | |
| M_PBR_ClayTiles | clay_roof_tiles | – | map | 0.5 | |
| M_PBR_SteelPanel | metal_plate_02 | #9AA3AA | map | 0.5 | `M_Metal` |
| M_PBR_TreadPlate | metal_plate | – | map | 0.5 | |
| M_PBR_PaintedSteel | blue_metal_plate | #8FA3B0 | map | 0.5 | |
| M_PBR_IndustrialYellow | blue_metal_plate | #CF9841 | 0.15 / 0.52 | 0.5 | `M_Paint` |
| M_PBR_Galvanized | corrugated_iron | – | map | 0.5 | `M_MetalLight` |
| M_PBR_CastIron | rusty_metal_02 | #7D7F80 | map | 0.5 | `M_Iron` |
| M_PBR_Concrete | concrete_floor_02 | – | map | 0.35 | |
| M_PBR_Rubber | rubberized_track | #3A3A3A | 0 / 0.18 | 1 | |
| M_PBR_Copper / Bronze / Brass / Steel | metal_plate_02 normal only | #C98157 / #B58E4E / #C9A55A / #7F8B93 | 1 / 0.52–0.59 | 0.5 | `M_Copper`, `M_Bronze`, `M_Steel` |
| M_KenneyFactory | Kenney factory atlas re-graded to the industrial palette + metallic mask, detail normal | – | mask | atlas | Kenney Factory Kit machines |
| M_Terrain | 8 layers (see THIRD_PARTY_ASSETS.md), FromNothing/TerrainPBR | per layer | AO/rough maps | 3.5–9 m | terrain chunks |

**Mapping.** `MaterialLibrary.ForMeshKit` swaps the old flat palette materials for the PBR versions when a
procedural mesh is built (`MeshKit.Build`), so prefab ids and roots are unchanged.

**ARM packing.** Poly Haven ARM (R AO, G roughness, B metal) → `*_ms.png` (R metal, G AO, A smoothness), used as
both `_MetallicGlossMap` and `_OcclusionMap` (URP reads occlusion from G).

**Terrain shader** (`FN_TerrainPBR.shader`): per-vertex weights in uv0/uv1 from `ChunkMeshBuilder`, height-aware
blend using AO, triplanar rock, world-space macro variation, URP `UniversalFragmentPBR` lighting, shadow / depth /
depth-normals passes (SSAO).
