# Asset download tracker

Acquired automatically by `Tools/AssetPipeline/polyhaven_fetch.py` from the documented Poly Haven API
(`api.polyhaven.com/files/<id>`, URLs taken from the API response, md5-verified). Source archives are cached in
`AssetCache/` (git-ignored); only the maps the game samples are copied into `Assets/ThirdParty/PolyHaven/`.
Status meanings: *Downloaded* = file on disk and md5 ok; *Imported* = Unity importer configured
(`PbrTextureImporter`); *Integrated* = used by a material that has been seen in Play Mode.

| Asset | Source | Author(s) | License | Download | Import | Integration | Original | Optimized | Geometry (orig) | Geometry (opt) | Known issues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Leafy Grass (`leafy_grass`) | https://polyhaven.com/a/leafy_grass | Charlotte Baglioni | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_grass) | 2k JPG (diff, nor_gl, arm) | 2k (BC compressed, mips) | – | – | |
| Forest Leaves 02 (`forest_leaves_02`) | https://polyhaven.com/a/forest_leaves_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_forest) | 2k JPG (diff, nor_gl, arm) | 2k (BC compressed, mips) | – | – | |
| Sand 01 (`sand_01`) | https://polyhaven.com/a/sand_01 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_sand) | 2k JPG (diff, nor_gl, arm) | 2k (BC compressed, mips) | – | – | |
| Damp Beach Sand (`damp_beach_sand`) | https://polyhaven.com/a/damp_beach_sand | Dimitrios Savva | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_wetsand) | 2k JPG (diff, nor_gl, arm) | 2k (BC compressed, mips) | – | – | |
| Aerial Rocks 02 (`aerial_rocks_02`) | https://polyhaven.com/a/aerial_rocks_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_rock) | 2k JPG (diff, nor_gl, arm) | 2k (BC compressed, mips) | – | – | |
| Brown Mud 02 (`brown_mud_02`) | https://polyhaven.com/a/brown_mud_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_mud) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Snow 02 (`snow_02`) | https://polyhaven.com/a/snow_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_snow) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Coast Sand 05 (`coast_sand_05`) | https://polyhaven.com/a/coast_sand_05 | Rob Tuytel, Dario Barresi | CC0 1.0 | Downloaded | Imported | Terrain layer (terrain_seafloor) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Brown Planks 03 (`brown_planks_03`) | https://polyhaven.com/a/brown_planks_03 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (planks) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Weathered Planks (`weathered_planks`) | https://polyhaven.com/a/weathered_planks | Dario Barresi, Dimitrios Savva | CC0 1.0 | Downloaded | Imported | PBR library (weathered_wood) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Rough Wood (`rough_wood`) | https://polyhaven.com/a/rough_wood | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (raw_timber) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Pine Bark (`pine_bark`) | https://polyhaven.com/a/pine_bark | Dimitrios Savva | CC0 1.0 | Downloaded | Imported | PBR library (bark) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Thatch Roof Angled (`thatch_roof_angled`) | https://polyhaven.com/a/thatch_roof_angled | Rob Tuytel, Dimitrios Savva | CC0 1.0 | Downloaded | Imported | PBR library (thatch) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Rustic Stone Wall (`rustic_stone_wall`) | https://polyhaven.com/a/rustic_stone_wall | Dimitrios Savva | CC0 1.0 | Downloaded | Imported | PBR library (stone_masonry) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Red Brick 03 (`red_brick_03`) | https://polyhaven.com/a/red_brick_03 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (brick) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Brown Leather (`brown_leather`) | https://polyhaven.com/a/brown_leather | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (leather) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Clay Roof Tiles (`clay_roof_tiles`) | https://polyhaven.com/a/clay_roof_tiles | Amal Kumar | CC0 1.0 | Downloaded | Imported | PBR library (clay_tiles) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Metal Plate 02 (`metal_plate_02`) | https://polyhaven.com/a/metal_plate_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (steel_panel) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Metal Plate (`metal_plate`) | https://polyhaven.com/a/metal_plate | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (tread_plate) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Blue Metal Plate (`blue_metal_plate`) | https://polyhaven.com/a/blue_metal_plate | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (painted_steel) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Corrugated Iron (`corrugated_iron`) | https://polyhaven.com/a/corrugated_iron | Jenelle van Heerden, Dimitrios Savva | CC0 1.0 | Downloaded | Imported | PBR library (galvanized) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Rusty Metal 02 (`rusty_metal_02`) | https://polyhaven.com/a/rusty_metal_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (cast_iron) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Concrete Floor 02 (`concrete_floor_02`) | https://polyhaven.com/a/concrete_floor_02 | Rob Tuytel | CC0 1.0 | Downloaded | Imported | PBR library (concrete) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |
| Rubberized Track (`rubberized_track`) | https://polyhaven.com/a/rubberized_track | Charlotte Baglioni | CC0 1.0 | Downloaded | Imported | PBR library (rubber) | 1k JPG (diff, nor_gl, arm) | 1k (BC compressed, mips) | – | – | |

