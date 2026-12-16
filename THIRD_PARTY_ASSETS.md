# Third-party assets

All packs below were found already imported in the project (downloaded by the developer). Each pack's bundled
`License.txt` was read on 2026-12-11 and states **CC0 1.0** (public domain). Attribution is not required; credits are
given voluntarily in-game (Credits, planned) and here. Packs were moved (GUID-preserving) from `Assets/` to
`Assets/ThirdParty/` on 2026-12-11.

| Asset | Author | Source | License | Version (from pack) | Local path | Modifications |
|---|---|---|---|---|---|---|
| Ultimate Nature Pack | Quaternius | https://quaternius.com/packs/ultimatenature.html | CC0 1.0 | Jun 2019 | ThirdParty/Quaternius_UltimateNature | Materials remapped to project palette in generated prefabs; source untouched |
| Survival Pack | Quaternius | https://quaternius.com/packs/survival.html | CC0 1.0 | Sept 2020 | ThirdParty/Quaternius_Survival | none (not yet used) |
| Farm Buildings | Quaternius | https://quaternius.com/packs/farmbuildings.html | CC0 1.0 | Sept 2018 | ThirdParty/Quaternius_FarmBuildings | none (not yet used) |
| Ultimate Textured Buildings | Quaternius | https://quaternius.com/packs/ultimatetexturedbuildings.html | CC0 1.0 | Dec 2019 | ThirdParty/Quaternius_TexturedBuildings | none (not yet used) |
| Farm Animals | Quaternius | https://quaternius.com/packs/farmanimal.html | CC0 1.0 | (undated) | ThirdParty/Quaternius_FarmAnimals | none (not yet used) |
| Cute Fish Pack | Quaternius | https://quaternius.com/packs/cutefish.html | CC0 1.0 | Feb 2020 | ThirdParty/Quaternius_CuteFish | none (not yet used) |
| Ultimate Animated Character Pack | Quaternius | https://quaternius.com/packs/ultimatedanimatedcharacter | CC0 1.0 | Nov 2019 | ThirdParty/Quaternius_AnimatedCharacters | `Worker_Male.fbx` importer: avatar = Create From This Model, Idle/Walk/Run clips set to loop |
| Nature Kit | Kenney | https://kenney.nl/assets/nature-kit | CC0 1.0 | 2.1 | ThirdParty/Kenney_NatureKit | Materials remapped in generated prefabs |
| Survival Kit | Kenney | https://kenney.nl/assets/survival-kit | CC0 1.0 | 2.0 | ThirdParty/Kenney_SurvivalKit | Atlas used via project material `M_Kenney` |
| Food Kit | Kenney | https://kenney.nl/assets/food-kit | CC0 1.0 | 2.0 | ThirdParty/Kenney_FoodKit | Atlas used via `M_KenneyFood` |
| Factory Kit | Kenney | https://kenney.nl/assets/factory-kit | CC0 1.0 | 3.0 | ThirdParty/Kenney_FactoryKit | none (not yet used) |
| City Kit Industrial | Kenney | https://kenney.nl/assets/city-kit-industrial | CC0 1.0 | 2.0 | ThirdParty/Kenney_CityKitIndustrial | none (not yet used) |
| UI Pack – Adventure | Kenney | https://kenney.nl/assets/ui-pack-adventure | CC0 1.0 | 1.1 | ThirdParty/Kenney_UIPackAdventure | `panel_brown` used as 9-slice in USS |
| Impact Sounds | Kenney | https://kenney.nl/assets/impact-sounds | CC0 1.0 | 1.0 | ThirdParty/Kenney_ImpactSounds | none |
| Interface Sounds | Kenney | https://kenney.nl/assets/interface-sounds | CC0 1.0 | 1.0 | ThirdParty/Kenney_InterfaceSounds | none |
| Music Jingles | Kenney | https://kenney.nl/assets/music-jingles | CC0 1.0 | (undated) | ThirdParty/Kenney_MusicJingles | none (not yet used) |