Integration status (2026-12-12): terrain layers grass / forest / sand / wet sand verified in Play Mode (screenshots);
rock, mud, snow, sea floor present in the terrain material, not yet looked at in Play. PBR library: weathered planks
(walls), brick (windmill tower) verified in Play; the rest built but not yet seen in game.

## Model texture maps (meshes generated in Unity)
| Asset | Source | Author(s) | License | Download | Import | Integration | Original | Optimized | Geometry (orig) | Geometry (opt) | Known issues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Pine Tree 01 (`pine_tree_01`) – texture maps only | https://polyhaven.com/a/pine_tree_01 | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | pine foliage cards + bark | 1k (pine_tree_01_twig_diff_1k.jpg, pine_tree_01_twig_alpha_1k.png, pine_tree_01_twig_nor_gl_1k.jpg, pine_tree_01_bark_diff_1k.jpg, pine_tree_01_bark_nor_gl_1k.jpg, pine_tree_01_bark_arm_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Fir Tree 01 (`fir_tree_01`) – texture maps only | https://polyhaven.com/a/fir_tree_01 | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | fir foliage cards | 1k (fir_tree_01_twig_diff_1k.jpg, fir_tree_01_twig_alpha_1k.png, fir_tree_01_twig_nor_gl_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Tree Small 02 (`tree_small_02`) – texture maps only | https://polyhaven.com/a/tree_small_02 | Rico Cilliers | CC0 1.0 | Downloaded | Imported | broadleaf foliage cards | 1k (tree_small_02_leaves_diff_1k.jpg, tree_small_02_leaves_alpha_1k.png, tree_small_02_leaves_nor_gl_1k.jpg, tree_small_02_branch_diff_1k.jpg, tree_small_02_branch_nor_gl_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Island Tree 02 (`island_tree_02`) – texture maps only | https://polyhaven.com/a/island_tree_02 | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | coastal broadleaf foliage + bark | 1k (island_tree_02_leaves_diff_1k.jpg, island_tree_02_leaves_alpha_1k.png, island_tree_02_leaves_nor_gl_1k.jpg, island_tree_02_branches_diff_1k.jpg, island_tree_02_branches_nor_gl_1k.jpg, island_tree_02_branches_arm_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Jacaranda Tree (`jacaranda_tree`) – texture maps only | https://polyhaven.com/a/jacaranda_tree | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | smooth bark (birch base) | 1k (jacaranda_tree_trunk_diff_1k.jpg, jacaranda_tree_trunk_nor_gl_1k.jpg, jacaranda_tree_trunk_arm_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Grass Medium 01 (`grass_medium_01`) – texture maps only | https://polyhaven.com/a/grass_medium_01 | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | grass tuft cards | 1k (grass_medium_01_Diffuse_1k.jpg, grass_medium_01_Alpha_1k.jpg, grass_medium_01_dry_diff_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Fern 02 (`fern_02`) – texture maps only | https://polyhaven.com/a/fern_02 | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | fern / forest floor plant cards | 1k (fern_02_Diffuse_1k.jpg, fern_02_Alpha_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Shrub 02 (`shrub_02`) – texture maps only | https://polyhaven.com/a/shrub_02 | Rico Cilliers | CC0 1.0 | Downloaded | Imported | bush cards | 1k (shrub_02_Diffuse_1k.jpg, shrub_02_Alpha_1k.jpg) | composited / 1k | model not downloaded | procedural | |
| Celandine 01 (`celandine_01`) – texture maps only | https://polyhaven.com/a/celandine_01 | Rob Tuytel, Rico Cilliers | CC0 1.0 | Downloaded | Imported | flower cards | 1k (celandine_01_Diffuse_1k.jpg, celandine_01_Alpha_1k.jpg) | composited / 1k | model not downloaded | procedural | |

## Evaluated, not used
| Asset | Why |
|---|---|
| Poly Haven tree models (`pine_tree_01` 17.4 M tris, `fir_tree_01` 7.9 M, `island_tree_0x` 1.8–3.7 M, `tree_small_02` 4.7 M) | Far beyond a real-time budget for thousands of trees; no decimation tool without Blender. Plan: procedural trees in Unity using Poly Haven twig/bark textures. |
| Poly Haven `grass_medium_01` (1.6 M tris) | Same reason; grass stays instanced cards. |
| Candidates for rocks (not yet downloaded): `rock_07` (27.8 k), `rock_09` (23.3 k), `rock_moss_set_01` (63 k), `stone_01` (72 k), `tree_stump_01` (41 k), `fern_02` (6.2 k) | Next batch; need LOD / budget check. |