## Poly Haven (CC0 1.0)
All Poly Haven assets are CC0 (https://polyhaven.com/license). Downloaded automatically through the public API
by `Tools/AssetPipeline/polyhaven_fetch.py` on 2026-12-12; per-asset authors and source pages are recorded in
`Assets/ThirdParty/PolyHaven/polyhaven_assets.json` and in ASSET_DOWNLOAD_TRACKER.md. 24 texture sets
(albedo, OpenGL normal, AO/rough/metal) at 1k–2k. Modifications: ARM maps repacked into URP metallic/smoothness
maps (`Art/Textures/Packed/*_ms.png`); textures tinted in materials.

| Asset group | Count | Local path | Used by |
|---|---|---|---|
| Terrain textures (leafy_grass, forest_leaves_02, sand_01, damp_beach_sand, aerial_rocks_02, brown_mud_02, snow_02, coast_sand_05) | 8 | ThirdParty/PolyHaven/Textures | `M_Terrain` (FromNothing/TerrainPBR) |
| Construction & industrial textures (planks, weathered planks, rough wood, pine bark, thatch, stone wall, brick, leather, clay tiles, steel plates, painted metal, corrugated iron, rusty metal, concrete, rubber) | 16 | ThirdParty/PolyHaven/Textures | `Art/Materials/PBR/M_PBR_*` |

Kenney Factory Kit `colormap.png` is re-graded (colours only) into `Art/Textures/Packed/kenney_factory_industrial.png`
(CC0 allows modification).

## Missing packs (manual download required)
Download from the URL, verify the bundled licence, extract into the listed folder (Unity imports automatically):

| Pack | URL | Destination |
|---|---|---|
| Medieval Village MegaKit (free portion only) | https://quaternius.com/packs/medievalvillagemegakit.html | `Assets/ThirdParty/Quaternius_MedievalVillage/` |
| Universal Animation Library (free portion only) | https://quaternius.com/packs/universalanimationlibrary.html | `Assets/ThirdParty/Quaternius_UniversalAnimation/` |
| UI Pack | https://kenney.nl/assets/ui-pack | `Assets/ThirdParty/Kenney_UIPack/` |
| Ambience: ocean waves, wind, birds, rain (CC0) | https://opengameart.org/ (filter CC0) | `Assets/ThirdParty/Ambience_<author>/` |
| Background music, acoustic/piano (CC0 or CC-BY with attribution) | https://opengameart.org/ | `Assets/ThirdParty/Music_<author>/` |

## Original project assets
Shaders (`FN_StylizedLit`, `FN_StylizedWater`, `FN_StylizedSky`), procedural meshes (stick, cordage), item icons
(rendered from models) and all code are original to this project.

## Rendering overhaul (2026-12-14)
No new third-party assets. Sky, water, atmosphere, sun shafts and weather are original code/shaders written for this project.

## Environmental Fidelity 3.0 (2026-12-14)
No new third-party assets. Blade grass, pebbles and twigs are generated in code; trees remain procedural with the existing CC0 Poly Haven textures. No realistic animal replacement with a compatible licence was found (ASSET_REPLACEMENT_TRACKER.md).

## Maximum Fidelity 5.0 (2026-12-14)
11 CC0 Poly Haven photogrammetry models and 2 CC0 displacement maps — see PHOTOGRAMMETRY_ASSET_TRACKER.md for ids, authors, URLs and polycounts (`Assets/ThirdParty/PolyHaven/polyhaven_models.json`).

## Asset Fidelity 6.0 — ready-made assets (2026-12-14)
| Asset | Author / source | Licence | Path | Use |
|---|---|---|---|---|
| Survival Tools (Hatchet, Pickaxe, Hammer, 2k PBR) | Gar5546x, https://opengameart.org/content/survival-tools | CC0 1.0 | `Assets/ThirdParty/OpenGameArt/SurvivalTools/` | iron_axe, iron_pickaxe item/held models (hammer unused yet) |
| fern_02, shrub_02, shrub_03, shrub_04, nettle_plant, weed_plant_02 | Poly Haven (authors in `polyhaven_models.json`) | CC0 1.0 | `Assets/ThirdParty/PolyHaven/Models/` | cosmetic understory and bank plants |
| Essential Nature Pack (Mugwort, ViolaGrypoceras, JapaneseLaurel, JapaneseEurya used) | Polyeler, Unity Asset Store | Unity Asset Store EULA (Standard) | `Assets/Polyeler/` (imported by the developer) | cosmetic understory and bank plants |
| Conifers [BOTD], Realistic Tree 10 | Forst; Unity Asset Store | Unity Asset Store EULA | `Assets/Forst/`, `Assets/Tree10/` (imported by the developer) | evaluated only, not used in the game |
Asset Store content may be used in the game but not redistributed as source; keep the repository private.

## Survival & Civilization 7.0 (2026-12-15)
No new third-party downloads. Primitive items and the campfire are assembled from already-imported CC0 Poly Haven scans (rock_09, stone_01, dry_branches_medium_01) and textures (pine_bark, rough_wood, thatch_roof_angled, brown_mud_02). OpenGameArt "stone axe" (CC-BY 3.0 / GPL, .blend only) evaluated and rejected.

## Gameplay polish (2026-12-16)
No new downloads. Gatherable Fibrous Plant now uses the already-imported CC0 Poly Haven nettle_plant scans (excluded from decorative scattering).

## Night survival (2026-12-16)
No new downloads. Torch, standing torch and bedroll use the already-imported CC0 Poly Haven textures (thatch_roof_angled as straw, pine_bark, rough_wood, brown_mud_02) and stone_01 scans. Fire/smoke particle texture and crackle audio are generated procedurally.
